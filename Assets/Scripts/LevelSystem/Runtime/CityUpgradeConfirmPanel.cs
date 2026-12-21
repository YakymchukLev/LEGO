using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LegoPuzzle.Runtime
{
    /// <summary>
    /// Modal confirm panel for CITY upgrades (sectors / roads / cars).
    /// Shows first; confirm spends gems, then runs the pending unlock.
    /// </summary>
    [DisallowMultipleComponent]
    public class CityUpgradeConfirmPanel : MonoBehaviour
    {
        public const string PanelRootName = "CityUpgradeConfirmPanel";

        public static CityUpgradeConfirmPanel Instance { get; private set; }

        [Header("Cost")]
        [SerializeField] private int upgradeCost = 10;

        [Header("UI")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform dialogCard;
        [SerializeField] private TMP_Text titleTMP;
        [SerializeField] private TMP_Text descriptionTMP;
        [SerializeField] private TMP_Text costTMP;
        [SerializeField] private Image gemIconImage;
        [SerializeField] private Button confirmButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button backdropButton;
        [SerializeField] private GameObject toastRoot;
        [SerializeField] private TMP_Text toastTMP;

        private Action pendingUnlock;
        private int pendingCost = -1;
        private Coroutine animateCoroutine;
        private Coroutine shakeCoroutine;
        private Coroutine toastCoroutine;
        private bool isOpen;

        public bool IsOpen => isOpen && gameObject.activeInHierarchy;
        public int UpgradeCost => Mathf.Max(0, pendingCost >= 0 ? pendingCost : upgradeCost);

        public static CityUpgradeConfirmPanel Ensure()
        {
            if (Instance != null)
            {
                Instance.EnsureUIHierarchy();
                return Instance;
            }

            var existing = FindAnyObjectByType<CityUpgradeConfirmPanel>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                existing.EnsureUIHierarchy();
                return existing;
            }

            Canvas canvas = FindMenuCanvas();
            if (canvas == null)
            {
                Debug.LogWarning("[CityUpgradeConfirm] No Canvas found for confirm panel.");
                return null;
            }

            GameObject go = new GameObject(PanelRootName, typeof(RectTransform), typeof(CanvasGroup), typeof(CityUpgradeConfirmPanel));
            go.transform.SetParent(canvas.transform, false);
            go.transform.SetAsLastSibling();

            var panel = go.GetComponent<CityUpgradeConfirmPanel>();
            Instance = panel;
            panel.EnsureUIHierarchy();
            go.SetActive(false);
            return panel;
        }

        public static void Show(string title, string description, Action onPurchasedUnlock)
        {
            Show(title, description, -1, onPurchasedUnlock);
        }

        public static void Show(string title, string description, int cost, Action onPurchasedUnlock)
        {
            var panel = Ensure();
            if (panel == null)
            {
                // Fallback: unlock without panel if UI cannot be created.
                onPurchasedUnlock?.Invoke();
                return;
            }

            panel.Open(title, description, cost, onPurchasedUnlock);
        }

        public static void HideIfOpen()
        {
            if (Instance != null && Instance.IsOpen)
                Instance.Close();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            EnsureUIHierarchy();
            BindButtons();
            gameObject.SetActive(false);
            isOpen = false;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        public void Open(string title, string description, Action onPurchasedUnlock)
        {
            Open(title, description, -1, onPurchasedUnlock);
        }

        public void Open(string title, string description, int cost, Action onPurchasedUnlock)
        {
            EnsureUIHierarchy();
            BindButtons();

            pendingUnlock = onPurchasedUnlock;
            pendingCost = cost;

            int displayCost = UpgradeCost;
            if (titleTMP != null)
                titleTMP.text = string.IsNullOrEmpty(title) ? "UPGRADE" : title;
            if (descriptionTMP != null)
                descriptionTMP.text = string.IsNullOrEmpty(description)
                    ? $"Spend {displayCost} gems to unlock."
                    : description;
            if (costTMP != null)
                costTMP.text = displayCost.ToString();

            HideToast();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            isOpen = true;

            if (animateCoroutine != null) StopCoroutine(animateCoroutine);
            animateCoroutine = StartCoroutine(AnimateOpenRoutine());
        }

        public void Close()
        {
            pendingUnlock = null;
            pendingCost = -1;
            HideToast();

            if (!gameObject.activeInHierarchy)
            {
                isOpen = false;
                return;
            }

            if (animateCoroutine != null) StopCoroutine(animateCoroutine);
            animateCoroutine = StartCoroutine(AnimateCloseRoutine());
        }

        private void BindButtons()
        {
            if (confirmButton != null)
            {
                confirmButton.onClick.RemoveListener(OnConfirmClicked);
                confirmButton.onClick.AddListener(OnConfirmClicked);
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(OnCloseClicked);
                closeButton.onClick.AddListener(OnCloseClicked);
            }

            if (backdropButton != null)
            {
                backdropButton.onClick.RemoveListener(OnCloseClicked);
                backdropButton.onClick.AddListener(OnCloseClicked);
            }
        }

        private void OnCloseClicked()
        {
            if (GameSettingsManager.HasInstance)
                GameSettingsManager.Instance.PlayClickSound();
            Close();
        }

        private void OnConfirmClicked()
        {
            if (GameSettingsManager.HasInstance)
                GameSettingsManager.Instance.PlayClickSound();

            int cost = UpgradeCost;
            if (cost > 0)
            {
                if (!GemManager.HasInstance || !GemManager.Instance.SpendGems(cost))
                {
                    if (shakeCoroutine != null) StopCoroutine(shakeCoroutine);
                    if (confirmButton != null)
                        shakeCoroutine = StartCoroutine(ShakeButtonRoutine(confirmButton.transform));

                    int have = GemManager.HasInstance ? GemManager.Instance.Gems : 0;
                    ShowToast($"NOT ENOUGH GEMS\nNeed {cost}, have {have}", false);
                    return;
                }
            }

            Action unlock = pendingUnlock;
            pendingUnlock = null;
            unlock?.Invoke();
            Close();
        }

        private IEnumerator AnimateOpenRoutine()
        {
            if (canvasGroup == null || dialogCard == null) yield break;

            canvasGroup.alpha = 0f;
            dialogCard.localScale = new Vector3(0.62f, 0.62f, 1f);

            float elapsed = 0f;
            const float duration = 0.22f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(elapsed / duration);
                float overshoot = 1f + Mathf.Sin(p * Mathf.PI) * 0.1f;
                float scale = Mathf.Lerp(0.62f, 1f, Mathf.Sin(p * Mathf.PI * 0.5f)) * overshoot;
                canvasGroup.alpha = p;
                dialogCard.localScale = new Vector3(scale, scale, 1f);
                yield return null;
            }

            canvasGroup.alpha = 1f;
            dialogCard.localScale = Vector3.one;
            animateCoroutine = null;
        }

        private IEnumerator AnimateCloseRoutine()
        {
            if (canvasGroup != null && dialogCard != null)
            {
                float elapsed = 0f;
                const float duration = 0.16f;
                while (elapsed < duration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float p = Mathf.Clamp01(elapsed / duration);
                    canvasGroup.alpha = 1f - p;
                    float s = Mathf.Lerp(1f, 0.78f, p);
                    dialogCard.localScale = new Vector3(s, s, 1f);
                    yield return null;
                }
            }

            isOpen = false;
            gameObject.SetActive(false);
            animateCoroutine = null;
        }

        private IEnumerator ShakeButtonRoutine(Transform target)
        {
            if (target == null) yield break;
            Vector3 orig = target.localPosition;
            float elapsed = 0f;
            const float duration = 0.28f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float offset = Mathf.Sin(elapsed * 55f) * 12f * (1f - elapsed / duration);
                target.localPosition = orig + new Vector3(offset, 0f, 0f);
                yield return null;
            }

            target.localPosition = orig;
            shakeCoroutine = null;
        }

        private void ShowToast(string message, bool success)
        {
            if (toastRoot == null || toastTMP == null) return;

            var img = toastRoot.GetComponent<Image>();
            if (img != null)
            {
                img.color = success
                    ? new Color(0.12f, 0.68f, 0.32f, 0.96f)
                    : new Color(0.92f, 0.22f, 0.24f, 0.96f);
            }

            toastTMP.text = message;
            toastRoot.SetActive(true);

            if (toastCoroutine != null) StopCoroutine(toastCoroutine);
            toastCoroutine = StartCoroutine(ToastRoutine());
        }

        private IEnumerator ToastRoutine()
        {
            yield return new WaitForSecondsRealtime(1.8f);
            HideToast();
        }

        private void HideToast()
        {
            if (toastCoroutine != null)
            {
                StopCoroutine(toastCoroutine);
                toastCoroutine = null;
            }

            if (toastRoot != null)
                toastRoot.SetActive(false);
        }

        public void EnsureUIHierarchy()
        {
            RectTransform rootRt = GetComponent<RectTransform>();
            if (rootRt == null) rootRt = gameObject.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;
            rootRt.pivot = new Vector2(0.5f, 0.5f);

            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
                if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
            }

            TMP_FontAsset font = MenuSettingsPanel.GetGameFontAsset();
            Sprite cardSprite = MenuSettingsPanel.LoadAtlasSprite(
                "Assets/300Mind/2D Game UI Kit/Sprites/UI-pack_Sprite_2.png", "UI-pack_Sprite_2_2");
            Sprite closeSprite = MenuSettingsPanel.LoadAtlasSprite(
                "Assets/300Mind/2D Game UI Kit/Sprites/UI-pack_Sprite_1.png", "UI-pack_Sprite_1_79");
            Sprite buttonSprite = MenuSettingsPanel.LoadAtlasSprite(
                "Assets/300Mind/2D Game UI Kit/Sprites/UI-pack_Sprite_2.png", "UI-pack_Sprite_2_9");

            // Backdrop
            Transform backdropTr = transform.Find("Backdrop");
            GameObject backdropGo = backdropTr != null ? backdropTr.gameObject : new GameObject("Backdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            backdropGo.transform.SetParent(transform, false);
            RectTransform backdropRt = backdropGo.GetComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;
            Image backdropImg = backdropGo.GetComponent<Image>();
            backdropImg.color = new Color(0f, 0f, 0f, 0.62f);
            backdropImg.raycastTarget = true;
            backdropButton = backdropGo.GetComponent<Button>();
            backdropButton.transition = Selectable.Transition.None;

            // Dialog card
            Transform cardTr = transform.Find("DialogCard");
            GameObject cardGo = cardTr != null ? cardTr.gameObject : new GameObject("DialogCard", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            cardGo.transform.SetParent(transform, false);
            dialogCard = cardGo.GetComponent<RectTransform>();
            dialogCard.anchorMin = new Vector2(0.5f, 0.5f);
            dialogCard.anchorMax = new Vector2(0.5f, 0.5f);
            dialogCard.pivot = new Vector2(0.5f, 0.5f);
            dialogCard.anchoredPosition = Vector2.zero;
            dialogCard.sizeDelta = new Vector2(620f, 420f);
            Image cardImg = cardGo.GetComponent<Image>();
            if (cardSprite != null) cardImg.sprite = cardSprite;
            cardImg.color = Color.white;
            cardImg.raycastTarget = true;

            // Title
            titleTMP = EnsureTmp(cardGo.transform, "Title", new Vector2(0f, 140f), new Vector2(520f, 70f), 46f, font, "UPGRADE");
            titleTMP.fontStyle = FontStyles.Bold;
            titleTMP.alignment = TextAlignmentOptions.Center;

            // Description
            descriptionTMP = EnsureTmp(cardGo.transform, "Description", new Vector2(0f, 55f), new Vector2(520f, 80f), 28f, font,
                $"Spend {UpgradeCost} gems to unlock.");
            descriptionTMP.alignment = TextAlignmentOptions.Center;
            descriptionTMP.color = new Color(0.92f, 0.92f, 0.95f, 1f);

            // Confirm button
            Transform confirmTr = cardGo.transform.Find("ConfirmButton");
            GameObject confirmGo = confirmTr != null
                ? confirmTr.gameObject
                : new GameObject("ConfirmButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            confirmGo.transform.SetParent(cardGo.transform, false);
            RectTransform confirmRt = confirmGo.GetComponent<RectTransform>();
            confirmRt.anchorMin = new Vector2(0.5f, 0.5f);
            confirmRt.anchorMax = new Vector2(0.5f, 0.5f);
            confirmRt.pivot = new Vector2(0.5f, 0.5f);
            confirmRt.anchoredPosition = new Vector2(0f, -70f);
            confirmRt.sizeDelta = new Vector2(360f, 88f);
            Image confirmImg = confirmGo.GetComponent<Image>();
            if (buttonSprite != null) confirmImg.sprite = buttonSprite;
            confirmImg.color = new Color(0.25f, 0.78f, 0.42f, 1f);
            confirmButton = confirmGo.GetComponent<Button>();
            UIButtonPressEffect.AttachTo(confirmGo);

            // Cost row inside confirm button: gem icon + amount
            Transform costRowTr = confirmGo.transform.Find("CostRow");
            GameObject costRowGo = costRowTr != null
                ? costRowTr.gameObject
                : new GameObject("CostRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            costRowGo.transform.SetParent(confirmGo.transform, false);
            RectTransform costRowRt = costRowGo.GetComponent<RectTransform>();
            costRowRt.anchorMin = Vector2.zero;
            costRowRt.anchorMax = Vector2.one;
            costRowRt.offsetMin = new Vector2(24f, 8f);
            costRowRt.offsetMax = new Vector2(-24f, -8f);
            HorizontalLayoutGroup hlg = costRowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = 12f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            Transform gemTr = costRowGo.transform.Find("GemIcon");
            GameObject gemGo = gemTr != null
                ? gemTr.gameObject
                : new GameObject("GemIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            gemGo.transform.SetParent(costRowGo.transform, false);
            RectTransform gemRt = gemGo.GetComponent<RectTransform>();
            gemRt.sizeDelta = new Vector2(48f, 48f);
            gemIconImage = gemGo.GetComponent<Image>();
            gemIconImage.sprite = ResolveGemSprite();
            gemIconImage.preserveAspect = true;
            gemIconImage.raycastTarget = false;

            costTMP = EnsureTmp(costRowGo.transform, "CostText", Vector2.zero, new Vector2(120f, 56f), 40f, font, UpgradeCost.ToString());
            costTMP.fontStyle = FontStyles.Bold;
            costTMP.alignment = TextAlignmentOptions.Center;
            costTMP.raycastTarget = false;
            LayoutElement costLe = costTMP.GetComponent<LayoutElement>();
            if (costLe == null) costLe = costTMP.gameObject.AddComponent<LayoutElement>();
            costLe.preferredWidth = 120f;
            costLe.preferredHeight = 56f;

            // Close button
            Transform closeTr = cardGo.transform.Find("CloseButton");
            GameObject closeGo = closeTr != null
                ? closeTr.gameObject
                : new GameObject("CloseButton", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(cardGo.transform, false);
            RectTransform closeRt = closeGo.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(0.5f, 0.5f);
            closeRt.anchoredPosition = new Vector2(-28f, -28f);
            closeRt.sizeDelta = new Vector2(70f, 70f);
            Image closeImg = closeGo.GetComponent<Image>();
            if (closeSprite != null) closeImg.sprite = closeSprite;
            closeImg.preserveAspect = true;
            closeButton = closeGo.GetComponent<Button>();
            UIButtonPressEffect.AttachTo(closeGo);

            // Toast
            Transform toastTr = cardGo.transform.Find("ToastRoot");
            GameObject toastGo = toastTr != null
                ? toastTr.gameObject
                : new GameObject("ToastRoot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            toastGo.transform.SetParent(cardGo.transform, false);
            RectTransform toastRt = toastGo.GetComponent<RectTransform>();
            toastRt.anchorMin = new Vector2(0.5f, 0f);
            toastRt.anchorMax = new Vector2(0.5f, 0f);
            toastRt.pivot = new Vector2(0.5f, 0f);
            toastRt.anchoredPosition = new Vector2(0f, 18f);
            toastRt.sizeDelta = new Vector2(520f, 78f);
            Image toastImg = toastGo.GetComponent<Image>();
            toastImg.color = new Color(0.92f, 0.22f, 0.24f, 0.96f);
            toastRoot = toastGo;
            toastTMP = EnsureTmp(toastGo.transform, "ToastText", Vector2.zero, new Vector2(500f, 70f), 24f, font, "");
            toastTMP.alignment = TextAlignmentOptions.Center;
            toastTMP.enableWordWrapping = true;
            toastGo.SetActive(false);
        }

        private static TMP_Text EnsureTmp(Transform parent, string name, Vector2 anchoredPos, Vector2 size, float fontSize, TMP_FontAsset font, string text)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null
                ? existing.gameObject
                : new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            if (font != null) tmp.font = font;
            return tmp;
        }

        private static Sprite ResolveGemSprite()
        {
            return MenuSettingsPanel.LoadAtlasSprite(
                "Assets/300Mind/2D Game UI Kit/Sprites/UI-pack_Sprite_1.png",
                "UI-pack_Sprite_1_22");
        }

        private static Canvas FindMenuCanvas()
        {
            var explore = FindAnyObjectByType<MenuCityExploreController>(FindObjectsInactive.Include);
            if (explore != null)
            {
                Canvas c = explore.GetComponent<Canvas>() ?? explore.GetComponentInParent<Canvas>();
                if (c != null) return c;
            }

            var gems = FindAnyObjectByType<MenuGemsUI>(FindObjectsInactive.Include);
            if (gems != null)
            {
                Canvas c = gems.GetComponent<Canvas>() ?? gems.GetComponentInParent<Canvas>();
                if (c != null) return c;
            }

            Canvas[] all = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Canvas best = null;
            int bestOrder = int.MinValue;
            for (int i = 0; i < all.Length; i++)
            {
                Canvas c = all[i];
                if (c == null || !c.gameObject.scene.IsValid()) continue;
                if (c.renderMode == RenderMode.WorldSpace) continue;
                if (c.sortingOrder >= bestOrder)
                {
                    bestOrder = c.sortingOrder;
                    best = c;
                }
            }

            return best;
        }
    }
}
