using Unity.Netcode;
using UnityEngine;

namespace NezlamnyiRubizh.Player
{
    /// <summary>
    /// Attach to a player prefab that also has NetworkObject and NetworkTransform.
    /// Camera and local-only input are enabled only for the owning client.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkPlayerSetup : NetworkBehaviour
    {
        [SerializeField] private Behaviour[] ownerOnlyBehaviours;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private AudioListener audioListener;

        public override void OnNetworkSpawn()
        {
            bool owner = IsOwner;
            foreach (Behaviour component in ownerOnlyBehaviours)
                if (component != null) component.enabled = owner;
            if (playerCamera != null) playerCamera.enabled = owner;
            if (audioListener != null) audioListener.enabled = owner;
        }
    }
}
