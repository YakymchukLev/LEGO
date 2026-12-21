using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LegoPuzzle.Runtime
{
    public enum CaseTier
    {
        Common,
        Epic
    }

    /// <summary>Booster kinds a case can drop. Order == reward slot order.</summary>
    public enum CaseBoosterKind
    {
        Hammer = 0,
        Freeze = 1,
        Hint = 2
    }

    [Serializable]
    public class CaseTierConfig
    {
        public string displayName = "COMMON CASE";
        [Tooltip("Price in coins.")]
        public int price = 200;
        [Tooltip("Minimum number of boosters dropped by one case.")]
        public int minBoosters = 1;
        [Tooltip("Maximum number of boosters dropped by one case.")]
        public int maxBoosters = 2;
        [Tooltip("Charges granted per normal booster drop.")]
        public int chargesPerBooster = 1;
        [Range(0f, 1f)]
        [Tooltip("Chance (per dropped booster) to be a RARE drop worth 'rareCharges'.")]
        public float rareChance = 0f;
        public int rareCharges = 3;

        [Header("Chest sprites")]
        public Sprite closedSprite;
        public Sprite openSprite;
    }

    /// <summary>One offer card (silver / gold chest) in the shop. All references are scene objects.</summary>
    [Serializable]
    public class CaseOfferView
    {
        public RectTransform root;
        public RectTransform chestRect;
        public Image chestImage;
        public Image glowImage;
        public Image[] sparkles;
        public TMP_Text nameLabel;
        public TMP_Text rangeLabel;
        public Button buyButton;
        public GameObject buyCoinIcon;
        public TMP_Text buyLabel;
        public Button freeAdButton;
        public Image freeAdBackground;
        public TMP_Text freeAdLabel;
        public GameObject rareHint;
    }

    [Serializable]
    public class CaseRewardSlot
    {
        public RectTransform root;
        public Image icon;
        public TMP_Text amountLabel;
    }

    /// <summary>
    /// Menu "Case Shop": buy random booster cases for coins, open a free case by watching a rewarded ad,
    /// progress bar towards a free Epic case, tap-to-open reveal with an optional "x2 for ad".
    /// Every visual object lives in the Menu scene (built once in the editor) — runtime only
    /// updates texts, sprites, colors and positions.
    /// </summary>
    public class CaseShopPanel : MonoBehaviour
    {
        public static CaseShopPanel Instance { get; private set; }

        private enum StageState { None, Waiting, Opening, Revealed }

        private enum OpenSource { Paid, FreeAd, FreeBonus }

        private struct Drop
        {
            public CaseBoosterKind kind;
            public int charges;
            public bool rare;
        }

        // ------------------------------------------------------------------ config

        [Header("Case configuration")]
        [SerializeField] private CaseTierConfig commonConfig = new CaseTierConfig
        {
            displayName = "COMMON CASE",
            price = 200,
            minBoosters = 1,
            maxBoosters = 2,
            chargesPerBooster = 1,
            rareChance = 0f,
            rareCharges = 3
        };

        [SerializeField] private CaseTierConfig epicConfig = new CaseTierConfig
        {
            displayName = "EPIC CASE",
            price = 500,
            minBoosters = 4,
            maxBoosters = 6,
            chargesPerBooster = 1,
            rareChance = 0.15f,
            rareCharges = 3
        };

        [Header("Free case & bonus")]
        [Tooltip("Hours between free rewarded-ad Common cases.")]
        [SerializeField] private float freeAdCooldownHours = 4f;
        [Tooltip("Opened cases needed to earn a free Epic case.")]
        [SerializeField] private int casesForBonus = 5;

        [Header("Booster icons")]
        [SerializeField] private Sprite hammerSprite;
        [SerializeField] private Sprite freezeSprite;
        [SerializeField] private Sprite hintSprite;

        // ------------------------------------------------------------------ shop UI

        [Header("Shop UI (scene authored)")]
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private RectTransform card;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button backdropButton;
        [SerializeField] private RectTransform coinsPill;
        [SerializeField] private TMP_Text coinsLabel;
        [SerializeField] private TMP_Text bonusLabel;
        [SerializeField] private TMP_Text bonusCountLabel;
        [SerializeField] private RectTransform bonusFill;
        [SerializeField] private Image bonusFillImage;
        [SerializeField] private RectTransform bonusChestIcon;
        [SerializeField] private CaseOfferView commonOffer;
        [SerializeField] private CaseOfferView epicOffer;
        [SerializeField] private CanvasGroup toastGroup;
        [SerializeField] private TMP_Text toastLabel;

        // ------------------------------------------------------------------ opening stage UI

        [Header("Opening stage (scene authored)")]
        [SerializeField] private GameObject stageRoot;
        [SerializeField] private Button stageTapButton;
        [SerializeField] private TMP_Text stageTitle;
        [SerializeField] private RectTransform stageChest;
        [SerializeField] private Image stageChestImage;
        [SerializeField] private Image stageGlow;
        [SerializeField] private RectTransform stageRays;
        [SerializeField] private Image stageRaysImage;
        [SerializeField] private Image stageFlash;
        [SerializeField] private TMP_Text tapHint;
        [SerializeField] private Image[] stageSparks;
        [SerializeField] private Image[] flyIcons;
        [SerializeField] private RectTransform rewardsPanel;
        [SerializeField] private CanvasGroup rewardsGroup;
        [SerializeField] private RectTransform rewardsRow;
        [SerializeField] private TMP_Text rewardsTitle;
        [SerializeField] private GameObject rareLabel;
        [SerializeField] private CaseRewardSlot[] rewardSlots = new CaseRewardSlot[3];
        [SerializeField] private RectTransform buttonsArea;
        [SerializeField] private CanvasGroup buttonsGroup;
        [SerializeField] private Button doubleButton;
        [SerializeField] private Button openMoreButton;
        [SerializeField] private GameObject openMoreCoinIcon;
        [SerializeField] private TMP_Text openMorePriceLabel;
        [SerializeField] private Button collectButton;

        // ------------------------------------------------------------------ state

        private StageState stageState = StageState.None;
        private CaseTier currentTier;
        private OpenSource currentSource;
        private readonly List<Drop> drops = new List<Drop>();
        private readonly int[] totals = new int[3];
        private readonly int[] landedTotals = new int[3];
        private readonly float[] slotLandTime = new float[3];
        private bool[] dropLanded = new bool[0];
        private bool doubled;
        private bool openRequested;
        private bool awaitingAd;

        private Coroutine animateRoutine;
        private Coroutine openRoutine;
        private Coroutine toastRoutine;
        private Coroutine doubleRoutine;
        private Coroutine bonusRoutine;

        private float uiTimer;
        private float shownBonusProgress = -1f;
        private bool cachedPoses;
        private Vector2 chestStagePos;
        private Vector2 rewardsRestPos;
        private Vector2 epicChestBasePos;
        private Vector2 coinsPillBasePos;
        private float stageClock;
        private float buttonsStartTime;
        private float[] sparkAngles = new float[0];

        private const float OpenAnimDuration = 0.26f;
        private const float ShakeTime = 0.32f;
        private const float FlyStagger = 0.05f;
        private const float FlyDuration = 0.35f;
        private const float RevealTail = 0.15f;

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            CachePoses();
            BindButtons();
            ApplySprites();
        }

        private void Start()
        {
            // Scene may have been saved with the panel active for editing — hide once at boot.
            if (Application.isPlaying && !openRequested && gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            if (CoinManager.HasInstance)
                CoinManager.Instance.OnCoinsChanged += OnCoinsChanged;
        }

        private void OnDisable()
        {
            if (CoinManager.HasInstance)
                CoinManager.Instance.OnCoinsChanged -= OnCoinsChanged;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void CachePoses()
        {
            if (cachedPoses) return;
            cachedPoses = true;

            if (stageChest != null) chestStagePos = stageChest.anchoredPosition;
            if (rewardsPanel != null) rewardsRestPos = rewardsPanel.anchoredPosition;
            if (epicOffer != null && epicOffer.chestRect != null) epicChestBasePos = epicOffer.chestRect.anchoredPosition;
            if (coinsPill != null) coinsPillBasePos = coinsPill.anchoredPosition;
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
        }

        private void BindButtons()
        {
            Bind(closeButton, Close);
            Bind(backdropButton, Close);
            Bind(stageTapButton, OnStageTapped);
            Bind(doubleButton, OnDoubleClicked);
            Bind(openMoreButton, OnOpenMoreClicked);
            Bind(collectButton, CloseStage);

            if (commonOffer != null)
            {
                Bind(commonOffer.buyButton, () => OnBuyClicked(CaseTier.Common));
                Bind(commonOffer.freeAdButton, OnFreeAdClicked);
            }

            if (epicOffer != null)
                Bind(epicOffer.buyButton, () => OnBuyClicked(CaseTier.Epic));
        }

        private static void Bind(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button == null) return;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(action);
        }

        private void ApplySprites()
        {
            if (commonOffer != null && commonOffer.chestImage != null && commonConfig.closedSprite != null)
                commonOffer.chestImage.sprite = commonConfig.closedSprite;
            if (epicOffer != null && epicOffer.chestImage != null && epicConfig.closedSprite != null)
                epicOffer.chestImage.sprite = epicConfig.closedSprite;
        }

        // ------------------------------------------------------------------ public api

        public void Open()
        {
            if (!CaseShopButton.IsUnlocked())
            {
                CaseShopButton.ShowLockedFloatingHint();
                return;
            }

            openRequested = true;

            // Hide offer BEFORE activation so the first frame is backdrop-only.
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.interactable = true;
                canvasGroup.blocksRaycasts = true;
            }
            if (card != null)
            {
                card.gameObject.SetActive(true);
                card.localScale = Vector3.zero;
                CanvasGroup cardCg = card.GetComponent<CanvasGroup>();
                if (cardCg == null) cardCg = card.gameObject.AddComponent<CanvasGroup>();
                cardCg.alpha = 0f;
                cardCg.interactable = false;
                cardCg.blocksRaycasts = false;
            }

            if (!gameObject.activeSelf)
                gameObject.SetActive(true);

            CachePoses();
            transform.SetAsLastSibling();

            stageState = StageState.None;
            if (stageRoot != null) stageRoot.SetActive(false);

            RefreshShop(true);

            if (animateRoutine != null) StopCoroutine(animateRoutine);
            animateRoutine = StartCoroutine(AnimateOpenSequenced());
            PlayClick();
        }

        public void Close()
        {
            if (!isActiveAndEnabled) return;

            if (stageState != StageState.None)
            {
                CloseStage();
                return;
            }

            if (animateRoutine != null) StopCoroutine(animateRoutine);
            animateRoutine = StartCoroutine(AnimateClose());
        }

        /// <summary>True when the free ad case or the bonus Epic case can be claimed right now.</summary>
        public static bool HasFreeCaseAvailable()
        {
            if (!CaseShopButton.IsUnlocked()) return false;
            if (!SaveDataService.HasInstance || SaveDataService.Instance.Data == null) return false;
            GameSaveData data = SaveDataService.Instance.Data;
            if (data.caseShopFreeAdReadyUtcTicks <= DateTime.UtcNow.Ticks) return true;

            CaseShopPanel panel = Instance;
            int needed = panel != null ? Mathf.Max(1, panel.casesForBonus) : 5;
            return data.caseShopBonusProgress >= needed;
        }

        // ------------------------------------------------------------------ shop refresh

        private void RefreshShop(bool snapBonus)
        {
            RefreshCoins();
            RefreshOffers();
            RefreshFreeAdButton();
            RefreshBonus(snapBonus);
        }

        private void OnCoinsChanged(int _)
        {
            RefreshCoins();
            if (stageState == StageState.Revealed) RefreshRevealButtons();
        }

        private void RefreshCoins()
        {
            if (coinsLabel != null)
                coinsLabel.text = GetCoins().ToString("N0");
        }

        private static int GetCoins()
        {
            if (CoinManager.HasInstance) return CoinManager.Instance.Coins;
            if (SaveDataService.HasInstance && SaveDataService.Instance.Data != null)
                return SaveDataService.Instance.Data.coins;
            return 0;
        }

        private CaseTierConfig GetConfig(CaseTier tier)
        {
            return tier == CaseTier.Epic ? epicConfig : commonConfig;
        }

        private bool IsBonusReady()
        {
            if (!SaveDataService.HasInstance || SaveDataService.Instance.Data == null) return false;
            return SaveDataService.Instance.Data.caseShopBonusProgress >= Mathf.Max(1, casesForBonus);
        }

        private void RefreshOffers()
        {
            RefreshOffer(commonOffer, commonConfig, false);
            RefreshOffer(epicOffer, epicConfig, IsBonusReady());
        }

        private void RefreshOffer(CaseOfferView offer, CaseTierConfig cfg, bool free)
        {
            if (offer == null) return;

            if (offer.nameLabel != null) offer.nameLabel.text = cfg.displayName;
            if (offer.rangeLabel != null)
            {
                offer.rangeLabel.text = cfg.minBoosters == cfg.maxBoosters
                    ? $"{cfg.minBoosters} BOOSTERS"
                    : $"{cfg.minBoosters}-{cfg.maxBoosters} BOOSTERS";
            }

            if (offer.rareHint != null) offer.rareHint.SetActive(cfg.rareChance > 0f);

            if (offer.buyCoinIcon != null) offer.buyCoinIcon.SetActive(!free);
            if (offer.buyLabel != null) offer.buyLabel.text = free ? "FREE!" : cfg.price.ToString();
        }

        private void RefreshFreeAdButton()
        {
            if (commonOffer == null || commonOffer.freeAdButton == null) return;

            long ready = SaveDataService.HasInstance && SaveDataService.Instance.Data != null
                ? SaveDataService.Instance.Data.caseShopFreeAdReadyUtcTicks
                : 0;
            long now = DateTime.UtcNow.Ticks;
            bool available = ready <= now;

            if (commonOffer.freeAdLabel != null)
            {
                if (available)
                {
                    commonOffer.freeAdLabel.text = "FREE";
                }
                else
                {
                    TimeSpan left = TimeSpan.FromTicks(ready - now);
                    commonOffer.freeAdLabel.text = left.TotalHours >= 1d
                        ? $"{(int)left.TotalHours:00}:{left.Minutes:00}:{left.Seconds:00}"
                        : $"{left.Minutes:00}:{left.Seconds:00}";
                }
            }

            if (commonOffer.freeAdBackground != null)
            {
                commonOffer.freeAdBackground.color = available
                    ? new Color(1f, 0.55f, 0.15f, 1f)
                    : new Color(0.55f, 0.58f, 0.64f, 1f);
            }
        }

        private void RefreshBonus(bool snap)
        {
            int target = Mathf.Max(1, casesForBonus);
            int progress = 0;
            if (SaveDataService.HasInstance && SaveDataService.Instance.Data != null)
                progress = Mathf.Clamp(SaveDataService.Instance.Data.caseShopBonusProgress, 0, target);

            if (bonusCountLabel != null) bonusCountLabel.text = $"{progress}/{target}";

            if (bonusLabel != null)
            {
                int left = target - progress;
                if (left <= 0)
                    bonusLabel.text = "EPIC CASE IS FREE! CLAIM IT BELOW!";
                else
                    bonusLabel.text = $"OPEN {left} MORE {(left == 1 ? "CASE" : "CASES")} - GET EPIC CASE FREE!";
            }

            if (bonusFillImage != null)
            {
                bonusFillImage.color = progress >= target
                    ? new Color(1f, 0.82f, 0.2f, 1f)
                    : new Color(0.25f, 0.8f, 0.4f, 1f);
            }

            float targetFill = progress / (float)target;
            if (snap || shownBonusProgress < 0f)
            {
                shownBonusProgress = targetFill;
                SetBonusFill(targetFill);
            }
            else if (!Mathf.Approximately(shownBonusProgress, targetFill))
            {
                if (bonusRoutine != null) StopCoroutine(bonusRoutine);
                if (isActiveAndEnabled)
                    bonusRoutine = StartCoroutine(AnimateBonusFill(shownBonusProgress, targetFill));
                else
                {
                    shownBonusProgress = targetFill;
                    SetBonusFill(targetFill);
                }
            }
        }

        private void SetBonusFill(float value)
        {
            if (bonusFill == null) return;
            Vector2 max = bonusFill.anchorMax;
            max.x = Mathf.Clamp01(value);
            bonusFill.anchorMax = max;
            bonusFill.gameObject.SetActive(value > 0.001f);
        }

        private IEnumerator AnimateBonusFill(float from, float to)
        {
            float t = 0f;
            const float dur = 0.5f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float v = Mathf.Lerp(from, to, EaseOut(Mathf.Clamp01(t / dur)));
                shownBonusProgress = v;
                SetBonusFill(v);
                yield return null;
            }

            shownBonusProgress = to;
            SetBonusFill(to);

            if (bonusChestIcon != null)
                StartCoroutine(PopRect(bonusChestIcon, 1.25f, 0.25f));

            bonusRoutine = null;
        }

        // ------------------------------------------------------------------ update

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (stageState == StageState.None)
            {
                AnimateEpicIdle();
                uiTimer -= dt;
                if (uiTimer <= 0f)
                {
                    uiTimer = 0.25f;
                    RefreshFreeAdButton();
                }
            }
            else
            {
                stageClock += dt;
                AnimateStageIdle();
            }
        }

        private void AnimateEpicIdle()
        {
            if (epicOffer == null) return;
            float t = Time.unscaledTime;

            if (epicOffer.chestRect != null)
            {
                float hop = Mathf.Abs(Mathf.Sin(t * 2.4f));
                epicOffer.chestRect.anchoredPosition = epicChestBasePos + new Vector2(0f, hop * 16f);
                float squash = 1f + 0.035f * Mathf.Sin(t * 4.8f + 1.2f);
                epicOffer.chestRect.localScale = new Vector3(squash, 2f - squash, 1f);
            }

            if (epicOffer.glowImage != null)
            {
                Color c = epicOffer.glowImage.color;
                c.a = 0.55f + 0.25f * Mathf.Sin(t * 2.2f);
                epicOffer.glowImage.color = c;
                float gs = 1f + 0.06f * Mathf.Sin(t * 2.2f);
                epicOffer.glowImage.rectTransform.localScale = new Vector3(gs, gs, 1f);
            }

            if (epicOffer.sparkles != null)
            {
                for (int i = 0; i < epicOffer.sparkles.Length; i++)
                {
                    Image s = epicOffer.sparkles[i];
                    if (s == null) continue;
                    float phase = t * 2.6f + i * 2.1f;
                    float tw = Mathf.Clamp01(Mathf.Sin(phase) * 0.5f + 0.5f);
                    float sc = 0.35f + 0.85f * tw;
                    s.rectTransform.localScale = new Vector3(sc, sc, 1f);
                    s.rectTransform.localEulerAngles = new Vector3(0f, 0f, phase * 20f);
                    Color c = s.color;
                    c.a = tw;
                    s.color = c;
                }
            }
        }

        private void AnimateStageIdle()
        {
            if (stageRays != null && stageRays.gameObject.activeSelf)
                stageRays.localEulerAngles = new Vector3(0f, 0f, -stageClock * 18f);

            if (stageState == StageState.Waiting)
            {
                if (stageChest != null)
                {
                    float phase = stageClock % 1.35f;
                    float knock = phase < 0.42f ? 1f - phase / 0.42f : 0f;
                    float rot = Mathf.Sin(stageClock * 46f) * (2.2f + 7f * knock);
                    float x = Mathf.Sin(stageClock * 57f) * (2f + 7f * knock);
                    float hop = knock > 0f ? Mathf.Sin(knock * Mathf.PI) * 10f : 0f;
                    stageChest.anchoredPosition = chestStagePos + new Vector2(x, hop);
                    stageChest.localEulerAngles = new Vector3(0f, 0f, rot);
                    float breathe = 1f + 0.025f * Mathf.Sin(stageClock * 3.2f) + 0.03f * knock;
                    stageChest.localScale = new Vector3(breathe, breathe, 1f);
                }

                if (tapHint != null)
                {
                    Color c = tapHint.color;
                    c.a = 0.55f + 0.45f * (Mathf.Sin(stageClock * 4f) * 0.5f + 0.5f);
                    tapHint.color = c;
                }

                if (stageGlow != null && stageGlow.gameObject.activeSelf)
                {
                    Color c = stageGlow.color;
                    c.a = 0.25f + 0.1f * Mathf.Sin(stageClock * 3f);
                    stageGlow.color = c;
                }
            }
            else if (stageState == StageState.Revealed)
            {
                if (stageGlow != null)
                {
                    Color c = stageGlow.color;
                    c.a = 0.85f + 0.15f * Mathf.Sin(stageClock * 3f);
                    stageGlow.color = c;
                    float gs = 1f + 0.05f * Mathf.Sin(stageClock * 2.4f);
                    stageGlow.rectTransform.localScale = new Vector3(gs, gs, 1f);
                }
            }
        }

        // ------------------------------------------------------------------ purchases

        private void OnBuyClicked(CaseTier tier)
        {
            if (stageState != StageState.None || awaitingAd) return;

            CaseTierConfig cfg = GetConfig(tier);
            Button btn = tier == CaseTier.Epic ? epicOffer?.buyButton : commonOffer?.buyButton;

            if (tier == CaseTier.Epic && IsBonusReady())
            {
                SaveDataService.Instance.Data.caseShopBonusProgress = 0;
                BeginOpen(tier, OpenSource.FreeBonus);
                return;
            }

            if (!TrySpendCoins(cfg.price))
            {
                ShowNotEnoughCoins(btn != null ? btn.transform as RectTransform : null);
                return;
            }

            BeginOpen(tier, OpenSource.Paid);
        }

        private void OnFreeAdClicked()
        {
            if (stageState != StageState.None || awaitingAd) return;
            if (!SaveDataService.HasInstance || SaveDataService.Instance.Data == null) return;

            long ready = SaveDataService.Instance.Data.caseShopFreeAdReadyUtcTicks;
            if (ready > DateTime.UtcNow.Ticks)
            {
                RefreshFreeAdButton();
                ShowToast("FREE CASE IS ON COOLDOWN");
                ShakeRect(commonOffer.freeAdButton != null ? commonOffer.freeAdButton.transform as RectTransform : null);
                return;
            }

            awaitingAd = true;
            RewardedAdBridge.Show("case_free_common", success =>
            {
                awaitingAd = false;
                if (!success)
                {
                    ShowToast("AD NOT AVAILABLE");
                    return;
                }

                if (!this || stageState != StageState.None) return;

                long cooldown = (long)(Mathf.Max(0f, freeAdCooldownHours) * TimeSpan.TicksPerHour);
                SaveDataService.Instance.Data.caseShopFreeAdReadyUtcTicks = DateTime.UtcNow.Ticks + cooldown;
                BeginOpen(CaseTier.Common, OpenSource.FreeAd);
            });
        }

        private static bool TrySpendCoins(int price)
        {
            if (price <= 0) return true;
            if (!CoinManager.HasInstance) return false;
            return CoinManager.Instance.SpendCoins(price);
        }

        private void ShowNotEnoughCoins(RectTransform shakeTarget)
        {
            ShowToast("NOT ENOUGH COINS!");
            ShakeRect(shakeTarget);
            ShakeRect(coinsPill);
            if (GameSettingsManager.HasInstance)
                GameSettingsManager.Instance.TriggerHaptic();
        }

        // ------------------------------------------------------------------ rolling

        private void RollRewards(CaseTier tier)
        {
            CaseTierConfig cfg = GetConfig(tier);
            drops.Clear();
            for (int i = 0; i < totals.Length; i++) totals[i] = 0;

            int min = Mathf.Max(1, cfg.minBoosters);
            int max = Mathf.Max(min, cfg.maxBoosters);
            int count = UnityEngine.Random.Range(min, max + 1);

            for (int i = 0; i < count; i++)
            {
                bool rare = cfg.rareChance > 0f && UnityEngine.Random.value < cfg.rareChance;
                Drop drop = new Drop
                {
                    kind = (CaseBoosterKind)UnityEngine.Random.Range(0, 3),
                    rare = rare,
                    charges = Mathf.Max(1, rare ? cfg.rareCharges : cfg.chargesPerBooster)
                };
                drops.Add(drop);
                totals[(int)drop.kind] += drop.charges;
            }
        }

        private static void GrantCharges(int[] amounts)
        {
            if (!SaveDataService.HasInstance || SaveDataService.Instance.Data == null) return;
            GameSaveData data = SaveDataService.Instance.Data;
            data.hammerCharges += amounts[(int)CaseBoosterKind.Hammer];
            data.freezeCharges += amounts[(int)CaseBoosterKind.Freeze];
            data.hintCharges += amounts[(int)CaseBoosterKind.Hint];
        }

        // ------------------------------------------------------------------ opening stage

        private void BeginOpen(CaseTier tier, OpenSource source)
        {
            currentTier = tier;
            currentSource = source;
            doubled = false;

            RollRewards(tier);
            GrantCharges(totals);

            GameSaveData data = SaveDataService.Instance.Data;
            data.caseShopTotalOpened++;
            if (source != OpenSource.FreeBonus)
                data.caseShopBonusProgress = Mathf.Min(Mathf.Max(1, casesForBonus), data.caseShopBonusProgress + 1);
            SaveDataService.Instance.Save();

            ShowStage();
        }

        private void ShowStage()
        {
            if (stageRoot == null)
            {
                Debug.LogWarning("[CaseShop] Opening stage is missing in the scene.");
                return;
            }

            CachePoses();
            CaseTierConfig cfg = GetConfig(currentTier);
            bool epic = currentTier == CaseTier.Epic;

            if (openRoutine != null) StopCoroutine(openRoutine);
            if (doubleRoutine != null) StopCoroutine(doubleRoutine);
            openRoutine = null;
            doubleRoutine = null;

            if (card != null) card.gameObject.SetActive(false);
            stageRoot.SetActive(true);
            stageRoot.transform.SetAsLastSibling();
            stageClock = 0f;
            stageState = StageState.Waiting;

            if (stageTitle != null) stageTitle.text = cfg.displayName;

            if (stageChestImage != null)
            {
                stageChestImage.sprite = cfg.closedSprite;
                stageChestImage.color = Color.white;
            }

            if (stageChest != null)
            {
                stageChest.anchoredPosition = chestStagePos;
                stageChest.localEulerAngles = Vector3.zero;
                stageChest.localScale = Vector3.one;
            }

            Color glowColor = epic ? new Color(1f, 0.82f, 0.28f, 1f) : new Color(0.7f, 0.88f, 1f, 1f);
            if (stageGlow != null)
            {
                stageGlow.gameObject.SetActive(true);
                Color c = glowColor; c.a = 0.28f;
                stageGlow.color = c;
                stageGlow.rectTransform.localScale = Vector3.one * 0.75f;
            }

            if (stageRays != null)
            {
                stageRays.gameObject.SetActive(false);
                if (stageRaysImage != null)
                {
                    Color c = glowColor; c.a = 0f;
                    stageRaysImage.color = c;
                }
            }

            if (stageFlash != null)
            {
                Color c = stageFlash.color; c.a = 0f;
                stageFlash.color = c;
            }

            if (tapHint != null)
            {
                tapHint.gameObject.SetActive(true);
                tapHint.text = "TAP TO OPEN";
                Color c = tapHint.color; c.a = 1f; tapHint.color = c;
            }

            HideSparksAndFlyIcons();

            if (rewardsGroup != null) rewardsGroup.alpha = 0f;
            if (rewardsPanel != null) rewardsPanel.anchoredPosition = rewardsRestPos - new Vector2(0f, 90f);
            if (buttonsGroup != null) { buttonsGroup.alpha = 0f; buttonsGroup.interactable = false; buttonsGroup.blocksRaycasts = false; }
            if (rareLabel != null) rareLabel.SetActive(false);
            if (rewardsTitle != null) rewardsTitle.text = "REWARDS";

            dropLanded = new bool[drops.Count];
            for (int i = 0; i < 3; i++)
            {
                landedTotals[i] = 0;
                slotLandTime[i] = -1f;
                CaseRewardSlot slot = GetSlot(i);
                if (slot == null || slot.root == null) continue;
                bool used = totals[i] > 0;
                slot.root.gameObject.SetActive(used);
                slot.root.localScale = Vector3.zero;
                if (slot.icon != null) slot.icon.sprite = GetBoosterSprite((CaseBoosterKind)i);
                if (slot.amountLabel != null) slot.amountLabel.text = "x0";
            }

            if (rewardsRow != null) LayoutRebuilder.ForceRebuildLayoutImmediate(rewardsRow);

            sparkAngles = new float[stageSparks != null ? stageSparks.Length : 0];
            for (int i = 0; i < sparkAngles.Length; i++)
                sparkAngles[i] = (i / (float)Mathf.Max(1, sparkAngles.Length)) * 360f + UnityEngine.Random.Range(-14f, 14f);

            // Pop the chest in.
            StartCoroutine(PopStageChestIn());

            if (GameSettingsManager.HasInstance) GameSettingsManager.Instance.PlayClickSound();
        }

        private IEnumerator PopStageChestIn()
        {
            if (stageChest == null) yield break;
            float t = 0f;
            const float dur = 0.3f;
            while (t < dur && stageState == StageState.Waiting && stageClock < 0.5f)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / dur);
                float s = EaseOutBack(p);
                // Shake/hop in Update drives position & rotation; scale is applied here only briefly.
                stageChest.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
        }

        private void OnStageTapped()
        {
            switch (stageState)
            {
                case StageState.Waiting:
                    if (openRoutine != null) StopCoroutine(openRoutine);
                    openRoutine = StartCoroutine(OpenRoutine());
                    break;
                case StageState.Opening:
                    // Tap to skip the animation.
                    if (openRoutine != null) StopCoroutine(openRoutine);
                    openRoutine = null;
                    FinalizeReveal();
                    break;
            }
        }

        private float TotalOpenDuration()
        {
            int n = Mathf.Max(1, drops.Count);
            return ShakeTime + 0.05f + (n - 1) * FlyStagger + FlyDuration + RevealTail;
        }

        private IEnumerator OpenRoutine()
        {
            stageState = StageState.Opening;
            if (tapHint != null) tapHint.gameObject.SetActive(false);

            float total = TotalOpenDuration();
            buttonsStartTime = total - RevealTail - 0.05f;
            bool swapped = false;
            float t = 0f;

            while (t < total)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                EvaluateOpenTimeline(t, ref swapped);
                yield return null;
            }

            openRoutine = null;
            FinalizeReveal();
        }

        private void EvaluateOpenTimeline(float t, ref bool swapped)
        {
            CaseTierConfig cfg = GetConfig(currentTier);
            bool epic = currentTier == CaseTier.Epic;

            if (t < ShakeTime)
            {
                float p = t / ShakeTime;
                float rot = Mathf.Sin(t * 95f) * Mathf.Lerp(6f, 13f, p);
                float x = Mathf.Sin(t * 120f) * Mathf.Lerp(3f, 10f, p);
                float s = Mathf.Lerp(1f, 1.14f, EaseOut(p));
                if (stageChest != null)
                {
                    stageChest.anchoredPosition = chestStagePos + new Vector2(x, 0f);
                    stageChest.localEulerAngles = new Vector3(0f, 0f, rot);
                    stageChest.localScale = new Vector3(s, s, 1f);
                }

                if (stageGlow != null)
                {
                    Color c = stageGlow.color;
                    c.a = Mathf.Lerp(0.28f, 0.6f, p);
                    stageGlow.color = c;
                }

                return;
            }

            float a = t - ShakeTime;

            if (!swapped)
            {
                swapped = true;
                if (stageChestImage != null && cfg.openSprite != null)
                    stageChestImage.sprite = cfg.openSprite;
                if (stageRays != null) stageRays.gameObject.SetActive(true);
                if (GameSettingsManager.HasInstance)
                {
                    GameSettingsManager.Instance.PlayClickSound();
                    GameSettingsManager.Instance.TriggerHaptic();
                }
            }

            // Chest pop + lift.
            float popT = Mathf.Clamp01(a / 0.4f);
            float sc = 1f + 0.14f * Mathf.Cos(popT * Mathf.PI * 2.2f) * (1f - popT);
            if (stageChest != null)
            {
                stageChest.localScale = new Vector3(sc, sc, 1f);
                stageChest.localEulerAngles = Vector3.zero;
                stageChest.anchoredPosition = chestStagePos + new Vector2(0f, 24f * EaseOut(Mathf.Clamp01(a / 0.4f)));
            }

            // Flash.
            if (stageFlash != null)
            {
                Color c = stageFlash.color;
                c.a = a < 0.3f ? 0.95f * (1f - a / 0.3f) : 0f;
                stageFlash.color = c;
            }

            // Glow + rays.
            float g = EaseOut(Mathf.Clamp01(a / 0.45f));
            if (stageGlow != null)
            {
                Color c = stageGlow.color;
                c.a = Mathf.Lerp(0.6f, 0.9f, g);
                stageGlow.color = c;
                float gs = Mathf.Lerp(0.75f, 1f, g);
                stageGlow.rectTransform.localScale = new Vector3(gs, gs, 1f);
            }

            if (stageRaysImage != null)
            {
                Color c = stageRaysImage.color;
                c.a = g * (epic ? 0.65f : 0.5f);
                stageRaysImage.color = c;
            }

            // Rewards panel slides up.
            float pa = Mathf.Clamp01((a - 0.05f) / 0.35f);
            if (rewardsGroup != null) rewardsGroup.alpha = pa;
            if (rewardsPanel != null)
                rewardsPanel.anchoredPosition = rewardsRestPos - new Vector2(0f, 90f * (1f - EaseOut(pa)));

            // Sparks.
            if (stageSparks != null)
            {
                float sp = Mathf.Clamp01(a / 0.6f);
                for (int i = 0; i < stageSparks.Length; i++)
                {
                    Image s = stageSparks[i];
                    if (s == null) continue;
                    bool on = sp < 1f;
                    s.gameObject.SetActive(on);
                    if (!on) continue;
                    float ang = sparkAngles[i] * Mathf.Deg2Rad;
                    float dist = (260f + 40f * (i % 3)) * EaseOut(sp);
                    s.rectTransform.anchoredPosition = chestStagePos + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist + new Vector2(0f, 40f);
                    float ss = Mathf.Lerp(0.5f, 1.2f, Mathf.Sin(sp * Mathf.PI));
                    s.rectTransform.localScale = new Vector3(ss, ss, 1f);
                    s.rectTransform.localEulerAngles = new Vector3(0f, 0f, sp * 180f);
                    Color c = s.color;
                    c.a = 1f - sp;
                    s.color = c;
                }
            }

            // Flying icons.
            float scale = stageRoot != null ? stageRoot.transform.lossyScale.x : 1f;
            Vector3 chestWorld = stageChest != null ? stageChest.position : Vector3.zero;
            for (int i = 0; i < drops.Count; i++)
            {
                Image fly = GetFlyIcon(i);

                float start = 0.05f + i * FlyStagger;
                float q = (a - start) / FlyDuration;

                if (q <= 0f)
                {
                    if (fly != null) fly.gameObject.SetActive(false);
                    continue;
                }

                if (q >= 1f)
                {
                    if (fly != null) fly.gameObject.SetActive(false);
                    if (!dropLanded[i]) LandDrop(i, a);
                    continue;
                }

                if (fly == null) continue;

                CaseRewardSlot slot = GetSlot((int)drops[i].kind);
                Vector3 target = slot != null && slot.icon != null ? slot.icon.transform.position : chestWorld;

                fly.gameObject.SetActive(true);
                Sprite flySprite = GetBoosterSprite(drops[i].kind);
                if (fly.sprite != flySprite)
                    fly.sprite = flySprite;

                float e = EaseInOut(q);
                Vector3 pos = Vector3.Lerp(chestWorld, target, e);
                pos.y += Mathf.Sin(q * Mathf.PI) * 150f * scale;
                fly.transform.position = pos;
                float fs = Mathf.Lerp(0.5f, 1f, EaseOut(Mathf.Clamp01(q * 2f))) * (drops[i].rare ? 1.25f : 1f);
                fly.rectTransform.localScale = new Vector3(fs, fs, 1f);
            }

            // Slot pops (driven by landing time).
            UpdateSlotPops(a);

            // Buttons pop in at the very end.
            if (t >= buttonsStartTime)
            {
                float bp = Mathf.Clamp01((t - buttonsStartTime) / 0.2f);
                if (buttonsGroup != null) buttonsGroup.alpha = bp;
            }
        }

        private void LandDrop(int index, float a)
        {
            dropLanded[index] = true;
            int k = (int)drops[index].kind;
            landedTotals[k] += drops[index].charges;
            if (slotLandTime[k] < 0f) slotLandTime[k] = a;
            CaseRewardSlot slot = GetSlot(k);
            if (slot != null && slot.amountLabel != null)
                slot.amountLabel.text = $"x{landedTotals[k]}";

            if (drops[index].rare && rareLabel != null)
                rareLabel.SetActive(true);
        }

        private void UpdateSlotPops(float a)
        {
            for (int i = 0; i < 3; i++)
            {
                CaseRewardSlot slot = GetSlot(i);
                if (slot == null || slot.root == null || !slot.root.gameObject.activeSelf) continue;
                if (slotLandTime[i] < 0f)
                {
                    slot.root.localScale = Vector3.zero;
                    continue;
                }

                float p = Mathf.Clamp01((a - slotLandTime[i]) / 0.3f);
                float s = EaseOutBack(p);
                slot.root.localScale = new Vector3(s, s, 1f);
            }
        }

        private void FinalizeReveal()
        {
            if (openRoutine != null)
            {
                StopCoroutine(openRoutine);
                openRoutine = null;
            }

            CaseTierConfig cfg = GetConfig(currentTier);
            bool epic = currentTier == CaseTier.Epic;

            if (tapHint != null) tapHint.gameObject.SetActive(false);

            if (stageChestImage != null && cfg.openSprite != null)
                stageChestImage.sprite = cfg.openSprite;

            if (stageChest != null)
            {
                stageChest.anchoredPosition = chestStagePos + new Vector2(0f, 24f);
                stageChest.localEulerAngles = Vector3.zero;
                stageChest.localScale = Vector3.one;
            }

            if (stageRays != null) stageRays.gameObject.SetActive(true);
            if (stageRaysImage != null)
            {
                Color c = stageRaysImage.color;
                c.a = epic ? 0.65f : 0.5f;
                stageRaysImage.color = c;
            }

            if (stageGlow != null)
            {
                stageGlow.gameObject.SetActive(true);
                stageGlow.rectTransform.localScale = Vector3.one;
                Color c = stageGlow.color; c.a = 0.9f; stageGlow.color = c;
            }

            if (stageFlash != null)
            {
                Color c = stageFlash.color; c.a = 0f; stageFlash.color = c;
            }

            HideSparksAndFlyIcons();

            if (rewardsGroup != null) rewardsGroup.alpha = 1f;
            if (rewardsPanel != null) rewardsPanel.anchoredPosition = rewardsRestPos;

            bool anyRare = false;
            for (int i = 0; i < drops.Count; i++)
                if (drops[i].rare) anyRare = true;
            if (rareLabel != null) rareLabel.SetActive(anyRare);

            for (int i = 0; i < 3; i++)
            {
                landedTotals[i] = totals[i];
                CaseRewardSlot slot = GetSlot(i);
                if (slot == null || slot.root == null) continue;
                slot.root.gameObject.SetActive(totals[i] > 0);
                slot.root.localScale = Vector3.one;
                if (slot.icon != null) slot.icon.sprite = GetBoosterSprite((CaseBoosterKind)i);
                if (slot.amountLabel != null) slot.amountLabel.text = $"x{totals[i]}";
            }

            if (rewardsRow != null) LayoutRebuilder.ForceRebuildLayoutImmediate(rewardsRow);

            stageState = StageState.Revealed;
            RefreshRevealButtons();

            if (buttonsGroup != null)
            {
                buttonsGroup.alpha = 1f;
                buttonsGroup.interactable = true;
                buttonsGroup.blocksRaycasts = true;
            }
        }

        private void RefreshRevealButtons()
        {
            CaseTierConfig cfg = GetConfig(currentTier);
            int coins = GetCoins();

            if (doubleButton != null)
                doubleButton.gameObject.SetActive(!doubled);

            bool canAfford = coins >= cfg.price;
            if (openMoreButton != null)
                openMoreButton.gameObject.SetActive(canAfford);
            if (openMorePriceLabel != null)
                openMorePriceLabel.text = cfg.price.ToString();
            if (openMoreCoinIcon != null)
                openMoreCoinIcon.SetActive(true);

            if (buttonsArea != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(buttonsArea);
        }

        private void HideSparksAndFlyIcons()
        {
            if (stageSparks != null)
                for (int i = 0; i < stageSparks.Length; i++)
                    if (stageSparks[i] != null) stageSparks[i].gameObject.SetActive(false);
            if (flyIcons != null)
                for (int i = 0; i < flyIcons.Length; i++)
                    if (flyIcons[i] != null) flyIcons[i].gameObject.SetActive(false);
        }

        private void OnDoubleClicked()
        {
            if (stageState != StageState.Revealed || doubled || awaitingAd) return;

            awaitingAd = true;
            RewardedAdBridge.Show("case_double", success =>
            {
                awaitingAd = false;
                if (!success)
                {
                    ShowToast("AD NOT AVAILABLE");
                    return;
                }

                if (!this || stageState != StageState.Revealed || doubled) return;

                doubled = true;
                int[] extra = new int[3];
                for (int i = 0; i < 3; i++)
                {
                    extra[i] = totals[i];
                    totals[i] *= 2;
                }

                GrantCharges(extra);
                SaveDataService.Instance.Save();

                if (doubleRoutine != null) StopCoroutine(doubleRoutine);
                doubleRoutine = StartCoroutine(DoubleRewardsRoutine());
                RefreshRevealButtons();
            });
        }

        private IEnumerator DoubleRewardsRoutine()
        {
            if (rewardsTitle != null) rewardsTitle.text = "REWARDS x2!";
            if (GameSettingsManager.HasInstance) GameSettingsManager.Instance.TriggerHaptic();

            for (int i = 0; i < 3; i++)
            {
                CaseRewardSlot slot = GetSlot(i);
                if (slot == null || slot.root == null || totals[i] <= 0) continue;
                landedTotals[i] = totals[i];
                if (slot.amountLabel != null) slot.amountLabel.text = $"x{totals[i]}";
            }

            float t = 0f;
            const float dur = 0.4f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / dur);
                float s = 1f + 0.28f * Mathf.Sin(p * Mathf.PI);
                for (int i = 0; i < 3; i++)
                {
                    CaseRewardSlot slot = GetSlot(i);
                    if (slot == null || slot.root == null || !slot.root.gameObject.activeSelf) continue;
                    slot.root.localScale = new Vector3(s, s, 1f);
                }

                yield return null;
            }

            for (int i = 0; i < 3; i++)
            {
                CaseRewardSlot slot = GetSlot(i);
                if (slot != null && slot.root != null) slot.root.localScale = Vector3.one;
            }

            doubleRoutine = null;
        }

        private void OnOpenMoreClicked()
        {
            if (stageState != StageState.Revealed) return;

            CaseTierConfig cfg = GetConfig(currentTier);
            if (!TrySpendCoins(cfg.price))
            {
                ShowNotEnoughCoins(openMoreButton != null ? openMoreButton.transform as RectTransform : null);
                RefreshRevealButtons();
                return;
            }

            BeginOpen(currentTier, OpenSource.Paid);
        }

        private void CloseStage()
        {
            if (openRoutine != null) StopCoroutine(openRoutine);
            if (doubleRoutine != null) StopCoroutine(doubleRoutine);
            openRoutine = null;
            doubleRoutine = null;

            stageState = StageState.None;
            if (stageRoot != null) stageRoot.SetActive(false);
            if (card != null) card.gameObject.SetActive(true);

            RefreshShop(false);

            if (animateRoutine != null) StopCoroutine(animateRoutine);
            animateRoutine = StartCoroutine(AnimateCardPopRoutine(false));
        }

        // ------------------------------------------------------------------ helpers

        private CaseRewardSlot GetSlot(int index)
        {
            if (rewardSlots == null || index < 0 || index >= rewardSlots.Length) return null;
            return rewardSlots[index];
        }

        private Image GetFlyIcon(int index)
        {
            if (flyIcons == null || index < 0 || index >= flyIcons.Length) return null;
            return flyIcons[index];
        }

        private Sprite GetBoosterSprite(CaseBoosterKind kind)
        {
            switch (kind)
            {
                case CaseBoosterKind.Hammer: return hammerSprite;
                case CaseBoosterKind.Freeze: return freezeSprite;
                default: return hintSprite;
            }
        }

        private void PlayClick()
        {
            if (GameSettingsManager.HasInstance)
                GameSettingsManager.Instance.PlayClickSound();
        }

        private void ShowToast(string message)
        {
            if (toastGroup == null || toastLabel == null) return;
            toastLabel.text = message;
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ToastRoutine());
        }

        private IEnumerator ToastRoutine()
        {
            toastGroup.gameObject.SetActive(true);
            float t = 0f;
            while (t < 0.15f)
            {
                t += Time.unscaledDeltaTime;
                toastGroup.alpha = Mathf.Clamp01(t / 0.15f);
                yield return null;
            }

            toastGroup.alpha = 1f;
            yield return new WaitForSecondsRealtime(1.3f);

            t = 0f;
            while (t < 0.3f)
            {
                t += Time.unscaledDeltaTime;
                toastGroup.alpha = 1f - Mathf.Clamp01(t / 0.3f);
                yield return null;
            }

            toastGroup.alpha = 0f;
            toastGroup.gameObject.SetActive(false);
            toastRoutine = null;
        }

        private void ShakeRect(RectTransform target)
        {
            if (target == null || !isActiveAndEnabled) return;
            StartCoroutine(ShakeRoutine(target));
        }

        private IEnumerator ShakeRoutine(RectTransform target)
        {
            Vector2 origin = target.anchoredPosition;
            // Coin pill drifts via its cached base pose; reuse that so repeated shakes don't accumulate.
            if (target == coinsPill) origin = coinsPillBasePos;

            float t = 0f;
            const float dur = 0.3f;
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                float p = t / dur;
                target.anchoredPosition = origin + new Vector2(Mathf.Sin(t * 70f) * 14f * (1f - p), 0f);
                yield return null;
            }

            target.anchoredPosition = origin;
        }

        private IEnumerator PopRect(RectTransform target, float peak, float duration)
        {
            float t = 0f;
            while (t < duration)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / duration);
                float s = 1f + (peak - 1f) * Mathf.Sin(p * Mathf.PI);
                target.localScale = new Vector3(s, s, 1f);
                yield return null;
            }

            target.localScale = Vector3.one;
        }

        private IEnumerator AnimateOpenSequenced()
        {
            CanvasGroup cardCg = null;
            if (card != null)
            {
                card.localScale = Vector3.zero;
                cardCg = card.GetComponent<CanvasGroup>();
                if (cardCg == null) cardCg = card.gameObject.AddComponent<CanvasGroup>();
                cardCg.alpha = 0f;
                cardCg.interactable = false;
                cardCg.blocksRaycasts = false;
            }

            // Phase 1: only backdrop fades in (offer stays invisible).
            float t = 0f;
            const float bgDur = 0.28f;
            while (t < bgDur)
            {
                t += Time.unscaledDeltaTime;
                if (canvasGroup != null)
                    canvasGroup.alpha = Mathf.Clamp01(t / bgDur);
                yield return null;
            }

            if (canvasGroup != null) canvasGroup.alpha = 1f;

            // Hold backdrop alone so the sequence is obvious on device.
            yield return new WaitForSecondsRealtime(0.18f);

            // Phase 2: pop the shop offer card.
            yield return AnimateCardPopRoutine(false);
        }

        private IEnumerator AnimateCardPopRoutine(bool fadeRoot)
        {
            float t = 0f;
            CanvasGroup cardCg = null;
            if (card != null)
            {
                card.localScale = Vector3.one * 0.86f;
                cardCg = card.GetComponent<CanvasGroup>();
                if (cardCg == null) cardCg = card.gameObject.AddComponent<CanvasGroup>();
                cardCg.alpha = 0f;
            }

            while (t < OpenAnimDuration)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / OpenAnimDuration);
                if (card != null)
                {
                    float s = Mathf.LerpUnclamped(0.86f, 1f, EaseOutBack(p));
                    card.localScale = new Vector3(s, s, 1f);
                }
                if (cardCg != null) cardCg.alpha = p;

                if (fadeRoot && canvasGroup != null)
                    canvasGroup.alpha = Mathf.Clamp01(p * 2.5f);
                yield return null;
            }

            if (card != null) card.localScale = Vector3.one;
            if (cardCg != null)
            {
                cardCg.alpha = 1f;
                cardCg.interactable = true;
                cardCg.blocksRaycasts = true;
            }
            if (fadeRoot && canvasGroup != null) canvasGroup.alpha = 1f;
            animateRoutine = null;
        }

        private IEnumerator AnimateClose()
        {
            CanvasGroup cardCg = card != null ? card.GetComponent<CanvasGroup>() : null;

            // Collapse offer first, then fade backdrop.
            float t = 0f;
            const float cardDur = 0.14f;
            while (t < cardDur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / cardDur);
                if (card != null)
                {
                    float s = Mathf.Lerp(1f, 0.85f, p);
                    card.localScale = new Vector3(s, s, 1f);
                }
                if (cardCg != null) cardCg.alpha = 1f - p;
                yield return null;
            }

            if (card != null) card.localScale = Vector3.zero;
            if (cardCg != null) cardCg.alpha = 0f;

            t = 0f;
            const float bgDur = 0.16f;
            while (t < bgDur)
            {
                t += Time.unscaledDeltaTime;
                float p = Mathf.Clamp01(t / bgDur);
                if (canvasGroup != null) canvasGroup.alpha = 1f - p;
                yield return null;
            }

            // Keep hidden state so next Open does not flash content for 1 frame.
            if (card != null) card.localScale = Vector3.zero;
            if (cardCg != null) cardCg.alpha = 0f;
            if (canvasGroup != null) canvasGroup.alpha = 0f;
            gameObject.SetActive(false);
            animateRoutine = null;
        }

        private static float EaseOut(float t)
        {
            return 1f - (1f - t) * (1f - t);
        }

        private static float EaseInOut(float t)
        {
            return t * t * (3f - 2f * t);
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float x = t - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }

        // ------------------------------------------------------------------ debug helpers

        [ContextMenu("Debug: +1000 coins")]
        private void DebugAddCoins()
        {
            if (CoinManager.HasInstance) CoinManager.Instance.AddCoins(1000);
        }

        [ContextMenu("Debug: reset free ad timer")]
        private void DebugResetFreeTimer()
        {
            if (!SaveDataService.HasInstance) return;
            SaveDataService.Instance.Data.caseShopFreeAdReadyUtcTicks = 0;
            SaveDataService.Instance.Save();
            if (isActiveAndEnabled) RefreshShop(true);
        }

        [ContextMenu("Debug: bonus progress = full")]
        private void DebugFillBonus()
        {
            if (!SaveDataService.HasInstance) return;
            SaveDataService.Instance.Data.caseShopBonusProgress = Mathf.Max(1, casesForBonus);
            SaveDataService.Instance.Save();
            if (isActiveAndEnabled) RefreshShop(true);
        }
    }
}
