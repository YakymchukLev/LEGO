using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LegoPuzzle.Runtime
{
    /// <summary>
    /// Placeholder IAP / pricing sheet for Cube Pass premium.
    /// Prices will be wired later — for now it only opens/closes.
    /// </summary>
    public class CubePassPricingPanel : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Button backdropButton;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button unlockButton;
        [SerializeField] private TMP_Text titleText;

        public static CubePassPricingPanel Ensure(Transform parent)
        {
            if (parent == null) return null;

            Transform existing = parent.Find("CubePassPricingPanel");
            if (existing != null)
            {
                var panel = existing.GetComponent<CubePassPricingPanel>();
                if (panel == null)
                    panel = existing.gameObject.AddComponent<CubePassPricingPanel>();
                panel.EnsureBuilt();
                return panel;
            }

            var go = new GameObject("CubePassPricingPanel", typeof(RectTransform), typeof(CanvasGroup), typeof(CubePassPricingPanel));
            go.transform.SetParent(parent, false);
            var created = go.GetComponent<CubePassPricingPanel>();
            created.EnsureBuilt();
            return created;
        }

        private void Awake()
        {
            EnsureBuilt();
            Bind();
            if (Application.isPlaying && gameObject.activeSelf && canvasGroup != null && canvasGroup.alpha < 0.01f)
                gameObject.SetActive(false);
        }

        public void Open()
        {
            EnsureBuilt();
            Bind();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
                canvasGroup.blocksRaycasts = true;
                canvasGroup.interactable = true;
            }
        }

        public void Close()
        {
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }
            gameObject.SetActive(false);
        }

        private void Bind()
        {
            if (backdropButton != null)
            {
                backdropButton.onClick.RemoveListener(Close);
                backdropButton.onClick.AddListener(Close);
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(Close);
                closeButton.onClick.AddListener(Close);
            }

            if (unlockButton != null)
            {
                unlockButton.onClick.RemoveListener(OnUnlockClicked);
                unlockButton.onClick.AddListener(OnUnlockClicked);
            }
        }

        private void OnUnlockClicked()
        {
            CubePassService.UnlockPremium();
            var passPanel = GetComponentInParent<CubePassPanel>(true);
            if (passPanel != null)
                passPanel.RefreshUi();
            Close();
        }

        private void EnsureBuilt()
        {
            var rootRt = GetComponent<RectTransform>();
            if (rootRt != null)
            {
                rootRt.anchorMin = Vector2.zero;
                rootRt.anchorMax = Vector2.one;
                rootRt.offsetMin = Vector2.zero;
                rootRt.offsetMax = Vector2.zero;
            }

            if (canvasGroup == null)
                canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null)
                canvasGroup = gameObject.AddComponent<CanvasGroup>();

            if (transform.Find("Backdrop") == null)
            {
                var backdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
                backdrop.transform.SetParent(transform, false);
                var brt = backdrop.GetComponent<RectTransform>();
                brt.anchorMin = Vector2.zero;
                brt.anchorMax = Vector2.one;
                brt.offsetMin = Vector2.zero;
                brt.offsetMax = Vector2.zero;
                var bimg = backdrop.GetComponent<Image>();
                bimg.color = new Color(0f, 0f, 0f, 0.55f);
                backdropButton = backdrop.GetComponent<Button>();
                backdropButton.transition = Selectable.Transition.None;
            }
            else if (backdropButton == null)
            {
                backdropButton = transform.Find("Backdrop").GetComponent<Button>();
            }

            Transform sheetTr = transform.Find("Sheet");
            if (sheetTr == null)
            {
                var sheet = new GameObject("Sheet", typeof(RectTransform), typeof(Image));
                sheet.transform.SetParent(transform, false);
                var srt = sheet.GetComponent<RectTransform>();
                srt.anchorMin = new Vector2(0.5f, 0.5f);
                srt.anchorMax = new Vector2(0.5f, 0.5f);
                srt.pivot = new Vector2(0.5f, 0.5f);
                srt.sizeDelta = new Vector2(720f, 520f);
                srt.anchoredPosition = Vector2.zero;
                var simg = sheet.GetComponent<Image>();
                simg.color = new Color(0.16f, 0.18f, 0.28f, 0.98f);

                var titleGo = new GameObject("Title", typeof(RectTransform));
                titleGo.transform.SetParent(sheet.transform, false);
                var trt = titleGo.GetComponent<RectTransform>();
                trt.anchorMin = new Vector2(0.5f, 1f);
                trt.anchorMax = new Vector2(0.5f, 1f);
                trt.pivot = new Vector2(0.5f, 1f);
                trt.anchoredPosition = new Vector2(0f, -36f);
                trt.sizeDelta = new Vector2(640f, 64f);
                titleText = titleGo.AddComponent<TextMeshProUGUI>();
                titleText.text = "CUBE PASS";
                titleText.fontSize = 44f;
                titleText.fontStyle = FontStyles.Bold;
                titleText.alignment = TextAlignmentOptions.Center;
                titleText.color = Color.white;
                titleText.raycastTarget = false;
                var font = Resources.Load<TMP_FontAsset>("Fonts/Player2FreeRegular-6ROG1 SDF")
                           ?? Resources.Load<TMP_FontAsset>("Fonts/rimouski sb SDF");
                if (font != null) titleText.font = font;

                var bodyGo = new GameObject("Body", typeof(RectTransform));
                bodyGo.transform.SetParent(sheet.transform, false);
                var brt = bodyGo.GetComponent<RectTransform>();
                brt.anchorMin = new Vector2(0.5f, 0.5f);
                brt.anchorMax = new Vector2(0.5f, 0.5f);
                brt.pivot = new Vector2(0.5f, 0.5f);
                brt.anchoredPosition = new Vector2(0f, 40f);
                brt.sizeDelta = new Vector2(600f, 120f);
                var body = bodyGo.AddComponent<TextMeshProUGUI>();
                body.text = "Prices coming soon";
                body.fontSize = 32f;
                body.alignment = TextAlignmentOptions.Center;
                body.color = new Color(1f, 1f, 1f, 0.85f);
                body.raycastTarget = false;
                if (font != null) body.font = font;

                CreateUnlockButton(sheet.transform, font);

                var closeGo = new GameObject("CloseButton", typeof(RectTransform), typeof(Image), typeof(Button));
                closeGo.transform.SetParent(sheet.transform, false);
                var crt = closeGo.GetComponent<RectTransform>();
                crt.anchorMin = new Vector2(1f, 1f);
                crt.anchorMax = new Vector2(1f, 1f);
                crt.pivot = new Vector2(1f, 1f);
                crt.anchoredPosition = new Vector2(-18f, -18f);
                crt.sizeDelta = new Vector2(64f, 64f);
                var cimg = closeGo.GetComponent<Image>();
                cimg.color = new Color(1f, 0.45f, 0.45f, 1f);
                closeButton = closeGo.GetComponent<Button>();

                var xGo = new GameObject("X", typeof(RectTransform));
                xGo.transform.SetParent(closeGo.transform, false);
                var xrt = xGo.GetComponent<RectTransform>();
                xrt.anchorMin = Vector2.zero;
                xrt.anchorMax = Vector2.one;
                xrt.offsetMin = Vector2.zero;
                xrt.offsetMax = Vector2.zero;
                var xt = xGo.AddComponent<TextMeshProUGUI>();
                xt.text = "X";
                xt.fontSize = 34f;
                xt.fontStyle = FontStyles.Bold;
                xt.alignment = TextAlignmentOptions.Center;
                xt.color = Color.white;
                xt.raycastTarget = false;
                if (font != null) xt.font = font;
            }
            else
            {
                if (closeButton == null)
                {
                    Transform c = sheetTr.Find("CloseButton");
                    if (c != null) closeButton = c.GetComponent<Button>();
                }
                if (titleText == null)
                {
                    Transform t = sheetTr.Find("Title");
                    if (t != null) titleText = t.GetComponent<TMP_Text>();
                }

                var font = Resources.Load<TMP_FontAsset>("Fonts/Player2FreeRegular-6ROG1 SDF")
                           ?? Resources.Load<TMP_FontAsset>("Fonts/rimouski sb SDF");
                if (sheetTr.Find("UnlockPassButton") == null)
                    CreateUnlockButton(sheetTr, font);
                else if (unlockButton == null)
                    unlockButton = sheetTr.Find("UnlockPassButton").GetComponent<Button>();
            }

            if (!gameObject.activeSelf)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }
        }

        private void CreateUnlockButton(Transform sheet, TMP_FontAsset font)
        {
            if (sheet == null) return;
            if (sheet.Find("UnlockPassButton") != null)
            {
                unlockButton = sheet.Find("UnlockPassButton").GetComponent<Button>();
                return;
            }

            var unlockGo = new GameObject("UnlockPassButton", typeof(RectTransform), typeof(Image), typeof(Button));
            unlockGo.transform.SetParent(sheet, false);
            var urt = unlockGo.GetComponent<RectTransform>();
            urt.anchorMin = new Vector2(0.5f, 0f);
            urt.anchorMax = new Vector2(0.5f, 0f);
            urt.pivot = new Vector2(0.5f, 0f);
            urt.anchoredPosition = new Vector2(0f, 48f);
            urt.sizeDelta = new Vector2(420f, 88f);
            var uimg = unlockGo.GetComponent<Image>();
            uimg.color = new Color(1f, 0.78f, 0.22f, 1f);
            unlockButton = unlockGo.GetComponent<Button>();
            unlockButton.targetGraphic = uimg;

            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(unlockGo.transform, false);
            var lrt = labelGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;
            var label = labelGo.AddComponent<TextMeshProUGUI>();
            label.text = "Unlock Pass";
            label.fontSize = 34f;
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(0.2f, 0.12f, 0.05f, 1f);
            label.raycastTarget = false;
            if (font != null) label.font = font;
        }
    }
}
