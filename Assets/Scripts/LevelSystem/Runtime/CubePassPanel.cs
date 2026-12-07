using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LegoPuzzle.Runtime
{
    [Serializable]
    public class CubePassStepSlot
    {
        public RectTransform root;
        public TMP_Text stepNumberText;
        public Image stepBadgeBg;

        public Button freeButton;
        public Image freeBg;
        public Image[] freeIcons;
        public TMP_Text[] freeAmountLabels;
        public GameObject freeClaimedOverlay;
        public GameObject freeReadyBadge;

        public Button premiumButton;
        public Image premiumBg;
        public Image[] premiumIcons;
        public TMP_Text[] premiumAmountLabels;
        public GameObject premiumClaimedOverlay;
        public GameObject premiumLockOverlay;
        public GameObject premiumChestLabel;
    }

    /// <summary>
    /// Scene-authored Cube Pass modal. Never rebuilds / repositions hierarchy at runtime.
    /// Only refreshes claim state, progress fill, and overlays.
    /// </summary>
    public class CubePassPanel : MonoBehaviour
    {
        public static CubePassPanel Instance { get; private set; }

        [Header("UI References (scene authored)")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform cardRect;
        [SerializeField] private ScrollRect scrollRect;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button backdropButton;
        [SerializeField] private Button buyPassButton;
        [SerializeField] private TMP_Text seasonTimerText;
        [SerializeField] private TMP_Text progressFractionText;
        [SerializeField] private TMP_Text progressStepText;
        [SerializeField] private Image progressFill;
        [SerializeField] private GameObject buyPassButtonRoot;
        [SerializeField] private CubePassStepSlot[] steps = new CubePassStepSlot[CubePassCatalog.StepCount];
        [SerializeField] private CubePassPricingPanel pricingPanel;
        [SerializeField] private CubePassChestRewardPanel chestRewardPanel;

        [Header("Default Sprites (Inspector)")]
        [SerializeField] private Sprite coinSprite;
        [SerializeField] private Sprite gemSprite;
        [SerializeField] private Sprite hammerSprite;
        [SerializeField] private Sprite freezeSprite;
        [SerializeField] private Sprite chestSprite;

        [Header("State Colors (badge only — slot art stays scene-authored)")]
        [SerializeField] private Color stepLockedColor = new Color(0.92f, 0.22f, 0.22f, 1f);
        [SerializeField] private Color stepReachedColor = new Color(0.35f, 0.85f, 0.45f, 1f);

        private Coroutine animateRoutine;
        private bool wasTimePaused;
        private Vector2 cardRestPosition;
        private bool cardPoseCached;
        private bool openRequested;
        private float seasonRefreshTimer;
        private UIConfettiEffect confettiEffect;

        private const float OpenDuration = 0.42f;
        private const float CloseDuration = 0.22f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            CacheCardPose();
            BindButtons();
        }

        private void Start()
        {
            if (Application.isPlaying && !openRequested && gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            CubePassService.OnPassChanged += RefreshUi;
        }

        private void OnDisable()
        {
            CubePassService.OnPassChanged -= RefreshUi;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (!isActiveAndEnabled) return;
            seasonRefreshTimer += Time.unscaledDeltaTime;
            if (seasonRefreshTimer < 1f) return;
            seasonRefreshTimer = 0f;
            RefreshSeasonTimer();
        }

        public void Open()
        {
            openRequested = true;
            CubePassService.EnsureProgressArmed();

            if (!gameObject.activeSelf)
                gameObject.SetActive(true);

            transform.SetAsLastSibling();
            BindButtons();
            RefreshUi();
            ScrollToCurrentStep();
            TryPlayFirstOpenConfetti();

            if (animateRoutine != null) StopCoroutine(animateRoutine);
            animateRoutine = StartCoroutine(AnimateOpen());
        }

        public void Close()
        {
            if (animateRoutine != null) StopCoroutine(animateRoutine);
            animateRoutine = StartCoroutine(AnimateClose());
        }

        private void BindButtons()
        {
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(Close);
                closeButton.onClick.AddListener(Close);
            }

            if (backdropButton != null)
            {
                backdropButton.onClick.RemoveListener(Close);
                backdropButton.onClick.AddListener(Close);
            }

            if (buyPassButton != null)
            {
                buyPassButton.onClick.RemoveListener(OnBuyPassClicked);
                buyPassButton.onClick.AddListener(OnBuyPassClicked);
            }

            if (steps == null) return;
            for (int i = 0; i < steps.Length; i++)
            {
                int stepIndex = i + 1;
                CubePassStepSlot slot = steps[i];
                if (slot == null) continue;

                if (slot.freeButton != null)
                {
                    slot.freeButton.onClick.RemoveAllListeners();
                    slot.freeButton.onClick.AddListener(() => OnFreeClicked(stepIndex));
                }

                if (slot.premiumButton != null)
                {
                    slot.premiumButton.onClick.RemoveAllListeners();
                    slot.premiumButton.onClick.AddListener(() => OnPremiumClicked(stepIndex));
                }
            }
        }

        private void OnBuyPassClicked()
        {
            PlayClick();
            OpenPricingPanel();
        }

        private void OnFreeClicked(int stepIndex)
        {
            PlayClick();
            if (CubePassService.TryClaimFree(stepIndex))
                RefreshUi();
        }

        private void OnPremiumClicked(int stepIndex)
        {
            PlayClick();
            if (!CubePassService.TryGetData(out GameSaveData data)) return;

            if (!data.cubePassPremiumUnlocked)
            {
                OpenPricingPanel();
                return;
            }

            if (!CubePassService.TryClaimPremium(stepIndex))
                return;

            RefreshUi();

            var def = CubePassCatalog.GetStep(stepIndex);
            if (def != null && def.isChest && def.premiumRewards != null && def.premiumRewards.Length > 0)
                OpenChestRewardPanel(def.premiumRewards);
        }

        public void OpenPricingPanel()
        {
            if (pricingPanel == null)
                pricingPanel = CubePassPricingPanel.Ensure(transform);
            if (pricingPanel != null)
                pricingPanel.Open();
        }

        public void OpenChestRewardPanel(CubePassRewardItem[] rewards)
        {
            if (chestRewardPanel == null)
                chestRewardPanel = CubePassChestRewardPanel.Ensure(transform);
            if (chestRewardPanel != null)
                chestRewardPanel.Open(rewards, coinSprite, gemSprite, hammerSprite, freezeSprite);
        }

        private void TryPlayFirstOpenConfetti()
        {
            if (!CubePassService.TryGetData(out GameSaveData data)) return;
            if (data.cubePassFirstOpenConfettiShown) return;

            data.cubePassFirstOpenConfettiShown = true;
            if (SaveDataService.HasInstance)
                SaveDataService.Instance.Save();

            GameObject host = cardRect != null ? cardRect.gameObject : gameObject;
            confettiEffect = UIConfettiEffect.AttachTo(host);
            if (confettiEffect != null)
                confettiEffect.Play();
        }

        public void RefreshUi()
        {
            if (!CubePassService.TryGetData(out GameSaveData data))
            {
                // Still paint authored defaults when save is not ready (edit-mode peek).
                RefreshSeasonTimer();
                return;
            }

            RefreshSeasonTimer();
            RefreshProgress(data);
            RefreshBuyButton(data);
            RefreshSteps(data);
        }

        private void RefreshSeasonTimer()
        {
            if (seasonTimerText != null)
                seasonTimerText.text = CubePassService.FormatSeasonCountdown();
        }

        private void RefreshProgress(GameSaveData data)
        {
            CubePassService.GetProgressInCurrentStep(data, out int cur, out int need, out int stepNum);

            if (progressFractionText != null)
            {
                progressFractionText.text = $"{cur} / {need}";
                progressFractionText.color = Color.white;
            }

            if (progressStepText != null)
                progressStepText.text = stepNum.ToString();

            if (progressFill != null)
                progressFill.fillAmount = need > 0 ? Mathf.Clamp01((float)cur / need) : 1f;
        }

        private void RefreshBuyButton(GameSaveData data)
        {
            bool showBuy = !data.cubePassPremiumUnlocked;
            if (buyPassButtonRoot != null)
                buyPassButtonRoot.SetActive(showBuy);
            else if (buyPassButton != null)
                buyPassButton.gameObject.SetActive(showBuy);
        }

        private void RefreshSteps(GameSaveData data)
        {
            if (steps == null) return;

            for (int i = 0; i < steps.Length && i < CubePassCatalog.StepCount; i++)
            {
                CubePassStepSlot slot = steps[i];
                if (slot == null) continue;

                int stepIndex = i + 1;
                var def = CubePassCatalog.GetStep(stepIndex);
                bool reached = data.cubePassPoints >= def.pointsRequired;

                // Icons / amounts / chest art stay scene-authored — runtime never repaints them.
                if (slot.stepBadgeBg != null)
                    slot.stepBadgeBg.color = reached ? stepReachedColor : stepLockedColor;

                bool freeClaimed = CubePassService.IsFreeClaimed(data, stepIndex);
                bool freeReady = !freeClaimed && reached;
                if (slot.freeClaimedOverlay != null)
                    slot.freeClaimedOverlay.SetActive(freeClaimed);
                if (slot.freeReadyBadge != null)
                    slot.freeReadyBadge.SetActive(freeReady);
                if (slot.freeButton != null)
                    slot.freeButton.interactable = freeReady;

                bool premiumClaimed = CubePassService.IsPremiumClaimed(data, stepIndex);
                bool premiumOwned = data.cubePassPremiumUnlocked;
                bool premiumReady = premiumOwned && !premiumClaimed && reached;

                if (slot.premiumClaimedOverlay != null)
                    slot.premiumClaimedOverlay.SetActive(premiumClaimed);
                if (slot.premiumLockOverlay != null)
                    slot.premiumLockOverlay.SetActive(!premiumClaimed && (!premiumOwned || !reached));

                if (slot.premiumButton != null)
                    slot.premiumButton.interactable = premiumReady || !premiumOwned;
            }
        }

        private void ScrollToCurrentStep()
        {
            if (scrollRect == null || steps == null || steps.Length == 0) return;
            if (!CubePassService.TryGetData(out GameSaveData data)) return;

            int stepNum = CubePassService.GetCurrentStepNumber(data);
            int idx = Mathf.Clamp(stepNum - 1, 0, steps.Length - 1);
            if (steps[idx] == null || steps[idx].root == null || scrollRect.content == null) return;

            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scrollRect.content);

            float contentH = scrollRect.content.rect.height;
            float viewH = scrollRect.viewport != null
                ? scrollRect.viewport.rect.height
                : ((RectTransform)scrollRect.transform).rect.height;
            if (contentH <= viewH + 1f)
            {
                scrollRect.verticalNormalizedPosition = 1f;
                return;
            }

            // Prefer layout-driven position; fall back to index estimate.
            float rowY = Mathf.Abs(steps[idx].root.anchoredPosition.y);
            if (rowY < 1f)
                rowY = idx * 170f;

            float norm = 1f - Mathf.Clamp01((rowY - viewH * 0.25f) / (contentH - viewH));
            scrollRect.verticalNormalizedPosition = norm;
        }

        private void CacheCardPose()
        {
            if (cardPoseCached || cardRect == null) return;
            cardRestPosition = cardRect.anchoredPosition;
            cardPoseCached = true;
        }

        private IEnumerator AnimateOpen()
        {
            wasTimePaused = Time.timeScale <= 0.01f;
            if (!wasTimePaused)
                Time.timeScale = 0f;

            CacheCardPose();
            if (canvasGroup != null) canvasGroup.alpha = 0f;
            if (cardRect != null)
            {
                cardRect.anchoredPosition = cardRestPosition + new Vector2(0f, -40f);
                cardRect.localScale = Vector3.one * 0.96f;
            }

            float t = 0f;
            while (t < OpenDuration)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / OpenDuration);
                float e = 1f - Mathf.Pow(1f - p, 3f);
                if (canvasGroup != null) canvasGroup.alpha = e;
                if (cardRect != null)
                {
                    cardRect.anchoredPosition = Vector2.Lerp(cardRestPosition + new Vector2(0f, -40f), cardRestPosition, e);
                    float jelly = 1f + Mathf.Sin(p * Mathf.PI) * 0.03f;
                    cardRect.localScale = Vector3.one * Mathf.Lerp(0.96f, 1f, e) * jelly;
                }
                yield return null;
            }

            if (canvasGroup != null) canvasGroup.alpha = 1f;
            if (cardRect != null)
            {
                cardRect.anchoredPosition = cardRestPosition;
                cardRect.localScale = Vector3.one;
            }
            animateRoutine = null;
        }

        private IEnumerator AnimateClose()
        {
            float t = 0f;
            float startA = canvasGroup != null ? canvasGroup.alpha : 1f;
            while (t < CloseDuration)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / CloseDuration);
                if (canvasGroup != null) canvasGroup.alpha = Mathf.Lerp(startA, 0f, p);
                yield return null;
            }

            if (canvasGroup != null) canvasGroup.alpha = 0f;
            if (!wasTimePaused)
                Time.timeScale = 1f;
            openRequested = false;
            gameObject.SetActive(false);
            animateRoutine = null;
        }

        private static void PlayClick()
        {
            if (GameSettingsManager.HasInstance)
            {
                GameSettingsManager.Instance.PlayClickSound();
                GameSettingsManager.Instance.TriggerHaptic();
            }
        }

        // --- Debug / editor helpers (context menu only — never auto-run) ---

        [ContextMenu("Debug/Add 2 Points")]
        public void DebugAdd2Points()
        {
            CubePassService.DebugAddPoints(2);
            RefreshUi();
        }

        [ContextMenu("Debug/Next Pass Cell")]
        public void DebugNextPassCell()
        {
            CubePassService.DebugAdvanceToNextStep();
            RefreshUi();
        }

        [ContextMenu("Debug/Unlock Premium")]
        public void DebugUnlockPremium()
        {
            CubePassService.UnlockPremium();
            RefreshUi();
        }

        [ContextMenu("Debug/Reset Pass")]
        public void DebugResetPass()
        {
            CubePassService.DebugResetPass();
            RefreshUi();
        }

        /// <summary>
        /// One-shot: push catalog icons/amounts onto authored slots.
        /// Does not run on Play — call manually from the component context menu if needed.
        /// </summary>
        [ContextMenu("Bake/Apply Catalog Icons To Slots")]
        public void BakeCatalogIconsToSlots()
        {
            if (steps == null) return;

            for (int i = 0; i < steps.Length && i < CubePassCatalog.StepCount; i++)
            {
                CubePassStepSlot slot = steps[i];
                if (slot == null) continue;

                var def = CubePassCatalog.GetStep(i + 1);
                BakeTrack(slot.freeIcons, slot.freeAmountLabels, def.freeRewards, showChest: false);
                BakeTrack(slot.premiumIcons, slot.premiumAmountLabels, def.premiumRewards, showChest: def.isChest);
                if (slot.premiumChestLabel != null)
                    slot.premiumChestLabel.SetActive(def.isChest);
                if (slot.stepNumberText != null)
                    slot.stepNumberText.text = (i + 1).ToString();
            }
        }

        private void BakeTrack(Image[] icons, TMP_Text[] labels, CubePassRewardItem[] rewards, bool showChest)
        {
            int rewardCount = rewards != null ? rewards.Length : 0;

            if (showChest)
            {
                if (icons != null)
                {
                    for (int i = 0; i < icons.Length; i++)
                    {
                        if (icons[i] == null) continue;
                        bool on = i == 0;
                        icons[i].gameObject.SetActive(on);
                        if (on && chestSprite != null)
                            icons[i].sprite = chestSprite;
                    }
                }

                if (labels != null)
                {
                    for (int i = 0; i < labels.Length; i++)
                    {
                        if (labels[i] != null)
                            labels[i].gameObject.SetActive(false);
                    }
                }

                return;
            }

            if (icons != null)
            {
                for (int i = 0; i < icons.Length; i++)
                {
                    if (icons[i] == null) continue;
                    bool on = i < rewardCount;
                    icons[i].gameObject.SetActive(on);
                    if (on)
                    {
                        Sprite s = SpriteFor(rewards[i].kind);
                        if (s != null) icons[i].sprite = s;
                    }
                }
            }

            if (labels != null)
            {
                for (int i = 0; i < labels.Length; i++)
                {
                    if (labels[i] == null) continue;
                    bool on = i < rewardCount;
                    labels[i].gameObject.SetActive(on);
                    if (on)
                        labels[i].text = FormatAmount(rewards[i]);
                }
            }
        }

        private static string FormatAmount(CubePassRewardItem item)
        {
            return item.kind switch
            {
                CubePassRewardKind.Coins => item.amount >= 1000 ? $"{item.amount / 1000f:0.#}k" : item.amount.ToString(),
                CubePassRewardKind.Gems => item.amount.ToString(),
                _ => $"x{item.amount}"
            };
        }

        private Sprite SpriteFor(CubePassRewardKind kind)
        {
            return kind switch
            {
                CubePassRewardKind.Coins => coinSprite,
                CubePassRewardKind.Gems => gemSprite,
                CubePassRewardKind.Hammer => hammerSprite,
                CubePassRewardKind.Freeze => freezeSprite,
                _ => coinSprite
            };
        }
    }
}
