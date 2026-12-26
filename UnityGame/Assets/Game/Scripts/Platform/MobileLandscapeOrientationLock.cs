using UnityEngine;

namespace NezlamnyiRubizh.Platform
{
    /// <summary>
    /// Keeps the Android tactical game in landscape while allowing both landscape
    /// rotations. Portrait rotation is explicitly disabled at runtime.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MobileLandscapeOrientationLock : MonoBehaviour
    {
        private void Awake()
        {
            ApplyLandscapeOnly();
        }

        private void OnEnable()
        {
            ApplyLandscapeOnly();
        }

        private static void ApplyLandscapeOnly()
        {
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.AutoRotation;
        }
    }
}
