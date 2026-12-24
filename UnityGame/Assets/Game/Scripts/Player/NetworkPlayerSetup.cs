using Unity.Netcode;
using UnityEngine;

namespace NezlamnyiRubizh.Player
{
    /// <summary>
    /// Enables camera and presentation-only behaviours for the owning client.
    /// ThirdPersonMotor is deliberately controlled by NetworkThirdPersonInputRelay:
    /// the server must simulate every remote player's CharacterController.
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
            if (ownerOnlyBehaviours != null)
            {
                foreach (Behaviour component in ownerOnlyBehaviours)
                {
                    if (component == null || component is ThirdPersonMotor ||
                        component is NetworkThirdPersonInputRelay)
                        continue;
                    component.enabled = owner;
                }
            }

            if (playerCamera != null) playerCamera.enabled = owner;
            if (audioListener != null) audioListener.enabled = owner;

            ThirdPersonCameraRig cameraRig = playerCamera != null
                ? playerCamera.GetComponent<ThirdPersonCameraRig>()
                : GetComponentInChildren<ThirdPersonCameraRig>(true);
            if (cameraRig != null)
            {
                cameraRig.enabled = owner;
                if (owner) cameraRig.SetTarget(transform);
            }

            NetworkThirdPersonInputRelay inputRelay = GetComponent<NetworkThirdPersonInputRelay>();
            if (inputRelay != null && playerCamera != null)
                inputRelay.SetLocalCamera(playerCamera.transform);
        }
    }
}
