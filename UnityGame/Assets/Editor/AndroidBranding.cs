#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>Applies the game's Android identity and soldier launcher icon.</summary>
    public sealed class AndroidBranding : IPreprocessBuildWithReport
    {
        public int callbackOrder => -1000;
        private const string LauncherIconPath = "Assets/Editor/AndroidLauncherIcon.jpg";

        public void OnPreprocessBuild(BuildReport report)
        {
            PlayerSettings.productName = "Незламний рубіж";
            PlayerSettings.companyName = "Незламний рубіж";
            PlayerSettings.SetApplicationIdentifier(
                NamedBuildTarget.Android, "ua.nezlamnyi.rubizh");

            // The game is designed for landscape mobile controls only.
            // Disable portrait autorotation in Unity as well as the Android activity manifest.
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;

            if (report.summary.platform != BuildTarget.Android)
                return;

            Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(LauncherIconPath);
            if (icon == null)
                throw new BuildFailedException(
                    "[AndroidBranding] Missing soldier launcher icon: " + LauncherIconPath);

            PlayerSettings.SetIcons(
                NamedBuildTarget.Android,
                new[] { icon },
                IconKind.Application);
            Debug.Log("[AndroidBranding] Applied soldier launcher icon and Android identity.");
        }
    }
}
#endif
