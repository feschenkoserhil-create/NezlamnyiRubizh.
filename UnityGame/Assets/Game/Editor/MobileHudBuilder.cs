#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using NezlamnyiRubizh.Player;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>Authors the Android on-screen controls as ordinary scene UI objects.</summary>
    public static class MobileHudBuilder
    {
        public static void Build()
        {
            GameObject old = GameObject.Find("ANDROID_TOUCH_CONTROLS");
            if (old != null) Object.DestroyImmediate(old);

            var eventSystem = Object.FindFirstObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                var es = new GameObject("EVENT SYSTEM");
                eventSystem = es.AddComponent<EventSystem>();
            }

            // Scenes may already contain an EventSystem with the legacy input
            // module. The project uses the new Input System, so make the HUD
            // usable on Android regardless of which EventSystem was present.
            StandaloneInputModule legacyModule =
                eventSystem.GetComponent<StandaloneInputModule>();
            if (legacyModule != null)
                Object.DestroyImmediate(legacyModule);

            if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
                eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();

            var canvasObject = new GameObject("ANDROID_TOUCH_CONTROLS",
                typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // The transparent right-side surface turns finger drags into camera movement.
            GameObject look = MakeImage("CAMERA LOOK AREA", canvasObject.transform,
                new Vector2(0.42f, 0.12f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.006f));
            look.AddComponent<CameraLookTouchArea>();

            GameObject joystick = MakeImage("MOVEMENT JOYSTICK", canvasObject.transform,
                Vector2.zero, Vector2.zero, new Vector2(164f, 166f),
                new Vector2(210f, 210f), new Color(0.08f, 0.10f, 0.10f, 0.52f));
            RectTransform joystickRect = joystick.GetComponent<RectTransform>();
            var handleObject = MakeImage("JOYSTICK HANDLE", joystick.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(82f, 82f), new Color(0.72f, 0.78f, 0.72f, 0.72f));
            var stick = joystick.AddComponent<VirtualJoystick>();
            SetObject(stick, "background", joystickRect);
            SetObject(stick, "handle", handleObject.GetComponent<RectTransform>());

            AddAction(canvas.transform, "СПРИНТ", TouchAction.Sprint,
                new Vector2(1f, 0f), new Vector2(-315f, 300f));
            AddAction(canvas.transform, "СТРИБОК", TouchAction.Jump,
                new Vector2(1f, 0f), new Vector2(-150f, 320f));
            AddAction(canvas.transform, "◀ НАКЛІН", TouchAction.LeanLeft,
                new Vector2(1f, 0f), new Vector2(-630f, 300f));
            AddAction(canvas.transform, "НАКЛІН ▶", TouchAction.LeanRight,
                new Vector2(1f, 0f), new Vector2(-470f, 300f));
            AddAction(canvas.transform, "З КОЛІНА", TouchAction.Kneel,
                new Vector2(1f, 0f), new Vector2(-630f, 455f));
            AddAction(canvas.transform, "ПРИСІСТИ", TouchAction.Crouch,
                new Vector2(1f, 0f), new Vector2(-470f, 455f));
            AddAction(canvas.transform, "ЛЕЖАТИ", TouchAction.Prone,
                new Vector2(1f, 0f), new Vector2(-310f, 455f));
            AddWeapon(canvas.transform, "ВОГОНЬ", WeaponTouchAction.Fire,
                new Vector2(1f, 0f), new Vector2(-155f, 160f), new Vector2(132f, 132f));
            AddWeapon(canvas.transform, "ЗАРЯДИТИ", WeaponTouchAction.Reload,
                new Vector2(1f, 0f), new Vector2(-315f, 145f), new Vector2(112f, 112f));
            AddAim(canvas.transform, "ПРИЦІЛ", new Vector2(1f, 0f),
                new Vector2(-470f, 145f));
            AddCameraViewToggle(canvas.transform, new Vector2(1f, 0f),
                new Vector2(-625f, 145f));
            AddRadio(canvas.transform, "РАЦІЯ",
                new Vector2(1f, 1f), new Vector2(-145f, -145f));
            AddWeaponSelect(canvas.transform, "АВТОМАТ", NezlamnyiRubizh.Combat.InfantryWeaponClass.AssaultRifle,
                new Vector2(1f, 1f), new Vector2(-145f, -285f));
            AddWeaponSelect(canvas.transform, "DMR", NezlamnyiRubizh.Combat.InfantryWeaponClass.Marksman,
                new Vector2(1f, 1f), new Vector2(-275f, -285f));
            AddWeaponSelect(canvas.transform, "ДРОБОВИК", NezlamnyiRubizh.Combat.InfantryWeaponClass.Shotgun,
                new Vector2(1f, 1f), new Vector2(-405f, -285f));
            AddWeaponSelect(canvas.transform, "ПМ", NezlamnyiRubizh.Combat.InfantryWeaponClass.MakarovPM,
                new Vector2(1f, 1f), new Vector2(-535f, -285f));

            GameObject vehicleGroup = new GameObject("VEHICLE_CONTROLS",
                typeof(RectTransform), typeof(CanvasGroup));
            vehicleGroup.transform.SetParent(canvas.transform, false);
            RectTransform vehicleRect = vehicleGroup.GetComponent<RectTransform>();
            vehicleRect.anchorMin = Vector2.zero;
            vehicleRect.anchorMax = Vector2.one;
            vehicleRect.offsetMin = Vector2.zero;
            vehicleRect.offsetMax = Vector2.zero;
            CanvasGroup vehicleCanvasGroup = vehicleGroup.GetComponent<CanvasGroup>();
            vehicleCanvasGroup.alpha = 0f;
            vehicleCanvasGroup.interactable = false;
            vehicleCanvasGroup.blocksRaycasts = false;

            AddVehicle(vehicleGroup.transform, "ГАЗ", VehicleTouchAction.Accelerate,
                new Vector2(1f, 0f), new Vector2(-155f, 165f));
            AddVehicle(vehicleGroup.transform, "ЗАДНІЙ ХІД", VehicleTouchAction.Reverse,
                new Vector2(1f, 0f), new Vector2(-315f, 165f));
            AddVehicle(vehicleGroup.transform, "ЛІВО", VehicleTouchAction.SteerLeft,
                new Vector2(1f, 0f), new Vector2(-315f, 310f));
            AddVehicle(vehicleGroup.transform, "ПРАВО", VehicleTouchAction.SteerRight,
                new Vector2(1f, 0f), new Vector2(-155f, 310f));
            AddVehicle(vehicleGroup.transform, "ГАЛЬМО", VehicleTouchAction.Brake,
                new Vector2(1f, 0f), new Vector2(-475f, 165f));
            AddVehicle(vehicleGroup.transform, "РУЧНИК", VehicleTouchAction.Handbrake,
                new Vector2(1f, 0f), new Vector2(-475f, 310f));
            AddVehicle(vehicleGroup.transform, "СИГНАЛ", VehicleTouchAction.Horn,
                new Vector2(1f, 0f), new Vector2(-155f, 455f));
            AddVehicle(vehicleGroup.transform, "СІСТИ / ВИЙТИ", VehicleTouchAction.EnterOrExit,
                new Vector2(1f, 0f), new Vector2(-315f, 455f));


            GameObject helicopterGroup = new GameObject("HELICOPTER_CONTROLS",
                typeof(RectTransform), typeof(CanvasGroup));
            helicopterGroup.transform.SetParent(canvas.transform, false);
            RectTransform helicopterRect = helicopterGroup.GetComponent<RectTransform>();
            helicopterRect.anchorMin = Vector2.zero;
            helicopterRect.anchorMax = Vector2.one;
            helicopterRect.offsetMin = Vector2.zero;
            helicopterRect.offsetMax = Vector2.zero;
            CanvasGroup helicopterCanvasGroup = helicopterGroup.GetComponent<CanvasGroup>();
            helicopterCanvasGroup.alpha = 0f;
            helicopterCanvasGroup.interactable = false;
            helicopterCanvasGroup.blocksRaycasts = false;

            AddHelicopter(helicopterGroup.transform, "НАБІР ВИСОТИ", HelicopterTouchAction.Climb,
                new Vector2(1f, 0f), new Vector2(-155f, 165f));
            AddHelicopter(helicopterGroup.transform, "ЗНИЖЕННЯ", HelicopterTouchAction.Descend,
                new Vector2(1f, 0f), new Vector2(-315f, 165f));
            AddHelicopter(helicopterGroup.transform, "ВПЕРЕД", HelicopterTouchAction.Forward,
                new Vector2(1f, 0f), new Vector2(-155f, 310f));
            AddHelicopter(helicopterGroup.transform, "НАЗАД", HelicopterTouchAction.Backward,
                new Vector2(1f, 0f), new Vector2(-315f, 310f));
            AddHelicopter(helicopterGroup.transform, "ПОВОРОТ ЛІВО", HelicopterTouchAction.YawLeft,
                new Vector2(1f, 0f), new Vector2(-475f, 165f));
            AddHelicopter(helicopterGroup.transform, "ПОВОРОТ ПРАВО", HelicopterTouchAction.YawRight,
                new Vector2(1f, 0f), new Vector2(-635f, 165f));
            AddHelicopter(helicopterGroup.transform, "КРЕН ЛІВО", HelicopterTouchAction.BankLeft,
                new Vector2(1f, 0f), new Vector2(-475f, 310f));
            AddHelicopter(helicopterGroup.transform, "КРЕН ПРАВО", HelicopterTouchAction.BankRight,
                new Vector2(1f, 0f), new Vector2(-635f, 310f));
            AddHelicopter(helicopterGroup.transform, "СІСТИ / ВИЙТИ", HelicopterTouchAction.EnterOrExit,
                new Vector2(1f, 0f), new Vector2(-155f, 455f));

            NetworkVehicleTouchHud visibility = canvasObject.AddComponent<NetworkVehicleTouchHud>();
            SetObject(visibility, "controls", vehicleCanvasGroup);
            SetObject(visibility, "helicopterControls", helicopterCanvasGroup);
            canvasObject.AddComponent<NezlamnyiRubizh.UI.FrontlineCampaignHud>();
            canvasObject.AddComponent<NezlamnyiRubizh.UI.NearbySectorHud>();
            canvasObject.AddComponent<NezlamnyiRubizh.UI.SquadRosterHud>();
            EditorUtility.SetDirty(canvasObject);
        }

        private static void AddHelicopter(Transform parent, string label,
            HelicopterTouchAction action, Vector2 anchor, Vector2 position)
        {
            GameObject go = MakeImage("HELI " + label, parent, anchor, anchor, position,
                new Vector2(126f, 104f), new Color(0.12f, 0.20f, 0.17f, 0.82f));
            HelicopterTouchButton button = go.AddComponent<HelicopterTouchButton>();
            var so = new SerializedObject(button);
            so.FindProperty("action").enumValueIndex = (int)action;
            so.ApplyModifiedPropertiesWithoutUndo();
            AddLabel(go.transform, label);
        }

        private static void AddAction(Transform parent, string label, TouchAction action,
            Vector2 anchor, Vector2 position)
        {
            GameObject go = MakeImage(label, parent, anchor, anchor, position,
                new Vector2(112f, 112f), new Color(0.10f, 0.15f, 0.13f, 0.60f));
            TouchActionButton button = go.AddComponent<TouchActionButton>();
            var so = new SerializedObject(button);
            so.FindProperty("action").enumValueIndex = (int)action;
            so.ApplyModifiedPropertiesWithoutUndo();
            AddLabel(go.transform, label);
        }

        private static void AddWeapon(Transform parent, string label, WeaponTouchAction action,
            Vector2 anchor, Vector2 position, Vector2 size)
        {
            GameObject go = MakeImage(label, parent, anchor, anchor, position, size,
                action == WeaponTouchAction.Fire
                    ? new Color(0.45f, 0.12f, 0.10f, 0.68f)
                    : new Color(0.12f, 0.16f, 0.18f, 0.68f));
            TouchWeaponButton button = go.AddComponent<TouchWeaponButton>();
            var so = new SerializedObject(button);
            so.FindProperty("action").enumValueIndex = (int)action;
            so.ApplyModifiedPropertiesWithoutUndo();
            AddLabel(go.transform, label);
        }


        private static void AddWeaponSelect(Transform parent, string label,
            NezlamnyiRubizh.Combat.InfantryWeaponClass weaponClass,
            Vector2 anchor, Vector2 position)
        {
            GameObject go = MakeImage("ВИБІР ЗБРОЇ " + label, parent, anchor, anchor, position,
                new Vector2(118f, 78f), new Color(0.12f, 0.18f, 0.15f, 0.78f));
            TouchWeaponSelectButton button = go.AddComponent<TouchWeaponSelectButton>();
            var so = new SerializedObject(button);
            so.FindProperty("weaponClass").enumValueIndex = (int)weaponClass;
            so.ApplyModifiedPropertiesWithoutUndo();
            AddLabel(go.transform, label);
        }

        private static void AddVehicle(Transform parent, string label, VehicleTouchAction action,
            Vector2 anchor, Vector2 position)
        {
            GameObject go = MakeImage(label, parent, anchor, anchor, position,
                new Vector2(116f, 104f), new Color(0.16f, 0.20f, 0.22f, 0.76f));
            VehicleTouchButton button = go.AddComponent<VehicleTouchButton>();
            var so = new SerializedObject(button);
            so.FindProperty("action").enumValueIndex = (int)action;
            so.ApplyModifiedPropertiesWithoutUndo();
            AddLabel(go.transform, label);
        }


        private static void AddAim(Transform parent, string label, Vector2 anchor, Vector2 position)
        {
            GameObject go = MakeImage(label, parent, anchor, anchor, position,
                new Vector2(112f, 112f), new Color(0.18f, 0.24f, 0.17f, 0.72f));
            go.AddComponent<TouchAimButton>();
            AddLabel(go.transform, label);
        }

        private static void AddCameraViewToggle(Transform parent, Vector2 anchor, Vector2 position)
        {
            GameObject go = MakeImage("ПЕРША / ТРЕТЯ ОСОБА", parent, anchor, anchor, position,
                new Vector2(132f, 112f), new Color(0.16f, 0.22f, 0.30f, 0.78f));
            go.AddComponent<TouchCameraViewButton>();
            AddLabel(go.transform, "3-ТЯ ОСОБА");
        }

        private static void AddRadio(Transform parent, string label, Vector2 anchor, Vector2 position)
        {
            GameObject go = MakeImage(label, parent, anchor, anchor, position,
                new Vector2(112f, 112f), new Color(0.10f, 0.20f, 0.32f, 0.72f));
            go.AddComponent<TouchRadioButton>();
            AddLabel(go.transform, label);
        }

        private static GameObject MakeImage(string name, Transform parent,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            Image image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = true;
            return go;
        }

        private static void AddLabel(Transform parent, string value)
        {
            var label = new GameObject("LABEL", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            label.transform.SetParent(parent, false);
            RectTransform rect = label.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(5f, 5f);
            rect.offsetMax = new Vector2(-5f, -5f);
            Text text = label.GetComponent<Text>();
            text.text = value;
            text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.fontSize = 22;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
        }

        private static void SetObject(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(property).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
#endif
