using UnityEditor;
using UnityEngine;

namespace ClassAndClan.EditorTools
{
    // Keep the supplied artwork intact on disk. Import its white matte as
    // transparency, retaining the antialiased silhouette over ruled paper.
    public class GameLogoImport : AssetPostprocessor
    {
        const string LogoPath = "Assets/UI/Images/ClassAndClanLineArt.png";
        void OnPreprocessTexture()
        {
            if (assetPath != LogoPath) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 2048;
        }

        void OnPostprocessTexture(Texture2D texture)
        {
            if (assetPath != LogoPath) return;
            var source = texture.GetPixels32();
            int width = texture.width, height = texture.height;
            int left = width, right = 0, bottom = height, top = 0;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    var c = source[y * width + x];
                    if (c.r > 250 && c.g > 250 && c.b > 250) continue;
                    left = Mathf.Min(left, x); right = Mathf.Max(right, x);
                    bottom = Mathf.Min(bottom, y); top = Mathf.Max(top, y);
                }
            if (right < left || top < bottom) return;
            int w = right - left + 1, h = top - bottom + 1;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = source[(y + bottom) * width + x + left];
                    byte alpha = (byte)((255 - Mathf.Min(c.r, c.g, c.b)) * c.a / 255);
                    pixels[y * w + x] = new Color32(15, 23, 42, alpha);
                }
            texture.Reinitialize(w, h);
            texture.SetPixels32(pixels);
            texture.Apply();
        }
    }
}
