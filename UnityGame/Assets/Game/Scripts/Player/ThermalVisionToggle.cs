using Unity.Netcode;
using UnityEngine;

namespace NezlamnyiRubizh.Player
{
    /// <summary>Owner-only thermal camera mode. Uses a replacement shader on supported renderers.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class ThermalVisionToggle : MonoBehaviour
    {
        [SerializeField] private Shader thermalShader;
        [SerializeField] private KeyCode keyboardToggle = KeyCode.V;
        [SerializeField] private bool showTouchButton = true;
        private Camera targetCamera;
        private Shader previousReplacement;
        private bool previousReplacementEnabled;
        private bool active;

        public bool IsActive => active;

        private void Awake()
        {
            targetCamera = GetComponent<Camera>();
            if (thermalShader == null) thermalShader = Shader.Find("NezlamnyiRubizh/ThermalVision");
        }

        private void Update()
        {
            if (Input.GetKeyDown(keyboardToggle)) SetActive(!active);
        }

        public void Toggle() => SetActive(!active);

        public void SetActive(bool enabled)
        {
            if (targetCamera == null) return;
            if (enabled && thermalShader == null)
            {
                Debug.LogWarning("Thermal vision shader is unavailable; thermal mode was not enabled.");
                return;
            }
            if (enabled == active) return;
            if (enabled)
            {
                previousReplacement = targetCamera.GetComponent<Camera>().GetReplacementShader(out previousReplacementEnabled);
                targetCamera.SetReplacementShader(thermalShader, "RenderType");
            }
            else
            {
                targetCamera.ResetReplacementShader();
                if (previousReplacementEnabled && previousReplacement != null)
                    targetCamera.SetReplacementShader(previousReplacement, "RenderType");
            }
            active = enabled;
        }

        private void OnGUI()
        {
            if (!showTouchButton || !targetCamera.isActiveAndEnabled) return;
            float width = Mathf.Clamp(Screen.width * 0.19f, 112f, 190f);
            float height = Mathf.Clamp(Screen.height * 0.075f, 48f, 72f);
            Rect button = new Rect(Screen.width - width - 22f, Screen.height - height - 100f, width, height);
            Color old = GUI.color;
            GUI.color = active ? new Color(0.18f, 0.72f, 0.62f, 0.96f) : new Color(0.08f, 0.10f, 0.12f, 0.86f);
            if (GUI.Button(button, active ? "ТЕПЛОВІЗОР: УВІМК." : "ТЕПЛОВІЗОР"))
                Toggle();
            GUI.color = old;
        }

        private void OnDisable()
        {
            if (active && targetCamera != null) targetCamera.ResetReplacementShader();
            active = false;
        }
    }
}
