using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LegoPuzzle.Runtime
{
    /// <summary>
    /// Дошка лото: закритий слот показує «ВІДКРИТИ», відкритий — двозначне число.
    /// Верхній ряд чисел змінюється, коли закінчується таймер.
    /// Відкриття панелі і слотів іде через кнопку з іменем LottoButton.
    /// </summary>
    [ExecuteAlways]
    public partial class LottoBoard : MonoBehaviour
    {
        public static LottoBoard Instance { get; private set; }
        public bool IsBoardVisible => boardVisible;

        [Header("Таймер")]
        [Tooltip("Якщо увімкнено, лото оновлюється кожні 30 секунд. Інакше оновлення опівночі за годинником пристрою.")]
        [SerializeField] private bool refreshEveryThirtySeconds;

        [Header("Поле")]
        [SerializeField] private int headerCount = 6;
        [SerializeField] private int columns = 3;
        [SerializeField] private int rows = 3;

        [Tooltip("Скільки віконець гарантовано отримують число з верхнього ряду.")]
        [Min(2)]
        [SerializeField] private int guaranteedMatches = 2;

        [Tooltip("Шанс додаткового збігу для кожного віконця понад гарантовані.")]
        [Range(0f, 1f)]
        [SerializeField] private float extraMatchChance = 0.1f;

        [Tooltip("Спрайт жовтих закритих віконець лото.")]
        [SerializeField] private Sprite slotSprite;

        [Tooltip("Спрайт відкритих віконець лото.")]
        [SerializeField] private Sprite openSlotSprite;

        [Header("Оплата слота")]
        [Tooltip("Скільки алмазів коштує відкрити одне віконце.")]
        [Min(0)]
        [SerializeField] private int slotGemCost = 10;

        private const string ClosedLabel = "OPEN";
        private const float ShortRoundSeconds = 30f;

        private GameObject visualRoot;
        private TMP_Text timerLabel;
        private TMP_Text[] headerLabels;
        private Image[] slotFaces;
        private TMP_Text[] slotLabels;
        private bool[] slotOpen;
        private int[] headerNumbers;
        private int[] slotNumbers;
        private Coroutine[] slotFlips;

        private Button lottoButton;
        private float timeLeft;
        private long roundEndsUtcTicks;
        private string roundLocalDate;
        private bool boardVisible;
        private RectTransform boardRect;
        private CanvasGroup panelGroup;
        private Vector2 boardRestPosition;
        private bool boardPoseCached;
        private Coroutine panelRoutine;
        private int claimedPrizeMask;
        private GameObject payPanel;
        private Image payGemIcon;
        private TMP_Text payGemCostLabel;
        private TMP_Text payMessage;
        private RectTransform payGemButtonRect;
        private int pendingSlot = -1;
        private static Sprite gemSprite;
        private UIConfettiEffect matchConfetti;
        private TMP_Text[] prizeMatchLabels;
        private Color[] prizeMatchLabelRestColors;
        // Soft mint green — not neon/toxic.
        private static readonly Color PrizeMatchLabelColor = new Color(0.55f, 0.82f, 0.58f, 1f);

        private const float OpenDuration = 0.46f;
        private const float CloseDuration = 0.24f;
        private const float JellyIntensity = 0.12f;
        private const float OvershootDistance = 28f;

        private static Sprite roundedSprite;

        private readonly Color headerColor = new Color(0.49f, 0.36f, 0.95f, 1f);
        private readonly Color headerInner = new Color(0.62f, 0.50f, 1f, 1f);
        private readonly Color closedColor = new Color(1f, 0.78f, 0.16f, 1f);
        private readonly Color openColor = new Color(0.10f, 0.62f, 0.22f, 1f);
        private readonly Color missColor = new Color(0.22f, 0.24f, 0.28f, 1f);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            EnsureBoardExists();
            if (Application.isPlaying)
                HideBoard(true);
        }

        private void OnEnable()
        {
            if (!Application.isPlaying)
            {
                EnsureBoardExists();
                return;
            }

            BindLottoButton();
        }

        private void Start()
        {
            if (!Application.isPlaying) return;
            LoadOrStartRound();
            RefreshTimerLabel();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!Application.isPlaying) return;
            if (paused)
                SaveLottoState();
            else
                CatchRoundExpiry();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!Application.isPlaying) return;
            if (hasFocus)
                CatchRoundExpiry();
            else
                SaveLottoState();
        }

        private void OnApplicationQuit()
        {
            SaveLottoState();
        }

        private void OnDisable()
        {
            UnbindLottoButton();
            if (Application.isPlaying)
            {
                SaveLottoState();
                StopPanelAnimation(true);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            CatchRoundExpiry();
            RefreshTimerLabel();
        }

        /// <summary>
        /// Кнопка LottoButton: спочатку показує дошку, далі кожне натискання відкриває наступний закритий слот.
        /// </summary>
        public void OnLottoButton()
        {
            if (!LottoButton.IsLottoUnlocked())
            {
                LottoButton.ShowLockedFloatingHint();
                return;
            }

            EnsureVisual();

            if (!boardVisible)
            {
                ShowBoard();
                return;
            }

            RevealNextClosedSlot();
        }

        public void ShowBoard()
        {
            if (!LottoButton.IsLottoUnlocked())
            {
                LottoButton.ShowLockedFloatingHint();
                return;
            }

            // Host must be active before StartCoroutine (scene may leave LottoBoard disabled).
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);

            EnsureVisual();
            CatchRoundExpiry();
            if (headerNumbers == null)
                BeginNewRound();

            if (visualRoot != null)
                visualRoot.SetActive(true);
            boardVisible = true;
            if (!Application.isPlaying)
            {
                ResetPanelPose();
                return;
            }

            if (panelRoutine != null)
                StopCoroutine(panelRoutine);
            panelRoutine = StartCoroutine(AnimateOpenRoutine());
        }

        public void HideBoard()
        {
            HideBoard(false);
        }

        private void HideBoard(bool instant)
        {
            boardVisible = false;
            HidePayPanel();
            if (visualRoot == null) return;

            if (instant || !Application.isPlaying || !visualRoot.activeInHierarchy)
            {
                StopPanelAnimation(true);
                visualRoot.SetActive(false);
                return;
            }

            if (panelRoutine != null)
                StopCoroutine(panelRoutine);
            panelRoutine = StartCoroutine(AnimateCloseRoutine());
        }

        private void CacheBoardPose()
        {
            if (visualRoot == null) return;

            if (boardRect == null)
            {
                Transform board = visualRoot.transform.Find("Board");
                if (board != null)
                    boardRect = board as RectTransform;
            }

            if (boardRect != null && !boardPoseCached)
            {
                boardRestPosition = Mathf.Abs(boardRect.anchoredPosition.y) > 600f
                    ? Vector2.zero
                    : boardRect.anchoredPosition;
                boardPoseCached = true;
            }

            if (panelGroup == null)
                panelGroup = visualRoot.GetComponent<CanvasGroup>();
            if (panelGroup == null && Application.isPlaying)
                panelGroup = visualRoot.AddComponent<CanvasGroup>();
        }

        private void ResetPanelPose()
        {
            CacheBoardPose();
            if (boardRect != null)
            {
                boardRect.anchoredPosition = boardRestPosition;
                boardRect.localScale = Vector3.one;
            }

            if (panelGroup != null)
            {
                panelGroup.alpha = 1f;
                panelGroup.blocksRaycasts = true;
            }
        }

        private void StopPanelAnimation(bool resetPose)
        {
            if (panelRoutine != null)
            {
                StopCoroutine(panelRoutine);
                panelRoutine = null;
            }

            if (resetPose)
                ResetPanelPose();
        }

        private Vector2 OffscreenBoardPosition()
        {
            if (boardRect == null) return new Vector2(boardRestPosition.x, boardRestPosition.y - 1600f);

            float parentHeight = 1920f;
            RectTransform parentRt = boardRect.parent as RectTransform;
            if (parentRt != null && parentRt.rect.height > 100f)
                parentHeight = parentRt.rect.height;

            float cardHeight = boardRect.rect.height > 50f ? boardRect.rect.height : 980f;
            float cardTopExtent = cardHeight * (1f - boardRect.pivot.y);
            float offscreenY = -(parentHeight * 0.5f + cardTopExtent + 140f);
            return new Vector2(boardRestPosition.x, offscreenY);
        }

        private IEnumerator AnimateOpenRoutine()
        {
            CacheBoardPose();
            if (boardRect == null) yield break;

            Vector2 startPos = OffscreenBoardPosition();
            boardRect.anchoredPosition = startPos;
            boardRect.localScale = new Vector3(0.58f, 0.58f, 1f);
            if (panelGroup != null)
            {
                panelGroup.alpha = 0f;
                panelGroup.blocksRaycasts = true;
            }

            float elapsed = 0f;
            while (elapsed < OpenDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / OpenDuration);

                float travelT = Mathf.Clamp01(t / 0.62f);
                float baseTravel = 1f - Mathf.Pow(1f - travelT, 3f);
                float baseY = Mathf.Lerp(startPos.y, boardRestPosition.y, baseTravel);

                float bounceOffset = 0f;
                if (t >= 0.45f)
                {
                    float bt = (t - 0.45f) / 0.55f;
                    float decay = (1f - bt) * (1f - bt);
                    bounceOffset = Mathf.Sin(bt * Mathf.PI * 2.2f) * OvershootDistance * decay;
                }

                boardRect.anchoredPosition = new Vector2(boardRestPosition.x, baseY + bounceOffset);

                float growT = 1f - Mathf.Pow(1f - t, 2.6f);
                float baseScale = Mathf.Lerp(0.58f, 1f, growT);
                float jelly;
                if (t < 0.45f)
                {
                    float flightP = t / 0.45f;
                    jelly = Mathf.Sin(flightP * Mathf.PI) * JellyIntensity;
                }
                else
                {
                    float impactP = (t - 0.45f) / 0.55f;
                    float decay = (1f - impactP) * (1f - impactP);
                    jelly = -Mathf.Sin(impactP * Mathf.PI * 2f) * (JellyIntensity * 0.85f) * decay;
                }

                Vector3 scale = new Vector3(baseScale * (1f - jelly), baseScale * (1f + jelly), 1f);
                boardRect.localScale = scale;
                if (panelGroup != null)
                    panelGroup.alpha = Mathf.Clamp01(t * 2.8f);

                yield return null;
            }

            ResetPanelPose();
            panelRoutine = null;
        }

        private IEnumerator AnimateCloseRoutine()
        {
            CacheBoardPose();
            if (boardRect == null)
            {
                if (visualRoot != null)
                    visualRoot.SetActive(false);
                yield break;
            }

            Vector2 startPos = boardRect.anchoredPosition;
            Vector2 offscreenPos = OffscreenBoardPosition();
            Vector3 initialScale = boardRect.localScale;
            float startAlpha = panelGroup != null ? panelGroup.alpha : 1f;

            float elapsed = 0f;
            while (elapsed < CloseDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / CloseDuration);
                float moveProgress;
                float sx;
                float sy;

                if (t < 0.18f)
                {
                    float p = t / 0.18f;
                    float anticip = Mathf.Sin(p * Mathf.PI);
                    sx = Mathf.Lerp(initialScale.x, 1.04f, anticip);
                    sy = Mathf.Lerp(initialScale.y, 0.95f, anticip);
                    moveProgress = 0f;
                }
                else
                {
                    float p = (t - 0.18f) / 0.82f;
                    moveProgress = p * p * p;
                    sx = Mathf.Lerp(1.04f, 0.88f, p);
                    sy = Mathf.Lerp(0.95f, 1.10f, p);
                }

                boardRect.anchoredPosition = Vector2.Lerp(startPos, offscreenPos, moveProgress);
                boardRect.localScale = new Vector3(sx, sy, 1f);
                if (panelGroup != null)
                    panelGroup.alpha = Mathf.Lerp(startAlpha, 0f, Mathf.Clamp01(t * 1.5f));

                yield return null;
            }

            ResetPanelPose();
            if (visualRoot != null)
                visualRoot.SetActive(false);
            panelRoutine = null;
        }

        private void RevealNextClosedSlot()
        {
            if (slotOpen == null) return;

            for (int i = 0; i < slotOpen.Length; i++)
            {
                if (slotOpen[i]) continue;
                AskToOpenSlot(i);
                return;
            }
        }

        private void RevealSlot(int index)
        {
            if (slotOpen == null || index < 0 || index >= slotOpen.Length || slotOpen[index])
                return;

            slotOpen[index] = true;
            if (slotNumbers == null || index >= slotNumbers.Length)
                AssignSlotNumbers();
            SaveLottoState();

            int number = slotNumbers[index];
            Transform slotRoot = slotFaces[index].transform.parent;
            var slotButton = slotRoot.GetComponent<Button>();
            if (slotButton != null)
            {
                KeepSlotOpaque(slotButton);
                slotButton.interactable = false;
            }

            if (slotFlips == null || slotFlips.Length != slotOpen.Length)
                slotFlips = new Coroutine[slotOpen.Length];

            if (slotFlips[index] != null)
                StopCoroutine(slotFlips[index]);

            slotFlips[index] = StartCoroutine(FlipSlotOpen(index, number, slotRoot));
        }

        private IEnumerator FlipSlotOpen(int index, int number, Transform slotRoot)
        {
            const float halfDuration = 0.14f;

            float elapsed = 0f;
            while (elapsed < halfDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float width = Mathf.Lerp(1f, 0f, Mathf.Clamp01(elapsed / halfDuration));
                slotRoot.localScale = new Vector3(width, 1f, 1f);
                yield return null;
            }

            slotRoot.localScale = new Vector3(0f, 1f, 1f);
            ShowOpenedSlot(index, number);
            if (NumberIsInHeader(number))
            {
                PlayMatchConfetti();
                TryAwardMatchPrizes();
            }

            RefreshPrizeMatchLabels();

            elapsed = 0f;
            while (elapsed < halfDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float width = Mathf.Lerp(0f, 1f, Mathf.Clamp01(elapsed / halfDuration));
                slotRoot.localScale = new Vector3(width, 1f, 1f);
                yield return null;
            }

            slotRoot.localScale = Vector3.one;
            if (slotFlips != null && index < slotFlips.Length)
                slotFlips[index] = null;
        }

        private void RollHeaderNumbers()
        {
            headerCount = Mathf.Max(1, headerCount);
            headerNumbers = new int[headerCount];
            var used = new HashSet<int>();

            for (int i = 0; i < headerCount; i++)
            {
                int value;
                do
                {
                    value = Random.Range(10, 100);
                }
                while (!used.Add(value));

                headerNumbers[i] = value;
                if (headerLabels != null && i < headerLabels.Length && headerLabels[i] != null)
                    headerLabels[i].text = value.ToString();
            }

            AssignSlotNumbers();
            CloseAllSlots();
        }

        private void AssignSlotNumbers()
        {
            int count = slotOpen != null ? slotOpen.Length : Mathf.Max(1, columns * rows);
            slotNumbers = new int[count];

            var headerSet = new HashSet<int>();
            if (headerNumbers != null)
            {
                for (int i = 0; i < headerNumbers.Length; i++)
                    headerSet.Add(headerNumbers[i]);
            }

            var otherPool = new List<int>(90);
            var matchPool = new List<int>(headerSet);
            for (int n = 10; n <= 99; n++)
            {
                if (!headerSet.Contains(n))
                    otherPool.Add(n);
            }

            Shuffle(otherPool);
            Shuffle(matchPool);

            var used = new HashSet<int>();
            int otherIndex = 0;
            int matchIndex = 0;
            int matchesToPlace = Mathf.Min(guaranteedMatches, count, matchPool.Count);

            var matchSlots = new HashSet<int>();
            while (matchSlots.Count < matchesToPlace)
                matchSlots.Add(Random.Range(0, count));

            for (int i = 0; i < count; i++)
            {
                bool extraMatch = !matchSlots.Contains(i)
                    && matchIndex < matchPool.Count
                    && Random.value < extraMatchChance;

                int value = matchSlots.Contains(i) || extraMatch
                    ? TakeUnused(matchPool, ref matchIndex, used)
                    : TakeUnused(otherPool, ref otherIndex, used);

                if (value < 0)
                    value = TakeUnused(otherPool, ref otherIndex, used);
                if (value < 0)
                    value = TakeUnused(matchPool, ref matchIndex, used);

                if (value < 0)
                {
                    for (int n = 10; n <= 99; n++)
                    {
                        if (used.Add(n))
                        {
                            value = n;
                            break;
                        }
                    }
                }

                slotNumbers[i] = value;
            }
        }

        private static int TakeUnused(List<int> source, ref int index, HashSet<int> used)
        {
            while (index < source.Count)
            {
                int value = source[index++];
                if (used.Add(value))
                    return value;
            }

            return -1;
        }

        private static void Shuffle(List<int> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int swap = Random.Range(0, i + 1);
                int temp = list[i];
                list[i] = list[swap];
                list[swap] = temp;
            }
        }

        private bool NumberIsInHeader(int number)
        {
            if (headerNumbers == null) return false;
            for (int i = 0; i < headerNumbers.Length; i++)
            {
                if (headerNumbers[i] == number)
                    return true;
            }

            return false;
        }

        private void CloseAllSlots()
        {
            if (slotOpen == null) return;

            for (int i = 0; i < slotOpen.Length; i++)
                CloseSlot(i);

            RefreshPrizeMatchLabels();
        }

        private void CloseSlot(int index)
        {
            if (slotOpen == null || index < 0 || index >= slotOpen.Length) return;

            slotOpen[index] = false;
            if (slotFlips != null && index < slotFlips.Length && slotFlips[index] != null)
            {
                StopCoroutine(slotFlips[index]);
                slotFlips[index] = null;
            }

            if (slotLabels != null && index < slotLabels.Length && slotLabels[index] != null)
            {
                slotLabels[index].text = ClosedLabel;
                slotLabels[index].fontSize = 28f;
                slotLabels[index].color = Color.white;
            }

            if (slotFaces == null || index >= slotFaces.Length || slotFaces[index] == null)
                return;

            slotFaces[index].enabled = false;
            Transform slotRoot = slotFaces[index].transform.parent;
            var frame = slotRoot.GetComponent<Image>();
            if (frame != null)
            {
                Sprite sprite = SlotSprite();
                if (sprite != null)
                {
                    frame.sprite = sprite;
                    frame.type = Image.Type.Simple;
                }

                frame.color = Color.white;
            }

            slotRoot.localScale = Vector3.one;
            var slotButton = slotRoot.GetComponent<Button>();
            if (slotButton != null)
                slotButton.interactable = true;
        }

        private void ShowOpenedSlot(int index, int number)
        {
            if (slotFaces != null && index < slotFaces.Length && slotFaces[index] != null)
                slotFaces[index].enabled = false;

            Transform slotRoot = slotFaces != null && index < slotFaces.Length && slotFaces[index] != null
                ? slotFaces[index].transform.parent
                : null;
            if (slotRoot == null) return;

            var frame = slotRoot.GetComponent<Image>();
            if (frame != null)
            {
                Sprite opened = OpenSlotSprite();
                if (opened != null)
                {
                    frame.sprite = opened;
                    frame.type = Image.Type.Simple;
                }

                frame.color = NumberIsInHeader(number) ? openColor : missColor;
                frame.enabled = true;
            }

            if (slotLabels != null && index < slotLabels.Length && slotLabels[index] != null)
            {
                slotLabels[index].text = number.ToString();
                slotLabels[index].fontSize = 54f;
                slotLabels[index].color = Color.white;
            }

            var slotButton = slotRoot.GetComponent<Button>();
            if (slotButton != null)
            {
                KeepSlotOpaque(slotButton);
                slotButton.interactable = false;
            }
        }

        private void PlayMatchConfetti()
        {
            if (!Application.isPlaying) return;

            if (matchConfetti == null)
            {
                Transform existing = transform.Find("LottoMatchConfetti");
                if (existing != null)
                    matchConfetti = existing.GetComponent<UIConfettiEffect>();

                if (matchConfetti == null)
                {
                    var go = new GameObject("LottoMatchConfetti", typeof(RectTransform));
                    go.SetActive(false);
                    go.transform.SetParent(transform, false);
                    var rect = go.GetComponent<RectTransform>();
                    rect.anchorMin = new Vector2(0.5f, 0.5f);
                    rect.anchorMax = new Vector2(0.5f, 0.5f);
                    rect.pivot = new Vector2(0.5f, 0.5f);
                    rect.anchoredPosition = Vector2.zero;
                    rect.sizeDelta = new Vector2(760f, 980f);
                    matchConfetti = go.AddComponent<UIConfettiEffect>();
                }
            }

            matchConfetti.transform.SetAsLastSibling();
            if (!matchConfetti.gameObject.activeSelf)
                matchConfetti.gameObject.SetActive(true);
            else
                matchConfetti.Play();
        }

        private void LoadOrStartRound()
        {
            int slotCount = SlotCount();
            GameSaveData data = SaveDataService.HasInstance ? SaveDataService.Instance.Data : null;
            string today = LocalTodayKey();
            bool numbersMatch = data != null
                && data.lottoHeaderNumbers != null
                && data.lottoHeaderNumbers.Length == headerCount
                && data.lottoSlotNumbers != null
                && data.lottoSlotNumbers.Length == slotCount
                && data.lottoSlotsOpen != null
                && data.lottoSlotsOpen.Length == slotCount
                && data.lottoUsesShortTimer == refreshEveryThirtySeconds
                && data.lottoRoundEndsUtcTicks > System.DateTime.UtcNow.Ticks;
            bool sameLocalDay = numbersMatch && (refreshEveryThirtySeconds || data.lottoRoundLocalDate == today);
            bool legacyStillRunning = numbersMatch
                && !refreshEveryThirtySeconds
                && string.IsNullOrEmpty(data.lottoRoundLocalDate);

            if (!sameLocalDay && !legacyStillRunning)
            {
                BeginNewRound();
                return;
            }

            roundLocalDate = today;
            roundEndsUtcTicks = refreshEveryThirtySeconds
                ? data.lottoRoundEndsUtcTicks
                : NextLocalMidnightUtcTicks();
            headerNumbers = (int[])data.lottoHeaderNumbers.Clone();
            slotNumbers = (int[])data.lottoSlotNumbers.Clone();
            slotOpen = (bool[])data.lottoSlotsOpen.Clone();
            claimedPrizeMask = data.lottoClaimedPrizeMask;
            ApplyHeaderLabels();
            for (int i = 0; i < slotOpen.Length; i++)
            {
                if (slotOpen[i])
                    ShowOpenedSlot(i, slotNumbers[i]);
                else
                    CloseSlot(i);
            }

            RefreshPrizeMatchLabels();
            SaveLottoState();
        }

        private void BeginNewRound()
        {
            RollHeaderNumbers();
            claimedPrizeMask = 0;
            roundLocalDate = LocalTodayKey();
            roundEndsUtcTicks = refreshEveryThirtySeconds
                ? System.DateTime.UtcNow.AddSeconds(ShortRoundSeconds).Ticks
                : NextLocalMidnightUtcTicks();
            SaveLottoState();
        }

        private bool CatchRoundExpiry()
        {
            if (roundEndsUtcTicks <= 0)
                return false;

            if (refreshEveryThirtySeconds)
            {
                if (System.DateTime.UtcNow.Ticks < roundEndsUtcTicks)
                    return false;
            }
            else if (!string.IsNullOrEmpty(roundLocalDate)
                && roundLocalDate == LocalTodayKey()
                && System.DateTime.UtcNow.Ticks < roundEndsUtcTicks)
            {
                return false;
            }
            else if (string.IsNullOrEmpty(roundLocalDate))
            {
                return false;
            }

            BeginNewRound();
            return true;
        }

        private static string LocalTodayKey()
        {
            return System.DateTime.Now.ToString("yyyy-MM-dd");
        }

        private static long NextLocalMidnightUtcTicks()
        {
            return System.DateTime.Now.Date.AddDays(1).ToUniversalTime().Ticks;
        }

        private void SaveLottoState()
        {
            if (!Application.isPlaying) return;
            if (headerNumbers == null || slotNumbers == null || slotOpen == null) return;
            if (!SaveDataService.HasInstance || SaveDataService.Instance.Data == null) return;

            GameSaveData data = SaveDataService.Instance.Data;
            data.lottoRoundLocalDate = roundLocalDate;
            data.lottoUsesShortTimer = refreshEveryThirtySeconds;
            data.lottoRoundEndsUtcTicks = roundEndsUtcTicks;
            data.lottoHeaderNumbers = (int[])headerNumbers.Clone();
            data.lottoSlotNumbers = (int[])slotNumbers.Clone();
            data.lottoSlotsOpen = (bool[])slotOpen.Clone();
            data.lottoClaimedPrizeMask = claimedPrizeMask;
            SaveDataService.Instance.Save();
        }

        private void ApplyHeaderLabels()
        {
            if (headerNumbers == null || headerLabels == null) return;

            int count = Mathf.Min(headerNumbers.Length, headerLabels.Length);
            for (int i = 0; i < count; i++)
            {
                if (headerLabels[i] != null)
                    headerLabels[i].text = headerNumbers[i].ToString();
            }
        }

        private int SlotCount()
        {
            if (slotLabels != null && slotLabels.Length > 0) return slotLabels.Length;
            if (slotOpen != null && slotOpen.Length > 0) return slotOpen.Length;
            return Mathf.Max(1, columns * rows);
        }

        private void RefreshTimerLabel()
        {
            if (roundEndsUtcTicks > 0)
            {
                var end = new System.DateTime(roundEndsUtcTicks, System.DateTimeKind.Utc);
                timeLeft = Mathf.Max(0f, (float)(end - System.DateTime.UtcNow).TotalSeconds);
            }

            if (timerLabel == null) return;

            int total = Mathf.Max(0, Mathf.CeilToInt(timeLeft));
            int hours = total / 3600;
            int minutes = (total % 3600) / 60;
            int seconds = total % 60;
            timerLabel.text = hours > 0
                ? $"{hours}h {minutes:00}:{seconds:00}"
                : $"{minutes:00}:{seconds:00}";
        }

        private void BindLottoButton()
        {
            UnbindLottoButton();

            Transform[] transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < transforms.Length; i++)
            {
                Transform candidate = transforms[i];
                if (candidate == null || candidate.name != "LottoButton") continue;
                if (candidate.IsChildOf(transform)) continue;

                Button button = candidate.GetComponent<Button>();
                if (button == null) continue;

                lottoButton = button;
                // LottoButton owns click + level-20 lock gate.
                lottoButton.onClick.RemoveListener(OnLottoButton);
                LottoButton lotto = candidate.GetComponent<LottoButton>();
                if (lotto == null)
                    lotto = candidate.gameObject.AddComponent<LottoButton>();
                lotto.RefreshLockVisual();
                EnsureLottoButtonJuice(lottoButton.gameObject);
                return;
            }
        }

        private static void EnsureLottoButtonJuice(GameObject buttonObj)
        {
            if (buttonObj == null) return;

            // Press jelly only — no idle breathing/shine.
            UIButtonShinePulse shine = buttonObj.GetComponent<UIButtonShinePulse>();
            if (shine != null)
            {
                if (Application.isPlaying)
                    Destroy(shine);
                else
                    DestroyImmediate(shine);
            }

            UIButtonPressEffect.AttachHorizontalJelly(buttonObj);
        }

        private void UnbindLottoButton()
        {
            if (lottoButton == null) return;
            lottoButton.onClick.RemoveListener(OnLottoButton);
            lottoButton = null;
        }
    }
}
