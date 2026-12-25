using Unity.Netcode;
using UnityEngine;

namespace NezlamnyiRubizh.Vehicles
{
    /// <summary>
    /// Server-authoritative punctured tyre state. Only wheel colliders hit by
    /// server-resolved weapon rays can be punctured; the bit mask replicates the
    /// result and every client shows the flattened tyre.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkVehicleTireDamage : NetworkBehaviour
    {
        [SerializeField] private WheelCollider[] wheels;
        [SerializeField] private Transform[] wheelMeshes;
        [SerializeField, Range(0.05f, 0.5f)] private float puncturedGrip = 0.18f;
        [SerializeField, Range(0.5f, 0.9f)] private float flattenedVisualScale = 0.68f;

        private readonly NetworkVariable<byte> puncturedMask = new NetworkVariable<byte>(0,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private Vector3[] originalVisualScales;
        private WheelFrictionCurve[] originalForwardFriction;
        private WheelFrictionCurve[] originalSidewaysFriction;

        public bool IsPunctured(WheelCollider wheel)
        {
            if (wheel == null || wheels == null) return false;
            for (int i = 0; i < wheels.Length && i < 8; i++)
                if (wheels[i] == wheel) return (puncturedMask.Value & (1 << i)) != 0;
            return false;
        }

        public override void OnNetworkSpawn()
        {
            CacheOriginals();
            puncturedMask.OnValueChanged += OnPuncturedMaskChanged;
            ApplyPunctures(puncturedMask.Value);
        }

        public override void OnNetworkDespawn()
        {
            puncturedMask.OnValueChanged -= OnPuncturedMaskChanged;
            RestoreOriginals();
        }

        /// <summary>Call on the server after its authoritative raycast hits a wheel.</summary>
        public bool ServerPuncture(WheelCollider hitWheel)
        {
            if (!IsServer || hitWheel == null || wheels == null) return false;
            for (int i = 0; i < wheels.Length && i < 8; i++)
            {
                if (wheels[i] != hitWheel) continue;
                byte bit = (byte)(1 << i);
                if ((puncturedMask.Value & bit) != 0) return false;
                puncturedMask.Value = (byte)(puncturedMask.Value | bit);
                ApplyPunctures(puncturedMask.Value);
                return true;
            }
            return false;
        }

        private void OnPuncturedMaskChanged(byte previous, byte current) => ApplyPunctures(current);

        private void CacheOriginals()
        {
            int wheelCount = wheels != null ? wheels.Length : 0;
            originalForwardFriction = new WheelFrictionCurve[wheelCount];
            originalSidewaysFriction = new WheelFrictionCurve[wheelCount];
            for (int i = 0; i < wheelCount; i++)
            {
                if (wheels[i] == null) continue;
                originalForwardFriction[i] = wheels[i].forwardFriction;
                originalSidewaysFriction[i] = wheels[i].sidewaysFriction;
            }

            int visualCount = wheelMeshes != null ? wheelMeshes.Length : 0;
            originalVisualScales = new Vector3[visualCount];
            for (int i = 0; i < visualCount; i++)
                originalVisualScales[i] = wheelMeshes[i] != null
                    ? wheelMeshes[i].localScale : Vector3.one;
        }

        private void ApplyPunctures(byte mask)
        {
            if (wheels != null)
            {
                for (int i = 0; i < wheels.Length && i < 8; i++)
                {
                    WheelCollider wheel = wheels[i];
                    if (wheel == null) continue;
                    bool punctured = (mask & (1 << i)) != 0;
                    WheelFrictionCurve forward = originalForwardFriction != null &&
                        i < originalForwardFriction.Length ? originalForwardFriction[i] : wheel.forwardFriction;
                    WheelFrictionCurve sideways = originalSidewaysFriction != null &&
                        i < originalSidewaysFriction.Length ? originalSidewaysFriction[i] : wheel.sidewaysFriction;
                    if (punctured)
                    {
                        forward.stiffness *= puncturedGrip;
                        sideways.stiffness *= puncturedGrip;
                    }
                    wheel.forwardFriction = forward;
                    wheel.sidewaysFriction = sideways;
                }
            }

            if (wheelMeshes != null)
            {
                for (int i = 0; i < wheelMeshes.Length && i < 8; i++)
                {
                    Transform visual = wheelMeshes[i];
                    if (visual == null) continue;
                    Vector3 original = originalVisualScales != null &&
                        i < originalVisualScales.Length ? originalVisualScales[i] : visual.localScale;
                    if ((mask & (1 << i)) != 0)
                        original.y *= flattenedVisualScale;
                    visual.localScale = original;
                }
            }
        }

        private void RestoreOriginals()
        {
            if (wheels != null && originalForwardFriction != null)
                for (int i = 0; i < wheels.Length && i < originalForwardFriction.Length; i++)
                {
                    if (wheels[i] == null) continue;
                    wheels[i].forwardFriction = originalForwardFriction[i];
                    wheels[i].sidewaysFriction = originalSidewaysFriction[i];
                }
            if (wheelMeshes != null && originalVisualScales != null)
                for (int i = 0; i < wheelMeshes.Length && i < originalVisualScales.Length; i++)
                    if (wheelMeshes[i] != null) wheelMeshes[i].localScale = originalVisualScales[i];
        }
    }
}
