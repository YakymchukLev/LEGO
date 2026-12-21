using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LegoPuzzle.Runtime
{
    /// <summary>
    /// Menu city explore mode. UI is authored in the Menu scene.
    /// Camera pan uses direct mouse/touch Input (not UI drag handlers).
    /// </summary>
    public class MenuCityExploreController : MonoBehaviour
    {
        public const string ExploreButtonName = "CityExploreButton";
        public const string ExitButtonName = "CityExploreExitButton";
        public const string OverlayName = "CityExploreOverlay";

        private enum SlideDir
        {
            Left,
            Right,
            Down
        }

        private sealed class ChromeSlide
        {
            public RectTransform Rect;
            public Vector2 Home;
            public SlideDir Dir;
        }

        [Header("Scene refs (authored)")]
        [SerializeField] private Button exploreButton;
        [SerializeField] private Button exitButton;
        [SerializeField] private GameObject overlayRoot;
        [SerializeField] private CityExploreDragCatcher dragCatcher;
        [SerializeField] private MenuCityCameraRig cameraRig;

        [Header("Chrome that slides away")]
        [SerializeField] private RectTransform[] slideLeft;
        [SerializeField] private RectTransform[] slideRight;
        [SerializeField] private RectTransform[] slideDown;

        [Header("Motion")]
        [SerializeField] private float slideDuration = 0.38f;
        [SerializeField] private float slideExtraPadding = 80f;

        private readonly List<ChromeSlide> chrome = new List<ChromeSlide>(16);
        private Canvas menuCanvas;
        private RectTransform canvasRect;
        private RectTransform exitRect;
        private Vector2 exitHome;
        private bool exitHomeCaptured;
        private Coroutine slideRoutine;
        private bool exploreActive;
        private bool appliedSavedPose;
        private bool homesCaptured;
        private bool transitioning;
        private bool pointerDragging;
        private Vector2 lastPointerPos;
        private int activeTouchId = -1;

        public bool IsExploreActive => exploreActive;

        private void Awake()
        {
            Initialize();
        }

        private void Update()
        {
            TickDirectPanInput();
        }

        private void OnApplicationPause(bool pause)
        {
            if (pause)
                PersistFocus();
        }

        private void OnApplicationQuit()
        {
            PersistFocus();
        }

        private void OnDestroy()
        {
            if (exploreButton != null)
                exploreButton.onClick.RemoveListener(EnterExploreMode);
            if (exitButton != null)
                exitButton.onClick.RemoveListener(ExitExploreMode);
        }

        public void Initialize()
        {
            menuCanvas = GetComponent<Canvas>();
            if (menuCanvas == null)
                menuCanvas = GetComponentInParent<Canvas>();
            if (menuCanvas == null)
                return;

            canvasRect = menuCanvas.transform as RectTransform;

            if (GameObject.Find(MenuCityCameraRig.CityRootName) == null)
                return;

            ResolveSceneRefs();
            EnsureCameraRig();
            BuildChromeList();
            CaptureHomesIfNeeded();
            WireButtons();
            if (cameraRig != null)
                cameraRig.ShowMenuOverview(instant: true);

            if (overlayRoot != null)
                overlayRoot.SetActive(false);
            if (exploreButton != null)
                exploreButton.gameObject.SetActive(true);

            CaptureExitHomeIfNeeded();
            PlaceExitOffscreen();

            ResetChromeToHome(interactive: true);
            EnsureBalanceWidgetsVisible();
            SetCityUpgradeButtonsVisible(exploreActive);
        }

        private void ResolveSceneRefs()
        {
            Transform canvasTr = menuCanvas.transform;

            if (exploreButton == null)
            {
                Transform t = FindDeepChild(canvasTr, ExploreButtonName);
                if (t != null) exploreButton = t.GetComponent<Button>();
            }

            if (overlayRoot == null)
            {
                Transform t = FindDeepChild(canvasTr, OverlayName);
                if (t != null) overlayRoot = t.gameObject;
            }

            if (exitButton == null && overlayRoot != null)
            {
                Transform t = overlayRoot.transform.Find(ExitButtonName);
                if (t != null) exitButton = t.GetComponent<Button>();
            }

            exitRect = exitButton != null ? exitButton.transform as RectTransform : null;

            if (dragCatcher == null && overlayRoot != null)
                dragCatcher = overlayRoot.GetComponentInChildren<CityExploreDragCatcher>(true);

            // DragCatcher must never block clicks; pan uses Input directly.
            if (dragCatcher != null)
            {
                Image img = dragCatcher.GetComponent<Image>();
                if (img != null)
                    img.raycastTarget = false;
            }
        }

        private void EnsureCameraRig()
        {
            if (cameraRig != null)
            {
                Camera owned = cameraRig.GetComponent<Camera>();
                if (owned != null)
                    cameraRig.Bind(owned);
                return;
            }

            Camera cam = Camera.main;
            if (cam == null)
                cam = SceneLookup.Find<Camera>();
            cameraRig = MenuCityCameraRig.EnsureOn(cam);
        }

        private static void ApplyExploreButtonSpriteProportions(Button button)
        {
            if (button == null) return;

            Image img = button.GetComponent<Image>();
            if (img == null) return;

            img.preserveAspect = true;
            img.type = Image.Type.Simple;
        }

        private void WireButtons()
        {
            if (exploreButton != null)
            {
                ApplyExploreButtonSpriteProportions(exploreButton);

                exploreButton.onClick.RemoveListener(EnterExploreMode);
                exploreButton.onClick.AddListener(EnterExploreMode);
            }

            if (exitButton != null)
            {
                exitButton.onClick.RemoveListener(ExitExploreMode);
                exitButton.onClick.AddListener(ExitExploreMode);
            }

            if (dragCatcher != null)
                dragCatcher.Bind(this);
        }

        private void BuildChromeList()
        {
            chrome.Clear();
            AddSlides(slideLeft, SlideDir.Left);
            AddSlides(slideRight, SlideDir.Right);
            AddSlides(slideDown, SlideDir.Down);

            if (exploreButton != null)
                AddSlide(exploreButton.transform as RectTransform, SlideDir.Left);
        }

        private void AddSlides(RectTransform[] list, SlideDir dir)
        {
            if (list == null) return;
            for (int i = 0; i < list.Length; i++)
                AddSlide(list[i], dir);
        }

        private void AddSlide(RectTransform rt, SlideDir dir)
        {
            if (rt == null) return;
            // Balance widgets stay visible in CITY and in the menu — never chrome-slide them.
            if (IsBalanceWidget(rt))
                return;

            for (int i = 0; i < chrome.Count; i++)
            {
                if (chrome[i].Rect == rt) return;
            }

            chrome.Add(new ChromeSlide
            {
                Rect = rt,
                Home = ResolveHomePosition(rt),
                Dir = dir
            });
        }

        private void CaptureHomesIfNeeded()
        {
            if (homesCaptured) return;
            for (int i = 0; i < chrome.Count; i++)
            {
                if (chrome[i].Rect != null)
                    chrome[i].Home = ResolveHomePosition(chrome[i].Rect);
            }

            homesCaptured = true;
        }

        private static bool IsBalanceWidget(RectTransform rt)
        {
            if (rt == null) return false;
            string n = rt.name;
            return n == "HeartsWidget" || n == "CoinsWidget" || n == "GemsWidget";
        }

        private static Vector2 ResolveHomePosition(RectTransform rt)
        {
            if (rt == null) return Vector2.zero;
            if (MenuBalanceSlideIn.TryGetRestPosition(rt, out Vector2 rest))
                return rest;
            return rt.anchoredPosition;
        }

        /// <summary>
        /// Keeps coins/gems/hearts on-screen for both menu and CITY explore.
        /// </summary>
        private static void EnsureBalanceWidgetsVisible()
        {
            EnsureBalanceWidgetVisible("HeartsWidget");
            EnsureBalanceWidgetVisible("CoinsWidget");
            EnsureBalanceWidgetVisible("GemsWidget");
        }

        private static void EnsureBalanceWidgetVisible(string name)
        {
            RectTransform rt = null;
            var transforms = FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < transforms.Length; i++)
            {
                RectTransform candidate = transforms[i];
                if (candidate == null || candidate.name != name) continue;
                if (!candidate.gameObject.scene.IsValid()) continue;
                rt = candidate;
                break;
            }

            if (rt == null) return;

            if (!rt.gameObject.activeSelf)
                rt.gameObject.SetActive(true);

            if (MenuBalanceSlideIn.TryGetRestPosition(rt, out Vector2 rest))
                rt.anchoredPosition = rest;
        }

        private void ApplySavedPoseOnce()
        {
            if (appliedSavedPose || cameraRig == null) return;
            appliedSavedPose = true;

            var save = SaveDataService.Instance != null ? SaveDataService.Instance.Data : null;
            if (save != null && save.menuCityCamHasSaved)
                cameraRig.SetFocusFromSaveOrDefault(true, save.menuCityCamFocusX, save.menuCityCamFocusZ);
        }

        public void EnterExploreMode()
        {
            if (exploreActive || transitioning) return;

            if (GameSettingsManager.HasInstance)
                GameSettingsManager.Instance.PlayClickSound();

            EnsureCameraRig();
            if (cameraRig == null) return;

            CaptureHomesIfNeeded();

            var save = SaveDataService.Instance != null ? SaveDataService.Instance.Data : null;
            bool hasSaved = save != null && save.menuCityCamHasSaved;
            Vector3 focus;
            if (hasSaved)
                focus = new Vector3(save.menuCityCamFocusX, 0f, save.menuCityCamFocusZ);
            else if (cameraRig.HasBounds)
                focus = cameraRig.FocusPoint;
            else
                focus = Vector3.zero;
            cameraRig.MoveToExploreFocus(focus, instant: false);

            if (slideRoutine != null)
                StopCoroutine(slideRoutine);
            slideRoutine = StartCoroutine(EnterRoutine());
        }

        public void ExitExploreMode()
        {
            if (!exploreActive || transitioning) return;

            if (GameSettingsManager.HasInstance)
                GameSettingsManager.Instance.PlayClickSound();

            StopPointerDrag(persist: true);

            if (cameraRig != null)
                cameraRig.SetPanEnabled(false);

            PersistFocus();
            if (cameraRig != null)
                cameraRig.ShowMenuOverview(instant: false);

            if (slideRoutine != null)
                StopCoroutine(slideRoutine);
            slideRoutine = StartCoroutine(ExitRoutine());
        }

        private IEnumerator EnterRoutine()
        {
            transitioning = true;
            exploreActive = true;
            SetChromeInteractable(false);
            StopPointerDrag(persist: false);

            if (overlayRoot != null)
                overlayRoot.SetActive(false);

            yield return AnimateChrome(toOffscreen: true);
            EnsureBalanceWidgetsVisible();
            SetCityUpgradeButtonsVisible(true);

            if (overlayRoot != null)
            {
                PlaceExitOffscreen();
                overlayRoot.SetActive(true);
            }

            // Slide exit button in from the right after chrome is gone.
            yield return AnimateExitButton(toVisible: true);

            if (cameraRig != null)
                cameraRig.SetPanEnabled(true);

            transitioning = false;
            slideRoutine = null;
        }

        private IEnumerator ExitRoutine()
        {
            transitioning = true;
            StopPointerDrag(persist: false);
            CityUpgradeConfirmPanel.HideIfOpen();
            SetCityUpgradeButtonsVisible(false);

            // Slide exit out first, then bring menu chrome back.
            if (overlayRoot != null && overlayRoot.activeSelf)
                yield return AnimateExitButton(toVisible: false);

            if (overlayRoot != null)
                overlayRoot.SetActive(false);

            for (int i = 0; i < chrome.Count; i++)
            {
                if (chrome[i].Rect != null && !chrome[i].Rect.gameObject.activeSelf)
                    chrome[i].Rect.gameObject.SetActive(true);
            }

            yield return AnimateChrome(toOffscreen: false);
            SetChromeInteractable(true);
            EnsureBalanceWidgetsVisible();

            exploreActive = false;
            transitioning = false;
            slideRoutine = null;
        }

        private void TickDirectPanInput()
        {
            if (!exploreActive || transitioning || cameraRig == null || !cameraRig.IsPanEnabled)
            {
                if (pointerDragging)
                    StopPointerDrag(persist: false);
                return;
            }

            // Prefer touch when present; otherwise mouse.
            if (Input.touchCount > 0)
            {
                Touch touch = default;
                bool found = false;

                if (activeTouchId >= 0)
                {
                    for (int i = 0; i < Input.touchCount; i++)
                    {
                        Touch t = Input.GetTouch(i);
                        if (t.fingerId == activeTouchId)
                        {
                            touch = t;
                            found = true;
                            break;
                        }
                    }
                }

                if (!found)
                {
                    touch = Input.GetTouch(0);
                    found = true;
                }

                if (!found) return;

                Vector2 pos = touch.position;
                switch (touch.phase)
                {
                    case TouchPhase.Began:
                        TryBeginPointerDrag(pos, touch.fingerId);
                        break;
                    case TouchPhase.Moved:
                    case TouchPhase.Stationary:
                        ContinuePointerDrag(pos);
                        break;
                    case TouchPhase.Ended:
                    case TouchPhase.Canceled:
                        if (pointerDragging && touch.fingerId == activeTouchId)
                            StopPointerDrag(persist: true);
                        break;
                }

                return;
            }

            activeTouchId = -1;
            Vector2 mouse = Input.mousePosition;
            if (Input.GetMouseButtonDown(0))
                TryBeginPointerDrag(mouse, -1);
            else if (Input.GetMouseButton(0))
                ContinuePointerDrag(mouse);
            else if (Input.GetMouseButtonUp(0) && pointerDragging)
                StopPointerDrag(persist: true);
        }

        private void TryBeginPointerDrag(Vector2 screenPos, int touchId)
        {
            if (IsOverExitButton(screenPos))
                return;

            // Don't steal clicks from world-space district / roads / cars buttons.
            if (IsPointerOverUi(touchId))
                return;

            pointerDragging = true;
            activeTouchId = touchId;
            lastPointerPos = screenPos;
            cameraRig.BeginDrag(screenPos);
        }

        private static bool IsPointerOverUi(int touchId)
        {
            EventSystem es = EventSystem.current;
            if (es == null) return false;
            if (touchId >= 0)
                return es.IsPointerOverGameObject(touchId);
            return es.IsPointerOverGameObject();
        }

        private void ContinuePointerDrag(Vector2 screenPos)
        {
            if (!pointerDragging) return;

            Vector2 delta = screenPos - lastPointerPos;
            lastPointerPos = screenPos;
            if (delta.sqrMagnitude < 0.0001f) return;

            cameraRig.UpdateDrag(screenPos, delta);
        }

        private void StopPointerDrag(bool persist)
        {
            if (!pointerDragging && (cameraRig == null || !cameraRig.IsDragging))
            {
                activeTouchId = -1;
                return;
            }

            pointerDragging = false;
            activeTouchId = -1;
            if (cameraRig != null)
                cameraRig.EndDrag();
            if (persist)
                PersistFocus();
        }

        private bool IsOverExitButton(Vector2 screenPos)
        {
            if (exitRect == null || exitButton == null || !exitButton.isActiveAndEnabled)
                return false;

            Camera eventCam = null;
            if (menuCanvas != null && menuCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                eventCam = menuCanvas.worldCamera;

            return RectTransformUtility.RectangleContainsScreenPoint(exitRect, screenPos, eventCam);
        }

        private void CaptureExitHomeIfNeeded()
        {
            if (exitHomeCaptured || exitRect == null) return;
            exitHome = exitRect.anchoredPosition;
            exitHomeCaptured = true;
        }

        private void PlaceExitOffscreen()
        {
            CaptureExitHomeIfNeeded();
            if (exitRect == null) return;
            exitRect.anchoredPosition = GetExitOffscreenPosition();
        }

        private Vector2 GetExitOffscreenPosition()
        {
            float w = canvasRect != null ? Mathf.Abs(canvasRect.rect.width) : Screen.width;
            // Top-right close button slides in/out from the right.
            return exitHome + new Vector2(w + slideExtraPadding, 0f);
        }

        private IEnumerator AnimateExitButton(bool toVisible)
        {
            CaptureExitHomeIfNeeded();
            if (exitRect == null) yield break;

            if (!exitRect.gameObject.activeSelf)
                exitRect.gameObject.SetActive(true);

            Vector2 start = exitRect.anchoredPosition;
            Vector2 end = toVisible ? exitHome : GetExitOffscreenPosition();
            float duration = Mathf.Max(0.05f, slideDuration);

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / duration);
                float eased = toVisible ? EaseOutCubic(u) : EaseInCubic(u);
                exitRect.anchoredPosition = Vector2.LerpUnclamped(start, end, eased);
                yield return null;
            }

            exitRect.anchoredPosition = end;
        }

        private IEnumerator AnimateChrome(bool toOffscreen)
        {
            float duration = Mathf.Max(0.05f, slideDuration);
            Vector2[] starts = new Vector2[chrome.Count];
            Vector2[] ends = new Vector2[chrome.Count];

            for (int i = 0; i < chrome.Count; i++)
            {
                ChromeSlide item = chrome[i];
                if (item.Rect == null)
                {
                    starts[i] = ends[i] = Vector2.zero;
                    continue;
                }

                if (!item.Rect.gameObject.activeSelf)
                    item.Rect.gameObject.SetActive(true);

                starts[i] = item.Rect.anchoredPosition;
                ends[i] = toOffscreen ? GetOffscreenPosition(item) : item.Home;
            }

            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / duration);
                float eased = toOffscreen ? EaseInCubic(u) : EaseOutCubic(u);

                for (int i = 0; i < chrome.Count; i++)
                {
                    if (chrome[i].Rect == null) continue;
                    chrome[i].Rect.anchoredPosition = Vector2.LerpUnclamped(starts[i], ends[i], eased);
                }

                yield return null;
            }

            for (int i = 0; i < chrome.Count; i++)
            {
                if (chrome[i].Rect == null) continue;
                chrome[i].Rect.anchoredPosition = ends[i];
            }
        }

        private Vector2 GetOffscreenPosition(ChromeSlide item)
        {
            float w = canvasRect != null ? Mathf.Abs(canvasRect.rect.width) : Screen.width;
            float h = canvasRect != null ? Mathf.Abs(canvasRect.rect.height) : Screen.height;
            float pad = slideExtraPadding;

            switch (item.Dir)
            {
                case SlideDir.Left:
                    return item.Home + new Vector2(-(w + pad), 0f);
                case SlideDir.Right:
                    return item.Home + new Vector2(w + pad, 0f);
                default:
                    return item.Home + new Vector2(0f, -(h + pad));
            }
        }

        private void ResetChromeToHome(bool interactive)
        {
            for (int i = 0; i < chrome.Count; i++)
            {
                ChromeSlide item = chrome[i];
                if (item.Rect == null) continue;
                item.Rect.gameObject.SetActive(true);
                item.Rect.anchoredPosition = item.Home;
            }

            SetChromeInteractable(interactive);
        }

        private void SetChromeInteractable(bool interactive)
        {
            for (int i = 0; i < chrome.Count; i++)
            {
                ChromeSlide item = chrome[i];
                if (item.Rect == null) continue;

                CanvasGroup cg = item.Rect.GetComponent<CanvasGroup>();
                if (cg == null) continue;
                cg.blocksRaycasts = interactive;
                cg.interactable = interactive;
            }
        }

        private void PersistFocus()
        {
            if (cameraRig == null) return;
            if (SaveDataService.Instance == null || SaveDataService.Instance.Data == null) return;

            Vector3 focus = cameraRig.FocusPoint;
            GameSaveData data = SaveDataService.Instance.Data;
            data.menuCityCamHasSaved = true;
            data.menuCityCamFocusX = focus.x;
            data.menuCityCamFocusZ = focus.z;
            SaveDataService.Instance.Save();
        }

        private static void SetCityUpgradeButtonsVisible(bool visible)
        {
            var city = SceneLookup.Find<CityDistrictProgressController>(true);
            if (city != null)
                city.SetUpgradeButtonsVisible(visible);
        }

        private static Transform FindDeepChild(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeepChild(root.GetChild(i), name);
                if (found != null) return found;
            }

            return null;
        }

        private static float EaseOutCubic(float t)
        {
            float u = 1f - t;
            return 1f - u * u * u;
        }

        private static float EaseInCubic(float t)
        {
            return t * t * t;
        }
    }
}
