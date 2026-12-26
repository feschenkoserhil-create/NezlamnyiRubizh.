using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using NezlamnyiRubizh.AI;

namespace NezlamnyiRubizh.Networking
{
    /// <summary>
    /// Server-authoritative distance interest management for networked soldiers.
    /// Nearby human players and tactical NPCs are replicated; distant soldiers are
    /// hidden per client. The server continues simulating every spawned soldier.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NetworkPlayerInterestManager : MonoBehaviour
    {
        [SerializeField, Min(100f)] private float visibilityRadius = 900f;
        [SerializeField, Range(0.25f, 3f)] private float updateInterval = 0.75f;

        private readonly Dictionary<ulong, HashSet<ulong>> visibleTargetsByViewer =
            new Dictionary<ulong, HashSet<ulong>>();
        private readonly Dictionary<ulong, HashSet<ulong>> knownTargetsByViewer =
            new Dictionary<ulong, HashSet<ulong>>();
        private readonly Dictionary<ulong, NetworkObject> targets =
            new Dictionary<ulong, NetworkObject>();
        private readonly List<ulong> staleViewers = new List<ulong>();
        private NetworkManager manager;
        private Coroutine updateRoutine;

        private void OnEnable()
        {
            updateRoutine = StartCoroutine(UpdateVisibilityLoop());
        }

        private void OnDisable()
        {
            if (updateRoutine != null) StopCoroutine(updateRoutine);
            updateRoutine = null;
            RestoreAllVisibility();
        }

        private IEnumerator UpdateVisibilityLoop()
        {
            while (NetworkManager.Singleton == null)
                yield return null;

            manager = NetworkManager.Singleton;
            while (enabled)
            {
                if (manager != null && manager.IsListening && manager.IsServer)
                    RefreshVisibility();
                yield return new WaitForSecondsRealtime(Mathf.Clamp(updateInterval, 0.25f, 3f));
            }
        }

        private void CollectNetworkedSoldiers()
        {
            targets.Clear();
            if (manager == null) return;

            foreach (NetworkClient client in manager.ConnectedClientsList)
            {
                NetworkObject player = client != null ? client.PlayerObject : null;
                if (player != null && player.IsSpawned)
                    targets[player.NetworkObjectId] = player;
            }

            IReadOnlyList<NetworkTacticalNpcBrain> npcs =
                NetworkTacticalNpcBrain.ActiveServerBrains;
            for (int i = 0; i < npcs.Count; i++)
            {
                NetworkTacticalNpcBrain npc = npcs[i];
                if (npc == null || !npc.IsSpawned) continue;
                NetworkObject networkObject = npc.NetworkObject;
                if (networkObject != null && networkObject.IsSpawned)
                    targets[networkObject.NetworkObjectId] = networkObject;
            }
        }

        private void RefreshVisibility()
        {
            CollectNetworkedSoldiers();
            HashSet<ulong> activeTargetIds = new HashSet<ulong>(targets.Keys);
            HashSet<ulong> activeViewerIds = new HashSet<ulong>();
            foreach (NetworkClient client in manager.ConnectedClientsList)
                if (client != null && client.PlayerObject != null && client.PlayerObject.IsSpawned)
                    activeViewerIds.Add(client.ClientId);

            staleViewers.Clear();
            foreach (ulong viewerId in visibleTargetsByViewer.Keys)
                if (!activeViewerIds.Contains(viewerId)) staleViewers.Add(viewerId);
            foreach (ulong viewerId in staleViewers)
            {
                visibleTargetsByViewer.Remove(viewerId);
                knownTargetsByViewer.Remove(viewerId);
            }

            float radiusSquared = visibilityRadius * visibilityRadius;
            foreach (NetworkClient viewer in manager.ConnectedClientsList)
            {
                if (viewer == null || viewer.PlayerObject == null || !viewer.PlayerObject.IsSpawned)
                    continue;

                ulong viewerId = viewer.ClientId;
                NetworkObject viewerObject = viewer.PlayerObject;
                ulong viewerObjectId = viewerObject.NetworkObjectId;

                if (!visibleTargetsByViewer.TryGetValue(viewerId, out HashSet<ulong> visible))
                {
                    visible = new HashSet<ulong>();
                    visibleTargetsByViewer.Add(viewerId, visible);
                    knownTargetsByViewer.Add(viewerId, new HashSet<ulong>());
                }

                HashSet<ulong> known = knownTargetsByViewer[viewerId];
                // NGO initially spawns each new NetworkObject to connected clients.
                // Seed new IDs as visible once, then reconcile their actual distance.
                foreach (ulong targetId in activeTargetIds)
                {
                    if (targetId == viewerObjectId || known.Contains(targetId)) continue;
                    known.Add(targetId);
                    visible.Add(targetId);
                }

                foreach (KeyValuePair<ulong, NetworkObject> target in targets)
                {
                    ulong targetId = target.Key;
                    if (targetId == viewerObjectId) continue;

                    bool shouldBeVisible =
                        (target.Value.transform.position - viewerObject.transform.position).sqrMagnitude
                        <= radiusSquared;
                    bool currentlyVisible = visible.Contains(targetId);

                    if (shouldBeVisible && !currentlyVisible)
                    {
                        target.Value.NetworkShow(viewerId);
                        visible.Add(targetId);
                    }
                    else if (!shouldBeVisible && currentlyVisible)
                    {
                        target.Value.NetworkHide(viewerId);
                        visible.Remove(targetId);
                    }
                }

                visible.RemoveWhere(targetId => !activeTargetIds.Contains(targetId) ||
                                                targetId == viewerObjectId);
                known.RemoveWhere(targetId => !activeTargetIds.Contains(targetId) ||
                                              targetId == viewerObjectId);
            }
        }

        private void RestoreAllVisibility()
        {
            if (manager == null || !manager.IsListening || !manager.IsServer) return;
            CollectNetworkedSoldiers();
            foreach (NetworkClient viewer in manager.ConnectedClientsList)
            {
                if (viewer == null || viewer.PlayerObject == null) continue;
                foreach (KeyValuePair<ulong, NetworkObject> target in targets)
                {
                    if (target.Value == null || !target.Value.IsSpawned ||
                        target.Value.NetworkObjectId == viewer.PlayerObject.NetworkObjectId)
                        continue;
                    target.Value.NetworkShow(viewer.ClientId);
                }
            }
            visibleTargetsByViewer.Clear();
            knownTargetsByViewer.Clear();
        }
    }
}
