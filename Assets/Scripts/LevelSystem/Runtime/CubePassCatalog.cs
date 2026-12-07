using System;
using System.Collections.Generic;

namespace LegoPuzzle.Runtime
{
    public enum CubePassRewardKind
    {
        Coins = 0,
        Gems = 1,
        Hammer = 2,
        Freeze = 3
    }

    [Serializable]
    public struct CubePassRewardItem
    {
        public CubePassRewardKind kind;
        public int amount;

        public CubePassRewardItem(CubePassRewardKind kind, int amount)
        {
            this.kind = kind;
            this.amount = amount;
        }
    }

    [Serializable]
    public class CubePassStepDef
    {
        public int stepIndex;       // 1..20
        public int pointsRequired;  // 2,4,6...40
        public bool isChest;
        public CubePassRewardItem[] premiumRewards;
        public CubePassRewardItem[] freeRewards;
    }

    /// <summary>
    /// Static Cube Pass reward table. Paid track is authored; free = half amounts, chests → 500 coins.
    /// </summary>
    public static class CubePassCatalog
    {
        public const int StepCount = 20;
        public const int PointsPerLevel = 1;
        public const int MaxPoints = 40;
        public const int FreeChestReplacementCoins = 500;

        private static CubePassStepDef[] steps;

        public static IReadOnlyList<CubePassStepDef> Steps
        {
            get
            {
                EnsureBuilt();
                return steps;
            }
        }

        public static CubePassStepDef GetStep(int stepIndex1Based)
        {
            EnsureBuilt();
            if (stepIndex1Based < 1 || stepIndex1Based > steps.Length) return null;
            return steps[stepIndex1Based - 1];
        }

        private static void EnsureBuilt()
        {
            if (steps != null) return;

            var premium = new (bool chest, CubePassRewardItem[] rewards)[]
            {
                (false, new[] { R(CubePassRewardKind.Coins, 100) }),
                (false, new[] { R(CubePassRewardKind.Gems, 10) }),
                (false, new[] { R(CubePassRewardKind.Freeze, 5) }),
                (false, new[] { R(CubePassRewardKind.Coins, 500) }),
                (true,  new[] { R(CubePassRewardKind.Hammer, 5), R(CubePassRewardKind.Coins, 500), R(CubePassRewardKind.Freeze, 5) }),
                (false, new[] { R(CubePassRewardKind.Coins, 700) }),
                (false, new[] { R(CubePassRewardKind.Hammer, 5), R(CubePassRewardKind.Freeze, 5) }),
                (false, new[] { R(CubePassRewardKind.Gems, 20) }),
                (false, new[] { R(CubePassRewardKind.Coins, 700), R(CubePassRewardKind.Gems, 20) }),
                (true,  new[] { R(CubePassRewardKind.Coins, 1000), R(CubePassRewardKind.Hammer, 10), R(CubePassRewardKind.Freeze, 10) }),
                (false, new[] { R(CubePassRewardKind.Freeze, 5) }),
                (false, new[] { R(CubePassRewardKind.Coins, 1000) }),
                (false, new[] { R(CubePassRewardKind.Gems, 20), R(CubePassRewardKind.Hammer, 5) }),
                (false, new[] { R(CubePassRewardKind.Coins, 1000) }),
                (true,  new[] { R(CubePassRewardKind.Coins, 2000), R(CubePassRewardKind.Hammer, 10), R(CubePassRewardKind.Freeze, 10) }),
                (false, new[] { R(CubePassRewardKind.Gems, 25) }),
                (false, new[] { R(CubePassRewardKind.Coins, 1000) }),
                (false, new[] { R(CubePassRewardKind.Hammer, 10), R(CubePassRewardKind.Freeze, 10) }),
                (false, new[] { R(CubePassRewardKind.Coins, 1000), R(CubePassRewardKind.Gems, 20) }),
                (true,  new[] { R(CubePassRewardKind.Coins, 2500), R(CubePassRewardKind.Gems, 30), R(CubePassRewardKind.Hammer, 15), R(CubePassRewardKind.Freeze, 15) }),
            };

            steps = new CubePassStepDef[premium.Length];
            for (int i = 0; i < premium.Length; i++)
            {
                bool chest = premium[i].chest;
                var paid = premium[i].rewards;
                steps[i] = new CubePassStepDef
                {
                    stepIndex = i + 1,
                    pointsRequired = (i + 1) * 2,
                    isChest = chest,
                    premiumRewards = paid,
                    freeRewards = BuildFreeRewards(chest, paid)
                };
            }
        }

        private static CubePassRewardItem[] BuildFreeRewards(bool isChest, CubePassRewardItem[] paid)
        {
            if (isChest)
                return new[] { R(CubePassRewardKind.Coins, FreeChestReplacementCoins) };

            if (paid == null || paid.Length == 0)
                return Array.Empty<CubePassRewardItem>();

            var free = new CubePassRewardItem[paid.Length];
            for (int i = 0; i < paid.Length; i++)
            {
                int half = paid[i].amount / 2;
                if (paid[i].amount > 0 && half <= 0)
                    half = 1;
                free[i] = R(paid[i].kind, half);
            }

            return free;
        }

        private static CubePassRewardItem R(CubePassRewardKind kind, int amount)
        {
            return new CubePassRewardItem(kind, amount);
        }
    }
}
