using System;
using System.Collections;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.Player;
using NezlamnyiRubizh.Combat;

namespace NezlamnyiRubizh.Networking
{
    public struct SquadRosterEntry : INetworkSerializable, IEquatable<SquadRosterEntry>
    {
        public ulong ClientId;
        public byte Faction;
        public byte SquadNumber;
        public FixedString64Bytes Callsign;
        public ushort HealthPermille;
        public bool IsDead;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref Faction);
            serializer.SerializeValue(ref SquadNumber);
            serializer.SerializeValue(ref Callsign);
            serializer.SerializeValue(ref HealthPermille);
            serializer.SerializeValue(ref IsDead);
        }

        public bool Equals(SquadRosterEntry other) =>
            ClientId == other.ClientId && Faction == other.Faction &&
            SquadNumber == other.SquadNumber && Callsign.Equals(other.Callsign) &&
            HealthPermille == other.HealthPermille && IsDead == other.IsDead;

        public override bool Equals(object obj) => obj is SquadRosterEntry other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(ClientId, Faction, SquadNumber, Callsign);
    }

    /// <summary>
    /// Server-owned replicated squad roster. Automatically places each connected
    /// player into the least-populated squad for their faction, up to seven members.
    /// UI can read Members and subscribe to Members.OnListChanged.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkSquadRoster : NetworkBehaviour
    {
        [SerializeField, Min(1)] private int membersPerSquad = 7;
        [SerializeField, Min(1)] private int maxSquadsPerFaction = 25;
        private readonly NetworkList<SquadRosterEntry> members = new NetworkList<SquadRosterEntry>();
        [SerializeField, Min(0.1f)] private float healthRefreshInterval = 0.5f;
        private float healthRefreshTimer;

        public NetworkList<SquadRosterEntry> Members => members;

        public override void OnNetworkSpawn()
        {
            if (!IsServer) return;
            NetworkManager.OnClientConnectedCallback += HandleClientConnected;
            NetworkManager.OnClientDisconnectCallback += HandleClientDisconnected;
            foreach (ulong id in NetworkManager.ConnectedClientsIds)
                StartCoroutine(AddWhenPlayerReady(id));
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= HandleClientConnected;
                NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            }
        }

        private void Update()
        {
            if (!IsServer || !IsSpawned) return;
            healthRefreshTimer += Time.unscaledDeltaTime;
            if (healthRefreshTimer < healthRefreshInterval) return;
            healthRefreshTimer = 0f;
            // Health is sampled on the server and replicated with the roster.
            for (int i = 0; i < members.Count; i++)
            {
                SquadRosterEntry entry = members[i];
                if (!NetworkManager.ConnectedClients.TryGetValue(entry.ClientId, out NetworkClient client) ||
                    client.PlayerObject == null || !client.PlayerObject.IsSpawned) continue;
                CombatHealth health = client.PlayerObject.GetComponent<CombatHealth>();
                if (health == null) continue;
                float normalized = health.MaxHealth > 0f ? Mathf.Clamp01(health.CurrentHealth / health.MaxHealth) : 0f;
                ushort permille = (ushort)Mathf.RoundToInt(normalized * 1000f);
                bool dead = health.IsDead;
                if (entry.HealthPermille == permille && entry.IsDead == dead) continue;
                entry.HealthPermille = permille;
                entry.IsDead = dead;
                members[i] = entry;
            }
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (IsServer) StartCoroutine(AddWhenPlayerReady(clientId));
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (!IsServer) return;
            for (int i = members.Count - 1; i >= 0; i--)
                if (members[i].ClientId == clientId) members.RemoveAt(i);
        }

        private IEnumerator AddWhenPlayerReady(ulong clientId)
        {
            float deadline = Time.time + 8f;
            while (IsServer && Time.time < deadline)
            {
                if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out NetworkClient client))
                    yield break;
                NetworkObject player = client.PlayerObject;
                if (player != null && player.IsSpawned)
                {
                    FactionIdentity identity = player.GetComponent<FactionIdentity>();
                    if (identity != null) AddOrRefresh(clientId, identity);
                    yield break;
                }
                yield return null;
            }
            Debug.LogWarning("Squad roster could not find spawned player for client " + clientId);
        }

        /// <summary>Call on the server after a player's faction selection changes.</summary>
        public void RefreshPlayer(ulong clientId)
        {
            if (!IsServer || !NetworkManager.ConnectedClients.TryGetValue(clientId, out NetworkClient client))
                return;
            if (client.PlayerObject == null) return;
            FactionIdentity identity = client.PlayerObject.GetComponent<FactionIdentity>();
            if (identity != null) AddOrRefresh(clientId, identity);
        }

        private void AddOrRefresh(ulong clientId, FactionIdentity identity)
        {
            byte faction = (byte)identity.Faction;
            int existingIndex = -1;
            for (int i = 0; i < members.Count; i++)
                if (members[i].ClientId == clientId) { existingIndex = i; break; }

            byte squad = existingIndex >= 0 && members[existingIndex].Faction == faction
                ? members[existingIndex].SquadNumber : FindLeastPopulatedSquad(faction);

            var entry = new SquadRosterEntry
            {
                ClientId = clientId,
                Faction = faction,
                SquadNumber = squad,
                Callsign = new FixedString64Bytes(identity.Callsign),
                HealthPermille = 1000,
                IsDead = false
            };
            CombatHealth playerHealth = identity.GetComponent<CombatHealth>();
            if (playerHealth != null)
            {
                entry.HealthPermille = playerHealth.MaxHealth > 0f
                    ? (ushort)Mathf.RoundToInt(Mathf.Clamp01(playerHealth.CurrentHealth / playerHealth.MaxHealth) * 1000f) : (ushort)0;
                entry.IsDead = playerHealth.IsDead;
            }

            if (existingIndex >= 0) members[existingIndex] = entry;
            else members.Add(entry);
        }

        private byte FindLeastPopulatedSquad(byte faction)
        {
            int[] counts = new int[maxSquadsPerFaction];
            for (int i = 0; i < members.Count; i++)
            {
                SquadRosterEntry member = members[i];
                if (member.Faction == faction && member.SquadNumber < counts.Length)
                    counts[member.SquadNumber]++;
            }

            int best = 0;
            for (int i = 1; i < counts.Length; i++)
                if (counts[i] < counts[best]) best = i;

            if (counts[best] >= membersPerSquad)
                Debug.LogWarning("All configured squads are full; placing player in the least-populated squad.");
            return (byte)best;
        }
    }
}
