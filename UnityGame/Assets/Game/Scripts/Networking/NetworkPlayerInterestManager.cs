using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace NezlamnyiRubizh.Networking
{
    /// <summary>
    /// Server-authoritative distance interest management for player soldiers.
    /// Keeps nearby combatants replicated while hiding distant player objects from
    /// each client, reducing transform traffic and mobile rendering load in 100-player rooms.
    /// The server continues to simulate every player; only per-client replication visibility changes.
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
            var wait = new WaitForSecondsRealtime(Mathf.Clamp(updateInterval, 0.25f, 3f));
            while (enabled)
            {
                if (manager != null && manager.IsListening && manager.IsServer)
                    RefreshVisibility();
                yield return wait;
            }
        }

        private void RefreshVisibility()
        {
            var clients = manager.ConnectedClientsList;
            var activeIds = new HashSet<ulong>();
            var playerObjects = new Dictionary<ulong, NetworkObject>();

            foreach (NetworkClient client in clients)
            {
                if (client == null || client.PlayerObject == null ||
                    !client.PlayerObject.IsSpawned)
                    continue;
                activeIds.Add(client.ClientId);
                playerObjects[client.ClientId] = client.PlayerObject;
            }

            // Drop viewer state for disconnected clients.
            var staleViewers = new List<ulong>();
            foreach (ulong viewerId in visibleTargetsByViewer.Keys)
                if (!activeIds.Contains(viewerId)) staleViewers.Add(viewerId);
            foreach (ulong viewerId in staleViewers)
            {
                visibleTargetsByViewer.Remove(viewerId);
                knownTargetsByViewer.Remove(viewerId);
            }

            float radiusSquared = visibilityRadius * visibilityRadius;
            foreach (KeyValuePair<ulong, NetworkObject> viewer in playerObjects)
            {
                ulong viewerId = viewer.Key;
                NetworkObject viewerObject = viewer.Value;
                if (!visibleTargetsByViewer.TryGetValue(viewerId, out HashSet<ulong> visible))
                {
                    visible = new HashSet<ulong>();
                    visibleTargetsByViewer.Add(viewerId, visible);
                    knownTargetsByViewer.Add(viewerId, new HashSet<ulong>());
                }

                HashSet<ulong> known = knownTargetsByViewer[viewerId];
                // NGO automatically spawns a newly joined player's NetworkObject to
                // existing clients. Seed that default-visible state exactly once.
                foreach (ulong targetId in activeIds)
                {
                    if (targetId == viewerId || known.Contains(targetId)) continue;
                    known.Add(targetId);
                    visible.Add(targetId);
                }

                foreach (KeyValuePair<ulong, NetworkObject> target in playerObjects)
                {
                    ulong targetId = target.Key;
                    if (targetId == viewerId) continue;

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

                // Remove disconnected/despawned target IDs from this viewer's cache.
                visible.RemoveWhere(targetId => !activeIds.Contains(targetId) || targetId == viewerId);
                known.RemoveWhere(targetId => !activeIds.Contains(targetId) || targetId == viewerId);
            }
        }

        private void RestoreAllVisibility()
        {
            if (manager == null || !manager.IsListening || !manager.IsServer) return;
            foreach (NetworkClient viewer in manager.ConnectedClientsList)
            {
                if (viewer == null || viewer.PlayerObject == null) continue;
                foreach (NetworkClient target in manager.ConnectedClientsList)
                {
                    if (target == null || target.ClientId == viewer.ClientId ||
                        target.PlayerObject == null || !target.PlayerObject.IsSpawned)
                        continue;
                    target.PlayerObject.NetworkShow(viewer.ClientId);
                }
            }
            visibleTargetsByViewer.Clear();
            knownTargetsByViewer.Clear();
        }
    }
}
