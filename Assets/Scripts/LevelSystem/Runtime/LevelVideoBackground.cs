using System.Collections;
using UnityEngine;
using UnityEngine.Video;

namespace LegoPuzzle.Runtime
{
    public enum BackgroundFitMode
    {
        [Tooltip("Повністю заповнює екран зі збереженням пропорцій (без чорних смуг)")]
        AspectFill,
        [Tooltip("Розтягує фон точно під розмір екрана (можливе легке спотворення пропорцій)")]
        Stretch,
        [Tooltip("Вміщує весь фон у межі екрана (можуть з'являтися смуги)")]
        AspectFit
    }

    /// <summary>
    /// Static level background image.
    /// Class name is kept so the Game scene and LevelLoader references stay valid.
    /// </summary>
    [ExecuteAlways]
    public class LevelVideoBackground : MonoBehaviour
    {
        private const string BackgroundMaterialResourcesPath = "Materials/LevelBackgroundMaterial";
        private const string QuadName = "VideoBackgroundQuad";
        private const string LegacyScrollRootName = "ScrollingBackgroundRoot";

        [Header("Зображення фону")]
        [Tooltip("Фонове зображення рівня. Якщо порожнє, береться Layered Blue Gradient Abstract Wallpaper")]
        [SerializeField] private Texture2D backgroundTexture;

        [Header("Вигляд та Масштабування")]
        [SerializeField] private BackgroundFitMode fitMode = BackgroundFitMode.AspectFill;

        [Tooltip("Колір/затемнення фону для кращого контрасту з блоками LEGO")]
        [SerializeField] private Color tintColor = Color.white;

        [SerializeField] private bool fadeInOnStart = true;
        [SerializeField] private float fadeInDuration = 0.35f;

        [Header("Позиціонування")]
        [SerializeField] private Camera targetCamera;

        [Tooltip("Відступ площини фону нижче рівня ігрового поля")]
        [SerializeField] private float depthBelowBoard = 1.5f;

        [Tooltip("Запас масштабування (1.05 = запас 5%, без щілин по краях)")]
        [SerializeField] private float paddingMultiplier = 1.05f;

        private LevelLoader levelLoader;
        private GameObject quadObject;
        private MeshRenderer quadRenderer;
        private Material backgroundMaterial;
        private Coroutine fadeInCoroutine;
        private bool isInitialized;

        public VideoPlayer Player => null;
        public RenderTexture TargetTexture => null;

        private void Awake()
        {
            if (targetCamera == null)
                targetCamera = Camera.main;

            SetupVideoBackground();
        }

        private void OnEnable()
        {
            if (!isInitialized)
                SetupVideoBackground();
            else if (Application.isPlaying && fadeInOnStart)
                StartPlayback();
        }

        private void Start()
        {
            if (Application.isPlaying)
                StartPlayback();
        }

        private void LateUpdate()
        {
            UpdateQuadTransform();
        }

        public void SetupVideoBackground()
        {
            EnsureTargetCamera();
            DisableLegacyVideoPlayback();
            RemoveLegacyScrollBackground();
            EnsureBackgroundTexture();
            EnsureBackgroundMaterial();
            EnsureBackgroundQuad();
            UpdateQuadTransform();
            isInitialized = true;
        }

        private void EnsureTargetCamera()
        {
            if (targetCamera == null)
                targetCamera = Camera.main;
        }

        private void DisableLegacyVideoPlayback()
        {
            VideoPlayer videoPlayer = GetComponent<VideoPlayer>();
            if (videoPlayer == null) return;

            if (videoPlayer.isPlaying)
                videoPlayer.Stop();
            videoPlayer.enabled = false;
        }

        private void RemoveLegacyScrollBackground()
        {
            Transform leftover = transform.Find(LegacyScrollRootName);
            if (leftover == null) return;

            if (Application.isPlaying) Destroy(leftover.gameObject);
            else DestroyImmediate(leftover.gameObject);
        }

        private void EnsureBackgroundTexture()
        {
            if (backgroundTexture != null) return;

            backgroundTexture = MenuWallpaperUtility.LoadTexture();
            if (backgroundTexture == null)
                Debug.LogWarning("[LevelBackground] Layered Blue Gradient Abstract Wallpaper missing.");
        }

        private void EnsureBackgroundMaterial()
        {
            if (backgroundMaterial == null)
            {
                Material source = Resources.Load<Material>(BackgroundMaterialResourcesPath);
                if (source != null)
                {
                    backgroundMaterial = new Material(source)
                    {
                        name = "LevelBackground_Runtime",
                        hideFlags = HideFlags.HideAndDontSave
                    };
                }
                else
                {
                    Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                    if (shader == null) shader = Shader.Find("Unlit/Texture");
                    if (shader == null) shader = Shader.Find("Sprites/Default");

                    backgroundMaterial = new Material(shader)
                    {
                        name = "LevelBackground_Runtime",
                        hideFlags = HideFlags.HideAndDontSave
                    };
                }
            }

            if (backgroundTexture != null)
            {
                backgroundMaterial.mainTexture = backgroundTexture;
                if (backgroundMaterial.HasProperty("_BaseMap"))
                    backgroundMaterial.SetTexture("_BaseMap", backgroundTexture);
                if (backgroundMaterial.HasProperty("_MainTex"))
                    backgroundMaterial.SetTexture("_MainTex", backgroundTexture);
            }

            backgroundMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Background;
            if (backgroundMaterial.HasProperty("_Surface"))
                backgroundMaterial.SetFloat("_Surface", 0f);
            if (backgroundMaterial.HasProperty("_ZWrite"))
                backgroundMaterial.SetFloat("_ZWrite", 1f);
            if (backgroundMaterial.HasProperty("_Cull"))
                backgroundMaterial.SetInt("_Cull", 0);

            Color initialColor = (fadeInOnStart && Application.isPlaying) ? Color.black : tintColor;
            ApplyMaterialColor(initialColor);
        }

        private void EnsureBackgroundQuad()
        {
            Transform existingChild = transform.Find(QuadName);
            if (existingChild != null)
                quadObject = existingChild.gameObject;

            if (quadObject == null)
            {
                quadObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
                quadObject.name = QuadName;
                quadObject.transform.SetParent(transform, false);

                Collider col = quadObject.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }
            }

            quadObject.SetActive(true);
            quadRenderer = quadObject.GetComponent<MeshRenderer>();
            if (quadRenderer != null)
            {
                quadRenderer.sharedMaterial = backgroundMaterial;
                quadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                quadRenderer.receiveShadows = false;
                quadRenderer.sortingOrder = -1000;
            }
        }

        public void StartPlayback()
        {
            if (fadeInOnStart && gameObject.activeInHierarchy && Application.isPlaying)
            {
                if (fadeInCoroutine != null) StopCoroutine(fadeInCoroutine);
                fadeInCoroutine = StartCoroutine(FadeInRoutine());
            }
            else
            {
                ApplyMaterialColor(tintColor);
            }
        }

        private IEnumerator FadeInRoutine()
        {
            if (backgroundMaterial == null) yield break;

            float elapsed = 0f;
            Color startColor = Color.black;
            ApplyMaterialColor(startColor);

            while (elapsed < fadeInDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, fadeInDuration));
                ApplyMaterialColor(Color.Lerp(startColor, tintColor, t));
                yield return null;
            }

            ApplyMaterialColor(tintColor);
        }

        private void ApplyMaterialColor(Color color)
        {
            if (backgroundMaterial == null) return;
            backgroundMaterial.color = color;
            if (backgroundMaterial.HasProperty("_BaseColor"))
                backgroundMaterial.SetColor("_BaseColor", color);
            if (backgroundMaterial.HasProperty("_Color"))
                backgroundMaterial.SetColor("_Color", color);
        }

        public void UpdateQuadTransform()
        {
            if (quadObject == null) return;
            EnsureTargetCamera();
            if (targetCamera == null) return;

            Vector3 camPos = targetCamera.transform.position;
            float aspect = (targetCamera.aspect > 0.01f)
                ? targetCamera.aspect
                : ((float)Screen.width / Mathf.Max(1, Screen.height));

            float visibleHeight;
            float visibleWidth;
            float dist;

            if (targetCamera.orthographic)
            {
                dist = Mathf.Max(5f, depthBelowBoard + 15f);
                visibleHeight = targetCamera.orthographicSize * 2f;
                visibleWidth = visibleHeight * aspect;
            }
            else
            {
                if (levelLoader == null)
                {
                    levelLoader = GetComponent<LevelLoader>();
                    if (levelLoader == null)
                        levelLoader = FindAnyObjectByType<LevelLoader>();
                }

                float boardY = (levelLoader != null) ? levelLoader.BoardBaseY : transform.position.y;
                float heightToBoard = Mathf.Max(0.5f, camPos.y - boardY);
                float cosAngle = Mathf.Max(0.1f, Vector3.Dot(-targetCamera.transform.forward, Vector3.down));
                dist = (heightToBoard + Mathf.Abs(depthBelowBoard)) / cosAngle;
                dist = Mathf.Clamp(dist, 5f, 150f);

                float fovRad = targetCamera.fieldOfView * Mathf.Deg2Rad;
                visibleHeight = 2f * dist * Mathf.Tan(fovRad * 0.5f);
                visibleWidth = visibleHeight * aspect;
            }

            float imageW = (backgroundTexture != null && backgroundTexture.width > 0) ? backgroundTexture.width : 941f;
            float imageH = (backgroundTexture != null && backgroundTexture.height > 0) ? backgroundTexture.height : 1672f;
            float imageAspect = imageW / imageH;

            float quadWidth;
            float quadHeight;

            switch (fitMode)
            {
                case BackgroundFitMode.Stretch:
                    quadWidth = visibleWidth;
                    quadHeight = visibleHeight;
                    break;

                case BackgroundFitMode.AspectFit:
                    if (aspect > imageAspect)
                    {
                        quadHeight = visibleHeight;
                        quadWidth = visibleHeight * imageAspect;
                    }
                    else
                    {
                        quadWidth = visibleWidth;
                        quadHeight = visibleWidth / imageAspect;
                    }
                    break;

                case BackgroundFitMode.AspectFill:
                default:
                    if (aspect > imageAspect)
                    {
                        quadWidth = visibleWidth;
                        quadHeight = visibleWidth / imageAspect;
                    }
                    else
                    {
                        quadHeight = visibleHeight;
                        quadWidth = visibleHeight * imageAspect;
                    }
                    break;
            }

            quadWidth *= paddingMultiplier;
            quadHeight *= paddingMultiplier;

            quadObject.transform.position = camPos + targetCamera.transform.forward * dist;
            quadObject.transform.rotation = targetCamera.transform.rotation;
            quadObject.transform.localScale = new Vector3(quadWidth, quadHeight, 1f);
        }

        public void SetTintColor(Color color)
        {
            tintColor = color;
            ApplyMaterialColor(tintColor);
        }

        public void SetFitMode(BackgroundFitMode mode)
        {
            fitMode = mode;
            UpdateQuadTransform();
        }

        private void OnDestroy()
        {
            if (backgroundMaterial != null)
            {
                if (Application.isPlaying) Destroy(backgroundMaterial);
                else DestroyImmediate(backgroundMaterial);
                backgroundMaterial = null;
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (backgroundMaterial != null)
                ApplyMaterialColor(tintColor);

            if (isInitialized)
                UpdateQuadTransform();
        }
#endif
    }
}
