#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NezlamnyiRubizh.EditorTools
{
    /// <summary>
    /// Applies the game's Android identity at build time so the launcher never
    /// inherits the default Unity/Godot branding.
    /// </summary>
    public sealed class AndroidBranding : IPreprocessBuildWithReport
    {
        public int callbackOrder => -1000;

        public void OnPreprocessBuild(BuildReport report)
        {
            PlayerSettings.productName = "Незламний рубіж";
            PlayerSettings.companyName = "Незламний рубіж";
            PlayerSettings.SetApplicationIdentifier(
                NamedBuildTarget.Android, "ua.nezlamnyi.rubizh");

            if (report.summary.platform != BuildTarget.Android)
                return;

            Texture2D icon = CreateLauncherIcon(512);
            PlayerSettings.SetIcons(
                NamedBuildTarget.Android,
                new[] { icon },
                IconKind.Application);
            Debug.Log("[AndroidBranding] Applied app name, package ID and custom launcher icon.");
        }

        private static Texture2D CreateLauncherIcon(int size)
        {
            var pixels = new Color32[size * size];
            Color32 navy = new Color32(12, 31, 49, 255);
            Color32 blue = new Color32(25, 91, 125, 255);
            Color32 gold = new Color32(255, 205, 55, 255);
            Color32 white = new Color32(245, 247, 242, 255);

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float nx = (x - size * .5f) / (size * .5f);
                float ny = (y - size * .5f) / (size * .5f);
                bool inside = nx * nx + ny * ny < .94f;
                pixels[y * size + x] = inside ? navy : new Color32(0, 0, 0, 0);

                // Subtle blue diagonal field.
                if (inside && nx + ny > -.35f)
                    pixels[y * size + x] = blue;
            }

            // Ukrainian shield silhouette.
            for (int y = 92; y <= 405; y++)
            {
                float t = (y - 92f) / 313f;
                float half = Mathf.Lerp(151f, 18f, t);
                float cx = size * .5f;
                for (int x = Mathf.CeilToInt(cx - half); x <= Mathf.FloorToInt(cx + half); x++)
                {
                    bool edge = x <= cx - half + 9 || x >= cx + half - 9 ||
                                y <= 101 || y >= 395;
                    if (edge)
                        pixels[y * size + x] = gold;
                }
            }

            // Trident: central stem, crown and three prongs.
            DrawLine(pixels, size, 256, 165, 256, 355, white, 17);
            DrawLine(pixels, size, 256, 350, 190, 292, gold, 17);
            DrawLine(pixels, size, 190, 292, 190, 220, gold, 17);
            DrawLine(pixels, size, 190, 220, 224, 253, gold, 17);
            DrawLine(pixels, size, 224, 253, 224, 188, gold, 17);
            DrawLine(pixels, size, 224, 188, 256, 224, gold, 17);
            DrawLine(pixels, size, 256, 224, 288, 188, gold, 17);
            DrawLine(pixels, size, 288, 188, 288, 253, gold, 17);
            DrawLine(pixels, size, 288, 253, 322, 220, gold, 17);
            DrawLine(pixels, size, 322, 220, 322, 292, gold, 17);
            DrawLine(pixels, size, 322, 292, 256, 350, gold, 17);

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static void DrawLine(Color32[] pixels, int size, int x0, int y0,
            int x1, int y1, Color32 color, int thickness)
        {
            int dx = Mathf.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dy = -Mathf.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
            int error = dx + dy;
            while (true)
            {
                for (int oy = -thickness / 2; oy <= thickness / 2; oy++)
                for (int ox = -thickness / 2; ox <= thickness / 2; ox++)
                {
                    int x = x0 + ox, y = y0 + oy;
                    if (x >= 0 && x < size && y >= 0 && y < size)
                        pixels[y * size + x] = color;
                }
                if (x0 == x1 && y0 == y1) break;
                int twice = 2 * error;
                if (twice >= dy) { error += dy; x0 += sx; }
                if (twice <= dx) { error += dx; y0 += sy; }
            }
        }
    }
}
#endif
