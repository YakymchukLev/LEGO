using System;
using UnityEngine;

namespace LegoPuzzle.Runtime
{
    /// <summary>
    /// Cube Pass progress / claims / grants. Safe to call from Game or Menu scenes.
    /// Does not touch UI hierarchy.
    /// </summary>
    public static class CubePassService
    {
        public const int SeasonDurationDays = 30;
        public static event Action OnPassChanged;

        public static bool TryGetData(out GameSaveData data)
        {
            data = null;
            if (!SaveDataService.HasInstance || SaveDataService.Instance == null || SaveDataService.Instance.Data == null)
                return false;
            data = SaveDataService.Instance.Data;
            return true;
        }

        public static bool IsProgressUnlocked()
        {
            return CubePassButton.IsUnlocked();
        }

        /// <summary>
        /// Arms tracking after level 25. Clears any points earned while the pass was locked.
        /// </summary>
        public static void EnsureProgressArmed()
        {
            if (!TryGetData(out GameSaveData data)) return;
            if (!IsProgressUnlocked()) return;

            if (!data.cubePassProgressEnabled)
            {
                data.cubePassProgressEnabled = true;
                data.cubePassPoints = 0;
                data.cubePassFreeClaimedMask = 0;
                data.cubePassPremiumClaimedMask = 0;
                data.cubePassSeasonEndUtcTicks = 0;
            }

            EnsureSeasonStarted();
        }

        public static void EnsureSeasonStarted()
        {
            if (!TryGetData(out GameSaveData data)) return;
            if (!IsProgressUnlocked()) return;
            if (!data.cubePassProgressEnabled) return;
            if (data.cubePassSeasonEndUtcTicks > 0) return;

            data.cubePassSeasonEndUtcTicks = DateTime.UtcNow.AddDays(SeasonDurationDays).Ticks;
            SaveDataService.Instance.Save();
        }

        public static TimeSpan GetSeasonTimeRemaining()
        {
            if (!TryGetData(out GameSaveData data))
                return TimeSpan.FromDays(SeasonDurationDays);

            if (!IsProgressUnlocked() || !data.cubePassProgressEnabled || data.cubePassSeasonEndUtcTicks <= 0)
                return TimeSpan.FromDays(SeasonDurationDays);

            long left = data.cubePassSeasonEndUtcTicks - DateTime.UtcNow.Ticks;
            if (left <= 0) return TimeSpan.Zero;
            return TimeSpan.FromTicks(left);
        }

        public static string FormatSeasonCountdown()
        {
            if (!IsProgressUnlocked())
                return $"UNLOCKS AT LEVEL {CubePassButton.UnlockLevel}";

            EnsureProgressArmed();
            TimeSpan left = GetSeasonTimeRemaining();
            if (left.TotalSeconds <= 0)
                return "SEASON ENDED";

            int days = Mathf.Max(0, left.Days);
            int hours = Mathf.Max(0, left.Hours);
            return $"SEASON ENDS IN: {days}d {hours}h";
        }

        /// <summary>+1 Cube Pass point when a level is completed (only after level 25 unlock).</summary>
        public static void NotifyLevelCompleted()
        {
            if (!IsProgressUnlocked()) return;
            if (!TryGetData(out GameSaveData data)) return;

            EnsureProgressArmed();
            if (GetSeasonTimeRemaining() <= TimeSpan.Zero)
            {
                ResetCycle(data, renewSeason: true);
            }

            data.cubePassPoints = Mathf.Min(CubePassCatalog.MaxPoints, data.cubePassPoints + CubePassCatalog.PointsPerLevel);
            SaveDataService.Instance.Save();
            OnPassChanged?.Invoke();
        }

        public static bool IsFreeClaimed(GameSaveData data, int stepIndex1Based)
        {
            if (data == null || stepIndex1Based < 1 || stepIndex1Based > 32) return false;
            return (data.cubePassFreeClaimedMask & (1 << (stepIndex1Based - 1))) != 0;
        }

        public static bool IsPremiumClaimed(GameSaveData data, int stepIndex1Based)
        {
            if (data == null || stepIndex1Based < 1 || stepIndex1Based > 32) return false;
            return (data.cubePassPremiumClaimedMask & (1 << (stepIndex1Based - 1))) != 0;
        }

        public static bool CanClaimFree(int stepIndex1Based)
        {
            if (!TryGetData(out GameSaveData data)) return false;
            var step = CubePassCatalog.GetStep(stepIndex1Based);
            if (step == null) return false;
            if (IsFreeClaimed(data, stepIndex1Based)) return false;
            return data.cubePassPoints >= step.pointsRequired;
        }

        public static bool CanClaimPremium(int stepIndex1Based)
        {
            if (!TryGetData(out GameSaveData data)) return false;
            if (!data.cubePassPremiumUnlocked) return false;
            var step = CubePassCatalog.GetStep(stepIndex1Based);
            if (step == null) return false;
            if (IsPremiumClaimed(data, stepIndex1Based)) return false;
            return data.cubePassPoints >= step.pointsRequired;
        }

        public static bool TryClaimFree(int stepIndex1Based)
        {
            if (!CanClaimFree(stepIndex1Based)) return false;
            if (!TryGetData(out GameSaveData data)) return false;

            var step = CubePassCatalog.GetStep(stepIndex1Based);
            GrantRewards(step.freeRewards);
            data.cubePassFreeClaimedMask |= (1 << (stepIndex1Based - 1));
            SaveDataService.Instance.Save();
            TryResetIfComplete(data);
            OnPassChanged?.Invoke();
            return true;
        }

        public static bool TryClaimPremium(int stepIndex1Based)
        {
            if (!CanClaimPremium(stepIndex1Based)) return false;
            if (!TryGetData(out GameSaveData data)) return false;

            var step = CubePassCatalog.GetStep(stepIndex1Based);
            GrantRewards(step.premiumRewards);
            data.cubePassPremiumClaimedMask |= (1 << (stepIndex1Based - 1));
            SaveDataService.Instance.Save();
            TryResetIfComplete(data);
            OnPassChanged?.Invoke();
            return true;
        }

        public static void UnlockPremium()
        {
            if (!TryGetData(out GameSaveData data)) return;
            if (data.cubePassPremiumUnlocked) return;

            data.cubePassPremiumUnlocked = true;
            SaveDataService.Instance.Save();
            OnPassChanged?.Invoke();
            Debug.Log("<color=#F5C542><b>[CubePass]</b> Premium (Block Pass) unlocked.</color>");
        }

        public static int GetCurrentStepNumber(GameSaveData data)
        {
            if (data == null) return 1;
            int points = data.cubePassPoints;
            for (int i = 0; i < CubePassCatalog.StepCount; i++)
            {
                var step = CubePassCatalog.GetStep(i + 1);
                if (points < step.pointsRequired)
                    return step.stepIndex;
            }
            return CubePassCatalog.StepCount;
        }

        public static void GetProgressInCurrentStep(GameSaveData data, out int current, out int needed, out int stepNumber)
        {
            current = 0;
            needed = 2;
            stepNumber = 1;
            if (data == null) return;

            int points = data.cubePassPoints;
            int prev = 0;
            for (int i = 0; i < CubePassCatalog.StepCount; i++)
            {
                var step = CubePassCatalog.GetStep(i + 1);
                if (points < step.pointsRequired)
                {
                    stepNumber = step.stepIndex;
                    needed = step.pointsRequired - prev;
                    current = Mathf.Clamp(points - prev, 0, needed);
                    return;
                }
                prev = step.pointsRequired;
            }

            stepNumber = CubePassCatalog.StepCount;
            needed = 2;
            current = 2;
        }

        private static void TryResetIfComplete(GameSaveData data)
        {
            if (data == null) return;

            for (int i = 1; i <= CubePassCatalog.StepCount; i++)
            {
                if (!IsFreeClaimed(data, i)) return;
                if (data.cubePassPremiumUnlocked && !IsPremiumClaimed(data, i)) return;
            }

            ResetCycle(data, renewSeason: true);
            Debug.Log("<color=#F5C542><b>[CubePass]</b> All rewards collected — pass reset to start.</color>");
        }

        public static void ResetCycle(GameSaveData data, bool renewSeason)
        {
            if (data == null) return;
            data.cubePassPoints = 0;
            data.cubePassFreeClaimedMask = 0;
            data.cubePassPremiumClaimedMask = 0;
            // Keep premium ownership across cycles.
            if (renewSeason)
                data.cubePassSeasonEndUtcTicks = DateTime.UtcNow.AddDays(SeasonDurationDays).Ticks;
            if (SaveDataService.HasInstance)
                SaveDataService.Instance.Save();
            OnPassChanged?.Invoke();
        }

        public static void DebugAddPoints(int amount)
        {
            if (!TryGetData(out GameSaveData data)) return;
            EnsureSeasonStarted();
            data.cubePassPoints = Mathf.Clamp(data.cubePassPoints + amount, 0, CubePassCatalog.MaxPoints);
            SaveDataService.Instance.Save();
            OnPassChanged?.Invoke();
        }

        /// <summary>
        /// Dev: jump progress to the next Cube Pass cell (completes the current step threshold).
        /// </summary>
        public static void DebugAdvanceToNextStep()
        {
            if (!TryGetData(out GameSaveData data)) return;

            data.cubePassProgressEnabled = true;
            if (data.cubePassSeasonEndUtcTicks <= 0)
                data.cubePassSeasonEndUtcTicks = DateTime.UtcNow.AddDays(SeasonDurationDays).Ticks;

            int points = data.cubePassPoints;
            for (int i = 0; i < CubePassCatalog.StepCount; i++)
            {
                var step = CubePassCatalog.GetStep(i + 1);
                if (step == null) continue;
                if (points < step.pointsRequired)
                {
                    data.cubePassPoints = step.pointsRequired;
                    SaveDataService.Instance.Save();
                    OnPassChanged?.Invoke();
                    Debug.Log($"<color=#F5C542><b>[CubePass]</b> Dev skip → step {step.stepIndex} ({data.cubePassPoints} pts).</color>");
                    return;
                }
            }

            data.cubePassPoints = CubePassCatalog.MaxPoints;
            SaveDataService.Instance.Save();
            OnPassChanged?.Invoke();
            Debug.Log("<color=#F5C542><b>[CubePass]</b> Dev skip — already at max.</color>");
        }

        public static void DebugResetPass()
        {
            if (!TryGetData(out GameSaveData data)) return;
            data.cubePassPremiumUnlocked = false;
            ResetCycle(data, renewSeason: true);
        }

        private static void GrantRewards(CubePassRewardItem[] rewards)
        {
            if (rewards == null) return;

            for (int i = 0; i < rewards.Length; i++)
            {
                CubePassRewardItem item = rewards[i];
                if (item.amount <= 0) continue;

                switch (item.kind)
                {
                    case CubePassRewardKind.Coins:
                        if (CoinManager.HasInstance)
                            CoinManager.Instance.AddCoins(item.amount);
                        else if (TryGetData(out GameSaveData d1))
                            d1.coins += item.amount;
                        break;

                    case CubePassRewardKind.Gems:
                        if (GemManager.HasInstance)
                            GemManager.Instance.AddGems(item.amount);
                        else if (TryGetData(out GameSaveData d2))
                            d2.gems += item.amount;
                        break;

                    case CubePassRewardKind.Hammer:
                        if (TryGetData(out GameSaveData d3))
                            d3.hammerCharges += item.amount;
                        var hammer = UnityEngine.Object.FindAnyObjectByType<HammerBooster>(FindObjectsInactive.Include);
                        if (hammer != null) hammer.AddCharges(item.amount);
                        break;

                    case CubePassRewardKind.Freeze:
                        if (TryGetData(out GameSaveData d4))
                            d4.freezeCharges += item.amount;
                        var freeze = UnityEngine.Object.FindAnyObjectByType<TimeFreezeBooster>(FindObjectsInactive.Include);
                        if (freeze != null) freeze.AddCharges(item.amount);
                        break;
                }
            }

            if (SaveDataService.HasInstance)
                SaveDataService.Instance.Save();
        }
    }
}
