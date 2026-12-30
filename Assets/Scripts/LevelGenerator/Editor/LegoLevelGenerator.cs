#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using LegoPuzzle.Data;

namespace LegoPuzzle.Editor
{
    /// <summary>
    /// Процедурний генератор рівнів для LEGO Puzzle (Версія 2.0).
    /// Включає:
    /// - Точні орієнтації бортиків всередину (Inward) без щілин і розривів.
    /// - Вимкнені універсальні ворота (100% строгі кольори деталей).
    /// - Різноманітні архетипи полів (Острови, перешийки, лабіринти, паркувальні кишені).
    /// - Глибокий Scramble з гарантією блокування воріт на 1-му кроці.
    /// - Жорсткий контроль складності через BFS-розв'язувач.
    /// </summary>
    public static class LegoLevelGenerator
    {
        public enum BoardArchetype
        {
            StandardArena = 0,       // Класична відкрита арена
            CenterPillar = 1,        // Центральний острів / моноліт (Donut/Ring)
            ChokepointChambers = 2,  // Дві кімнати з вузьким перешийком (Hourglass)
            CorridorMaze = 3,        // Лабіринтні повороти
            Alcoves = 4,             // Паркувальні кишені / тупики для роз'їзду (Klotski alcoves)
            FortressVault = 5,       // Фортеця з кутовими бастіонами (хрестоподібна арена)
            SwitchbackLabyrinth = 6, // Звивисті S-подібні перегородки (серпантин)
            AsymmetricIslands = 7,   // Асиметричні острови перешкод
            DumbbellVertical = 8,    // I-форма: дві широкі зали + вузький вертикальний коридор
            DumbbellHorizontal = 9,  // H-форма: дві бічні зали + горизонтальний коридор
            WideGallery = 10,        // Широка низька галерея (landscape)
            TwinChambers = 11        // Дві вежі/шахти, з'єднані мостом посередині
        }

        public enum DifficultyTier
        {
            Custom = 0,         // Власні налаштування
            VeryEasy = 1,       // Дуже легко (2-3 деталі, 3-5 ходів, без перешкод)
            Easy = 2,           // Легко (4 деталі, 6-9 ходів, чиста арена 7x7)
            Medium = 3,         // Середньо (6 деталей, 12-16 ходів, 8x8, 2 слайдери, перешкоди)
            Hard = 4,           // Складно (8 деталей, 18-24 ходи, 9x9, 3 слайдери, перешийок)
            VeryHard = 5,       // Дуже складно (10 деталей, 25-32 ходи, 10x10, 4 слайдери, лабіринти)
            Expert = 6,         // Експерт (10–11 деталей, силуети, майже без Free)
            Nightmare = 7       // Пекло: лише слайдери, лід, дабли, бар'єри, вузькі ходи — біль для гравця
        }

        [Serializable]
        public class GenerationSettings
        {
            [Header("Параметри рівня")]
            public int levelIndex = 1;
            public string levelTitle = "Level 1";
            public float timeLimitSeconds = 60f;
            public int movesLimit = 0;
            public DifficultyTier difficultyTier = DifficultyTier.Easy;

            [Header("Розміри сітки")]
            public int gridWidth = 6;
            public int gridHeight = 6;
            public BoardArchetype archetype = BoardArchetype.StandardArena;

            [Header("Деталі LEGO")]
            public int pieceCount = 2;
            public bool allowFreeMove = true;
            public bool allowHorizontalOnly = false;
            public bool allowVerticalOnly = false;

            [Header("Перешкоди (Obstacles)")]
            public bool allowObstacles = false;
            public int obstacleCount = 0;

            [Header("Заморожені блоки (Frozen Pieces)")]
            public bool allowFrozenPieces = false;
            public int frozenPieceCount = 0; // 0 = авто відповідно до складності або бажана к-сть
            public int maxFreezeCount = 2;   // Максимальний лічильник заморозки (на скільки виходів)

            [Header("Заморожені ворота (Frozen Gates)")]
            public bool allowFrozenGates = false;
            public int frozenGateCount = 0;     // скільки груп воріт заморозити
            public int maxGateFreezeCount = 2;  // макс. лічильник заморозки на групу воріт

            [Header("Подвійні блоки (Double Layer)")]
            public bool allowDoubleBlocks = false;
            public int doubleBlockCount = 0; // скільки деталей зробити подвійними

            [Header("Рухомі бар'єри (Movable Barriers)")]
            public bool allowMovableBarriers = false;
            public int movableBarrierCount = 0; // скільки бар'єрів додати (форми — з увімкнених shape flags)

            [Header("Невідомі блоки (Mystery Blocks)")]
            public bool allowMysteryBlocks = false;
            public int mysteryBlockCount = 0; // скільки деталей зробити невідомими (чорні з «?»)

            [Header("Ворота")]
            public bool allowUniversalGates = false; // За замовчуванням ВИМКНЕНО!

            [Header("Форми блоків")]
            public bool useShape1x1 = false;
            public bool useShape1x2 = true;
            public bool useShape1x3 = false;
            public bool useShape2x2 = true;
            public bool useShapeL = true;
            public bool useShapeL2x2 = false;
            public bool useShapeT3x2 = false;
            public bool useShapeCross3x3 = false;

            [Header("Палітра кольорів")]
            public List<BlockColorType> allowedColors = new List<BlockColorType>()
            {
                BlockColorType.Red,
                BlockColorType.Yellow,
                BlockColorType.Blue
            };

            [Header("Складність та Scramble")]
            public int targetMinMoves = 3;
            public int scrambleSteps = 100;
            public int randomSeed = 0; // 0 = випадковий час

            [Tooltip("Жорстокий feel: майже без Free, більше льоду/слайдерів, post-harden після розв'язку.")]
            public bool brutalFeel = false;
        }

        public enum BfsStopReason
        {
            Unknown = 0,
            OptimalVerified = 1,
            Verified = 1,
            NoSolution = 2,
            StateLimitReached = 3,
            LimitReached = 3,
            TimeBudgetExceeded = 4,
            Cancelled = 5,
            InvalidInitialState = 6,
            PathFoundButOptimalityNotProven = 7
        }

        public struct SolverResult
        {
            public bool isSolvable;
            public int optimalMoves;
            public List<string> solutionTrace;
            public int exploredStates;
            public int discoveredStates;
            public BfsStopReason stopReason;
            public bool resumedSearch;
            public int rootInitializations;
            public int exploredAtStart;
            public int statePoolAtStart;
            public int visitedAtStart;
            public int frontierAtStart;
            public string boardFingerprint;
            public bool treatBarriersAsStatic;
        }

        private sealed class HighTargetRefineStats
        {
            public int bfsChecks;
            public int verifiedMutations;
            public int limitReachedMutations;
            public int noSolutionMutations;
            public int stretchGain;
            public long stretchMs;
            public long hillMs;
            public long pushMs;
            public long fillMs;
            public int batchMutations;
            public int acceptedBatches;
            public int rolledBackBatches;
            public int firstPassVerified;
            public int firstPassNoSolution;
            public int firstPassLimitReached;
            public int escalatedSearches;
            public int escalatedVerified;
            public int escalatedLimitReached;
            public int escalatedNoSolution;
            public int structuralChanges;
            public int emptyPctBefore;
            public int emptyPctAfter;
            public int nearBefore;
            public int nearAfter;
            public int movesBefore;
            public int movesAfter;
        }

        public struct GenerationResult
        {
            public LevelData levelData;
            public SolverResult solverResult;
            public bool success;
            public string errorMessage;
            /// <summary>True, якщо основний пошук не знайшов дошку і взято простіший запасний рівень.</summary>
            public bool usedFallback;
            /// <summary>True, якщо дошка підтверджена BFS, але це чернетка: нижче цілі або запасний шлях.</summary>
            public bool isDraft;
        }

        #region Difficulty Curve & Tiers

        public static GenerationSettings GetSettingsForDifficulty(DifficultyTier tier, int levelIndex = 1)
        {
            var s = new GenerationSettings();
            s.levelIndex = Mathf.Max(1, levelIndex);
            s.levelTitle = $"Level {s.levelIndex}";
            s.randomSeed = s.levelIndex * 1337 + 42;
            s.difficultyTier = tier;
            s.allowUniversalGates = false;

            switch (tier)
            {
                case DifficultyTier.VeryEasy:
                    s.gridWidth = 6;
                    s.gridHeight = 6;
                    s.archetype = BoardArchetype.StandardArena;
                    s.pieceCount = 2;
                    s.timeLimitSeconds = 60f;
                    s.allowFreeMove = true;
                    s.allowHorizontalOnly = false;
                    s.allowVerticalOnly = false;
                    s.allowObstacles = false;
                    s.obstacleCount = 0;
                    s.allowFrozenPieces = false;
                    s.frozenPieceCount = 0;
                    s.maxFreezeCount = 0;
                    s.allowFrozenGates = false;
                    s.frozenGateCount = 0;
                    s.maxGateFreezeCount = 0;
                    s.allowDoubleBlocks = false;
                    s.doubleBlockCount = 0;
                    s.allowMovableBarriers = false;
                    s.movableBarrierCount = 0;
                    s.allowMysteryBlocks = false;
                    s.mysteryBlockCount = 0;
                    s.useShape1x2 = true;
                    s.useShape2x2 = true;
                    s.useShape1x1 = s.useShape1x3 = s.useShapeL = s.useShapeL2x2 = s.useShapeT3x2 = s.useShapeCross3x3 = false;
                    s.allowedColors = new List<BlockColorType> { BlockColorType.Red, BlockColorType.Yellow };
                    s.targetMinMoves = 3;
                    s.scrambleSteps = 60;
                    break;

                case DifficultyTier.Easy:
                    s.gridWidth = 6;
                    s.gridHeight = 8;
                    s.archetype = BoardArchetype.StandardArena;
                    s.pieceCount = 3;
                    s.timeLimitSeconds = 75f;
                    s.allowFreeMove = true;
                    s.allowHorizontalOnly = false;
                    s.allowVerticalOnly = false;
                    s.allowObstacles = false;
                    s.obstacleCount = 0;
                    s.allowFrozenPieces = false;
                    s.frozenPieceCount = 0;
                    s.maxFreezeCount = 0;
                    s.allowFrozenGates = false;
                    s.frozenGateCount = 0;
                    s.maxGateFreezeCount = 0;
                    s.allowDoubleBlocks = false;
                    s.doubleBlockCount = 0;
                    s.allowMysteryBlocks = false;
                    s.mysteryBlockCount = 0;
                    s.useShape1x2 = true;
                    s.useShape2x2 = true;
                    s.useShapeL = true;
                    s.useShape1x1 = s.useShape1x3 = s.useShapeL2x2 = s.useShapeT3x2 = s.useShapeCross3x3 = false;
                    s.allowedColors = new List<BlockColorType> { BlockColorType.Red, BlockColorType.Yellow, BlockColorType.Blue };
                    s.targetMinMoves = 5;
                    s.scrambleSteps = 80;
                    break;

                case DifficultyTier.Medium:
                    s.gridWidth = 7;
                    s.gridHeight = 10;
                    s.archetype = (levelIndex % 2 == 0) ? BoardArchetype.ChokepointChambers : BoardArchetype.CenterPillar;
                    s.pieceCount = 6;
                    s.timeLimitSeconds = 120f;
                    s.allowFreeMove = true;
                    s.allowHorizontalOnly = true;
                    s.allowVerticalOnly = true;
                    s.allowObstacles = true;
                    s.obstacleCount = 2;
                    s.allowFrozenPieces = true;
                    s.frozenPieceCount = 1;
                    s.maxFreezeCount = 1;
                    s.allowFrozenGates = false;
                    s.frozenGateCount = 0;
                    s.maxGateFreezeCount = 0;
                    s.allowDoubleBlocks = true;
                    s.doubleBlockCount = 1;
                    s.allowMysteryBlocks = false;
                    s.mysteryBlockCount = 0;
                    s.useShape1x2 = true;
                    s.useShape1x3 = true;
                    s.useShape2x2 = true;
                    s.useShapeL = true;
                    s.useShapeL2x2 = true;
                    s.useShapeT3x2 = false;
                    s.useShape1x1 = s.useShapeCross3x3 = false;
                    s.allowedColors = new List<BlockColorType> { BlockColorType.Red, BlockColorType.Yellow, BlockColorType.Blue, BlockColorType.Green, BlockColorType.Teal, BlockColorType.ForestGreen, BlockColorType.Purple, BlockColorType.Orange };
                    s.targetMinMoves = 6;
                    s.scrambleSteps = 120;
                    break;

                case DifficultyTier.Hard:
                    s.gridWidth = 8;
                    s.gridHeight = 12;
                    s.archetype = (levelIndex % 3) switch
                    {
                        0 => BoardArchetype.DumbbellVertical,
                        1 => BoardArchetype.ChokepointChambers,
                        _ => BoardArchetype.CorridorMaze
                    };
                    s.pieceCount = 8;
                    s.timeLimitSeconds = 180f;
                    s.allowFreeMove = true;
                    s.allowHorizontalOnly = true;
                    s.allowVerticalOnly = true;
                    s.allowObstacles = true;
                    s.obstacleCount = 2;
                    s.allowFrozenPieces = true;
                    s.frozenPieceCount = 1;
                    s.maxFreezeCount = 2;
                    s.allowFrozenGates = true;
                    s.frozenGateCount = 1;
                    s.maxGateFreezeCount = 1;
                    s.allowDoubleBlocks = true;
                    s.doubleBlockCount = 1;
                    s.allowMysteryBlocks = false;
                    s.mysteryBlockCount = 0;
                    s.useShape1x2 = true;
                    s.useShape1x3 = true;
                    s.useShape2x2 = true;
                    s.useShapeL = true;
                    s.useShapeL2x2 = true;
                    s.useShapeT3x2 = true;
                    s.useShapeCross3x3 = false;
                    s.useShape1x1 = false;
                    s.allowedColors = new List<BlockColorType> { BlockColorType.Red, BlockColorType.Yellow, BlockColorType.Blue, BlockColorType.Green, BlockColorType.Teal, BlockColorType.ForestGreen, BlockColorType.Purple, BlockColorType.Pink, BlockColorType.Orange };
                    s.targetMinMoves = 8;
                    s.scrambleSteps = 160;
                    break;

                case DifficultyTier.VeryHard:
                    s.gridWidth = 9;
                    s.gridHeight = 13;
                    s.archetype = (levelIndex % 4) switch
                    {
                        0 => BoardArchetype.DumbbellVertical,
                        1 => BoardArchetype.TwinChambers,
                        2 => BoardArchetype.DumbbellHorizontal,
                        _ => BoardArchetype.CorridorMaze
                    };
                    s.pieceCount = 9;
                    s.timeLimitSeconds = 240f;
                    s.allowFreeMove = true;
                    s.allowHorizontalOnly = true;
                    s.allowVerticalOnly = true;
                    s.allowObstacles = true;
                    s.obstacleCount = 3;
                    s.allowFrozenPieces = true;
                    s.frozenPieceCount = 2;
                    s.maxFreezeCount = 2;
                    s.allowFrozenGates = true;
                    s.frozenGateCount = 1;
                    s.maxGateFreezeCount = 2;
                    s.allowDoubleBlocks = true;
                    s.doubleBlockCount = 2;
                    s.allowMysteryBlocks = false;
                    s.mysteryBlockCount = 0;
                    s.useShape1x2 = true;
                    s.useShape1x3 = true;
                    s.useShape2x2 = true;
                    s.useShapeL = true;
                    s.useShapeL2x2 = true;
                    s.useShapeT3x2 = true;
                    s.useShapeCross3x3 = false;
                    s.useShape1x1 = false;
                    s.allowedColors = new List<BlockColorType> { BlockColorType.Red, BlockColorType.Yellow, BlockColorType.Blue, BlockColorType.Green, BlockColorType.Teal, BlockColorType.ForestGreen, BlockColorType.Purple, BlockColorType.Pink, BlockColorType.Cyan, BlockColorType.Orange };
                    s.targetMinMoves = 10;
                    s.scrambleSteps = 200;
                    break;

                case DifficultyTier.Expert:
                    // Процедурна різноманітність геометрії: прямокутники + силуети (I/H/мости).
                    int variant = Math.Abs(levelIndex + s.randomSeed) % 8;
                    switch (variant)
                    {
                        case 0:
                            s.gridWidth = 9;
                            s.gridHeight = 14;
                            s.archetype = BoardArchetype.DumbbellVertical;
                            s.pieceCount = 10;
                            break;
                        case 1:
                            s.gridWidth = 12;
                            s.gridHeight = 8;
                            s.archetype = BoardArchetype.DumbbellHorizontal;
                            s.pieceCount = 10;
                            break;
                        case 2:
                            s.gridWidth = 9;
                            s.gridHeight = 13;
                            s.archetype = BoardArchetype.TwinChambers;
                            s.pieceCount = 11;
                            break;
                        case 3:
                            s.gridWidth = 13;
                            s.gridHeight = 8;
                            s.archetype = BoardArchetype.WideGallery;
                            s.pieceCount = 10;
                            break;
                        case 4:
                            s.gridWidth = 10;
                            s.gridHeight = 13;
                            s.archetype = BoardArchetype.SwitchbackLabyrinth;
                            s.pieceCount = 11;
                            break;
                        case 5:
                            s.gridWidth = 10;
                            s.gridHeight = 12;
                            s.archetype = BoardArchetype.FortressVault;
                            s.pieceCount = 10;
                            break;
                        case 6:
                            s.gridWidth = 9;
                            s.gridHeight = 12;
                            s.archetype = BoardArchetype.ChokepointChambers;
                            s.pieceCount = 10;
                            break;
                        default:
                            s.gridWidth = 11;
                            s.gridHeight = 13;
                            s.archetype = BoardArchetype.AsymmetricIslands;
                            s.pieceCount = 11;
                            break;
                    }

                    s.timeLimitSeconds = 360f; // 6 хвилин
                    // Free розмиває складність — на Експерті максимум 1 ключ-Free (див. restrictions).
                    s.allowFreeMove = true;
                    s.allowHorizontalOnly = true;
                    s.allowVerticalOnly = true;
                    s.allowObstacles = true;
                    s.obstacleCount = 4;
                    s.allowFrozenPieces = true;
                    s.frozenPieceCount = 3;
                    s.maxFreezeCount = 3;
                    s.allowFrozenGates = true;
                    s.frozenGateCount = 2;
                    s.maxGateFreezeCount = 2;
                    s.allowDoubleBlocks = true;
                    s.doubleBlockCount = 2;
                    s.allowMovableBarriers = true;
                    s.movableBarrierCount = 2;
                    // Mystery unlocks with the tutorial at level 60.
                    s.allowMysteryBlocks = levelIndex >= 60;
                    s.mysteryBlockCount = levelIndex >= 60 ? (levelIndex >= 80 ? 2 : 1) : 0;
                    s.useShape1x1 = false;
                    s.useShape1x2 = true;
                    s.useShape1x3 = true;
                    s.useShape2x2 = true;
                    s.useShapeL = true;
                    s.useShapeL2x2 = true;
                    s.useShapeT3x2 = true;
                    s.useShapeCross3x3 = false;
                    s.allowedColors = new List<BlockColorType> { BlockColorType.Red, BlockColorType.Yellow, BlockColorType.Blue, BlockColorType.Green, BlockColorType.Teal, BlockColorType.ForestGreen, BlockColorType.Purple, BlockColorType.Pink, BlockColorType.Cyan, BlockColorType.Orange };
                    s.targetMinMoves = 14;
                    s.scrambleSteps = 200;
                    s.brutalFeel = true;
                    break;

                case DifficultyTier.Nightmare:
                {
                    // Пекло = ЩІЛЬНІСТЬ + вузькі ходи. Велика порожня арена 10×15 відчувається як Easy.
                    int hell = Math.Abs(levelIndex + s.randomSeed) % 5;
                    switch (hell)
                    {
                        case 0:
                            s.gridWidth = 8; s.gridHeight = 12;
                            s.archetype = BoardArchetype.CorridorMaze;
                            break;
                        case 1:
                            s.gridWidth = 8; s.gridHeight = 11;
                            s.archetype = BoardArchetype.ChokepointChambers;
                            break;
                        case 2:
                            s.gridWidth = 8; s.gridHeight = 13;
                            s.archetype = BoardArchetype.DumbbellVertical;
                            break;
                        case 3:
                            s.gridWidth = 9; s.gridHeight = 11;
                            s.archetype = BoardArchetype.SwitchbackLabyrinth;
                            break;
                        default:
                            s.gridWidth = 8; s.gridHeight = 12;
                            s.archetype = BoardArchetype.TwinChambers;
                            break;
                    }

                    s.pieceCount = 12;
                    s.timeLimitSeconds = 480f;
                    // Free лише риштування на час збірки → Harden зріже у 100% слайдери + densify.
                    s.allowFreeMove = true;
                    s.allowHorizontalOnly = true;
                    s.allowVerticalOnly = true;
                    s.allowObstacles = true;
                    s.obstacleCount = 6;
                    s.allowFrozenPieces = true;
                    s.frozenPieceCount = 4;
                    s.maxFreezeCount = 3;
                    s.allowFrozenGates = true;
                    s.frozenGateCount = 2;
                    s.maxGateFreezeCount = 2;
                    s.allowDoubleBlocks = true;
                    s.doubleBlockCount = 2;
                    s.allowMovableBarriers = true;
                    s.movableBarrierCount = 2;
                    s.allowMysteryBlocks = true;
                    s.mysteryBlockCount = 2;
                    s.allowUniversalGates = false;
                    s.useShape1x1 = false;
                    s.useShape1x2 = true;
                    s.useShape1x3 = true;
                    s.useShape2x2 = true;
                    s.useShapeL = true;
                    s.useShapeL2x2 = true;
                    s.useShapeT3x2 = true;
                    s.useShapeCross3x3 = false;
                    s.allowedColors = new List<BlockColorType>
                    {
                        BlockColorType.Red, BlockColorType.Yellow, BlockColorType.Blue, BlockColorType.Green,
                        BlockColorType.Teal, BlockColorType.ForestGreen,
                        BlockColorType.Purple, BlockColorType.Pink, BlockColorType.Cyan, BlockColorType.Orange
                    };
                    s.targetMinMoves = 100;
                    s.scrambleSteps = 500;
                    s.brutalFeel = true;
                    break;
                }

                default: // Custom
                    s.difficultyTier = DifficultyTier.Custom;
                    break;
            }

            return s;
        }

        public static GenerationSettings GetCurveSettingsForLevel(int levelIndex)
        {
            DifficultyTier tier = levelIndex switch
            {
                <= 3 => DifficultyTier.VeryEasy,
                <= 6 => DifficultyTier.Easy,
                <= 12 => DifficultyTier.Medium,
                <= 25 => DifficultyTier.Hard,
                <= 45 => DifficultyTier.VeryHard,
                <= 70 => DifficultyTier.Expert,
                _ => DifficultyTier.Nightmare
            };

            return GetSettingsForDifficulty(tier, levelIndex);
        }

        /// <summary>
        /// Попередження для вікна: висока ціль ходів погано лягає на поточну геометрію.
        /// </summary>
        public static string GetTargetFeasibilityWarning(GenerationSettings s)
        {
            if (s == null) return null;

            int target = Mathf.Clamp(s.targetMinMoves, 2, 200);
            if (s.difficultyTier == DifficultyTier.Nightmare)
                target = Mathf.Max(target, 100);
            if (target < 25) return null;

            var issues = new List<string>();
            if (s.pieceCount < 10)
                issues.Add($"мало блоків ({s.pieceCount})");
            if (s.useShape1x1)
                issues.Add("увімкнено 1×1");
            if (s.allowFreeMove)
                issues.Add("увімкнено Free");
            int inner = Mathf.Max(1, (s.gridWidth - 2) * (s.gridHeight - 2));
            if (s.pieceCount / (float)inner < 0.12f)
                issues.Add("низька щільність поля");
            if (s.archetype == BoardArchetype.StandardArena)
                issues.Add("відкрита арена");

            if (s.difficultyTier == DifficultyTier.Custom)
            {
                GenerationSettings effective = GetEffectiveGenerationSettings(s);
                int effectiveInner = Mathf.Max(1, (effective.gridWidth - 2) * (effective.gridHeight - 2));
                float uiDensity = s.pieceCount / (float)inner;
                float effectiveDensity = effective.pieceCount / (float)effectiveInner;
                string extra = issues.Count > 0
                    ? " Зараз у вікні: " + string.Join(", ", issues) + "."
                    : "";
                return "Ціль " + target +
                       " ходів може бути недосяжною з обраною кількістю блоків або механіками. Генератор не змінює вимкнені механіки і не підміняє кількість блоків." +
                       extra +
                       $" Щільність UI {uiDensity:0.00}, ефективна щільність {effectiveDensity:0.00}." +
                       " " + DescribeRequestedAndEffectiveSettings(s, effective);
            }

            if (issues.Count == 0) return null;
            return "Ціль " + target + " може бути недосяжною: " + string.Join(", ", issues) + ".";
        }

        public static bool HasUnreliableMoveMetric(SolverResult solver)
        {
            if (solver.optimalMoves <= 0) return false;
            return solver.solutionTrace == null || solver.solutionTrace.Count != solver.optimalMoves;
        }

        public static string GetDifficultyDescription(DifficultyTier tier)
        {
            return tier switch
            {
                DifficultyTier.VeryEasy => "🟢 Дуже легко: 2 деталі, без перешкод (2–3 ходи)",
                DifficultyTier.Easy => "🟡 Легко: 3 деталі, прямокутник 6x8 (3–5 ходів)",
                DifficultyTier.Medium => "🟠 Середньо: 6 деталей, 7x10, перешийок/стовп, слайдери, ❄ (5–7 ходів)",
                DifficultyTier.Hard => "🔴 Складно: 8 деталей, 8x12, I-форма / коридори, ❄ (7–9 ходів)",
                DifficultyTier.VeryHard => "🟣 Дуже складно: 9 деталей, 9x13, I/H/мости, ❄ 2 (9–11 ходів)",
                DifficultyTier.Expert => "👑 Експерт: 10–11 деталей, силуети, майже без Free, ❄/дабли/бар'єри; з 60 — ❓ mystery",
                DifficultyTier.Nightmare => "☠️ Пекло: ціль 100+ ходів BFS, глибокий scramble, densify, лід, слайдери, ❓ mystery. Генерація може бути довгою.",
                _ => "⚙️ Власна складність: Ручні налаштування параметрів"
            };
        }

        #endregion

        #region Generator Engine

        /// <summary>Повертає true, якщо користувач скасував генерацію.</summary>
        public delegate bool GenerationProgress(float progress01, string status);

        /// <param name="timeBudgetSeconds">
        /// Ліміт часу в секундах. 0 або менше = явний безлімітний режим: зупинка лише через Cancel
        /// у прогрес-барі. Для викликів без прогрес-бару 0 замінюється безпечним дефолтним бюджетом.
        /// </param>
        /// <summary>Підсумок останньої генерації: чому відсіялись дошки і яка вийшла (для вікна генератора).</summary>
        public static string LastDiagnostics = "";
        private static string searchDiagnostics = "";

        public static float GetDefaultTimeBudgetSeconds(GenerationSettings settings)
        {
            if (settings == null) return 90f;
            ComputeDifficultyCompensation(settings, out int targetMoves, out _, out _);
            bool hell = settings.difficultyTier == DifficultyTier.Nightmare || settings.brutalFeel;
            if (hell || targetMoves >= 25) return 120f;
            return 90f;
        }

        public static GenerationResult GenerateLevel(
            GenerationSettings settings,
            GenerationProgress onProgress = null,
            float timeBudgetSeconds = 0f)
        {
            searchDiagnostics = "";
            // Без прогрес-бару безліміт міг би заморозити Editor — тоді беремо дефолтний бюджет.
            if (timeBudgetSeconds <= 0f && onProgress == null)
                timeBudgetSeconds = GetDefaultTimeBudgetSeconds(settings);

            GenerationResult r;
            try
            {
                r = GenerateLevelCore(settings, onProgress, timeBudgetSeconds);
            if (r.levelData != null)
            {
                int finalCap = 150000;
                if (settings != null)
                {
                    ComputeDifficultyCompensation(settings, out int finalTarget, out _, out _);
                    if ((settings.difficultyTier == DifficultyTier.Custom && finalTarget >= 25)
                        || settings.difficultyTier == DifficultyTier.Nightmare
                        || settings.difficultyTier == DifficultyTier.Expert
                        || finalTarget >= 25)
                        finalCap = HighTargetCustomBfsStates;
                }
                SolverResult previous = r.solverResult;
                SolverResult verified = finalCap >= HighTargetCustomBfsStates
                    ? SolveHighTargetCandidateBfs(r.levelData, null, "фінальна перевірка")
                    : SolveLevelBFS(r.levelData, finalCap, null);
                bool accepted = TryAcceptFreshBoardVerification(r.levelData, verified, previous, out SolverResult bound, out bool freshSuccess);
                if (freshSuccess)
                {
                    r.solverResult = bound;
                    if (settings != null)
                    {
                        ComputeDifficultyCompensation(settings, out int targetMoves, out int minAcceptableMoves, out _);
                        bool customHigh = settings.difficultyTier == DifficultyTier.Custom && targetMoves >= 25;
                        if (bound.optimalMoves < minAcceptableMoves || (customHigh && r.usedFallback))
                        {
                            r.success = false;
                            r.isDraft = true;
                            if (string.IsNullOrEmpty(r.errorMessage))
                            {
                                r.errorMessage = r.usedFallback
                                    ? $"Основний пошук не зібрав ціль {targetMoves}. Запасна дошка має {bound.optimalMoves} ходів і доступна лише як чернетка."
                                    : $"Ціль була {targetMoves} ходів, підтверджений розв'язок має {bound.optimalMoves}. Збереження доступне як чернетка.";
                            }
                        }
                    }
                }
                else
                {
                    r.success = false;
                    r.solverResult = accepted ? bound : default;
                    r.isDraft = accepted && IsVerifiedSolutionForBoard(r.levelData, bound, false);
                    if (verified.stopReason == BfsStopReason.TimeBudgetExceeded)
                        r.errorMessage = "Час генерації вичерпано під час фінальної перевірки. Успіх не зараховано.";
                    else if (verified.stopReason == BfsStopReason.Cancelled)
                        r.errorMessage = "Генерацію скасовано під час фінальної перевірки.";
                    else if (r.isDraft)
                        r.errorMessage = "Фінальна перевірка не довела оптимальність. Попередній підтверджений результат збережено лише як чернетку цієї самої дошки.";
                    else
                        r.errorMessage = "BFS не підтвердив розв'язок за ліміт станів. Метрика ходів ненадійна — згенеруй ще раз.";
                    searchDiagnostics += " | BFS не підтвердив фінальну дошку";
                }

                int pieces = r.levelData.pieces != null ? r.levelData.pieces.Count : 0;
                int near = CountPiecesNearMatchingGate(r.levelData, 2);
                CountOpenInnerCells(r.levelData, out int open, out int inner);
                LastDiagnostics = $"{searchDiagnostics}{(r.usedFallback ? " | ЗАПАСНИЙ ШЛЯХ" : "")} | " +
                                  $"біля воріт: {near} з {pieces} блоків, порожніх клітинок: {open} з {inner}, ходів: {r.solverResult.optimalMoves}" +
                                  $", кроків трейсу: {(r.solverResult.solutionTrace != null ? r.solverResult.solutionTrace.Count : 0)}";
            }
            else
            {
                LastDiagnostics = searchDiagnostics;
            }
            return r;
            }
            finally
            {
                ClearSolveBudget();
            }
        }

        private static GenerationResult GenerateLevelCore(
            GenerationSettings settings,
            GenerationProgress onProgress,
            float timeBudgetSeconds)
        {
            var result = new GenerationResult();
            System.Random rng = (settings.randomSeed != 0)
                ? new System.Random(settings.randomSeed)
                : new System.Random(Environment.TickCount);

            ComputeDifficultyCompensation(settings, out int targetMoves, out int minAcceptableMoves, out int scrambleBonus);
            bool nightmare = settings.difficultyTier == DifficultyTier.Nightmare;
            bool custom = settings.difficultyTier == DifficultyTier.Custom;
            bool brutal = settings.brutalFeel || nightmare;
            // Висока ціль — крутимось, доки не наберемо ходи (або Cancel).
            bool strictMoveTarget = nightmare || brutal || targetMoves >= 25;
            bool customHighTarget = custom && targetMoves >= 25;

            // Пресети з високою ціллю і Custom ≥25 підтискають поле: інакше слайдер 50 лишається недосяжним.
            // Низька власна ціль лишає сітку, архетип і механіки як у вікні.
            GenerationSettings workSettings = CloneSettings(settings);
            if (customHighTarget)
                ApplyCustomHighTargetHardening(workSettings, targetMoves);
            else if (strictMoveTarget)
                ApplyMercilessHardening(workSettings, targetMoves);
            candidateBfsEscalations = 0;
            candidateBfsFirstPasses = 0;
            searchDiagnostics = DescribeRequestedAndEffectiveSettings(settings, workSettings);

            List<LegoShapeDefinition> shapePool = LoadShapesMatchingSettings(workSettings);
            if (shapePool.Count == 0)
            {
                result.success = false;
                result.errorMessage = "Не знайдено жодної форми LegoShapeDefinition під ефективні налаштування генерації!";
                return result;
            }
            // Складний режим приймає лише ≥90% цілі. Нижчий поріг раніше віддавав легкі дошки як успіх.

            // Довгий scramble не робить оптимальний шлях довшим — лише сповільнює збірку.
            int scrambleCap = targetMoves >= 40 ? 220 : (brutal ? 280 : 250);
            int effectiveScrambleSteps = Mathf.Clamp(
                Mathf.Max(workSettings.scrambleSteps + scrambleBonus / 4, strictMoveTarget ? 140 : workSettings.scrambleSteps),
                Mathf.Min(workSettings.scrambleSteps, scrambleCap),
                scrambleCap);

            bool silhouette = IsSilhouetteArchetype(workSettings.archetype);
            bool heavyMechanics = workSettings.allowMovableBarriers || workSettings.allowDoubleBlocks
                                  || workSettings.allowFrozenPieces || workSettings.allowFrozenGates
                                  || workSettings.allowMysteryBlocks;
            if (silhouette && !strictMoveTarget)
                effectiveScrambleSteps = Mathf.Min(effectiveScrambleSteps, brutal ? 200 : 160);

            // Висока ціль: більше розкладок, доки не наберемо ходи або не вичерпаємо бюджет.
            int maxAttempts = customHighTarget ? 16
                : custom ? 10
                : strictMoveTarget ? (targetMoves >= 40 ? 12 : 10)
                : (brutal ? 48 : (heavyMechanics ? 28 : (silhouette ? 32 : 40)));
            // Власна складність і висока ціль: короткий BFS часто не встигає на 9+ деталях.
            int bfsStates = custom || targetMoves >= 25 ? 100000
                : (brutal ? 50000 : (heavyMechanics ? 20000 : 28000));
            int rejBuild = 0, rejImmediate = 0, rejNearGate = 0, rejUnsolved = 0, tried = 0;
            int rejVerified = 0, rejNoSolution = 0, rejLimitReached = 0, rejTimeBudget = 0, rejCancelled = 0;
            int rejInvalidInitial = 0, rejOptimalityUnproven = 0, rejInvalidGeometry = 0;
            int rejReverseWitness = 0, rejSolverWitnessMismatch = 0;
            int verifiedBelowFloor = 0, verifiedSaved = 0;
            var attemptDiagnostics = new System.Text.StringBuilder();
            string stopReason = "maxAttempts";
            int pushedTotal = 0, filledTotal = 0;
            // Відсування від воріт і заповнення — лише для складних режимів, легкі рівні лишаються легкими.
            bool hardPass = custom || strictMoveTarget;
            // 0 або менше — явний безліміт. Більше не підміняємо його внутрішнім бюджетом strict-режиму.
            bool hasTimeLimit = timeBudgetSeconds > 0f;
            float budget = hasTimeLimit ? timeBudgetSeconds : float.PositiveInfinity;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            BindSolveBudget(sw, budget, onProgress);

            bool ShouldStop(float progress01, string status)
            {
                if (hasTimeLimit && sw.Elapsed.TotalSeconds >= budget)
                    return true;
                return onProgress != null && onProgress(Mathf.Clamp01(progress01), status);
            }

            LevelData bestLevel = null;
            SolverResult bestSolver = default;
            int bestMoveCount = -1;
            bool cancelled = false;
            bool timedOut = false;
            string timeoutStage = null;
            HighTargetRefineStats refineStats = customHighTarget ? new HighTargetRefineStats() : null;

            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                if (bestLevel != null && bestMoveCount >= targetMoves)
                {
                    stopReason = "target";
                    break;
                }
                // Нові розкладки шукаємо, доки оптимум нижче порогу. Після порогу решту часу віддаємо підйому.
                if (hardPass && bestLevel != null && bestMoveCount >= minAcceptableMoves
                    && hasTimeLimit && sw.Elapsed.TotalSeconds >= budget * 0.45f)
                    break;
                // Custom ≥25: верифікований кандидат (навіть нижче 90% цілі) зупиняє пошук на ~60% бюджету.
                if (customHighTarget && bestLevel != null && IsVerifiedSolution(bestSolver)
                    && hasTimeLimit && sw.Elapsed.TotalSeconds >= budget * 0.60f)
                {
                    stopReason = "exploreBudget";
                    break;
                }
                if (!strictMoveTarget && bestLevel != null && bestMoveCount >= minAcceptableMoves)
                {
                    float commitAfter = brutal ? 0.5f : 0.45f;
                    int minAttemptsBeforeAccept = brutal ? 10 : 8;
                    if (sw.Elapsed.TotalSeconds >= budget * commitAfter || attempt >= minAttemptsBeforeAccept)
                        break;
                }

                float pulse = 0.08f + 0.84f * (1f - 1f / (1f + attempt * 0.04f));
                if (ShouldStop(pulse,
                        $"Спроба {attempt + 1} | кращий {((bestMoveCount >= 0) ? bestMoveCount.ToString() : "—")}/{targetMoves} ходів…"))
                {
                    timedOut = hasTimeLimit && sw.Elapsed.TotalSeconds >= budget;
                    cancelled = !timedOut;
                    stopReason = timedOut ? "timeBudget" : "cancel";
                    if (timedOut)
                        timeoutStage = $"спроба {attempt + 1} (збірка розкладки)";
                    break;
                }

                LevelData candidate = ScriptableObject.CreateInstance<LevelData>();
                candidate.levelIndex = workSettings.levelIndex;
                candidate.levelTitle = workSettings.levelTitle;
                candidate.timeLimitSeconds = workSettings.timeLimitSeconds;
                candidate.movesLimit = workSettings.movesLimit;
                candidate.gridWidth = workSettings.gridWidth;
                candidate.gridHeight = workSettings.gridHeight;
                candidate.EnsureGridCapacity();

                GenerationSettings buildSettings = CloneSettings(workSettings);
                // База без льоду/даблів/бар'єрів — їх ставить Commit, інакше збірка часто нерозв'язна.
                buildSettings.allowFrozenPieces = false;
                buildSettings.allowFrozenGates = false;
                buildSettings.allowDoubleBlocks = false;
                buildSettings.allowMovableBarriers = false;
                buildSettings.allowMysteryBlocks = false;
                if (!custom)
                {
                    buildSettings.allowFreeMove = true;
                    buildSettings.allowHorizontalOnly = true;
                    buildSettings.allowVerticalOnly = true;
                    buildSettings.obstacleCount = Mathf.Max(buildSettings.obstacleCount, strictMoveTarget ? 5 : buildSettings.obstacleCount);
                }
                else if (customHighTarget)
                {
                    // Custom keeps the requested movement flags. Temporary Free/H/V scaffolding is not applied.
                }

                BoardArchetype requestedArchetype = workSettings.archetype;
                BoardArchetype retryArchetype = requestedArchetype;
                // Пресети і Custom з ціллю ≥25 крутять щільні архетипи, інакше відкрита арена не дає довгий оптимум.
                if (strictMoveTarget && (!custom || customHighTarget))
                {
                    BoardArchetype[] hardPool =
                    {
                        BoardArchetype.CorridorMaze,
                        BoardArchetype.ChokepointChambers,
                        BoardArchetype.SwitchbackLabyrinth,
                        BoardArchetype.DumbbellVertical,
                        BoardArchetype.TwinChambers
                    };
                    // Explicit diversification strategy: attempt 0 keeps the requested archetype.
                    if (attempt > 0)
                        buildSettings.archetype = hardPool[(attempt - 1) % hardPool.Length];
                    retryArchetype = buildSettings.archetype;
                    if (!customHighTarget)
                        buildSettings.pieceCount = Mathf.Clamp(Mathf.Max(workSettings.pieceCount, 11 + (attempt % 3)), 10, 14);
                    if (!customHighTarget && buildSettings.gridWidth * buildSettings.gridHeight > 120)
                    {
                        buildSettings.gridWidth = Mathf.Min(buildSettings.gridWidth, 9);
                        buildSettings.gridHeight = Mathf.Min(buildSettings.gridHeight, 13);
                    }
                }

                // М'який стартовий scramble: глибокий прохід робимо вже після підтвердженого BFS.
                int initialScramble = strictMoveTarget || customHighTarget
                    ? Mathf.Max(48, effectiveScrambleSteps / 3)
                    : effectiveScrambleSteps;
                bool ok = BuildLevelWithReverseSolver(
                    candidate, buildSettings, shapePool, rng,
                    out Vector2Int[] targetGateOrigins, out List<string> reverseSolutionTrace,
                    scrambleStepsOverride: initialScramble);
                tried++;
                attemptDiagnostics.Append(" | attempt ").Append(attempt + 1)
                    .Append(" userArch=").Append(requestedArchetype)
                    .Append(" buildArch=").Append(buildSettings.archetype)
                    .Append(" retryArch=").Append(retryArchetype)
                    .Append(" grid=").Append(candidate.gridWidth).Append('x').Append(candidate.gridHeight)
                    .Append(" pieces=").Append(buildSettings.pieceCount)
                    .Append(" obstacles=").Append(buildSettings.allowObstacles ? buildSettings.obstacleCount : 0)
                    .Append(" Free=").Append(buildSettings.allowFreeMove)
                    .Append(" H=").Append(buildSettings.allowHorizontalOnly)
                    .Append(" V=").Append(buildSettings.allowVerticalOnly)
                    .Append(" shapes=").Append(shapePool.Count)
                    .Append(" scaffold=none");
                if (!ok)
                {
                    if (LastBuildAbortReason == "TimeBudgetExceeded" || LastBuildAbortReason == "Cancelled")
                    {
                        timedOut = LastBuildAbortReason == "TimeBudgetExceeded";
                        cancelled = !timedOut;
                        stopReason = timedOut ? "timeBudget" : "cancel";
                        timeoutStage = $"збірка спроби {attempt + 1}";
                        UnityEngine.Object.DestroyImmediate(candidate);
                        break;
                    }
                    if (LastReverseWitness != null && !LastReverseWitness.replaySucceeded)
                        rejReverseWitness++;
                    else
                        rejBuild++;
                    UnityEngine.Object.DestroyImmediate(candidate);
                    continue;
                }

                if (candidate.pieces == null || candidate.pieces.Count != buildSettings.pieceCount)
                {
                    rejInvalidGeometry++;
                    UnityEngine.Object.DestroyImmediate(candidate);
                    continue;
                }

                string witnessReason = null;
                int witnessMoves = 0;
                if (LastReverseWitness == null
                    || !ReplayReverseWitness(candidate, LastReverseWitness, out witnessReason, out witnessMoves))
                {
                    rejReverseWitness++;
                    Debug.LogWarning("LegoLevelGenerator: candidate witness rejected — " + (witnessReason ?? (LastReverseWitness != null ? LastReverseWitness.failureReason : "missing witness")));
                    UnityEngine.Object.DestroyImmediate(candidate);
                    continue;
                }
                attemptDiagnostics.Append(" witnessMoves=").Append(witnessMoves);

                if (CountImmediateExits(candidate) > 0)
                {
                    rejImmediate++;
                    UnityEngine.Object.DestroyImmediate(candidate);
                    continue;
                }

                if (ShouldStop(pulse + 0.02f, $"BFS {attempt + 1} | кращий {((bestMoveCount >= 0) ? bestMoveCount.ToString() : "—")}/{targetMoves}…"))
                {
                    timedOut = hasTimeLimit && sw.Elapsed.TotalSeconds >= budget;
                    cancelled = !timedOut;
                    stopReason = timedOut ? "timeBudget" : "cancel";
                    if (timedOut)
                        timeoutStage = $"BFS спроба {attempt + 1}";
                    UnityEngine.Object.DestroyImmediate(candidate);
                    break;
                }

                // Короткий прохід, потім повний ліміт. Без підтвердженого трейсу дошку відкидаємо —
                // раніше «нерозв'язно» підміняли searchFloor і вікно показувало ходи без кроків.
                // Верифіковану коротку дошку лишаємо: її ще можна дотягнути Stretch/HillClimb.
                SolverResult solver;
                if (customHighTarget)
                {
                    solver = SolveHighTargetCandidateBfs(candidate, targetGateOrigins, $"спроба {attempt + 1}");
                }
                else
                {
                    int firstPassStates = Mathf.Min(bfsStates, strictMoveTarget || custom ? 40000 : 25000);
                    solver = SolveWithRetry(candidate, firstPassStates, bfsStates, targetGateOrigins);
                    if (!IsVerifiedSolution(solver) && solver.stopReason == BfsStopReason.LimitReached)
                        solver = SolveLevelBFS(candidate, 150000, targetGateOrigins);
                }
                if (!IsVerifiedSolutionForBoard(candidate, solver, false))
                {
                    rejUnsolved++;
                    CountSolverStop(solver, ref rejVerified, ref rejNoSolution, ref rejLimitReached, ref rejTimeBudget, ref rejCancelled, ref rejInvalidInitial, ref rejOptimalityUnproven);
                    if (solver.stopReason == BfsStopReason.NoSolution)
                        rejSolverWitnessMismatch++;
                    attemptDiagnostics.Append(" bfs=").Append(solver.stopReason).Append(" explored=").Append(solver.exploredStates);
                    ClearParkedSearchForTests();
                    UnityEngine.Object.DestroyImmediate(candidate);
                    continue;
                }
                rejVerified++;
                if (solver.optimalMoves > LastReverseWitness.witnessMoves)
                {
                    rejSolverWitnessMismatch++;
                    attemptDiagnostics.Append(" bfsLongerThanWitness");
                    ClearParkedSearchForTests();
                    UnityEngine.Object.DestroyImmediate(candidate);
                    continue;
                }
                attemptDiagnostics.Append(" bfs=Verified moves=").Append(solver.optimalMoves)
                    .Append(" explored=").Append(solver.exploredStates);

                if (solver.optimalMoves < minAcceptableMoves)
                    verifiedBelowFloor++;

                if (strictMoveTarget || customHighTarget)
                {
                    HardenVerifiedLayout(
                        candidate, workSettings, rng, ref solver, targetGateOrigins,
                        effectiveScrambleSteps, bfsStates, customHighTarget);
                    if (!IsVerifiedSolutionForBoard(candidate, solver, false))
                    {
                        SolverResult hardened = customHighTarget
                            ? SolveHighTargetCandidateBfs(candidate, targetGateOrigins, $"harden спроба {attempt + 1}")
                            : SolveWithRetry(candidate, bfsStates, 150000, targetGateOrigins);
                        if (!IsVerifiedSolutionForBoard(candidate, hardened, false))
                        {
                            rejUnsolved++;
                            CountSolverStop(hardened, ref rejVerified, ref rejNoSolution, ref rejLimitReached, ref rejTimeBudget, ref rejCancelled, ref rejInvalidInitial, ref rejOptimalityUnproven);
                            ClearParkedSearchForTests();
                            UnityEngine.Object.DestroyImmediate(candidate);
                            continue;
                        }
                        solver = hardened;
                    }
                }

                // Складні режими: спершу відсуваємо блоки від воріт свого кольору, потім закриваємо пустоти.
                // Custom ≥25: щільність лише на bestLevel після пошуку, не на кожній спробі.
                if (hardPass && !customHighTarget)
                {
                    float hardDeadline = hasTimeLimit ? budget * 0.25f : float.PositiveInfinity;
                    pushedTotal += PushPiecesAwayFromGates(candidate, rng, ref solver, Mathf.Min(bfsStates, 60000), 2, 4, 14, sw, hardDeadline);
                    if (custom)
                        filledTotal += FillOpenCellsForCustom(candidate, rng, ref solver, bfsStates, minAcceptableMoves, 0.25f, sw, hardDeadline);

                    if (!ReverseWitnessStillValid(candidate))
                    {
                        rejReverseWitness++;
                        UnityEngine.Object.DestroyImmediate(candidate);
                        continue;
                    }

                    if (!IsVerifiedSolution(solver))
                    {
                        SolverResult reverified = SolveWithRetry(candidate, bfsStates, 150000, targetGateOrigins);
                        if (!IsVerifiedSolution(reverified) && reverified.stopReason == BfsStopReason.LimitReached)
                            reverified = SolveLevelBFS(candidate, 150000, targetGateOrigins);
                        if (!IsVerifiedSolutionForBoard(candidate, reverified, false))
                        {
                            rejUnsolved++;
                            CountSolverStop(reverified, ref rejVerified, ref rejNoSolution, ref rejLimitReached, ref rejTimeBudget, ref rejCancelled, ref rejInvalidInitial, ref rejOptimalityUnproven);
                            UnityEngine.Object.DestroyImmediate(candidate);
                            continue;
                        }
                        solver = reverified;
                    }
                }

                // Для високої цілі подовжуємо один раз — найкращу розкладку в кінці циклу.
                if (solver.optimalMoves < targetMoves && !strictMoveTarget)
                {
                    onProgress?.Invoke(pulse + 0.03f, $"Подовження {solver.optimalMoves}→{targetMoves}…");
                    LengthenTowardTargetMoves(
                        candidate, workSettings, rng, ref solver, targetMoves, bfsStates,
                        onProgress, sw, hasTimeLimit, budget);
                }

                bool goodEnoughFast =
                    !strictMoveTarget
                    && bestLevel == null
                    && solver.optimalMoves >= minAcceptableMoves
                    && heavyMechanics;

                // Складні режими не фіналізуємо одразу: кращу дошку ще піднімаємо до цілі.
                if (!hardPass && (solver.optimalMoves >= minAcceptableMoves || goodEnoughFast))
                {
                    onProgress?.Invoke(0.92f, $"Фіналізація ({solver.optimalMoves} ходів)…");
                    GenerationResult hit = CommitAndValidateMoveTarget(
                        candidate, workSettings, rng, targetGateOrigins, solver, sw, hasTimeLimit ? budget : 0f,
                        minAcceptableMoves, targetMoves);
                    if (hit.success)
                        return hit;

                    // Commit зменшив ходи (дабли тощо) — лишаємо best і шукаємо далі.
                    if (hit.levelData != null && IsVerifiedSolution(hit.solverResult)
                        && hit.solverResult.optimalMoves > bestMoveCount)
                    {
                        if (bestLevel != null && bestLevel != hit.levelData)
                            UnityEngine.Object.DestroyImmediate(bestLevel);
                        bestLevel = hit.levelData;
                        bestSolver = hit.solverResult;
                        bestMoveCount = hit.solverResult.optimalMoves;
                    }
                    else if (hit.levelData != null && hit.levelData != bestLevel)
                    {
                        UnityEngine.Object.DestroyImmediate(hit.levelData);
                    }
                    continue;
                }

                if (IsVerifiedSolutionForBoard(candidate, solver, false))
                    verifiedSaved++;

                if (IsVerifiedSolutionForBoard(candidate, solver, false) && solver.optimalMoves > bestMoveCount)
                {
                    if (bestLevel != null) UnityEngine.Object.DestroyImmediate(bestLevel);
                    bestLevel = candidate;
                    bestSolver = solver;
                    bestMoveCount = solver.optimalMoves;
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(candidate);
                }
            }

            if (hasTimeLimit && sw.Elapsed.TotalSeconds >= budget)
            {
                timedOut = true;
                stopReason = "timeBudget";
                if (string.IsNullOrEmpty(timeoutStage))
                    timeoutStage = "між перевірками BFS";
            }

            int climbGain = 0;
            string hardnessReport = "";
            if (hardPass && bestLevel != null && IsVerifiedSolution(bestSolver) && !cancelled)
            {
                LevelData verifiedSnapshot = CloneLevelData(bestLevel);
                SolverResult verifiedSnapshotSolver = bestSolver;
                int verifiedSnapshotMoves = bestMoveCount;

                float elapsedNow = (float)sw.Elapsed.TotalSeconds;
                float remain = hasTimeLimit ? Mathf.Max(0f, budget - elapsedNow) : float.PositiveInfinity;
                float climbDeadline;
                float tidyEnd;
                if (customHighTarget && hasTimeLimit)
                {
                    // Решта бюджету після пошуку: ~70% на Stretch/HillClimb, далі щільність, запас на BFS.
                    climbDeadline = elapsedNow + remain * 0.70f;
                    tidyEnd = elapsedNow + remain * 0.92f;
                }
                else
                {
                    climbDeadline = hasTimeLimit ? budget * 0.82f : float.PositiveInfinity;
                    tidyEnd = hasTimeLimit ? budget * 0.95f : float.PositiveInfinity;
                }

                if (customHighTarget || strictMoveTarget)
                {
                    BatchRefineHighTargetCandidate(
                        bestLevel, workSettings, rng, ref bestSolver, targetMoves, minAcceptableMoves,
                        onProgress, sw, climbDeadline, tidyEnd, hasTimeLimit, budget, refineStats,
                        out int batchPush, out int batchFill, out int batchStretch, out bool batchCancelled);
                    pushedTotal += batchPush;
                    filledTotal += batchFill;
                    climbGain += batchStretch;
                    if (refineStats != null) refineStats.stretchGain += batchStretch;
                    if (batchCancelled) cancelled = true;
                    if (IsVerifiedSolution(bestSolver) && bestSolver.optimalMoves >= verifiedSnapshotMoves)
                        bestMoveCount = bestSolver.optimalMoves;
                    else
                    {
                        UnityEngine.Object.DestroyImmediate(bestLevel);
                        bestLevel = CloneLevelData(verifiedSnapshot);
                        bestSolver = verifiedSnapshotSolver;
                        bestMoveCount = verifiedSnapshotMoves;
                    }
                }
                else
                {
                if (bestMoveCount < targetMoves && (!hasTimeLimit || sw.Elapsed.TotalSeconds < climbDeadline))
                {
                    var stretchTimer = System.Diagnostics.Stopwatch.StartNew();
                    int stretchGain = StretchTowardTarget(
                        bestLevel, workSettings, rng, ref bestSolver, targetMoves, bfsStates,
                        onProgress, sw, climbDeadline, customHighTarget, refineStats);
                    stretchTimer.Stop();
                    if (refineStats != null)
                    {
                        refineStats.stretchGain += stretchGain;
                        refineStats.stretchMs += stretchTimer.ElapsedMilliseconds;
                    }
                    climbGain += stretchGain;
                    if (IsVerifiedSolution(bestSolver))
                        bestMoveCount = bestSolver.optimalMoves;
                    else
                    {
                        UnityEngine.Object.DestroyImmediate(bestLevel);
                        bestLevel = CloneLevelData(verifiedSnapshot);
                        bestSolver = verifiedSnapshotSolver;
                        bestMoveCount = verifiedSnapshotMoves;
                    }
                }

                if (bestMoveCount < targetMoves && sw.Elapsed.TotalSeconds < climbDeadline)
                {
                    var hillTimer = System.Diagnostics.Stopwatch.StartNew();
                    climbGain += HillClimbMoves(
                        bestLevel, workSettings, rng, ref bestSolver, targetMoves, Mathf.Min(bfsStates, 60000),
                        onProgress, sw, climbDeadline, out bool climbCancelled, customHighTarget, refineStats);
                    hillTimer.Stop();
                    if (refineStats != null)
                        refineStats.hillMs += hillTimer.ElapsedMilliseconds;
                    if (IsVerifiedSolution(bestSolver) && bestSolver.optimalMoves >= verifiedSnapshotMoves)
                        bestMoveCount = bestSolver.optimalMoves;
                    else
                    {
                        UnityEngine.Object.DestroyImmediate(bestLevel);
                        bestLevel = CloneLevelData(verifiedSnapshot);
                        bestSolver = verifiedSnapshotSolver;
                        bestMoveCount = verifiedSnapshotMoves;
                    }
                    if (climbCancelled) cancelled = true;
                }

                if (!cancelled && (!hasTimeLimit || sw.Elapsed.TotalSeconds < tidyEnd))
                {
                    int floorMoves = IsVerifiedSolution(bestSolver) ? bestSolver.optimalMoves : verifiedSnapshotMoves;
                    var pushTimer = System.Diagnostics.Stopwatch.StartNew();
                    pushedTotal += PushPiecesAwayFromGates(
                        bestLevel, rng, ref bestSolver, Mathf.Min(bfsStates, 60000), 2, 4, 12, sw, tidyEnd,
                        customHighTarget, refineStats);
                    pushTimer.Stop();
                    var fillTimer = System.Diagnostics.Stopwatch.StartNew();
                    filledTotal += FillOpenCellsForCustom(
                        bestLevel, rng, ref bestSolver, Mathf.Min(bfsStates, 60000), floorMoves, 0.28f, sw, tidyEnd,
                        customHighTarget, refineStats);
                    fillTimer.Stop();
                    if (refineStats != null)
                    {
                        refineStats.pushMs += pushTimer.ElapsedMilliseconds;
                        refineStats.fillMs += fillTimer.ElapsedMilliseconds;
                    }
                    if (IsVerifiedSolution(bestSolver) && bestSolver.optimalMoves >= verifiedSnapshotMoves)
                        bestMoveCount = bestSolver.optimalMoves;
                    else
                    {
                        UnityEngine.Object.DestroyImmediate(bestLevel);
                        bestLevel = CloneLevelData(verifiedSnapshot);
                        bestSolver = verifiedSnapshotSolver;
                        bestMoveCount = verifiedSnapshotMoves;
                    }
                }
                }

                bool budgetLeftForBfs = !hasTimeLimit || sw.Elapsed.TotalSeconds < budget;
                if (budgetLeftForBfs)
                {
                    SolverResult climbed = customHighTarget
                        ? SolveHighTargetCandidateBfs(bestLevel, null, "фінальний підйом")
                        : SolveWithRetry(bestLevel, Mathf.Max(bfsStates, 100000), 150000, null);
                    if (IsVerifiedSolution(climbed) && climbed.optimalMoves >= verifiedSnapshotMoves)
                    {
                        bestSolver = climbed;
                        bestMoveCount = climbed.optimalMoves;
                    }
                    else
                    {
                        if (bestLevel != verifiedSnapshot)
                            UnityEngine.Object.DestroyImmediate(bestLevel);
                        bestLevel = verifiedSnapshot;
                        bestSolver = verifiedSnapshotSolver;
                        bestMoveCount = verifiedSnapshotMoves;
                    }
                }
                else if (!(IsVerifiedSolution(bestSolver) && bestSolver.optimalMoves >= verifiedSnapshotMoves))
                {
                    if (bestLevel != verifiedSnapshot)
                        UnityEngine.Object.DestroyImmediate(bestLevel);
                    bestLevel = verifiedSnapshot;
                    bestSolver = verifiedSnapshotSolver;
                    bestMoveCount = verifiedSnapshotMoves;
                }

                if (bestLevel != null && !ReverseWitnessStillValid(bestLevel))
                {
                    if (bestLevel != verifiedSnapshot)
                        UnityEngine.Object.DestroyImmediate(bestLevel);
                    bestLevel = CloneLevelData(verifiedSnapshot);
                    bestSolver = verifiedSnapshotSolver;
                    bestMoveCount = verifiedSnapshotMoves;
                }

                if (verifiedSnapshot != null && verifiedSnapshot != bestLevel)
                    UnityEngine.Object.DestroyImmediate(verifiedSnapshot);

                if (bestLevel != null)
                    IsReallyHard(bestLevel, bestSolver, targetMoves, out hardnessReport);
            }

            if (!cancelled && hasTimeLimit && sw.Elapsed.TotalSeconds >= budget)
            {
                timedOut = true;
                if (string.IsNullOrEmpty(timeoutStage))
                    timeoutStage = stopReason == "exploreBudget" ? "дотягування після пошуку" : "основний пошук";
                stopReason = "timeBudget";
            }

            LastAttemptDiagnostics = attemptDiagnostics.ToString();
            searchDiagnostics = DescribeRequestedAndEffectiveSettings(settings, workSettings) +
                                $" | спроб {tried}, стоп {stopReason}, BuildFailure {rejBuild}, InvalidGeometry {rejInvalidGeometry}, " +
                                $"ReverseWitnessFailure {rejReverseWitness}, SolverWitnessMismatch {rejSolverWitnessMismatch}, " +
                                $"миттєвий вихід {rejImmediate}, біля воріт {rejNearGate}, " +
                                $"Verified {rejVerified}, NoSolution {rejNoSolution}, StateLimitReached {rejLimitReached}, " +
                                $"TimeBudgetExceeded {rejTimeBudget}, Cancelled {rejCancelled}, InvalidInitialState {rejInvalidInitial}, " +
                                $"PathFoundButOptimalityNotProven {rejOptimalityUnproven}, " +
                                $"VerifiedBelowFloor {verifiedBelowFloor}, VerifiedCandidateSaved {verifiedSaved}, " +
                                $"candidate BFS {candidateBfsFirstPasses}, escalations {candidateBfsEscalations}; " +
                                $"відсунуто блоків {pushedTotal}, перешкод додано {filledTotal}, дотягування +{climbGain} ходів, {sw.Elapsed.TotalSeconds:0} с" +
                                (timedOut ? ", час вичерпано" : "") +
                                (refineStats == null ? "" :
                                    $" | refine BFS {refineStats.bfsChecks}, verified mut {refineStats.verifiedMutations}, " +
                                    $"LimitReached mut {refineStats.limitReachedMutations}, NoSolution mut {refineStats.noSolutionMutations}, " +
                                    $"stretch +{refineStats.stretchGain}, push {pushedTotal}, fill {filledTotal}, " +
                                    $"мс stretch/hill/push/fill {refineStats.stretchMs}/{refineStats.hillMs}/{refineStats.pushMs}/{refineStats.fillMs}, " +
                                    $"batch mut {refineStats.batchMutations}, accepted {refineStats.acceptedBatches}, rollback {refineStats.rolledBackBatches}, " +
                                    $"BFS1 V/N/L {refineStats.firstPassVerified}/{refineStats.firstPassNoSolution}/{refineStats.firstPassLimitReached}, " +
                                    $"BFS2 n/V/N/L {refineStats.escalatedSearches}/{refineStats.escalatedVerified}/{refineStats.escalatedNoSolution}/{refineStats.escalatedLimitReached}, " +
                                    $"struct {refineStats.structuralChanges}, empty {refineStats.emptyPctBefore}%→{refineStats.emptyPctAfter}%, " +
                                    $"near {refineStats.nearBefore}→{refineStats.nearAfter}, ходи {refineStats.movesBefore}→{refineStats.movesAfter}") +
                                (string.IsNullOrEmpty(hardnessReport) ? "" : " | " + hardnessReport);
            searchDiagnostics += LastAttemptDiagnostics;
            Debug.Log($"LegoLevelGenerator: основний пошук — {searchDiagnostics}; кращий {bestMoveCount} ходів.");

            if (timedOut && stopReason == "timeBudget")
            {
                string stageLabel = string.IsNullOrEmpty(timeoutStage) ? "основний пошук" : timeoutStage;
                if (bestLevel != null && IsVerifiedSolution(bestSolver))
                {
                    if (!hardPass)
                    {
                        onProgress?.Invoke(0.85f, $"Час вичерпано — дотискання чернетки ({bestMoveCount}→{targetMoves})…");
                        LengthenTowardTargetMoves(
                            bestLevel, workSettings, rng, ref bestSolver, targetMoves, bfsStates,
                            onProgress, sw, hasTimeLimit, budget);
                    }

                    onProgress?.Invoke(0.92f, $"Час вичерпано — фіналізація чернетки ({bestSolver.optimalMoves} ходів)…");
                    GenerationResult committed = CommitAndValidateMoveTarget(
                        bestLevel, workSettings, rng, null, bestSolver, sw, hasTimeLimit ? budget : 0f,
                        minAcceptableMoves, targetMoves);
                    string hardnessNote = "";
                    if (hardPass)
                    {
                        bool hardOk = IsReallyHard(committed.levelData, committed.solverResult, targetMoves, out string afterCommit);
                        searchDiagnostics += " | після фіналу: " + afterCommit;
                        if (!hardOk)
                            hardnessNote = "Рівень не пройшов перевірку: " + afterCommit + ". ";
                    }

                    bool stillVerified = committed.levelData != null && IsVerifiedSolutionForBoard(committed.levelData, committed.solverResult, false);
                    committed.success = false;
                    if (stillVerified)
                    {
                        committed.isDraft = true;
                        committed.errorMessage =
                            hardnessNote +
                            $"Час генерації вичерпано ({budget:0} с) на етапі {stageLabel}. Підтверджена чернетка: {committed.solverResult.optimalMoves} ходів (ціль {targetMoves}). Збережи явно, якщо треба.";
                    }
                    else
                    {
                        committed.isDraft = false;
                        if (committed.levelData != null)
                        {
                            UnityEngine.Object.DestroyImmediate(committed.levelData);
                            committed.levelData = null;
                        }
                        committed.errorMessage =
                            $"Час генерації вичерпано ({budget:0} с) на етапі {stageLabel}. Кандидат не витримав повторну BFS після фіналізації — згенеруй ще раз або збільш бюджет.";
                        Debug.LogWarning("LegoLevelGenerator: " + committed.errorMessage);
                    }
                    return committed;
                }

                if (bestLevel != null)
                    UnityEngine.Object.DestroyImmediate(bestLevel);
                result.success = false;
                result.isDraft = false;
                result.errorMessage =
                    $"Час генерації вичерпано ({budget:0} с) на етапі {stageLabel}. Підтвердженого кандидата немає " +
                    $"(спроб {tried}, StateLimitReached {rejLimitReached}, NoSolution {rejNoSolution}, TimeBudgetExceeded {rejTimeBudget}, Cancelled {rejCancelled}, ReverseWitnessFailure {rejReverseWitness}, SolverWitnessMismatch {rejSolverWitnessMismatch}, BuildFailure {rejBuild}, VerifiedBelowFloor {verifiedBelowFloor}). " +
                    "Збільште бюджет часу або зменште ціль.";
                Debug.LogWarning($"LegoLevelGenerator: {result.errorMessage} | {searchDiagnostics}");
                return result;
            }

            // Пресети ще підтискають ходи. Власна складність лишає живі форми і механіки з вікна.
            if (bestLevel != null)
            {
                if (!hardPass)
                {
                    onProgress?.Invoke(0.85f, $"Дотискання кращого ({bestMoveCount}→{targetMoves})…");
                    LengthenTowardTargetMoves(
                        bestLevel, workSettings, rng, ref bestSolver, targetMoves, bfsStates,
                        onProgress, sw, hasTimeLimit, budget);
                }

                onProgress?.Invoke(0.92f, $"Фіналізація ({bestSolver.optimalMoves} ходів)…");
                GenerationResult committed = CommitAndValidateMoveTarget(
                    bestLevel, workSettings, rng, null, bestSolver, sw, hasTimeLimit ? budget : 0f,
                    minAcceptableMoves, targetMoves);
                if (hardPass)
                {
                    bool hardOk = IsReallyHard(committed.levelData, committed.solverResult, targetMoves, out string afterCommit);
                    searchDiagnostics += " | після фіналу: " + afterCommit;
                    committed.success = hardOk;
                    if (!hardOk)
                    {
                        committed.isDraft = committed.levelData != null && IsVerifiedSolutionForBoard(committed.levelData, committed.solverResult, false);
                        committed.errorMessage = "Рівень не пройшов перевірку: " + afterCommit + ". Збереження доступне як чернетка.";
                        Debug.LogWarning("LegoLevelGenerator: " + committed.errorMessage);
                    }
                }
                else if (!committed.success && committed.levelData != null && IsVerifiedSolutionForBoard(committed.levelData, committed.solverResult, false))
                {
                    committed.isDraft = true;
                }
                return committed;
            }

            if (cancelled && bestLevel == null)
            {
                result.success = false;
                result.errorMessage = "Генерацію скасовано.";
                return result;
            }

            if (bestLevel == null)
            {
                onProgress?.Invoke(0.9f, customHighTarget
                    ? "Основний пошук порожній — збираю запасну чернетку…"
                    : "Запасна дошка, далі дотягування до цілі…");
                SolverResult fallbackSolver = default;
                float fallbackBudget = hasTimeLimit ? Mathf.Max(5f, budget - (float)sw.Elapsed.TotalSeconds) : 0f;
                LevelData fallback = GenerateSafeFallbackLevel(
                    workSettings, shapePool, rng, out fallbackSolver, onProgress,
                    fallbackBudget, sw);
                if (fallback != null && IsVerifiedSolution(fallbackSolver))
                {
                    bestLevel = fallback;
                    bestSolver = fallbackSolver;
                    bestMoveCount = fallbackSolver.optimalMoves;
                    result.usedFallback = true;
                    float climbDeadline = hasTimeLimit ? budget : float.PositiveInfinity;
                    if (bestMoveCount < targetMoves)
                    {
                        LevelData fallbackSnapshot = CloneLevelData(bestLevel);
                        SolverResult fallbackSnapshotSolver = bestSolver;
                        int fallbackSnapshotMoves = bestMoveCount;
                        climbGain += StretchTowardTarget(
                            bestLevel, workSettings, rng, ref bestSolver, targetMoves, bfsStates,
                            onProgress, sw, climbDeadline, customHighTarget, refineStats);
                        SolverResult fallbackVerified = SolveWithRetry(bestLevel, bfsStates, 150000, null);
                        if (IsVerifiedSolution(fallbackVerified) && fallbackVerified.optimalMoves >= fallbackSnapshotMoves)
                        {
                            bestSolver = fallbackVerified;
                            bestMoveCount = fallbackVerified.optimalMoves;
                            UnityEngine.Object.DestroyImmediate(fallbackSnapshot);
                        }
                        else
                        {
                            UnityEngine.Object.DestroyImmediate(bestLevel);
                            bestLevel = fallbackSnapshot;
                            bestSolver = fallbackSnapshotSolver;
                            bestMoveCount = fallbackSnapshotMoves;
                        }
                    }
                    IsReallyHard(bestLevel, bestSolver, targetMoves, out hardnessReport);
                    searchDiagnostics += " | запасна дошка + дотягування " + climbGain +
                                         (string.IsNullOrEmpty(hardnessReport) ? "" : " | " + hardnessReport);
                }
            }

            if (bestLevel != null)
            {
                onProgress?.Invoke(0.92f, $"Фіналізація ({bestSolver.optimalMoves} ходів)…");
                GenerationResult committed = CommitAndValidateMoveTarget(
                    bestLevel, workSettings, rng, null, bestSolver, sw, hasTimeLimit ? budget : 0f,
                    hardPass ? Mathf.Max(2, Mathf.RoundToInt(targetMoves * 0.9f)) : minAcceptableMoves,
                    targetMoves);
                committed.usedFallback = result.usedFallback;
                if (hardPass)
                {
                    bool hardOk = IsReallyHard(committed.levelData, committed.solverResult, targetMoves, out string afterCommit);
                    searchDiagnostics += " | після фіналу: " + afterCommit;
                    committed.success = hardOk;
                    if (!hardOk)
                    {
                        committed.errorMessage = "Рівень не пройшов перевірку: " + afterCommit + ". Збереження доступне.";
                        Debug.LogWarning("LegoLevelGenerator: " + committed.errorMessage);
                    }
                }
                if (customHighTarget && committed.usedFallback)
                {
                    committed.success = false;
                    committed.isDraft = committed.levelData != null && IsVerifiedSolutionForBoard(committed.levelData, committed.solverResult, false);
                    committed.errorMessage =
                        "Основний пошук не зібрав ціль. Запасна дошка доступна лише як чернетка — збережи її явно, якщо треба.";
                }
                else if (!committed.success && committed.levelData != null && IsVerifiedSolutionForBoard(committed.levelData, committed.solverResult, false))
                {
                    committed.isDraft = true;
                }
                return committed;
            }

            if (cancelled)
            {
                result.success = false;
                result.errorMessage = "Генерацію скасовано.";
                return result;
            }

            if (ShouldStop(0.94f, "Fallback: спрощений розв'язуваний рівень…"))
            {
                result.success = false;
                result.errorMessage = (hasTimeLimit && sw.Elapsed.TotalSeconds >= budget)
                    ? $"Час генерації вичерпано ({budget:0} с)."
                    : "Генерацію скасовано.";
                return result;
            }

            // Гарантований розв'язуваний Fallback із збереженням характеру складності
            result.levelData = GenerateSafeFallbackLevel(
                workSettings, shapePool, rng, out result.solverResult, onProgress,
                hasTimeLimit ? Mathf.Max(5f, budget - (float)sw.Elapsed.TotalSeconds) : 0f, sw);
            result.usedFallback = result.levelData != null;
            result.success = result.levelData != null && IsVerifiedSolutionForBoard(result.levelData, result.solverResult, false);
            if (customHighTarget && result.usedFallback)
            {
                result.success = false;
                result.isDraft = IsVerifiedSolutionForBoard(result.levelData, result.solverResult, false);
                result.errorMessage =
                    "Основний пошук не зібрав ціль. Запасна дошка доступна лише як чернетка — збережи її явно, якщо треба.";
            }
            else if (result.success && hardPass && result.solverResult.optimalMoves < minAcceptableMoves)
            {
                result.success = false;
                result.isDraft = true;
                result.errorMessage =
                    $"Ціль була {targetMoves} ходів, запасна дошка має {result.solverResult.optimalMoves}. Збереження доступне як чернетка.";
            }
            if (result.success)
                Debug.LogWarning("LegoLevelGenerator: основний пошук нічого не дав — рівень зібрано запасним (простішим) шляхом.");
            else if (result.levelData != null && string.IsNullOrEmpty(result.errorMessage))
                result.errorMessage = "Запасна дошка зібрана, але BFS не підтвердив розв'язок. Збереження доступне як чернетка.";
            if (!result.success && string.IsNullOrEmpty(result.errorMessage))
            {
                result.errorMessage = (hasTimeLimit && sw.Elapsed.TotalSeconds >= budget)
                    ? $"Час генерації вичерпано ({budget:0} с)."
                    : "Не вдалося згенерувати розв'язуваний рівень. Спробуйте збільшити розміри сітки або зменшити кількість деталей.";
            }
            return result;
        }

        private static bool IsSilhouetteArchetype(BoardArchetype archetype)
        {
            return archetype == BoardArchetype.DumbbellVertical
                || archetype == BoardArchetype.DumbbellHorizontal
                || archetype == BoardArchetype.TwinChambers
                || archetype == BoardArchetype.WideGallery;
        }

        /// <summary>
        /// Під високу ціль ходів: щільніше поле, більше льоду, без жалості до гравця.
        /// </summary>
        private static int candidateBfsFirstPasses;
        private static int candidateBfsEscalations;

        /// <summary>
        /// Custom ≥25 keeps the user's optional mechanics and piece count.
        /// Structural changes stay incremental and are reported as effective settings.
        /// </summary>
        private static void ApplyCustomHighTargetHardening(GenerationSettings s, int targetMoves)
        {
            if (s == null) return;

            // Counts stay as requested. The only clamps are placement limits:
            // frozen/double/mystery cannot exceed pieceCount; barriers cannot exceed 6.
            if (s.allowFrozenPieces)
                s.frozenPieceCount = Mathf.Clamp(s.frozenPieceCount, 0, Mathf.Max(0, s.pieceCount));
            if (s.allowFrozenGates)
                s.frozenGateCount = Mathf.Max(0, s.frozenGateCount);
            if (s.allowDoubleBlocks)
                s.doubleBlockCount = Mathf.Clamp(s.doubleBlockCount, 0, Mathf.Max(0, s.pieceCount));
            if (s.allowMovableBarriers)
                s.movableBarrierCount = Mathf.Clamp(s.movableBarrierCount, 0, 6);
            if (s.allowMysteryBlocks)
                s.mysteryBlockCount = Mathf.Clamp(s.mysteryBlockCount, 0, Mathf.Max(0, s.pieceCount));

            if (!s.allowFrozenPieces) { s.frozenPieceCount = 0; s.maxFreezeCount = 0; }
            if (!s.allowFrozenGates) { s.frozenGateCount = 0; s.maxGateFreezeCount = 0; }
            if (!s.allowDoubleBlocks) s.doubleBlockCount = 0;
            if (!s.allowMovableBarriers) s.movableBarrierCount = 0;
            if (!s.allowMysteryBlocks) s.mysteryBlockCount = 0;

            s.scrambleSteps = Mathf.Max(s.scrambleSteps, targetMoves >= 60 ? 220 : 160);
        }

        public static GenerationSettings GetEffectiveGenerationSettings(GenerationSettings settings)
        {
            if (settings == null) return null;
            ComputeDifficultyCompensation(settings, out int targetMoves, out _, out _);
            bool custom = settings.difficultyTier == DifficultyTier.Custom;
            bool nightmare = settings.difficultyTier == DifficultyTier.Nightmare;
            bool brutal = settings.brutalFeel || nightmare;
            bool strictMoveTarget = nightmare || brutal || targetMoves >= 25;
            bool customHighTarget = custom && targetMoves >= 25;
            GenerationSettings work = CloneSettings(settings);
            if (customHighTarget)
                ApplyCustomHighTargetHardening(work, targetMoves);
            else if (strictMoveTarget)
                ApplyMercilessHardening(work, targetMoves);
            return work;
        }

        public static string DescribeRequestedAndEffectiveSettings(GenerationSettings requested, GenerationSettings effective)
        {
            if (requested == null) return "";
            if (effective == null) effective = GetEffectiveGenerationSettings(requested);
            return "UI: " + FormatSettingsBrief(requested) + " | effective: " + FormatSettingsBrief(effective);
        }

        private static string FormatSettingsBrief(GenerationSettings s)
        {
            if (s == null) return "none";
            return $"pieces {s.pieceCount}, grid {s.gridWidth}x{s.gridHeight}, obstacles {(s.allowObstacles ? s.obstacleCount : 0)}, " +
                   $"Free {(s.allowFreeMove ? "on" : "off")}, ice {(s.allowFrozenPieces ? s.frozenPieceCount : 0)}, " +
                   $"iceGates {(s.allowFrozenGates ? s.frozenGateCount : 0)}, doubles {(s.allowDoubleBlocks ? s.doubleBlockCount : 0)}, " +
                   $"barriers {(s.allowMovableBarriers ? s.movableBarrierCount : 0)}, mystery {(s.allowMysteryBlocks ? s.mysteryBlockCount : 0)}, " +
                   $"scramble {s.scrambleSteps}";
        }

        private static void ApplyMercilessHardening(GenerationSettings s, int targetMoves)
        {
            if (s == null) return;

            s.brutalFeel = true;
            s.allowFreeMove = false;
            s.allowHorizontalOnly = true;
            s.allowVerticalOnly = true;
            s.allowObstacles = true;
            s.obstacleCount = Mathf.Max(s.obstacleCount, targetMoves >= 60 ? 7 : 5);
            s.pieceCount = Mathf.Clamp(Mathf.Max(s.pieceCount, targetMoves >= 60 ? 12 : 11), 8, 14);
            s.useShape1x1 = false;

            s.allowFrozenPieces = true;
            s.frozenPieceCount = Mathf.Max(s.frozenPieceCount, Mathf.Max(3, s.pieceCount - 2));
            s.maxFreezeCount = Mathf.Max(s.maxFreezeCount, targetMoves >= 60 ? 5 : 4);

            s.allowFrozenGates = true;
            s.frozenGateCount = Mathf.Max(s.frozenGateCount, 2);
            s.maxGateFreezeCount = Mathf.Max(s.maxGateFreezeCount, 3);

            s.allowDoubleBlocks = true;
            s.doubleBlockCount = Mathf.Max(s.doubleBlockCount, 2);
            s.allowMovableBarriers = true;
            s.movableBarrierCount = Mathf.Max(s.movableBarrierCount, 2);
            s.allowMysteryBlocks = true;
            s.mysteryBlockCount = Mathf.Max(s.mysteryBlockCount, targetMoves >= 60 ? 2 : 1);
            s.allowUniversalGates = false;

            s.scrambleSteps = Mathf.Max(s.scrambleSteps, targetMoves >= 60 ? 500 : 300);

            // Тісніша сітка = довші об'їзди.
            if (s.gridWidth > 9) s.gridWidth = 9;
            if (s.gridHeight > 13) s.gridHeight = 13;
            if (s.gridHeight < s.gridWidth + 2) s.gridHeight = s.gridWidth + 3;
        }

        private static GenerationSettings CloneSettings(GenerationSettings s)
        {
            return new GenerationSettings
            {
                levelIndex = s.levelIndex,
                levelTitle = s.levelTitle,
                timeLimitSeconds = s.timeLimitSeconds,
                movesLimit = s.movesLimit,
                difficultyTier = s.difficultyTier,
                gridWidth = s.gridWidth,
                gridHeight = s.gridHeight,
                archetype = s.archetype,
                pieceCount = s.pieceCount,
                allowFreeMove = s.allowFreeMove,
                allowHorizontalOnly = s.allowHorizontalOnly,
                allowVerticalOnly = s.allowVerticalOnly,
                allowObstacles = s.allowObstacles,
                obstacleCount = s.obstacleCount,
                allowFrozenPieces = s.allowFrozenPieces,
                frozenPieceCount = s.frozenPieceCount,
                maxFreezeCount = s.maxFreezeCount,
                allowFrozenGates = s.allowFrozenGates,
                frozenGateCount = s.frozenGateCount,
                maxGateFreezeCount = s.maxGateFreezeCount,
                allowDoubleBlocks = s.allowDoubleBlocks,
                doubleBlockCount = s.doubleBlockCount,
                allowMovableBarriers = s.allowMovableBarriers,
                movableBarrierCount = s.movableBarrierCount,
                allowMysteryBlocks = s.allowMysteryBlocks,
                mysteryBlockCount = s.mysteryBlockCount,
                allowUniversalGates = s.allowUniversalGates,
                useShape1x1 = s.useShape1x1,
                useShape1x2 = s.useShape1x2,
                useShape1x3 = s.useShape1x3,
                useShape2x2 = s.useShape2x2,
                useShapeL = s.useShapeL,
                useShapeL2x2 = s.useShapeL2x2,
                useShapeT3x2 = s.useShapeT3x2,
                useShapeCross3x3 = s.useShapeCross3x3,
                allowedColors = s.allowedColors != null ? new List<BlockColorType>(s.allowedColors) : null,
                targetMinMoves = s.targetMinMoves,
                scrambleSteps = s.scrambleSteps,
                randomSeed = s.randomSeed,
                brutalFeel = s.brutalFeel
            };
        }

        private static LevelData CloneLevelData(LevelData src)
        {
            if (src == null) return null;
            var dst = ScriptableObject.CreateInstance<LevelData>();
            dst.levelIndex = src.levelIndex;
            dst.levelTitle = src.levelTitle;
            dst.timeLimitSeconds = src.timeLimitSeconds;
            dst.movesLimit = src.movesLimit;
            dst.gridWidth = src.gridWidth;
            dst.gridHeight = src.gridHeight;
            dst.cells = src.cells != null ? new List<CellData>(src.cells) : new List<CellData>();
            dst.pieces = new List<LegoPieceData>();
            if (src.pieces != null)
            {
                for (int i = 0; i < src.pieces.Count; i++)
                    dst.pieces.Add(ClonePieceData(src.pieces[i]));
            }
            dst.EnsureGridCapacity();
            return dst;
        }

        private static LegoPieceData ClonePieceData(LegoPieceData src)
        {
            if (src == null) return null;
            return new LegoPieceData
            {
                pieceId = src.pieceId,
                shape = src.shape,
                originPosition = src.originPosition,
                rotationSteps = src.rotationSteps,
                flipHorizontal = src.flipHorizontal,
                colorType = src.colorType,
                customColor = src.customColor,
                moveRestriction = src.moveRestriction,
                isRequiredForWin = src.isRequiredForWin,
                freezeCount = src.freezeCount,
                isDoubleBlock = src.isDoubleBlock,
                innerColorType = src.innerColorType,
                innerCustomColor = src.innerCustomColor,
                isMovableBarrier = src.isMovableBarrier,
                isMysteryBlock = src.isMysteryBlock
            };
        }

        /// <summary>
        /// Після валідної розкладки: глибший scramble і поступове Free→слайдери,
        /// лише якщо BFS лишається підтвердженим.
        /// </summary>
        private static void HardenVerifiedLayout(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            ref SolverResult solver,
            Vector2Int[] targetGateOrigins,
            int deepScrambleSteps,
            int bfsStates,
            bool customHighTarget = false)
        {
            if (level?.pieces == null || !IsVerifiedSolution(solver)) return;

            if (deepScrambleSteps > 0)
            {
                var origins = new Vector2Int[level.pieces.Count];
                for (int i = 0; i < level.pieces.Count; i++)
                    origins[i] = level.pieces[i] != null ? level.pieces[i].originPosition : Vector2Int.zero;

                int extra = Mathf.Max(24, deepScrambleSteps / 2);
                var hardenTrace = new List<GeneratorStepTrace>();
                if (ExecuteDeepReverseScramble(level, extra, rng, targetGateOrigins, hardenTrace)
                    && CountImmediateExits(level) == 0)
                {
                    SolverResult deeper;
                    if (customHighTarget)
                    {
                        deeper = SolveHighTargetCandidateBfs(level, targetGateOrigins, "harden scramble");
                    }
                    else
                    {
                        deeper = SolveWithRetry(level, Mathf.Min(bfsStates, 40000), bfsStates, targetGateOrigins);
                        if (!IsVerifiedSolution(deeper) && deeper.stopReason == BfsStopReason.LimitReached)
                            deeper = SolveLevelBFS(level, 150000, targetGateOrigins);
                    }
                    bool witnessOk = LastReverseWitness == null;
                    if (IsVerifiedSolution(deeper) && LastReverseWitness != null)
                    {
                        int previousOps = LastReverseWitness.operations.Count;
                        AppendTraceToWitness(LastReverseWitness, level, hardenTrace);
                        witnessOk = ReplayReverseWitness(level, LastReverseWitness, out _, out _);
                        if (!witnessOk)
                            LastReverseWitness.operations.RemoveRange(previousOps, LastReverseWitness.operations.Count - previousOps);
                    }
                    if (IsVerifiedSolution(deeper) && witnessOk)
                        solver = deeper;
                    else
                    {
                        for (int i = 0; i < level.pieces.Count; i++)
                        {
                            if (level.pieces[i] != null)
                                level.pieces[i].originPosition = origins[i];
                        }
                    }
                }
                else
                {
                    for (int i = 0; i < level.pieces.Count; i++)
                    {
                        if (level.pieces[i] != null)
                            level.pieces[i].originPosition = origins[i];
                    }
                }
            }

            if (settings == null || (!settings.allowHorizontalOnly && !settings.allowVerticalOnly))
                return;

            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (activeSolveWatch != null && activeSolveWatch.Elapsed.TotalSeconds >= activeSolveDeadline)
                    break;
                if (activeSolveCancelled)
                    break;
                var piece = level.pieces[i];
                if (piece == null || piece.isMovableBarrier || piece.moveRestriction != MoveRestriction.Free)
                    continue;

                MoveRestriction next = (settings.allowHorizontalOnly && (!settings.allowVerticalOnly || i % 2 == 0))
                    ? MoveRestriction.HorizontalOnly
                    : MoveRestriction.VerticalOnly;
                if (!settings.allowHorizontalOnly) next = MoveRestriction.VerticalOnly;
                if (!settings.allowVerticalOnly) next = MoveRestriction.HorizontalOnly;

                MoveRestriction previous = piece.moveRestriction;
                piece.moveRestriction = next;
                SolverResult slid;
                if (customHighTarget)
                {
                    slid = SolveHighTargetCandidateBfs(level, targetGateOrigins, "harden slider");
                }
                else
                {
                    slid = SolveWithRetry(level, Mathf.Min(bfsStates, 40000), bfsStates, targetGateOrigins);
                    if (!IsVerifiedSolution(slid) && slid.stopReason == BfsStopReason.LimitReached)
                        slid = SolveLevelBFS(level, 150000, targetGateOrigins);
                }
                bool witnessOk = LastReverseWitness == null
                    || ReplayReverseWitness(level, LastReverseWitness, out _, out _);
                if (IsVerifiedSolution(slid) && witnessOk)
                    solver = slid;
                else
                    piece.moveRestriction = previous;
            }
        }

        /// <summary>
        /// Після розв'язуваної бази: Free→слайдери, потім лід (якщо ще розв'язно).
        /// </summary>
        private static GenerationResult CommitAndValidateMoveTarget(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            Vector2Int[] targetGateOrigins,
            SolverResult solver,
            System.Diagnostics.Stopwatch sw,
            float timeBudgetSeconds,
            int minAcceptableMoves,
            int targetMoves)
        {
            LevelData snapshot = CloneLevelData(level);
            SolverResult snapshotSolver = solver;

            GenerationResult committed = CommitLevelWithOptionalDoubles(
                level, settings, rng, targetGateOrigins, solver, sw, timeBudgetSeconds);

            if (committed.levelData != null)
            {
                int commitCap = targetMoves >= 25 ? HighTargetCustomBfsStates : 120000;
                SolverResult verified = commitCap >= HighTargetCustomBfsStates
                    ? SolveHighTargetCandidateBfs(committed.levelData, targetGateOrigins, "фінальний commit")
                    : SolveLevelBFS(committed.levelData, commitCap, targetGateOrigins);
                bool accepted = TryAcceptFreshBoardVerification(
                    committed.levelData, verified, committed.solverResult, out SolverResult bound, out bool freshSuccess);
                if (freshSuccess)
                {
                    committed.solverResult = bound;
                }
                else
                {
                    RestoreLevelData(committed.levelData, snapshot);
                    committed.success = false;
                    if (IsVerifiedSolutionForBoard(committed.levelData, snapshotSolver, false))
                    {
                        committed.solverResult = snapshotSolver;
                        committed.isDraft = true;
                        committed.errorMessage = verified.stopReason == BfsStopReason.TimeBudgetExceeded
                            ? "Час вичерпано під час фінальної перевірки. Попередню підтверджену дошку збережено як чернетку."
                            : "BFS не підтвердив розв'язок після фіналізації. Попередню підтверджену дошку збережено як чернетку.";
                    }
                    else
                    {
                        committed.solverResult = default;
                        committed.isDraft = false;
                        committed.errorMessage = "BFS не підтвердив розв'язок після фіналізації. Збереження доступне лише як чернетка.";
                    }
                    return committed;
                }
            }

            int got = committed.solverResult.optimalMoves;
            if (!IsVerifiedSolutionForBoard(committed.levelData, committed.solverResult, false))
            {
                committed.success = false;
                committed.isDraft = false;
                committed.errorMessage = "Фінальний SolverResult не прив'язаний до поточної дошки.";
                return committed;
            }
            if (got < minAcceptableMoves)
            {
                committed.success = false;
                committed.isDraft = true;
                committed.errorMessage =
                    $"Ціль була {targetMoves} ходів, найкраща жива дошка має {got}. Збереження доступне.";
                Debug.LogWarning($"LegoLevelGenerator: {committed.errorMessage}");
            }
            else
            {
                committed.success = true;
                Debug.Log($"LegoLevelGenerator: ціль ходів OK — {got} (мін. {minAcceptableMoves}, слайдер {targetMoves}).");
            }

            return committed;
        }

        private static void RestoreLevelData(LevelData dst, LevelData src)
        {
            if (dst == null || src == null) return;
            dst.gridWidth = src.gridWidth;
            dst.gridHeight = src.gridHeight;
            dst.cells = src.cells != null ? new List<CellData>(src.cells) : new List<CellData>();
            dst.EnsureGridCapacity();
            dst.pieces = new List<LegoPieceData>();
            if (src.pieces == null) return;
            for (int i = 0; i < src.pieces.Count; i++)
                dst.pieces.Add(ClonePieceData(src.pieces[i]));
        }


        /// <summary>
        /// Подовжує оптимальний шлях кількома BFS, а не сотнею scramble-раундів.
        /// Лід-сходинка змушує виходити по черзі: заморожені блоки стоять як стіни.
        /// </summary>
        private static void LengthenTowardTargetMoves(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            ref SolverResult solver,
            int targetMoves,
            int bfsStates,
            GenerationProgress onProgress,
            System.Diagnostics.Stopwatch sw,
            bool hasTimeLimit,
            float budget)
        {
            if (level?.pieces == null || solver.optimalMoves >= targetMoves)
                return;

            bool TimeUp() => hasTimeLimit && sw != null && sw.Elapsed.TotalSeconds >= budget;

            onProgress?.Invoke(0.4f, $"Лід-сходинка {solver.optimalMoves}→{targetMoves}…");
            TryNuclearFreezeLadder(level, settings, rng, ref solver, targetMoves, bfsStates);
            if (solver.optimalMoves >= targetMoves || TimeUp()) return;

            TryLockAxesToLengthen(level, ref solver, targetMoves, bfsStates);
            if (solver.optimalMoves >= targetMoves || TimeUp()) return;

            // Стіни лише якщо ще далеко від цілі — кожна перевірка це один BFS.
            if (solver.optimalMoves < targetMoves - 4)
            {
                onProgress?.Invoke(0.55f, $"Щільність {solver.optimalMoves}/{targetMoves}…");
                DensifyHellLayout(level, rng, ref solver, Mathf.Min(bfsStates, 30000), maxAdd: 8);
            }
        }

        /// <summary>
        /// По черзі пробує H/V-обмеження. Лишає те, що лишається розв'язним і довшим.
        /// </summary>
        private static void TryLockAxesToLengthen(
            LevelData level,
            ref SolverResult solver,
            int targetMoves,
            int bfsStates)
        {
            if (level?.pieces == null) return;

            int probes = 0;
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (solver.optimalMoves >= targetMoves || probes >= 8)
                    return;

                var piece = level.pieces[i];
                if (piece == null || piece.isMovableBarrier)
                    continue;
                if (piece.moveRestriction != MoveRestriction.Free)
                    continue;

                MoveRestriction original = piece.moveRestriction;
                MoveRestriction best = original;
                int bestMoves = solver.optimalMoves;
                SolverResult bestSol = solver;

                MoveRestriction[] tries =
                {
                    MoveRestriction.HorizontalOnly,
                    MoveRestriction.VerticalOnly
                };
                for (int t = 0; t < tries.Length; t++)
                {
                    piece.moveRestriction = tries[t];
                    probes++;
                    SolverResult test = SolveLevelBFS(level, bfsStates, null);
                    if (test.isSolvable && test.optimalMoves > bestMoves)
                    {
                        bestMoves = test.optimalMoves;
                        best = tries[t];
                        bestSol = test;
                    }
                }

                piece.moveRestriction = best;
                if (bestMoves > solver.optimalMoves)
                {
                    solver = bestSol;
                    Debug.Log($"LegoLevelGenerator: вісь {piece.pieceId} {best} → {bestMoves} ходів.");
                }
            }
        }

        /// <summary>
        /// Ставить ❄=1..N майже на всі блоки (лишає 1–2 розморожені), якщо BFS лишається розв'язним і довшим.
        /// </summary>
        private static void TryNuclearFreezeLadder(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            ref SolverResult solver,
            int targetMoves,
            int bfsStates)
        {
            if (level?.pieces == null) return;

            var idxs = new List<int>();
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null && !level.pieces[i].isMovableBarrier)
                    idxs.Add(i);
            }
            if (idxs.Count <= 2) return;
            if (rng != null) ShuffleList(idxs, rng);

            var saved = new int[level.pieces.Count];
            for (int i = 0; i < level.pieces.Count; i++)
                saved[i] = level.pieces[i] != null ? level.pieces[i].freezeCount : 0;

            // Повна черга: кожен наступний блок стоїть, доки не вийде попередній.
            // Бінарний пошук глибини — один розклад, кілька BFS, без відкату всього льоду.
            int hi = idxs.Count - 2;
            int lo = 1;
            int bestMoves = solver.optimalMoves;
            SolverResult bestSol = solver;
            int[] bestFreeze = (int[])saved.Clone();

            while (lo <= hi)
            {
                int depth = (lo + hi) / 2;
                for (int k = 0; k < idxs.Count; k++)
                {
                    var p = level.pieces[idxs[k]];
                    p.freezeCount = (k < 2) ? 0 : Mathf.Min(depth, k - 1);
                }

                SolverResult test = SolveLevelBFS(level, bfsStates, null);
                if (test.isSolvable && test.optimalMoves >= bestMoves)
                {
                    bestMoves = test.optimalMoves;
                    bestSol = test;
                    for (int i = 0; i < level.pieces.Count; i++)
                        bestFreeze[i] = level.pieces[i] != null ? level.pieces[i].freezeCount : 0;
                    if (bestMoves >= targetMoves)
                        break;
                    lo = depth + 1;
                }
                else
                {
                    hi = depth - 1;
                }
            }

            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null)
                    level.pieces[i].freezeCount = bestFreeze[i];
            }

            if (bestMoves > solver.optimalMoves)
            {
                solver = bestSol;
                Debug.Log($"LegoLevelGenerator: nuclear-freeze → {solver.optimalMoves} ходів (ціль {targetMoves}).");
            }
        }

        /// <summary>
        /// Ставить ❄ на блоки жадібно: лишає freezeCount, який МАКСИМАЛЬНО збільшує optimalMoves.
        /// </summary>
        private static void TryLengthenWithFreezeLadder(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            ref SolverResult solver,
            int targetMoves,
            int bfsStates)
        {
            if (level?.pieces == null) return;

            int maxFc = settings != null ? Mathf.Clamp(settings.maxFreezeCount > 0 ? settings.maxFreezeCount : 3, 1, 6) : 3;
            var order = new List<int>();
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null && !level.pieces[i].isMovableBarrier)
                    order.Add(i);
            }
            if (rng != null) ShuffleList(order, rng);

            for (int o = 0; o < order.Count; o++)
            {
                if (solver.optimalMoves >= targetMoves) return;

                int idx = order[o];
                var piece = level.pieces[idx];
                int original = piece.freezeCount;
                int bestFc = original;
                int bestMoves = solver.optimalMoves;
                SolverResult bestSol = solver;

                for (int fc = 1; fc <= maxFc; fc++)
                {
                    piece.freezeCount = fc;
                    SolverResult test = SolveLevelBFS(level, bfsStates, null);
                    if (test.isSolvable && test.optimalMoves > bestMoves)
                    {
                        bestMoves = test.optimalMoves;
                        bestFc = fc;
                        bestSol = test;
                    }
                }

                piece.freezeCount = bestFc;
                if (bestMoves > solver.optimalMoves)
                {
                    solver = bestSol;
                    Debug.Log($"LegoLevelGenerator: freeze-ladder {piece.pieceId} ❄={bestFc} → {bestMoves} ходів.");
                }
                else
                {
                    piece.freezeCount = original;
                }
            }
        }

        /// <summary>
        /// Додатковий reverse-scramble з перевіркою BFS: лишаємо лише якщо шлях став ДОВШИМ.
        /// </summary>
        private static void TryDeepenSolutionLength(
            LevelData level,
            System.Random rng,
            ref SolverResult solver,
            int targetMoves,
            int bfsStates,
            int maxRounds,
            GenerationProgress onProgress,
            System.Diagnostics.Stopwatch sw,
            bool hasTimeLimit,
            float budget)
        {
            if (level?.pieces == null || solver.optimalMoves >= targetMoves)
                return;

            for (int round = 0; round < maxRounds; round++)
            {
                if (solver.optimalMoves >= targetMoves)
                    return;
                if (hasTimeLimit && sw != null && sw.Elapsed.TotalSeconds >= budget)
                    return;
                if (onProgress != null && onProgress(
                        0.55f + 0.25f * ((round + 1f) / maxRounds),
                        $"Поглиблення {solver.optimalMoves}/{targetMoves} (раунд {round + 1}/{maxRounds})…"))
                    return;

                var savedOrigins = new Vector2Int[level.pieces.Count];
                for (int i = 0; i < level.pieces.Count; i++)
                {
                    if (level.pieces[i] != null)
                        savedOrigins[i] = level.pieces[i].originPosition;
                }

                int batch = 60 + round * 8;
                ExecuteDeepReverseScramble(level, batch, rng, null, null);

                if (CountImmediateExits(level) > 0)
                {
                    for (int i = 0; i < level.pieces.Count; i++)
                    {
                        if (level.pieces[i] != null)
                            level.pieces[i].originPosition = savedOrigins[i];
                    }
                    continue;
                }

                SolverResult next = SolveLevelBFS(level, bfsStates, null);
                if (next.isSolvable && next.optimalMoves > solver.optimalMoves)
                {
                    solver = next;
                    Debug.Log($"LegoLevelGenerator: deepen → {solver.optimalMoves} ходів (ціль {targetMoves}).");
                }
                else
                {
                    for (int i = 0; i < level.pieces.Count; i++)
                    {
                        if (level.pieces[i] != null)
                            level.pieces[i].originPosition = savedOrigins[i];
                    }
                }
            }
        }

        private static LevelData GenerateSafeFallbackLevel(
            GenerationSettings settings,
            List<LegoShapeDefinition> shapePool,
            System.Random rng,
            out SolverResult solverResult,
            GenerationProgress onProgress = null,
            float timeBudgetSeconds = 0f,
            System.Diagnostics.Stopwatch sw = null)
        {
            solverResult = default;
            sw ??= System.Diagnostics.Stopwatch.StartNew();
            bool brutal = settings.brutalFeel || settings.difficultyTier == DifficultyTier.Nightmare;
            bool hasTimeLimit = timeBudgetSeconds > 0f;

            for (int tryCount = 0; tryCount < 22; tryCount++)
            {
                if (hasTimeLimit && sw.Elapsed.TotalSeconds >= timeBudgetSeconds)
                    break;
                if (onProgress != null && onProgress(0.94f + 0.05f * (tryCount / 22f), $"Fallback {tryCount + 1}/22…"))
                    return null;

                int fallbackPieceCount = tryCount < 8
                    ? Mathf.Clamp(settings.pieceCount, 1, 16)
                    : Mathf.Clamp(settings.pieceCount - (tryCount < 14 ? 2 : 3), 5, 16);

                BoardArchetype fallbackArchetype = settings.archetype;
                if (tryCount >= 4) fallbackArchetype = BoardArchetype.ChokepointChambers;
                if (tryCount >= 10) fallbackArchetype = BoardArchetype.StandardArena;

                GenerationSettings fallbackSettings = CloneSettings(settings);
                fallbackSettings.archetype = fallbackArchetype;
                fallbackSettings.pieceCount = fallbackPieceCount;
                fallbackSettings.gridWidth = Mathf.Max(8, settings.gridWidth);
                fallbackSettings.gridHeight = Mathf.Max(10, settings.gridHeight);
                fallbackSettings.allowFreeMove = true;
                fallbackSettings.allowHorizontalOnly = true;
                fallbackSettings.allowVerticalOnly = true;
                fallbackSettings.allowObstacles = tryCount < 12;
                fallbackSettings.obstacleCount = tryCount < 12 ? Mathf.Max(1, settings.obstacleCount - 1) : 0;
                fallbackSettings.useShape1x2 = true;
                fallbackSettings.useShape2x2 = true;
                fallbackSettings.useShape1x3 = true;
                fallbackSettings.useShapeL = true;
                fallbackSettings.scrambleSteps = brutal ? 100 : 120;
                fallbackSettings.targetMinMoves = 4;
                // База без льоду/даблів/бар'єрів — додамо після.
                fallbackSettings.allowFrozenPieces = false;
                fallbackSettings.allowFrozenGates = false;
                fallbackSettings.allowDoubleBlocks = false;
                fallbackSettings.allowMovableBarriers = false;
                fallbackSettings.allowMysteryBlocks = false;
                fallbackSettings.brutalFeel = brutal;
                fallbackSettings.difficultyTier = settings.difficultyTier;

                LevelData fallback = ScriptableObject.CreateInstance<LevelData>();
                fallback.levelIndex = fallbackSettings.levelIndex;
                fallback.levelTitle = fallbackSettings.levelTitle;
                fallback.timeLimitSeconds = fallbackSettings.timeLimitSeconds;
                fallback.movesLimit = fallbackSettings.movesLimit;
                fallback.gridWidth = fallbackSettings.gridWidth;
                fallback.gridHeight = fallbackSettings.gridHeight;
                fallback.EnsureGridCapacity();

                bool ok = BuildLevelWithReverseSolver(fallback, fallbackSettings, shapePool, rng, out Vector2Int[] fallbackTargets, out _);
                if (ok && CountImmediateExits(fallback) == 0)
                {
                    var solver = SolveWithRetry(fallback, 40000, 100000, fallbackTargets);
                    if (IsVerifiedSolution(solver) && solver.optimalMoves >= 3)
                    {
                        int target = Mathf.Max(3, settings.targetMinMoves);
                        LengthenTowardTargetMoves(
                            fallback, settings, rng, ref solver, target, 80000,
                            onProgress, sw, timeBudgetSeconds > 0f, timeBudgetSeconds > 0f ? timeBudgetSeconds : float.PositiveInfinity);

                        // Власна складність: запасний рівень теж не лишається порожньою ареною.
                        if (settings.difficultyTier == DifficultyTier.Custom)
                        {
                            float deadline = timeBudgetSeconds > 0f ? timeBudgetSeconds : float.PositiveInfinity;
                            PushPiecesAwayFromGates(fallback, rng, ref solver, 60000, 2, 4, 14, sw, deadline);
                            FillOpenCellsForCustom(fallback, rng, ref solver, 80000, 12, 0.25f, sw, deadline);
                        }
                        GenerationResult committed = CommitLevelWithOptionalDoubles(
                            fallback, settings, rng, fallbackTargets, solver, sw, timeBudgetSeconds);
                        solverResult = committed.solverResult;
                        return committed.levelData;
                    }
                }
                UnityEngine.Object.DestroyImmediate(fallback);
            }

            return null;
        }

        private static bool CanFitAt(
            LevelData level,
            LegoShapeDefinition shape,
            int rot,
            Vector2Int origin,
            List<LegoPieceData> pieceList,
            LegoPieceData ignore = null)
        {
            int W = level.gridWidth;
            int H = level.gridHeight;
            var offsets = shape.GetRotatedOffsets(rot);

            for (int k = 0; k < offsets.Count; k++)
            {
                Vector2Int c = origin + offsets[k];
                if (c.x < 1 || c.x > W - 2 || c.y < 1 || c.y > H - 2) return false;

                CellData cell = level.GetCell(c.x, c.y);
                if (cell.cellType != CellType.Walkable) return false;

                for (int pIdx = 0; pIdx < pieceList.Count; pIdx++)
                {
                    var other = pieceList[pIdx];
                    if (other == ignore) continue;
                    var otherOffsets = other.GetOrientedOffsets();
                    for (int o = 0; o < otherOffsets.Count; o++)
                    {
                        if (c == other.originPosition + otherOffsets[o]) return false;
                    }
                }
            }

            return true;
        }

        private static bool CanPlaceSolvedPiece(
            LevelData level,
            LegoShapeDefinition shape,
            int rot,
            Vector2Int origin,
            List<LegoPieceData> pieceList)
        {
            return CanFitAt(level, shape, rot, origin, pieceList, null);
        }

        private struct GeneratorStepTrace
        {
            public int pieceIdx;
            public Vector2Int fromPos;
            public Vector2Int toPos;
            public bool isEntrance;
        }

        public enum ReverseWitnessOpKind
        {
            Entrance = 0,
            Slide = 1,
            ImmediateExitCorrection = 2
        }

        public struct ReverseWitnessOp
        {
            public ReverseWitnessOpKind kind;
            public int pieceIndex;
            public string pieceId;
            public Vector2Int fromPos;
            public Vector2Int toPos;
        }

        public sealed class ReverseWitness
        {
            public readonly List<ReverseWitnessOp> operations = new List<ReverseWitnessOp>();
            public bool replaySucceeded;
            public string failureReason;
            public int failureOperationIndex = -1;
            public int witnessMoves;
        }

        public static ReverseWitness LastReverseWitness { get; private set; }
        public static string LastAttemptDiagnostics { get; private set; } = "";
        public static string LastBuildAbortReason { get; private set; } = "";

        private static bool GenerationBudgetExpired(out string abortReason)
        {
            abortReason = null;
            if (activeSolveCancelled)
            {
                abortReason = "Cancelled";
                LastBuildAbortReason = abortReason;
                return true;
            }
            if (activeSolveProgress != null && activeSolveProgress(0.5f, "Перевірка бюджету збірки…"))
            {
                activeSolveCancelled = true;
                abortReason = "Cancelled";
                LastBuildAbortReason = abortReason;
                return true;
            }
            if (activeSolveWatch != null && activeSolveWatch.Elapsed.TotalSeconds >= activeSolveDeadline)
            {
                abortReason = "TimeBudgetExceeded";
                LastBuildAbortReason = abortReason;
                return true;
            }
            return false;
        }

        private static bool AnyRequiredPieceCanAutoExit(LevelData level)
        {
            return CountImmediateExits(level) > 0;
        }

        /// <summary>
        /// Runtime stops a slide on the first auto-exit cell. Construction may only record slides
        /// that never pass through or land on such a cell, otherwise the reverse witness is invalid.
        /// </summary>
        private static bool ConstructionSlideKeepsPiecesOnBoard(LevelData level, LegoPieceData piece, Vector2Int from, Vector2Int to)
        {
            if (piece == null) return false;
            Vector2Int delta = to - from;
            if (delta == Vector2Int.zero) return !AnyRequiredPieceCanAutoExit(level);
            if (delta.x != 0 && delta.y != 0) return false;

            Vector2Int saved = piece.originPosition;
            Vector2Int dir = new Vector2Int(System.Math.Sign(delta.x), System.Math.Sign(delta.y));
            int dist = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y));
            piece.originPosition = from;
            for (int step = 1; step <= dist; step++)
            {
                piece.originPosition = from + dir * step;
                if (AnyRequiredPieceCanAutoExit(level))
                {
                    piece.originPosition = saved;
                    return false;
                }
            }
            piece.originPosition = saved;
            return true;
        }

        private static ReverseWitness BuildStructuredWitness(LevelData level, List<GeneratorStepTrace> trace)
        {
            var witness = new ReverseWitness();
            if (trace == null || level?.pieces == null) return witness;
            AppendTraceToWitness(witness, level, trace);
            return witness;
        }

        private static void AppendTraceToWitness(ReverseWitness witness, LevelData level, List<GeneratorStepTrace> trace)
        {
            if (witness == null || trace == null || level?.pieces == null) return;
            for (int i = 0; i < trace.Count; i++)
            {
                var step = trace[i];
                if (step.pieceIdx < 0 || step.pieceIdx >= level.pieces.Count) continue;
                var piece = level.pieces[step.pieceIdx];
                witness.operations.Add(new ReverseWitnessOp
                {
                    kind = step.isEntrance ? ReverseWitnessOpKind.Entrance : ReverseWitnessOpKind.Slide,
                    pieceIndex = step.pieceIdx,
                    pieceId = piece != null ? piece.pieceId : "",
                    fromPos = step.fromPos,
                    toPos = step.toPos
                });
            }
        }

        private static bool ReverseWitnessStillValid(LevelData level)
        {
            if (LastReverseWitness == null || LastReverseWitness.operations.Count == 0)
                return true;
            return ReplayReverseWitness(level, LastReverseWitness, out _, out _);
        }

        internal static bool ReplayReverseWitness(LevelData level, ReverseWitness witness, out string reason, out int witnessMoves)
        {
            reason = null;
            witnessMoves = 0;
            if (level?.pieces == null || witness == null)
            {
                reason = "missing board or witness";
                return false;
            }

            int n = level.pieces.Count;
            var origins = new Vector2Int[n];
            var exited = new bool[n];
            var peeled = new bool[n];
            var offsets = new List<Vector2Int>[n];
            var walkable = new bool[level.gridWidth, level.gridHeight];
            for (int y = 0; y < level.gridHeight; y++)
            {
                for (int x = 0; x < level.gridWidth; x++)
                    walkable[x, y] = level.GetCell(x, y).cellType == CellType.Walkable;
            }
            for (int i = 0; i < n; i++)
            {
                if (level.pieces[i] == null)
                {
                    reason = "missing piece " + i;
                    return false;
                }
                origins[i] = level.pieces[i].originPosition;
                offsets[i] = level.pieces[i].GetOrientedOffsets();
            }

            ApplyBfsAutoExitClosure(level, n, origins, exited, peeled);

            for (int s = witness.operations.Count - 1; s >= 0; s--)
            {
                var op = witness.operations[s];
                if (op.pieceIndex < 0 || op.pieceIndex >= n)
                {
                    reason = "operation " + s + " references missing piece index";
                    witness.failureOperationIndex = s;
                    witness.failureReason = reason;
                    return false;
                }
                var piece = level.pieces[op.pieceIndex];
                if (piece == null || piece.pieceId != op.pieceId)
                {
                    reason = "operation " + s + " piece identity mismatch";
                    witness.failureOperationIndex = s;
                    witness.failureReason = reason;
                    return false;
                }
                if (exited[op.pieceIndex])
                {
                    if (op.kind == ReverseWitnessOpKind.Entrance)
                        continue;
                    reason = "operation " + s + " moves piece that already exited";
                    witness.failureOperationIndex = s;
                    witness.failureReason = reason;
                    return false;
                }

                if (op.kind == ReverseWitnessOpKind.Entrance)
                {
                    if (origins[op.pieceIndex] != op.toPos && origins[op.pieceIndex] != op.fromPos)
                    {
                        reason = "operation " + s + " entrance reverse is not at the recorded gate origin";
                        witness.failureOperationIndex = s;
                        witness.failureReason = reason;
                        return false;
                    }
                    if (!CanPieceExitAnywhereImmediate(level, piece, origins[op.pieceIndex], origins, exited))
                    {
                        reason = "operation " + s + " entrance reverse is not a legal exit";
                        witness.failureOperationIndex = s;
                        witness.failureReason = reason;
                        return false;
                    }
                    exited[op.pieceIndex] = true;
                    witnessMoves++;
                    ApplyBfsAutoExitClosure(level, n, origins, exited, peeled);
                    continue;
                }

                if (origins[op.pieceIndex] != op.toPos)
                {
                    reason = "operation " + s + " reverse slide starts from an unrecorded position";
                    witness.failureOperationIndex = s;
                    witness.failureReason = reason;
                    return false;
                }

                Vector2Int delta = op.fromPos - op.toPos;
                if (delta == Vector2Int.zero)
                    continue;
                if (delta.x != 0 && delta.y != 0)
                {
                    reason = "operation " + s + " reverse slide is not axis-aligned";
                    witness.failureOperationIndex = s;
                    witness.failureReason = reason;
                    return false;
                }
                Vector2Int dir = new Vector2Int(Math.Sign(delta.x), Math.Sign(delta.y));
                if (piece.moveRestriction == MoveRestriction.HorizontalOnly && dir.y != 0)
                {
                    reason = "operation " + s + " violates HorizontalOnly";
                    witness.failureOperationIndex = s;
                    witness.failureReason = reason;
                    return false;
                }
                if (piece.moveRestriction == MoveRestriction.VerticalOnly && dir.x != 0)
                {
                    reason = "operation " + s + " violates VerticalOnly";
                    witness.failureOperationIndex = s;
                    witness.failureReason = reason;
                    return false;
                }

                int dist = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y));
                Vector2Int cursor = origins[op.pieceIndex];
                for (int step = 1; step <= dist; step++)
                {
                    Vector2Int next = cursor + dir;
                    if (!CanBfsPieceFit(level, offsets, op.pieceIndex, next, origins, exited, walkable, level.gridWidth, level.gridHeight))
                    {
                        reason = "operation " + s + " reverse slide is blocked or leaves the board";
                        witness.failureOperationIndex = s;
                        witness.failureReason = reason;
                        return false;
                    }
                    cursor = next;
                    origins[op.pieceIndex] = cursor;
                    if (CanPieceExitAnywhereImmediate(level, piece, origins[op.pieceIndex], origins, exited))
                    {
                        // Runtime stops the slide on the first auto-exit cell.
                        exited[op.pieceIndex] = true;
                        break;
                    }
                }

                witnessMoves++;
                ApplyBfsAutoExitClosure(level, n, origins, exited, peeled);
            }

            ApplyBfsAutoExitClosure(level, n, origins, exited, peeled);
            for (int i = 0; i < n; i++)
            {
                if (PieceMustExitForSolve(level.pieces[i]) && !exited[i])
                {
                    reason = "witness replay did not reach the win condition";
                    witness.failureReason = reason;
                    return false;
                }
            }

            witness.replaySucceeded = true;
            witness.witnessMoves = witnessMoves;
            witness.failureReason = null;
            witness.failureOperationIndex = -1;
            return true;
        }

        private static List<string> BuildReverseSolutionTrace(LevelData level, List<GeneratorStepTrace> trace)
        {
            var result = new List<string>();
            if (trace == null || trace.Count == 0 || level.pieces == null) return result;

            int n = level.pieces.Count;
            for (int s = trace.Count - 1; s >= 0; s--)
            {
                var t = trace[s];
                if (t.pieceIdx < 0 || t.pieceIdx >= n) continue;
                var p = level.pieces[t.pieceIdx];

                if (t.isEntrance)
                {
                    result.Add($"{p.pieceId} ({p.colorType}) вихід через ворота");
                }
                else
                {
                    Vector2Int moveDelta = t.fromPos - t.toPos;
                    if (moveDelta != Vector2Int.zero)
                    {
                        int steps = Mathf.Max(Mathf.Abs(moveDelta.x), Mathf.Abs(moveDelta.y));
                        string dirName = moveDelta.x > 0 ? "вправо" : (moveDelta.x < 0 ? "вліво" : (moveDelta.y > 0 ? "вгору" : "вниз"));
                        result.Add($"{p.pieceId} ({p.colorType}) слайд {dirName} на {steps} крок(ів)");
                    }
                }
            }

            var condensed = new List<string>();
            for (int i = 0; i < result.Count; i++)
            {
                if (condensed.Count > 0 && condensed[condensed.Count - 1] == result[i])
                    continue;
                condensed.Add(result[i]);
            }
            return condensed;
        }

        private static void ExecuteMiniScramble(
            LevelData level,
            List<LegoPieceData> pieces,
            int steps,
            System.Random rng,
            List<GeneratorStepTrace> trace = null)
        {
            int W = level.gridWidth;
            int H = level.gridHeight;
            int n = pieces.Count;
            if (n == 0) return;
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

            if (level.pieces != pieces)
                level.pieces = pieces;
            if (CountImmediateExits(level) > 0)
                return;

            for (int s = 0; s < steps; s++)
            {
                if ((s & 7) == 0 && GenerationBudgetExpired(out _))
                    return;
                if (CountImmediateExits(level) > 0)
                    return;
                int idx = rng.Next(n);
                var p = pieces[idx];

                var allowed = new List<Vector2Int>();
                if (p.moveRestriction == MoveRestriction.HorizontalOnly)
                {
                    allowed.Add(Vector2Int.left);
                    allowed.Add(Vector2Int.right);
                }
                else if (p.moveRestriction == MoveRestriction.VerticalOnly)
                {
                    allowed.Add(Vector2Int.up);
                    allowed.Add(Vector2Int.down);
                }
                else
                {
                    allowed.AddRange(dirs);
                }

                ShuffleList(allowed, rng);

                foreach (var dir in allowed)
                {
                    int maxD = (dir == Vector2Int.left || dir == Vector2Int.right) ? (W - 3) : (H - 3);
                    var valid = new List<Vector2Int>();
                    for (int d = 1; d <= maxD; d++)
                    {
                        Vector2Int cand = p.originPosition + dir * d;
                        if (CanFitAt(level, p.shape, p.rotationSteps, cand, pieces, p)
                            && ConstructionSlideKeepsPiecesOnBoard(level, p, p.originPosition, cand))
                            valid.Add(cand);
                        else
                            break;
                    }

                    if (valid.Count > 0)
                    {
                        Vector2Int chosen = valid[rng.Next(valid.Count)];
                        Vector2Int previous = p.originPosition;
                        p.originPosition = chosen;
                        if (trace != null)
                        {
                            trace.Add(new GeneratorStepTrace { pieceIdx = idx, fromPos = previous, toPos = chosen, isEntrance = false });
                        }
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Free → 100% слайдери.
        /// </summary>
        private static void HardenLevelFeel(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            ref SolverResult solver,
            int bfsStates)
        {
            if (level?.pieces == null || settings == null) return;
            bool brutal = settings.brutalFeel || settings.difficultyTier == DifficultyTier.Nightmare;
            if (!brutal && settings.difficultyTier != DifficultyTier.Expert)
                return;

            var savedRestrictions = new MoveRestriction[level.pieces.Count];
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null)
                    savedRestrictions[i] = level.pieces[i].moveRestriction;
            }

            int converted = 0;
            for (int i = 0; i < level.pieces.Count; i++)
            {
                var p = level.pieces[i];
                if (p == null || p.isMovableBarrier) continue;
                if (p.moveRestriction != MoveRestriction.Free) continue;

                Vector2Int bounds = p.shape != null
                    ? p.shape.GetRotatedBounds(p.rotationSteps)
                    : Vector2Int.one;
                // Для пекла: чергуємо осі, щоб блоки блокували один одного, а не всі їхали в один бік.
                if (brutal)
                {
                    p.moveRestriction = (i % 2 == 0)
                        ? MoveRestriction.HorizontalOnly
                        : MoveRestriction.VerticalOnly;
                }
                else
                {
                    p.moveRestriction = bounds.x >= bounds.y
                        ? MoveRestriction.HorizontalOnly
                        : MoveRestriction.VerticalOnly;
                }
                converted++;
            }

            SolverResult hardened = SolveLevelBFS(level, Mathf.Max(bfsStates, 30000), null);
            if (IsVerifiedSolutionForBoard(level, hardened, false))
            {
                solver = hardened;
                if (converted > 0)
                    Debug.Log($"LegoLevelGenerator: ☠️ harden — Free→слайдери: {converted}, ходів {hardened.optimalMoves}.");
                return;
            }

            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null)
                    level.pieces[i].moveRestriction = savedRestrictions[i];
            }
            Debug.LogWarning("LegoLevelGenerator: harden (Free→слайдери) відкочено — ламало розв'язність.");
        }

        /// <summary>
        /// Забиває відкриті Walkable клітинки Obstacle, поки BFS ще знаходить розв'язок.
        /// Саме це відрізняє «пекло» від порожньої Easy-арени.
        /// </summary>
        private static void DensifyHellLayout(
            LevelData level,
            System.Random rng,
            ref SolverResult solver,
            int bfsStates,
            int maxAdd)
        {
            if (level?.pieces == null || maxAdd <= 0) return;

            var occupied = new HashSet<Vector2Int>();
            for (int i = 0; i < level.pieces.Count; i++)
            {
                var p = level.pieces[i];
                if (p?.shape == null) continue;
                var offs = p.GetOrientedOffsets();
                for (int o = 0; o < offs.Count; o++)
                    occupied.Add(p.originPosition + offs[o]);
            }

            int W = level.gridWidth;
            int H = level.gridHeight;
            var candidates = new List<Vector2Int>();
            for (int y = 2; y <= H - 3; y++)
            {
                for (int x = 2; x <= W - 3; x++)
                {
                    Vector2Int pos = new Vector2Int(x, y);
                    if (occupied.Contains(pos)) continue;
                    if (level.GetCell(x, y).cellType != CellType.Walkable) continue;

                    // Не ставимо стіну прямо біля воріт (runway).
                    bool nearGate = false;
                    Vector2Int[] n4 =
                    {
                        pos + Vector2Int.up, pos + Vector2Int.down,
                        pos + Vector2Int.left, pos + Vector2Int.right
                    };
                    for (int n = 0; n < n4.Length && !nearGate; n++)
                    {
                        if (!level.IsInsideGrid(n4[n].x, n4[n].y)) continue;
                        CellType t = level.GetCell(n4[n].x, n4[n].y).cellType;
                        if (t == CellType.ExitGate || t == CellType.HalfExitGate)
                            nearGate = true;
                    }
                    if (nearGate) continue;

                    candidates.Add(pos);
                }
            }

            if (candidates.Count == 0) return;

            // Центр поля — пріоритет (там зараз «дірка Easy»).
            float cx = (W - 1) * 0.5f;
            float cy = (H - 1) * 0.5f;
            candidates.Sort((a, b) =>
            {
                float da = (a.x - cx) * (a.x - cx) + (a.y - cy) * (a.y - cy);
                float db = (b.x - cx) * (b.x - cx) + (b.y - cy) * (b.y - cy);
                return da.CompareTo(db);
            });

            // Легка рандомізація серед найближчих до центру.
            int shuffleWindow = Mathf.Min(candidates.Count, 12);
            for (int i = 0; i < shuffleWindow; i++)
            {
                int j = rng.Next(i, shuffleWindow);
                (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
            }

            int added = 0;
            int openBefore = candidates.Count;
            for (int i = 0; i < candidates.Count && added < maxAdd; i++)
            {
                Vector2Int pos = candidates[i];
                if (level.GetCell(pos.x, pos.y).cellType != CellType.Walkable) continue;

                level.SetCell(pos.x, pos.y, new CellData(pos, CellType.Obstacle));
                SolverResult test = SolveLevelBFS(level, Mathf.Max(bfsStates, 28000), null);
                if (test.isSolvable)
                {
                    solver = test;
                    added++;
                }
                else
                {
                    level.SetCell(pos.x, pos.y, new CellData(pos, CellType.Walkable));
                }
            }

            if (added > 0)
            {
                Debug.Log($"LegoLevelGenerator: ☠️ densify — +{added} стін (було відкритих клітин ~{openBefore}), ходів {solver.optimalMoves}.");
            }
        }

        private static bool HasAnyPieceFreeze(LevelData level)
        {
            if (level?.pieces == null) return false;
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null && level.pieces[i].freezeCount > 0)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Підйом до цілі ходів. Мутації: переніс блока, зміна напрямку слайда, нова перешкода, лід на блоці.
        /// Мутація лишається, якщо дошка розв'язна, без миттєвих виходів і оптимум НЕ коротший.
        /// Це набагато швидше, ніж перегенеровувати дошку з нуля.
        /// </summary>
        private static int HillClimbMoves(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            ref SolverResult solver,
            int targetMoves,
            int bfsStates,
            GenerationProgress onProgress,
            System.Diagnostics.Stopwatch sw,
            float deadlineSeconds,
            out bool cancelled,
            bool customHighTarget = false,
            HighTargetRefineStats refineStats = null)
        {
            cancelled = false;
            if (level?.pieces == null || rng == null) return 0;
            if (customHighTarget ? !IsVerifiedSolution(solver) : !solver.isSolvable) return 0;

            int W = level.gridWidth;
            int H = level.gridHeight;
            int startMoves = solver.optimalMoves;
            int steps = 0;
            int improved = 0;

            var gates = new List<(Vector2Int pos, BlockColorType color)>();
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    CellData cell = level.GetCell(x, y);
                    if (cell.cellType == CellType.ExitGate || cell.cellType == CellType.HalfExitGate)
                        gates.Add((new Vector2Int(x, y), cell.gateColorType));
                }
            }

            int DistToGate(LegoPieceData piece, Vector2Int origin, List<Vector2Int> offsets)
            {
                int best = int.MaxValue;
                for (int g = 0; g < gates.Count; g++)
                {
                    if (gates[g].color != BlockColorType.Universal && gates[g].color != piece.colorType) continue;
                    for (int k = 0; k < offsets.Count; k++)
                    {
                        Vector2Int c = origin + offsets[k];
                        int d = Math.Abs(c.x - gates[g].pos.x) + Math.Abs(c.y - gates[g].pos.y);
                        if (d < best) best = d;
                    }
                }
                return best;
            }

            bool NextToGate(Vector2Int pos)
            {
                Vector2Int[] n4 = { pos + Vector2Int.up, pos + Vector2Int.down, pos + Vector2Int.left, pos + Vector2Int.right };
                for (int n = 0; n < n4.Length; n++)
                {
                    if (!level.IsInsideGrid(n4[n].x, n4[n].y)) continue;
                    CellType t = level.GetCell(n4[n].x, n4[n].y).cellType;
                    if (t == CellType.ExitGate || t == CellType.HalfExitGate) return true;
                }
                return false;
            }

            HashSet<Vector2Int> Occupied(int exceptIndex)
            {
                var set = new HashSet<Vector2Int>();
                for (int j = 0; j < level.pieces.Count; j++)
                {
                    if (j == exceptIndex) continue;
                    var o = level.pieces[j];
                    if (o?.shape == null) continue;
                    var oo = o.GetOrientedOffsets();
                    for (int k = 0; k < oo.Count; k++)
                        set.Add(o.originPosition + oo[k]);
                }
                return set;
            }

            var restrictionOptions = new List<MoveRestriction>();
            if (settings == null || settings.allowFreeMove) restrictionOptions.Add(MoveRestriction.Free);
            if (settings == null || settings.allowHorizontalOnly) restrictionOptions.Add(MoveRestriction.HorizontalOnly);
            if (settings == null || settings.allowVerticalOnly) restrictionOptions.Add(MoveRestriction.VerticalOnly);
            int maxFreeze = settings != null ? Mathf.Clamp(settings.maxFreezeCount > 0 ? settings.maxFreezeCount : 3, 1, 5) : 3;
            bool canFreeze = settings != null && settings.allowFrozenPieces;

            var movable = new List<int>();
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null && level.pieces[i].shape != null && !level.pieces[i].isMovableBarrier)
                    movable.Add(i);
            }
            if (movable.Count == 0) return 0;

            int noGainStreak = 0;
            while (solver.optimalMoves < targetMoves && noGainStreak < 30 && sw.Elapsed.TotalSeconds < deadlineSeconds)
            {
                if (onProgress != null && onProgress(
                        Mathf.Clamp01(0.5f + 0.4f * solver.optimalMoves / Mathf.Max(1, targetMoves)),
                        $"Підйом {solver.optimalMoves}/{targetMoves} ходів (крок {steps})…"))
                {
                    cancelled = true;
                    break;
                }

                steps++;
                int kind = rng.Next(100);
                Action revert = null;

                if (kind < 50)
                {
                    int idx = movable[rng.Next(movable.Count)];
                    var piece = level.pieces[idx];
                    var offsets = piece.GetOrientedOffsets();
                    Vector2Int original = piece.originPosition;
                    var others = Occupied(idx);

                    var spots = new List<Vector2Int>();
                    for (int y = 1; y <= H - 2; y++)
                    {
                        for (int x = 1; x <= W - 2; x++)
                        {
                            Vector2Int origin = new Vector2Int(x, y);
                            if (origin == original) continue;
                            bool fits = true;
                            for (int k = 0; k < offsets.Count && fits; k++)
                            {
                                Vector2Int c = origin + offsets[k];
                                if (c.x < 1 || c.x > W - 2 || c.y < 1 || c.y > H - 2) { fits = false; break; }
                                if (level.GetCell(c.x, c.y).cellType != CellType.Walkable) { fits = false; break; }
                                if (others.Contains(c)) fits = false;
                            }
                            if (!fits) continue;
                            if (gates.Count > 0 && DistToGate(piece, origin, offsets) < 3) continue;
                            spots.Add(origin);
                        }
                    }
                    if (spots.Count == 0) continue;

                    piece.originPosition = spots[rng.Next(spots.Count)];
                    revert = () => piece.originPosition = original;
                }
                else if (kind < 70)
                {
                    if (restrictionOptions.Count < 2) continue;
                    int idx = movable[rng.Next(movable.Count)];
                    var piece = level.pieces[idx];
                    MoveRestriction original = piece.moveRestriction;
                    MoveRestriction next = restrictionOptions[rng.Next(restrictionOptions.Count)];
                    if (next == original) continue;
                    piece.moveRestriction = next;
                    revert = () => piece.moveRestriction = original;
                }
                else if (kind < 88 || !canFreeze)
                {
                    var occ = Occupied(-1);
                    var spots = new List<Vector2Int>();
                    for (int y = 1; y <= H - 2; y++)
                    {
                        for (int x = 1; x <= W - 2; x++)
                        {
                            Vector2Int pos = new Vector2Int(x, y);
                            if (occ.Contains(pos)) continue;
                            if (level.GetCell(x, y).cellType != CellType.Walkable) continue;
                            if (NextToGate(pos)) continue;
                            spots.Add(pos);
                        }
                    }
                    if (spots.Count == 0) continue;
                    Vector2Int target = spots[rng.Next(spots.Count)];
                    level.SetCell(target.x, target.y, new CellData(target, CellType.Obstacle));
                    revert = () => level.SetCell(target.x, target.y, new CellData(target, CellType.Walkable));
                }
                else
                {
                    int idx = movable[rng.Next(movable.Count)];
                    var piece = level.pieces[idx];
                    int original = piece.freezeCount;
                    int next = rng.Next(0, maxFreeze + 1);
                    if (next == original) continue;

                    int unfrozenOthers = 0;
                    for (int j = 0; j < level.pieces.Count; j++)
                    {
                        if (j == idx) continue;
                        var o = level.pieces[j];
                        if (o != null && !o.isMovableBarrier && o.freezeCount == 0) unfrozenOthers++;
                    }
                    if (next > 0 && unfrozenOthers < 1) continue;

                    piece.freezeCount = next;
                    revert = () => piece.freezeCount = original;
                }

                if (revert == null) continue;

                if (CountImmediateExits(level) > 0)
                {
                    revert();
                    continue;
                }

                if (sw.Elapsed.TotalSeconds >= deadlineSeconds)
                {
                    revert();
                    break;
                }

                if (!ReverseWitnessStillValid(level))
                {
                    revert();
                    noGainStreak++;
                    continue;
                }

                SolverResult test = SolveRefinementBfs(level, bfsStates, customHighTarget, refineStats);
                if (AcceptRefinementMutation(test, customHighTarget) && test.optimalMoves > solver.optimalMoves && ReverseWitnessStillValid(level))
                {
                    improved++;
                    noGainStreak = 0;
                    solver = test;
                    if (refineStats != null) refineStats.verifiedMutations++;
                }
                else
                {
                    revert();
                    noGainStreak++;
                }
            }

            Debug.Log($"LegoLevelGenerator: підйом {startMoves}→{solver.optimalMoves} ходів за {steps} кроків ({improved} покращень), ціль {targetMoves}.");
            return solver.optimalMoves - startMoves;
        }

        private static int DistanceToMatchingGate(LevelData level, LegoPieceData piece, Vector2Int origin)
        {
            if (level == null || piece == null) return 0;
            var offsets = piece.GetOrientedOffsets();
            int best = int.MaxValue;
            for (int y = 0; y < level.gridHeight; y++)
            {
                for (int x = 0; x < level.gridWidth; x++)
                {
                    CellData cell = level.GetCell(x, y);
                    if (cell.cellType != CellType.ExitGate && cell.cellType != CellType.HalfExitGate) continue;
                    if (cell.gateColorType != BlockColorType.Universal && cell.gateColorType != piece.colorType) continue;
                    for (int k = 0; k < offsets.Count; k++)
                    {
                        Vector2Int c = origin + offsets[k];
                        int d = Math.Abs(c.x - x) + Math.Abs(c.y - y);
                        if (d < best) best = d;
                    }
                }
            }
            return best == int.MaxValue ? 0 : best;
        }

        /// <summary>
        /// Дотягує оптимум до цілі: черга льоду (один блок рухається, решта — стіни) і перенос
        /// найближчого до своїх воріт блока далі. Кожен крок лишається лише якщо ходів стало більше.
        /// </summary>
        private static int StretchTowardTarget(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            ref SolverResult solver,
            int targetMoves,
            int bfsStates,
            GenerationProgress onProgress,
            System.Diagnostics.Stopwatch sw,
            float deadlineSeconds,
            bool customHighTarget = false,
            HighTargetRefineStats refineStats = null)
        {
            if (level?.pieces == null) return 0;
            if (customHighTarget ? !IsVerifiedSolution(solver) : !solver.isSolvable) return 0;
            int before = solver.optimalMoves;
            int states = Mathf.Clamp(bfsStates, 20000, 80000);

            if (settings != null && settings.allowFrozenPieces && level.pieces.Count >= 4)
            {
                var saved = new int[level.pieces.Count];
                var order = new List<int>();
                for (int i = 0; i < level.pieces.Count; i++)
                {
                    saved[i] = level.pieces[i] != null ? level.pieces[i].freezeCount : 0;
                    if (level.pieces[i] != null && !level.pieces[i].isMovableBarrier && level.pieces[i].shape != null)
                        order.Add(i);
                }

                for (int a = 0; a < order.Count; a++)
                {
                    for (int b = a + 1; b < order.Count; b++)
                    {
                        int da = DistanceToMatchingGate(level, level.pieces[order[a]], level.pieces[order[a]].originPosition);
                        int db = DistanceToMatchingGate(level, level.pieces[order[b]], level.pieces[order[b]].originPosition);
                        if (db < da)
                        {
                            int tmp = order[a];
                            order[a] = order[b];
                            order[b] = tmp;
                        }
                    }
                }

                int cap = Mathf.Max(1, order.Count - 2);
                for (int k = 0; k < order.Count; k++)
                    level.pieces[order[k]].freezeCount = k == 0 ? 0 : Mathf.Min(k, cap);

                if (sw != null && sw.Elapsed.TotalSeconds >= deadlineSeconds)
                {
                    for (int i = 0; i < level.pieces.Count; i++)
                    {
                        if (level.pieces[i] != null)
                            level.pieces[i].freezeCount = saved[i];
                    }
                }
                else
                {
                    if (!ReverseWitnessStillValid(level))
                    {
                        for (int i = 0; i < level.pieces.Count; i++)
                        {
                            if (level.pieces[i] != null)
                                level.pieces[i].freezeCount = saved[i];
                        }
                    }
                    else
                    {
                    SolverResult iced = SolveRefinementBfs(level, states, customHighTarget, refineStats);
                    if (AcceptRefinementMutation(iced, customHighTarget) && iced.optimalMoves >= solver.optimalMoves && CountImmediateExits(level) == 0 && ReverseWitnessStillValid(level))
                    {
                        solver = iced;
                        if (refineStats != null) refineStats.verifiedMutations++;
                        Debug.Log($"LegoLevelGenerator: черга льоду → {solver.optimalMoves} ходів (ціль {targetMoves}).");
                    }
                    else
                    {
                        for (int i = 0; i < level.pieces.Count; i++)
                        {
                            if (level.pieces[i] != null)
                                level.pieces[i].freezeCount = saved[i];
                        }
                    }
                    }
                }
            }

            int guard = 0;
            while (solver.optimalMoves < targetMoves && guard < 18)
            {
                guard++;
                if (sw != null && sw.Elapsed.TotalSeconds >= deadlineSeconds) break;
                if (onProgress != null && onProgress(
                        Mathf.Clamp01(0.45f + 0.4f * solver.optimalMoves / Mathf.Max(1f, targetMoves)),
                        $"Дотягування {solver.optimalMoves}/{targetMoves}…"))
                    break;

                int idx = -1;
                int bestD = int.MaxValue;
                for (int i = 0; i < level.pieces.Count; i++)
                {
                    var p = level.pieces[i];
                    if (p == null || p.shape == null || p.isMovableBarrier) continue;
                    int d = DistanceToMatchingGate(level, p, p.originPosition);
                    if (d < bestD)
                    {
                        bestD = d;
                        idx = i;
                    }
                }
                if (idx < 0 || bestD >= 7) break;

                var piece = level.pieces[idx];
                var offsets = piece.GetOrientedOffsets();
                Vector2Int original = piece.originPosition;
                var blocked = new HashSet<Vector2Int>();
                for (int j = 0; j < level.pieces.Count; j++)
                {
                    if (j == idx || level.pieces[j]?.shape == null) continue;
                    var oo = level.pieces[j].GetOrientedOffsets();
                    for (int k = 0; k < oo.Count; k++)
                        blocked.Add(level.pieces[j].originPosition + oo[k]);
                }

                var spots = new List<Vector2Int>();
                var spotDist = new List<int>();
                int W = level.gridWidth;
                int H = level.gridHeight;
                for (int y = 1; y <= H - 2; y++)
                {
                    for (int x = 1; x <= W - 2; x++)
                    {
                        Vector2Int origin = new Vector2Int(x, y);
                        bool fits = true;
                        for (int k = 0; k < offsets.Count && fits; k++)
                        {
                            Vector2Int c = origin + offsets[k];
                            if (c.x < 1 || c.x > W - 2 || c.y < 1 || c.y > H - 2) { fits = false; break; }
                            if (level.GetCell(c.x, c.y).cellType != CellType.Walkable) { fits = false; break; }
                            if (blocked.Contains(c)) fits = false;
                        }
                        if (!fits) continue;
                        int d = DistanceToMatchingGate(level, piece, origin);
                        if (d < bestD + 2) continue;
                        spots.Add(origin);
                        spotDist.Add(d);
                    }
                }
                if (spots.Count == 0) break;

                for (int a = 0; a < spots.Count; a++)
                {
                    for (int b = a + 1; b < spots.Count; b++)
                    {
                        if (spotDist[b] > spotDist[a])
                        {
                            int td = spotDist[a];
                            spotDist[a] = spotDist[b];
                            spotDist[b] = td;
                            Vector2Int tp = spots[a];
                            spots[a] = spots[b];
                            spots[b] = tp;
                        }
                    }
                }

                bool moved = false;
                int tries = Mathf.Min(5, spots.Count);
                for (int t = 0; t < tries; t++)
                {
                    piece.originPosition = spots[t];
                    if (CountImmediateExits(level) > 0)
                    {
                        piece.originPosition = original;
                        continue;
                    }
                    if (sw != null && sw.Elapsed.TotalSeconds >= deadlineSeconds)
                    {
                        piece.originPosition = original;
                        break;
                    }
                    if (!ReverseWitnessStillValid(level))
                    {
                        piece.originPosition = original;
                        continue;
                    }
                    SolverResult test = SolveRefinementBfs(level, states, customHighTarget, refineStats);
                    if (AcceptRefinementMutation(test, customHighTarget) && test.optimalMoves > solver.optimalMoves && ReverseWitnessStillValid(level))
                    {
                        solver = test;
                        moved = true;
                        if (refineStats != null) refineStats.verifiedMutations++;
                        break;
                    }
                    piece.originPosition = original;
                }
                if (!moved) break;
            }

            Debug.Log($"LegoLevelGenerator: дотягування {before}→{solver.optimalMoves} ходів (ціль {targetMoves}).");
            return solver.optimalMoves - before;
        }

        /// <summary>
        /// Рівень справді складний, коли оптимум близький до цілі, блоки не стоять біля своїх воріт,
        /// порожнечі мало і ніхто не виходить з першого кадру.
        /// </summary>
        private static bool IsReallyHard(LevelData level, SolverResult solver, int targetMoves, out string report)
        {
            int need = Mathf.Max(2, Mathf.RoundToInt(targetMoves * 0.9f));
            int pieces = level?.pieces != null ? level.pieces.Count : 0;
            int near = level != null ? CountPiecesNearMatchingGate(level, 2) : 0;
            int nearLimit = Mathf.Max(1, pieces / 5);
            CountOpenInnerCells(level, out int open, out int inner);
            float openRatio = inner > 0 ? open / (float)inner : 0f;
            int immediate = level != null ? CountImmediateExits(level) : 0;

            bool movesOk = solver.isSolvable && solver.optimalMoves >= need;
            bool nearOk = near <= nearLimit;
            bool openOk = inner == 0 || openRatio <= 0.40f;
            bool exitOk = immediate == 0;
            // Розкладку (ворота, пустоти) вимагаємо лише на високій цілі. Мала ціль — це короткий рівень.
            bool layoutOk = targetMoves < 20 || (nearOk && openOk && exitOk);
            report = $"перевірка: ходи {solver.optimalMoves}/{need} {(movesOk ? "ок" : "МАЛО")}, " +
                     $"біля воріт {near} (ліміт {nearLimit}) {(nearOk ? "ок" : "БАГАТО")}, " +
                     $"пусто {(int)(openRatio * 100f)}% {(openOk ? "ок" : "БАГАТО")}, " +
                     $"миттєвий вихід {immediate} {(exitOk ? "ок" : "Є")}";
            return movesOk && layoutOk;
        }

        private static void CountOpenInnerCells(LevelData level, out int open, out int inner)
        {
            open = 0;
            inner = 0;
            if (level == null) return;

            var occupied = new HashSet<Vector2Int>();
            if (level.pieces != null)
            {
                for (int i = 0; i < level.pieces.Count; i++)
                {
                    var p = level.pieces[i];
                    if (p?.shape == null) continue;
                    var offs = p.GetOrientedOffsets();
                    for (int o = 0; o < offs.Count; o++)
                        occupied.Add(p.originPosition + offs[o]);
                }
            }

            for (int y = 1; y <= level.gridHeight - 2; y++)
            {
                for (int x = 1; x <= level.gridWidth - 2; x++)
                {
                    if (level.GetCell(x, y).cellType != CellType.Walkable) continue;
                    inner++;
                    if (!occupied.Contains(new Vector2Int(x, y))) open++;
                }
            }
        }

        /// <summary>
        /// Блоки, що стоять упритул до воріт свого кольору, переносить далеко від них (мінімум minDist клітинок).
        /// Кожен перенос перевіряється BFS: дошка лишається розв'язною і розв'язок не коротшає.
        /// </summary>
        private static int PushPiecesAwayFromGates(
            LevelData level,
            System.Random rng,
            ref SolverResult solver,
            int bfsStates,
            int nearRadius,
            int minDist,
            int maxBfs,
            System.Diagnostics.Stopwatch sw,
            float deadlineSeconds,
            bool customHighTarget = false,
            HighTargetRefineStats refineStats = null)
        {
            if (level?.pieces == null) return 0;
            if (customHighTarget ? !IsVerifiedSolution(solver) : !solver.isSolvable) return 0;

            var gates = new List<(Vector2Int pos, BlockColorType color)>();
            for (int y = 0; y < level.gridHeight; y++)
            {
                for (int x = 0; x < level.gridWidth; x++)
                {
                    CellData cell = level.GetCell(x, y);
                    if (cell.cellType == CellType.ExitGate || cell.cellType == CellType.HalfExitGate)
                        gates.Add((new Vector2Int(x, y), cell.gateColorType));
                }
            }
            if (gates.Count == 0) return 0;

            int DistToGate(LegoPieceData piece, Vector2Int origin, List<Vector2Int> offsets)
            {
                int best = int.MaxValue;
                for (int g = 0; g < gates.Count; g++)
                {
                    if (gates[g].color != BlockColorType.Universal && gates[g].color != piece.colorType) continue;
                    for (int k = 0; k < offsets.Count; k++)
                    {
                        Vector2Int c = origin + offsets[k];
                        int d = Math.Abs(c.x - gates[g].pos.x) + Math.Abs(c.y - gates[g].pos.y);
                        if (d < best) best = d;
                    }
                }
                return best;
            }

            var order = new List<int>();
            for (int i = 0; i < level.pieces.Count; i++)
            {
                var p = level.pieces[i];
                if (p == null || p.shape == null || p.isMovableBarrier) continue;
                if (DistToGate(p, p.originPosition, p.GetOrientedOffsets()) <= nearRadius)
                    order.Add(i);
            }
            if (order.Count == 0) return 0;
            if (rng != null) ShuffleList(order, rng);

            int W = level.gridWidth;
            int H = level.gridHeight;
            int pushed = 0;
            int bfsCalls = 0;

            for (int oi = 0; oi < order.Count; oi++)
            {
                if (bfsCalls >= maxBfs) break;
                if (sw != null && sw.Elapsed.TotalSeconds >= deadlineSeconds) break;

                var piece = level.pieces[order[oi]];
                var offsets = piece.GetOrientedOffsets();
                Vector2Int original = piece.originPosition;

                var othersOccupied = new HashSet<Vector2Int>();
                for (int j = 0; j < level.pieces.Count; j++)
                {
                    if (j == order[oi]) continue;
                    var o = level.pieces[j];
                    if (o?.shape == null) continue;
                    var oo = o.GetOrientedOffsets();
                    for (int k = 0; k < oo.Count; k++)
                        othersOccupied.Add(o.originPosition + oo[k]);
                }

                var spots = new List<Vector2Int>();
                for (int y = 1; y <= H - 2; y++)
                {
                    for (int x = 1; x <= W - 2; x++)
                    {
                        Vector2Int origin = new Vector2Int(x, y);
                        bool fits = true;
                        for (int k = 0; k < offsets.Count && fits; k++)
                        {
                            Vector2Int c = origin + offsets[k];
                            if (c.x < 1 || c.x > W - 2 || c.y < 1 || c.y > H - 2) { fits = false; break; }
                            if (level.GetCell(c.x, c.y).cellType != CellType.Walkable) { fits = false; break; }
                            if (othersOccupied.Contains(c)) fits = false;
                        }
                        if (!fits) continue;
                        if (DistToGate(piece, origin, offsets) < minDist) continue;
                        spots.Add(origin);
                    }
                }
                if (spots.Count == 0) continue;
                if (rng != null) ShuffleList(spots, rng);

                int tries = Mathf.Min(4, spots.Count);
                for (int t = 0; t < tries && bfsCalls < maxBfs; t++)
                {
                    piece.originPosition = spots[t];
                    if (CountImmediateExits(level) > 0)
                    {
                        piece.originPosition = original;
                        continue;
                    }

                    if (sw != null && sw.Elapsed.TotalSeconds >= deadlineSeconds)
                    {
                        piece.originPosition = original;
                        break;
                    }

                    if (!ReverseWitnessStillValid(level))
                    {
                        piece.originPosition = original;
                        continue;
                    }

                    SolverResult test = SolveRefinementBfs(level, bfsStates, customHighTarget, refineStats);
                    bfsCalls++;
                    if (AcceptRefinementMutation(test, customHighTarget) && test.optimalMoves >= solver.optimalMoves && ReverseWitnessStillValid(level))
                    {
                        solver = test;
                        pushed++;
                        if (refineStats != null) refineStats.verifiedMutations++;
                        break;
                    }

                    piece.originPosition = original;
                }
            }

            if (pushed > 0)
                Debug.Log($"LegoLevelGenerator: відсунуто від воріт {pushed} блоків, ходів {solver.optimalMoves}.");
            return pushed;
        }

        /// <summary>
        /// Власна складність: закриває порожні клітинки перешкодами, доки лишається не більше
        /// keepEmptyRatio від внутрішнього поля. Кожна перешкода перевіряється BFS:
        /// дошка лишається розв'язною і не падає нижче minMoves (або нижче поточного розв'язку, якщо він і так менший).
        /// </summary>
        private static int FillOpenCellsForCustom(
            LevelData level,
            System.Random rng,
            ref SolverResult solver,
            int bfsStates,
            int minMoves,
            float keepEmptyRatio,
            System.Diagnostics.Stopwatch sw,
            float deadlineSeconds,
            bool customHighTarget = false,
            HighTargetRefineStats refineStats = null)
        {
            if (level?.pieces == null) return 0;
            if (customHighTarget ? !IsVerifiedSolution(solver) : !solver.isSolvable) return 0;

            var occupied = new HashSet<Vector2Int>();
            for (int i = 0; i < level.pieces.Count; i++)
            {
                var p = level.pieces[i];
                if (p?.shape == null) continue;
                var offs = p.GetOrientedOffsets();
                for (int o = 0; o < offs.Count; o++)
                    occupied.Add(p.originPosition + offs[o]);
            }

            int W = level.gridWidth;
            int H = level.gridHeight;
            int innerWalkable = 0;
            var candidates = new List<Vector2Int>();
            for (int y = 1; y <= H - 2; y++)
            {
                for (int x = 1; x <= W - 2; x++)
                {
                    Vector2Int pos = new Vector2Int(x, y);
                    if (level.GetCell(x, y).cellType != CellType.Walkable) continue;
                    innerWalkable++;
                    if (occupied.Contains(pos)) continue;

                    // Перед воротами лишаємо вільний коридор.
                    bool nearGate = false;
                    Vector2Int[] n4 =
                    {
                        pos + Vector2Int.up, pos + Vector2Int.down,
                        pos + Vector2Int.left, pos + Vector2Int.right
                    };
                    for (int n = 0; n < n4.Length && !nearGate; n++)
                    {
                        if (!level.IsInsideGrid(n4[n].x, n4[n].y)) continue;
                        CellType t = level.GetCell(n4[n].x, n4[n].y).cellType;
                        if (t == CellType.ExitGate || t == CellType.HalfExitGate)
                            nearGate = true;
                    }
                    if (!nearGate) candidates.Add(pos);
                }
            }

            int emptyNow = candidates.Count + CountOpenNearGate(level, occupied);
            int allowedEmpty = Mathf.RoundToInt(innerWalkable * keepEmptyRatio);
            int needRemove = emptyNow - allowedEmpty;
            if (needRemove <= 0 || candidates.Count == 0) return 0;

            if (rng != null) ShuffleList(candidates, rng);

            int removed = 0;
            int floorMoves = Mathf.Min(solver.optimalMoves, minMoves);

            // Пачками: ставимо batch перешкод одним BFS, при невдачі ділимо пачку навпіл.
            int idx = 0;
            int batch = Mathf.Max(1, needRemove);
            int bfsCalls = 0;
            while (idx < candidates.Count && removed < needRemove && bfsCalls < 40)
            {
                if (sw != null && sw.Elapsed.TotalSeconds >= deadlineSeconds) break;

                int take = Mathf.Min(batch, Mathf.Min(needRemove - removed, candidates.Count - idx));
                var placed = new List<Vector2Int>(take);
                for (int k = 0; k < take; k++)
                {
                    Vector2Int pos = candidates[idx + k];
                    if (level.GetCell(pos.x, pos.y).cellType != CellType.Walkable) continue;
                    level.SetCell(pos.x, pos.y, new CellData(pos, CellType.Obstacle));
                    placed.Add(pos);
                }

                if (placed.Count == 0) { idx += take; continue; }

                if (sw != null && sw.Elapsed.TotalSeconds >= deadlineSeconds)
                {
                    for (int k = 0; k < placed.Count; k++)
                        level.SetCell(placed[k].x, placed[k].y, new CellData(placed[k], CellType.Walkable));
                    break;
                }

                if (!ReverseWitnessStillValid(level))
                {
                    for (int k = 0; k < placed.Count; k++)
                        level.SetCell(placed[k].x, placed[k].y, new CellData(placed[k], CellType.Walkable));
                    if (take <= 1) idx += 1;
                    else batch = Mathf.Max(1, take / 2);
                    continue;
                }

                SolverResult test = SolveRefinementBfs(level, bfsStates, customHighTarget, refineStats);
                bfsCalls++;
                if (AcceptRefinementMutation(test, customHighTarget) && test.optimalMoves >= floorMoves && ReverseWitnessStillValid(level))
                {
                    solver = test;
                    removed += placed.Count;
                    idx += take;
                    if (refineStats != null) refineStats.verifiedMutations++;
                }
                else
                {
                    for (int k = 0; k < placed.Count; k++)
                        level.SetCell(placed[k].x, placed[k].y, new CellData(placed[k], CellType.Walkable));

                    if (take <= 1) idx += 1;
                    else batch = Mathf.Max(1, take / 2);
                }
            }

            if (removed > 0)
                Debug.Log($"LegoLevelGenerator: заповнено порожні клітинки — +{removed} перешкод, ходів {solver.optimalMoves}.");
            return removed;
        }

        private static void MeasureHighTargetBoard(LevelData level, out int near, out int emptyPct)
        {
            near = level != null ? CountPiecesNearMatchingGate(level, 2) : 0;
            CountOpenInnerCells(level, out int open, out int inner);
            emptyPct = inner > 0 ? Mathf.RoundToInt(100f * open / inner) : 0;
        }

        private static void CopyLevelState(LevelData src, LevelData dst)
        {
            if (src == null || dst == null) return;
            dst.cells = src.cells != null ? new List<CellData>(src.cells) : new List<CellData>();
            dst.EnsureGridCapacity();
            if (src.pieces == null || dst.pieces == null) return;
            int n = Mathf.Min(src.pieces.Count, dst.pieces.Count);
            for (int i = 0; i < n; i++)
            {
                if (src.pieces[i] == null || dst.pieces[i] == null) continue;
                dst.pieces[i].originPosition = src.pieces[i].originPosition;
                dst.pieces[i].freezeCount = src.pieces[i].freezeCount;
                dst.pieces[i].moveRestriction = src.pieces[i].moveRestriction;
            }
        }

        private static bool AcceptHighTargetBatch(
            LevelData level,
            SolverResult test,
            SolverResult current,
            int nearBefore,
            int emptyBefore)
        {
            if (!IsVerifiedSolution(test) || CountImmediateExits(level) > 0)
                return false;
            if (test.optimalMoves < current.optimalMoves)
                return false;
            MeasureHighTargetBoard(level, out int near, out int emptyPct);
            bool structureBetter = near < nearBefore || emptyPct < emptyBefore;
            bool movesBetter = test.optimalMoves > current.optimalMoves;
            return structureBetter || movesBetter;
        }

        private static bool IsPromisingHighTargetBatch(LevelData level, int nearBefore, int emptyBefore)
        {
            if (level == null || CountImmediateExits(level) > 0) return false;
            MeasureHighTargetBoard(level, out int near, out int emptyPct);
            return near <= nearBefore && emptyPct <= emptyBefore;
        }

        private static void BatchRefineHighTargetCandidate(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            ref SolverResult solver,
            int targetMoves,
            int minAcceptableMoves,
            GenerationProgress onProgress,
            System.Diagnostics.Stopwatch sw,
            float climbDeadline,
            float tidyEnd,
            bool hasTimeLimit,
            float budget,
            HighTargetRefineStats stats,
            out int pushed,
            out int filled,
            out int stretchGain,
            out bool cancelled)
        {
            pushed = 0;
            filled = 0;
            stretchGain = 0;
            cancelled = false;
            if (level?.pieces == null || !IsVerifiedSolution(solver)) return;

            LevelData safe = CloneLevelData(level);
            SolverResult safeSolver = solver;
            MeasureHighTargetBoard(level, out int near0, out int empty0);
            if (stats != null)
            {
                stats.nearBefore = near0;
                stats.emptyPctBefore = empty0;
                stats.movesBefore = solver.optimalMoves;
            }

            int startMoves = solver.optimalMoves;

            if (!cancelled && solver.optimalMoves < targetMoves && sw.Elapsed.TotalSeconds < climbDeadline)
            {
                var stretchTimer = System.Diagnostics.Stopwatch.StartNew();
                stretchGain = BatchStretchAndClimb(
                    level, settings, rng, ref solver, targetMoves, sw, climbDeadline, hasTimeLimit, budget, stats, onProgress, ref cancelled);
                stretchTimer.Stop();
                if (stats != null) stats.stretchMs += stretchTimer.ElapsedMilliseconds;
            }

            if (!cancelled && (!hasTimeLimit || sw.Elapsed.TotalSeconds < tidyEnd))
            {
                var pushTimer = System.Diagnostics.Stopwatch.StartNew();
                pushed = BatchPushAwayFromGates(level, rng, ref solver, sw, tidyEnd, hasTimeLimit, budget, stats, onProgress, ref cancelled);
                pushTimer.Stop();
                if (stats != null) stats.pushMs += pushTimer.ElapsedMilliseconds;
            }

            if (!cancelled && (!hasTimeLimit || sw.Elapsed.TotalSeconds < tidyEnd))
            {
                var fillTimer = System.Diagnostics.Stopwatch.StartNew();
                int floorMoves = Mathf.Min(solver.optimalMoves, Mathf.Max(2, minAcceptableMoves));
                filled = BatchFillOpenCells(level, rng, ref solver, floorMoves, 0.28f, sw, tidyEnd, hasTimeLimit, budget, stats, onProgress, ref cancelled);
                fillTimer.Stop();
                if (stats != null) stats.fillMs += fillTimer.ElapsedMilliseconds;
            }

            if (!IsVerifiedSolution(solver) || solver.optimalMoves < safeSolver.optimalMoves)
            {
                CopyLevelState(safe, level);
                solver = safeSolver;
                pushed = 0;
                filled = 0;
                stretchGain = 0;
            }

            MeasureHighTargetBoard(level, out int near1, out int empty1);
            if (stats != null)
            {
                stats.nearAfter = near1;
                stats.emptyPctAfter = empty1;
                stats.movesAfter = solver.optimalMoves;
                stats.structuralChanges = pushed + filled;
            }
            stretchGain = Mathf.Max(0, solver.optimalMoves - startMoves);
            UnityEngine.Object.DestroyImmediate(safe);
        }

        private static int BatchPushAwayFromGates(
            LevelData level,
            System.Random rng,
            ref SolverResult solver,
            System.Diagnostics.Stopwatch sw,
            float deadline,
            bool hasTimeLimit,
            float budget,
            HighTargetRefineStats stats,
            GenerationProgress onProgress,
            ref bool cancelled)
        {
            var pending = new List<(int idx, Vector2Int from, Vector2Int to)>();
            int W = level.gridWidth;
            int H = level.gridHeight;
            var reserved = new HashSet<Vector2Int>();
            for (int i = 0; i < level.pieces.Count; i++)
            {
                var piece = level.pieces[i];
                if (piece == null || piece.shape == null || piece.isMovableBarrier) continue;
                if (DistanceToMatchingGate(level, piece, piece.originPosition) > 2) continue;

                var offsets = piece.GetOrientedOffsets();
                var occupied = new HashSet<Vector2Int>(reserved);
                for (int j = 0; j < level.pieces.Count; j++)
                {
                    if (j == i || level.pieces[j]?.shape == null) continue;
                    bool alreadyMoved = false;
                    for (int p = 0; p < pending.Count; p++)
                    {
                        if (pending[p].idx == j) { alreadyMoved = true; break; }
                    }
                    if (alreadyMoved) continue;
                    var oo = level.pieces[j].GetOrientedOffsets();
                    for (int k = 0; k < oo.Count; k++)
                        occupied.Add(level.pieces[j].originPosition + oo[k]);
                }

                Vector2Int best = piece.originPosition;
                int bestDist = DistanceToMatchingGate(level, piece, piece.originPosition);
                for (int y = 1; y <= H - 2; y++)
                {
                    for (int x = 1; x <= W - 2; x++)
                    {
                        Vector2Int origin = new Vector2Int(x, y);
                        bool fits = true;
                        for (int k = 0; k < offsets.Count && fits; k++)
                        {
                            Vector2Int c = origin + offsets[k];
                            if (c.x < 1 || c.x > W - 2 || c.y < 1 || c.y > H - 2) { fits = false; break; }
                            if (level.GetCell(c.x, c.y).cellType != CellType.Walkable) { fits = false; break; }
                            if (occupied.Contains(c)) fits = false;
                        }
                        if (!fits) continue;
                        int d = DistanceToMatchingGate(level, piece, origin);
                        if (d >= 4 && d > bestDist)
                        {
                            bestDist = d;
                            best = origin;
                        }
                    }
                }
                if (best != piece.originPosition)
                {
                    pending.Add((i, piece.originPosition, best));
                    for (int k = 0; k < offsets.Count; k++)
                        reserved.Add(best + offsets[k]);
                }
            }

            if (pending.Count == 0) return 0;
            if (rng != null) ShuffleList(pending, rng);
            return EvaluatePieceMoveBatch(level, pending, ref solver, sw, deadline, hasTimeLimit, budget, stats, onProgress, ref cancelled);
        }

        private static int EvaluatePieceMoveBatch(
            LevelData level,
            List<(int idx, Vector2Int from, Vector2Int to)> batch,
            ref SolverResult solver,
            System.Diagnostics.Stopwatch sw,
            float deadline,
            bool hasTimeLimit,
            float budget,
            HighTargetRefineStats stats,
            GenerationProgress onProgress,
            ref bool cancelled)
        {
            if (batch == null || batch.Count == 0) return 0;
            if (sw != null && sw.Elapsed.TotalSeconds >= deadline) return 0;
            if (onProgress != null && onProgress(0.88f, $"Пакетний відсув {batch.Count} блоків…"))
            {
                cancelled = true;
                return 0;
            }

            MeasureHighTargetBoard(level, out int nearBefore, out int emptyBefore);
            for (int i = 0; i < batch.Count; i++)
                level.pieces[batch[i].idx].originPosition = batch[i].to;
            if (stats != null) stats.batchMutations += batch.Count;

            if (!ValidateInitialBoard(level, out _))
            {
                for (int i = 0; i < batch.Count; i++)
                    level.pieces[batch[i].idx].originPosition = batch[i].from;
                if (stats != null) stats.rolledBackBatches++;
                if (batch.Count == 1) return 0;
                int midInvalid = batch.Count / 2;
                int keptInvalid = EvaluatePieceMoveBatch(level, batch.GetRange(0, midInvalid), ref solver, sw, deadline, hasTimeLimit, budget, stats, onProgress, ref cancelled);
                if (cancelled) return keptInvalid;
                keptInvalid += EvaluatePieceMoveBatch(level, batch.GetRange(midInvalid, batch.Count - midInvalid), ref solver, sw, deadline, hasTimeLimit, budget, stats, onProgress, ref cancelled);
                return keptInvalid;
            }

            bool promising = IsPromisingHighTargetBatch(level, nearBefore, emptyBefore);
            SolverResult test = SolveRefinementBfs(level, HighTargetCustomBfsStates, true, stats, promising, sw, hasTimeLimit, budget);
            if (AcceptHighTargetBatch(level, test, solver, nearBefore, emptyBefore))
            {
                solver = test;
                if (stats != null)
                {
                    stats.acceptedBatches++;
                    stats.verifiedMutations++;
                }
                return batch.Count;
            }

            for (int i = 0; i < batch.Count; i++)
                level.pieces[batch[i].idx].originPosition = batch[i].from;
            if (stats != null) stats.rolledBackBatches++;

            if (batch.Count == 1) return 0;
            int mid = batch.Count / 2;
            int kept = EvaluatePieceMoveBatch(level, batch.GetRange(0, mid), ref solver, sw, deadline, hasTimeLimit, budget, stats, onProgress, ref cancelled);
            if (cancelled) return kept;
            kept += EvaluatePieceMoveBatch(level, batch.GetRange(mid, batch.Count - mid), ref solver, sw, deadline, hasTimeLimit, budget, stats, onProgress, ref cancelled);
            return kept;
        }

        private static int BatchFillOpenCells(
            LevelData level,
            System.Random rng,
            ref SolverResult solver,
            int floorMoves,
            float keepEmptyRatio,
            System.Diagnostics.Stopwatch sw,
            float deadline,
            bool hasTimeLimit,
            float budget,
            HighTargetRefineStats stats,
            GenerationProgress onProgress,
            ref bool cancelled)
        {
            var occupied = new HashSet<Vector2Int>();
            for (int i = 0; i < level.pieces.Count; i++)
            {
                var p = level.pieces[i];
                if (p?.shape == null) continue;
                var offs = p.GetOrientedOffsets();
                for (int o = 0; o < offs.Count; o++)
                    occupied.Add(p.originPosition + offs[o]);
            }

            int innerWalkable = 0;
            var candidates = new List<Vector2Int>();
            for (int y = 1; y <= level.gridHeight - 2; y++)
            {
                for (int x = 1; x <= level.gridWidth - 2; x++)
                {
                    Vector2Int pos = new Vector2Int(x, y);
                    if (level.GetCell(x, y).cellType != CellType.Walkable) continue;
                    innerWalkable++;
                    if (occupied.Contains(pos)) continue;
                    bool nearGate = false;
                    Vector2Int[] n4 = { pos + Vector2Int.up, pos + Vector2Int.down, pos + Vector2Int.left, pos + Vector2Int.right };
                    for (int n = 0; n < n4.Length && !nearGate; n++)
                    {
                        if (!level.IsInsideGrid(n4[n].x, n4[n].y)) continue;
                        CellType t = level.GetCell(n4[n].x, n4[n].y).cellType;
                        if (t == CellType.ExitGate || t == CellType.HalfExitGate) nearGate = true;
                    }
                    if (!nearGate) candidates.Add(pos);
                }
            }

            int emptyNow = candidates.Count + CountOpenNearGate(level, occupied);
            int allowedEmpty = Mathf.RoundToInt(innerWalkable * keepEmptyRatio);
            int needRemove = emptyNow - allowedEmpty;
            if (needRemove <= 0 || candidates.Count == 0) return 0;
            if (rng != null) ShuffleList(candidates, rng);
            int take = Mathf.Min(needRemove, candidates.Count);
            return EvaluateFillBatch(level, candidates, 0, take, ref solver, floorMoves, sw, deadline, hasTimeLimit, budget, stats, onProgress, ref cancelled);
        }

        private static int EvaluateFillBatch(
            LevelData level,
            List<Vector2Int> candidates,
            int start,
            int take,
            ref SolverResult solver,
            int floorMoves,
            System.Diagnostics.Stopwatch sw,
            float deadline,
            bool hasTimeLimit,
            float budget,
            HighTargetRefineStats stats,
            GenerationProgress onProgress,
            ref bool cancelled)
        {
            if (take <= 0 || start >= candidates.Count) return 0;
            if (sw != null && sw.Elapsed.TotalSeconds >= deadline) return 0;
            if (onProgress != null && onProgress(0.9f, $"Пакетне заповнення {take} клітинок…"))
            {
                cancelled = true;
                return 0;
            }

            take = Mathf.Min(take, candidates.Count - start);
            MeasureHighTargetBoard(level, out int nearBefore, out int emptyBefore);
            var placed = new List<Vector2Int>(take);
            for (int k = 0; k < take; k++)
            {
                Vector2Int pos = candidates[start + k];
                if (level.GetCell(pos.x, pos.y).cellType != CellType.Walkable) continue;
                level.SetCell(pos.x, pos.y, new CellData(pos, CellType.Obstacle));
                placed.Add(pos);
            }
            if (placed.Count == 0) return 0;
            if (stats != null) stats.batchMutations += placed.Count;

            if (!ValidateInitialBoard(level, out _))
            {
                for (int k = 0; k < placed.Count; k++)
                    level.SetCell(placed[k].x, placed[k].y, new CellData(placed[k], CellType.Walkable));
                if (stats != null) stats.rolledBackBatches++;
                if (placed.Count == 1) return 0;
                int midInvalid = Mathf.Max(1, placed.Count / 2);
                int keptInvalid = EvaluateFillBatch(level, candidates, start, midInvalid, ref solver, floorMoves, sw, deadline, hasTimeLimit, budget, stats, onProgress, ref cancelled);
                if (cancelled) return keptInvalid;
                keptInvalid += EvaluateFillBatch(level, candidates, start + midInvalid, take - midInvalid, ref solver, floorMoves, sw, deadline, hasTimeLimit, budget, stats, onProgress, ref cancelled);
                return keptInvalid;
            }

            bool promising = IsPromisingHighTargetBatch(level, nearBefore, emptyBefore)
                             || solver.optimalMoves < int.MaxValue;
            SolverResult test = SolveRefinementBfs(level, HighTargetCustomBfsStates, true, stats, promising, sw, hasTimeLimit, budget);
            if (AcceptHighTargetBatch(level, test, solver, nearBefore, emptyBefore) && test.optimalMoves >= floorMoves)
            {
                solver = test;
                if (stats != null)
                {
                    stats.acceptedBatches++;
                    stats.verifiedMutations++;
                }
                return placed.Count;
            }

            for (int k = 0; k < placed.Count; k++)
                level.SetCell(placed[k].x, placed[k].y, new CellData(placed[k], CellType.Walkable));
            if (stats != null) stats.rolledBackBatches++;
            if (placed.Count == 1) return 0;

            int mid = Mathf.Max(1, placed.Count / 2);
            int kept = EvaluateFillBatch(level, candidates, start, mid, ref solver, floorMoves, sw, deadline, hasTimeLimit, budget, stats, onProgress, ref cancelled);
            if (cancelled) return kept;
            kept += EvaluateFillBatch(level, candidates, start + mid, take - mid, ref solver, floorMoves, sw, deadline, hasTimeLimit, budget, stats, onProgress, ref cancelled);
            return kept;
        }

        private static int BatchStretchAndClimb(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            ref SolverResult solver,
            int targetMoves,
            System.Diagnostics.Stopwatch sw,
            float deadline,
            bool hasTimeLimit,
            float budget,
            HighTargetRefineStats stats,
            GenerationProgress onProgress,
            ref bool cancelled)
        {
            int startMoves = solver.optimalMoves;
            int rounds = 0;
            while (solver.optimalMoves < targetMoves && rounds < 6)
            {
                rounds++;
                if (sw != null && sw.Elapsed.TotalSeconds >= deadline) break;
                if (onProgress != null && onProgress(0.86f, $"Пакетне дотягування {solver.optimalMoves}/{targetMoves}…"))
                {
                    cancelled = true;
                    break;
                }

                var pending = new List<(int idx, Vector2Int from, Vector2Int to)>();
                int W = level.gridWidth;
                int H = level.gridHeight;
                var order = new List<int>();
                for (int i = 0; i < level.pieces.Count; i++)
                {
                    if (level.pieces[i] != null && level.pieces[i].shape != null && !level.pieces[i].isMovableBarrier)
                        order.Add(i);
                }
                if (rng != null) ShuffleList(order, rng);
                int want = Mathf.Min(4, order.Count);
                for (int oi = 0; oi < order.Count && pending.Count < want; oi++)
                {
                    int i = order[oi];
                    var piece = level.pieces[i];
                    var offsets = piece.GetOrientedOffsets();
                    var occupied = new HashSet<Vector2Int>();
                    for (int j = 0; j < level.pieces.Count; j++)
                    {
                        if (j == i || level.pieces[j]?.shape == null) continue;
                        bool pendingMove = false;
                        Vector2Int otherOrigin = level.pieces[j].originPosition;
                        for (int p = 0; p < pending.Count; p++)
                        {
                            if (pending[p].idx == j) { otherOrigin = pending[p].to; pendingMove = true; break; }
                        }
                        var oo = level.pieces[j].GetOrientedOffsets();
                        for (int k = 0; k < oo.Count; k++)
                            occupied.Add(otherOrigin + oo[k]);
                    }

                    Vector2Int best = piece.originPosition;
                    int bestDist = DistanceToMatchingGate(level, piece, piece.originPosition);
                    for (int y = 1; y <= H - 2; y++)
                    {
                        for (int x = 1; x <= W - 2; x++)
                        {
                            Vector2Int origin = new Vector2Int(x, y);
                            bool fits = true;
                            for (int k = 0; k < offsets.Count && fits; k++)
                            {
                                Vector2Int c = origin + offsets[k];
                                if (c.x < 1 || c.x > W - 2 || c.y < 1 || c.y > H - 2) { fits = false; break; }
                                if (level.GetCell(c.x, c.y).cellType != CellType.Walkable) { fits = false; break; }
                                if (occupied.Contains(c)) fits = false;
                            }
                            if (!fits) continue;
                            int d = DistanceToMatchingGate(level, piece, origin);
                            if (d > bestDist)
                            {
                                bestDist = d;
                                best = origin;
                            }
                        }
                    }
                    if (best != piece.originPosition)
                        pending.Add((i, piece.originPosition, best));
                }

                if (pending.Count == 0) break;
                int moved = EvaluatePieceMoveBatch(level, pending, ref solver, sw, deadline, hasTimeLimit, budget, stats, onProgress, ref cancelled);
                if (cancelled || moved == 0) break;
            }
            return Mathf.Max(0, solver.optimalMoves - startMoves);
        }

        /// <summary>Порожні внутрішні клітинки біля воріт (їх не чіпаємо, але вони теж «пустоти»).</summary>
        private static int CountOpenNearGate(LevelData level, HashSet<Vector2Int> occupied)
        {
            int count = 0;
            for (int y = 1; y <= level.gridHeight - 2; y++)
            {
                for (int x = 1; x <= level.gridWidth - 2; x++)
                {
                    Vector2Int pos = new Vector2Int(x, y);
                    if (occupied.Contains(pos)) continue;
                    if (level.GetCell(x, y).cellType != CellType.Walkable) continue;
                    bool nearGate = false;
                    Vector2Int[] n4 =
                    {
                        pos + Vector2Int.up, pos + Vector2Int.down,
                        pos + Vector2Int.left, pos + Vector2Int.right
                    };
                    for (int n = 0; n < n4.Length && !nearGate; n++)
                    {
                        if (!level.IsInsideGrid(n4[n].x, n4[n].y)) continue;
                        CellType t = level.GetCell(n4[n].x, n4[n].y).cellType;
                        if (t == CellType.ExitGate || t == CellType.HalfExitGate)
                            nearGate = true;
                    }
                    if (nearGate) count++;
                }
            }
            return count;
        }

        private static GenerationResult CommitLevelWithOptionalDoubles(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            Vector2Int[] targetGateOrigins,
            SolverResult baseSolver,
            System.Diagnostics.Stopwatch sw = null,
            float timeBudgetSeconds = 0f)
        {
            var result = new GenerationResult { success = true, levelData = level };
            SolverResult currentSolver = baseSolver;
            sw ??= System.Diagnostics.Stopwatch.StartNew();
            bool hasTimeLimit = timeBudgetSeconds > 0f;
            bool TimeLeft(float needSeconds = 3f) =>
                !hasTimeLimit || sw.Elapsed.TotalSeconds + needSeconds < timeBudgetSeconds;

            if (settings != null && (settings.allowFrozenPieces || settings.allowFrozenGates) && TimeLeft(4f))
            {
                // Лід, який уже поставив підйом, не перекидаємо випадково — він і дав довжину.
                bool preFrozen = HasAnyPieceFreeze(level);
                if (!preFrozen)
                    ApplyFrozenPieces(level, settings, rng);
                ApplyFrozenGates(level, settings, rng);
                SolverResult iced = SolveCommitVerification(level, null, 100000);
                if (IsVerifiedSolutionForBoard(level, iced, false) && iced.optimalMoves >= currentSolver.optimalMoves)
                {
                    currentSolver = iced;
                    Debug.Log($"LegoLevelGenerator: лід і крижані ворота, розв'язок {iced.optimalMoves} ходів.");
                }
                else
                {
                    if (!preFrozen && level.pieces != null)
                    {
                        for (int i = 0; i < level.pieces.Count; i++)
                        {
                            if (level.pieces[i] != null)
                                level.pieces[i].freezeCount = 0;
                        }
                    }
                    ClearAllGateFreeze(level);
                    Debug.LogWarning("LegoLevelGenerator: крижані ворота ламали розв'язок — прибрано.");
                }
            }

            if (settings != null && settings.allowDoubleBlocks && TimeLeft(4f))
            {
                if (TryApplySolvableDoubleBlocks(level, settings, rng, targetGateOrigins, currentSolver, out SolverResult withDoubles)
                    && IsVerifiedSolutionForBoard(level, withDoubles, false) && withDoubles.optimalMoves >= currentSolver.optimalMoves)
                {
                    currentSolver = withDoubles;
                    if (HasAnyDoubleBlock(level))
                        Debug.Log($"LegoLevelGenerator: додано подвійні блоки (▣), розв'язок {withDoubles.optimalMoves} ходів.");
                }
                else
                {
                    ClearDoubleBlocks(level);
                    Debug.LogWarning("LegoLevelGenerator: не вдалося додати розв'язувані подвійні блоки — залишено звичайний розв'язуваний рівень.");
                }
            }

            if (settings != null && settings.allowMovableBarriers && TimeLeft(5f))
            {
                int asked = settings.movableBarrierCount;
                settings.movableBarrierCount = Mathf.Clamp(asked <= 0 ? 1 : asked, 1, 2);
                if (TryApplyMovableBarriers(level, settings, rng, currentSolver, out SolverResult withBarriers)
                    && IsVerifiedSolutionForBoard(level, withBarriers, false) && withBarriers.optimalMoves >= currentSolver.optimalMoves)
                {
                    currentSolver = withBarriers;
                    if (HasAnyMovableBarrier(level))
                        Debug.Log($"LegoLevelGenerator: додано рухомі бар'єри (🧱), розв'язок {withBarriers.optimalMoves} ходів.");
                }
                else
                {
                    ClearMovableBarriers(level);
                    Debug.LogWarning("LegoLevelGenerator: не вдалося додати розв'язувані рухомі бар'єри — залишено рівень без них.");
                }
                settings.movableBarrierCount = asked;
            }

            if (settings != null && settings.allowMysteryBlocks && TimeLeft(2f))
            {
                if (TryApplyMysteryBlocks(level, settings, rng))
                {
                    SolverResult mysteried = SolveCommitVerification(level, targetGateOrigins, 120000);
                    if (IsVerifiedSolutionForBoard(level, mysteried, false))
                    {
                        currentSolver = mysteried;
                        if (HasAnyMysteryBlock(level))
                            Debug.Log($"LegoLevelGenerator: додано невідомі блоки (❓ ×{CountMysteryBlocks(level)}).");
                    }
                    else
                    {
                        ClearMysteryBlocks(level);
                        Debug.LogWarning("LegoLevelGenerator: mystery-блоки не підтверджені на точній дошці — властивості відновлено.");
                    }
                }
                else
                {
                    ClearMysteryBlocks(level);
                    Debug.LogWarning("LegoLevelGenerator: не вдалося додати невідомі блоки — залишено рівень без них.");
                }
            }

            SolverResult verifiedCommit = SolveCommitVerification(level, targetGateOrigins, 120000);
            if (IsVerifiedSolutionForBoard(level, verifiedCommit, false))
                currentSolver = verifiedCommit;
            else if (!IsVerifiedSolutionForBoard(level, currentSolver, false))
                currentSolver = default;

            result.solverResult = currentSolver;
            return result;
        }

        private static bool HasAnyMysteryBlock(LevelData level)
        {
            if (level?.pieces == null) return false;
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null && level.pieces[i].isMysteryBlock)
                    return true;
            }
            return false;
        }

        private static int CountMysteryBlocks(LevelData level)
        {
            int count = 0;
            if (level?.pieces == null) return 0;
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null && level.pieces[i].isMysteryBlock)
                    count++;
            }
            return count;
        }

        private static void ClearMysteryBlocks(LevelData level)
        {
            if (level?.pieces == null) return;
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null)
                    level.pieces[i].isMysteryBlock = false;
            }
        }

        /// <summary>
        /// Marks existing win-required pieces as mystery (visual only). colorType stays as the hidden gate tag.
        /// Does not change solvability, so no BFS re-check is required.
        /// </summary>
        private static bool TryApplyMysteryBlocks(LevelData level, GenerationSettings settings, System.Random rng)
        {
            if (level == null || settings == null || !settings.allowMysteryBlocks || level.pieces == null)
                return false;

            ClearMysteryBlocks(level);

            List<int> candidates = new List<int>();
            for (int i = 0; i < level.pieces.Count; i++)
            {
                var piece = level.pieces[i];
                if (piece == null || piece.isMovableBarrier) continue;
                if (!piece.isRequiredForWin) continue;
                if (piece.isDoubleBlock) continue;
                candidates.Add(i);
            }

            if (candidates.Count == 0) return false;

            if (rng != null)
                ShuffleList(candidates, rng);

            int desired = settings.mysteryBlockCount > 0 ? settings.mysteryBlockCount : 1;
            desired = Mathf.Clamp(desired, 1, candidates.Count);

            for (int i = 0; i < desired; i++)
            {
                var piece = level.pieces[candidates[i]];
                if (piece == null) continue;
                piece.isMysteryBlock = true;
            }

            return HasAnyMysteryBlock(level);
        }

        private static bool HasAnyMovableBarrier(LevelData level)
        {
            if (level?.pieces == null) return false;
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null && level.pieces[i].isMovableBarrier)
                    return true;
            }
            return false;
        }

        private static void ClearMovableBarriers(LevelData level)
        {
            if (level?.pieces == null) return;
            for (int i = level.pieces.Count - 1; i >= 0; i--)
            {
                if (level.pieces[i] != null && level.pieces[i].isMovableBarrier)
                    level.pieces.RemoveAt(i);
            }
        }

        /// <summary>
        /// Places optional movable barriers after a solvable layout.
        /// Shapes come from the same enabled shape flags as normal pieces (1x1, 1x2, L, …).
        /// 1) Prefer edge/obstacle-adjacent cells + static validate (cheap).
        /// 2) Fall back to movable BFS (barrier can be pushed aside).
        /// 3) Reduce count until at least one barrier sticks.
        /// </summary>
        private static bool TryApplyMovableBarriers(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            SolverResult baseSolver,
            out SolverResult finalSolver)
        {
            finalSolver = baseSolver;
            if (level == null || settings == null || !settings.allowMovableBarriers || level.pieces == null)
                return false;

            Debug.Log($"LegoLevelGenerator: 🧱 спроба додати бар'єри ×{Mathf.Max(1, settings.movableBarrierCount)} (деталей зараз: {level.pieces.Count}).");

            ClearMovableBarriers(level);

            int room = Mathf.Max(0, 16 - level.pieces.Count); // BFS hard cap
            if (room == 0)
            {
                Debug.LogWarning("LegoLevelGenerator: немає місця під бар'єри (ліміт 16 деталей у BFS).");
                return false;
            }

            int desired = Mathf.Clamp(settings.movableBarrierCount > 0 ? settings.movableBarrierCount : 1, 1, Mathf.Min(6, room));
            List<LegoShapeDefinition> barrierShapes = LoadShapesMatchingSettings(settings);
            if (barrierShapes.Count == 0)
            {
                LegoShapeDefinition fallback1x1 = FindShape1x1();
                if (fallback1x1 != null)
                    barrierShapes.Add(fallback1x1);
            }
            if (barrierShapes.Count == 0)
            {
                Debug.LogWarning("LegoLevelGenerator: немає форм для рухомих бар'єрів — увімкни хоча б одну форму.");
                return false;
            }

            List<Vector2Int> baseCandidates = CollectBarrierOriginCandidates(level);
            if (baseCandidates.Count == 0)
            {
                Debug.LogWarning("LegoLevelGenerator: немає вільних клітинок для рухомих бар'єрів.");
                return false;
            }

            PreferPeripheralBarrierCells(level, baseCandidates);

            for (int count = desired; count >= 1; count--)
            {
                // Phase A: static solve is only a feasibility pre-check. Final metric must be movable.
                if (TryPlaceBarriersWithValidation(level, barrierShapes, baseCandidates, count, rng, treatAsStatic: true, maxStates: 25000, out _))
                {
                    SolverResult movableAfterStatic = SolveLevelBFS(level, 45000, null, treatBarriersAsStatic: false);
                    if (IsVerifiedSolutionForBoard(level, movableAfterStatic, false))
                    {
                        finalSolver = movableAfterStatic;
                        return true;
                    }
                    ClearMovableBarriers(level);
                }

                // Phase B: movable barriers — may need to be slid aside for the solution.
                if (TryPlaceBarriersWithValidation(level, barrierShapes, baseCandidates, count, rng, treatAsStatic: false, maxStates: 45000, out finalSolver)
                    && IsVerifiedSolutionForBoard(level, finalSolver, false))
                    return true;
            }

            // Phase C: last resort — always place Free barriers on peripheral empty cells.
            PreferPeripheralBarrierCells(level, baseCandidates);
            ClearMovableBarriers(level);
            int forced = PlaceFreeBarriers(level, barrierShapes, baseCandidates, Mathf.Min(desired, 2), rng);
            if (forced > 0)
            {
                SolverResult staticSolve = SolveLevelBFS(level, 30000, null, treatBarriersAsStatic: true);
                bool staticFeasible = IsVerifiedSolutionForBoard(level, staticSolve, true);
                SolverResult movable = SolveLevelBFS(level, 45000, null, treatBarriersAsStatic: false);
                if (IsVerifiedSolutionForBoard(level, movable, false))
                {
                    finalSolver = movable;
                    Debug.Log($"LegoLevelGenerator: 🧱 бар'єри ({forced}) додано (movable validate{(staticFeasible ? ", static pre-check ok" : "")}).");
                    return true;
                }

                ClearMovableBarriers(level);
                finalSolver = baseSolver;
                Debug.LogWarning("LegoLevelGenerator: 🧱 Phase C відхилено — бар'єри не підтверджені оптимальним розв'язком, дошку відкотили.");
                return false;
            }

            ClearMovableBarriers(level);
            Debug.LogWarning($"LegoLevelGenerator: не вдалося розмістити рухомі бар'єри (просили {desired}, origins {baseCandidates.Count}, форм {barrierShapes.Count}).");
            return false;
        }

        private static bool TryPlaceBarriersWithValidation(
            LevelData level,
            List<LegoShapeDefinition> barrierShapes,
            List<Vector2Int> baseCandidates,
            int count,
            System.Random rng,
            bool treatAsStatic,
            int maxStates,
            out SolverResult finalSolver)
        {
            finalSolver = default;
            int attempts = Mathf.Clamp(8 + count * 3, 8, 18);
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                ClearMovableBarriers(level);

                List<Vector2Int> candidates = new List<Vector2Int>(baseCandidates);
                PreferPeripheralBarrierCells(level, candidates);
                if (candidates.Count > 1)
                {
                    int rot = (rng != null ? rng.Next(candidates.Count) : attempt) % candidates.Count;
                    if (rot > 0)
                    {
                        List<Vector2Int> rotated = new List<Vector2Int>(candidates.Count);
                        for (int i = 0; i < candidates.Count; i++)
                            rotated.Add(candidates[(i + rot) % candidates.Count]);
                        candidates = rotated;
                    }
                }

                int placed = PlaceFreeBarriers(level, barrierShapes, candidates, count, rng);
                if (placed < count)
                    continue;

                SolverResult solved = SolveLevelBFS(level, maxStates, null, treatBarriersAsStatic: treatAsStatic);
                if (!IsVerifiedSolutionForBoard(level, solved, treatAsStatic))
                    continue;

                if (treatAsStatic)
                {
                    // Static success only proves a path with fixed barriers. Keep the placement for the caller
                    // to re-solve with movable barriers before accepting a runtime metric.
                    finalSolver = solved;
                    return true;
                }

                finalSolver = solved;
                return true;
            }

            ClearMovableBarriers(level);
            return false;
        }

        /// <summary>
        /// Walkable empty cells that can serve as a barrier origin (shape/rotation chosen later).
        /// </summary>
        private static List<Vector2Int> CollectBarrierOriginCandidates(LevelData level)
        {
            List<Vector2Int> candidates = new List<Vector2Int>();
            if (level == null) return candidates;

            int W = level.gridWidth;
            int H = level.gridHeight;
            HashSet<Vector2Int> occupied = new HashSet<Vector2Int>();
            if (level.pieces != null)
            {
                for (int p = 0; p < level.pieces.Count; p++)
                {
                    var piece = level.pieces[p];
                    if (piece == null) continue;
                    var cells = piece.GetOccupiedGridCells();
                    for (int c = 0; c < cells.Count; c++)
                        occupied.Add(cells[c]);
                }
            }

            for (int y = 1; y < H - 1; y++)
            {
                for (int x = 1; x < W - 1; x++)
                {
                    if (level.GetCell(x, y).cellType != CellType.Walkable)
                        continue;
                    Vector2Int pos = new Vector2Int(x, y);
                    if (occupied.Contains(pos))
                        continue;
                    candidates.Add(pos);
                }
            }
            return candidates;
        }

        /// <summary>
        /// Stable-sort candidates so cells next to obstacles / border come first.
        /// </summary>
        private static void PreferPeripheralBarrierCells(LevelData level, List<Vector2Int> candidates)
        {
            if (candidates == null || candidates.Count <= 1) return;

            int W = level.gridWidth;
            int H = level.gridHeight;
            candidates.Sort((a, b) =>
            {
                int sa = BarrierCellScore(level, a, W, H);
                int sb = BarrierCellScore(level, b, W, H);
                return sb.CompareTo(sa); // higher score first
            });
        }

        private static int BarrierCellScore(LevelData level, Vector2Int pos, int W, int H)
        {
            int score = 0;
            int edgeDist = Mathf.Min(Mathf.Min(pos.x, W - 1 - pos.x), Mathf.Min(pos.y, H - 1 - pos.y));
            score += Mathf.Clamp(4 - edgeDist, 0, 4) * 3;

            Vector2Int[] neigh = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            for (int i = 0; i < neigh.Length; i++)
            {
                Vector2Int n = pos + neigh[i];
                if (n.x < 0 || n.x >= W || n.y < 0 || n.y >= H) { score += 2; continue; }
                CellType t = level.GetCell(n.x, n.y).cellType;
                if (t == CellType.Obstacle || t == CellType.HalfObstacle || t == CellType.QuarterObstacle)
                    score += 4;
            }
            return score;
        }

        /// <summary>
        /// Places Free movable barriers using any enabled shape + random rotation.
        /// Tries bulkier shapes first when the pool has variety, then falls back to smaller ones.
        /// </summary>
        private static int PlaceFreeBarriers(
            LevelData level,
            List<LegoShapeDefinition> barrierShapes,
            List<Vector2Int> candidates,
            int count,
            System.Random rng)
        {
            if (level == null || barrierShapes == null || barrierShapes.Count == 0 || candidates == null)
                return 0;

            int placed = 0;
            for (int i = 0; i < candidates.Count && placed < count; i++)
            {
                Vector2Int origin = candidates[i];
                if (!TryPickBarrierPlacement(level, barrierShapes, origin, rng, out LegoShapeDefinition shape, out int rot))
                    continue;

                level.pieces.Add(new LegoPieceData
                {
                    pieceId = $"Barrier_{placed + 1}",
                    shape = shape,
                    originPosition = origin,
                    rotationSteps = rot,
                    flipHorizontal = false,
                    colorType = BlockColorType.Red,
                    moveRestriction = MoveRestriction.Free,
                    freezeCount = 0,
                    isDoubleBlock = false,
                    isMovableBarrier = true,
                    isRequiredForWin = false
                });
                placed++;
            }
            return placed;
        }

        private static bool TryPickBarrierPlacement(
            LevelData level,
            List<LegoShapeDefinition> barrierShapes,
            Vector2Int origin,
            System.Random rng,
            out LegoShapeDefinition shape,
            out int rot)
        {
            shape = null;
            rot = 0;
            if (barrierShapes.Count == 0) return false;

            // Shuffle shape order per placement for variety.
            List<LegoShapeDefinition> order = new List<LegoShapeDefinition>(barrierShapes);
            if (rng != null)
                ShuffleList(order, rng);
            else
            {
                // Prefer larger shapes when no rng (deterministic fallback).
                order.Sort((a, b) =>
                {
                    int ca = a.localOccupiedCells != null ? a.localOccupiedCells.Count : 1;
                    int cb = b.localOccupiedCells != null ? b.localOccupiedCells.Count : 1;
                    return cb.CompareTo(ca);
                });
            }

            for (int s = 0; s < order.Count; s++)
            {
                LegoShapeDefinition candidate = order[s];
                if (candidate == null) continue;

                int startRot = rng != null ? rng.Next(4) : 0;
                for (int r = 0; r < 4; r++)
                {
                    int tryRot = (startRot + r) % 4;
                    if (CanFitAt(level, candidate, tryRot, origin, level.pieces, null))
                    {
                        shape = candidate;
                        rot = tryRot;
                        return true;
                    }
                }
            }

            return false;
        }

        private static LegoShapeDefinition FindShape1x1()
        {
            const string knownPath = "Assets/Scripts/LevelSystem/Shape_1x1.asset";
            var direct = AssetDatabase.LoadAssetAtPath<LegoShapeDefinition>(knownPath);
            if (direct != null)
                return direct;

            LegoShapeDefinition fuzzy = null;
            string[] guids = AssetDatabase.FindAssets("t:LegoShapeDefinition");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var shape = AssetDatabase.LoadAssetAtPath<LegoShapeDefinition>(path);
                if (shape == null) continue;
                string name = (string.IsNullOrEmpty(shape.shapeId) ? shape.name : shape.shapeId).ToLowerInvariant();
                if (name == "shape_1x1" || name == "1x1")
                    return shape;
                if (fuzzy == null && (name.Contains("1x1") || name.Contains("1_1")))
                    fuzzy = shape;
            }
            return fuzzy;
        }

        private static bool PieceMustExitForSolve(LegoPieceData piece)
        {
            return piece != null && !piece.isMovableBarrier && piece.isRequiredForWin;
        }

        private static string RestrictionTag(MoveRestriction restriction)
        {
            return restriction switch
            {
                MoveRestriction.HorizontalOnly => "↔",
                MoveRestriction.VerticalOnly => "↕",
                MoveRestriction.Locked => "🔒",
                _ => ""
            };
        }

        /// <summary>
        /// Tries every piece × every valid inner gate color until BFS confirms solvability.
        /// </summary>
        private static bool TryApplySolvableDoubleBlocks(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            Vector2Int[] targetGateOrigins,
            SolverResult baseSolver,
            out SolverResult finalSolver)
        {
            finalSolver = baseSolver;
            if (level == null || settings == null || !settings.allowDoubleBlocks)
                return true;
            if (level.pieces == null || level.pieces.Count == 0)
                return false;

            List<BlockColorType> gateColors = CollectGateColors(level);
            List<BlockColorType> innerPool = gateColors.Count > 0
                ? gateColors
                : (settings.allowedColors != null && settings.allowedColors.Count > 0
                    ? settings.allowedColors
                    : new List<BlockColorType> { BlockColorType.Red, BlockColorType.Yellow, BlockColorType.Blue, BlockColorType.Green });

            int desired = Mathf.Clamp(settings.doubleBlockCount > 0 ? settings.doubleBlockCount : 1, 1, level.pieces.Count);

            // Build piece order: free-move first, then others. Skip movable barriers and mystery blocks.
            List<int> pieceOrder = new List<int>(level.pieces.Count);
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null && !level.pieces[i].isMovableBarrier && !level.pieces[i].isMysteryBlock
                    && level.pieces[i].moveRestriction == MoveRestriction.Free)
                    pieceOrder.Add(i);
            }
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] == null || level.pieces[i].isMovableBarrier || level.pieces[i].isMysteryBlock) continue;
                if (gateColors.Count > 0 && !gateColors.Contains(level.pieces[i].colorType))
                    continue;
                if (!pieceOrder.Contains(i))
                    pieceOrder.Add(i);
            }
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null && !level.pieces[i].isMovableBarrier && !level.pieces[i].isMysteryBlock
                    && !pieceOrder.Contains(i))
                    pieceOrder.Add(i);
            }
            if (rng != null)
                ShuffleList(pieceOrder, rng);

            // desired == 1: try each single piece systematically (most common / most reliable).
            if (desired <= 1)
            {
                for (int p = 0; p < pieceOrder.Count; p++)
                {
                    int pieceIdx = pieceOrder[p];
                    var piece = level.pieces[pieceIdx];
                    if (piece == null || piece.isMovableBarrier || piece.isMysteryBlock) continue;

                    for (int g = 0; g < innerPool.Count; g++)
                    {
                        BlockColorType inner = innerPool[g];
                        if (inner == piece.colorType || inner == BlockColorType.Universal)
                            continue;

                        ClearDoubleBlocks(level);
                        piece.isDoubleBlock = true;
                        piece.innerColorType = inner;

                        SolverResult solved = SolveLevelBFS(level, 25000, targetGateOrigins);
                        if (solved.isSolvable)
                        {
                            finalSolver = solved;
                            return true;
                        }
                    }
                }

                ClearDoubleBlocks(level);
                return false;
            }

            // desired > 1: random multi-assign attempts, then fall back to single-double search.
            for (int attempt = 0; attempt < 8; attempt++)
            {
                ApplyDoubleBlocks(level, settings, rng, desired);
                if (!HasAnyDoubleBlock(level))
                    break;

                SolverResult solved = SolveLevelBFS(level, 25000, targetGateOrigins);
                if (solved.isSolvable)
                {
                    finalSolver = solved;
                    return true;
                }
            }

            // Fall back: search for at least one solvable double (same systematic loop as desired==1).
            int singleTries = Mathf.Min(pieceOrder.Count, 6);
            for (int p = 0; p < singleTries; p++)
            {
                int pieceIdx = pieceOrder[p];
                var piece = level.pieces[pieceIdx];
                if (piece == null) continue;

                for (int g = 0; g < innerPool.Count; g++)
                {
                    BlockColorType inner = innerPool[g];
                    if (inner == piece.colorType || inner == BlockColorType.Universal)
                        continue;

                    ClearDoubleBlocks(level);
                    piece.isDoubleBlock = true;
                    piece.innerColorType = inner;

                    SolverResult solved = SolveLevelBFS(level, 25000, targetGateOrigins);
                    if (solved.isSolvable)
                    {
                        finalSolver = solved;
                        return true;
                    }
                }
            }

            ClearDoubleBlocks(level);
            return false;
        }

        private static List<BlockColorType> CollectGateColors(LevelData level)
        {
            var gateColors = new List<BlockColorType>();
            if (level == null) return gateColors;
            for (int y = 0; y < level.gridHeight; y++)
            {
                for (int x = 0; x < level.gridWidth; x++)
                {
                    var cell = level.GetCell(x, y);
                    if (cell.cellType != CellType.ExitGate && cell.cellType != CellType.HalfExitGate) continue;
                    if (cell.gateColorType == BlockColorType.Universal) continue;
                    if (!gateColors.Contains(cell.gateColorType))
                        gateColors.Add(cell.gateColorType);
                }
            }
            return gateColors;
        }

        private static bool HasAnyDoubleBlock(LevelData level)
        {
            if (level?.pieces == null) return false;
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null && level.pieces[i].isDoubleBlock)
                    return true;
            }
            return false;
        }

        private static void ClearDoubleBlocks(LevelData level)
        {
            if (level?.pieces == null) return;
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null)
                    level.pieces[i].isDoubleBlock = false;
            }
        }

        /// <summary>
        /// Random multi-piece double assignment (used when doubleBlockCount &gt; 1).
        /// </summary>
        private static void ApplyDoubleBlocks(LevelData level, GenerationSettings settings, System.Random rng, int overrideCount = -1)
        {
            if (level == null || level.pieces == null || level.pieces.Count == 0) return;

            ClearDoubleBlocks(level);

            if (settings == null || !settings.allowDoubleBlocks) return;

            int total = level.pieces.Count;
            int desired = overrideCount > 0
                ? overrideCount
                : (settings.doubleBlockCount > 0 ? settings.doubleBlockCount : 1);
            desired = Mathf.Clamp(desired, 0, total);
            if (desired <= 0) return;

            List<BlockColorType> gateColors = CollectGateColors(level);
            List<BlockColorType> innerPool = gateColors.Count > 0
                ? gateColors
                : (settings.allowedColors != null && settings.allowedColors.Count > 0
                    ? settings.allowedColors
                    : new List<BlockColorType> { BlockColorType.Red, BlockColorType.Yellow, BlockColorType.Blue, BlockColorType.Green });

            List<int> candidates = new List<int>();
            for (int i = 0; i < total; i++)
            {
                var piece = level.pieces[i];
                if (piece == null || piece.isMovableBarrier || piece.isMysteryBlock) continue;
                if (gateColors.Count > 0 && !gateColors.Contains(piece.colorType))
                    continue;
                candidates.Add(i);
            }
            if (candidates.Count == 0)
            {
                for (int i = 0; i < total; i++)
                    if (level.pieces[i] != null && !level.pieces[i].isMovableBarrier && !level.pieces[i].isMysteryBlock)
                        candidates.Add(i);
            }
            ShuffleList(candidates, rng);

            int assigned = 0;
            for (int k = 0; k < candidates.Count && assigned < desired; k++)
            {
                var piece = level.pieces[candidates[k]];
                BlockColorType inner = piece.colorType;

                for (int g = 0; g < innerPool.Count; g++)
                {
                    if (innerPool[g] != piece.colorType && innerPool[g] != BlockColorType.Universal)
                    {
                        inner = innerPool[g];
                        break;
                    }
                }
                if (inner == piece.colorType) continue;

                // Rotate through pool with rng for variety across attempts.
                if (innerPool.Count > 1)
                {
                    for (int attempt = 0; attempt < innerPool.Count; attempt++)
                    {
                        BlockColorType cand = innerPool[rng.Next(innerPool.Count)];
                        if (cand != piece.colorType && cand != BlockColorType.Universal)
                        {
                            inner = cand;
                            break;
                        }
                    }
                }

                piece.isDoubleBlock = true;
                piece.innerColorType = inner;
                assigned++;
            }
        }

        /// <summary>
        /// Призначає механіку заморожених воріт (Frozen Gates).
        /// Заморожує цілі групи суміжних воріт одного кольору/напрямку.
        /// За можливості лишає щонайменше одну групу розмороженою.
        /// </summary>
        private static void ApplyFrozenGates(LevelData level, GenerationSettings settings, System.Random rng)
        {
            if (level == null) return;

            ClearAllGateFreeze(level);
            if (settings == null || !settings.allowFrozenGates) return;

            List<List<Vector2Int>> groups = FindExitGateGroups(level);
            if (groups.Count == 0) return;

            int maxCanFreeze = groups.Count > 1 ? groups.Count - 1 : 1;
            int desired = settings.frozenGateCount > 0 ? settings.frozenGateCount : 1;
            int gatesToFreeze = Mathf.Clamp(desired, 1, maxCanFreeze);
            int maxFreezeLimit = Mathf.Clamp(settings.maxGateFreezeCount, 1, 5);

            List<int> order = new List<int>(groups.Count);
            for (int i = 0; i < groups.Count; i++)
                order.Add(i);
            ShuffleList(order, rng);

            int assigned = 0;
            for (int k = 0; k < order.Count && assigned < gatesToFreeze; k++)
            {
                List<Vector2Int> group = groups[order[k]];
                int count = (maxFreezeLimit > 1) ? rng.Next(1, maxFreezeLimit + 1) : 1;
                for (int c = 0; c < group.Count; c++)
                {
                    Vector2Int pos = group[c];
                    CellData cell = level.GetCell(pos.x, pos.y);
                    cell.freezeCount = count;
                    level.SetCell(pos.x, pos.y, cell);
                }
                assigned++;
            }
        }

        private static void ClearAllGateFreeze(LevelData level)
        {
            if (level == null) return;
            for (int y = 0; y < level.gridHeight; y++)
            {
                for (int x = 0; x < level.gridWidth; x++)
                {
                    CellData cell = level.GetCell(x, y);
                    if (cell.cellType != CellType.ExitGate && cell.cellType != CellType.HalfExitGate)
                        continue;
                    if (cell.freezeCount == 0) continue;
                    cell.freezeCount = 0;
                    level.SetCell(x, y, cell);
                }
            }
        }

        private static List<List<Vector2Int>> FindExitGateGroups(LevelData level)
        {
            var groups = new List<List<Vector2Int>>();
            var visited = new HashSet<Vector2Int>();

            for (int y = 0; y < level.gridHeight; y++)
            {
                for (int x = 0; x < level.gridWidth; x++)
                {
                    Vector2Int start = new Vector2Int(x, y);
                    if (visited.Contains(start)) continue;

                    CellData seed = level.GetCell(x, y);
                    if (seed.cellType != CellType.ExitGate && seed.cellType != CellType.HalfExitGate)
                        continue;

                    var group = new List<Vector2Int>();
                    var queue = new Queue<Vector2Int>();
                    queue.Enqueue(start);
                    visited.Add(start);

                    while (queue.Count > 0)
                    {
                        Vector2Int cur = queue.Dequeue();
                        group.Add(cur);

                        Vector2Int[] neighbors =
                        {
                            cur + Vector2Int.up,
                            cur + Vector2Int.down,
                            cur + Vector2Int.left,
                            cur + Vector2Int.right
                        };

                        for (int n = 0; n < neighbors.Length; n++)
                        {
                            Vector2Int nb = neighbors[n];
                            if (visited.Contains(nb) || !level.IsInsideGrid(nb.x, nb.y))
                                continue;

                            CellData other = level.GetCell(nb.x, nb.y);
                            if (other.cellType != seed.cellType) continue;
                            if (other.exitDirection != seed.exitDirection) continue;
                            if (other.gateColorType != seed.gateColorType) continue;

                            visited.Add(nb);
                            queue.Enqueue(nb);
                        }
                    }

                    if (group.Count > 0)
                        groups.Add(group);
                }
            }

            return groups;
        }

        /// <summary>
        /// Призначає механіку заморожених блоків (Frozen Pieces) на деталі рівня.
        /// Гарантує, що принаймні 2 деталі залишаються вільними для стартового ходу.
        /// </summary>
        private static void ApplyFrozenPieces(LevelData level, GenerationSettings settings, System.Random rng)
        {
            if (level == null || level.pieces == null || level.pieces.Count <= 2) return;

            // Скидаємо заморозку для всіх деталей
            for (int i = 0; i < level.pieces.Count; i++)
            {
                level.pieces[i].freezeCount = 0;
            }

            if (!settings.allowFrozenPieces) return;

            int totalPieces = level.pieces.Count;
            int maxCanFreeze = Mathf.Max(1, totalPieces - 2);
            int desiredFreeze = settings.frozenPieceCount > 0 ? settings.frozenPieceCount : 1;
            int piecesToFreeze = Mathf.Clamp(desiredFreeze, 1, maxCanFreeze);

            // Кандидати: обираємо серед деталей з індексами 1..(totalPieces - 1)
            // (Ніколи не заморожуємо деталь 0 для збереження початкового розв'язку)
            // Рухомі бар'єри теж можуть бути замороженими.
            List<int> candidateIndices = new List<int>();
            for (int i = 1; i < totalPieces; i++)
            {
                if (level.pieces[i] != null)
                    candidateIndices.Add(i);
            }
            ShuffleList(candidateIndices, rng);

            int maxFreezeLimit = Mathf.Clamp(settings.maxFreezeCount, 1, totalPieces - 2);
            int frozenAssigned = 0;

            for (int k = 0; k < candidateIndices.Count && frozenAssigned < piecesToFreeze; k++)
            {
                int pIdx = candidateIndices[k];
                var piece = level.pieces[pIdx];

                int count;
                if (frozenAssigned == 0)
                {
                    count = (maxFreezeLimit > 1) ? rng.Next(1, maxFreezeLimit + 1) : 1;
                }
                else
                {
                    count = (maxFreezeLimit >= 2) ? rng.Next(2, maxFreezeLimit + 1) : 1;
                }

                piece.freezeCount = count;
                frozenAssigned++;
            }
        }

        private static bool BuildLevelWithReverseSolver(
            LevelData level,
            GenerationSettings settings,
            List<LegoShapeDefinition> shapePool,
            System.Random rng,
            out Vector2Int[] targetGateOrigins,
            out List<string> reverseSolutionTrace,
            int scrambleStepsOverride = -1)
        {
            targetGateOrigins = null;
            reverseSolutionTrace = new List<string>();
            LastBuildAbortReason = "";
            int retries = settings != null && (settings.targetMinMoves >= 25 || settings.brutalFeel
                || settings.difficultyTier == DifficultyTier.Nightmare
                || settings.difficultyTier == DifficultyTier.Custom)
                ? 4
                : 2;

            for (int retry = 0; retry < retries; retry++)
            {
                if (GenerationBudgetExpired(out _))
                    return false;

                GenerationSettings attemptSettings = CloneSettings(settings);
                if (retry > 0 && attemptSettings.archetype == BoardArchetype.SwitchbackLabyrinth)
                    attemptSettings.archetype = retry % 2 == 0
                        ? BoardArchetype.CorridorMaze
                        : BoardArchetype.ChokepointChambers;
                if (retry >= 2)
                    attemptSettings.obstacleCount = Mathf.Max(0, attemptSettings.obstacleCount - 2);

                if (TryBuildLevelWithReverseSolver(
                        level, attemptSettings, shapePool, rng,
                        out targetGateOrigins, out reverseSolutionTrace, scrambleStepsOverride))
                    return true;

                level.pieces = new List<LegoPieceData>();
            }

            return false;
        }

        private static bool TryBuildLevelWithReverseSolver(
            LevelData level,
            GenerationSettings settings,
            List<LegoShapeDefinition> shapePool,
            System.Random rng,
            out Vector2Int[] targetGateOrigins,
            out List<string> reverseSolutionTrace,
            int scrambleStepsOverride = -1)
        {
            reverseSolutionTrace = new List<string>();
            var stepTrace = new List<GeneratorStepTrace>();
            int W = settings.gridWidth;
            int H = settings.gridHeight;
            // Силуетні архетипи потребують прямокутного аспекту (не квадрат).
            AdjustAspectForArchetype(settings.archetype, ref W, ref H);
            if (level.gridWidth != W || level.gridHeight != H)
            {
                level.gridWidth = W;
                level.gridHeight = H;
                level.EnsureGridCapacity();
            }

            int count = Mathf.Clamp(settings.pieceCount, 1, 16);
            targetGateOrigins = new Vector2Int[count];
            int scrambleSteps = scrambleStepsOverride > 0 ? scrambleStepsOverride : settings.scrambleSteps;
            bool preferBulkierShapes = settings.useShape1x1
                || CountEnabledShapes(settings) >= 5
                || settings.targetMinMoves >= 10;

            // КРОК 1: Створення периметра з ПРАВИЛЬНИМИ орієнтаціями Inward (до центру поля)
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    Vector2Int pos = new Vector2Int(x, y);

                    // 4 КУТКИ (QuarterObstacle):
                    if (x == 0 && y == 0) // Bottom-Left: зміщення (+X, +Z) => ExitDirection.Up
                    {
                        level.SetCell(x, y, new CellData(pos, CellType.QuarterObstacle) { exitDirection = ExitDirection.Up });
                    }
                    else if (x == W - 1 && y == 0) // Bottom-Right: зміщення (-X, +Z) => ExitDirection.Left
                    {
                        level.SetCell(x, y, new CellData(pos, CellType.QuarterObstacle) { exitDirection = ExitDirection.Left });
                    }
                    else if (x == 0 && y == H - 1) // Top-Left: зміщення (+X, -Z) => ExitDirection.Right
                    {
                        level.SetCell(x, y, new CellData(pos, CellType.QuarterObstacle) { exitDirection = ExitDirection.Right });
                    }
                    else if (x == W - 1 && y == H - 1) // Top-Right: зміщення (-X, -Z) => ExitDirection.Down
                    {
                        level.SetCell(x, y, new CellData(pos, CellType.QuarterObstacle) { exitDirection = ExitDirection.Down });
                    }
                    // 4 СТІНИ (HalfObstacle):
                    else if (y == 0) // Нижня стіна: зміщення вгору до поля (+Z) => ExitDirection.Up
                    {
                        level.SetCell(x, y, new CellData(pos, CellType.HalfObstacle) { exitDirection = ExitDirection.Up });
                    }
                    else if (y == H - 1) // Верхня стіна: зміщення вниз до поля (-Z) => ExitDirection.Down
                    {
                        level.SetCell(x, y, new CellData(pos, CellType.HalfObstacle) { exitDirection = ExitDirection.Down });
                    }
                    else if (x == 0) // Ліва стіна: зміщення вправо до поля (+X) => ExitDirection.Right
                    {
                        level.SetCell(x, y, new CellData(pos, CellType.HalfObstacle) { exitDirection = ExitDirection.Right });
                    }
                    else if (x == W - 1) // Права стіна: зміщення вліво до поля (-X) => ExitDirection.Left
                    {
                        level.SetCell(x, y, new CellData(pos, CellType.HalfObstacle) { exitDirection = ExitDirection.Left });
                    }
                    // ІГРОВЕ ПОЛЕ:
                    else
                    {
                        level.SetCell(x, y, new CellData(pos, CellType.Walkable));
                    }
                }
            }

            // КРОК 2: Застосування архетипу поля (включно з силуетами Empty) та додаткових перешкод
            ApplyArchetypeToGrid(level, settings.archetype, rng);
            if (settings.allowObstacles && settings.obstacleCount > 0)
            {
                int currentObs = CountObstacles(level);
                int needed = Mathf.Max(0, settings.obstacleCount - currentObs);
                if (needed > 0)
                {
                    PlaceAdditionalObstacles(level, needed, rng);
                }
            }

            // КРОК 3: Підготовка деталей та обмежень руху (Sliders)
            List<MoveRestriction> restrictions = new List<MoveRestriction>();

            if (settings.difficultyTier == DifficultyTier.Nightmare || settings.brutalFeel)
            {
                // Мінімум Free-риштування (~15–20%), решта одразу слайдери ↔/↕.
                int freeScaffold = settings.allowFreeMove ? Mathf.Max(1, count / 6) : 0;
                for (int i = 0; i < count; i++)
                {
                    if (i < freeScaffold)
                        restrictions.Add(MoveRestriction.Free);
                    else
                        restrictions.Add(i % 2 == 0 ? MoveRestriction.HorizontalOnly : MoveRestriction.VerticalOnly);
                }
            }
            else if (settings.difficultyTier == DifficultyTier.Expert && settings.allowHorizontalOnly && settings.allowVerticalOnly)
            {
                // Експерт: майже всі слайдери, максимум 1 Free-ключ.
                for (int i = 0; i < count; i++)
                {
                    if (i == 0 && settings.allowFreeMove)
                        restrictions.Add(MoveRestriction.Free);
                    else
                        restrictions.Add(i % 2 == 0 ? MoveRestriction.HorizontalOnly : MoveRestriction.VerticalOnly);
                }
            }
            else if (settings.difficultyTier == DifficultyTier.VeryHard && settings.allowHorizontalOnly && settings.allowVerticalOnly)
            {
                // Для Дуже складно: 90% слайдери (максимум 1 Free або всі слайдери)
                for (int i = 0; i < count; i++)
                {
                    if (i == 0 && settings.allowFreeMove)
                        restrictions.Add(MoveRestriction.Free);
                    else
                        restrictions.Add(i % 2 == 0 ? MoveRestriction.HorizontalOnly : MoveRestriction.VerticalOnly);
                }
            }
            else if (settings.difficultyTier == DifficultyTier.Hard && settings.allowHorizontalOnly && settings.allowVerticalOnly)
            {
                // Для Складно: 75% слайдери
                for (int i = 0; i < count; i++)
                {
                    if (i < 2 && settings.allowFreeMove)
                        restrictions.Add(MoveRestriction.Free);
                    else
                        restrictions.Add(i % 2 == 0 ? MoveRestriction.HorizontalOnly : MoveRestriction.VerticalOnly);
                }
            }
            else if (settings.difficultyTier == DifficultyTier.Medium && settings.allowHorizontalOnly && settings.allowVerticalOnly)
            {
                // Для Середньо: 55% слайдери
                for (int i = 0; i < count; i++)
                {
                    if (i < 3 && settings.allowFreeMove)
                        restrictions.Add(MoveRestriction.Free);
                    else
                        restrictions.Add(i % 2 == 0 ? MoveRestriction.HorizontalOnly : MoveRestriction.VerticalOnly);
                }
            }
            else if (settings.difficultyTier == DifficultyTier.Custom)
            {
                // Custom: якщо увімкнені і Free, і слайдери — частіше слайдери (інакше рівні стають занадто легкими).
                var sliderRestrictions = new List<MoveRestriction>();
                if (settings.allowHorizontalOnly) sliderRestrictions.Add(MoveRestriction.HorizontalOnly);
                if (settings.allowVerticalOnly) sliderRestrictions.Add(MoveRestriction.VerticalOnly);

                bool hasFree = settings.allowFreeMove;
                if (!hasFree && sliderRestrictions.Count == 0)
                    sliderRestrictions.Add(MoveRestriction.Free);

                for (int i = 0; i < count; i++)
                {
                    if (hasFree && sliderRestrictions.Count > 0)
                    {
                        // ~65% слайдери, ~35% Free — тримає контроль без повної втрати Free.
                        if (rng.NextDouble() < 0.65)
                            restrictions.Add(sliderRestrictions[rng.Next(sliderRestrictions.Count)]);
                        else
                            restrictions.Add(MoveRestriction.Free);
                    }
                    else if (sliderRestrictions.Count > 0)
                    {
                        restrictions.Add(sliderRestrictions[rng.Next(sliderRestrictions.Count)]);
                    }
                    else
                    {
                        restrictions.Add(MoveRestriction.Free);
                    }
                }
            }
            else
            {
                // Загальний fallback для нестандартних комбінацій
                double sliderProbability = !settings.allowFreeMove ? 1.0 : 0.6;
                for (int i = 0; i < count; i++)
                {
                    if (settings.allowFreeMove && rng.NextDouble() >= sliderProbability)
                    {
                        restrictions.Add(MoveRestriction.Free);
                    }
                    else
                    {
                        if (settings.allowHorizontalOnly && settings.allowVerticalOnly)
                            restrictions.Add(i % 2 == 0 ? MoveRestriction.HorizontalOnly : MoveRestriction.VerticalOnly);
                        else if (settings.allowHorizontalOnly)
                            restrictions.Add(MoveRestriction.HorizontalOnly);
                        else if (settings.allowVerticalOnly)
                            restrictions.Add(MoveRestriction.VerticalOnly);
                        else
                            restrictions.Add(MoveRestriction.Free);
                    }
                }
            }

            List<BlockColorType> colors = (settings.allowedColors != null && settings.allowedColors.Count > 0)
                ? new List<BlockColorType>(settings.allowedColors)
                : new List<BlockColorType> { BlockColorType.Red, BlockColorType.Yellow, BlockColorType.Blue, BlockColorType.Green, BlockColorType.Purple, BlockColorType.Orange };

            // КРОК 4: Послідовна реверсивна вставка деталей (Sequential Reverse Insertion)
            // Кожна деталь входить через свої ворота на периметрі, зсувається вглиб і робить міні-скрембл
            Dictionary<ExitDirection, HashSet<int>> borderUsed = new Dictionary<ExitDirection, HashSet<int>>
            {
                { ExitDirection.Down, new HashSet<int>() },
                { ExitDirection.Up, new HashSet<int>() },
                { ExitDirection.Left, new HashSet<int>() },
                { ExitDirection.Right, new HashSet<int>() }
            };

            List<LegoPieceData> pieceList = new List<LegoPieceData>();
            ExitDirection[] allSides = { ExitDirection.Down, ExitDirection.Up, ExitDirection.Left, ExitDirection.Right };

            for (int i = 0; i < count; i++)
            {
                if (GenerationBudgetExpired(out _))
                    return false;
                var restriction = restrictions[i];
                bool placed = false;

                for (int shapeTry = 0; shapeTry < 60 && !placed; shapeTry++)
                {
                    if ((shapeTry & 7) == 0 && GenerationBudgetExpired(out _))
                        return false;
                    var shape = PickShapeWeighted(shapePool, rng, preferBulkierShapes);
                    int rot = rng.Next(4);
                    var offsets = shape.GetRotatedOffsets(rot);
                    Vector2Int bounds = shape.GetRotatedBounds(rot);

                    List<ExitDirection> candidateSides = new List<ExitDirection>();
                    if (restriction == MoveRestriction.VerticalOnly)
                    {
                        candidateSides.Add(ExitDirection.Down);
                        candidateSides.Add(ExitDirection.Up);
                    }
                    else if (restriction == MoveRestriction.HorizontalOnly)
                    {
                        candidateSides.Add(ExitDirection.Left);
                        candidateSides.Add(ExitDirection.Right);
                    }
                    else
                    {
                        candidateSides.AddRange(allSides);
                    }

                    ShuffleList(candidateSides, rng);

                    foreach (var side in candidateSides)
                    {
                        if (!TryGetExitEdge(offsets, side, out int crossMin, out int edgeLen, out int edgeDepth))
                            continue;

                        bool isHorizontalGate = (side == ExitDirection.Down || side == ExitDirection.Up);
                        int gateLen = edgeLen;
                        int borderLength = isHorizontalGate ? W : H;
                        int maxStart = (borderLength - 1) - gateLen;
                        if (maxStart < 1) continue;

                        List<int> validGateStarts = new List<int>();
                        for (int g = 1; g <= maxStart; g++)
                        {
                            bool borderOverlap = false;
                            for (int gx = g; gx < g + gateLen; gx++)
                            {
                                if (borderUsed[side].Contains(gx))
                                {
                                    borderOverlap = true;
                                    break;
                                }

                                // Silhouette boards: skip Empty perimeter (carved mid-sides).
                                Vector2Int borderPos = side switch
                                {
                                    ExitDirection.Down => new Vector2Int(gx, 0),
                                    ExitDirection.Up => new Vector2Int(gx, H - 1),
                                    ExitDirection.Left => new Vector2Int(0, gx),
                                    _ => new Vector2Int(W - 1, gx)
                                };
                                CellType borderType = level.GetCell(borderPos.x, borderPos.y).cellType;
                                if (borderType == CellType.Empty || borderType == CellType.Obstacle)
                                {
                                    borderOverlap = true;
                                    break;
                                }
                            }
                            if (!borderOverlap)
                            {
                                // Перевірка Runway: чи вільний прохід під деталь від воріт
                                int inwardDepth = isHorizontalGate ? bounds.y : bounds.x;
                                bool runwayBlocked = false;
                                for (int gx = g; gx < g + gateLen && !runwayBlocked; gx++)
                                {
                                    for (int step = 1; step <= inwardDepth + 1 && !runwayBlocked; step++)
                                    {
                                        Vector2Int checkPos = side switch
                                        {
                                            ExitDirection.Down => new Vector2Int(gx, step),
                                            ExitDirection.Up => new Vector2Int(gx, H - 1 - step),
                                            ExitDirection.Left => new Vector2Int(step, gx),
                                            _ => new Vector2Int(W - 1 - step, gx)
                                        };
                                        if (checkPos.x >= 0 && checkPos.x < W && checkPos.y >= 0 && checkPos.y < H)
                                        {
                                            CellType ct = level.GetCell(checkPos.x, checkPos.y).cellType;
                                            if (ct != CellType.Walkable)
                                                runwayBlocked = true;
                                        }
                                    }
                                }
                                if (!runwayBlocked) validGateStarts.Add(g);
                            }
                        }

                        if (validGateStarts.Count == 0) continue;
                        ShuffleList(validGateStarts, rng);

                        foreach (int g in validGateStarts)
                        {
                            Vector2Int entranceOrigin = side switch
                            {
                                ExitDirection.Down => new Vector2Int(g - crossMin, 1 - edgeDepth),
                                ExitDirection.Up => new Vector2Int(g - crossMin, (H - 2) - edgeDepth),
                                ExitDirection.Left => new Vector2Int(1 - edgeDepth, g - crossMin),
                                _ => new Vector2Int((W - 2) - edgeDepth, g - crossMin)
                            };

                            if (CanFitAt(level, shape, rot, entranceOrigin, pieceList))
                            {
                                BlockColorType color = colors[i % colors.Count];
                                BlockColorType gateColor = (settings.allowUniversalGates && rng.NextDouble() < 0.15)
                                    ? BlockColorType.Universal
                                    : color;

                                for (int gx = g; gx < g + gateLen; gx++)
                                {
                                    borderUsed[side].Add(gx);
                                    Vector2Int gatePos = side switch
                                    {
                                        ExitDirection.Down => new Vector2Int(gx, 0),
                                        ExitDirection.Up => new Vector2Int(gx, H - 1),
                                        ExitDirection.Left => new Vector2Int(0, gx),
                                        _ => new Vector2Int(W - 1, gx)
                                    };

                                    int alignment = side switch
                                    {
                                        ExitDirection.Down => 0, // Top half (▀) -> offset +Z
                                        ExitDirection.Up => 1,   // Bottom half (▄) -> offset -Z
                                        ExitDirection.Right => 2,// Left half (▌) -> offset -X
                                        ExitDirection.Left => 3, // Right half (▐) -> offset +X
                                        _ => 0
                                    };

                                    var gateCell = new CellData(gatePos, CellType.HalfExitGate)
                                    {
                                        exitDirection = side,
                                        gateColorType = gateColor,
                                        gateAlignment = alignment
                                    };
                                    level.SetCell(gatePos.x, gatePos.y, gateCell);
                                }

                                var newPiece = new LegoPieceData
                                {
                                    pieceId = $"Piece_{i + 1}",
                                    shape = shape,
                                    rotationSteps = rot,
                                    originPosition = entranceOrigin,
                                    colorType = color,
                                    moveRestriction = restriction,
                                    isRequiredForWin = true
                                };
                                pieceList.Add(newPiece);
                                targetGateOrigins[i] = entranceOrigin;
                                stepTrace.Add(new GeneratorStepTrace { pieceIdx = i, fromPos = entranceOrigin, toPos = entranceOrigin, isEntrance = true });

                                // Зсуваємо щойно додану деталь вглиб поля від воріт.
                                // Один записаний слайд: зворотний шлях має зупинитися на першій клітинці авто-виходу.
                                Vector2Int inwardDir = side switch
                                {
                                    ExitDirection.Down => Vector2Int.up,
                                    ExitDirection.Up => Vector2Int.down,
                                    ExitDirection.Left => Vector2Int.right,
                                    _ => Vector2Int.left
                                };

                                Vector2Int inwardOrigin = entranceOrigin;
                                int maxInward = Mathf.Max(W, H);
                                for (int d = 1; d <= maxInward; d++)
                                {
                                    Vector2Int testPos = inwardOrigin + inwardDir;
                                    if (!CanFitAt(level, newPiece.shape, newPiece.rotationSteps, testPos, pieceList, newPiece))
                                        break;
                                    inwardOrigin = testPos;
                                    newPiece.originPosition = inwardOrigin;
                                    level.pieces = pieceList;
                                    if (!CanPieceExitAnywhereImmediate(level, newPiece))
                                        break;
                                }

                                level.pieces = pieceList;
                                if (inwardOrigin == entranceOrigin || CanPieceExitAnywhereImmediate(level, newPiece))
                                {
                                    pieceList.Remove(newPiece);
                                    level.pieces = pieceList;
                                    for (int gx = g; gx < g + gateLen; gx++)
                                    {
                                        borderUsed[side].Remove(gx);
                                        Vector2Int gatePos = side switch
                                        {
                                            ExitDirection.Down => new Vector2Int(gx, 0),
                                            ExitDirection.Up => new Vector2Int(gx, H - 1),
                                            ExitDirection.Left => new Vector2Int(0, gx),
                                            _ => new Vector2Int(W - 1, gx)
                                        };
                                        ExitDirection wallDir = side switch
                                        {
                                            ExitDirection.Down => ExitDirection.Up,
                                            ExitDirection.Up => ExitDirection.Down,
                                            ExitDirection.Left => ExitDirection.Right,
                                            _ => ExitDirection.Left
                                        };
                                        level.SetCell(gatePos.x, gatePos.y, new CellData(gatePos, CellType.HalfObstacle) { exitDirection = wallDir });
                                    }
                                    continue;
                                }

                                stepTrace.Add(new GeneratorStepTrace { pieceIdx = i, fromPos = entranceOrigin, toPos = inwardOrigin, isEntrance = false });

                                // Міні-скрембл для звільнення проходу під наступну деталь
                                ExecuteMiniScramble(level, pieceList, 25, rng, stepTrace);
                                if (GenerationBudgetExpired(out _))
                                    return false;
                                if (CountImmediateExits(level) > 0)
                                    return false;

                                placed = true;
                                break;
                            }
                        }

                        if (placed) break;
                    }
                }

                // Якщо деталь не вдалося розмістити - перезапуск спроби (ніяких зменшень кількості деталей!)
                if (!placed)
                {
                    return false;
                }
            }

            level.pieces = pieceList;

            // КРОК 5: Глибокий Scramble та усунення негайних виходів
            bool scrambleOk = ExecuteDeepReverseScramble(level, scrambleSteps, rng, targetGateOrigins, stepTrace);
            if (!scrambleOk) return false;

            reverseSolutionTrace = BuildReverseSolutionTrace(level, stepTrace);
            ReverseWitness witness = BuildStructuredWitness(level, stepTrace);
            if (!ReplayReverseWitness(level, witness, out string witnessReason, out _))
            {
                LastReverseWitness = witness;
                Debug.LogWarning("LegoLevelGenerator: reverse witness failed — " + witnessReason);
                return false;
            }
            LastReverseWitness = witness;
            return true;
        }

        /// <summary>
        /// Silhouette archetypes need a clear portrait/landscape aspect — bump the short side.
        /// </summary>
        private static void AdjustAspectForArchetype(BoardArchetype archetype, ref int W, ref int H)
        {
            switch (archetype)
            {
                case BoardArchetype.DumbbellVertical:
                case BoardArchetype.TwinChambers:
                    // Portrait: taller than wide.
                    if (H < W + 3) H = Mathf.Clamp(W + 4, 10, 16);
                    if (H < 11) H = 11;
                    if (W < 8) W = 8;
                    break;

                case BoardArchetype.DumbbellHorizontal:
                case BoardArchetype.WideGallery:
                    // Landscape: wider than tall.
                    if (W < H + 3) W = Mathf.Clamp(H + 4, 10, 14);
                    if (W < 10) W = 10;
                    if (H < 7) H = 7;
                    break;

                case BoardArchetype.ChokepointChambers:
                case BoardArchetype.CorridorMaze:
                    // Prefer mild portrait so chambers read as stacked rooms.
                    if (H <= W) H = Mathf.Clamp(W + 2, W + 1, 16);
                    break;
            }
        }

        private static void ApplyArchetypeToGrid(LevelData level, BoardArchetype archetype, System.Random rng)
        {
            int W = level.gridWidth;
            int H = level.gridHeight;

            void SetObs(int x, int y)
            {
                if (x < 0 || y < 0 || x >= W || y >= H) return;
                // Allow walls along silhouette edges (not only deep interior).
                CellType existing = level.GetCell(x, y).cellType;
                if (existing == CellType.Empty) return;
                if (existing == CellType.ExitGate || existing == CellType.HalfExitGate) return;
                level.SetCell(x, y, new CellData(new Vector2Int(x, y), CellType.Obstacle));
            }

            void SetEmpty(int x, int y)
            {
                if (x < 0 || y < 0 || x >= W || y >= H) return;
                level.SetCell(x, y, new CellData(new Vector2Int(x, y), CellType.Empty));
            }

            switch (archetype)
            {
                case BoardArchetype.CenterPillar:
                {
                    int cx = W / 2;
                    int cy = H / 2;
                    SetObs(cx - 1, cy);
                    SetObs(cx, cy);
                    SetObs(cx - 1, cy - 1);
                    SetObs(cx, cy - 1);
                    if (H >= 11)
                    {
                        SetObs(cx - 1, cy + 1);
                        SetObs(cx, cy + 1);
                    }
                    break;
                }

                case BoardArchetype.ChokepointChambers:
                {
                    int midY = H / 2;
                    int door1 = Mathf.Clamp(W / 3, 2, W - 3);
                    int door2 = Mathf.Clamp(W - 1 - (W / 3), 2, W - 3);
                    for (int x = 2; x <= W - 3; x++)
                    {
                        if (x != door1 && x != door2)
                            SetObs(x, midY);
                    }
                    break;
                }

                case BoardArchetype.CorridorMaze:
                {
                    int y1 = Mathf.Clamp(H / 3, 2, H - 3);
                    int y2 = Mathf.Clamp(H - 1 - (H / 3), 2, H - 3);
                    for (int x = 2; x <= W - 4; x++) SetObs(x, y1);
                    for (int x = 3; x <= W - 3; x++) SetObs(x, y2);
                    break;
                }

                case BoardArchetype.Alcoves:
                {
                    int midX = W / 2;
                    int midY = H / 2;
                    SetObs(3, 3);
                    SetObs(3, 4);
                    SetObs(W - 4, H - 4);
                    SetObs(W - 4, H - 5);
                    if (W >= 10 && H >= 11)
                        SetObs(midX, midY);
                    break;
                }

                case BoardArchetype.FortressVault:
                {
                    SetObs(2, 2); SetObs(3, 2); SetObs(2, 3);
                    SetObs(W - 3, 2); SetObs(W - 4, 2); SetObs(W - 3, 3);
                    SetObs(2, H - 3); SetObs(3, H - 3); SetObs(2, H - 4);
                    SetObs(W - 3, H - 3); SetObs(W - 4, H - 3); SetObs(W - 3, H - 4);
                    break;
                }

                case BoardArchetype.SwitchbackLabyrinth:
                {
                    int midX = W / 2;
                    int midY = H / 2;
                    SetObs(2, midY);
                    SetObs(3, midY);
                    SetObs(W - 3, midY);
                    SetObs(W - 4, midY);
                    SetObs(midX, 2);
                    SetObs(midX, H - 3);
                    break;
                }

                case BoardArchetype.AsymmetricIslands:
                {
                    int rx1 = rng.Next(2, Mathf.Max(3, W / 2 - 1));
                    int ry1 = rng.Next(2, Mathf.Max(3, H / 2 - 1));
                    int rx2 = rng.Next(Mathf.Min(W - 4, W / 2 + 1), W - 2);
                    int ry2 = rng.Next(Mathf.Min(H - 4, H / 2 + 1), H - 2);
                    SetObs(rx1, ry1);
                    SetObs(rx1 + 1, ry1);
                    SetObs(rx2, ry2);
                    SetObs(rx2, ry2 - 1);
                    SetObs(W / 2, H / 2);
                    break;
                }

                case BoardArchetype.DumbbellVertical:
                {
                    // I-beam silhouette: wide top/bottom chambers, narrow mid corridor.
                    int corridorW = (W >= 10) ? 3 : 2;
                    int midX0 = (W - corridorW) / 2;
                    int midX1 = midX0 + corridorW - 1;
                    int wallL = midX0 - 1;
                    int wallR = midX1 + 1;
                    int roomH = Mathf.Clamp(H / 4, 3, 5);
                    int midY0 = roomH;
                    int midY1 = H - 1 - roomH;

                    // Carve outside the wall columns so lining obstacles still land on Walkable.
                    for (int y = midY0; y <= midY1; y++)
                    {
                        for (int x = 0; x < W; x++)
                        {
                            if (x < wallL || x > wallR)
                                SetEmpty(x, y);
                        }
                    }

                    for (int y = midY0; y <= midY1; y++)
                    {
                        if (wallL >= 0) SetObs(wallL, y);
                        if (wallR < W) SetObs(wallR, y);
                    }
                    break;
                }

                case BoardArchetype.DumbbellHorizontal:
                {
                    // H-beam silhouette: wide left/right chambers, narrow horizontal corridor.
                    int corridorH = (H >= 9) ? 3 : 2;
                    int midY0 = (H - corridorH) / 2;
                    int midY1 = midY0 + corridorH - 1;
                    int wallB = midY0 - 1;
                    int wallT = midY1 + 1;
                    int roomW = Mathf.Clamp(W / 4, 3, 5);
                    int midX0 = roomW;
                    int midX1 = W - 1 - roomW;

                    for (int x = midX0; x <= midX1; x++)
                    {
                        for (int y = 0; y < H; y++)
                        {
                            if (y < wallB || y > wallT)
                                SetEmpty(x, y);
                        }
                    }

                    for (int x = midX0; x <= midX1; x++)
                    {
                        if (wallB >= 0) SetObs(x, wallB);
                        if (wallT < H) SetObs(x, wallT);
                    }
                    break;
                }

                case BoardArchetype.WideGallery:
                {
                    // Landscape open hall with side buttress columns — reads as a wide rectangle.
                    int colY0 = 2;
                    int colY1 = H - 3;
                    for (int y = colY0; y <= colY1; y++)
                    {
                        SetObs(2, y);
                        SetObs(W - 3, y);
                    }
                    // Leave gaps so pieces can still circulate.
                    int gap = Mathf.Clamp(H / 2, colY0, colY1);
                    level.SetCell(2, gap, new CellData(new Vector2Int(2, gap), CellType.Walkable));
                    level.SetCell(W - 3, gap, new CellData(new Vector2Int(W - 3, gap), CellType.Walkable));
                    if (W >= 12)
                    {
                        SetObs(W / 2, 2);
                        SetObs(W / 2, H - 3);
                    }
                    break;
                }

                case BoardArchetype.TwinChambers:
                {
                    // Two vertical towers linked by a mid bridge (cut center left/right as Empty).
                    int towerW = Mathf.Clamp(W / 3, 3, 4);
                    int bridgeH = (H >= 12) ? 3 : 2;
                    int bridgeY0 = (H - bridgeH) / 2;
                    int bridgeY1 = bridgeY0 + bridgeH - 1;
                    int wallB = bridgeY0 - 1;
                    int wallT = bridgeY1 + 1;
                    int leftMax = towerW;
                    int rightMin = W - 1 - towerW;

                    // Keep bridge + wall rows solid; carve only the voids above/below.
                    for (int y = 0; y < H; y++)
                    {
                        bool keepRow = y >= wallB && y <= wallT;
                        if (keepRow) continue;
                        for (int x = leftMax + 1; x < rightMin; x++)
                            SetEmpty(x, y);
                    }

                    for (int x = leftMax; x <= rightMin; x++)
                    {
                        if (wallB >= 0) SetObs(x, wallB);
                        if (wallT < H) SetObs(x, wallT);
                    }
                    for (int y = bridgeY0; y <= bridgeY1; y++)
                    {
                        for (int x = leftMax + 1; x < rightMin; x++)
                            level.SetCell(x, y, new CellData(new Vector2Int(x, y), CellType.Walkable));
                    }
                    break;
                }

                default:
                    // StandardArena: класична відкрита арена з парою розсікаючих блоків
                    SetObs(W / 3, H / 3);
                    SetObs(W - 1 - (W / 3), H - 1 - (H / 3));
                    break;
            }
        }

        private static bool ExecuteDeepReverseScramble(
            LevelData level,
            int totalSteps,
            System.Random rng,
            Vector2Int[] targetGateOrigins,
            List<GeneratorStepTrace> trace = null)
        {
            int W = level.gridWidth;
            int H = level.gridHeight;
            int piecesCount = level.pieces.Count;
            if (piecesCount == 0) return false;

            Vector2Int[] dirs = new Vector2Int[]
            {
                Vector2Int.up,
                Vector2Int.down,
                Vector2Int.left,
                Vector2Int.right
            };

            if (CountImmediateExits(level) > 0)
                return false;

            for (int step = 0; step < totalSteps; step++)
            {
                if ((step & 7) == 0 && GenerationBudgetExpired(out _))
                    return false;
                if (CountImmediateExits(level) > 0)
                    return false;
                int pIndex = rng.Next(piecesCount);
                var p = level.pieces[pIndex];

                Vector2Int gateOrigin = (targetGateOrigins != null && pIndex < targetGateOrigins.Length)
                    ? targetGateOrigins[pIndex]
                    : p.originPosition;

                Vector2Int awayFromGate = Vector2Int.zero;
                if (gateOrigin.y == 1) awayFromGate = Vector2Int.up;
                else if (gateOrigin.y >= H - 3) awayFromGate = Vector2Int.down;
                else if (gateOrigin.x == 1) awayFromGate = Vector2Int.right;
                else if (gateOrigin.x >= W - 3) awayFromGate = Vector2Int.left;

                List<Vector2Int> validDirs = new List<Vector2Int>();
                if (p.moveRestriction == MoveRestriction.HorizontalOnly)
                {
                    validDirs.Add(Vector2Int.left);
                    validDirs.Add(Vector2Int.right);
                }
                else if (p.moveRestriction == MoveRestriction.VerticalOnly)
                {
                    validDirs.Add(Vector2Int.up);
                    validDirs.Add(Vector2Int.down);
                }
                else
                {
                    validDirs.AddRange(dirs);
                }

                if (awayFromGate != Vector2Int.zero && validDirs.Contains(awayFromGate) && rng.NextDouble() < 0.6)
                {
                    validDirs.Remove(awayFromGate);
                    validDirs.Insert(0, awayFromGate);
                }
                else
                {
                    ShuffleList(validDirs, rng);
                }

                foreach (var dir in validDirs)
                {
                    int maxDistance = (dir == Vector2Int.left || dir == Vector2Int.right) ? (W - 3) : (H - 3);
                    List<Vector2Int> validSteps = new List<Vector2Int>();

                    for (int dist = 1; dist <= maxDistance; dist++)
                    {
                        Vector2Int candidateOrigin = p.originPosition + dir * dist;
                        if (CanPieceFitAt(level, p, candidateOrigin)
                            && ConstructionSlideKeepsPiecesOnBoard(level, p, p.originPosition, candidateOrigin))
                        {
                            validSteps.Add(candidateOrigin);
                        }
                        else
                        {
                            break;
                        }
                    }

                    if (validSteps.Count > 0)
                    {
                        Vector2Int chosen = (validSteps.Count >= 2 && rng.NextDouble() < 0.7)
                            ? validSteps[validSteps.Count - 1]
                            : validSteps[rng.Next(validSteps.Count)];

                        Vector2Int previous = p.originPosition;
                        p.originPosition = chosen;
                        if (trace != null)
                        {
                            trace.Add(new GeneratorStepTrace { pieceIdx = pIndex, fromPos = previous, toPos = chosen, isEntrance = false });
                        }
                        break;
                    }
                }
            }

            // Корекція зі зсувом з клітинки авто-виходу ламає зворотний свідок:
            // runtime одразу прибирає деталь, і попередні ходи цієї деталі вже не відтворюються.
            return CountImmediateExits(level) == 0;
        }

        private static bool CanPieceExitAnywhereImmediate(LevelData level, LegoPieceData piece, Vector2Int origin, Vector2Int[] origins = null, bool[] exited = null, BlockColorType? colorOverride = null, int destroyEvents = 0, MoveRestriction? restrictionOverride = null)
        {
            Vector2Int[] dirs = new Vector2Int[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            MoveRestriction restriction = restrictionOverride ?? piece.moveRestriction;
            foreach (var dir in dirs)
            {
                if (restriction == MoveRestriction.HorizontalOnly && (dir == Vector2Int.up || dir == Vector2Int.down))
                    continue;
                if (restriction == MoveRestriction.VerticalOnly && (dir == Vector2Int.left || dir == Vector2Int.right))
                    continue;

                if (CanExitImmediately(level, piece, origin, dir, origins, exited, colorOverride, destroyEvents))
                    return true;
            }
            return false;
        }

        private static bool CanPieceExitAnywhereImmediate(LevelData level, LegoPieceData piece)
        {
            return CanPieceExitAnywhereImmediate(level, piece, piece.originPosition);
        }

        private static int CountImmediateExits(LevelData level)
        {
            int count = 0;
            if (level.pieces == null) return 0;
            foreach (var p in level.pieces)
            {
                if (p == null || p.isMovableBarrier) continue;
                if (CanPieceExitAnywhereImmediate(level, p))
                    count++;
            }
            return count;
        }

        /// <summary>
        /// Скільки деталей стоять у радіусі radius (Manhattan) від воріт свого кольору.
        /// Такі деталі видно як «вихід прямо тут» і рівень стає тривіальним.
        /// </summary>
        private static int CountPiecesNearMatchingGate(LevelData level, int radius)
        {
            if (level?.pieces == null) return 0;

            var gates = new List<(Vector2Int pos, BlockColorType color)>();
            for (int y = 0; y < level.gridHeight; y++)
            {
                for (int x = 0; x < level.gridWidth; x++)
                {
                    CellData cell = level.GetCell(x, y);
                    if (cell.cellType == CellType.ExitGate || cell.cellType == CellType.HalfExitGate)
                        gates.Add((new Vector2Int(x, y), cell.gateColorType));
                }
            }

            int near = 0;
            for (int i = 0; i < level.pieces.Count; i++)
            {
                var p = level.pieces[i];
                if (p == null || p.isMovableBarrier) continue;

                var offsets = p.GetOrientedOffsets();
                bool isNear = false;
                for (int g = 0; g < gates.Count && !isNear; g++)
                {
                    if (gates[g].color != BlockColorType.Universal && gates[g].color != p.colorType) continue;
                    for (int k = 0; k < offsets.Count && !isNear; k++)
                    {
                        Vector2Int c = p.originPosition + offsets[k];
                        int dist = Math.Abs(c.x - gates[g].pos.x) + Math.Abs(c.y - gates[g].pos.y);
                        if (dist <= radius) isNear = true;
                    }
                }
                if (isNear) near++;
            }
            return near;
        }

        private static bool CanExitImmediately(LevelData level, LegoPieceData piece, Vector2Int origin, Vector2Int dir, Vector2Int[] origins = null, bool[] exited = null, BlockColorType? colorOverride = null, int destroyEvents = 0)
        {
            if (piece == null || piece.shape == null || piece.isMovableBarrier) return false;

            int W = level.gridWidth;
            int H = level.gridHeight;
            var offsets = piece.GetOrientedOffsets();
            BlockColorType effectiveColor = colorOverride ?? piece.colorType;

            ExitDirection expectedExitDir = (dir == Vector2Int.up) ? ExitDirection.Up
                : (dir == Vector2Int.down) ? ExitDirection.Down
                : (dir == Vector2Int.left) ? ExitDirection.Left
                : ExitDirection.Right;

            HashSet<int> borderCoords = new HashSet<int>();
            int extremeCoord = (dir == Vector2Int.up || dir == Vector2Int.right) ? int.MinValue : int.MaxValue;

            for (int k = 0; k < offsets.Count; k++)
            {
                Vector2Int cell = origin + offsets[k];
                bool towardMin = dir == Vector2Int.down || dir == Vector2Int.left;
                int depth = (dir == Vector2Int.down || dir == Vector2Int.up) ? cell.y : cell.x;

                if (towardMin)
                {
                    if (depth < extremeCoord) extremeCoord = depth;
                }
                else if (depth > extremeCoord)
                {
                    extremeCoord = depth;
                }
            }

            for (int k = 0; k < offsets.Count; k++)
            {
                Vector2Int cell = origin + offsets[k];
                int depth = (dir == Vector2Int.down || dir == Vector2Int.up) ? cell.y : cell.x;
                if (depth != extremeCoord) continue;
                int cross = (dir == Vector2Int.down || dir == Vector2Int.up) ? cell.x : cell.y;
                borderCoords.Add(cross);
            }

            if (borderCoords.Count == 0)
                return false;

            if (dir == Vector2Int.down && extremeCoord != 1) return false;
            if (dir == Vector2Int.up && extremeCoord != H - 2) return false;
            if (dir == Vector2Int.left && extremeCoord != 1) return false;
            if (dir == Vector2Int.right && extremeCoord != W - 2) return false;

            CellData sampleGate = default;
            bool hasSample = false;
            foreach (int coord in borderCoords)
            {
                Vector2Int gatePos = dir == Vector2Int.down ? new Vector2Int(coord, 0)
                    : dir == Vector2Int.up ? new Vector2Int(coord, H - 1)
                    : dir == Vector2Int.left ? new Vector2Int(0, coord)
                    : new Vector2Int(W - 1, coord);

                CellData gateCell = level.GetCell(gatePos.x, gatePos.y);
                if (gateCell.cellType != CellType.HalfExitGate && gateCell.cellType != CellType.ExitGate)
                    return false;
                if (gateCell.exitDirection != expectedExitDir)
                    return false;
                if (gateCell.gateColorType != BlockColorType.Universal && gateCell.gateColorType != effectiveColor)
                    return false;
                if (gateCell.freezeCount > destroyEvents)
                    return false;

                if (!hasSample)
                {
                    sampleGate = gateCell;
                    hasSample = true;
                }
            }

            if (!hasSample) return false;

            // Уся ширина або висота блока має лежати всередині воріт. Отвір може бути довшим.
            bool alongX = dir == Vector2Int.down || dir == Vector2Int.up;
            int line = dir == Vector2Int.down ? 0 : dir == Vector2Int.up ? H - 1 : dir == Vector2Int.left ? 0 : W - 1;
            int sampleCross = 0;
            foreach (int coord in borderCoords)
            {
                sampleCross = coord;
                break;
            }

            int min = sampleCross;
            int max = sampleCross;
            while (IsSameGeneratorGate(level, alongX, line, min - 1, sampleGate)) min--;
            while (IsSameGeneratorGate(level, alongX, line, max + 1, sampleGate)) max++;

            for (int k = 0; k < offsets.Count; k++)
            {
                Vector2Int cell = origin + offsets[k];
                int cross = alongX ? cell.x : cell.y;
                if (cross < min || cross > max) return false;
            }

            return GeneratorExitCorridorClear(level, piece, origin, offsets, dir, expectedExitDir, origins, exited, effectiveColor);
        }

        /// <summary>
        /// Виріз фігури не виходить крізь інші блоки: кожен стовпчик має дійти до воріт по порожніх клітинках.
        /// </summary>
        private static bool GeneratorExitCorridorClear(LevelData level, LegoPieceData self, Vector2Int origin, List<Vector2Int> offsets, Vector2Int dir, ExitDirection expectedExitDir, Vector2Int[] origins, bool[] exited, BlockColorType? colorOverride = null)
        {
            if (level == null || offsets == null || offsets.Count == 0) return false;

            BlockColorType matchColor = colorOverride ?? (self != null ? self.colorType : BlockColorType.Red);

            var own = new HashSet<Vector2Int>();
            for (int i = 0; i < offsets.Count; i++)
                own.Add(origin + offsets[i]);

            var blocked = new HashSet<Vector2Int>();
            if (level.pieces != null)
            {
                for (int p = 0; p < level.pieces.Count; p++)
                {
                    LegoPieceData other = level.pieces[p];
                    if (other == null || other == self || other.shape == null) continue;
                    if (exited != null && p < exited.Length && exited[p]) continue;
                    Vector2Int otherOrigin = (origins != null && p < origins.Length) ? origins[p] : other.originPosition;
                    List<Vector2Int> otherOffsets = other.GetOrientedOffsets();
                    for (int c = 0; c < otherOffsets.Count; c++)
                        blocked.Add(otherOrigin + otherOffsets[c]);
                }
            }

            int limit = Math.Max(level.gridWidth, level.gridHeight) + 2;
            for (int i = 0; i < offsets.Count; i++)
            {
                Vector2Int pos = origin + offsets[i] + dir;
                for (int guard = 0; guard < limit; guard++)
                {
                    if (!level.IsInsideGrid(pos.x, pos.y)) return false;
                    if (own.Contains(pos))
                    {
                        pos += dir;
                        continue;
                    }

                    if (blocked.Contains(pos)) return false;

                    CellData cell = level.GetCell(pos.x, pos.y);
                    bool isGate = cell.cellType == CellType.ExitGate || cell.cellType == CellType.HalfExitGate;
                    if (isGate)
                    {
                        if (cell.exitDirection != expectedExitDir) return false;
                        if (cell.gateColorType != BlockColorType.Universal && cell.gateColorType != matchColor)
                            return false;
                        break;
                    }

                    if (cell.cellType != CellType.Walkable)
                        return false;

                    pos += dir;
                }
            }

            return true;
        }

        /// <summary>
        /// Грань фігури, якою вона входить у ворота. Довжина виходу дорівнює цій грані, а не bounding box.
        /// </summary>
        private static bool TryGetExitEdge(List<Vector2Int> offsets, ExitDirection side, out int crossMin, out int edgeLen, out int edgeDepth)
        {
            crossMin = 0;
            edgeLen = 0;
            edgeDepth = 0;
            if (offsets == null || offsets.Count == 0) return false;

            bool horizontal = side == ExitDirection.Down || side == ExitDirection.Up;
            int extreme = (side == ExitDirection.Down || side == ExitDirection.Left) ? int.MaxValue : int.MinValue;
            for (int i = 0; i < offsets.Count; i++)
            {
                int depth = horizontal ? offsets[i].y : offsets[i].x;
                if (side == ExitDirection.Down || side == ExitDirection.Left)
                {
                    if (depth < extreme) extreme = depth;
                }
                else if (depth > extreme)
                {
                    extreme = depth;
                }
            }

            int minCross = int.MaxValue;
            int maxCross = int.MinValue;
            int count = 0;
            for (int i = 0; i < offsets.Count; i++)
            {
                int depth = horizontal ? offsets[i].y : offsets[i].x;
                if (depth != extreme) continue;
                int cross = horizontal ? offsets[i].x : offsets[i].y;
                if (cross < minCross) minCross = cross;
                if (cross > maxCross) maxCross = cross;
                count++;
            }

            edgeLen = maxCross - minCross + 1;
            if (count != edgeLen) return false;

            int shapeMin = int.MaxValue;
            int shapeMax = int.MinValue;
            for (int i = 0; i < offsets.Count; i++)
            {
                int cross = horizontal ? offsets[i].x : offsets[i].y;
                if (cross < shapeMin) shapeMin = cross;
                if (cross > shapeMax) shapeMax = cross;
            }

            // Ворота не вужчі за блок: ніс має покривати всю ширину фігури.
            if (minCross != shapeMin || maxCross != shapeMax) return false;

            crossMin = minCross;
            edgeDepth = extreme;
            return true;
        }

        private static bool IsSameGeneratorGate(LevelData level, bool alongX, int line, int cross, CellData gateCell)
        {
            int x = alongX ? cross : line;
            int y = alongX ? line : cross;
            if (!level.IsInsideGrid(x, y)) return false;

            CellData other = level.GetCell(x, y);
            bool isExit = other.cellType == CellType.ExitGate || other.cellType == CellType.HalfExitGate;
            return isExit
                && other.exitDirection == gateCell.exitDirection
                && other.gateColorType == gateCell.gateColorType;
        }

        private static bool CanPieceFitAt(LevelData level, LegoPieceData piece, Vector2Int newOrigin)
        {
            int W = level.gridWidth;
            int H = level.gridHeight;
            var offsets = piece.GetOrientedOffsets();

            for (int i = 0; i < offsets.Count; i++)
            {
                Vector2Int cell = newOrigin + offsets[i];
                if (cell.x < 1 || cell.x > W - 2 || cell.y < 1 || cell.y > H - 2)
                    return false;

                CellData cellData = level.GetCell(cell.x, cell.y);
                if (cellData.cellType != CellType.Walkable)
                    return false;

                foreach (var other in level.pieces)
                {
                    if (other == piece) continue;
                    var otherOffsets = other.GetOrientedOffsets();
                    for (int j = 0; j < otherOffsets.Count; j++)
                    {
                        if (cell == other.originPosition + otherOffsets[j])
                            return false;
                    }
                }
            }

            return true;
        }

        private static int CountObstacles(LevelData level)
        {
            if (level == null) return 0;
            int count = 0;
            for (int y = 0; y < level.gridHeight; y++)
            {
                for (int x = 0; x < level.gridWidth; x++)
                {
                    if (level.GetCell(x, y).cellType == CellType.Obstacle)
                        count++;
                }
            }
            return count;
        }

        private static void PlaceAdditionalObstacles(LevelData level, int count, System.Random rng)
        {
            int W = level.gridWidth;
            int H = level.gridHeight;

            List<Vector2Int> candidates = new List<Vector2Int>();
            for (int y = 2; y <= H - 3; y++)
            {
                for (int x = 2; x <= W - 3; x++)
                {
                    if (level.GetCell(x, y).cellType == CellType.Walkable)
                    {
                        bool hasAdjacentObstacle =
                            level.GetCell(x + 1, y).cellType == CellType.Obstacle ||
                            level.GetCell(x - 1, y).cellType == CellType.Obstacle ||
                            level.GetCell(x, y + 1).cellType == CellType.Obstacle ||
                            level.GetCell(x, y - 1).cellType == CellType.Obstacle;

                        if (!hasAdjacentObstacle)
                        {
                            candidates.Add(new Vector2Int(x, y));
                        }
                    }
                }
            }

            ShuffleList(candidates, rng);
            int placed = 0;
            for (int i = 0; i < candidates.Count && placed < count; i++)
            {
                Vector2Int pos = candidates[i];
                level.SetCell(pos.x, pos.y, new CellData(pos, CellType.Obstacle));
                placed++;
            }
        }

        #endregion

        #region Fast 64-Bit BFS / A* Solver

        public class FastMinHeap
        {
            private struct Element
            {
                public int stateIdx;
                public int priority;
            }
            private Element[] heap;
            public int Count { get; private set; }

            public FastMinHeap(int capacity)
            {
                heap = new Element[Mathf.Max(32, capacity)];
                Count = 0;
            }

            public void Enqueue(int stateIdx, int priority)
            {
                if (Count == heap.Length)
                {
                    Array.Resize(ref heap, heap.Length * 2);
                }
                int i = Count++;
                heap[i] = new Element { stateIdx = stateIdx, priority = priority };
                while (i > 0)
                {
                    int p = (i - 1) >> 1;
                    if (heap[i].priority < heap[p].priority)
                    {
                        var tmp = heap[i]; heap[i] = heap[p]; heap[p] = tmp;
                        i = p;
                    }
                    else break;
                }
            }

            public int Dequeue()
            {
                int result = heap[0].stateIdx;
                Count--;
                if (Count > 0)
                {
                    heap[0] = heap[Count];
                    int i = 0;
                    while (true)
                    {
                        int left = (i << 1) + 1;
                        int right = left + 1;
                        int smallest = i;

                        if (left < Count && heap[left].priority < heap[smallest].priority)
                            smallest = left;
                        if (right < Count && heap[right].priority < heap[smallest].priority)
                            smallest = right;

                        if (smallest != i)
                        {
                            var tmp = heap[i]; heap[i] = heap[smallest]; heap[smallest] = tmp;
                            i = smallest;
                        }
                        else break;
                    }
                }
                return result;
            }
        }

        private static int CalculateHeuristic(int n, Vector2Int[] origins, bool[] exited, Vector2Int[] targetGates, bool[] mustExit = null)
        {
            int h = 0;
            for (int i = 0; i < n; i++)
            {
                if (mustExit != null && !mustExit[i]) continue;
                if (!exited[i])
                {
                    int dist = Math.Abs(origins[i].x - targetGates[i].x) + Math.Abs(origins[i].y - targetGates[i].y);
                    h += 10 + dist;
                }
            }
            return h;
        }

        public struct StateKey : IEquatable<StateKey>
        {
            public ulong k0; // pieces 0..7
            public ulong k1; // pieces 8..15
            public ushort peeled; // bit i = double-block top layer already peeled

            public StateKey(ulong k0, ulong k1, ushort peeled = 0)
            {
                this.k0 = k0;
                this.k1 = k1;
                this.peeled = peeled;
            }

            public bool Equals(StateKey other) => k0 == other.k0 && k1 == other.k1 && peeled == other.peeled;
            public override bool Equals(object obj) => obj is StateKey other && Equals(other);
            public override int GetHashCode() => unchecked(
                (int)(k0 ^ (k0 >> 32)) * 397
                ^ (int)(k1 ^ (k1 >> 32))
                ^ (peeled * 486187739));
            public static bool operator ==(StateKey a, StateKey b) => a.k0 == b.k0 && a.k1 == b.k1 && a.peeled == b.peeled;
            public static bool operator !=(StateKey a, StateKey b) => !(a == b);
        }

        private enum BfsMoveKind : byte
        {
            Start = 0,
            ExitGate = 1,
            Peel = 2,
            Slide = 3,
            SlideExit = 4,
            SlidePeel = 5
        }

        private struct BfsState
        {
            public StateKey key;
            public int moves;
            public int parentIndex;
            public byte pieceIndex;
            public BfsMoveKind moveKind;
            public sbyte dirX;
            public sbyte dirY;
            public byte slideDist;
        }

        private static StateKey PackBfsKey(int n, Vector2Int[] origins, bool[] exited, bool[] peeled = null)
        {
            ulong k0 = 0;
            ulong k1 = 0;
            ushort peeledMask = 0;
            for (int i = 0; i < n && i < 8; i++)
            {
                if (exited[i])
                {
                    k0 |= (0xFFUL << (i * 8));
                }
                else
                {
                    ulong bx = (ulong)(Mathf.Clamp(origins[i].x, 0, 15) & 0x0F);
                    ulong by = (ulong)(Mathf.Clamp(origins[i].y, 0, 15) & 0x0F);
                    k0 |= ((bx | (by << 4)) << (i * 8));
                }
                if (peeled != null && i < peeled.Length && peeled[i])
                    peeledMask |= (ushort)(1 << i);
            }
            for (int i = 8; i < n && i < 16; i++)
            {
                int shift = (i - 8) * 8;
                if (exited[i])
                {
                    k1 |= (0xFFUL << shift);
                }
                else
                {
                    ulong bx = (ulong)(Mathf.Clamp(origins[i].x, 0, 15) & 0x0F);
                    ulong by = (ulong)(Mathf.Clamp(origins[i].y, 0, 15) & 0x0F);
                    k1 |= ((bx | (by << 4)) << shift);
                }
                if (peeled != null && i < peeled.Length && peeled[i])
                    peeledMask |= (ushort)(1 << i);
            }
            return new StateKey(k0, k1, peeledMask);
        }

        private static void UnpackBfsKey(StateKey key, int n, Vector2Int[] origins, bool[] exited, bool[] peeled = null)
        {
            for (int i = 0; i < n && i < 8; i++)
            {
                byte b = (byte)((key.k0 >> (i * 8)) & 0xFF);
                if (b == 0xFF)
                {
                    exited[i] = true;
                    origins[i] = new Vector2Int(-1, -1);
                }
                else
                {
                    exited[i] = false;
                    origins[i] = new Vector2Int(b & 0x0F, (b >> 4) & 0x0F);
                }
                if (peeled != null && i < peeled.Length)
                    peeled[i] = (key.peeled & (1 << i)) != 0;
            }
            for (int i = 8; i < n && i < 16; i++)
            {
                int shift = (i - 8) * 8;
                byte b = (byte)((key.k1 >> shift) & 0xFF);
                if (b == 0xFF)
                {
                    exited[i] = true;
                    origins[i] = new Vector2Int(-1, -1);
                }
                else
                {
                    exited[i] = false;
                    origins[i] = new Vector2Int(b & 0x0F, (b >> 4) & 0x0F);
                }
                if (peeled != null && i < peeled.Length)
                    peeled[i] = (key.peeled & (1 << i)) != 0;
            }
        }

        private static BlockColorType GetEffectivePieceColor(LegoPieceData piece, bool peeled)
        {
            if (piece == null) return BlockColorType.Red;
            if (peeled && piece.isDoubleBlock) return piece.innerColorType;
            return piece.colorType;
        }

        private static bool IsVerifiedSolution(SolverResult solver)
        {
            if (!solver.isSolvable) return false;
            if (solver.stopReason != BfsStopReason.OptimalVerified && solver.stopReason != BfsStopReason.Verified)
                return false;
            int steps = solver.solutionTrace != null ? solver.solutionTrace.Count : 0;
            if (solver.optimalMoves <= 0)
                return steps == 0;
            return steps == solver.optimalMoves;
        }

        public static bool IsVerifiedSolutionForBoard(LevelData level, SolverResult solver, bool treatBarriersAsStatic = false)
        {
            if (level == null || !IsVerifiedSolution(solver))
                return false;
            if (string.IsNullOrEmpty(solver.boardFingerprint))
                return false;
            if (solver.treatBarriersAsStatic != treatBarriersAsStatic)
                return false;
            return solver.boardFingerprint == ComputeSearchFingerprint(level, treatBarriersAsStatic);
        }

        private static SolverResult StampVerifiedBoard(SolverResult result, LevelData level, bool treatBarriersAsStatic)
        {
            if (result.stopReason == BfsStopReason.OptimalVerified || result.stopReason == BfsStopReason.Verified)
            {
                result.boardFingerprint = ComputeSearchFingerprint(level, treatBarriersAsStatic);
                result.treatBarriersAsStatic = treatBarriersAsStatic;
            }
            return result;
        }

        /// <summary>
        /// Fresh verification must match the exact current board. A previous result may be kept only as a
        /// draft metric when it is bound to this same board. Limit/time/cancel never become success.
        /// </summary>
        internal static bool TryAcceptFreshBoardVerification(
            LevelData level,
            SolverResult fresh,
            SolverResult previous,
            out SolverResult bound,
            out bool success)
        {
            bound = default;
            success = false;
            if (IsVerifiedSolutionForBoard(level, fresh, false))
            {
                bound = fresh;
                success = true;
                return true;
            }

            if (fresh.stopReason == BfsStopReason.TimeBudgetExceeded
                || fresh.stopReason == BfsStopReason.Cancelled)
                return false;

            if (IsVerifiedSolutionForBoard(level, previous, false))
            {
                bound = previous;
                return true;
            }

            return false;
        }

        private static bool IsConfirmedNoSolution(SolverResult solver)
        {
            return solver.stopReason == BfsStopReason.NoSolution;
        }

        private static void CountSolverStop(
            SolverResult solver,
            ref int verified,
            ref int noSolution,
            ref int limitReached,
            ref int timeBudget,
            ref int cancelled,
            ref int invalidInitial,
            ref int optimalityUnproven)
        {
            switch (solver.stopReason)
            {
                case BfsStopReason.OptimalVerified:
                    verified++;
                    break;
                case BfsStopReason.NoSolution:
                    noSolution++;
                    break;
                case BfsStopReason.StateLimitReached:
                    limitReached++;
                    break;
                case BfsStopReason.TimeBudgetExceeded:
                    timeBudget++;
                    break;
                case BfsStopReason.Cancelled:
                    cancelled++;
                    break;
                case BfsStopReason.InvalidInitialState:
                    invalidInitial++;
                    break;
                case BfsStopReason.PathFoundButOptimalityNotProven:
                    optimalityUnproven++;
                    break;
            }
        }

        private static System.Diagnostics.Stopwatch activeSolveWatch;
        private static float activeSolveDeadline = float.PositiveInfinity;
        private static GenerationProgress activeSolveProgress;
        private static bool activeSolveCancelled;

        private static void BindSolveBudget(
            System.Diagnostics.Stopwatch sw,
            float deadlineSeconds,
            GenerationProgress onProgress)
        {
            activeSolveWatch = sw;
            activeSolveDeadline = deadlineSeconds;
            activeSolveProgress = onProgress;
            activeSolveCancelled = false;
        }

        private static void ClearSolveBudget()
        {
            activeSolveWatch = null;
            activeSolveDeadline = float.PositiveInfinity;
            activeSolveProgress = null;
            activeSolveCancelled = false;
        }

        internal static void BindSolveBudgetForTests(System.Diagnostics.Stopwatch sw, float deadlineSeconds, GenerationProgress onProgress)
        {
            BindSolveBudget(sw, deadlineSeconds, onProgress);
        }

        internal static void ClearSolveBudgetForTests()
        {
            ClearSolveBudget();
        }

        internal static void ForceGenerationCancelForTests()
        {
            activeSolveCancelled = true;
        }

        internal static bool DeepScrambleRespectsBudgetForTests(LevelData level)
        {
            return ExecuteDeepReverseScramble(level, 30, new System.Random(1), null, null);
        }

        internal static bool TryApplyMysteryBlocksForTests(LevelData level, GenerationSettings settings, System.Random rng)
        {
            return TryApplyMysteryBlocks(level, settings, rng);
        }

        internal static bool TryApplyMovableBarriersForTests(LevelData level, GenerationSettings settings, System.Random rng, SolverResult baseSolver, out SolverResult finalSolver)
        {
            return TryApplyMovableBarriers(level, settings, rng, baseSolver, out finalSolver);
        }

        public static bool ValidateInitialBoard(LevelData level, out string error)
        {
            error = null;
            if (level == null)
            {
                error = "level is null";
                return false;
            }
            if (level.gridWidth < 3 || level.gridHeight < 3)
            {
                error = "grid too small";
                return false;
            }
            if (level.pieces == null || level.pieces.Count == 0)
            {
                error = "no pieces";
                return false;
            }

            bool hasGate = false;
            for (int y = 0; y < level.gridHeight && !hasGate; y++)
            {
                for (int x = 0; x < level.gridWidth; x++)
                {
                    CellType t = level.GetCell(x, y).cellType;
                    if (t == CellType.ExitGate || t == CellType.HalfExitGate)
                    {
                        hasGate = true;
                        break;
                    }
                }
            }
            if (!hasGate)
            {
                error = "no exit gates";
                return false;
            }

            var occupied = new HashSet<Vector2Int>();
            for (int i = 0; i < level.pieces.Count; i++)
            {
                var piece = level.pieces[i];
                if (piece == null || piece.shape == null)
                {
                    error = "piece or shape missing at " + i;
                    return false;
                }
                var offsets = piece.GetOrientedOffsets();
                if (offsets == null || offsets.Count == 0)
                {
                    error = "piece has no occupied cells at " + i;
                    return false;
                }
                for (int k = 0; k < offsets.Count; k++)
                {
                    Vector2Int c = piece.originPosition + offsets[k];
                    if (!level.IsInsideGrid(c.x, c.y))
                    {
                        error = "piece " + i + " out of grid";
                        return false;
                    }
                    CellType cell = level.GetCell(c.x, c.y).cellType;
                    if (cell != CellType.Walkable)
                    {
                        error = "piece " + i + " occupies non-walkable cell";
                        return false;
                    }
                    if (!occupied.Add(c))
                    {
                        error = "overlapping pieces at " + c;
                        return false;
                    }
                }
            }
            return true;
        }

        private static SolverResult SolveWithRetry(
            LevelData level,
            int firstStates,
            int retryStates,
            Vector2Int[] targetGateOrigins)
        {
            SolverResult solver = SolveLevelBFS(level, firstStates, targetGateOrigins);
            if (IsVerifiedSolution(solver) || retryStates <= firstStates)
                return solver;
            // Повторюємо лише коли перший прохід уперся в ліміт станів. NoSolution не перераховуємо.
            if (solver.stopReason == BfsStopReason.NoSolution)
                return solver;
            return SolveLevelBFS(level, retryStates, targetGateOrigins);
        }

        private const int HighTargetCustomBfsStates = 250000;
        private const int HighTargetEscalateBfsStates = 750000;

        internal static int CandidateFirstPassStates => HighTargetCustomBfsStates;
        internal static int CandidateEscalateStates => HighTargetEscalateBfsStates;
        internal static int LastCandidateFirstCap;
        internal static int LastCandidateEscalateCap;
        internal static bool LastCandidateEscalated;
        internal static bool LastCandidateResumed;
        internal static int LastCandidateSolveCalls;

        private static SolverResult SolveCommitVerification(LevelData level, Vector2Int[] targetGateOrigins, int fallbackCap)
        {
            if (HighTargetCustomBfsStates > 0 && fallbackCap >= 100000)
                return SolveHighTargetCandidateBfs(level, targetGateOrigins, "commit verify", false);
            return SolveLevelBFS(level, fallbackCap, targetGateOrigins);
        }

        private static SolverResult SolveHighTargetCandidateBfs(
            LevelData level,
            Vector2Int[] targetGateOrigins,
            string label,
            bool log = true)
        {
            return SolveAdaptiveCandidateBfs(
                level, targetGateOrigins, label, HighTargetCustomBfsStates, HighTargetEscalateBfsStates, log);
        }

        internal static SolverResult SolveAdaptiveCandidateBfsForTests(
            LevelData level,
            int firstCap,
            int escalateCap)
        {
            return SolveAdaptiveCandidateBfs(level, null, "test", firstCap, escalateCap, false);
        }

        private static SolverResult SolveAdaptiveCandidateBfs(
            LevelData level,
            Vector2Int[] targetGateOrigins,
            string label,
            int firstCap,
            int escalateCap,
            bool log)
        {
            LastCandidateFirstCap = firstCap;
            LastCandidateEscalateCap = escalateCap;
            LastCandidateEscalated = false;
            LastCandidateResumed = false;
            LastCandidateSolveCalls = 0;
            candidateBfsFirstPasses++;

            var firstTimer = System.Diagnostics.Stopwatch.StartNew();
            LastCandidateSolveCalls++;
            SolverResult first = SolveLevelBFS(level, firstCap, targetGateOrigins, false, false);
            long firstMs = firstTimer.ElapsedMilliseconds;

            if (IsVerifiedSolution(first) || first.stopReason == BfsStopReason.NoSolution
                || first.stopReason == BfsStopReason.TimeBudgetExceeded
                || first.stopReason == BfsStopReason.Cancelled
                || first.stopReason == BfsStopReason.InvalidInitialState)
            {
                if (log) LogCandidateBfs(label, first, first.exploredStates, firstMs, false, 0, 0);
                return first;
            }

            if (first.stopReason != BfsStopReason.LimitReached)
            {
                if (log) LogCandidateBfs(label, first, first.exploredStates, firstMs, false, 0, 0);
                return first;
            }

            if (escalateCap <= firstCap || !HasTimeForCandidateEscalation())
            {
                ClearParkedSearchForTests();
                if (log) LogCandidateBfs(label, first, first.exploredStates, firstMs, false, 0, 0);
                return first;
            }

            candidateBfsEscalations++;
            LastCandidateEscalated = true;
            var escalateTimer = System.Diagnostics.Stopwatch.StartNew();
            LastCandidateSolveCalls++;
            SolverResult escalated = SolveLevelBFS(level, escalateCap, targetGateOrigins, false, true);
            LastCandidateResumed = escalated.resumedSearch;
            long escalateMs = escalateTimer.ElapsedMilliseconds;
            if (escalated.stopReason == BfsStopReason.LimitReached
                || escalated.stopReason == BfsStopReason.NoSolution
                || escalated.stopReason == BfsStopReason.TimeBudgetExceeded
                || escalated.stopReason == BfsStopReason.Cancelled)
                ClearParkedSearchForTests();
            if (log) LogCandidateBfs(label, escalated, first.exploredStates, firstMs, true, escalated.exploredStates, escalateMs);
            return escalated;
        }

        private static bool HasTimeForCandidateEscalation()
        {
            if (activeSolveCancelled) return false;
            if (activeSolveWatch == null) return true;
            if (float.IsPositiveInfinity(activeSolveDeadline)) return true;
            return activeSolveWatch.Elapsed.TotalSeconds + 8f < activeSolveDeadline;
        }

        private static void LogCandidateBfs(
            string label,
            SolverResult result,
            int firstExplored,
            long firstMs,
            bool escalated,
            int escalatedExplored,
            long escalateMs)
        {
            float remain = activeSolveWatch == null || float.IsPositiveInfinity(activeSolveDeadline)
                ? -1f
                : Mathf.Max(0f, activeSolveDeadline - (float)activeSolveWatch.Elapsed.TotalSeconds);
            Debug.Log(
                $"LegoLevelGenerator: BFS {label} — first explored {firstExplored}, {firstMs} мс, " +
                $"escalated {escalated}, escalated explored {escalatedExplored}, {escalateMs} мс, " +
                $"стоп {result.stopReason}, лишок {(remain < 0f ? "безліміт" : remain.ToString("0.0") + " с")}");
        }

        private static SolverResult SolveRefinementBfs(
            LevelData level,
            int bfsStates,
            bool customHighTarget,
            HighTargetRefineStats stats,
            bool promising = false,
            System.Diagnostics.Stopwatch sw = null,
            bool hasTimeLimit = false,
            float budget = 0f)
        {
            if (!customHighTarget)
                return SolveLevelBFS(level, bfsStates, null);

            if (stats != null) stats.bfsChecks++;
            SolverResult test = SolveLevelBFS(level, HighTargetCustomBfsStates, null, false, true);
            if (stats != null)
            {
                if (IsVerifiedSolution(test)) stats.firstPassVerified++;
                else if (test.stopReason == BfsStopReason.LimitReached) stats.firstPassLimitReached++;
                else stats.firstPassNoSolution++;
            }

            if (IsVerifiedSolution(test) || test.stopReason == BfsStopReason.NoSolution)
            {
                if (stats != null && !IsVerifiedSolution(test))
                    stats.noSolutionMutations++;
                return test;
            }

            if (test.stopReason == BfsStopReason.LimitReached)
            {
                if (stats != null) stats.limitReachedMutations++;
                bool timeOk = !hasTimeLimit || sw == null || sw.Elapsed.TotalSeconds + 8f < budget;
                if (promising && timeOk)
                {
                    if (stats != null)
                    {
                        stats.bfsChecks++;
                        stats.escalatedSearches++;
                    }
                    SolverResult escalated = SolveLevelBFS(level, HighTargetEscalateBfsStates, null, false, true);
                    if (stats != null)
                    {
                        if (IsVerifiedSolution(escalated)) stats.escalatedVerified++;
                        else if (escalated.stopReason == BfsStopReason.LimitReached) stats.escalatedLimitReached++;
                        else stats.escalatedNoSolution++;
                    }
                    return escalated;
                }
            }

            return test;
        }

        private static bool AcceptRefinementMutation(SolverResult test, bool customHighTarget)
        {
            return customHighTarget ? IsVerifiedSolution(test) : test.isSolvable;
        }

        /// <param name="treatBarriersAsStatic">
        /// When true, movable barriers stay fixed as blockers (used to validate barrier placement cheaply).
        /// </param>
        private sealed class FifoSearchContext
        {
            public string fingerprint;
            public bool treatBarriersAsStatic;
            public Queue<int> frontier;
            public List<BfsState> statePool;
            public HashSet<StateKey> visited;
            public int explored;
            public int maxStates;
            public int rootInitializations;
            public StateKey rootKey;
            public bool limitReached;
        }

        internal struct ParkedSearchTestSnapshot
        {
            public bool hasParkedSearch;
            public string fingerprint;
            public bool treatBarriersAsStatic;
            public int statePoolCount;
            public int frontierCount;
            public int visitedCount;
            public int explored;
            public int maxStates;
            public int rootInitializations;
            public bool visitedContainsRoot;
            public int frontierRootEntries;
            public StateKey rootKey;
            public StateKey[] visitedKeys;
            public int[] frontierIndices;
        }

        private static FifoSearchContext parkedSearch;

        internal static void ClearParkedSearchForTests()
        {
            parkedSearch = null;
        }

        internal static bool TryCaptureParkedSearchSnapshot(out ParkedSearchTestSnapshot snapshot)
        {
            snapshot = default;
            if (parkedSearch == null || parkedSearch.statePool == null || parkedSearch.frontier == null || parkedSearch.visited == null)
                return false;

            var frontierCopy = parkedSearch.frontier.ToArray();
            int rootEntries = 0;
            for (int i = 0; i < frontierCopy.Length; i++)
            {
                if (frontierCopy[i] == 0)
                    rootEntries++;
            }

            var visitedCopy = new StateKey[parkedSearch.visited.Count];
            parkedSearch.visited.CopyTo(visitedCopy);

            snapshot = new ParkedSearchTestSnapshot
            {
                hasParkedSearch = true,
                fingerprint = parkedSearch.fingerprint,
                treatBarriersAsStatic = parkedSearch.treatBarriersAsStatic,
                statePoolCount = parkedSearch.statePool.Count,
                frontierCount = parkedSearch.frontier.Count,
                visitedCount = parkedSearch.visited.Count,
                explored = parkedSearch.explored,
                maxStates = parkedSearch.maxStates,
                rootInitializations = parkedSearch.rootInitializations,
                visitedContainsRoot = parkedSearch.visited.Contains(parkedSearch.rootKey),
                frontierRootEntries = rootEntries,
                rootKey = parkedSearch.rootKey,
                visitedKeys = visitedCopy,
                frontierIndices = frontierCopy
            };
            return true;
        }

        internal static string ComputeSearchFingerprint(LevelData level, bool treatBarriersAsStatic)
        {
            if (level == null) return "null";
            var sb = new System.Text.StringBuilder(256);
            sb.Append(level.gridWidth).Append('x').Append(level.gridHeight);
            sb.Append("|static=").Append(treatBarriersAsStatic ? 1 : 0);
            sb.Append("|cells=");
            for (int y = 0; y < level.gridHeight; y++)
            {
                for (int x = 0; x < level.gridWidth; x++)
                {
                    CellData cell = level.GetCell(x, y);
                    sb.Append((int)cell.cellType).Append(',')
                        .Append((int)cell.exitDirection).Append(',')
                        .Append((int)cell.gateColorType).Append(',')
                        .Append(cell.freezeCount).Append(',')
                        .Append(cell.gateAlignment).Append(';');
                }
            }

            int n = level.pieces != null ? level.pieces.Count : 0;
            sb.Append("|pieces=").Append(n);
            for (int i = 0; i < n; i++)
            {
                LegoPieceData piece = level.pieces[i];
                if (piece == null)
                {
                    sb.Append("|null");
                    continue;
                }

                sb.Append('|').Append(piece.pieceId ?? "");
                sb.Append('|').Append(piece.shape != null ? (piece.shape.shapeId ?? piece.shape.name) : "");
                sb.Append('|').Append(piece.originPosition.x).Append(',').Append(piece.originPosition.y);
                sb.Append('|').Append(piece.rotationSteps).Append(',').Append(piece.flipHorizontal ? 1 : 0);
                sb.Append('|').Append((int)piece.colorType).Append(',').Append((int)piece.innerColorType);
                sb.Append('|').Append((int)piece.moveRestriction);
                sb.Append('|').Append(piece.freezeCount);
                sb.Append('|').Append(piece.isDoubleBlock ? 1 : 0);
                sb.Append('|').Append(piece.isMovableBarrier ? 1 : 0);
                sb.Append('|').Append(piece.isRequiredForWin ? 1 : 0);
                sb.Append('|').Append(piece.isMysteryBlock ? 1 : 0);
                var offsets = piece.GetOrientedOffsets();
                sb.Append('|').Append(offsets.Count);
                for (int k = 0; k < offsets.Count; k++)
                    sb.Append(':').Append(offsets[k].x).Append(',').Append(offsets[k].y);
            }
            return sb.ToString();
        }

        private static int CountBfsDestroyEvents(LevelData level, int n, bool[] exited, bool[] peeled)
        {
            int destroyEvents = 0;
            for (int e = 0; e < n; e++)
            {
                if (exited[e])
                {
                    destroyEvents++;
                    if (level.pieces[e] != null && level.pieces[e].isDoubleBlock)
                        destroyEvents++;
                }
                else if (peeled[e])
                {
                    destroyEvents++;
                }
            }
            return destroyEvents;
        }

        private static bool AllRequiredPiecesExited(int n, bool[] mustExit, bool[] exited)
        {
            for (int i = 0; i < n; i++)
            {
                if (mustExit[i] && !exited[i])
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Runtime auto-exits any aligned piece without a player action, including cascades after peels.
        /// </summary>
        private static void ApplyBfsAutoExitClosure(
            LevelData level,
            int n,
            Vector2Int[] origins,
            bool[] exited,
            bool[] peeled)
        {
            bool changed = true;
            int guard = 0;
            while (changed && guard++ < n * 4 + 4)
            {
                changed = false;
                int destroyEvents = CountBfsDestroyEvents(level, n, exited, peeled);
                for (int i = 0; i < n; i++)
                {
                    if (exited[i]) continue;
                    LegoPieceData piece = level.pieces[i];
                    if (piece == null || piece.isMovableBarrier) continue;
                    if (piece.freezeCount > destroyEvents) continue;

                    bool isPeeled = peeled[i];
                    MoveRestriction restriction = (!piece.isMovableBarrier && piece.isDoubleBlock && isPeeled)
                        ? MoveRestriction.Free
                        : piece.moveRestriction;
                    BlockColorType color = GetEffectivePieceColor(piece, isPeeled);
                    if (!CanPieceExitAnywhereImmediate(level, piece, origins[i], origins, exited, color, destroyEvents, restriction))
                        continue;

                    if (piece.isDoubleBlock && !isPeeled)
                        peeled[i] = true;
                    else
                        exited[i] = true;
                    changed = true;
                }
            }
        }

        public static SolverResult SolveLevelBFS(
            LevelData level,
            int maxStates = 60000,
            Vector2Int[] targetGateOrigins = null,
            bool treatBarriersAsStatic = false,
            bool resumeParkedSearch = false)
        {
            var result = new SolverResult
            {
                isSolvable = false,
                optimalMoves = 0,
                solutionTrace = new List<string>(),
                exploredStates = 0,
                stopReason = BfsStopReason.Unknown
            };

            if (level == null)
            {
                parkedSearch = null;
                result.stopReason = BfsStopReason.InvalidInitialState;
                return result;
            }

            if (!ValidateInitialBoard(level, out string invalidReason))
            {
                parkedSearch = null;
                result.stopReason = BfsStopReason.InvalidInitialState;
                result.discoveredStates = 0;
                Debug.LogWarning("LegoLevelGenerator: невалідна початкова дошка — " + invalidReason);
                return result;
            }

            int n = level.pieces != null ? level.pieces.Count : 0;
            if (n > 16)
            {
                parkedSearch = null;
                result.stopReason = BfsStopReason.InvalidInitialState;
                result.discoveredStates = 0;
                return result;
            }

            int W = level.gridWidth;
            int H = level.gridHeight;

            bool[,] isWalkable = new bool[W, H];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    isWalkable[x, y] = (level.GetCell(x, y).cellType == CellType.Walkable);
                }
            }

            List<Vector2Int>[] pieceOffsets = new List<Vector2Int>[n];
            for (int i = 0; i < n; i++)
            {
                var p = level.pieces[i];
                pieceOffsets[i] = p.shape != null
                    ? p.GetOrientedOffsets()
                    : new List<Vector2Int> { Vector2Int.zero };
            }

            if (targetGateOrigins == null || targetGateOrigins.Length != n)
            {
                targetGateOrigins = new Vector2Int[n];
                for (int i = 0; i < n; i++)
                {
                    var p = level.pieces[i];
                    Vector2Int pBounds = p.shape != null ? p.GetOrientedBounds() : Vector2Int.one;
                    Vector2Int bestOrigin = p.originPosition;
                    int bestDist = int.MaxValue;

                    for (int x = 0; x < W; x++)
                    {
                        for (int y = 0; y < H; y++)
                        {
                            var cell = level.GetCell(x, y);
                            if (cell.cellType == CellType.HalfExitGate || cell.cellType == CellType.ExitGate)
                            {
                                if (cell.gateColorType == BlockColorType.Universal || cell.gateColorType == p.colorType)
                                {
                                    Vector2Int candOrigin = cell.exitDirection switch
                                    {
                                        ExitDirection.Down => new Vector2Int(x, 1),
                                        ExitDirection.Up => new Vector2Int(x, H - 1 - pBounds.y),
                                        ExitDirection.Left => new Vector2Int(1, y),
                                        _ => new Vector2Int(W - 1 - pBounds.x, y)
                                    };
                                    int d = Math.Abs(p.originPosition.x - candOrigin.x) + Math.Abs(p.originPosition.y - candOrigin.y);
                                    if (d < bestDist)
                                    {
                                        bestDist = d;
                                        bestOrigin = candOrigin;
                                    }
                                }
                            }
                        }
                    }
                    targetGateOrigins[i] = bestOrigin;
                }
            }

            Vector2Int[] currentOrigins = new Vector2Int[n];
            bool[] currentExited = new bool[n];
            bool[] currentPeeled = new bool[n];
            bool[] mustExit = new bool[n];
            for (int i = 0; i < n; i++)
            {
                currentOrigins[i] = level.pieces[i].originPosition;
                currentExited[i] = false;
                currentPeeled[i] = false;
                mustExit[i] = PieceMustExitForSolve(level.pieces[i]);
            }

            ApplyBfsAutoExitClosure(level, n, currentOrigins, currentExited, currentPeeled);
            StateKey initialKey = PackBfsKey(n, currentOrigins, currentExited, currentPeeled);
            string fingerprint = ComputeSearchFingerprint(level, treatBarriersAsStatic);

            if (AllRequiredPiecesExited(n, mustExit, currentExited))
            {
                parkedSearch = null;
                result.isSolvable = true;
                result.optimalMoves = 0;
                result.solutionTrace = new List<string>();
                result.stopReason = BfsStopReason.OptimalVerified;
                result.discoveredStates = 1;
                result.rootInitializations = 1;
                return StampVerifiedBoard(result, level, treatBarriersAsStatic);
            }

            int poolCapacity = Mathf.Max(16, Mathf.Min(maxStates, HighTargetEscalateBfsStates));
            List<BfsState> statePool;
            Queue<int> frontier;
            HashSet<StateKey> visited;
            int rootInitializations = 0;
            bool resumed = resumeParkedSearch
                           && parkedSearch != null
                           && parkedSearch.limitReached
                           && parkedSearch.fingerprint == fingerprint
                           && parkedSearch.treatBarriersAsStatic == treatBarriersAsStatic
                           && parkedSearch.frontier != null
                           && parkedSearch.frontier.Count > 0
                           && parkedSearch.statePool != null
                           && parkedSearch.visited != null
                           && parkedSearch.rootKey == initialKey
                           && maxStates > parkedSearch.maxStates;
            if (resumed)
            {
                statePool = parkedSearch.statePool;
                frontier = parkedSearch.frontier;
                visited = parkedSearch.visited;
                rootInitializations = parkedSearch.rootInitializations;
                result.exploredStates = parkedSearch.explored;
                result.discoveredStates = statePool.Count;
                result.resumedSearch = true;
                result.rootInitializations = rootInitializations;
                result.exploredAtStart = parkedSearch.explored;
                result.statePoolAtStart = statePool.Count;
                result.visitedAtStart = visited.Count;
                result.frontierAtStart = frontier.Count;
            }
            else
            {
                parkedSearch = null;
                statePool = new List<BfsState>(poolCapacity);
                frontier = new Queue<int>(poolCapacity);
                visited = new HashSet<StateKey>(poolCapacity);
                statePool.Add(new BfsState
                {
                    key = initialKey,
                    moves = 0,
                    parentIndex = -1,
                    moveKind = BfsMoveKind.Start
                });
                visited.Add(initialKey);
                frontier.Enqueue(0);
                rootInitializations = 1;
                result.resumedSearch = false;
                result.rootInitializations = 1;
                result.exploredAtStart = 0;
                result.statePoolAtStart = 1;
                result.visitedAtStart = 1;
                result.frontierAtStart = 1;
            }

            Vector2Int[] dirs = new Vector2Int[]
            {
                Vector2Int.up,
                Vector2Int.down,
                Vector2Int.left,
                Vector2Int.right
            };

            Vector2Int[] tempOrigins = new Vector2Int[n];
            bool[] tempExited = new bool[n];
            bool[] tempPeeled = new bool[n];
            Vector2Int[] nextOrigins = new Vector2Int[n];
            bool[] nextExited = new bool[n];
            bool[] nextPeeled = new bool[n];

            while (frontier.Count > 0)
            {
                if (activeSolveCancelled
                    || (activeSolveWatch != null && activeSolveWatch.Elapsed.TotalSeconds >= activeSolveDeadline))
                {
                    parkedSearch = null;
                    result.isSolvable = false;
                    result.stopReason = activeSolveCancelled
                        ? BfsStopReason.Cancelled
                        : BfsStopReason.TimeBudgetExceeded;
                    result.optimalMoves = 0;
                    result.solutionTrace = new List<string>();
                    result.discoveredStates = statePool.Count;
                    result.rootInitializations = rootInitializations;
                    return result;
                }
                if (activeSolveProgress != null && (result.exploredStates & 2047) == 0
                    && activeSolveProgress(0.5f, $"BFS {result.exploredStates}/{maxStates}…"))
                {
                    parkedSearch = null;
                    activeSolveCancelled = true;
                    result.isSolvable = false;
                    result.stopReason = BfsStopReason.Cancelled;
                    result.optimalMoves = 0;
                    result.solutionTrace = new List<string>();
                    result.discoveredStates = statePool.Count;
                    result.rootInitializations = rootInitializations;
                    return result;
                }

                // Budget is checked before dequeue so an unexpanded state stays in the FIFO frontier.
                if (result.exploredStates >= maxStates)
                {
                    result.isSolvable = false;
                    result.stopReason = BfsStopReason.StateLimitReached;
                    result.optimalMoves = 0;
                    result.solutionTrace = new List<string>();
                    result.discoveredStates = statePool.Count;
                    result.rootInitializations = rootInitializations;
                    parkedSearch = new FifoSearchContext
                    {
                        fingerprint = fingerprint,
                        treatBarriersAsStatic = treatBarriersAsStatic,
                        frontier = frontier,
                        statePool = statePool,
                        visited = visited,
                        explored = result.exploredStates,
                        maxStates = maxStates,
                        rootInitializations = rootInitializations,
                        rootKey = initialKey,
                        limitReached = true
                    };
                    return result;
                }

                int stateIdx = frontier.Dequeue();
                var state = statePool[stateIdx];
                result.exploredStates++;

                UnpackBfsKey(state.key, n, tempOrigins, tempExited, tempPeeled);

                bool allExited = true;
                for (int i = 0; i < n; i++)
                {
                    if (mustExit[i] && !tempExited[i])
                    {
                        allExited = false;
                        break;
                    }
                }

                if (allExited)
                {
                    parkedSearch = null;
                    result.optimalMoves = state.moves;
                    result.discoveredStates = statePool.Count;
                    result.rootInitializations = rootInitializations;
                    result.solutionTrace = ReconstructSolutionTrace(level, n, statePool, stateIdx);
                    if (result.solutionTrace != null && result.solutionTrace.Count == result.optimalMoves)
                    {
                        result.isSolvable = true;
                        result.stopReason = BfsStopReason.OptimalVerified;
                    }
                    else
                    {
                        result.isSolvable = false;
                        result.stopReason = BfsStopReason.PathFoundButOptimalityNotProven;
                    }
                    return StampVerifiedBoard(result, level, treatBarriersAsStatic);
                }

                // Destroy events unlock freeze: full exits + peeled top layers of double blocks.
                int destroyEvents = CountBfsDestroyEvents(level, n, tempExited, tempPeeled);

                for (int i = 0; i < n; i++)
                {
                    if (tempExited[i]) continue;

                    var pieceData = level.pieces[i];
                    bool isBarrier = pieceData != null && pieceData.isMovableBarrier;

                    // Placement validation: barriers stay put as fixed blockers.
                    if (treatBarriersAsStatic && isBarrier)
                        continue;

                    // Механіка замороженого блоку: якщо лічильник > кількості знищень, деталь нерухома!
                    if (pieceData.freezeCount > destroyEvents)
                        continue;

                    // Runtime: after peeling the top layer, move restriction is cleared.
                    var restriction = (!isBarrier && pieceData.isDoubleBlock && tempPeeled[i])
                        ? MoveRestriction.Free
                        : pieceData.moveRestriction;
                    BlockColorType effectiveColor = GetEffectivePieceColor(pieceData, tempPeeled[i]);
                    bool needsPeel = !isBarrier && pieceData.isDoubleBlock && !tempPeeled[i];

                    // 1. Прямий вихід у ворота без слайду (бар'єри ніколи не виходять)
                    if (!isBarrier)
                    {
                        foreach (var dir in dirs)
                        {
                            if (restriction == MoveRestriction.HorizontalOnly && (dir == Vector2Int.up || dir == Vector2Int.down))
                                continue;
                            if (restriction == MoveRestriction.VerticalOnly && (dir == Vector2Int.left || dir == Vector2Int.right))
                                continue;

                            if (CanExitImmediately(level, pieceData, tempOrigins[i], dir, tempOrigins, tempExited, effectiveColor, destroyEvents))
                            {
                                Array.Copy(tempOrigins, nextOrigins, n);
                                Array.Copy(tempExited, nextExited, n);
                                Array.Copy(tempPeeled, nextPeeled, n);

                                BfsMoveKind exitKind;
                                if (needsPeel)
                                {
                                    // Double block: peel top layer, stay on board with inner color.
                                    nextPeeled[i] = true;
                                    exitKind = BfsMoveKind.Peel;
                                }
                                else
                                {
                                    nextExited[i] = true;
                                    exitKind = BfsMoveKind.ExitGate;
                                }

                                ApplyBfsAutoExitClosure(level, n, nextOrigins, nextExited, nextPeeled);
                                StateKey exitKey = PackBfsKey(n, nextOrigins, nextExited, nextPeeled);
                                if (visited.Add(exitKey))
                                {
                                    int nextIdx = statePool.Count;
                                    statePool.Add(new BfsState
                                    {
                                        key = exitKey,
                                        moves = state.moves + 1,
                                        parentIndex = stateIdx,
                                        pieceIndex = (byte)i,
                                        moveKind = exitKind,
                                        dirX = (sbyte)dir.x,
                                        dirY = (sbyte)dir.y
                                    });
                                    frontier.Enqueue(nextIdx);
                                }
                            }
                        }
                    }

                    // 2. Слайди всередині поля (бар'єри теж рухаються і блокують шлях)
                    foreach (var dir in dirs)
                    {
                        if (restriction == MoveRestriction.HorizontalOnly && (dir == Vector2Int.up || dir == Vector2Int.down))
                            continue;
                        if (restriction == MoveRestriction.VerticalOnly && (dir == Vector2Int.left || dir == Vector2Int.right))
                            continue;

                        int maxDist = (dir == Vector2Int.left || dir == Vector2Int.right) ? (W - 3) : (H - 3);
                        for (int dist = 1; dist <= maxDist; dist++)
                        {
                            Vector2Int newOrigin = tempOrigins[i] + dir * dist;

                            if (!CanBfsPieceFit(level, pieceOffsets, i, newOrigin, tempOrigins, tempExited, isWalkable, W, H))
                                break;

                            Array.Copy(tempOrigins, nextOrigins, n);
                            Array.Copy(tempExited, nextExited, n);
                            Array.Copy(tempPeeled, nextPeeled, n);
                            nextOrigins[i] = newOrigin;

                            if (!isBarrier && CanPieceExitAnywhereImmediate(level, pieceData, newOrigin, tempOrigins, tempExited, effectiveColor, destroyEvents, restriction))
                            {
                                BfsMoveKind slideExitKind;
                                if (needsPeel)
                                {
                                    nextPeeled[i] = true;
                                    slideExitKind = BfsMoveKind.SlidePeel;
                                }
                                else
                                {
                                    nextExited[i] = true;
                                    slideExitKind = BfsMoveKind.SlideExit;
                                }

                                ApplyBfsAutoExitClosure(level, n, nextOrigins, nextExited, nextPeeled);
                                StateKey exitKey = PackBfsKey(n, nextOrigins, nextExited, nextPeeled);
                                if (visited.Add(exitKey))
                                {
                                    int exitIdx = statePool.Count;
                                    statePool.Add(new BfsState
                                    {
                                        key = exitKey,
                                        moves = state.moves + 1,
                                        parentIndex = stateIdx,
                                        pieceIndex = (byte)i,
                                        moveKind = slideExitKind,
                                        dirX = (sbyte)dir.x,
                                        dirY = (sbyte)dir.y,
                                        slideDist = (byte)dist
                                    });
                                    frontier.Enqueue(exitIdx);
                                }
                                // Runtime exits as soon as the drag reaches an aligned cell, so the slide cannot continue past it.
                                break;
                            }
                            else
                            {
                                ApplyBfsAutoExitClosure(level, n, nextOrigins, nextExited, nextPeeled);
                                StateKey slideKey = PackBfsKey(n, nextOrigins, nextExited, nextPeeled);
                                if (visited.Add(slideKey))
                                {
                                    int nextIdx = statePool.Count;
                                    statePool.Add(new BfsState
                                    {
                                        key = slideKey,
                                        moves = state.moves + 1,
                                        parentIndex = stateIdx,
                                        pieceIndex = (byte)i,
                                        moveKind = BfsMoveKind.Slide,
                                        dirX = (sbyte)dir.x,
                                        dirY = (sbyte)dir.y,
                                        slideDist = (byte)dist
                                    });
                                    frontier.Enqueue(nextIdx);
                                }
                            }
                        }
                    }
                }
            }

            if (!result.isSolvable && result.stopReason == BfsStopReason.Unknown)
                result.stopReason = BfsStopReason.NoSolution;
            parkedSearch = null;
            result.discoveredStates = statePool.Count;
            result.rootInitializations = rootInitializations;
            return result;
        }

        private static List<string> ReconstructSolutionTrace(
            LevelData level,
            int n,
            List<BfsState> statePool,
            int goalIndex)
        {
            var steps = new List<string>(Mathf.Max(0, statePool[goalIndex].moves));
            int cur = goalIndex;
            Vector2Int[] origins = new Vector2Int[n];
            bool[] exited = new bool[n];
            bool[] peeled = new bool[n];
            while (cur > 0)
            {
                BfsState node = statePool[cur];
                BfsState parent = statePool[node.parentIndex];
                UnpackBfsKey(parent.key, n, origins, exited, peeled);
                steps.Add(FormatBfsMoveDesc(level, node, peeled));
                cur = node.parentIndex;
            }
            steps.Reverse();
            return steps;
        }

        private static string FormatBfsMoveDesc(
            LevelData level,
            BfsState node,
            bool[] parentPeeled)
        {
            int i = node.pieceIndex;
            var pieceData = level.pieces[i];
            bool isBarrier = pieceData != null && pieceData.isMovableBarrier;
            var restriction = (!isBarrier && pieceData.isDoubleBlock && parentPeeled[i])
                ? MoveRestriction.Free
                : pieceData.moveRestriction;
            string freezeTag = pieceData.freezeCount > 0 ? "❄ " : "";
            BlockColorType effectiveColor = GetEffectivePieceColor(pieceData, parentPeeled[i]);
            string pieceTag = isBarrier
                ? $"🧱{freezeTag}{RestrictionTag(restriction)}"
                : $"{freezeTag}{effectiveColor}";
            var dir = new Vector2Int(node.dirX, node.dirY);

            switch (node.moveKind)
            {
                case BfsMoveKind.Peel:
                    return $"{pieceData.pieceId} (▣ {pieceData.colorType}→{pieceData.innerColorType}) знято верхній шар {dir}";
                case BfsMoveKind.ExitGate:
                    return $"{pieceData.pieceId} ({pieceTag}) вихід через ворота {dir}";
                case BfsMoveKind.SlidePeel:
                    return $"{pieceData.pieceId} (▣ {pieceData.colorType}→{pieceData.innerColorType}) слайд {dir} ({node.slideDist}) та знято верх";
                case BfsMoveKind.SlideExit:
                    return $"{pieceData.pieceId} ({pieceTag}) слайд {dir} ({node.slideDist}) та вихід у ворота";
                case BfsMoveKind.Slide:
                    return $"{pieceData.pieceId} ({pieceTag}) слайд {dir} на {node.slideDist} крок(ів)";
                default:
                    return "Початкове положення";
            }
        }

        private static bool CanBfsPieceFit(
            LevelData level,
            List<Vector2Int>[] pieceOffsets,
            int pieceIdx,
            Vector2Int newOrigin,
            Vector2Int[] tempOrigins,
            bool[] tempExited,
            bool[,] isWalkable,
            int W,
            int H)
        {
            var offsets = pieceOffsets[pieceIdx];
            for (int k = 0; k < offsets.Count; k++)
            {
                int cx = newOrigin.x + offsets[k].x;
                int cy = newOrigin.y + offsets[k].y;
                if (cx < 1 || cx > W - 2 || cy < 1 || cy > H - 2)
                    return false;
                if (!isWalkable[cx, cy])
                    return false;
            }

            for (int otherIdx = 0; otherIdx < tempOrigins.Length; otherIdx++)
            {
                if (otherIdx == pieceIdx || tempExited[otherIdx]) continue;

                var otherOffsets = pieceOffsets[otherIdx];
                Vector2Int otherOrigin = tempOrigins[otherIdx];

                for (int k = 0; k < offsets.Count; k++)
                {
                    Vector2Int c = newOrigin + offsets[k];
                    for (int o = 0; o < otherOffsets.Count; o++)
                    {
                        if (c == otherOrigin + otherOffsets[o])
                            return false;
                    }
                }
            }

            return true;
        }

        #endregion

        #region Helpers

        /// <summary>
        /// More permissive settings make solvable layouts easier to find — raise move/scramble bars.
        /// </summary>
        private static void ComputeDifficultyCompensation(
            GenerationSettings settings,
            out int targetMoves,
            out int minAcceptableMoves,
            out int scrambleBonus)
        {
            int ease = 0;

            if (settings.useShape1x1)
                ease += 4; // 1x1 сильно спрощує маневри та виходи

            int shapeCount = CountEnabledShapes(settings);
            if (shapeCount >= 7) ease += 3;
            else if (shapeCount >= 5) ease += 2;
            else if (shapeCount >= 4) ease += 1;

            if (settings.allowFreeMove && (settings.allowHorizontalOnly || settings.allowVerticalOnly))
                ease += 2; // рівномірний Free розмиває складність слайдерів

            int innerCells = Mathf.Max(1, (settings.gridWidth - 2) * (settings.gridHeight - 2));
            float density = settings.pieceCount / (float)innerCells;
            if (density < 0.10f) ease += 4;
            else if (density < 0.14f) ease += 2;
            else if (density < 0.18f) ease += 1;

            // Post-hoc механіки: невеликий bump, без розгону в «неможливі» 40+ ходів.
            if (settings.allowFrozenPieces) ease += 1;
            if (settings.allowFrozenGates) ease += 1;
            if (settings.allowDoubleBlocks) ease += 1;
            if (settings.allowMovableBarriers) ease += 1;
            if (settings.allowMysteryBlocks) ease += 1;

            bool nightmare = settings.difficultyTier == DifficultyTier.Nightmare;
            bool brutal = settings.brutalFeel || nightmare;
            int requested = Mathf.Clamp(settings.targetMinMoves, 2, 200);

            // Слайдер користувача — закон. Більше НЕ кліпаємо 67→20 і не приймаємо 19 ходів.
            targetMoves = requested;
            if (nightmare)
                targetMoves = Mathf.Clamp(Mathf.Max(requested, 100), 100, 200);

            // Мінімум ≈ 90% від цілі (для малих цілей — майже рівно ціль).
            minAcceptableMoves = targetMoves <= 10
                ? Mathf.Max(2, targetMoves - 1)
                : Mathf.Max(2, (int)(targetMoves * 0.9f));

            if (!nightmare && settings.difficultyTier != DifficultyTier.Custom && requested <= 16)
            {
                int tierFloor = settings.difficultyTier switch
                {
                    DifficultyTier.VeryEasy => 2,
                    DifficultyTier.Easy => 3,
                    DifficultyTier.Medium => 4,
                    DifficultyTier.Hard => 6,
                    DifficultyTier.VeryHard => 7,
                    DifficultyTier.Expert => 9,
                    _ => 2
                };
                minAcceptableMoves = Mathf.Max(minAcceptableMoves, tierFloor);
            }

            if (settings.pieceCount <= 3 && targetMoves <= 10)
                minAcceptableMoves = Mathf.Min(minAcceptableMoves, 3);

            scrambleBonus = Mathf.Clamp(ease * 8 + (targetMoves >= 40 ? targetMoves / 2 : 0), 0, 300);
            if (brutal) scrambleBonus = Mathf.Max(scrambleBonus, 80);
            if (nightmare) scrambleBonus = Mathf.Max(scrambleBonus, 200);

            Debug.Log($"LegoLevelGenerator: ціль ходів зі слайдера = {targetMoves} " +
                      $"(мін.прийнятне {minAcceptableMoves}, scramble +{scrambleBonus}, ease {ease}" +
                      $"{(nightmare ? ", ☠️ ПЕКЛО" : brutal ? ", brutal" : "")}).");
        }

        private static int CountEnabledShapes(GenerationSettings settings)
        {
            int n = 0;
            if (settings.useShape1x1) n++;
            if (settings.useShape1x2) n++;
            if (settings.useShape1x3) n++;
            if (settings.useShape2x2) n++;
            if (settings.useShapeL) n++;
            if (settings.useShapeL2x2) n++;
            if (settings.useShapeT3x2) n++;
            if (settings.useShapeCross3x3) n++;
            return n;
        }

        private static LegoShapeDefinition PickShapeWeighted(
            List<LegoShapeDefinition> pool,
            System.Random rng,
            bool preferBulkier)
        {
            if (pool == null || pool.Count == 0) return null;
            if (pool.Count == 1 || rng == null) return pool[0];

            int total = 0;
            int[] weights = new int[pool.Count];
            for (int i = 0; i < pool.Count; i++)
            {
                int cells = pool[i].localOccupiedCells != null ? pool[i].localOccupiedCells.Count : 1;
                cells = Mathf.Max(1, cells);
                // 1x1 залишаємо рідкісним, коли є інші форми — інакше рівні «розсипаються».
                if (preferBulkier)
                    weights[i] = cells <= 1 ? 1 : cells * cells;
                else
                    weights[i] = cells;
                total += weights[i];
            }

            int roll = rng.Next(total);
            int acc = 0;
            for (int i = 0; i < pool.Count; i++)
            {
                acc += weights[i];
                if (roll < acc)
                    return pool[i];
            }
            return pool[pool.Count - 1];
        }

        private static List<LegoShapeDefinition> LoadShapesMatchingSettings(GenerationSettings settings)
        {
            List<LegoShapeDefinition> result = new List<LegoShapeDefinition>();
            string[] guids = AssetDatabase.FindAssets("t:LegoShapeDefinition");

            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var shape = AssetDatabase.LoadAssetAtPath<LegoShapeDefinition>(path);
                if (shape == null) continue;

                string name = (string.IsNullOrEmpty(shape.shapeId) ? shape.name : shape.shapeId).ToLowerInvariant();

                if (settings.useShape1x1 && (name.Contains("1x1") || shape.localOccupiedCells.Count == 1))
                    result.Add(shape);
                else if (settings.useShape1x2 && (name.Contains("1x2") || (shape.bounds.x == 2 && shape.bounds.y == 1 && shape.localOccupiedCells.Count == 2)))
                    result.Add(shape);
                else if (settings.useShape1x3 && (name.Contains("1x3") || (shape.bounds.x == 3 && shape.bounds.y == 1 && shape.localOccupiedCells.Count == 3)))
                    result.Add(shape);
                else if (settings.useShape2x2 && (name.Contains("2x2") && !name.Contains("l") && shape.localOccupiedCells.Count == 4))
                    result.Add(shape);
                else if (settings.useShapeL && (name.Contains("shape_l") && !name.Contains("2x2")))
                    result.Add(shape);
                else if (settings.useShapeL2x2 && name.Contains("l_2x2"))
                    result.Add(shape);
                else if (settings.useShapeT3x2 && name.Contains("t_3x2"))
                    result.Add(shape);
                else if (settings.useShapeCross3x3 && name.Contains("cross"))
                    result.Add(shape);
            }

            if (result.Count == 0)
            {
                foreach (var guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var shape = AssetDatabase.LoadAssetAtPath<LegoShapeDefinition>(path);
                    if (shape != null) result.Add(shape);
                }
            }

            return result;
        }

        private static void ShuffleList<T>(IList<T> list, System.Random rng)
        {
            int n = list.Count;
            while (n > 1)
            {
                n--;
                int k = rng.Next(n + 1);
                T value = list[k];
                list[k] = list[n];
                list[n] = value;
            }
        }

        #endregion
    }
}
#endif
