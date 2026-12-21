using System;
using UnityEngine;

namespace LegoPuzzle.Runtime
{
    /// <summary>
    /// Manages player lives/hearts balance, persistence, and real-time offline recovery.
    /// Default capacity is 5 hearts, configurable in the Inspector.
    /// </summary>
    public class HeartManager : MonoBehaviour
    {
        public static HeartManager Instance { get; private set; }

        public static HeartManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            HeartManager existing = FindAnyObjectByType<HeartManager>();
            if (existing != null)
            {
                Instance = existing;
                existing.PersistAcrossScenes();
                return existing;
            }

            if (!Application.isPlaying) return null;

            GameObject hmObj = new GameObject("[HeartManager]");
            return hmObj.AddComponent<HeartManager>();
        }

        private void PersistAcrossScenes()
        {
            if (!Application.isPlaying) return;
            if (transform.parent != null)
                transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
        }

        [Header("Hearts Configuration")]
        [Tooltip("Maximum capacity of hearts (default 5)")]
        [SerializeField] private int maxHearts = 5;

        [Tooltip("Time in minutes required to regenerate 1 heart")]
        [SerializeField] private float recoveryTimeMinutes = 15f;

        public const float DefaultRecoveryTimeMinutes = 15f;

        [Header("Testing & Debug")]
        [Tooltip("If enabled, hearts will never deplete (cheat for testing)")]
        [SerializeField] private bool infiniteHeartsCheat = false;

        private const string PREFS_HEARTS = "LEGO_CurrentHearts";
        private const string PREFS_NEXT_RECOVERY = "LEGO_NextHeartRecoveryTicks";
        private const string PREFS_INIT_FLAG = "LEGO_HeartsInitialized";

        private long nextRecoveryUtcTicks = 0;

        public event Action<int, int> OnHeartsChanged;
        public event Action<float> OnTimerTick;

        public int MaxHearts => maxHearts;
        public int CurrentHearts { get; private set; }

        public float RecoveryTimeMinutes
        {
            get => recoveryTimeMinutes;
            set => recoveryTimeMinutes = Mathf.Max(0.05f, value);
        }

        public float RecoveryIntervalSeconds => Mathf.Max(1f, recoveryTimeMinutes * 60f);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            PersistAcrossScenes();

            LoadState();
            ProcessOfflineRecovery();
        }

        private void Update()
        {
            if (CurrentHearts < maxHearts && nextRecoveryUtcTicks > 0)
            {
                if (DateTime.UtcNow.Ticks >= nextRecoveryUtcTicks)
                {
                    ProcessRecoveryStep();
                }

                OnTimerTick?.Invoke(GetRemainingRecoverySeconds());
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (!pauseStatus)
            {
                // App resumed from background
                ProcessOfflineRecovery();
            }
            else
            {
                SaveState();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus)
            {
                ProcessOfflineRecovery();
            }
            else
            {
                SaveState();
            }
        }

        /// <summary>
        /// Loads saved heart count and recovery timestamp from SaveDataService.
        /// </summary>
        private void LoadState()
        {
            if (SaveDataService.Instance != null && SaveDataService.Instance.Data != null)
            {
                CurrentHearts = Mathf.Clamp(SaveDataService.Instance.Data.hearts, 0, maxHearts);
                nextRecoveryUtcTicks = SaveDataService.Instance.Data.nextHeartRecoveryUtcTicks;
            }
            else
            {
                CurrentHearts = maxHearts;
                nextRecoveryUtcTicks = 0;
            }
        }

        /// <summary>
        /// Reloads hearts from the current save (e.g. after Reset All Progress).
        /// </summary>
        public void ReloadFromSave()
        {
            LoadState();
            OnHeartsChanged?.Invoke(CurrentHearts, maxHearts);
            OnTimerTick?.Invoke(GetRemainingRecoverySeconds());
        }

        private void SaveState()
        {
            if (SaveDataService.Instance != null && SaveDataService.Instance.Data != null)
            {
                SaveDataService.Instance.Data.hearts = CurrentHearts;
                SaveDataService.Instance.Data.nextHeartRecoveryUtcTicks = nextRecoveryUtcTicks;
                SaveDataService.Instance.Save();
            }
        }

        /// <summary>
        /// Checks how much real-world time passed since last recovery timestamp (works offline / app closed).
        /// </summary>
        public void ProcessOfflineRecovery()
        {
            if (CurrentHearts >= maxHearts || nextRecoveryUtcTicks <= 0)
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            DateTime target = new DateTime(nextRecoveryUtcTicks, DateTimeKind.Utc);

            if (now >= target)
            {
                TimeSpan excess = now - target;
                float interval = RecoveryIntervalSeconds;
                int heartsToAdd = 1 + (int)(excess.TotalSeconds / interval);

                CurrentHearts = Mathf.Min(maxHearts, CurrentHearts + heartsToAdd);

                if (CurrentHearts >= maxHearts)
                {
                    nextRecoveryUtcTicks = 0;
                }
                else
                {
                    double remainder = excess.TotalSeconds % interval;
                    double secondsToNext = interval - remainder;
                    nextRecoveryUtcTicks = now.AddSeconds(secondsToNext).Ticks;
                }

                SaveState();
                OnHeartsChanged?.Invoke(CurrentHearts, maxHearts);
            }
        }

        private void ProcessRecoveryStep()
        {
            DateTime now = DateTime.UtcNow;
            DateTime target = new DateTime(nextRecoveryUtcTicks, DateTimeKind.Utc);
            TimeSpan excess = now - target;
            float interval = RecoveryIntervalSeconds;

            int heartsToAdd = 1 + (int)(excess.TotalSeconds / interval);
            CurrentHearts = Mathf.Min(maxHearts, CurrentHearts + heartsToAdd);

            if (CurrentHearts >= maxHearts)
            {
                nextRecoveryUtcTicks = 0;
            }
            else
            {
                double remainder = excess.TotalSeconds % interval;
                double secondsToNext = interval - remainder;
                nextRecoveryUtcTicks = now.AddSeconds(secondsToNext).Ticks;
            }

            SaveState();
            OnHeartsChanged?.Invoke(CurrentHearts, maxHearts);
        }

        /// <summary>
        /// Returns true if player has at least 1 heart or cheat mode is on.
        /// </summary>
        public bool HasHearts()
        {
            return infiniteHeartsCheat || CurrentHearts > 0;
        }

        /// <summary>
        /// Deducts 1 heart. Initiates recovery timer if not already active.
        /// Returns true if deducted, false if already 0.
        /// </summary>
        public bool DeductHeart()
        {
            if (infiniteHeartsCheat)
            {
                Debug.Log("<color=cyan>HeartManager: Infinite hearts cheat active, heart not deducted.</color>");
                return true;
            }

            if (CurrentHearts <= 0)
            {
                Debug.LogWarning("<color=red>HeartManager: Attempted to deduct heart, but already 0!</color>");
                return false;
            }

            CurrentHearts--;

            // If we were at max hearts, start the recovery timer for this missing heart
            if (nextRecoveryUtcTicks <= 0)
            {
                nextRecoveryUtcTicks = DateTime.UtcNow.AddSeconds(RecoveryIntervalSeconds).Ticks;
            }

            SaveState();
            OnHeartsChanged?.Invoke(CurrentHearts, maxHearts);
            Debug.Log($"<color=red>HeartManager: Lost 1 heart. Remaining: {CurrentHearts}/{maxHearts}</color>");
            return true;
        }

        /// <summary>
        /// Restores a given amount of hearts.
        /// </summary>
        public void AddHeart(int count = 1)
        {
            if (count <= 0) return;

            CurrentHearts = Mathf.Min(maxHearts, CurrentHearts + count);
            if (CurrentHearts >= maxHearts)
            {
                nextRecoveryUtcTicks = 0;
            }

            SaveState();
            OnHeartsChanged?.Invoke(CurrentHearts, maxHearts);
        }

        /// <summary>
        /// Restores a given amount of hearts (alias for AddHeart).
        /// </summary>
        public void AddHearts(int count = 1) => AddHeart(count);

        /// <summary>
        /// Instantly refills hearts to maximum capacity.
        /// </summary>
        public void RefillAllHearts()
        {
            CurrentHearts = maxHearts;
            nextRecoveryUtcTicks = 0;
            SaveState();
            OnHeartsChanged?.Invoke(CurrentHearts, maxHearts);
            Debug.Log("<color=green>HeartManager: All hearts refilled to max!</color>");
        }

        /// <summary>
        /// Returns remaining seconds until the next heart regenerates.
        /// </summary>
        public float GetRemainingRecoverySeconds()
        {
            if (CurrentHearts >= maxHearts || nextRecoveryUtcTicks <= 0)
            {
                return 0f;
            }

            DateTime target = new DateTime(nextRecoveryUtcTicks, DateTimeKind.Utc);
            double diff = (target - DateTime.UtcNow).TotalSeconds;
            return Mathf.Max(0f, (float)diff);
        }

        /// <summary>
        /// Returns formatted string of remaining recovery time (e.g. '14:59' or 'FULL').
        /// </summary>
        public string GetFormattedRecoveryTime()
        {
            if (CurrentHearts >= maxHearts)
            {
                return "FULL";
            }

            float sec = GetRemainingRecoverySeconds();
            int m = Mathf.FloorToInt(sec / 60f);
            int s = Mathf.FloorToInt(sec % 60f);
            return $"{m:D2}:{s:D2}";
        }

        #region Editor Context Menus for Fast Testing
        [ContextMenu("Refill All Hearts (5)")]
        public void EditorRefillHearts() => RefillAllHearts();

        [ContextMenu("Deduct 1 Heart")]
        public void EditorDeductHeart() => DeductHeart();

        [ContextMenu("Set Hearts to 0")]
        public void EditorSetZeroHearts()
        {
            CurrentHearts = 0;
            if (nextRecoveryUtcTicks <= 0)
            {
                nextRecoveryUtcTicks = DateTime.UtcNow.AddSeconds(RecoveryIntervalSeconds).Ticks;
            }
            SaveState();
            OnHeartsChanged?.Invoke(CurrentHearts, maxHearts);
        }

        [ContextMenu("Reset Saved Hearts Progress")]
        public void EditorResetPrefs()
        {
            if (SaveDataService.Instance != null && SaveDataService.Instance.Data != null)
            {
                SaveDataService.Instance.Data.hearts = maxHearts;
                SaveDataService.Instance.Data.nextHeartRecoveryUtcTicks = 0;
                SaveDataService.Instance.Save();
            }
            LoadState();
            OnHeartsChanged?.Invoke(CurrentHearts, maxHearts);
            Debug.Log("<color=yellow>HeartManager: Hearts reset to default via SaveDataService!</color>");
        }
        #endregion
    }
}
