using UnityEditor;
using UnityEngine;

namespace Hamster.Editor
{
    public static class RoundedRectGenerator
    {
        private const string OutputPath = "Assets/images/RoundedRect.png";
        private const int TextureSize = 128;
        private const int CornerRadius = 32;

        [MenuItem("Tools/Generate Rounded Rect Sprite")]
        public static void Generate()
        {
            var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false);
            var pixels = new Color32[TextureSize * TextureSize];

            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    pixels[y * TextureSize + x] = IsInsideRoundedRect(x, y)
                        ? new Color32(255, 255, 255, 255)
                        : new Color32(255, 255, 255, 0);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();

            System.IO.File.WriteAllBytes(OutputPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(OutputPath);

            // Set up 9-slice import settings
            var importer = (TextureImporter)AssetImporter.GetAtPath(OutputPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = true;

            int border = CornerRadius;
            importer.spriteBorder = new Vector4(border, border, border, border);

            importer.SaveAndReimport();
            Debug.Log($"Rounded rect sprite saved to {OutputPath}");
        }

        private static bool IsInsideRoundedRect(int x, int y)
        {
            int r = CornerRadius;
            int maxX = TextureSize - 1;
            int maxY = TextureSize - 1;

            // Corners: check distance from corner centre
            if (x < r && y < r)
                return Distance(x, y, r, r) <= r;
            if (x > maxX - r && y < r)
                return Distance(x, y, maxX - r, r) <= r;
            if (x < r && y > maxY - r)
                return Distance(x, y, r, maxY - r) <= r;
            if (x > maxX - r && y > maxY - r)
                return Distance(x, y, maxX - r, maxY - r) <= r;

            return true;
        }

        private static float Distance(int x, int y, int cx, int cy)
        {
            float dx = x - cx;
            float dy = y - cy;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }
    }
}
