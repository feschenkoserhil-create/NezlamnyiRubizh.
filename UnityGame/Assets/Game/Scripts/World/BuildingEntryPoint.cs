using UnityEngine;
using Unity.Netcode;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.World
{
    /// <summary>Local interaction prompt for entering and leaving an authored building.</summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class BuildingEntryPoint : MonoBehaviour
    {
        [SerializeField] private Vector3 interiorLocalPosition = new Vector3(0f, 0f, 0f);
        [SerializeField] private Vector3 exitLocalPosition = new Vector3(0f, 0f, -5f);
        private NetworkBuildingInterior nearbyPlayer;

        public void Configure(Vector3 interior, Vector3 exit, Vector3 entry, Vector3 triggerSize)
        {
            interiorLocalPosition = interior;
            exitLocalPosition = exit;
            BoxCollider trigger = GetComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = entry;
            trigger.size = triggerSize;
        }

        private void OnTriggerEnter(Collider other) => ResolvePlayer(other);
        private void OnTriggerStay(Collider other) => ResolvePlayer(other);
        private void OnTriggerExit(Collider other)
        {
            NetworkBuildingInterior player = other.GetComponentInParent<NetworkBuildingInterior>();
            // Keep the local interaction target after teleporting inside so the
            // same doorway can be used to leave the building.
            if (player != null && nearbyPlayer == player && !player.IsInsideBuilding)
                nearbyPlayer = null;
        }

        private void ResolvePlayer(Collider other)
        {
            NetworkBuildingInterior player = other.GetComponentInParent<NetworkBuildingInterior>();
            if (player != null && player.IsOwner && player.IsSpawned &&
                (nearbyPlayer == null || nearbyPlayer == player || !nearbyPlayer.IsInsideBuilding))
                nearbyPlayer = player;
        }

        private void OnGUI()
        {
            if (nearbyPlayer == null || !nearbyPlayer.IsOwner || !nearbyPlayer.IsSpawned) return;
            float width = Mathf.Clamp(Screen.width * 0.34f, 190f, 290f);
            float height = Mathf.Clamp(Screen.height * 0.075f, 48f, 66f);
            Rect button = new Rect((Screen.width - width) * 0.5f,
                Screen.height * 0.78f, width, height);
            string label = nearbyPlayer.IsInsideBuilding ? "ВИЙТИ З БУДІВЛІ" : "УВІЙТИ В БУДІВЛЮ";
            if (GUI.Button(button, label))
            {
                Vector3 target = transform.TransformPoint(
                    nearbyPlayer.IsInsideBuilding ? exitLocalPosition : interiorLocalPosition);
                nearbyPlayer.RequestBuildingTeleport(target, !nearbyPlayer.IsInsideBuilding);
            }
        }
    }
}