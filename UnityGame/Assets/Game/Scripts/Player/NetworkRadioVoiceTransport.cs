using System.Collections;
using NezlamnyiRubizh.Combat;
using NezlamnyiRubizh.Networking;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NezlamnyiRubizh.Player
{
    /// <summary>
    /// Low-bitrate, faction-only push-to-talk voice transport for the squad radio.
    /// Mono 24 kHz PCM16 is sent as 20 ms unreliable packets; no voice is buffered
    /// on the server and clients discard packets from the opposing faction.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    [RequireComponent(typeof(NetworkRadioTransmitter))]
    public sealed class NetworkRadioVoiceTransport : NetworkBehaviour
    {
        private const int SampleRate = 24000;
        private const int SamplesPerPacket = 480;
        private const int BytesPerPacket = SamplesPerPacket * 2;
        private const int PlaybackBufferSamples = SampleRate * 3;

        private readonly List<ulong> factionRecipients = new List<ulong>(64);
        private readonly float[] captureSamples = new float[SamplesPerPacket];
        private readonly byte[] encodedPacket = new byte[BytesPerPacket];
        private readonly float[] playbackRing = new float[PlaybackBufferSamples];
        private readonly object playbackLock = new object();

        private NetworkRadioTransmitter transmitter;
        private FactionIdentity faction;
        private FactionIdentity localFaction;
        private NetworkSquadRoster squadRoster;
        private float nextRosterLookup;
        private float nextFactionLookup;
        private uint lastReceivedSequence;
        private bool receivedSequence;
        private CombatHealth health;
        private AudioSource voiceSource;
        private AudioClip streamingClip;
        private AudioClip microphoneClip;
        private Coroutine permissionRoutine;
        private int microphoneReadPosition;
        private int playbackReadPosition;
        private int playbackWritePosition;
        private int playbackCount;
        private uint packetSequence;
        private uint lastServerSequence;
        private bool hasServerSequence;
        private float nextServerVoicePacketAt;
        private bool microphoneReady;

        public override void OnNetworkSpawn()
        {
            transmitter = GetComponent<NetworkRadioTransmitter>();
            faction = GetComponent<FactionIdentity>();
            if (IsOwner) localFaction = faction;
            squadRoster = FindFirstObjectByType<NetworkSquadRoster>();
            health = GetComponent<CombatHealth>();
            // Do not allocate a three-second audio ring for every spawned soldier.
            // A dedicated receiver is created only after this client receives a
            // valid packet from that soldier's own squad.
        }

        public override void OnNetworkDespawn()
        {
            StopMicrophone();
            if (voiceSource != null) voiceSource.Stop();
            if (streamingClip != null)
            {
                Destroy(streamingClip);
                streamingClip = null;
            }
            if (voiceSource != null)
            {
                Destroy(voiceSource.gameObject);
                voiceSource = null;
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner) return;
            bool shouldTransmit = transmitter != null && transmitter.IsTransmitting &&
                (health == null || !health.IsDead);
            if (!shouldTransmit)
            {
                if (microphoneReady || permissionRoutine != null) StopMicrophone();
                return;
            }

            if (!microphoneReady)
            {
                if (permissionRoutine == null)
                    permissionRoutine = StartCoroutine(StartMicrophoneWhenPermitted());
                return;
            }

            CaptureAndSendAvailablePackets();
        }

        private IEnumerator StartMicrophoneWhenPermitted()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
                yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
            if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
            {
                permissionRoutine = null;
                yield break;
            }
#endif
            if (Microphone.devices == null || Microphone.devices.Length == 0)
            {
                permissionRoutine = null;
                yield break;
            }

            microphoneReadPosition = 0;
            microphoneClip = Microphone.Start(null, true, 2, SampleRate);
            float timeout = Time.realtimeSinceStartup + 3f;
            while (Microphone.GetPosition(null) <= 0 &&
                   Time.realtimeSinceStartup < timeout)
                yield return null;

            microphoneReady = microphoneClip != null && Microphone.IsRecording(null);
            permissionRoutine = null;
            if (!microphoneReady && microphoneClip != null)
            {
                Microphone.End(null);
                microphoneClip = null;
            }
        }

        private void CaptureAndSendAvailablePackets()
        {
            if (microphoneClip == null) return;
            int currentPosition = Microphone.GetPosition(null);
            if (currentPosition < 0) return;
            int available = currentPosition >= microphoneReadPosition
                ? currentPosition - microphoneReadPosition
                : microphoneClip.samples - microphoneReadPosition + currentPosition;

            // Cap catch-up work after a pause so stale microphone audio is not
            // transmitted in a burst when the app resumes.
            if (available > SampleRate / 5)
            {
                microphoneReadPosition = currentPosition;
                return;
            }

            while (available >= SamplesPerPacket)
            {
                ReadMicrophonePacket();
                for (int i = 0; i < SamplesPerPacket; i++)
                {
                    int pcm = Mathf.Clamp(Mathf.RoundToInt(captureSamples[i] * 32767f),
                        short.MinValue, short.MaxValue);
                    encodedPacket[i * 2] = (byte)(pcm & 0xff);
                    encodedPacket[i * 2 + 1] = (byte)((pcm >> 8) & 0xff);
                }
                SendVoicePacketRpc(encodedPacket, ++packetSequence);
                microphoneReadPosition = (microphoneReadPosition + SamplesPerPacket) %
                    microphoneClip.samples;
                available -= SamplesPerPacket;
            }
        }

        private void ReadMicrophonePacket()
        {
            int firstPart = Mathf.Min(SamplesPerPacket,
                microphoneClip.samples - microphoneReadPosition);
            if (firstPart == SamplesPerPacket)
            {
                microphoneClip.GetData(captureSamples, microphoneReadPosition);
                return;
            }

            var wrapped = new float[SamplesPerPacket - firstPart];
            microphoneClip.GetData(captureSamples, microphoneReadPosition);
            microphoneClip.GetData(wrapped, 0);
            System.Array.Copy(wrapped, 0, captureSamples, firstPart, wrapped.Length);
        }

        [Rpc(SendTo.Server, RequireOwnership = true, Delivery = RpcDelivery.Unreliable)]
        private void SendVoicePacketRpc(byte[] pcm16, uint sequence, RpcParams rpcParams = default)
        {
            if (!IsServer || rpcParams.Receive.SenderClientId != OwnerClientId ||
                transmitter == null || !transmitter.IsTransmitting ||
                (health != null && health.IsDead) ||
                pcm16 == null || pcm16.Length != BytesPerPacket ||
                Time.unscaledTime < nextServerVoicePacketAt)
                return;

            // Enforce the expected 20 ms cadence on the authoritative server.
            // This prevents a modified client from flooding every squad member.
            nextServerVoicePacketAt = Time.unscaledTime + 0.018f;
            if (hasServerSequence &&
                unchecked((int)(sequence - lastServerSequence)) <= 0)
                return;
            lastServerSequence = sequence;
            hasServerSequence = true;

            if (!TryGetSquadMembership(OwnerClientId, out byte transmittingFaction,
                out byte transmittingSquad))
                return;

            factionRecipients.Clear();
            foreach (NetworkClient client in NetworkManager.ConnectedClientsList)
            {
                if (client.ClientId == OwnerClientId || client.PlayerObject == null)
                    continue;
                if (TryGetSquadMembership(client.ClientId, out byte recipientFaction,
                    out byte recipientSquad) &&
                    recipientFaction == transmittingFaction &&
                    recipientSquad == transmittingSquad)
                    factionRecipients.Add(client.ClientId);
            }

            // Route only to the sender's actual squad, not the entire faction.
            // This sharply reduces bandwidth in large 60–78 player rooms.
            if (factionRecipients.Count == 0) return;
            var target = NetworkManager.Singleton.RpcTarget.Group(
                factionRecipients, RpcTargetUse.Temp);
            RelayVoicePacketRpc(pcm16, sequence, OwnerClientId, transmittingFaction,
                transmittingSquad, new RpcParams { Send = new RpcSendParams { Target = target } });
        }

        [Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Unreliable)]
        private void RelayVoicePacketRpc(byte[] pcm16, uint sequence, ulong senderClientId,
            byte senderFaction, byte senderSquad, RpcParams rpcParams = default)
        {
            if (!IsClient || IsOwner || pcm16 == null || pcm16.Length != BytesPerPacket ||
                (health != null && health.IsDead))
                return;

            if (!receivedSequence || unchecked((int)(sequence - lastReceivedSequence)) > 0)
            {
                lastReceivedSequence = sequence;
                receivedSequence = true;
            }
            else return;

            if (localFaction == null && Time.unscaledTime >= nextFactionLookup)
            {
                localFaction = FindLocalFaction();
                nextFactionLookup = Time.unscaledTime + 1f;
            }
            if (localFaction == null || (byte)localFaction.Faction != senderFaction ||
                !TryGetSquadMembership(NetworkManager.LocalClientId, out byte localFactionCode,
                    out byte localSquad) ||
                localFactionCode != senderFaction || localSquad != senderSquad)
                return;

            EnsurePlaybackSource();
            lock (playbackLock)
            {
                // Drop oldest samples rather than delay live squad communication.
                for (int i = 0; i < SamplesPerPacket; i++)
                {
                    if (playbackCount == PlaybackBufferSamples)
                    {
                        playbackReadPosition = (playbackReadPosition + 1) % PlaybackBufferSamples;
                        playbackCount--;
                    }
                    short pcm = (short)(pcm16[i * 2] | (pcm16[i * 2 + 1] << 8));
                    playbackRing[playbackWritePosition] = pcm / 32768f;
                    playbackWritePosition = (playbackWritePosition + 1) % PlaybackBufferSamples;
                    playbackCount++;
                }
            }
        }

        private bool TryGetSquadMembership(ulong clientId, out byte factionCode,
            out byte squadNumber)
        {
            factionCode = 0;
            squadNumber = byte.MaxValue;
            if (squadRoster == null && Time.unscaledTime >= nextRosterLookup)
            {
                squadRoster = FindFirstObjectByType<NetworkSquadRoster>();
                nextRosterLookup = Time.unscaledTime + 1f;
            }
            if (squadRoster == null) return false;
            for (int i = 0; i < squadRoster.Members.Count; i++)
            {
                SquadRosterEntry entry = squadRoster.Members[i];
                if (entry.ClientId != clientId) continue;
                factionCode = entry.Faction;
                squadNumber = entry.SquadNumber;
                return true;
            }
            return false;
        }

        private FactionIdentity FindLocalFaction()
        {
            FactionIdentity[] identities =
                FindObjectsByType<FactionIdentity>(FindObjectsSortMode.None);
            foreach (FactionIdentity identity in identities)
                if (identity != null && identity.IsSpawned && identity.IsOwner)
                    return identity;
            return null;
        }

        private void EnsurePlaybackSource()
        {
            if (voiceSource != null) return;
            var audioObject = new GameObject("SQUAD_RADIO_VOICE_AUDIO");
            audioObject.transform.SetParent(transform, false);
            voiceSource = audioObject.AddComponent<AudioSource>();
            voiceSource.playOnAwake = false;
            voiceSource.loop = true;
            voiceSource.spatialBlend = 0f;
            voiceSource.volume = 0.9f;
            streamingClip = AudioClip.Create("SquadRadioVoiceStream", PlaybackBufferSamples,
                1, SampleRate, true, ReadPlaybackSamples);
            voiceSource.clip = streamingClip;
            voiceSource.Play();
        }

        private void ReadPlaybackSamples(float[] data)
        {
            lock (playbackLock)
            {
                for (int i = 0; i < data.Length; i++)
                {
                    if (playbackCount <= 0)
                    {
                        data[i] = 0f;
                        continue;
                    }
                    data[i] = playbackRing[playbackReadPosition];
                    playbackReadPosition = (playbackReadPosition + 1) % PlaybackBufferSamples;
                    playbackCount--;
                }
            }
        }

        private void StopMicrophone()
        {
            if (permissionRoutine != null)
            {
                StopCoroutine(permissionRoutine);
                permissionRoutine = null;
            }
            if (microphoneReady || microphoneClip != null)
                Microphone.End(null);
            microphoneClip = null;
            microphoneReady = false;
        }

        private void OnDisable()
        {
            StopMicrophone();
        }
    }
}
