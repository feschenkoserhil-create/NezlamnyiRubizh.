using UnityEngine;

namespace NezlamnyiRubizh.Platform
{
    /// <summary>
    /// Forces the Android game into the landscape layout expected by a
    /// third-person mobile shooter (PUBG-style controls).
    /// </summary>
    public static class AndroidLandscapeBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyLandscapeMode()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
#endif
        }
    }
}
