using UnityEditor;
using UnityEngine;

namespace BelowTheSurface.Editor
{
    internal sealed class JournalBannerImporter : AssetPostprocessor
    {
        private void OnPostprocessTexture(Texture2D texture)
        {
            if (assetPath != "Assets/BelowTheSurface/UI/JournalBanner.png") return;

            // The supplied artwork has an opaque black matte. Fade near-black edge pixels.
            var pixels = texture.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                int peak = Mathf.Max(p.r, Mathf.Max(p.g, p.b));
                pixels[i].a = (byte)Mathf.Min(255, peak * 16);
            }
            if (texture.format == TextureFormat.RGB24)
                texture.Reinitialize(texture.width, texture.height, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
        }
    }
}
