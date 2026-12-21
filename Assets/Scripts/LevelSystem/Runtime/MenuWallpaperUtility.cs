using UnityEngine;
using UnityEngine.UI;

namespace LegoPuzzle.Runtime
{
    /// <summary>
    /// Shared menu wallpaper (Layered Blue Gradient) for Menu, shop, and slot overlays.
    /// </summary>
    public static class MenuWallpaperUtility
    {
        public const string ResourcesTexturePath = "Sprites/LevelBackground";
        private const string EditorTexturePath = "Assets/Sprites/Layered Blue Gradient Abstract Wallpaper.png";

        private static Texture2D cachedTexture;

        public static Texture2D LoadTexture()
        {
            if (cachedTexture != null) return cachedTexture;

            cachedTexture = Resources.Load<Texture2D>(ResourcesTexturePath);
#if UNITY_EDITOR
            if (cachedTexture == null)
                cachedTexture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Sprites/LevelBackground.png");
            if (cachedTexture == null)
                cachedTexture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(EditorTexturePath);
#endif
            return cachedTexture;
        }

        public static float GetAspectRatio(float fallback = 9f / 16f)
        {
            Texture2D tex = LoadTexture();
            if (tex != null && tex.width > 0 && tex.height > 0)
                return (float)tex.width / tex.height;
            return fallback;
        }

        public static void ApplyToRawImage(RawImage rawImage, AspectRatioFitter fitter = null)
        {
            if (rawImage == null) return;

            Texture2D tex = LoadTexture();
            if (tex != null)
            {
                rawImage.texture = tex;
                rawImage.uvRect = new Rect(0f, 0f, 1f, 1f);
            }

            rawImage.color = Color.white;

            if (fitter != null)
            {
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fitter.aspectRatio = GetAspectRatio();
            }
        }

        public static void DisableVideoPlayback(MonoBehaviour host)
        {
            if (host == null) return;

            var videoPlayer = host.GetComponent<UnityEngine.Video.VideoPlayer>();
            if (videoPlayer == null) return;

            if (videoPlayer.isPlaying)
                videoPlayer.Stop();
            videoPlayer.enabled = false;
        }
    }
}