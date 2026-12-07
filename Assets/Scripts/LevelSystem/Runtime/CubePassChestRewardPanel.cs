using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LegoPuzzle.Runtime
{
    /// <summary>
    /// Shows chest (SUPER BOX) contents after claim. Tap anywhere to close.
    /// </summary>
    public class CubePassChestRewardPanel : MonoBehaviour
    {
        private const string PanelSpriteName = "UI-pack_Sprite_2_4";

        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private Button dismissButton;
        [SerializeField] private Image sheetImage;
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private RectTransform rewardsRoot;
        [SerializeField] private Sprite panelSprite;

        private readonly System.Collections.Generic.List<GameObject> spawnedRows =
            new System.Collections.Generic.List<GameObject>();

        public static CubePassChestRewardPanel Ensure(Transform parent)
        {
            if (parent == null) return null;

            Transform existing = parent.Find("CubePassChestRewardPanel");
            if (existing != null)
            {
                var panel = existing.GetComponent<CubePassChestRewardPanel>();
                if (panel == null)
                    panel = existing.gameObject.AddComponent<CubePassChestRewardPanel>();
                panel.EnsureBuilt();
                return panel;
            }

            var go = new GameObject("CubePassChestRewardPanel", typeof(RectTransform), typeof(CanvasGroup), typeof(CubePassChestRewardPanel));
            go.transform.SetParent(parent, false);
            var created = go.GetComponent<CubePassChestRewardPanel>();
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

        public void Open(CubePassRewardItem[] rewards, Sprite coin, Sprite gem, Sprite hammer, Sprite freeze)
        {
            EnsureBuilt();
            Bind();
            PopulateRewards(rewards, coin, gem, hammer, freeze);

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
            ClearRows();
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
            if (dismissButton != null)
            {
                dismissButton.onClick.RemoveListener(Close);
                dismissButton.onClick.AddListener(Close);
            }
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
                canvasGroup = GetComponent<CanvasGroup>() ?? gameObject.AddComponent<CanvasGroup>();

            if (panelSprite == null)
                panelSprite = FindSpriteByName(PanelSpriteName);

            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/Player2FreeRegular-6ROG1 SDF")
                                 ?? Resources.Load<TMP_FontAsset>("Fonts/rimouski sb SDF");

            if (transform.Find("Dismiss") == null)
            {
                var dismiss = new GameObject("Dismiss", typeof(RectTransform), typeof(Image), typeof(Button));
                dismiss.transform.SetParent(transform, false);
                var drt = dismiss.GetComponent<RectTransform>();
                drt.anchorMin = Vector2.zero;
                drt.anchorMax = Vector2.one;
                drt.offsetMin = Vector2.zero;
                drt.offsetMax = Vector2.zero;
                var dimg = dismiss.GetComponent<Image>();
                dimg.color = new Color(0f, 0f, 0f, 0.55f);
                dismissButton = dismiss.GetComponent<Button>();
                dismissButton.transition = Selectable.Transition.None;
            }
            else if (dismissButton == null)
            {
                dismissButton = transform.Find("Dismiss").GetComponent<Button>();
            }

            Transform sheetTr = transform.Find("Sheet");
            if (sheetTr == null)
            {
                var sheet = new GameObject("Sheet", typeof(RectTransform), typeof(Image), typeof(Button));
                sheet.transform.SetParent(transform, false);
                var srt = sheet.GetComponent<RectTransform>();
                srt.anchorMin = new Vector2(0.5f, 0.5f);
                srt.anchorMax = new Vector2(0.5f, 0.5f);
                srt.pivot = new Vector2(0.5f, 0.5f);
                srt.sizeDelta = new Vector2(640f, 520f);
                srt.anchoredPosition = Vector2.zero;
                sheetImage = sheet.GetComponent<Image>();
                sheetImage.color = Color.white;
                sheetImage.preserveAspect = true;
                if (panelSprite != null)
                    sheetImage.sprite = panelSprite;

                // Sheet also dismisses on tap (tap anywhere including the panel).
                var sheetBtn = sheet.GetComponent<Button>();
                sheetBtn.transition = Selectable.Transition.None;
                sheetBtn.targetGraphic = sheetImage;
                sheetBtn.onClick.RemoveListener(Close);
                sheetBtn.onClick.AddListener(Close);

                var titleGo = new GameObject("Title", typeof(RectTransform));
                titleGo.transform.SetParent(sheet.transform, false);
                var trt = titleGo.GetComponent<RectTransform>();
                trt.anchorMin = new Vector2(0.5f, 1f);
                trt.anchorMax = new Vector2(0.5f, 1f);
                trt.pivot = new Vector2(0.5f, 1f);
                trt.anchoredPosition = new Vector2(0f, -48f);
                trt.sizeDelta = new Vector2(560f, 56f);
                titleText = titleGo.AddComponent<TextMeshProUGUI>();
                titleText.text = "SUPER BOX";
                titleText.fontSize = 40f;
                titleText.fontStyle = FontStyles.Bold;
                titleText.alignment = TextAlignmentOptions.Center;
                titleText.color = Color.white;
                titleText.raycastTarget = false;
                if (font != null) titleText.font = font;

                var hintGo = new GameObject("Hint", typeof(RectTransform));
                hintGo.transform.SetParent(sheet.transform, false);
                var hrt = hintGo.GetComponent<RectTransform>();
                hrt.anchorMin = new Vector2(0.5f, 0f);
                hrt.anchorMax = new Vector2(0.5f, 0f);
                hrt.pivot = new Vector2(0.5f, 0f);
                hrt.anchoredPosition = new Vector2(0f, 36f);
                hrt.sizeDelta = new Vector2(520f, 36f);
                var hint = hintGo.AddComponent<TextMeshProUGUI>();
                hint.text = "Tap to continue";
                hint.fontSize = 24f;
                hint.alignment = TextAlignmentOptions.Center;
                hint.color = new Color(1f, 1f, 1f, 0.85f);
                hint.raycastTarget = false;
                if (font != null) hint.font = font;

                var rewardsGo = new GameObject("Rewards", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
                rewardsGo.transform.SetParent(sheet.transform, false);
                rewardsRoot = rewardsGo.GetComponent<RectTransform>();
                rewardsRoot.anchorMin = new Vector2(0.5f, 0.5f);
                rewardsRoot.anchorMax = new Vector2(0.5f, 0.5f);
                rewardsRoot.pivot = new Vector2(0.5f, 0.5f);
                rewardsRoot.anchoredPosition = new Vector2(0f, 10f);
                rewardsRoot.sizeDelta = new Vector2(560f, 220f);
                ConfigureRewardsLayout(rewardsGo);
            }
            else
            {
                if (sheetImage == null)
                    sheetImage = sheetTr.GetComponent<Image>();
                if (sheetImage != null && panelSprite != null && sheetImage.sprite == null)
                    sheetImage.sprite = panelSprite;
                if (titleText == null)
                {
                    Transform t = sheetTr.Find("Title");
                    if (t != null) titleText = t.GetComponent<TMP_Text>();
                }
                if (rewardsRoot == null)
                {
                    Transform r = sheetTr.Find("Rewards");
                    if (r != null) rewardsRoot = r as RectTransform;
                }

                if (rewardsRoot != null)
                    ConfigureRewardsLayout(rewardsRoot.gameObject);

                var sheetBtn = sheetTr.GetComponent<Button>();
                if (sheetBtn != null)
                {
                    sheetBtn.onClick.RemoveListener(Close);
                    sheetBtn.onClick.AddListener(Close);
                }
            }

            if (!gameObject.activeSelf)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }
        }

        private static void ConfigureRewardsLayout(GameObject rewardsGo)
        {
            if (rewardsGo == null) return;

            var oldV = rewardsGo.GetComponent<VerticalLayoutGroup>();
            if (oldV != null)
            {
                if (Application.isPlaying) Destroy(oldV);
                else DestroyImmediate(oldV);
            }

            var hlg = rewardsGo.GetComponent<HorizontalLayoutGroup>();
            if (hlg == null)
                hlg = rewardsGo.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = 48f;
            hlg.padding = new RectOffset(16, 16, 8, 8);
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            var fitter = rewardsGo.GetComponent<ContentSizeFitter>();
            if (fitter == null)
                fitter = rewardsGo.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        private void PopulateRewards(CubePassRewardItem[] rewards, Sprite coin, Sprite gem, Sprite hammer, Sprite freeze)
        {
            ClearRows();
            if (rewardsRoot == null || rewards == null) return;
            ConfigureRewardsLayout(rewardsRoot.gameObject);

            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/rimouski sb SDF");

            for (int i = 0; i < rewards.Length; i++)
            {
                CubePassRewardItem item = rewards[i];
                if (item.amount <= 0) continue;

                var col = new GameObject($"Reward_{i}", typeof(RectTransform), typeof(LayoutElement), typeof(VerticalLayoutGroup));
                col.transform.SetParent(rewardsRoot, false);
                var le = col.GetComponent<LayoutElement>();
                le.preferredWidth = 150f;
                le.preferredHeight = 210f;
                le.minWidth = 150f;
                le.minHeight = 210f;

                var colLayout = col.GetComponent<VerticalLayoutGroup>();
                colLayout.childAlignment = TextAnchor.UpperCenter;
                colLayout.spacing = 14f;
                colLayout.padding = new RectOffset(0, 0, 0, 0);
                colLayout.childControlWidth = true;
                colLayout.childControlHeight = false;
                colLayout.childForceExpandWidth = true;
                colLayout.childForceExpandHeight = false;

                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                iconGo.transform.SetParent(col.transform, false);
                var irt = iconGo.GetComponent<RectTransform>();
                irt.sizeDelta = new Vector2(128f, 128f);
                var iconLe = iconGo.GetComponent<LayoutElement>();
                iconLe.preferredWidth = 128f;
                iconLe.preferredHeight = 128f;
                iconLe.minWidth = 128f;
                iconLe.minHeight = 128f;
                var img = iconGo.GetComponent<Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
                Sprite s = SpriteFor(item.kind, coin, gem, hammer, freeze);
                if (s != null) img.sprite = s;

                var labelGo = new GameObject("Amount", typeof(RectTransform), typeof(LayoutElement));
                labelGo.transform.SetParent(col.transform, false);
                var labelLe = labelGo.GetComponent<LayoutElement>();
                labelLe.preferredHeight = 44f;
                labelLe.minHeight = 44f;
                var tmp = labelGo.AddComponent<TextMeshProUGUI>();
                tmp.text = FormatAmount(item);
                tmp.fontSize = 34f;
                tmp.fontStyle = FontStyles.Bold;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = Color.white;
                tmp.raycastTarget = false;
                if (font != null) tmp.font = font;

                spawnedRows.Add(col);
            }
        }

        private void ClearRows()
        {
            for (int i = 0; i < spawnedRows.Count; i++)
            {
                if (spawnedRows[i] != null)
                    Destroy(spawnedRows[i]);
            }
            spawnedRows.Clear();
        }

        private static Sprite SpriteFor(CubePassRewardKind kind, Sprite coin, Sprite gem, Sprite hammer, Sprite freeze)
        {
            return kind switch
            {
                CubePassRewardKind.Coins => coin,
                CubePassRewardKind.Gems => gem,
                CubePassRewardKind.Hammer => hammer,
                CubePassRewardKind.Freeze => freeze,
                _ => coin
            };
        }

        private static string FormatAmount(CubePassRewardItem item)
        {
            return item.kind switch
            {
                CubePassRewardKind.Coins => item.amount >= 1000 ? $"+{item.amount / 1000f:0.#}k" : $"+{item.amount}",
                CubePassRewardKind.Gems => $"+{item.amount}",
                _ => $"+{item.amount}"
            };
        }

        private static Sprite FindSpriteByName(string spriteName)
        {
            Sprite[] all = Resources.FindObjectsOfTypeAll<Sprite>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].name == spriteName)
                    return all[i];
            }
            return null;
        }
    }
}
