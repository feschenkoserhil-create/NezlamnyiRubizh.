using UnityEngine;

namespace NezlamnyiRubizh.Vehicles
{
    public sealed class VehicleAudio : MonoBehaviour
    {
        [SerializeField] private VehicleDriveController vehicle;
        [SerializeField] private AudioSource engine;
        [SerializeField] private AudioSource horn;
        [SerializeField] private NetworkVehicleWheelVisualSync wheelVisualSync;
        [SerializeField] private float idlePitch = 0.8f;
        [SerializeField] private float maxPitch = 2.1f;

        private void Awake()
        {
            if (vehicle == null) vehicle = GetComponentInParent<VehicleDriveController>();
            if (wheelVisualSync == null) wheelVisualSync = GetComponentInParent<NetworkVehicleWheelVisualSync>();
            if (engine != null)
            {
                engine.playOnAwake = false;
                engine.spatialBlend = 1f;
                engine.spatialize = true;
                engine.dopplerLevel = 0.2f;
                engine.minDistance = 8f;
                engine.maxDistance = 650f;
                engine.rolloffMode = AudioRolloffMode.Logarithmic;
                engine.Stop();
            }
            if (horn != null)
            {
                horn.playOnAwake = false;
                horn.spatialBlend = 1f;
                horn.spatialize = true;
                horn.minDistance = 12f;
                horn.maxDistance = 900f;
                horn.rolloffMode = AudioRolloffMode.Logarithmic;
            }
        }

        public void SetEngineRunning(bool running)
        {
            if (engine == null) return;
            if (running)
            {
                if (!engine.isPlaying) engine.Play();
            }
            else if (engine.isPlaying)
            {
                engine.Stop();
            }
        }

        private void Update()
        {
            if (vehicle == null || engine == null) return;
            float speed = Mathf.InverseLerp(0f, 150f, vehicle.SpeedKph);
            engine.pitch = Mathf.Lerp(idlePitch, maxPitch, speed);
            engine.volume = Mathf.Lerp(0.35f, 0.9f, speed);
        }

        public void Honk()
        {
            if (horn != null && !horn.isPlaying) horn.Play();
        }
    }
}
