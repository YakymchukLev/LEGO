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
            [Tooltip("Явний fallback до всіх форм у проєкті, якщо фільтр повернув порожній пул. За замовчуванням ВИМКНЕНО.")]
            public bool allowShapeFallbackToAll = false;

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
            public double elapsedMs;
        }

        public enum CompactGeometryPattern
        {
            None = 0,
            CrossRailPocketChamber = 1,
            StaggeredChokepointBaffles = 2,
            OffsetTwinPockets = 3,
            PinchedCentralCorridor = 4
        }

        internal readonly struct ActiveAreaPlan
        {
            public readonly int activeWidth;
            public readonly int activeHeight;
            public readonly int totalWidth;
            public readonly int totalHeight;
            public readonly int targetObstacleCount;
            public readonly CompactGeometryPattern pattern;
            public readonly float expectedPieceCells;
            public readonly float expectedCombinedOccupancy;

            public ActiveAreaPlan(
                int activeWidth,
                int activeHeight,
                int totalWidth,
                int totalHeight,
                int targetObstacleCount,
                CompactGeometryPattern pattern,
                float expectedPieceCells,
                float expectedCombinedOccupancy)
            {
                this.activeWidth = activeWidth;
                this.activeHeight = activeHeight;
                this.totalWidth = totalWidth;
                this.totalHeight = totalHeight;
                this.targetObstacleCount = targetObstacleCount;
                this.pattern = pattern;
                this.expectedPieceCells = expectedPieceCells;
                this.expectedCombinedOccupancy = expectedCombinedOccupancy;
            }
        }

        internal struct BoardGeometryMetrics
        {
            public int activeWidth;
            public int activeHeight;
            public int totalGridWidth;
            public int totalGridHeight;
            public int activeInteriorCells;
            public int walkableInteriorCells;
            public int pieceCells;
            public int obstacleCells;
            public int emptyWalkableCells;
            public int pieceOccupancyPct;
            public int obstacleOccupancyPct;
            public int combinedOccupancyPct;
            public int emptyCellPct;
            public int nearGateCount;
            public int pieceCount;
            public int piecesWithBlockedDirectExit;
            public int blockingEdgeCount;
            public bool hasBlockingCycle;
        }

        public enum GenerationProfileStage
        {
            ActiveAreaSelection = 0,
            CompactGeometryValidation = 1,
            ObstaclePlacement = 2,
            PiecePlacement = 3,
            PieceInsertionRetries = 4,
            ReverseScrambling = 5,
            ReverseWitnessValidation = 6,
            CandidateBfs = 7,
            CandidateAcceptanceAndFinalValidation = 8,
            // Phase 4 exclusive (non-overlapping) stages:
            DependencyPlanGeneration = 9,
            SharedGateConstruction = 10,
            DependencyConstruction = 11,
            TraceAnalysis = 12,
            ShortcutElimination = 13
        }

        public enum DependencyStageKind
        {
            InitialPosition = 0,
            TemporaryParking = 1,
            CorridorClearance = 2,
            Repositioning = 3,
            GateAccess = 4,
            FinalExit = 5
        }

        public sealed class DependencyNode
        {
            public int nodeId;
            public int pieceIndex;
            public string pieceId = "";
            public DependencyStageKind stageKind;
            public int stageSequence;
            public Vector2Int fromOrigin;
            public Vector2Int toOrigin;
            public int targetGateId = -1;
            public ExitDirection corridorSide;
            public int corridorCrossCoord;
            public bool satisfied;

            public DependencyNode Clone()
            {
                return new DependencyNode
                {
                    nodeId = nodeId,
                    pieceIndex = pieceIndex,
                    pieceId = pieceId,
                    stageKind = stageKind,
                    stageSequence = stageSequence,
                    fromOrigin = fromOrigin,
                    toOrigin = toOrigin,
                    targetGateId = targetGateId,
                    corridorSide = corridorSide,
                    corridorCrossCoord = corridorCrossCoord,
                    satisfied = satisfied
                };
            }
        }

        public sealed class DependencyConstraint
        {
            public int prerequisiteNodeId;
            public int dependentNodeId;
            public string reason = "";
            public ExitDirection corridorSide;
            public int blockingPieceIndex = -1;
            public int blockedPieceIndex = -1;

            public DependencyConstraint Clone()
            {
                return new DependencyConstraint
                {
                    prerequisiteNodeId = prerequisiteNodeId,
                    dependentNodeId = dependentNodeId,
                    reason = reason,
                    corridorSide = corridorSide,
                    blockingPieceIndex = blockingPieceIndex,
                    blockedPieceIndex = blockedPieceIndex
                };
            }
        }

        public sealed class SharedGateSlot
        {
            public int gateId;
            public ExitDirection side;
            public int gateStart;
            public int gateLen;
            public BlockColorType gateColor;
            public readonly List<int> assignedPieceIndices = new List<int>();
            public bool isSharedCorridor;

            public bool IsShared => assignedPieceIndices.Count >= 2;

            public SharedGateSlot Clone()
            {
                var copy = new SharedGateSlot
                {
                    gateId = gateId,
                    side = side,
                    gateStart = gateStart,
                    gateLen = gateLen,
                    gateColor = gateColor,
                    isSharedCorridor = isSharedCorridor
                };
                copy.assignedPieceIndices.AddRange(assignedPieceIndices);
                return copy;
            }
        }

        public sealed class SharedGatePlan
        {
            public readonly List<SharedGateSlot> gates = new List<SharedGateSlot>();
            public int rejectedSharedGateAttempts;

            public int SharedGateCount
            {
                get
                {
                    int c = 0;
                    for (int i = 0; i < gates.Count; i++)
                        if (gates[i] != null && gates[i].IsShared) c++;
                    return c;
                }
            }

            public int SharedCorridorCount
            {
                get
                {
                    int c = 0;
                    for (int i = 0; i < gates.Count; i++)
                        if (gates[i] != null && gates[i].isSharedCorridor) c++;
                    return c;
                }
            }

            public int PiecesUsingSharedGates
            {
                get
                {
                    var seen = new HashSet<int>();
                    for (int i = 0; i < gates.Count; i++)
                    {
                        var g = gates[i];
                        if (g == null || !g.IsShared) continue;
                        for (int j = 0; j < g.assignedPieceIndices.Count; j++)
                            seen.Add(g.assignedPieceIndices[j]);
                    }
                    return seen.Count;
                }
            }

            public SharedGatePlan Clone()
            {
                var copy = new SharedGatePlan
                {
                    rejectedSharedGateAttempts = rejectedSharedGateAttempts
                };
                for (int i = 0; i < gates.Count; i++)
                    copy.gates.Add(gates[i]?.Clone());
                return copy;
            }

            public void CopyFrom(SharedGatePlan other)
            {
                gates.Clear();
                if (other == null)
                {
                    rejectedSharedGateAttempts = 0;
                    return;
                }
                rejectedSharedGateAttempts = other.rejectedSharedGateAttempts;
                for (int i = 0; i < other.gates.Count; i++)
                    gates.Add(other.gates[i]?.Clone());
            }

            internal bool Validate(LevelData level, out string error)
            {
                error = null;
                if (level == null || level.pieces == null)
                {
                    error = "shared gate plan missing level";
                    return false;
                }
                int W = level.gridWidth;
                int H = level.gridHeight;
                var seenIds = new HashSet<int>();
                for (int i = 0; i < gates.Count; i++)
                {
                    var g = gates[i];
                    if (g == null)
                    {
                        error = $"null shared gate slot at {i}";
                        return false;
                    }
                    if (!seenIds.Add(g.gateId))
                    {
                        error = $"duplicate gateId {g.gateId}";
                        return false;
                    }
                    bool alongX = g.side == ExitDirection.Down || g.side == ExitDirection.Up;
                    int borderLen = alongX ? W : H;
                    if (g.gateLen <= 0 || g.gateStart < 1 || g.gateStart + g.gateLen - 1 > borderLen - 2)
                    {
                        error = $"gate {g.gateId} span [{g.gateStart},{g.gateStart + g.gateLen - 1}] out of perimeter bounds";
                        return false;
                    }
                    for (int k = 0; k < g.gateLen; k++)
                    {
                        Vector2Int pos = GetBorderCellPos(g.side, g.gateStart + k, W, H);
                        CellData cell = level.GetCell(pos.x, pos.y);
                        if (cell.cellType != CellType.ExitGate && cell.cellType != CellType.HalfExitGate)
                        {
                            error = $"gate {g.gateId} cell ({pos.x},{pos.y}) is {cell.cellType}, not a gate";
                            return false;
                        }
                        if (cell.exitDirection != g.side)
                        {
                            error = $"gate {g.gateId} direction mismatch at ({pos.x},{pos.y}): expected {g.side}, got {cell.exitDirection}";
                            return false;
                        }
                        if (cell.gateColorType != g.gateColor)
                        {
                            error = $"gate {g.gateId} color mismatch at ({pos.x},{pos.y}): expected {g.gateColor}, got {cell.gateColorType}";
                            return false;
                        }
                    }
                    for (int j = 0; j < g.assignedPieceIndices.Count; j++)
                    {
                        int pIdx = g.assignedPieceIndices[j];
                        if (pIdx < 0 || pIdx >= level.pieces.Count || level.pieces[pIdx] == null)
                        {
                            error = $"gate {g.gateId} references invalid pieceIndex {pIdx}";
                            return false;
                        }
                        var p = level.pieces[pIdx];
                        if (g.gateColor != BlockColorType.Universal && g.gateColor != p.colorType)
                        {
                            error = $"gate {g.gateId} color {g.gateColor} incompatible with piece {p.pieceId} ({p.colorType})";
                            return false;
                        }
                        if (!CanExitInDirection(p.moveRestriction, g.side))
                        {
                            error = $"gate {g.gateId} side {g.side} incompatible with piece {p.pieceId} restriction {p.moveRestriction}";
                            return false;
                        }
                        var offs = p.shape != null ? p.GetOrientedOffsets() : new List<Vector2Int> { Vector2Int.zero };
                        if (!TryGetExitEdge(offs, g.side, out _, out int edgeLen, out _) || edgeLen > g.gateLen)
                        {
                            error = $"piece {p.pieceId} edgeLen={edgeLen} does not fit gate {g.gateId} len={g.gateLen} on {g.side}";
                            return false;
                        }
                    }
                }
                return true;
            }
        }

        public enum DependencyPlanProvenance
        {
            None = 0,
            Construction = 1,
            ReconstructedFromBfsTrace = 2
        }

        public sealed class DependencyPlan
        {
            public readonly List<DependencyNode> nodes = new List<DependencyNode>();
            public readonly List<DependencyConstraint> constraints = new List<DependencyConstraint>();
            public SharedGatePlan sharedGatePlan = new SharedGatePlan();
            public int dependencyDepth;
            public int stagedPieceCount;
            public int repositionedPieceCount;
            public int satisfiedDependencyCount;
            public string boardFingerprint = "";
            public bool isValid;
            public string invalidationReason = "";
            public DependencyPlanProvenance provenance = DependencyPlanProvenance.Construction;
            private int nextNodeId = 1;

            public int AllocateNodeId() => nextNodeId++;

            public void Invalidate(string reason)
            {
                nodes.Clear();
                constraints.Clear();
                if (sharedGatePlan == null) sharedGatePlan = new SharedGatePlan();
                sharedGatePlan.gates.Clear();
                dependencyDepth = 0;
                stagedPieceCount = 0;
                repositionedPieceCount = 0;
                satisfiedDependencyCount = 0;
                boardFingerprint = "";
                isValid = false;
                invalidationReason = string.IsNullOrEmpty(reason) ? "invalidated" : reason;
                provenance = DependencyPlanProvenance.None;
            }

            internal bool IsValidForBoard(LevelData level)
            {
                return isValid
                    && level != null
                    && !string.IsNullOrEmpty(boardFingerprint)
                    && boardFingerprint == ComputeSearchFingerprint(level, false);
            }

            public DependencyPlan Clone()
            {
                var copy = new DependencyPlan
                {
                    sharedGatePlan = sharedGatePlan != null ? sharedGatePlan.Clone() : new SharedGatePlan(),
                    dependencyDepth = dependencyDepth,
                    stagedPieceCount = stagedPieceCount,
                    repositionedPieceCount = repositionedPieceCount,
                    satisfiedDependencyCount = satisfiedDependencyCount,
                    boardFingerprint = boardFingerprint ?? "",
                    isValid = isValid,
                    invalidationReason = invalidationReason ?? "",
                    provenance = provenance,
                    nextNodeId = nextNodeId
                };
                for (int i = 0; i < nodes.Count; i++)
                    copy.nodes.Add(nodes[i]?.Clone());
                for (int i = 0; i < constraints.Count; i++)
                    copy.constraints.Add(constraints[i]?.Clone());
                return copy;
            }

            public void CopyFrom(DependencyPlan other)
            {
                nodes.Clear();
                constraints.Clear();
                if (other == null)
                {
                    sharedGatePlan = new SharedGatePlan();
                    dependencyDepth = 0;
                    stagedPieceCount = 0;
                    repositionedPieceCount = 0;
                    satisfiedDependencyCount = 0;
                    boardFingerprint = "";
                    isValid = false;
                    invalidationReason = "";
                    provenance = DependencyPlanProvenance.None;
                    nextNodeId = 1;
                    return;
                }
                for (int i = 0; i < other.nodes.Count; i++)
                    nodes.Add(other.nodes[i]?.Clone());
                for (int i = 0; i < other.constraints.Count; i++)
                    constraints.Add(other.constraints[i]?.Clone());
                if (sharedGatePlan == null) sharedGatePlan = new SharedGatePlan();
                sharedGatePlan.CopyFrom(other.sharedGatePlan);
                dependencyDepth = other.dependencyDepth;
                stagedPieceCount = other.stagedPieceCount;
                repositionedPieceCount = other.repositionedPieceCount;
                satisfiedDependencyCount = other.satisfiedDependencyCount;
                boardFingerprint = other.boardFingerprint ?? "";
                isValid = other.isValid;
                invalidationReason = other.invalidationReason ?? "";
                provenance = other.provenance;
                nextNodeId = other.nextNodeId;
            }

            private static bool IsPieceWalkableAt(LevelData level, List<Vector2Int> offsets, Vector2Int origin)
            {
                int W = level.gridWidth;
                int H = level.gridHeight;
                for (int k = 0; k < offsets.Count; k++)
                {
                    int cx = origin.x + offsets[k].x;
                    int cy = origin.y + offsets[k].y;
                    if (cx < 1 || cx > W - 2 || cy < 1 || cy > H - 2)
                        return false;
                    if (level.GetCell(cx, cy).cellType != CellType.Walkable)
                        return false;
                }
                return true;
            }

            internal bool Validate(LevelData level, out string error)
            {
                bool Fail(string msg, out string errOut)
                {
                    errOut = msg;
                    isValid = false;
                    invalidationReason = msg ?? "validation failed";
                    boardFingerprint = "";
                    return false;
                }

                error = null;
                if (level == null || level.pieces == null)
                    return Fail("dependency plan missing level", out error);
                if (nodes.Count == 0)
                    return Fail("dependency plan has no nodes", out error);

                int pieceCount = level.pieces.Count;
                var idToIndex = new Dictionary<int, int>(nodes.Count);
                var pieceNodeCounts = new Dictionary<int, int>();
                var repositionedPieces = new HashSet<int>();
                var gateById = new Dictionary<int, SharedGateSlot>();
                if (sharedGatePlan != null)
                {
                    for (int gi = 0; gi < sharedGatePlan.gates.Count; gi++)
                    {
                        var gs = sharedGatePlan.gates[gi];
                        if (gs != null && !gateById.ContainsKey(gs.gateId))
                            gateById[gs.gateId] = gs;
                    }
                }
                var pieceOffsets = new List<Vector2Int>[pieceCount];
                for (int pi = 0; pi < pieceCount; pi++)
                {
                    var p = level.pieces[pi];
                    pieceOffsets[pi] = (p != null && p.shape != null)
                        ? p.GetOrientedOffsets()
                        : new List<Vector2Int> { Vector2Int.zero };
                }
                int satisfied = 0;

                for (int i = 0; i < nodes.Count; i++)
                {
                    var node = nodes[i];
                    if (node == null)
                        return Fail($"null dependency node at index {i}", out error);
                    if (!idToIndex.TryAdd(node.nodeId, i))
                        return Fail($"duplicate nodeId {node.nodeId}", out error);
                    if (node.pieceIndex < 0 || node.pieceIndex >= pieceCount || level.pieces[node.pieceIndex] == null)
                        return Fail($"node {node.nodeId} references invalid pieceIndex {node.pieceIndex}", out error);
                    var piece = level.pieces[node.pieceIndex];
                    if (!string.IsNullOrEmpty(node.pieceId) && (piece.pieceId ?? "") != node.pieceId)
                        return Fail($"node {node.nodeId} pieceId mismatch: expected {node.pieceId}, got {piece.pieceId}", out error);

                    var offs = pieceOffsets[node.pieceIndex];
                    if (node.stageKind == DependencyStageKind.InitialPosition && node.fromOrigin != Vector2Int.zero && node.fromOrigin != piece.originPosition)
                        return Fail($"node {node.nodeId} InitialPosition {node.fromOrigin} != piece origin {piece.originPosition}", out error);

                    if (node.fromOrigin != node.toOrigin)
                    {
                        Vector2Int delta = node.toOrigin - node.fromOrigin;
                        if (delta.x != 0 && delta.y != 0)
                            return Fail($"node {node.nodeId} has non-axis-aligned movement {node.fromOrigin}->{node.toOrigin}", out error);
                        Vector2Int dir = new Vector2Int(Math.Sign(delta.x), Math.Sign(delta.y));
                        if (!CanMoveInDirection(piece.moveRestriction, dir))
                            return Fail($"node {node.nodeId} violates movement restriction {piece.moveRestriction} for dir {dir}", out error);

                        int dist = Math.Max(Math.Abs(delta.x), Math.Abs(delta.y));
                        for (int step = 0; step <= dist; step++)
                        {
                            Vector2Int pos = node.fromOrigin + dir * step;
                            if (!IsPieceWalkableAt(level, offs, pos))
                                return Fail($"node {node.nodeId} corridor blocked at {pos} ({node.fromOrigin}->{node.toOrigin})", out error);
                        }
                    }
                    else if (node.fromOrigin != Vector2Int.zero && !IsPieceWalkableAt(level, offs, node.fromOrigin))
                    {
                        return Fail($"node {node.nodeId} position {node.fromOrigin} is not walkable", out error);
                    }

                    if (node.targetGateId > 0)
                    {
                        if (!gateById.TryGetValue(node.targetGateId, out SharedGateSlot slot))
                            return Fail($"node {node.nodeId} references missing gateId {node.targetGateId}", out error);
                        if ((node.stageKind == DependencyStageKind.GateAccess || node.stageKind == DependencyStageKind.FinalExit)
                            && slot.side != node.corridorSide)
                            return Fail($"node {node.nodeId} corridorSide {node.corridorSide} mismatches gate {slot.gateId} side {slot.side}", out error);
                        if (slot.gateColor != BlockColorType.Universal && slot.gateColor != piece.colorType)
                            return Fail($"node {node.nodeId} piece color {piece.colorType} incompatible with gate {slot.gateId} color {slot.gateColor}", out error);
                    }

                    pieceNodeCounts[node.pieceIndex] = pieceNodeCounts.TryGetValue(node.pieceIndex, out int prev) ? prev + 1 : 1;
                    if (node.stageKind == DependencyStageKind.TemporaryParking
                        || node.stageKind == DependencyStageKind.CorridorClearance
                        || node.stageKind == DependencyStageKind.Repositioning)
                    {
                        repositionedPieces.Add(node.pieceIndex);
                    }
                    if (node.satisfied) satisfied++;
                }

                int nodeCount = nodes.Count;
                var adj = new List<int>[nodeCount];
                for (int i = 0; i < nodeCount; i++) adj[i] = new List<int>();
                var indegree = new int[nodeCount];

                for (int i = 0; i < constraints.Count; i++)
                {
                    var c = constraints[i];
                    if (c == null)
                        return Fail($"null dependency constraint at index {i}", out error);
                    if (c.prerequisiteNodeId == c.dependentNodeId)
                        return Fail($"invalid self-prerequisite on node {c.prerequisiteNodeId}", out error);
                    if (!idToIndex.TryGetValue(c.prerequisiteNodeId, out int u))
                        return Fail($"missing prerequisite nodeId {c.prerequisiteNodeId}", out error);
                    if (!idToIndex.TryGetValue(c.dependentNodeId, out int v))
                        return Fail($"missing dependent nodeId {c.dependentNodeId}", out error);
                    if (c.blockingPieceIndex >= pieceCount)
                        return Fail($"constraint {i} invalid blockingPieceIndex {c.blockingPieceIndex}", out error);
                    if (c.blockedPieceIndex >= pieceCount)
                        return Fail($"constraint {i} invalid blockedPieceIndex {c.blockedPieceIndex}", out error);
                    if (c.reason == "clear_exit_corridor" && c.blockedPieceIndex >= 0
                        && !CanExitInDirection(level.pieces[c.blockedPieceIndex].moveRestriction, c.corridorSide))
                        return Fail($"constraint {i} clear_exit_corridor side {c.corridorSide} illegal for piece {c.blockedPieceIndex}", out error);
                    adj[u].Add(v);
                    indegree[v]++;
                }

                // Kahn's topological sort: guarantees acyclic action-stage DAG and computes exact longest depth.
                var queue = new Queue<int>(nodeCount);
                var depth = new int[nodeCount];
                for (int i = 0; i < nodeCount; i++)
                {
                    if (indegree[i] == 0)
                    {
                        queue.Enqueue(i);
                        depth[i] = 1;
                    }
                }
                int visited = 0;
                int maxDepth = 0;
                while (queue.Count > 0)
                {
                    int u = queue.Dequeue();
                    visited++;
                    if (depth[u] > maxDepth) maxDepth = depth[u];
                    var outs = adj[u];
                    for (int k = 0; k < outs.Count; k++)
                    {
                        int v = outs[k];
                        if (depth[u] + 1 > depth[v]) depth[v] = depth[u] + 1;
                        indegree[v]--;
                        if (indegree[v] == 0) queue.Enqueue(v);
                    }
                }
                if (visited != nodeCount)
                    return Fail($"circular prerequisite detected (visited {visited}/{nodeCount} nodes)", out error);

                if (sharedGatePlan != null && !sharedGatePlan.Validate(level, out string gateErr))
                    return Fail(gateErr, out error);

                int staged = 0;
                foreach (var kv in pieceNodeCounts)
                    if (kv.Value >= 2) staged++;

                dependencyDepth = maxDepth;
                stagedPieceCount = staged;
                repositionedPieceCount = repositionedPieces.Count;
                satisfiedDependencyCount = satisfied;
                boardFingerprint = ComputeSearchFingerprint(level, false);
                isValid = true;
                invalidationReason = "";
                return true;
            }
        }

        public sealed class DependencyConstructionMetrics
        {
            public bool dependencyPlanAvailable;
            public string dependencyPlanUnavailableReason = "";
            public DependencyPlanProvenance dependencyPlanProvenance = DependencyPlanProvenance.None;
            public int plannedDependencyNodes;
            public int plannedDependencyEdges;
            public int dependencyDepth;
            public int stagedPieceCount;
            public int repositionedPieceCount;
            public int sharedGateCount;
            public int sharedCorridorCount;
            public int piecesUsingSharedGates;
            public int satisfiedDependencies;
            public int rejectedDependencyPlans;
            public int dependencyConstructionFailures;
            public int shortcutsIdentified;
            public int dependencyBypassesDetected;
            public int mutationsAttempted;
            public int mutationsAccepted;
            public int mutationsRejected;
            public int refinementBfsCalls;
            public int duplicateFingerprintsSkipped;
            public int movesBeforeTraceRefine;
            public int movesAfterTraceRefine;

            public void CopyFrom(DependencyConstructionMetrics other)
            {
                if (other == null) return;
                dependencyPlanAvailable = other.dependencyPlanAvailable;
                dependencyPlanUnavailableReason = other.dependencyPlanUnavailableReason ?? "";
                dependencyPlanProvenance = other.dependencyPlanProvenance;
                plannedDependencyNodes = other.plannedDependencyNodes;
                plannedDependencyEdges = other.plannedDependencyEdges;
                dependencyDepth = other.dependencyDepth;
                stagedPieceCount = other.stagedPieceCount;
                repositionedPieceCount = other.repositionedPieceCount;
                sharedGateCount = other.sharedGateCount;
                sharedCorridorCount = other.sharedCorridorCount;
                piecesUsingSharedGates = other.piecesUsingSharedGates;
                satisfiedDependencies = other.satisfiedDependencies;
                rejectedDependencyPlans = other.rejectedDependencyPlans;
                dependencyConstructionFailures = other.dependencyConstructionFailures;
                shortcutsIdentified = other.shortcutsIdentified;
                dependencyBypassesDetected = other.dependencyBypassesDetected;
                mutationsAttempted = other.mutationsAttempted;
                mutationsAccepted = other.mutationsAccepted;
                mutationsRejected = other.mutationsRejected;
                refinementBfsCalls = other.refinementBfsCalls;
                duplicateFingerprintsSkipped = other.duplicateFingerprintsSkipped;
                movesBeforeTraceRefine = other.movesBeforeTraceRefine;
                movesAfterTraceRefine = other.movesAfterTraceRefine;
            }

            public void PopulateFromPlan(DependencyPlan plan, LevelData level = null)
            {
                bool valid = plan != null && (level != null ? plan.IsValidForBoard(level) : plan.isValid);
                if (!valid)
                {
                    dependencyPlanAvailable = false;
                    dependencyPlanUnavailableReason = plan == null
                        ? "unavailable"
                        : (!string.IsNullOrEmpty(plan.invalidationReason) ? plan.invalidationReason : "stale_board_fingerprint");
                    dependencyPlanProvenance = DependencyPlanProvenance.None;
                    plannedDependencyNodes = 0;
                    plannedDependencyEdges = 0;
                    dependencyDepth = 0;
                    stagedPieceCount = 0;
                    repositionedPieceCount = 0;
                    sharedGateCount = 0;
                    sharedCorridorCount = 0;
                    piecesUsingSharedGates = 0;
                    satisfiedDependencies = 0;
                    return;
                }
                dependencyPlanAvailable = true;
                dependencyPlanUnavailableReason = "";
                dependencyPlanProvenance = plan.provenance;
                plannedDependencyNodes = plan.nodes.Count;
                plannedDependencyEdges = plan.constraints.Count;
                dependencyDepth = plan.dependencyDepth;
                stagedPieceCount = plan.stagedPieceCount;
                repositionedPieceCount = plan.repositionedPieceCount;
                satisfiedDependencies = plan.satisfiedDependencyCount;
                if (plan.sharedGatePlan != null)
                {
                    sharedGateCount = plan.sharedGatePlan.SharedGateCount;
                    sharedCorridorCount = plan.sharedGatePlan.SharedCorridorCount;
                    piecesUsingSharedGates = plan.sharedGatePlan.PiecesUsingSharedGates;
                }
                else
                {
                    sharedGateCount = 0;
                    sharedCorridorCount = 0;
                    piecesUsingSharedGates = 0;
                }
            }

            public string FormatSummary()
            {
                string availTag = dependencyPlanAvailable
                    ? $"planAvail=True(prov={dependencyPlanProvenance})"
                    : $"planAvail=False({dependencyPlanUnavailableReason},prov={dependencyPlanProvenance})";
                return $"{availTag} " +
                       $"dep(nodes/edges/depth/staged/repos)={plannedDependencyNodes}/{plannedDependencyEdges}/{dependencyDepth}/{stagedPieceCount}/{repositionedPieceCount} " +
                       $"shared(gates/corridors/pieces)={sharedGateCount}/{sharedCorridorCount}/{piecesUsingSharedGates} " +
                       $"depPlan(rej/fail/sat)={rejectedDependencyPlans}/{dependencyConstructionFailures}/{satisfiedDependencies} " +
                       $"traceRefine(shortcuts/bypasses/att/acc/rej/dupFp/bfs)={shortcutsIdentified}/{dependencyBypassesDetected}/{mutationsAttempted}/{mutationsAccepted}/{mutationsRejected}/{duplicateFingerprintsSkipped}/{refinementBfsCalls} " +
                       $"traceMoves={movesBeforeTraceRefine}->{movesAfterTraceRefine}";
            }
        }

        public struct StageProfileStats
        {
            public long elapsedTicks;
            public int invocations;
            public int successes;
            public int failures;
            public int retries;
            public double ElapsedMs => System.Diagnostics.Stopwatch.Frequency > 0
                ? elapsedTicks * 1000.0 / System.Diagnostics.Stopwatch.Frequency
                : 0.0;
        }

        public sealed class GenerationProfilingReport
        {
            public readonly StageProfileStats[] stages = new StageProfileStats[14];
            public double totalElapsedMs;
            public double budgetSeconds;
            public double remainingBudgetSeconds;
            public int outerAttemptsStarted;
            public int outerAttemptsCompleted;
            public int innerRetries;
            public int layoutsConstructed;
            public int layoutsRejectedBeforeBfs;
            public int bfsCalls;
            public int candidateBfsFirstPasses;
            public int candidateBfsEscalations;
            public int candidatesVerified;
            public int candidatesSaved;
            public int finalMoves;
            public bool success;
            public bool isDraft;
            public string stopReason = "";
            public string timeoutStage = "";
            public string errorMessage = "";
            public string userSettingsSummary = "";
            public string effectiveSettingsSummary = "";
            public int activeAreaCacheHits;
            public int activeAreaCacheMisses;
            public DependencyConstructionMetrics dependencyMetrics = new DependencyConstructionMetrics();
            public readonly List<string> eventLog = new List<string>(64);

            public void Record(GenerationProfileStage stage, long startTicks, bool succeeded, int retriesAdded = 0)
            {
                int idx = (int)stage;
                if (idx < 0 || idx >= stages.Length) return;
                long delta = System.Diagnostics.Stopwatch.GetTimestamp() - startTicks;
                if (delta < 0) delta = 0;
                stages[idx].elapsedTicks += delta;
                stages[idx].invocations++;
                if (succeeded) stages[idx].successes++;
                else stages[idx].failures++;
                stages[idx].retries += retriesAdded;
            }

            public void RecordDelta(GenerationProfileStage stage, long elapsedTicks, bool succeeded, int retriesAdded = 0)
            {
                int idx = (int)stage;
                if (idx < 0 || idx >= stages.Length) return;
                if (elapsedTicks < 0) elapsedTicks = 0;
                stages[idx].elapsedTicks += elapsedTicks;
                stages[idx].invocations++;
                if (succeeded) stages[idx].successes++;
                else stages[idx].failures++;
                stages[idx].retries += retriesAdded;
            }

            public void AddEvent(string message)
            {
                if (eventLog.Count < 256 && !string.IsNullOrEmpty(message))
                    eventLog.Add(message);
            }

            public string FormatReport()
            {
                double phase4SumMs = 0.0;
                for (int i = 9; i < stages.Length; i++)
                    phase4SumMs += stages[i].ElapsedMs;
                double legacyLeafSumMs =
                    stages[(int)GenerationProfileStage.ActiveAreaSelection].ElapsedMs
                    + stages[(int)GenerationProfileStage.CompactGeometryValidation].ElapsedMs
                    + stages[(int)GenerationProfileStage.ObstaclePlacement].ElapsedMs
                    + stages[(int)GenerationProfileStage.PieceInsertionRetries].ElapsedMs
                    + stages[(int)GenerationProfileStage.ReverseScrambling].ElapsedMs
                    + stages[(int)GenerationProfileStage.ReverseWitnessValidation].ElapsedMs
                    + stages[(int)GenerationProfileStage.CandidateBfs].ElapsedMs
                    + stages[(int)GenerationProfileStage.CandidateAcceptanceAndFinalValidation].ElapsedMs;

                var sb = new System.Text.StringBuilder(3072);
                sb.AppendLine("=== Phase 4 Generation Profiling Report ===");
                sb.AppendLine($"user=({userSettingsSummary})");
                sb.AppendLine($"effective=({effectiveSettingsSummary})");
                sb.AppendLine(
                    $"totalElapsedMs={totalElapsedMs:0.00} budgetSec={budgetSeconds:0.00} remainSec={remainingBudgetSeconds:0.00} " +
                    $"success={success} draft={isDraft} finalMoves={finalMoves} stop={stopReason} timeoutStage=({timeoutStage})");
                sb.AppendLine(
                    $"outerAttemptsStarted={outerAttemptsStarted} outerAttemptsCompleted={outerAttemptsCompleted} innerRetries={innerRetries} " +
                    $"layoutsConstructed={layoutsConstructed} layoutsRejectedBeforeBfs={layoutsRejectedBeforeBfs} " +
                    $"bfsCalls={bfsCalls} candBFS(1st/esc)={candidateBfsFirstPasses}/{candidateBfsEscalations} " +
                    $"candidatesVerified={candidatesVerified} candidatesSaved={candidatesSaved} " +
                    $"activeAreaCache(hits/misses)={activeAreaCacheHits}/{activeAreaCacheMisses}");
                sb.AppendLine(
                    $"timingNote: Phase 4 stages [9..13] are strictly exclusive/non-overlapping (phase4SumMs={phase4SumMs:0.00}). " +
                    $"Legacy PiecePlacement [3] is a wall-clock container around insertion/scrambling; non-container leaf sum={legacyLeafSumMs:0.00}ms, " +
                    $"combinedExclusiveSumMs={legacyLeafSumMs + phase4SumMs:0.00}ms vs totalElapsedMs={totalElapsedMs:0.00}ms.");
                if (!string.IsNullOrEmpty(errorMessage))
                    sb.AppendLine($"error={errorMessage}");
                sb.AppendLine();
                sb.AppendLine("| Stage | ElapsedMs | Invocations | Success | Fail | Retries |");
                sb.AppendLine("|---|---:|---:|---:|---:|---:|");
                for (int i = 0; i < stages.Length; i++)
                {
                    var st = stages[i];
                    sb.AppendLine($"| {(GenerationProfileStage)i} | {st.ElapsedMs:0.00} | {st.invocations} | {st.successes} | {st.failures} | {st.retries} |");
                }
                sb.AppendLine();
                sb.AppendLine("## Phase 4 Dependency & Trace-Refinement Metrics");
                sb.AppendLine(dependencyMetrics != null ? dependencyMetrics.FormatSummary() : "none");
                if (eventLog.Count > 0)
                {
                    sb.AppendLine();
                    sb.AppendLine("## Event Timeline");
                    for (int i = 0; i < eventLog.Count; i++)
                        sb.AppendLine("- " + eventLog[i]);
                }
                return sb.ToString();
            }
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
            /// <summary>Свідок, який належить саме цьому повернутому кандидату (null, якщо недоступний).</summary>
            public ReverseWitness reverseWitness;
            /// <summary>Чесний звіт про запитані та фактично застосовані опційні механіки.</summary>
            public OptionalMechanicsReport mechanicsReport;
            /// <summary>True, якщо частину явно запитаних опційних механік не вдалося застосувати.</summary>
            public bool hasMechanicWarning;
            /// <summary>Структуровані діагностичні метрики цього запуску.</summary>
            public GenerationDiagnosticsSnapshot diagnostics;
        }

        public struct ReverseWitnessSnapshot
        {
            public int operationCount;
            public bool replaySucceeded;
            public string failureReason;
            public int failureOperationIndex;
            public int witnessMoves;
            public WitnessBfsDivergence lastDivergence;
            public string boardFingerprint;
        }

        public sealed class WitnessBfsDivergence
        {
            public int candidateId;
            public string boardFingerprint;
            public int operationIndex;
            public int pieceIndex;
            public string pieceId;
            public string sourceState;
            public string intendedDestinationState;
            public string actualSuccessorState;
            public string moveKind;
            public int slideDistance;
            public string autoExitResults;
            public string gateColorValidation;
            public string mismatchReason;

            public string FormatReport()
            {
                return $"Witness/BFS divergence [cand={candidateId}, op={operationIndex}, piece={pieceIndex}:{pieceId}, " +
                       $"move={moveKind}, dist={slideDistance}, reason={mismatchReason}] " +
                       $"src=[{sourceState}] intended=[{intendedDestinationState}] actual=[{actualSuccessorState}] " +
                       $"autoExits=[{autoExitResults}] gateColor=[{gateColorValidation}] fpLen={(boardFingerprint != null ? boardFingerprint.Length : 0)}";
            }
        }

        public sealed class InternalRetryDiagnostic
        {
            public int outerAttemptIndex;
            public int internalRetryIndex;
            public BoardArchetype userRequestedArchetype;
            public BoardArchetype effectiveArchetype;
            public int actualGridWidth;
            public int actualGridHeight;
            public int activeAreaWidth;
            public int activeAreaHeight;
            public CompactGeometryPattern compactPattern;
            public int actualObstacleCount;
            public int pieceCount;
            public int shapePoolSize;
            public readonly List<string> selectedShapeIds = new List<string>();
            public bool placementSucceeded;
            public string placementFailureReason = "";
            public string miniScrambleResult = "not_run";
            public string deepScrambleResult = "not_run";
            public string reverseWitnessResult = "not_run";
            public float globalTimeRemainingSeconds = -1f;
            public bool succeeded;

            public string FormatBrief()
            {
                string shapes = selectedShapeIds.Count > 0 ? string.Join(",", selectedShapeIds) : "none";
                string remain = globalTimeRemainingSeconds < 0f ? "unlimited" : $"{globalTimeRemainingSeconds:0.0}s";
                string activeInfo = activeAreaWidth > 0 ? $" active={activeAreaWidth}x{activeAreaHeight} pat={compactPattern}" : "";
                return $"retry[{outerAttemptIndex}.{internalRetryIndex}]: userArch={userRequestedArchetype} effArch={effectiveArchetype} " +
                       $"grid={actualGridWidth}x{actualGridHeight}{activeInfo} obs={actualObstacleCount} pieces={pieceCount} " +
                       $"pool={shapePoolSize} shapes=[{shapes}] placed={placementSucceeded}" +
                       (string.IsNullOrEmpty(placementFailureReason) ? "" : $"({placementFailureReason})") +
                       $" mini={miniScrambleResult} deep={deepScrambleResult} witness={reverseWitnessResult} remain={remain} ok={succeeded}";
            }
        }

        public sealed class CandidateDiagnostics
        {
            public int OuterAttemptIndex;
            public BoardArchetype UserRequestedArchetype;
            public BoardArchetype BuildArchetype;
            public readonly List<InternalRetryDiagnostic> InternalRetries = new List<InternalRetryDiagnostic>();
            public readonly List<string> SelectedShapeIds = new List<string>();
            public WitnessBfsDivergence LastDivergence;
            public bool WitnessValid;
            public int WitnessMoves;
            public string FailureCategory = "";
        }

        public sealed class GenerationCandidate
        {
            public int CandidateId;
            public LevelData LevelData;
            public ReverseWitness ReverseWitness;
            public DependencyPlan DependencyPlan;
            public SolverResult SolverResult;
            public CandidateDiagnostics CandidateDiagnostics = new CandidateDiagnostics();
            public GenerationSettings AttemptSettings;
            public bool WitnessInvalidatedByForwardRefinement;
        }

        public sealed class OptionalMechanicsReport
        {
            public int requestedFrozenPieces;
            public int requestedFrozenGates;
            public int requestedDoubleBlocks;
            public int requestedMovableBarriers;
            public int requestedMysteryBlocks;

            public int appliedFrozenPieces;
            public int appliedFrozenGates;
            public int appliedDoubleBlocks;
            public int appliedMovableBarriers;
            public int appliedMysteryBlocks;

            public readonly List<string> skippedDueToNoSolution = new List<string>();
            public readonly List<string> skippedDueToStateLimit = new List<string>();
            public readonly List<string> skippedDueToTimeBudget = new List<string>();
            public readonly List<string> skippedDueToOther = new List<string>();
            public string finalEffectiveMechanicsSummary = "";

            public bool HasUnmetRequestedMechanics =>
                appliedFrozenPieces < requestedFrozenPieces
                || appliedFrozenGates < requestedFrozenGates
                || appliedDoubleBlocks < requestedDoubleBlocks
                || appliedMovableBarriers < requestedMovableBarriers
                || appliedMysteryBlocks < requestedMysteryBlocks;

            public void RecordSkip(string feature, BfsStopReason reason, string detail = null)
            {
                string tag = string.IsNullOrEmpty(detail) ? $"{feature} ({reason})" : $"{feature} ({reason}: {detail})";
                if (reason == BfsStopReason.NoSolution)
                    skippedDueToNoSolution.Add(tag);
                else if (reason == BfsStopReason.StateLimitReached)
                    skippedDueToStateLimit.Add(tag);
                else if (reason == BfsStopReason.TimeBudgetExceeded || reason == BfsStopReason.Cancelled)
                    skippedDueToTimeBudget.Add(tag);
                else
                    skippedDueToOther.Add(tag);
            }

            public void RefreshSummary()
            {
                finalEffectiveMechanicsSummary =
                    $"ice={appliedFrozenPieces}/{requestedFrozenPieces}, " +
                    $"iceGates={appliedFrozenGates}/{requestedFrozenGates}, " +
                    $"doubles={appliedDoubleBlocks}/{requestedDoubleBlocks}, " +
                    $"barriers={appliedMovableBarriers}/{requestedMovableBarriers}, " +
                    $"mystery={appliedMysteryBlocks}/{requestedMysteryBlocks}";
            }

            public string FormatSummary()
            {
                RefreshSummary();
                var sb = new System.Text.StringBuilder(160);
                sb.Append("механіки: ").Append(finalEffectiveMechanicsSummary);
                if (skippedDueToNoSolution.Count > 0)
                    sb.Append(" | NoSolution: ").Append(string.Join(", ", skippedDueToNoSolution));
                if (skippedDueToStateLimit.Count > 0)
                    sb.Append(" | StateLimitReached: ").Append(string.Join(", ", skippedDueToStateLimit));
                if (skippedDueToTimeBudget.Count > 0)
                    sb.Append(" | TimeBudgetExceeded: ").Append(string.Join(", ", skippedDueToTimeBudget));
                if (skippedDueToOther.Count > 0)
                    sb.Append(" | Other: ").Append(string.Join(", ", skippedDueToOther));
                return sb.ToString();
            }
        }

        public sealed class GenerationDiagnosticsSnapshot
        {
            public string userSettingsSummary = "";
            public string effectiveSettingsSummary = "";
            public int outerAttemptsStarted;
            public int buildAttempts;
            public int internalRetries;
            public int layoutsConstructed;
            public int layoutsRejectedBeforeBfs;
            public int bfsCalls;
            public int reverseWitnessValidCount;
            public int reverseWitnessFailureCount;
            public int solverWitnessMismatchCount;
            public bool finalWitnessValid;
            public bool finalWitnessInvalidatedByRefinement;
            public int bfsVerifiedCount;
            public int bfsNoSolutionCount;
            public int bfsStateLimitReachedCount;
            public int bfsTimeBudgetExceededCount;
            public int bfsCancelledCount;
            public int bfsInvalidInitialCount;
            public int bfsOptimalityUnprovenCount;
            public int candidateBfsFirstPasses;
            public int candidateBfsEscalations;
            public int verifiedCandidatesSaved;
            public bool refinementStarted;
            public int movesBeforeRefinement;
            public int movesAfterRefinement;
            public int emptyCellPctBefore;
            public int emptyCellPctAfter;
            public int finalEmptyCellPct;
            public int nearGateBefore;
            public int nearGateAfter;
            public int finalNearGateCount;
            public int finalPieceCount;
            public int finalObstacleCount;
            public int activeAreaWidth;
            public int activeAreaHeight;
            public int finalGridWidth;
            public int finalGridHeight;
            public CompactGeometryPattern compactPattern;
            public int pieceOccupancyPct;
            public int obstacleOccupancyPct;
            public int combinedOccupancyPct;
            public int piecesWithBlockedDirectExit;
            public int blockingEdgeCount;
            public bool hasBlockingCycle;
            public int finalBfsExploredStates;
            public double finalBfsElapsedMs;
            public double elapsedSeconds;
            public double remainingBudgetSeconds;
            public string stopReason = "";
            public int finalMoves;
            public bool finalSuccess;
            public bool finalIsDraft;
            public bool finalUsedFallback;
            public bool passesStructuralRequirements;
            public string structuralReport = "";
            public OptionalMechanicsReport mechanicsReport;
            public DependencyConstructionMetrics dependencyMetrics = new DependencyConstructionMetrics();
            public readonly List<string> selectedShapeIds = new List<string>();
        }

        internal static bool CanPerformAnyPlayerAction(MoveRestriction restriction)
        {
            return restriction != MoveRestriction.Locked;
        }

        internal static bool CanMoveInDirection(MoveRestriction restriction, Vector2Int dir)
        {
            if (dir == Vector2Int.zero || (dir.x != 0 && dir.y != 0)) return false;
            return restriction switch
            {
                MoveRestriction.Free => true,
                MoveRestriction.HorizontalOnly => dir.y == 0,
                MoveRestriction.VerticalOnly => dir.x == 0,
                _ => false
            };
        }

        internal static bool CanExitInDirection(MoveRestriction restriction, Vector2Int dir)
        {
            // Matches runtime LevelMovementValidator.CheckIfPieceExits (line 196): Locked blocks both manual and auto exit.
            return CanMoveInDirection(restriction, dir);
        }

        internal static bool CanExitInDirection(MoveRestriction restriction, ExitDirection dir)
        {
            return dir switch
            {
                ExitDirection.Up => CanExitInDirection(restriction, Vector2Int.up),
                ExitDirection.Down => CanExitInDirection(restriction, Vector2Int.down),
                ExitDirection.Left => CanExitInDirection(restriction, Vector2Int.left),
                ExitDirection.Right => CanExitInDirection(restriction, Vector2Int.right),
                _ => false
            };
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

        internal static int LastFinalVerificationBfsCalls { get; private set; }
        internal static bool LastFinalVerificationReusedPrevious { get; private set; }

        internal static void VerifyFinalLevelBoard(
            LevelData level,
            SolverResult previous,
            int finalCap,
            out SolverResult verified,
            out SolverResult bound,
            out bool accepted,
            out bool freshSuccess,
            out bool reusedPrevious,
            out string diagnosticLog)
        {
            bool prevVerified = IsVerifiedSolutionForBoard(level, previous, false);
            string currentFp = ComputeSearchFingerprint(level, false);
            bool fpMatches = !string.IsNullOrEmpty(previous.boardFingerprint) && previous.boardFingerprint == currentFp;

            if (prevVerified)
            {
                reusedPrevious = true;
                LastFinalVerificationReusedPrevious = true;
                LastFinalVerificationBfsCalls = 0;
                verified = previous;
                bound = previous;
                accepted = true;
                freshSuccess = true;
            }
            else
            {
                reusedPrevious = false;
                LastFinalVerificationReusedPrevious = false;
                LastFinalVerificationBfsCalls = 1;
                verified = finalCap >= HighTargetCustomBfsStates
                    ? SolveHighTargetCandidateBfs(level, null, "фінальна перевірка")
                    : SolveLevelBFS(level, finalCap, null);
                accepted = TryAcceptFreshBoardVerification(level, verified, previous, out bound, out freshSuccess);
            }

            int verifiedTraceCount = verified.solutionTrace != null ? verified.solutionTrace.Count : 0;
            int previousTraceCount = previous.solutionTrace != null ? previous.solutionTrace.Count : 0;
            double elapsedSec = activeSolveWatch != null ? activeSolveWatch.Elapsed.TotalSeconds : 0.0;
            float remainSec = GetRemainingBudgetSeconds();
            string remainStr = remainSec < 0f ? "unlimited" : $"{remainSec:0.00}s";

            diagnosticLog =
                $"finalVerify: reusedPrevious={reusedPrevious}, " +
                $"verified=({verified.stopReason}, moves={verified.optimalMoves}, trace={verifiedTraceCount}), " +
                $"previous=({previous.stopReason}, moves={previous.optimalMoves}, trace={previousTraceCount}), " +
                $"prevVerifiedForBoard={prevVerified}, fpMatches={fpMatches}, " +
                $"accepted={accepted}, freshSuccess={freshSuccess}, " +
                $"elapsed={elapsedSec:0.00}s, remain={remainStr}";

            if (freshSuccess)
                Debug.Log("LegoLevelGenerator: " + diagnosticLog);
            else
                Debug.LogWarning("LegoLevelGenerator: " + diagnosticLog);
        }

        public static GenerationResult GenerateLevel(
            GenerationSettings settings,
            GenerationProgress onProgress = null,
            float timeBudgetSeconds = 0f)
        {
            searchDiagnostics = "";
            LastReverseWitness = null;
            LastWitnessBfsDivergence = null;
            LastInternalRetryDiagnostics.Clear();
            LastRunDiagnostics = null;
            LastRunProfilingReport = null;
            LastAttemptDiagnostics = "";
            LastBuildAbortReason = "";
            LastFinalVerificationBfsCalls = 0;
            LastFinalVerificationReusedPrevious = false;
            // Без прогрес-бару безліміт міг би заморозити Editor — тоді беремо дефолтний бюджет.
            if (timeBudgetSeconds <= 0f && onProgress == null)
                timeBudgetSeconds = GetDefaultTimeBudgetSeconds(settings);

            var runTimer = System.Diagnostics.Stopwatch.StartNew();
            activeProfile = new GenerationProfilingReport
            {
                budgetSeconds = timeBudgetSeconds > 0f ? timeBudgetSeconds : -1.0,
                userSettingsSummary = FormatSettingsBrief(settings)
            };

            GenerationResult r;
            try
            {
                r = GenerateLevelCore(settings, onProgress, timeBudgetSeconds);
                if (r.levelData != null)
                {
                    int finalCap = 150000;
                    int targetMoves = 3;
                    int minAcceptableMoves = 2;
                    if (settings != null)
                    {
                        ComputeDifficultyCompensation(settings, out targetMoves, out minAcceptableMoves, out _);
                        if ((settings.difficultyTier == DifficultyTier.Custom && targetMoves >= 25)
                            || settings.difficultyTier == DifficultyTier.Nightmare
                            || settings.difficultyTier == DifficultyTier.Expert
                            || targetMoves >= 25)
                            finalCap = HighTargetCustomBfsStates;
                    }
                    SolverResult previous = r.solverResult;
                    long finalVerifyStart = System.Diagnostics.Stopwatch.GetTimestamp();
                    VerifyFinalLevelBoard(
                        r.levelData,
                        previous,
                        finalCap,
                        out SolverResult verified,
                        out SolverResult bound,
                        out bool accepted,
                        out bool freshSuccess,
                        out _,
                        out string finalDiagLog);
                    activeProfile?.Record(GenerationProfileStage.CandidateAcceptanceAndFinalValidation, finalVerifyStart, freshSuccess);
                    searchDiagnostics += " | " + finalDiagLog;
                    if (freshSuccess)
                    {
                        r.solverResult = bound;
                        if (settings != null)
                        {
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
                            if (r.mechanicsReport != null && r.mechanicsReport.HasUnmetRequestedMechanics)
                            {
                                r.hasMechanicWarning = true;
                                if (settings.difficultyTier == DifficultyTier.Custom)
                                {
                                    r.success = false;
                                    r.isDraft = true;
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
                            r.errorMessage = r.isDraft
                                ? "Час генерації вичерпано під час фінальної перевірки. Попередній підтверджений результат збережено як чернетку цієї самої дошки."
                                : "Час генерації вичерпано під час фінальної перевірки. Успіх не зараховано.";
                        else if (verified.stopReason == BfsStopReason.Cancelled)
                            r.errorMessage = r.isDraft
                                ? "Генерацію скасовано під час фінальної перевірки. Попередній підтверджений результат збережено як чернетку цієї самої дошки."
                                : "Генерацію скасовано під час фінальної перевірки.";
                        else if (r.isDraft)
                            r.errorMessage = "Фінальна перевірка не довела оптимальність. Попередній підтверджений результат збережено лише як чернетку цієї самої дошки.";
                        else
                            r.errorMessage = "BFS не підтвердив розв'язок за ліміт станів. Метрика ходів ненадійна — згенеруй ще раз.";
                    }

                    int pieces = r.levelData.pieces != null ? r.levelData.pieces.Count : 0;
                    int near = CountPiecesNearMatchingGate(r.levelData, 2);
                    CountOpenInnerCells(r.levelData, out int open, out int inner);
                    int emptyPct = inner > 0 ? Mathf.RoundToInt(100f * open / inner) : 0;
                    bool hardStruct = IsReallyHard(r.levelData, r.solverResult, targetMoves, out string structReport);
                    BoardGeometryMetrics geom = MeasureBoardGeometryMetrics(r.levelData);
                    InvalidateWitnessIfBoardChanged(r.levelData, r.reverseWitness, "board mutated after witness replay");

                    if (r.diagnostics != null)
                    {
                        r.diagnostics.finalEmptyCellPct = emptyPct;
                        r.diagnostics.finalNearGateCount = near;
                        r.diagnostics.finalPieceCount = pieces;
                        r.diagnostics.finalObstacleCount = geom.obstacleCells;
                        r.diagnostics.finalGridWidth = geom.totalGridWidth;
                        r.diagnostics.finalGridHeight = geom.totalGridHeight;
                        if (r.diagnostics.activeAreaWidth <= 0) r.diagnostics.activeAreaWidth = geom.activeWidth;
                        if (r.diagnostics.activeAreaHeight <= 0) r.diagnostics.activeAreaHeight = geom.activeHeight;
                        r.diagnostics.pieceOccupancyPct = geom.pieceOccupancyPct;
                        r.diagnostics.obstacleOccupancyPct = geom.obstacleOccupancyPct;
                        r.diagnostics.combinedOccupancyPct = geom.combinedOccupancyPct;
                        r.diagnostics.piecesWithBlockedDirectExit = geom.piecesWithBlockedDirectExit;
                        r.diagnostics.blockingEdgeCount = geom.blockingEdgeCount;
                        r.diagnostics.hasBlockingCycle = geom.hasBlockingCycle;
                        r.diagnostics.finalBfsExploredStates = r.solverResult.exploredStates;
                        r.diagnostics.finalBfsElapsedMs = r.solverResult.elapsedMs;
                        if (activeSolveWatch != null)
                        {
                            r.diagnostics.elapsedSeconds = activeSolveWatch.Elapsed.TotalSeconds;
                            r.diagnostics.remainingBudgetSeconds = float.IsPositiveInfinity(activeSolveDeadline)
                                ? -1.0
                                : Math.Max(0.0, activeSolveDeadline - activeSolveWatch.Elapsed.TotalSeconds);
                        }
                        r.diagnostics.finalMoves = r.solverResult.optimalMoves;
                        r.diagnostics.finalSuccess = r.success;
                        r.diagnostics.finalIsDraft = r.isDraft;
                        r.diagnostics.finalUsedFallback = r.usedFallback;
                        r.diagnostics.passesStructuralRequirements = hardStruct;
                        r.diagnostics.structuralReport = structReport;
                        r.diagnostics.mechanicsReport = r.mechanicsReport;
                        r.diagnostics.selectedShapeIds.Clear();
                        r.diagnostics.selectedShapeIds.AddRange(GetSelectedShapeIds(r.levelData));
                        r.diagnostics.finalWitnessValid = IsWitnessValidForBoard(r.levelData, r.reverseWitness) && !r.diagnostics.finalWitnessInvalidatedByRefinement;
                    }
                    LastReverseWitness = r.reverseWitness;
                    LastRunDiagnostics = r.diagnostics;

                    string mechDiag = r.mechanicsReport != null ? " | " + r.mechanicsReport.FormatSummary() : "";
                    LastDiagnostics = $"{searchDiagnostics}{mechDiag}{(r.usedFallback ? " | ЗАПАСНИЙ ШЛЯХ" : "")} | " +
                                      $"біля воріт: {near} з {pieces} блоків, порожніх клітинок: {open} з {inner} ({emptyPct}%), ходів: {r.solverResult.optimalMoves}" +
                                      $", кроків трейсу: {(r.solverResult.solutionTrace != null ? r.solverResult.solutionTrace.Count : 0)}";
                }
                else
                {
                    LastReverseWitness = null;
                    if (r.diagnostics != null)
                    {
                        r.diagnostics.finalSuccess = r.success;
                        r.diagnostics.finalIsDraft = r.isDraft;
                        r.diagnostics.finalUsedFallback = r.usedFallback;
                    }
                    LastRunDiagnostics = r.diagnostics;
                    LastDiagnostics = searchDiagnostics;
                }
                if (activeProfile != null)
                {
                    runTimer.Stop();
                    activeProfile.totalElapsedMs = runTimer.Elapsed.TotalMilliseconds;
                    if (r.diagnostics != null)
                    {
                        activeProfile.effectiveSettingsSummary = r.diagnostics.effectiveSettingsSummary;
                        activeProfile.remainingBudgetSeconds = r.diagnostics.remainingBudgetSeconds >= 0.0
                            ? r.diagnostics.remainingBudgetSeconds
                            : (timeBudgetSeconds > 0f ? Math.Max(0.0, timeBudgetSeconds - runTimer.Elapsed.TotalSeconds) : -1.0);
                        activeProfile.outerAttemptsStarted = r.diagnostics.outerAttemptsStarted;
                        activeProfile.outerAttemptsCompleted = r.diagnostics.buildAttempts;
                        activeProfile.innerRetries = r.diagnostics.internalRetries;
                        activeProfile.layoutsConstructed = r.diagnostics.layoutsConstructed;
                        activeProfile.layoutsRejectedBeforeBfs = r.diagnostics.layoutsRejectedBeforeBfs;
                        activeProfile.candidateBfsFirstPasses = r.diagnostics.candidateBfsFirstPasses;
                        activeProfile.candidateBfsEscalations = r.diagnostics.candidateBfsEscalations;
                        activeProfile.candidatesVerified = r.diagnostics.bfsVerifiedCount;
                        activeProfile.candidatesSaved = r.diagnostics.verifiedCandidatesSaved;
                        activeProfile.stopReason = r.diagnostics.stopReason ?? "";
                        r.diagnostics.bfsCalls = activeProfile.bfsCalls;
                    }
                    activeProfile.finalMoves = r.solverResult.optimalMoves;
                    activeProfile.success = r.success;
                    activeProfile.isDraft = r.isDraft;
                    activeProfile.errorMessage = r.errorMessage ?? "";
                    LastRunProfilingReport = activeProfile;
                }
                return r;
            }
            finally
            {
                activeProfile = null;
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

            List<LegoShapeDefinition> shapePool = LoadShapesMatchingSettings(workSettings, out string shapeConfigError, allowExplicitFallback: false);
            if (shapePool.Count == 0)
            {
                result.success = false;
                result.errorMessage = !string.IsNullOrEmpty(shapeConfigError)
                    ? shapeConfigError
                    : $"Помилка конфігурації форм: порожній пул LegoShapeDefinition для ({DescribeRequestedShapeFlags(workSettings)}).";
                result.diagnostics = new GenerationDiagnosticsSnapshot
                {
                    userSettingsSummary = FormatSettingsBrief(settings),
                    effectiveSettingsSummary = FormatSettingsBrief(workSettings),
                    finalSuccess = false
                };
                return result;
            }
            // Складний режим приймає лише ≥90% цілі. Нижчий поріг раніше віддавав легкі дошки як успіх.
            List<ActiveAreaPlan> cachedActivePlans = null;
            if (customHighTarget)
            {
                long aaStart = System.Diagnostics.Stopwatch.GetTimestamp();
                cachedActivePlans = SelectAdaptiveActiveAreaCandidates(workSettings, shapePool);
                activeProfile?.Record(GenerationProfileStage.ActiveAreaSelection, aaStart, cachedActivePlans.Count > 0);
                if (activeProfile != null) activeProfile.activeAreaCacheMisses++;
            }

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
            int outerAttemptsStarted = 0, layoutsConstructed = 0, layoutsRejectedBeforeBfs = 0;
            int rejVerified = 0, rejNoSolution = 0, rejLimitReached = 0, rejTimeBudget = 0, rejCancelled = 0;
            int rejInvalidInitial = 0, rejOptimalityUnproven = 0, rejInvalidGeometry = 0;
            int rejReverseWitness = 0, rejSolverWitnessMismatch = 0;
            int witnessValidCount = 0, totalInternalRetries = 0;
            int verifiedBelowFloor = 0, verifiedSaved = 0;
            int nextCandidateId = 1;
            int consecutivePreBfsSkips = 0;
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

            GenerationCandidate bestCandidate = null;
            LevelData bestLevel = null;
            SolverResult bestSolver = default;
            int bestMoveCount = -1;
            bool cancelled = false;
            bool timedOut = false;
            string timeoutStage = null;
            HighTargetRefineStats refineStats = customHighTarget ? new HighTargetRefineStats() : null;
            var runDiag = new GenerationDiagnosticsSnapshot
            {
                userSettingsSummary = FormatSettingsBrief(settings),
                effectiveSettingsSummary = FormatSettingsBrief(workSettings)
            };
            result.diagnostics = runDiag;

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
                // Custom ≥25 (Phase 4): reserve ~60% of budget for trace-guided shortcut elimination + final verification.
                if (customHighTarget && bestLevel != null && IsVerifiedSolution(bestSolver) && hasTimeLimit)
                {
                    if (sw.Elapsed.TotalSeconds >= budget * 0.38f || (verifiedSaved >= 4 && sw.Elapsed.TotalSeconds >= budget * 0.25f))
                    {
                        stopReason = "exploreBudget";
                        break;
                    }
                }
                if (customHighTarget && bestLevel == null && hasTimeLimit && sw.Elapsed.TotalSeconds >= budget * 0.72f)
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
                        timeoutStage = $"спроба {attempt + 1} (перед збіркою розкладки)";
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
                int candidateId = nextCandidateId++;
                outerAttemptsStarted++;
                bool ok = BuildLevelWithReverseSolver(
                    candidate, buildSettings, shapePool, rng,
                    out Vector2Int[] targetGateOrigins, out List<string> reverseSolutionTrace,
                    out ReverseWitness candidateWitness, out DependencyPlan candidatePlan,
                    out List<InternalRetryDiagnostic> retryDiagnostics,
                    out string buildFailureCategory, outerAttemptIndex: attempt + 1,
                    userRequestedArchetype: requestedArchetype, scrambleStepsOverride: initialScramble,
                    precomputedActivePlans: customHighTarget ? cachedActivePlans : null);
                tried++;
                if (ok) layoutsConstructed++;
                else layoutsRejectedBeforeBfs++;
                totalInternalRetries += retryDiagnostics != null ? retryDiagnostics.Count : 0;
                List<string> candidateShapeIds = GetSelectedShapeIds(candidate);
                attemptDiagnostics.Append(" | attempt ").Append(attempt + 1)
                    .Append(" cand=").Append(candidateId)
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
                    .Append(" selectedShapes=[").Append(string.Join(",", candidateShapeIds)).Append(']')
                    .Append(" retries=").Append(retryDiagnostics != null ? retryDiagnostics.Count : 0)
                    .Append(" scaffold=none");
                if (retryDiagnostics != null)
                {
                    for (int ri = 0; ri < retryDiagnostics.Count; ri++)
                        attemptDiagnostics.Append(" {").Append(retryDiagnostics[ri].FormatBrief()).Append('}');
                }
                if (!ok)
                {
                    candidateWitness?.Clear();
                    if (LastBuildAbortReason == "TimeBudgetExceeded" || LastBuildAbortReason == "Cancelled"
                        || buildFailureCategory == "TimeBudgetExceeded" || buildFailureCategory == "Cancelled")
                    {
                        timedOut = (LastBuildAbortReason == "TimeBudgetExceeded" || buildFailureCategory == "TimeBudgetExceeded");
                        cancelled = !timedOut;
                        stopReason = timedOut ? "timeBudget" : "cancel";
                        timeoutStage = $"збірка спроби {attempt + 1}";
                        UnityEngine.Object.DestroyImmediate(candidate);
                        break;
                    }
                    if (buildFailureCategory == "ReverseWitnessFailure")
                        rejReverseWitness++;
                    else
                        rejBuild++;
                    attemptDiagnostics.Append(" buildFail=").Append(buildFailureCategory);
                    UnityEngine.Object.DestroyImmediate(candidate);
                    continue;
                }

                if (candidate.pieces == null || candidate.pieces.Count != buildSettings.pieceCount)
                {
                    candidateWitness?.Clear();
                    rejInvalidGeometry++;
                    UnityEngine.Object.DestroyImmediate(candidate);
                    continue;
                }

                if (!ValidatePiecesBelongToShapePool(candidate, shapePool, out string shapePoolErr))
                {
                    candidateWitness?.Clear();
                    rejInvalidGeometry++;
                    attemptDiagnostics.Append(" disallowedShape=").Append(shapePoolErr);
                    Debug.LogWarning("LegoLevelGenerator: candidate rejected by shape pool validation — " + shapePoolErr);
                    UnityEngine.Object.DestroyImmediate(candidate);
                    continue;
                }

                string witnessReason = null;
                int witnessMoves = 0;
                long witnessValStart = System.Diagnostics.Stopwatch.GetTimestamp();
                bool witnessReplayOk = candidateWitness != null
                    && ReplayReverseWitness(candidate, candidateWitness, out witnessReason, out witnessMoves);
                if (!witnessReplayOk)
                {
                    activeProfile?.Record(GenerationProfileStage.ReverseWitnessValidation, witnessValStart, false);
                    rejReverseWitness++;
                    layoutsRejectedBeforeBfs++;
                    Debug.LogWarning("LegoLevelGenerator: candidate witness rejected — " + (witnessReason ?? (candidateWitness != null ? candidateWitness.failureReason : "missing witness")));
                    candidateWitness?.Clear();
                    UnityEngine.Object.DestroyImmediate(candidate);
                    continue;
                }
                bool consistencyOk = ValidateWitnessBfsTransitionConsistency(candidate, candidateWitness, candidateId, out WitnessBfsDivergence transitionDiv);
                activeProfile?.Record(GenerationProfileStage.ReverseWitnessValidation, witnessValStart, consistencyOk);
                if (!consistencyOk)
                {
                    rejReverseWitness++;
                    rejSolverWitnessMismatch++;
                    layoutsRejectedBeforeBfs++;
                    attemptDiagnostics.Append(" witnessBfsDiv=op").Append(transitionDiv != null ? transitionDiv.operationIndex : -1);
                    candidateWitness.Clear();
                    UnityEngine.Object.DestroyImmediate(candidate);
                    continue;
                }
                witnessValidCount++;
                attemptDiagnostics.Append(" witnessMoves=").Append(witnessMoves);

                if (CountImmediateExits(candidate) > 0)
                {
                    candidateWitness.Clear();
                    rejImmediate++;
                    layoutsRejectedBeforeBfs++;
                    UnityEngine.Object.DestroyImmediate(candidate);
                    continue;
                }

                // Cheap pre-BFS filter for Phase 4: skip obviously trivial acyclic layouts when budget allows.
                if (customHighTarget && candidatePlan != null)
                {
                    var preGeom = MeasureBoardGeometryMetrics(candidate);
                    double remainBeforeBfs = hasTimeLimit ? Math.Max(0.0, budget - sw.Elapsed.TotalSeconds) : 999.0;
                    if (!preGeom.hasBlockingCycle
                        && preGeom.piecesWithBlockedDirectExit < buildSettings.pieceCount - 2
                        && consecutivePreBfsSkips < 3
                        && (bestLevel != null || remainBeforeBfs > 8.0))
                    {
                        consecutivePreBfsSkips++;
                        layoutsRejectedBeforeBfs++;
                        attemptDiagnostics.Append(" skipPreBfs(acyclic)");
                        candidateWitness.Clear();
                        UnityEngine.Object.DestroyImmediate(candidate);
                        continue;
                    }
                    consecutivePreBfsSkips = 0;
                }

                if (ShouldStop(pulse + 0.02f, $"BFS {attempt + 1} | кращий {((bestMoveCount >= 0) ? bestMoveCount.ToString() : "—")}/{targetMoves}…"))
                {
                    candidateWitness.Clear();
                    timedOut = hasTimeLimit && sw.Elapsed.TotalSeconds >= budget;
                    cancelled = !timedOut;
                    stopReason = timedOut ? "timeBudget" : "cancel";
                    if (timedOut)
                        timeoutStage = $"BFS спроби {attempt + 1}";
                    UnityEngine.Object.DestroyImmediate(candidate);
                    break;
                }

                // Короткий прохід, потім повний ліміт. Без підтвердженого трейсу дошку відкидаємо —
                // раніше «нерозв'язно» підміняли searchFloor і вікно показувало ходи без кроків.
                // Верифіковану коротку дошку лишаємо: її ще можна дотягнути Stretch/HillClimb.
                SolverResult solver;
                long candBfsStart = System.Diagnostics.Stopwatch.GetTimestamp();
                if (customHighTarget)
                {
                    solver = SolveHighTargetCandidateBfs(
                        candidate, targetGateOrigins, $"спроба {attempt + 1}",
                        log: true, hasAnySavedCandidate: bestLevel != null);
                }
                else
                {
                    int firstPassStates = Mathf.Min(bfsStates, strictMoveTarget || custom ? 40000 : 25000);
                    solver = SolveWithRetry(candidate, firstPassStates, bfsStates, targetGateOrigins);
                    if (!IsVerifiedSolution(solver) && solver.stopReason == BfsStopReason.LimitReached)
                        solver = SolveLevelBFS(candidate, 150000, targetGateOrigins);
                }
                activeProfile?.Record(GenerationProfileStage.CandidateBfs, candBfsStart, IsVerifiedSolutionForBoard(candidate, solver, false));
                if (!IsVerifiedSolutionForBoard(candidate, solver, false))
                {
                    rejUnsolved++;
                    CountSolverStop(solver, ref rejVerified, ref rejNoSolution, ref rejLimitReached, ref rejTimeBudget, ref rejCancelled, ref rejInvalidInitial, ref rejOptimalityUnproven);
                    if (solver.stopReason == BfsStopReason.NoSolution)
                    {
                        rejSolverWitnessMismatch++;
                        Debug.LogError(
                            $"LegoLevelGenerator: CORRECTNESS FAILURE — cand={candidateId} passed independent witness ({witnessMoves} moves) and transition consistency check, " +
                            $"but production BFS returned NoSolution (explored={solver.exploredStates}, fpLen={ComputeSearchFingerprint(candidate, false).Length}).");
                    }
                    attemptDiagnostics.Append(" bfs=").Append(solver.stopReason).Append(" explored=").Append(solver.exploredStates);
                    candidateWitness.Clear();
                    ClearParkedSearchForTests();
                    UnityEngine.Object.DestroyImmediate(candidate);
                    if (solver.stopReason == BfsStopReason.TimeBudgetExceeded || solver.stopReason == BfsStopReason.Cancelled)
                    {
                        timedOut = solver.stopReason == BfsStopReason.TimeBudgetExceeded;
                        cancelled = !timedOut;
                        stopReason = timedOut ? "timeBudget" : "cancel";
                        timeoutStage = $"BFS спроби {attempt + 1} (cand={candidateId}, explored={solver.exploredStates}, 1st/esc={candidateBfsFirstPasses}/{candidateBfsEscalations})";
                        break;
                    }
                    continue;
                }
                rejVerified++;
                if (solver.optimalMoves > candidateWitness.witnessMoves)
                {
                    rejSolverWitnessMismatch++;
                    Debug.LogError(
                        $"LegoLevelGenerator: CORRECTNESS FAILURE — cand={candidateId} BFS optimalMoves ({solver.optimalMoves}) > witnessMoves ({candidateWitness.witnessMoves}).");
                    attemptDiagnostics.Append(" bfsLongerThanWitness");
                    candidateWitness.Clear();
                    ClearParkedSearchForTests();
                    UnityEngine.Object.DestroyImmediate(candidate);
                    continue;
                }
                attemptDiagnostics.Append(" bfs=Verified moves=").Append(solver.optimalMoves)
                    .Append(" explored=").Append(solver.exploredStates);

                if (solver.optimalMoves < minAcceptableMoves)
                    verifiedBelowFloor++;

                long acceptStart = System.Diagnostics.Stopwatch.GetTimestamp();
                // Phase 4: customHighTarget uses targeted trace-guided shortcut elimination after candidate selection
                // instead of burning ~7s on blind random HardenVerifiedLayout BFS per candidate.
                if (strictMoveTarget && !customHighTarget)
                {
                    HardenVerifiedLayout(
                        candidate, workSettings, rng, ref solver, targetGateOrigins,
                        effectiveScrambleSteps, bfsStates, candidateWitness, candidateId, false);
                    if (!IsVerifiedSolutionForBoard(candidate, solver, false))
                    {
                        SolverResult hardened = SolveWithRetry(candidate, bfsStates, 150000, targetGateOrigins);
                        if (!IsVerifiedSolutionForBoard(candidate, hardened, false))
                        {
                            activeProfile?.Record(GenerationProfileStage.CandidateAcceptanceAndFinalValidation, acceptStart, false);
                            rejUnsolved++;
                            CountSolverStop(hardened, ref rejVerified, ref rejNoSolution, ref rejLimitReached, ref rejTimeBudget, ref rejCancelled, ref rejInvalidInitial, ref rejOptimalityUnproven);
                            candidateWitness.Clear();
                            ClearParkedSearchForTests();
                            UnityEngine.Object.DestroyImmediate(candidate);
                            if (hardened.stopReason == BfsStopReason.TimeBudgetExceeded || hardened.stopReason == BfsStopReason.Cancelled)
                            {
                                timedOut = hardened.stopReason == BfsStopReason.TimeBudgetExceeded;
                                cancelled = !timedOut;
                                stopReason = timedOut ? "timeBudget" : "cancel";
                                timeoutStage = $"BFS harden спроби {attempt + 1} (cand={candidateId}, explored={hardened.exploredStates})";
                                break;
                            }
                            continue;
                        }
                        solver = hardened;
                    }
                }
                activeProfile?.Record(GenerationProfileStage.CandidateAcceptanceAndFinalValidation, acceptStart, IsVerifiedSolutionForBoard(candidate, solver, false));

                // Складні режими: спершу відсуваємо блоки від воріт свого кольору, потім закриваємо пустоти.
                // Custom ≥25: щільність лише на bestLevel після пошуку, не на кожній спробі.
                if (hardPass && !customHighTarget)
                {
                    LevelData prePushSnap = CloneLevelData(candidate);
                    SolverResult prePushSolver = solver;
                    ReverseWitnessSnapshot prePushWitnessSnap = candidateWitness.CaptureSnapshot();
                    float hardDeadline = hasTimeLimit ? budget * 0.25f : float.PositiveInfinity;
                    pushedTotal += PushPiecesAwayFromGates(candidate, rng, ref solver, Mathf.Min(bfsStates, 60000), 2, 4, 14, sw, hardDeadline);
                    if (custom)
                        filledTotal += FillOpenCellsForCustom(candidate, rng, ref solver, bfsStates, minAcceptableMoves, 0.25f, sw, hardDeadline);

                    if (!IsVerifiedSolutionForBoard(candidate, solver, false))
                    {
                        SolverResult reverified = SolveWithRetry(candidate, bfsStates, 150000, targetGateOrigins);
                        if (!IsVerifiedSolution(reverified) && reverified.stopReason == BfsStopReason.LimitReached)
                            reverified = SolveLevelBFS(candidate, 150000, targetGateOrigins);
                        if (IsVerifiedSolutionForBoard(candidate, reverified, false))
                            solver = reverified;
                    }

                    if (!ReverseWitnessStillValid(candidate, candidateWitness) || !IsVerifiedSolutionForBoard(candidate, solver, false))
                    {
                        // Restore pre-push verified board + witness instead of losing a valid candidate.
                        RestoreLevelData(candidate, prePushSnap);
                        candidateWitness.RestoreSnapshot(prePushWitnessSnap);
                        solver = prePushSolver;
                    }
                    UnityEngine.Object.DestroyImmediate(prePushSnap);
                }

                // Для високої цілі подовжуємо один раз — найкращу розкладку в кінці циклу.
                if (solver.optimalMoves < targetMoves && !strictMoveTarget)
                {
                    onProgress?.Invoke(pulse + 0.03f, $"Подовження {solver.optimalMoves}→{targetMoves}…");
                    LengthenTowardTargetMoves(
                        candidate, workSettings, rng, ref solver, targetMoves, bfsStates,
                        onProgress, sw, hasTimeLimit, budget);
                }

                var candidateObj = new GenerationCandidate
                {
                    CandidateId = candidateId,
                    LevelData = candidate,
                    ReverseWitness = candidateWitness,
                    DependencyPlan = candidatePlan,
                    SolverResult = solver,
                    AttemptSettings = CloneSettings(buildSettings),
                    CandidateDiagnostics = new CandidateDiagnostics
                    {
                        OuterAttemptIndex = attempt + 1,
                        UserRequestedArchetype = requestedArchetype,
                        BuildArchetype = buildSettings.archetype,
                        WitnessValid = candidateWitness.replaySucceeded,
                        WitnessMoves = candidateWitness.witnessMoves
                    }
                };
                if (retryDiagnostics != null)
                    candidateObj.CandidateDiagnostics.InternalRetries.AddRange(retryDiagnostics);
                candidateObj.CandidateDiagnostics.SelectedShapeIds.AddRange(candidateShapeIds);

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
                        minAcceptableMoves, targetMoves, candidateWitness);
                    hit.diagnostics = runDiag;
                    if (hit.success)
                    {
                        if (bestCandidate != null && bestCandidate.LevelData != hit.levelData)
                        {
                            bestCandidate.ReverseWitness?.Clear();
                            UnityEngine.Object.DestroyImmediate(bestCandidate.LevelData);
                        }
                        runDiag.buildAttempts = tried;
                        runDiag.internalRetries = totalInternalRetries;
                        runDiag.reverseWitnessValidCount = witnessValidCount;
                        runDiag.reverseWitnessFailureCount = rejReverseWitness;
                        runDiag.solverWitnessMismatchCount = rejSolverWitnessMismatch;
                        runDiag.bfsVerifiedCount = rejVerified;
                        runDiag.bfsNoSolutionCount = rejNoSolution;
                        runDiag.bfsStateLimitReachedCount = rejLimitReached;
                        runDiag.bfsTimeBudgetExceededCount = rejTimeBudget;
                        runDiag.bfsCancelledCount = rejCancelled;
                        runDiag.bfsInvalidInitialCount = rejInvalidInitial;
                        runDiag.bfsOptimalityUnprovenCount = rejOptimalityUnproven;
                        runDiag.candidateBfsFirstPasses = candidateBfsFirstPasses;
                        runDiag.candidateBfsEscalations = candidateBfsEscalations;
                        runDiag.verifiedCandidatesSaved = verifiedSaved;
                        return hit;
                    }

                    // Commit зменшив ходи (дабли тощо) — лишаємо best і шукаємо далі.
                    if (hit.levelData != null && IsVerifiedSolution(hit.solverResult)
                        && hit.solverResult.optimalMoves > bestMoveCount)
                    {
                        if (bestLevel != null && bestLevel != hit.levelData)
                        {
                            bestCandidate?.ReverseWitness?.Clear();
                            UnityEngine.Object.DestroyImmediate(bestLevel);
                        }
                        candidateObj.LevelData = hit.levelData;
                        candidateObj.SolverResult = hit.solverResult;
                        candidateObj.ReverseWitness = hit.reverseWitness ?? candidateWitness;
                        bestCandidate = candidateObj;
                        bestLevel = hit.levelData;
                        bestSolver = hit.solverResult;
                        bestMoveCount = hit.solverResult.optimalMoves;
                    }
                    else if (hit.levelData != null && hit.levelData != bestLevel)
                    {
                        candidateWitness.Clear();
                        UnityEngine.Object.DestroyImmediate(hit.levelData);
                    }
                    continue;
                }

                if (IsVerifiedSolutionForBoard(candidate, solver, false))
                    verifiedSaved++;

                bool isBetterCandidate = false;
                if (IsVerifiedSolutionForBoard(candidate, solver, false))
                {
                    if (solver.optimalMoves > bestMoveCount)
                    {
                        isBetterCandidate = true;
                    }
                    else if (customHighTarget && solver.optimalMoves == bestMoveCount && bestLevel != null)
                    {
                        var candMetrics = MeasureBoardGeometryMetrics(candidate);
                        var bestMetrics = MeasureBoardGeometryMetrics(bestLevel);
                        int candShared = candidatePlan?.sharedGatePlan != null ? candidatePlan.sharedGatePlan.SharedGateCount : 0;
                        int bestShared = bestCandidate?.DependencyPlan?.sharedGatePlan != null ? bestCandidate.DependencyPlan.sharedGatePlan.SharedGateCount : 0;
                        int candTie = (candMetrics.hasBlockingCycle ? 6 : 0) + candMetrics.piecesWithBlockedDirectExit * 2 + candMetrics.blockingEdgeCount + candShared * 2 - candMetrics.nearGateCount;
                        int bestTie = (bestMetrics.hasBlockingCycle ? 6 : 0) + bestMetrics.piecesWithBlockedDirectExit * 2 + bestMetrics.blockingEdgeCount + bestShared * 2 - bestMetrics.nearGateCount;
                        if (candTie > bestTie || (candTie == bestTie && candMetrics.emptyCellPct < bestMetrics.emptyCellPct))
                            isBetterCandidate = true;
                    }
                }

                if (isBetterCandidate)
                {
                    if (bestLevel != null)
                    {
                        bestCandidate?.ReverseWitness?.Clear();
                        UnityEngine.Object.DestroyImmediate(bestLevel);
                    }
                    bestCandidate = candidateObj;
                    bestLevel = candidate;
                    bestSolver = solver;
                    bestMoveCount = solver.optimalMoves;
                }
                else
                {
                    candidateWitness.Clear();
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
                ReverseWitnessSnapshot verifiedWitnessSnap = bestCandidate?.ReverseWitness != null
                    ? bestCandidate.ReverseWitness.CaptureSnapshot()
                    : default;
                List<ReverseWitnessOp> verifiedWitnessOps = bestCandidate?.ReverseWitness != null
                    ? new List<ReverseWitnessOp>(bestCandidate.ReverseWitness.operations)
                    : null;
                int verifiedSnapshotMoves = bestMoveCount;
                string preRefineFingerprint = ComputeSearchFingerprint(bestLevel, false);
                MeasureHighTargetBoard(bestLevel, out int preRefNear, out int preRefEmpty);
                runDiag.refinementStarted = true;
                runDiag.movesBeforeRefinement = bestSolver.optimalMoves;
                runDiag.nearGateBefore = preRefNear;
                runDiag.emptyCellPctBefore = preRefEmpty;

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

                if (customHighTarget)
                {
                    DependencyPlan verifiedPlanSnap = bestCandidate?.DependencyPlan?.Clone();
                    if (bestCandidate?.DependencyPlan != null && !bestCandidate.DependencyPlan.IsValidForBoard(bestLevel) && bestCandidate.DependencyPlan.isValid)
                        bestCandidate.DependencyPlan.Invalidate("stale_board_fingerprint_before_refine");
                    runDiag.dependencyMetrics.PopulateFromPlan(bestCandidate?.DependencyPlan, bestLevel);
                    float traceDeadline = hasTimeLimit ? Math.Max(elapsedNow, budget - 3.0f) : float.PositiveInfinity;
                    float tidyCustomEnd = hasTimeLimit ? Math.Max(elapsedNow, budget - 2.0f) : float.PositiveInfinity;
                    if (!hasTimeLimit || sw.Elapsed.TotalSeconds < traceDeadline)
                    {
                        onProgress?.Invoke(0.75f, $"Усунення шорткатів за трейсом ({bestSolver.optimalMoves}/{targetMoves})…");
                        RunTraceGuidedShortcutElimination(
                            bestLevel, workSettings, rng, ref bestSolver,
                            bestCandidate?.ReverseWitness, bestCandidate?.DependencyPlan, runDiag.dependencyMetrics,
                            targetMoves, minAcceptableMoves, traceDeadline);
                        if (IsVerifiedSolutionForBoard(bestLevel, bestSolver, false) && bestSolver.optimalMoves >= verifiedSnapshotMoves)
                        {
                            bestMoveCount = bestSolver.optimalMoves;
                            climbGain += Mathf.Max(0, bestMoveCount - verifiedSnapshotMoves);
                            runDiag.dependencyMetrics.PopulateFromPlan(bestCandidate?.DependencyPlan, bestLevel);
                        }
                        else
                        {
                            UnityEngine.Object.DestroyImmediate(bestLevel);
                            bestLevel = CloneLevelData(verifiedSnapshot);
                            if (bestCandidate?.ReverseWitness != null && verifiedWitnessOps != null)
                            {
                                bestCandidate.ReverseWitness.operations.Clear();
                                bestCandidate.ReverseWitness.operations.AddRange(verifiedWitnessOps);
                                bestCandidate.ReverseWitness.RestoreSnapshot(verifiedWitnessSnap);
                            }
                            bestCandidate?.DependencyPlan?.CopyFrom(verifiedPlanSnap);
                            bestSolver = verifiedSnapshotSolver;
                            bestMoveCount = verifiedSnapshotMoves;
                            runDiag.dependencyMetrics.PopulateFromPlan(bestCandidate?.DependencyPlan, bestLevel);
                        }
                    }
                    else
                    {
                        runDiag.dependencyMetrics.movesBeforeTraceRefine = bestSolver.optimalMoves;
                        runDiag.dependencyMetrics.movesAfterTraceRefine = bestSolver.optimalMoves;
                    }

                    // Run bounded tidy pass only if still below structural/target criteria and time remains.
                    if (!cancelled && (!hasTimeLimit || tidyCustomEnd - sw.Elapsed.TotalSeconds >= 1.5f)
                        && (bestMoveCount < targetMoves || !IsReallyHard(bestLevel, bestSolver, targetMoves, out _)))
                    {
                        LevelData preTidySnap = CloneLevelData(bestLevel);
                        SolverResult preTidySolver = bestSolver;
                        ReverseWitnessSnapshot preTidyWitnessSnap = bestCandidate?.ReverseWitness != null ? bestCandidate.ReverseWitness.CaptureSnapshot() : default;
                        List<ReverseWitnessOp> preTidyOps = bestCandidate?.ReverseWitness != null ? new List<ReverseWitnessOp>(bestCandidate.ReverseWitness.operations) : null;
                        DependencyPlan preTidyPlanSnap = bestCandidate?.DependencyPlan?.Clone();
                        string preTidyFp = ComputeSearchFingerprint(bestLevel, false);
                        int preTidyMoves = bestMoveCount;

                        BatchRefineHighTargetCandidate(
                            bestLevel, workSettings, rng, ref bestSolver, targetMoves, minAcceptableMoves,
                            onProgress, sw, tidyCustomEnd, tidyCustomEnd, hasTimeLimit, budget, refineStats,
                            out int batchPush, out int batchFill, out int batchStretch, out bool batchCancelled);
                        pushedTotal += batchPush;
                        filledTotal += batchFill;
                        climbGain += batchStretch;
                        if (refineStats != null) refineStats.stretchGain += batchStretch;
                        if (batchCancelled) cancelled = true;
                        bool tidyVerified = IsVerifiedSolutionForBoard(bestLevel, bestSolver, false) && bestSolver.optimalMoves >= preTidyMoves;
                        bool tidyWitnessOk = true;
                        bool tidyMutated = tidyVerified && ComputeSearchFingerprint(bestLevel, false) != preTidyFp;
                        if (tidyMutated && bestCandidate?.ReverseWitness != null)
                        {
                            if (!ReplayReverseWitness(bestLevel, bestCandidate.ReverseWitness, out _, out _))
                            {
                                if (TryBuildWitnessFromVerifiedBfsTrace(bestLevel, bestSolver, out ReverseWitness rebuiltTidyWitness, out _))
                                {
                                    bestCandidate.ReverseWitness.operations.Clear();
                                    bestCandidate.ReverseWitness.operations.AddRange(rebuiltTidyWitness.operations);
                                    bestCandidate.ReverseWitness.replaySucceeded = rebuiltTidyWitness.replaySucceeded;
                                    bestCandidate.ReverseWitness.witnessMoves = rebuiltTidyWitness.witnessMoves;
                                    bestCandidate.ReverseWitness.boardFingerprint = rebuiltTidyWitness.boardFingerprint;
                                    bestCandidate.ReverseWitness.failureReason = null;
                                    bestCandidate.ReverseWitness.failureOperationIndex = -1;
                                }
                                else
                                {
                                    tidyWitnessOk = false;
                                }
                            }
                        }
                        if (tidyVerified && tidyWitnessOk)
                        {
                            bestMoveCount = bestSolver.optimalMoves;
                            if (tidyMutated && bestCandidate?.DependencyPlan != null)
                            {
                                if (TryRebuildDependencyPlanForBoard(bestLevel, bestSolver, out DependencyPlan tidyPlan, out string tidyPlanErr))
                                    bestCandidate.DependencyPlan.CopyFrom(tidyPlan);
                                else
                                    bestCandidate.DependencyPlan.Invalidate("rebuild_unavailable_after_tidy: " + tidyPlanErr);
                            }
                            runDiag.dependencyMetrics.PopulateFromPlan(bestCandidate?.DependencyPlan, bestLevel);
                        }
                        else
                        {
                            UnityEngine.Object.DestroyImmediate(bestLevel);
                            bestLevel = preTidySnap;
                            preTidySnap = null;
                            if (bestCandidate?.ReverseWitness != null && preTidyOps != null)
                            {
                                bestCandidate.ReverseWitness.operations.Clear();
                                bestCandidate.ReverseWitness.operations.AddRange(preTidyOps);
                                bestCandidate.ReverseWitness.RestoreSnapshot(preTidyWitnessSnap);
                            }
                            bestCandidate?.DependencyPlan?.CopyFrom(preTidyPlanSnap);
                            bestSolver = preTidySolver;
                            bestMoveCount = preTidyMoves;
                            runDiag.dependencyMetrics.PopulateFromPlan(bestCandidate?.DependencyPlan, bestLevel);
                        }
                        if (preTidySnap != null) UnityEngine.Object.DestroyImmediate(preTidySnap);
                    }
                }
                else if (strictMoveTarget)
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

                bool alreadyVerifiedPostRefine = IsVerifiedSolutionForBoard(bestLevel, bestSolver, false);
                bool budgetLeftForBfs = !alreadyVerifiedPostRefine && (!hasTimeLimit || sw.Elapsed.TotalSeconds < budget);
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
                else if (!(alreadyVerifiedPostRefine && bestSolver.optimalMoves >= verifiedSnapshotMoves))
                {
                    if (bestLevel != verifiedSnapshot)
                        UnityEngine.Object.DestroyImmediate(bestLevel);
                    bestLevel = verifiedSnapshot;
                    bestSolver = verifiedSnapshotSolver;
                    bestMoveCount = verifiedSnapshotMoves;
                }

                string postRefineFingerprint = bestLevel != null ? ComputeSearchFingerprint(bestLevel, false) : "";
                bool boardMutatedDuringRefine = postRefineFingerprint != preRefineFingerprint;
                if (bestLevel != null && boardMutatedDuringRefine)
                {
                    if (customHighTarget || strictMoveTarget)
                    {
                        // Re-check witness against mutated board instead of silently leaving a stale replaySucceeded=true witness.
                        bool witnessStillValid = bestCandidate?.ReverseWitness != null
                            && ReplayReverseWitness(bestLevel, bestCandidate.ReverseWitness, out _, out _);
                        if (!witnessStillValid)
                        {
                            InvalidateWitnessIfBoardChanged(bestLevel, bestCandidate?.ReverseWitness, "invalidated by forward refinement");
                            if (bestCandidate != null)
                                bestCandidate.WitnessInvalidatedByForwardRefinement = true;
                            runDiag.finalWitnessInvalidatedByRefinement = true;
                        }
                    }
                    else if (bestCandidate?.ReverseWitness != null && !ReverseWitnessStillValid(bestLevel, bestCandidate.ReverseWitness))
                    {
                        if (bestLevel != verifiedSnapshot)
                            UnityEngine.Object.DestroyImmediate(bestLevel);
                        bestLevel = CloneLevelData(verifiedSnapshot);
                        bestCandidate.ReverseWitness.RestoreSnapshot(verifiedWitnessSnap);
                        bestSolver = verifiedSnapshotSolver;
                        bestMoveCount = verifiedSnapshotMoves;
                    }
                }
                if (bestCandidate != null)
                {
                    bestCandidate.LevelData = bestLevel;
                    bestCandidate.SolverResult = bestSolver;
                }
                if (bestLevel != null)
                {
                    MeasureHighTargetBoard(bestLevel, out int postRefNear, out int postRefEmpty);
                    runDiag.movesAfterRefinement = bestSolver.optimalMoves;
                    runDiag.nearGateAfter = postRefNear;
                    runDiag.emptyCellPctAfter = postRefEmpty;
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

            runDiag.outerAttemptsStarted = outerAttemptsStarted;
            runDiag.buildAttempts = tried;
            runDiag.internalRetries = totalInternalRetries;
            runDiag.layoutsConstructed = layoutsConstructed;
            runDiag.layoutsRejectedBeforeBfs = layoutsRejectedBeforeBfs;
            runDiag.reverseWitnessValidCount = witnessValidCount;
            runDiag.reverseWitnessFailureCount = rejReverseWitness;
            runDiag.solverWitnessMismatchCount = rejSolverWitnessMismatch;
            runDiag.bfsVerifiedCount = rejVerified;
            runDiag.bfsNoSolutionCount = rejNoSolution;
            runDiag.bfsStateLimitReachedCount = rejLimitReached;
            runDiag.bfsTimeBudgetExceededCount = rejTimeBudget;
            runDiag.bfsCancelledCount = rejCancelled;
            runDiag.bfsInvalidInitialCount = rejInvalidInitial;
            runDiag.bfsOptimalityUnprovenCount = rejOptimalityUnproven;
            runDiag.candidateBfsFirstPasses = candidateBfsFirstPasses;
            runDiag.candidateBfsEscalations = candidateBfsEscalations;
            runDiag.verifiedCandidatesSaved = verifiedSaved;
            runDiag.stopReason = stopReason;
            runDiag.elapsedSeconds = sw.Elapsed.TotalSeconds;
            runDiag.remainingBudgetSeconds = hasTimeLimit ? Math.Max(0.0, budget - sw.Elapsed.TotalSeconds) : -1.0;
            if (activeProfile != null)
            {
                activeProfile.timeoutStage = timeoutStage ?? "";
                // Merge construction failure counters accumulated on activeProfile back into runDiag, then sync full metrics to profile.
                runDiag.dependencyMetrics.rejectedDependencyPlans += activeProfile.dependencyMetrics.rejectedDependencyPlans;
                runDiag.dependencyMetrics.dependencyConstructionFailures += activeProfile.dependencyMetrics.dependencyConstructionFailures;
                activeProfile.dependencyMetrics.CopyFrom(runDiag.dependencyMetrics);
            }
            if (bestCandidate?.CandidateDiagnostics?.InternalRetries != null && bestCandidate.CandidateDiagnostics.InternalRetries.Count > 0)
            {
                var winningRetry = bestCandidate.CandidateDiagnostics.InternalRetries[bestCandidate.CandidateDiagnostics.InternalRetries.Count - 1];
                runDiag.activeAreaWidth = winningRetry.activeAreaWidth;
                runDiag.activeAreaHeight = winningRetry.activeAreaHeight;
                runDiag.compactPattern = winningRetry.compactPattern;
            }

            LastAttemptDiagnostics = attemptDiagnostics.ToString();
            searchDiagnostics = DescribeRequestedAndEffectiveSettings(settings, workSettings) +
                                $" | спроб {tried}, innerRetries {totalInternalRetries}, стоп {stopReason}, BuildFailure {rejBuild}, InvalidGeometry {rejInvalidGeometry}, " +
                                $"ReverseWitnessFailure {rejReverseWitness}, ReverseWitnessValid {witnessValidCount}, SolverWitnessMismatch {rejSolverWitnessMismatch}, " +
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
                        minAcceptableMoves, targetMoves, bestCandidate?.ReverseWitness);
                    committed.diagnostics = runDiag;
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
                    minAcceptableMoves, targetMoves, bestCandidate?.ReverseWitness);
                committed.diagnostics = runDiag;
                if (hardPass)
                {
                    bool hardOk = IsReallyHard(committed.levelData, committed.solverResult, targetMoves, out string afterCommit);
                    searchDiagnostics += " | після фіналу: " + afterCommit;
                    committed.success = hardOk && !(custom && committed.hasMechanicWarning);
                    if (!hardOk)
                    {
                        committed.isDraft = committed.levelData != null && IsVerifiedSolutionForBoard(committed.levelData, committed.solverResult, false);
                        string mechNote = (committed.hasMechanicWarning && committed.mechanicsReport != null)
                            ? " | " + committed.mechanicsReport.FormatSummary()
                            : "";
                        committed.errorMessage = "Рівень не пройшов перевірку: " + afterCommit + mechNote + ". Збереження доступне як чернетка.";
                        Debug.LogWarning("LegoLevelGenerator: " + committed.errorMessage);
                    }
                    else if (custom && committed.hasMechanicWarning)
                    {
                        committed.isDraft = committed.levelData != null && IsVerifiedSolutionForBoard(committed.levelData, committed.solverResult, false);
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
                    targetMoves, bestCandidate?.ReverseWitness);
                committed.usedFallback = result.usedFallback;
                committed.diagnostics = runDiag;
                if (hardPass)
                {
                    bool hardOk = IsReallyHard(committed.levelData, committed.solverResult, targetMoves, out string afterCommit);
                    searchDiagnostics += " | після фіналу: " + afterCommit;
                    committed.success = hardOk && !(custom && committed.hasMechanicWarning);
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
                allowShapeFallbackToAll = s.allowShapeFallbackToAll,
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
        private static bool ApplyTransactionalScramble(
            LevelData level,
            ReverseWitness candidateWitness,
            int candidateId,
            Func<LevelData, List<GeneratorStepTrace>, bool> applyScramble,
            Func<LevelData, SolverResult> bfsVerifier,
            ref SolverResult solver,
            bool checkImmediateExits = true)
        {
            if (level?.pieces == null) return false;
            var origins = new Vector2Int[level.pieces.Count];
            for (int i = 0; i < level.pieces.Count; i++)
                origins[i] = level.pieces[i] != null ? level.pieces[i].originPosition : Vector2Int.zero;

            SolverResult priorSolver = solver;
            ReverseWitnessSnapshot witnessSnap = candidateWitness != null ? candidateWitness.CaptureSnapshot() : default;
            var hardenTrace = new List<GeneratorStepTrace>();

            bool committed = false;
            try
            {
                bool applied = applyScramble == null || applyScramble(level, hardenTrace);
                bool exitsOk = applied && (!checkImmediateExits || CountImmediateExits(level) == 0);
                if (exitsOk)
                {
                    bool witnessOk = true;
                    int witnessMoves = int.MaxValue;
                    if (candidateWitness != null)
                    {
                        bool appended = AppendTraceToWitness(candidateWitness, level, hardenTrace, out _);
                        witnessOk = appended
                            && ReplayReverseWitness(level, candidateWitness, out _, out witnessMoves)
                            && ValidateWitnessBfsTransitionConsistency(level, candidateWitness, candidateId, out _);
                    }

                    if (witnessOk)
                    {
                        SolverResult deeper = bfsVerifier != null ? bfsVerifier(level) : default;
                        if (IsVerifiedSolutionForBoard(level, deeper, false) && deeper.optimalMoves <= witnessMoves)
                        {
                            solver = deeper;
                            committed = true;
                        }
                    }
                }
            }
            finally
            {
                if (!committed)
                {
                    for (int i = 0; i < level.pieces.Count; i++)
                    {
                        if (level.pieces[i] != null)
                            level.pieces[i].originPosition = origins[i];
                    }
                    candidateWitness?.RestoreSnapshot(witnessSnap);
                    solver = priorSolver;
                }
            }
            return committed;
        }

        internal static bool ApplyTransactionalScrambleForTests(
            LevelData level,
            ReverseWitness witness,
            Action<LevelData, List<(int pieceIdx, Vector2Int fromPos, Vector2Int toPos, bool isEntrance)>> applyScramble,
            Func<LevelData, SolverResult> bfsVerifier,
            ref SolverResult solver)
        {
            return ApplyTransactionalScramble(
                level,
                witness,
                0,
                (lvl, trace) =>
                {
                    var testSteps = new List<(int pieceIdx, Vector2Int fromPos, Vector2Int toPos, bool isEntrance)>();
                    applyScramble?.Invoke(lvl, testSteps);
                    for (int i = 0; i < testSteps.Count; i++)
                    {
                        trace.Add(new GeneratorStepTrace
                        {
                            pieceIdx = testSteps[i].pieceIdx,
                            fromPos = testSteps[i].fromPos,
                            toPos = testSteps[i].toPos,
                            isEntrance = testSteps[i].isEntrance
                        });
                    }
                    return true;
                },
                bfsVerifier,
                ref solver,
                checkImmediateExits: false);
        }

        private static void HardenVerifiedLayout(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            ref SolverResult solver,
            Vector2Int[] targetGateOrigins,
            int deepScrambleSteps,
            int bfsStates,
            ReverseWitness candidateWitness,
            int candidateId,
            bool customHighTarget = false)
        {
            if (level?.pieces == null || !IsVerifiedSolution(solver)) return;

            if (deepScrambleSteps > 0)
            {
                int extra = Mathf.Max(24, deepScrambleSteps / 2);
                ApplyTransactionalScramble(
                    level,
                    candidateWitness,
                    candidateId,
                    (lvl, trace) => ExecuteDeepReverseScramble(lvl, extra, rng, targetGateOrigins, trace),
                    lvl =>
                    {
                        if (customHighTarget)
                            return SolveHighTargetCandidateBfs(lvl, targetGateOrigins, "harden scramble");
                        SolverResult res = SolveWithRetry(lvl, Mathf.Min(bfsStates, 40000), bfsStates, targetGateOrigins);
                        if (!IsVerifiedSolution(res) && res.stopReason == BfsStopReason.LimitReached)
                            res = SolveLevelBFS(lvl, 150000, targetGateOrigins);
                        return res;
                    },
                    ref solver,
                    checkImmediateExits: true);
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
                SolverResult priorSolver = solver;
                ReverseWitnessSnapshot witnessSnap = candidateWitness != null ? candidateWitness.CaptureSnapshot() : default;

                piece.moveRestriction = next;
                bool witnessOk = candidateWitness == null
                    || (ReplayReverseWitness(level, candidateWitness, out _, out int witnessMoves)
                        && ValidateWitnessBfsTransitionConsistency(level, candidateWitness, candidateId, out _)
                        && witnessMoves >= 0);
                SolverResult slid = default;
                if (witnessOk)
                {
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
                }
                if (witnessOk && IsVerifiedSolutionForBoard(level, slid, false))
                {
                    solver = slid;
                }
                else
                {
                    piece.moveRestriction = previous;
                    candidateWitness?.RestoreSnapshot(witnessSnap);
                    solver = priorSolver;
                }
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
            int targetMoves,
            ReverseWitness candidateWitness = null)
        {
            LevelData snapshot = CloneLevelData(level);
            SolverResult snapshotSolver = solver;
            bool useAdaptive = targetMoves >= 25;

            GenerationResult committed = CommitLevelWithOptionalDoubles(
                level, settings, rng, targetGateOrigins, solver, sw, timeBudgetSeconds,
                useAdaptiveHighTargetBfs: useAdaptive);
            committed.reverseWitness = candidateWitness;

            if (committed.levelData != null)
            {
                int commitCap = useAdaptive ? HighTargetCustomBfsStates : 120000;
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
                    if (committed.mechanicsReport != null)
                    {
                        committed.mechanicsReport.appliedFrozenPieces = CountFrozenPieces(committed.levelData);
                        committed.mechanicsReport.appliedFrozenGates = CountFrozenGateGroups(committed.levelData);
                        committed.mechanicsReport.appliedDoubleBlocks = CountDoubleBlocks(committed.levelData);
                        committed.mechanicsReport.appliedMovableBarriers = CountMovableBarriers(committed.levelData);
                        committed.mechanicsReport.appliedMysteryBlocks = CountMysteryBlocks(committed.levelData);
                        committed.mechanicsReport.RefreshSummary();
                        committed.hasMechanicWarning = committed.mechanicsReport.HasUnmetRequestedMechanics;
                    }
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
                    UnityEngine.Object.DestroyImmediate(snapshot);
                    return committed;
                }
            }
            UnityEngine.Object.DestroyImmediate(snapshot);

            int got = committed.solverResult.optimalMoves;
            if (!IsVerifiedSolutionForBoard(committed.levelData, committed.solverResult, false))
            {
                committed.success = false;
                committed.isDraft = false;
                committed.errorMessage = "Фінальний SolverResult не прив'язаний до поточної дошки.";
                return committed;
            }
            if (committed.mechanicsReport != null && committed.mechanicsReport.HasUnmetRequestedMechanics)
            {
                committed.hasMechanicWarning = true;
                string mechSummary = committed.mechanicsReport.FormatSummary();
                searchDiagnostics += " | " + mechSummary;
                if (settings != null && settings.difficultyTier == DifficultyTier.Custom)
                {
                    committed.success = false;
                    committed.isDraft = true;
                    committed.errorMessage =
                        $"Не всі явно запитані механіки вдалося застосувати ({mechSummary}). Попередню підтверджену дошку збережено як чернетку.";
                    Debug.LogWarning($"LegoLevelGenerator: {committed.errorMessage}");
                    return committed;
                }
                Debug.LogWarning($"LegoLevelGenerator: попередження про механіки — {mechSummary}");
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
                if (settings.difficultyTier != DifficultyTier.Custom)
                {
                    fallbackSettings.useShape1x2 = true;
                    fallbackSettings.useShape2x2 = true;
                    fallbackSettings.useShape1x3 = true;
                    fallbackSettings.useShapeL = true;
                }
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

                bool ok = BuildLevelWithReverseSolver(
                    fallback, fallbackSettings, shapePool, rng,
                    out Vector2Int[] fallbackTargets, out _, out ReverseWitness fallbackWitness,
                    out _, out _, outerAttemptIndex: -1, userRequestedArchetype: settings.archetype);
                if (ok && CountImmediateExits(fallback) == 0 && ValidatePiecesBelongToShapePool(fallback, shapePool, out _))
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
                        bool useAdaptive = target >= 25;
                        GenerationResult committed = CommitLevelWithOptionalDoubles(
                            fallback, settings, rng, fallbackTargets, solver, sw, timeBudgetSeconds,
                            useAdaptiveHighTargetBfs: useAdaptive);
                        solverResult = committed.solverResult;
                        fallbackWitness?.Clear();
                        return committed.levelData;
                    }
                }
                fallbackWitness?.Clear();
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

        internal struct GeneratorStepTrace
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
            public WitnessBfsDivergence lastDivergence;
            public string boardFingerprint = "";

            public void ResetReplayState()
            {
                replaySucceeded = false;
                failureReason = null;
                failureOperationIndex = -1;
                witnessMoves = 0;
                lastDivergence = null;
                boardFingerprint = "";
            }

            public ReverseWitnessSnapshot CaptureSnapshot()
            {
                return new ReverseWitnessSnapshot
                {
                    operationCount = operations.Count,
                    replaySucceeded = replaySucceeded,
                    failureReason = failureReason,
                    failureOperationIndex = failureOperationIndex,
                    witnessMoves = witnessMoves,
                    lastDivergence = lastDivergence,
                    boardFingerprint = boardFingerprint
                };
            }

            public void RestoreSnapshot(ReverseWitnessSnapshot snapshot)
            {
                int targetCount = Mathf.Clamp(snapshot.operationCount, 0, operations.Count);
                if (operations.Count > targetCount)
                    operations.RemoveRange(targetCount, operations.Count - targetCount);
                replaySucceeded = snapshot.replaySucceeded;
                failureReason = snapshot.failureReason;
                failureOperationIndex = snapshot.failureOperationIndex;
                witnessMoves = snapshot.witnessMoves;
                lastDivergence = snapshot.lastDivergence;
                boardFingerprint = snapshot.boardFingerprint ?? "";
            }

            public void Clear()
            {
                operations.Clear();
                ResetReplayState();
            }
        }

        public static ReverseWitness LastReverseWitness { get; private set; }
        public static WitnessBfsDivergence LastWitnessBfsDivergence { get; private set; }
        public static List<InternalRetryDiagnostic> LastInternalRetryDiagnostics { get; private set; } = new List<InternalRetryDiagnostic>();
        public static GenerationDiagnosticsSnapshot LastRunDiagnostics { get; private set; }
        public static GenerationProfilingReport LastRunProfilingReport { get; private set; }
        private static GenerationProfilingReport activeProfile;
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
            if (!CanPerformAnyPlayerAction(piece.moveRestriction)) return false;
            Vector2Int delta = to - from;
            if (delta == Vector2Int.zero) return !AnyRequiredPieceCanAutoExit(level);
            if (delta.x != 0 && delta.y != 0) return false;

            Vector2Int dir = new Vector2Int(System.Math.Sign(delta.x), System.Math.Sign(delta.y));
            if (!CanMoveInDirection(piece.moveRestriction, dir)) return false;

            Vector2Int saved = piece.originPosition;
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

        internal static ReverseWitness BuildStructuredWitness(LevelData level, List<GeneratorStepTrace> trace, out string validationError)
        {
            var witness = new ReverseWitness();
            validationError = null;
            if (level?.pieces == null)
            {
                validationError = "missing level pieces when building reverse witness";
                witness.failureReason = validationError;
                return witness;
            }
            if (trace == null)
                return witness;
            AppendTraceToWitness(witness, level, trace, out validationError);
            return witness;
        }

        internal static ReverseWitness BuildStructuredWitness(LevelData level, List<GeneratorStepTrace> trace)
        {
            return BuildStructuredWitness(level, trace, out _);
        }

        private static bool AppendTraceToWitness(ReverseWitness witness, LevelData level, List<GeneratorStepTrace> trace, out string validationError)
        {
            validationError = null;
            if (witness == null || level?.pieces == null)
            {
                validationError = "missing witness or level pieces";
                return false;
            }
            if (trace == null)
                return true;
            for (int i = 0; i < trace.Count; i++)
            {
                var step = trace[i];
                if (step.pieceIdx < 0 || step.pieceIdx >= level.pieces.Count)
                {
                    validationError = $"trace step {i} references out-of-range piece index {step.pieceIdx} (piece count {level.pieces.Count})";
                    witness.replaySucceeded = false;
                    witness.failureOperationIndex = witness.operations.Count;
                    witness.failureReason = validationError;
                    return false;
                }
                var piece = level.pieces[step.pieceIdx];
                if (piece == null)
                {
                    validationError = $"trace step {i} references null piece at index {step.pieceIdx}";
                    witness.replaySucceeded = false;
                    witness.failureOperationIndex = witness.operations.Count;
                    witness.failureReason = validationError;
                    return false;
                }
                witness.operations.Add(new ReverseWitnessOp
                {
                    kind = step.isEntrance ? ReverseWitnessOpKind.Entrance : ReverseWitnessOpKind.Slide,
                    pieceIndex = step.pieceIdx,
                    pieceId = piece.pieceId ?? "",
                    fromPos = step.fromPos,
                    toPos = step.toPos
                });
            }
            return true;
        }

        internal static bool AppendTraceForTests(ReverseWitness witness, LevelData level, int pieceIdx, Vector2Int fromPos, Vector2Int toPos, bool isEntrance, out string validationError)
        {
            var trace = new List<GeneratorStepTrace>
            {
                new GeneratorStepTrace
                {
                    pieceIdx = pieceIdx,
                    fromPos = fromPos,
                    toPos = toPos,
                    isEntrance = isEntrance
                }
            };
            return AppendTraceToWitness(witness, level, trace, out validationError);
        }

        private static bool ReverseWitnessStillValid(LevelData level, ReverseWitness witness)
        {
            if (witness == null || witness.operations.Count == 0)
                return false;
            return ReplayReverseWitness(level, witness, out _, out _);
        }

        private static bool WitnessCanPieceFit(
            LevelData level,
            List<Vector2Int>[] pieceOffsets,
            int pieceIndex,
            Vector2Int origin,
            Vector2Int[] origins,
            bool[] exited)
        {
            int w = level.gridWidth;
            int h = level.gridHeight;
            List<Vector2Int> self = pieceOffsets[pieceIndex];
            for (int k = 0; k < self.Count; k++)
            {
                Vector2Int cell = origin + self[k];
                if (cell.x < 1 || cell.x > w - 2 || cell.y < 1 || cell.y > h - 2)
                    return false;
                if (level.GetCell(cell.x, cell.y).cellType != CellType.Walkable)
                    return false;
                for (int other = 0; other < origins.Length; other++)
                {
                    if (other == pieceIndex || exited[other]) continue;
                    List<Vector2Int> otherOffsets = pieceOffsets[other];
                    Vector2Int otherOrigin = origins[other];
                    for (int o = 0; o < otherOffsets.Count; o++)
                    {
                        if (cell == otherOrigin + otherOffsets[o])
                            return false;
                    }
                }
            }
            return true;
        }

        private static int WitnessCountDestroyEvents(LevelData level, int n, bool[] exited, bool[] peeled)
        {
            int destroyEvents = 0;
            for (int i = 0; i < n; i++)
            {
                if (exited[i])
                {
                    destroyEvents++;
                    if (level.pieces[i] != null && level.pieces[i].isDoubleBlock)
                        destroyEvents++;
                }
                else if (peeled[i])
                {
                    destroyEvents++;
                }
            }
            return destroyEvents;
        }

        private static bool WitnessValidateGateExit(
            LevelData level,
            List<Vector2Int>[] pieceOffsets,
            int pieceIndex,
            Vector2Int origin,
            Vector2Int dir,
            Vector2Int[] origins,
            bool[] exited,
            BlockColorType effectiveColor,
            int destroyEvents,
            out string detail)
        {
            detail = null;
            List<Vector2Int> self = pieceOffsets[pieceIndex];
            if (self == null || self.Count == 0)
            {
                detail = "empty piece offsets";
                return false;
            }

            ExitDirection expectedDir = dir == Vector2Int.up ? ExitDirection.Up
                : dir == Vector2Int.down ? ExitDirection.Down
                : dir == Vector2Int.left ? ExitDirection.Left
                : ExitDirection.Right;

            bool towardMin = dir == Vector2Int.down || dir == Vector2Int.left;
            bool alongX = dir == Vector2Int.down || dir == Vector2Int.up;
            int extreme = towardMin ? int.MaxValue : int.MinValue;
            for (int k = 0; k < self.Count; k++)
            {
                Vector2Int cell = origin + self[k];
                int depth = alongX ? cell.y : cell.x;
                if (towardMin)
                {
                    if (depth < extreme) extreme = depth;
                }
                else if (depth > extreme)
                {
                    extreme = depth;
                }
            }

            if (dir == Vector2Int.down && extreme != 1) { detail = $"leading edge y={extreme} != 1"; return false; }
            if (dir == Vector2Int.up && extreme != level.gridHeight - 2) { detail = $"leading edge y={extreme} != {level.gridHeight - 2}"; return false; }
            if (dir == Vector2Int.left && extreme != 1) { detail = $"leading edge x={extreme} != 1"; return false; }
            if (dir == Vector2Int.right && extreme != level.gridWidth - 2) { detail = $"leading edge x={extreme} != {level.gridWidth - 2}"; return false; }

            var leadingCross = new HashSet<int>();
            for (int k = 0; k < self.Count; k++)
            {
                Vector2Int cell = origin + self[k];
                int depth = alongX ? cell.y : cell.x;
                if (depth == extreme)
                    leadingCross.Add(alongX ? cell.x : cell.y);
            }
            if (leadingCross.Count == 0)
            {
                detail = "no leading edge cells";
                return false;
            }

            int line = dir == Vector2Int.down ? 0
                : dir == Vector2Int.up ? level.gridHeight - 1
                : dir == Vector2Int.left ? 0
                : level.gridWidth - 1;

            CellData sample = default;
            bool hasSample = false;
            int sampleCross = 0;
            foreach (int cross in leadingCross)
            {
                int gx = alongX ? cross : line;
                int gy = alongX ? line : cross;
                CellData gate = level.GetCell(gx, gy);
                if (gate.cellType != CellType.ExitGate && gate.cellType != CellType.HalfExitGate)
                {
                    detail = $"cell ({gx},{gy}) is {gate.cellType}, not ExitGate";
                    return false;
                }
                if (gate.exitDirection != expectedDir)
                {
                    detail = $"gate ({gx},{gy}) dir={gate.exitDirection} != {expectedDir}";
                    return false;
                }
                if (gate.gateColorType != BlockColorType.Universal && gate.gateColorType != effectiveColor)
                {
                    detail = $"gate ({gx},{gy}) color={gate.gateColorType} != pieceColor={effectiveColor}";
                    return false;
                }
                if (gate.freezeCount > destroyEvents)
                {
                    detail = $"gate ({gx},{gy}) frozen ({gate.freezeCount} > destroyEvents {destroyEvents})";
                    return false;
                }
                if (!hasSample)
                {
                    sample = gate;
                    sampleCross = cross;
                    hasSample = true;
                }
            }

            int spanMin = sampleCross;
            int spanMax = sampleCross;
            while (WitnessIsSameGate(level, alongX, line, spanMin - 1, sample)) spanMin--;
            while (WitnessIsSameGate(level, alongX, line, spanMax + 1, sample)) spanMax++;
            for (int k = 0; k < self.Count; k++)
            {
                Vector2Int cell = origin + self[k];
                int cross = alongX ? cell.x : cell.y;
                if (cross < spanMin || cross > spanMax)
                {
                    detail = $"piece span cross={cross} outside gate span [{spanMin},{spanMax}]";
                    return false;
                }
            }

            var own = new HashSet<Vector2Int>();
            for (int k = 0; k < self.Count; k++)
                own.Add(origin + self[k]);
            var blocked = new HashSet<Vector2Int>();
            for (int p = 0; p < origins.Length; p++)
            {
                if (p == pieceIndex || exited[p]) continue;
                List<Vector2Int> other = pieceOffsets[p];
                for (int o = 0; o < other.Count; o++)
                    blocked.Add(origins[p] + other[o]);
            }

            int limit = Mathf.Max(level.gridWidth, level.gridHeight) + 2;
            for (int k = 0; k < self.Count; k++)
            {
                Vector2Int pos = origin + self[k] + dir;
                for (int guard = 0; guard < limit; guard++)
                {
                    if (!level.IsInsideGrid(pos.x, pos.y))
                    {
                        detail = $"exit corridor left grid at ({pos.x},{pos.y})";
                        return false;
                    }
                    if (own.Contains(pos))
                    {
                        pos += dir;
                        continue;
                    }
                    if (blocked.Contains(pos))
                    {
                        detail = $"exit corridor blocked by piece at ({pos.x},{pos.y})";
                        return false;
                    }
                    CellData c = level.GetCell(pos.x, pos.y);
                    if (c.cellType == CellType.ExitGate || c.cellType == CellType.HalfExitGate)
                    {
                        if (c.exitDirection != expectedDir)
                        {
                            detail = $"corridor gate dir mismatch at ({pos.x},{pos.y})";
                            return false;
                        }
                        if (c.gateColorType != BlockColorType.Universal && c.gateColorType != effectiveColor)
                        {
                            detail = $"corridor gate color mismatch at ({pos.x},{pos.y})";
                            return false;
                        }
                        break;
                    }
                    if (c.cellType != CellType.Walkable)
                    {
                        detail = $"exit corridor blocked by {c.cellType} at ({pos.x},{pos.y})";
                        return false;
                    }
                    pos += dir;
                }
            }

            detail = $"gate OK dir={expectedDir} color={effectiveColor} span=[{spanMin},{spanMax}]";
            return true;
        }

        private static bool WitnessIsSameGate(LevelData level, bool alongX, int line, int cross, CellData sample)
        {
            int x = alongX ? cross : line;
            int y = alongX ? line : cross;
            if (!level.IsInsideGrid(x, y)) return false;
            CellData other = level.GetCell(x, y);
            return (other.cellType == CellType.ExitGate || other.cellType == CellType.HalfExitGate)
                && other.exitDirection == sample.exitDirection
                && other.gateColorType == sample.gateColorType;
        }

        private static bool WitnessCanExitAnywhere(
            LevelData level,
            List<Vector2Int>[] pieceOffsets,
            int pieceIndex,
            Vector2Int origin,
            Vector2Int[] origins,
            bool[] exited,
            bool[] peeled,
            int destroyEvents,
            out Vector2Int exitDir,
            out string validationDetail)
        {
            exitDir = Vector2Int.zero;
            validationDetail = "not aligned";
            LegoPieceData piece = level.pieces[pieceIndex];
            if (piece == null || piece.isMovableBarrier)
            {
                validationDetail = "barrier cannot exit";
                return false;
            }
            if (piece.freezeCount > destroyEvents)
            {
                validationDetail = $"piece frozen ({piece.freezeCount} > {destroyEvents})";
                return false;
            }
            bool isPeeled = peeled[pieceIndex];
            MoveRestriction restriction = (piece.isDoubleBlock && isPeeled) ? MoveRestriction.Free : piece.moveRestriction;
            if (!CanPerformAnyPlayerAction(restriction))
            {
                validationDetail = "piece restriction Locked blocks exit";
                return false;
            }
            BlockColorType effectiveColor = GetEffectivePieceColor(piece, isPeeled);
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            for (int d = 0; d < dirs.Length; d++)
            {
                if (!CanExitInDirection(restriction, dirs[d])) continue;
                if (WitnessValidateGateExit(level, pieceOffsets, pieceIndex, origin, dirs[d], origins, exited, effectiveColor, destroyEvents, out string dirDetail))
                {
                    exitDir = dirs[d];
                    validationDetail = dirDetail;
                    return true;
                }
                validationDetail = dirDetail;
            }
            return false;
        }

        private static void WitnessApplyAutoExitClosure(
            LevelData level,
            List<Vector2Int>[] pieceOffsets,
            int n,
            Vector2Int[] origins,
            bool[] exited,
            bool[] peeled,
            List<string> eventsLog = null)
        {
            bool changed = true;
            int guard = 0;
            while (changed && guard++ < n * 4 + 4)
            {
                changed = false;
                int destroyEvents = WitnessCountDestroyEvents(level, n, exited, peeled);
                for (int i = 0; i < n; i++)
                {
                    if (exited[i]) continue;
                    LegoPieceData piece = level.pieces[i];
                    if (piece == null || piece.isMovableBarrier) continue;
                    if (!WitnessCanExitAnywhere(level, pieceOffsets, i, origins[i], origins, exited, peeled, destroyEvents, out Vector2Int dir, out _))
                        continue;

                    if (piece.isDoubleBlock && !peeled[i])
                    {
                        peeled[i] = true;
                        eventsLog?.Add($"peel:{piece.pieceId}@{dir}");
                    }
                    else
                    {
                        exited[i] = true;
                        eventsLog?.Add($"exit:{piece.pieceId}@{dir}");
                    }
                    changed = true;
                }
            }
        }

        private static string FormatSearchState(LevelData level, int n, Vector2Int[] origins, bool[] exited, bool[] peeled)
        {
            var sb = new System.Text.StringBuilder(n * 16);
            for (int i = 0; i < n; i++)
            {
                if (i > 0) sb.Append(';');
                string id = level.pieces[i] != null ? level.pieces[i].pieceId : i.ToString();
                sb.Append(id).Append(':');
                if (exited[i])
                    sb.Append("X");
                else
                    sb.Append(origins[i].x).Append(',').Append(origins[i].y);
                if (peeled[i])
                    sb.Append("(P)");
            }
            return sb.ToString();
        }

        internal static bool ReplayReverseWitness(LevelData level, ReverseWitness witness, out string reason, out int witnessMoves)
        {
            reason = null;
            witnessMoves = 0;
            if (witness != null)
                witness.ResetReplayState();
            if (level?.pieces == null || witness == null)
            {
                reason = "missing board or witness";
                if (witness != null)
                    witness.failureReason = reason;
                return false;
            }

            int n = level.pieces.Count;
            if (n == 0)
            {
                reason = "board has no pieces";
                witness.failureReason = reason;
                return false;
            }
            var origins = new Vector2Int[n];
            var exited = new bool[n];
            var peeled = new bool[n];
            var offsets = new List<Vector2Int>[n];
            for (int i = 0; i < n; i++)
            {
                if (level.pieces[i] == null)
                {
                    reason = "missing piece " + i;
                    witness.failureReason = reason;
                    return false;
                }
                origins[i] = level.pieces[i].originPosition;
                offsets[i] = level.pieces[i].shape != null
                    ? level.pieces[i].GetOrientedOffsets()
                    : new List<Vector2Int> { Vector2Int.zero };
            }

            WitnessApplyAutoExitClosure(level, offsets, n, origins, exited, peeled);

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
                if (piece == null || (piece.pieceId ?? "") != (op.pieceId ?? ""))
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

                int destroyEvents = WitnessCountDestroyEvents(level, n, exited, peeled);
                if (piece.freezeCount > destroyEvents)
                {
                    reason = "operation " + s + " attempts to act on frozen piece";
                    witness.failureOperationIndex = s;
                    witness.failureReason = reason;
                    return false;
                }

                bool isBarrier = piece.isMovableBarrier;
                bool isPeeled = peeled[op.pieceIndex];
                MoveRestriction restriction = (!isBarrier && piece.isDoubleBlock && isPeeled)
                    ? MoveRestriction.Free
                    : piece.moveRestriction;
                if (!CanPerformAnyPlayerAction(restriction))
                {
                    reason = "operation " + s + " violates Locked restriction";
                    witness.failureOperationIndex = s;
                    witness.failureReason = reason;
                    return false;
                }

                if (op.kind == ReverseWitnessOpKind.Entrance)
                {
                    if (isBarrier)
                    {
                        reason = "operation " + s + " entrance reverse targets movable barrier";
                        witness.failureOperationIndex = s;
                        witness.failureReason = reason;
                        return false;
                    }
                    if (origins[op.pieceIndex] != op.toPos && origins[op.pieceIndex] != op.fromPos)
                    {
                        reason = "operation " + s + " entrance reverse is not at the recorded gate origin";
                        witness.failureOperationIndex = s;
                        witness.failureReason = reason;
                        return false;
                    }
                    if (!WitnessCanExitAnywhere(level, offsets, op.pieceIndex, origins[op.pieceIndex], origins, exited, peeled, destroyEvents, out _, out string exitErr))
                    {
                        reason = "operation " + s + " entrance reverse is not a legal exit (" + exitErr + ")";
                        witness.failureOperationIndex = s;
                        witness.failureReason = reason;
                        return false;
                    }
                    if (piece.isDoubleBlock && !peeled[op.pieceIndex])
                        peeled[op.pieceIndex] = true;
                    else
                        exited[op.pieceIndex] = true;
                    witnessMoves++;
                    WitnessApplyAutoExitClosure(level, offsets, n, origins, exited, peeled);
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
                if (!CanMoveInDirection(restriction, dir))
                {
                    reason = $"operation {s} violates {restriction}";
                    witness.failureOperationIndex = s;
                    witness.failureReason = reason;
                    return false;
                }

                int dist = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y));
                Vector2Int cursor = origins[op.pieceIndex];
                for (int step = 1; step <= dist; step++)
                {
                    Vector2Int next = cursor + dir;
                    if (!WitnessCanPieceFit(level, offsets, op.pieceIndex, next, origins, exited))
                    {
                        reason = "operation " + s + " reverse slide is blocked or leaves the board";
                        witness.failureOperationIndex = s;
                        witness.failureReason = reason;
                        return false;
                    }
                    cursor = next;
                    origins[op.pieceIndex] = cursor;
                    if (!isBarrier && WitnessCanExitAnywhere(level, offsets, op.pieceIndex, origins[op.pieceIndex], origins, exited, peeled, destroyEvents, out _, out _))
                    {
                        // Runtime stops the slide on the first auto-exit cell.
                        if (piece.isDoubleBlock && !peeled[op.pieceIndex])
                            peeled[op.pieceIndex] = true;
                        else
                            exited[op.pieceIndex] = true;
                        break;
                    }
                }

                witnessMoves++;
                WitnessApplyAutoExitClosure(level, offsets, n, origins, exited, peeled);
            }

            WitnessApplyAutoExitClosure(level, offsets, n, origins, exited, peeled);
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
            witness.boardFingerprint = ComputeSearchFingerprint(level, false);
            return true;
        }

        internal static bool IsWitnessValidForBoard(LevelData level, ReverseWitness witness)
        {
            if (level == null || witness == null || !witness.replaySucceeded || string.IsNullOrEmpty(witness.boardFingerprint))
                return false;
            return witness.boardFingerprint == ComputeSearchFingerprint(level, false);
        }

        internal static void InvalidateWitnessIfBoardChanged(LevelData level, ReverseWitness witness, string reason)
        {
            if (witness == null || IsWitnessValidForBoard(level, witness))
                return;
            witness.replaySucceeded = false;
            witness.boardFingerprint = "";
            if (string.IsNullOrEmpty(witness.failureReason))
                witness.failureReason = reason;
        }

        internal static bool ValidateWitnessBfsTransitionConsistency(
            LevelData level,
            ReverseWitness witness,
            int candidateId,
            out WitnessBfsDivergence divergence,
            bool logOnDivergence = true)
        {
            divergence = null;
            if (level?.pieces == null || witness == null)
            {
                divergence = new WitnessBfsDivergence
                {
                    candidateId = candidateId,
                    boardFingerprint = ComputeSearchFingerprint(level, false),
                    operationIndex = -1,
                    pieceIndex = -1,
                    pieceId = "",
                    mismatchReason = "missing board or witness"
                };
                if (witness != null) witness.lastDivergence = divergence;
                LastWitnessBfsDivergence = divergence;
                if (logOnDivergence) Debug.LogError(divergence.FormatReport());
                return false;
            }

            int n = level.pieces.Count;
            int W = level.gridWidth;
            int H = level.gridHeight;
            string fingerprint = ComputeSearchFingerprint(level, false);
            var isWalkable = new bool[W, H];
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                    isWalkable[x, y] = level.GetCell(x, y).cellType == CellType.Walkable;
            }

            var offsets = new List<Vector2Int>[n];
            var wOrigins = new Vector2Int[n];
            var wExited = new bool[n];
            var wPeeled = new bool[n];
            var pOrigins = new Vector2Int[n];
            var pExited = new bool[n];
            var pPeeled = new bool[n];
            for (int i = 0; i < n; i++)
            {
                var p = level.pieces[i];
                if (p == null)
                {
                    divergence = new WitnessBfsDivergence
                    {
                        candidateId = candidateId,
                        boardFingerprint = fingerprint,
                        operationIndex = -1,
                        pieceIndex = i,
                        pieceId = "",
                        mismatchReason = $"piece {i} is null"
                    };
                    witness.lastDivergence = divergence;
                    LastWitnessBfsDivergence = divergence;
                    if (logOnDivergence) Debug.LogError(divergence.FormatReport());
                    return false;
                }
                offsets[i] = p.shape != null ? p.GetOrientedOffsets() : new List<Vector2Int> { Vector2Int.zero };
                wOrigins[i] = p.originPosition;
                pOrigins[i] = p.originPosition;
            }

            var initEvents = new List<string>();
            var bfsCtx = new BfsSearchContext(level);
            WitnessApplyAutoExitClosure(level, offsets, n, wOrigins, wExited, wPeeled, initEvents);
            ApplyBfsAutoExitClosureFast(bfsCtx, pOrigins, pExited, pPeeled);

            StateKey wInitKey = PackBfsKey(n, wOrigins, wExited, wPeeled);
            StateKey pInitKey = PackBfsKey(n, pOrigins, pExited, pPeeled);
            if (!wInitKey.Equals(pInitKey))
            {
                divergence = new WitnessBfsDivergence
                {
                    candidateId = candidateId,
                    boardFingerprint = fingerprint,
                    operationIndex = -1,
                    pieceIndex = -1,
                    pieceId = "INIT",
                    sourceState = "initial",
                    intendedDestinationState = FormatSearchState(level, n, wOrigins, wExited, wPeeled),
                    actualSuccessorState = FormatSearchState(level, n, pOrigins, pExited, pPeeled),
                    moveKind = "InitialAutoExitClosure",
                    slideDistance = 0,
                    autoExitResults = string.Join(",", initEvents),
                    gateColorValidation = "initial closure",
                    mismatchReason = "initial auto-exit closure differs between independent witness and production BFS"
                };
                witness.lastDivergence = divergence;
                LastWitnessBfsDivergence = divergence;
                if (logOnDivergence) Debug.LogError(divergence.FormatReport());
                return false;
            }

            var tempOrigins = new Vector2Int[n];
            var tempExited = new bool[n];
            var tempPeeled = new bool[n];
            var nextOrigins = new Vector2Int[n];
            var nextExited = new bool[n];
            var nextPeeled = new bool[n];
            var succOrigins = new Vector2Int[n];
            var succExited = new bool[n];
            var succPeeled = new bool[n];
            var transitions = new List<ProductionTransition>(64);

            for (int s = witness.operations.Count - 1; s >= 0; s--)
            {
                var op = witness.operations[s];
                string srcStateText = FormatSearchState(level, n, wOrigins, wExited, wPeeled);
                if (op.pieceIndex < 0 || op.pieceIndex >= n)
                {
                    divergence = new WitnessBfsDivergence
                    {
                        candidateId = candidateId,
                        boardFingerprint = fingerprint,
                        operationIndex = s,
                        pieceIndex = op.pieceIndex,
                        pieceId = op.pieceId ?? "",
                        sourceState = srcStateText,
                        moveKind = op.kind.ToString(),
                        mismatchReason = $"operation {s} pieceIndex out of range"
                    };
                    witness.lastDivergence = divergence;
                    LastWitnessBfsDivergence = divergence;
                    if (logOnDivergence) Debug.LogError(divergence.FormatReport());
                    return false;
                }

                var piece = level.pieces[op.pieceIndex];
                if ((piece.pieceId ?? "") != (op.pieceId ?? ""))
                {
                    divergence = new WitnessBfsDivergence
                    {
                        candidateId = candidateId,
                        boardFingerprint = fingerprint,
                        operationIndex = s,
                        pieceIndex = op.pieceIndex,
                        pieceId = op.pieceId ?? "",
                        sourceState = srcStateText,
                        moveKind = op.kind.ToString(),
                        mismatchReason = $"piece identity mismatch: witness={op.pieceId}, board={piece.pieceId}"
                    };
                    witness.lastDivergence = divergence;
                    LastWitnessBfsDivergence = divergence;
                    if (logOnDivergence) Debug.LogError(divergence.FormatReport());
                    return false;
                }

                if (wExited[op.pieceIndex] && op.kind == ReverseWitnessOpKind.Entrance)
                    continue;
                if (op.kind != ReverseWitnessOpKind.Entrance && op.fromPos == op.toPos)
                    continue;

                Array.Copy(wOrigins, tempOrigins, n);
                Array.Copy(wExited, tempExited, n);
                Array.Copy(wPeeled, tempPeeled, n);

                var stepEvents = new List<string>();
                int destroyEvents = WitnessCountDestroyEvents(level, n, wExited, wPeeled);
                bool isBarrier = piece.isMovableBarrier;
                bool isPeeled = wPeeled[op.pieceIndex];
                MoveRestriction restriction = (!isBarrier && piece.isDoubleBlock && isPeeled)
                    ? MoveRestriction.Free
                    : piece.moveRestriction;
                string gateValidation = "n/a";
                BfsMoveKind expectedKind;
                int slideDist = 0;
                Vector2Int expectedDir = Vector2Int.zero;

                if (wExited[op.pieceIndex])
                {
                    divergence = new WitnessBfsDivergence
                    {
                        candidateId = candidateId,
                        boardFingerprint = fingerprint,
                        operationIndex = s,
                        pieceIndex = op.pieceIndex,
                        pieceId = piece.pieceId ?? "",
                        sourceState = srcStateText,
                        moveKind = op.kind.ToString(),
                        mismatchReason = "piece already exited before witness operation"
                    };
                    witness.lastDivergence = divergence;
                    LastWitnessBfsDivergence = divergence;
                    if (logOnDivergence) Debug.LogError(divergence.FormatReport());
                    return false;
                }
                if (piece.freezeCount > destroyEvents || !CanPerformAnyPlayerAction(restriction))
                {
                    divergence = new WitnessBfsDivergence
                    {
                        candidateId = candidateId,
                        boardFingerprint = fingerprint,
                        operationIndex = s,
                        pieceIndex = op.pieceIndex,
                        pieceId = piece.pieceId ?? "",
                        sourceState = srcStateText,
                        moveKind = op.kind.ToString(),
                        mismatchReason = piece.freezeCount > destroyEvents
                            ? $"piece frozen ({piece.freezeCount} > {destroyEvents})"
                            : $"piece restriction {restriction} blocks action"
                    };
                    witness.lastDivergence = divergence;
                    LastWitnessBfsDivergence = divergence;
                    if (logOnDivergence) Debug.LogError(divergence.FormatReport());
                    return false;
                }

                if (op.kind == ReverseWitnessOpKind.Entrance)
                {
                    if (isBarrier
                        || (wOrigins[op.pieceIndex] != op.toPos && wOrigins[op.pieceIndex] != op.fromPos)
                        || !WitnessCanExitAnywhere(level, offsets, op.pieceIndex, wOrigins[op.pieceIndex], wOrigins, wExited, wPeeled, destroyEvents, out expectedDir, out gateValidation))
                    {
                        divergence = new WitnessBfsDivergence
                        {
                            candidateId = candidateId,
                            boardFingerprint = fingerprint,
                            operationIndex = s,
                            pieceIndex = op.pieceIndex,
                            pieceId = piece.pieceId ?? "",
                            sourceState = srcStateText,
                            moveKind = "Entrance",
                            gateColorValidation = gateValidation,
                            mismatchReason = "independent witness could not execute entrance exit"
                        };
                        witness.lastDivergence = divergence;
                        LastWitnessBfsDivergence = divergence;
                        if (logOnDivergence) Debug.LogError(divergence.FormatReport());
                        return false;
                    }
                    if (piece.isDoubleBlock && !wPeeled[op.pieceIndex])
                    {
                        wPeeled[op.pieceIndex] = true;
                        expectedKind = BfsMoveKind.Peel;
                        stepEvents.Add($"primaryPeel:{piece.pieceId}");
                    }
                    else
                    {
                        wExited[op.pieceIndex] = true;
                        expectedKind = BfsMoveKind.ExitGate;
                        stepEvents.Add($"primaryExit:{piece.pieceId}");
                    }
                }
                else
                {
                    Vector2Int delta = op.fromPos - op.toPos;
                    if (wOrigins[op.pieceIndex] != op.toPos || (delta.x != 0 && delta.y != 0))
                    {
                        divergence = new WitnessBfsDivergence
                        {
                            candidateId = candidateId,
                            boardFingerprint = fingerprint,
                            operationIndex = s,
                            pieceIndex = op.pieceIndex,
                            pieceId = piece.pieceId ?? "",
                            sourceState = srcStateText,
                            moveKind = op.kind.ToString(),
                            mismatchReason = wOrigins[op.pieceIndex] != op.toPos
                                ? $"origin mismatch: current={wOrigins[op.pieceIndex]}, op.toPos={op.toPos}"
                                : "non-axis-aligned slide"
                        };
                        witness.lastDivergence = divergence;
                        LastWitnessBfsDivergence = divergence;
                        if (logOnDivergence) Debug.LogError(divergence.FormatReport());
                        return false;
                    }
                    expectedDir = new Vector2Int(Math.Sign(delta.x), Math.Sign(delta.y));
                    if (!CanMoveInDirection(restriction, expectedDir))
                    {
                        divergence = new WitnessBfsDivergence
                        {
                            candidateId = candidateId,
                            boardFingerprint = fingerprint,
                            operationIndex = s,
                            pieceIndex = op.pieceIndex,
                            pieceId = piece.pieceId ?? "",
                            sourceState = srcStateText,
                            moveKind = "Slide",
                            mismatchReason = $"direction {expectedDir} violates restriction {restriction}"
                        };
                        witness.lastDivergence = divergence;
                        LastWitnessBfsDivergence = divergence;
                        if (logOnDivergence) Debug.LogError(divergence.FormatReport());
                        return false;
                    }

                    int plannedDist = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y));
                    expectedKind = BfsMoveKind.Slide;
                    Vector2Int cursor = wOrigins[op.pieceIndex];
                    for (int step = 1; step <= plannedDist; step++)
                    {
                        Vector2Int next = cursor + expectedDir;
                        if (!WitnessCanPieceFit(level, offsets, op.pieceIndex, next, wOrigins, wExited))
                        {
                            divergence = new WitnessBfsDivergence
                            {
                                candidateId = candidateId,
                                boardFingerprint = fingerprint,
                                operationIndex = s,
                                pieceIndex = op.pieceIndex,
                                pieceId = piece.pieceId ?? "",
                                sourceState = srcStateText,
                                moveKind = "Slide",
                                slideDistance = step,
                                mismatchReason = $"reverse slide blocked at step {step} ({next})"
                            };
                            witness.lastDivergence = divergence;
                            LastWitnessBfsDivergence = divergence;
                            if (logOnDivergence) Debug.LogError(divergence.FormatReport());
                            return false;
                        }
                        cursor = next;
                        wOrigins[op.pieceIndex] = cursor;
                        slideDist = step;
                        if (!isBarrier && WitnessCanExitAnywhere(level, offsets, op.pieceIndex, cursor, wOrigins, wExited, wPeeled, destroyEvents, out _, out string landGateDetail))
                        {
                            gateValidation = landGateDetail;
                            if (piece.isDoubleBlock && !wPeeled[op.pieceIndex])
                            {
                                wPeeled[op.pieceIndex] = true;
                                expectedKind = BfsMoveKind.SlidePeel;
                                stepEvents.Add($"primarySlidePeel:{piece.pieceId}");
                            }
                            else
                            {
                                wExited[op.pieceIndex] = true;
                                expectedKind = BfsMoveKind.SlideExit;
                                stepEvents.Add($"primarySlideExit:{piece.pieceId}");
                            }
                            break;
                        }
                    }
                }

                WitnessApplyAutoExitClosure(level, offsets, n, wOrigins, wExited, wPeeled, stepEvents);
                StateKey intendedKey = PackBfsKey(n, wOrigins, wExited, wPeeled);
                string intendedText = FormatSearchState(level, n, wOrigins, wExited, wPeeled);

                ExpandBfsStateSuccessors(
                    bfsCtx, false,
                    tempOrigins, tempExited, tempPeeled,
                    nextOrigins, nextExited, nextPeeled,
                    transitions);

                bool exactMatch = false;
                bool sameActionDifferentState = false;
                string actualText = "MISSING_SUCCESSOR";
                for (int t = 0; t < transitions.Count; t++)
                {
                    var tr = transitions[t];
                    if (tr.pieceIndex != op.pieceIndex) continue;
                    if (tr.nextKey.Equals(intendedKey) && tr.moveKind == expectedKind)
                    {
                        exactMatch = true;
                        actualText = intendedText;
                        break;
                    }
                    if (tr.moveKind == expectedKind && tr.dirX == (sbyte)expectedDir.x && tr.dirY == (sbyte)expectedDir.y
                        && (expectedKind == BfsMoveKind.ExitGate || expectedKind == BfsMoveKind.Peel || tr.slideDist == (byte)slideDist))
                    {
                        sameActionDifferentState = true;
                        UnpackBfsKey(tr.nextKey, n, succOrigins, succExited, succPeeled);
                        actualText = FormatSearchState(level, n, succOrigins, succExited, succPeeled);
                    }
                }

                if (!exactMatch)
                {
                    divergence = new WitnessBfsDivergence
                    {
                        candidateId = candidateId,
                        boardFingerprint = fingerprint,
                        operationIndex = s,
                        pieceIndex = op.pieceIndex,
                        pieceId = piece.pieceId ?? "",
                        sourceState = srcStateText,
                        intendedDestinationState = intendedText,
                        actualSuccessorState = actualText,
                        moveKind = $"{expectedKind} dir={expectedDir}",
                        slideDistance = slideDist,
                        autoExitResults = string.Join(",", stepEvents),
                        gateColorValidation = gateValidation,
                        mismatchReason = sameActionDifferentState
                            ? "production BFS generated action with different destination state / auto-exit / peel outcome"
                            : "production BFS successor generator did not produce the witness transition"
                    };
                    witness.lastDivergence = divergence;
                    LastWitnessBfsDivergence = divergence;
                    if (logOnDivergence) Debug.LogError(divergence.FormatReport());
                    return false;
                }
            }

            witness.lastDivergence = null;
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
            List<GeneratorStepTrace> trace = null,
            bool preferDeepBlocking = false,
            ConstructionScratch scratch = null)
        {
            int W = level.gridWidth;
            int H = level.gridHeight;
            int n = pieces.Count;
            if (n == 0) return;
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

            if (level.pieces != pieces)
                level.pieces = pieces;
            bool immediateInit = scratch != null
                ? AnyRequiredPieceCanAutoExitFast(level, scratch)
                : CountImmediateExits(level) > 0;
            if (immediateInit)
                return;

            var allowed = new List<Vector2Int>(4);
            var valid = new List<Vector2Int>(Mathf.Max(W, H));

            for (int s = 0; s < steps; s++)
            {
                if ((s & 7) == 0 && GenerationBudgetExpired(out _))
                    return;
                bool immediateStep = scratch != null
                    ? AnyRequiredPieceCanAutoExitFast(level, scratch)
                    : CountImmediateExits(level) > 0;
                if (immediateStep)
                    return;
                int idx = rng.Next(n);
                var p = pieces[idx];

                allowed.Clear();
                for (int dIdx = 0; dIdx < dirs.Length; dIdx++)
                {
                    if (CanMoveInDirection(p.moveRestriction, dirs[dIdx]))
                        allowed.Add(dirs[dIdx]);
                }
                if (allowed.Count == 0)
                    continue;

                ShuffleList(allowed, rng);

                foreach (var dir in allowed)
                {
                    int maxD = (dir == Vector2Int.left || dir == Vector2Int.right) ? (W - 3) : (H - 3);
                    valid.Clear();
                    if (scratch != null)
                    {
                        Vector2Int orig = p.originPosition;
                        Vector2Int probe = orig;
                        var offsets = scratch.pieceOffsets[idx];
                        for (int d = 1; d <= maxD; d++)
                        {
                            Vector2Int cand = orig + dir * d;
                            if (!CanFitAtFast(scratch, offsets, cand, idx))
                                break;
                            p.originPosition = cand;
                            scratch.MovePiece(idx, probe, cand);
                            probe = cand;
                            if (AnyRequiredPieceCanAutoExitFast(level, scratch))
                                break;
                            valid.Add(cand);
                        }
                        p.originPosition = orig;
                        scratch.MovePiece(idx, probe, orig);
                    }
                    else
                    {
                        for (int d = 1; d <= maxD; d++)
                        {
                            Vector2Int cand = p.originPosition + dir * d;
                            if (CanFitAt(level, p.shape, p.rotationSteps, cand, pieces, p)
                                && ConstructionSlideKeepsPiecesOnBoard(level, p, p.originPosition, cand))
                                valid.Add(cand);
                            else
                                break;
                        }
                    }

                    if (valid.Count > 0)
                    {
                        Vector2Int chosen;
                        if (preferDeepBlocking && rng.NextDouble() < 0.75)
                        {
                            chosen = valid[0];
                            int bestScore = scratch != null
                                ? ScoreBlockingPlacementFast(level, scratch, idx, chosen)
                                : ScoreBlockingPlacement(level, p, chosen);
                            for (int v = 1; v < valid.Count; v++)
                            {
                                int sc = scratch != null
                                    ? ScoreBlockingPlacementFast(level, scratch, idx, valid[v])
                                    : ScoreBlockingPlacement(level, p, valid[v]);
                                if (sc > bestScore || (sc == bestScore && v == valid.Count - 1))
                                {
                                    bestScore = sc;
                                    chosen = valid[v];
                                }
                            }
                        }
                        else
                        {
                            chosen = valid[rng.Next(valid.Count)];
                        }
                        Vector2Int previous = p.originPosition;
                        p.originPosition = chosen;
                        scratch?.MovePiece(idx, previous, chosen);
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

                SolverResult test = SolveRefinementBfs(level, bfsStates, customHighTarget, refineStats);
                if (AcceptRefinementMutation(test, customHighTarget) && test.optimalMoves > solver.optimalMoves && IsVerifiedSolutionForBoard(level, test, false))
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
                    SolverResult iced = SolveRefinementBfs(level, states, customHighTarget, refineStats);
                    if (AcceptRefinementMutation(iced, customHighTarget) && iced.optimalMoves >= solver.optimalMoves && CountImmediateExits(level) == 0 && IsVerifiedSolutionForBoard(level, iced, false))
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
                    SolverResult test = SolveRefinementBfs(level, states, customHighTarget, refineStats);
                    if (AcceptRefinementMutation(test, customHighTarget) && test.optimalMoves > solver.optimalMoves && IsVerifiedSolutionForBoard(level, test, false))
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

                    SolverResult test = SolveRefinementBfs(level, bfsStates, customHighTarget, refineStats);
                    bfsCalls++;
                    if (AcceptRefinementMutation(test, customHighTarget) && test.optimalMoves >= solver.optimalMoves && IsVerifiedSolutionForBoard(level, test, false))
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

                SolverResult test = SolveRefinementBfs(level, bfsStates, customHighTarget, refineStats);
                bfsCalls++;
                if (AcceptRefinementMutation(test, customHighTarget) && test.optimalMoves >= floorMoves && IsVerifiedSolutionForBoard(level, test, false))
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

        // ===== Phase 4: Trace-Guided Shortcut Elimination =====

        internal struct ParsedBfsTraceStep
        {
            public int stepIndex;
            public int pieceIndex;
            public string pieceId;
            public string moveKind;
            public Vector2Int dir;
            public int slideDist;
            public bool isExit;
            public Vector2Int fromOrigin;
            public Vector2Int toOrigin;
        }

        internal sealed class TraceShortcutAnalysis
        {
            public readonly List<ParsedBfsTraceStep> steps = new List<ParsedBfsTraceStep>();
            public readonly List<int> earlyExitPieceIndices = new List<int>();
            public readonly List<ParsedBfsTraceStep> escapeValveSlides = new List<ParsedBfsTraceStep>();
            public readonly List<Vector2Int> escapeValveCells = new List<Vector2Int>();
            public int dependencyBypassesDetected;
            public int shortcutsIdentified;
        }

        private static bool TryParseVector2Int(string text, int startIdx, out Vector2Int vec, out int endIdx)
        {
            vec = Vector2Int.zero;
            endIdx = startIdx;
            if (string.IsNullOrEmpty(text) || startIdx < 0 || startIdx >= text.Length) return false;
            int open = text.IndexOf('(', startIdx);
            if (open < 0) return false;
            int comma = text.IndexOf(',', open + 1);
            if (comma < 0) return false;
            int close = text.IndexOf(')', comma + 1);
            if (close < 0) return false;
            string sx = text.Substring(open + 1, comma - open - 1).Trim();
            string sy = text.Substring(comma + 1, close - comma - 1).Trim();
            if (!int.TryParse(sx, out int vx) || !int.TryParse(sy, out int vy)) return false;
            vec = new Vector2Int(vx, vy);
            endIdx = close + 1;
            return true;
        }

        private static bool TryParseBfsMoveLine(LevelData level, string line, int stepIndex, out ParsedBfsTraceStep parsed)
        {
            parsed = default;
            if (level?.pieces == null || string.IsNullOrEmpty(line)) return false;
            int spaceIdx = line.IndexOf(' ');
            if (spaceIdx <= 0) return false;
            string pieceId = line.Substring(0, spaceIdx);
            int pIdx = -1;
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null && (level.pieces[i].pieceId ?? "") == pieceId)
                {
                    pIdx = i;
                    break;
                }
            }
            if (pIdx < 0) return false;

            string kind;
            bool isExit = false;
            Vector2Int dir = Vector2Int.zero;
            int dist = 0;

            int slideExitPos = line.IndexOf("та вихід у ворота", StringComparison.Ordinal);
            int exitGatePos = line.IndexOf("вихід через ворота", StringComparison.Ordinal);
            int slidePeelPos = line.IndexOf("та знято верх", StringComparison.Ordinal);
            int peelPos = line.IndexOf("знято верхній шар", StringComparison.Ordinal);
            int slidePos = line.IndexOf("слайд ", StringComparison.Ordinal);

            if (slideExitPos >= 0 && slidePos >= 0)
            {
                kind = "SlideExit";
                isExit = true;
                if (!TryParseVector2Int(line, slidePos + 6, out dir, out int afterDir)) return false;
                int dOpen = line.IndexOf('(', afterDir);
                int dClose = dOpen >= 0 ? line.IndexOf(')', dOpen + 1) : -1;
                if (dOpen >= 0 && dClose > dOpen)
                    int.TryParse(line.Substring(dOpen + 1, dClose - dOpen - 1).Trim(), out dist);
            }
            else if (exitGatePos >= 0)
            {
                kind = "ExitGate";
                isExit = true;
                if (!TryParseVector2Int(line, exitGatePos + 18, out dir, out _)) return false;
            }
            else if (slidePeelPos >= 0 && slidePos >= 0)
            {
                kind = "SlidePeel";
                if (!TryParseVector2Int(line, slidePos + 6, out dir, out int afterDir)) return false;
                int dOpen = line.IndexOf('(', afterDir);
                int dClose = dOpen >= 0 ? line.IndexOf(')', dOpen + 1) : -1;
                if (dOpen >= 0 && dClose > dOpen)
                    int.TryParse(line.Substring(dOpen + 1, dClose - dOpen - 1).Trim(), out dist);
            }
            else if (peelPos >= 0)
            {
                kind = "Peel";
                if (!TryParseVector2Int(line, peelPos + 17, out dir, out _)) return false;
            }
            else if (slidePos >= 0)
            {
                kind = "Slide";
                if (!TryParseVector2Int(line, slidePos + 6, out dir, out int afterDir)) return false;
                int naPos = line.IndexOf("на ", afterDir, StringComparison.Ordinal);
                int krokPos = naPos >= 0 ? line.IndexOf(" крок", naPos + 3, StringComparison.Ordinal) : -1;
                if (naPos >= 0 && krokPos > naPos + 3)
                    int.TryParse(line.Substring(naPos + 3, krokPos - naPos - 3).Trim(), out dist);
            }
            else
            {
                return false;
            }

            parsed = new ParsedBfsTraceStep
            {
                stepIndex = stepIndex,
                pieceIndex = pIdx,
                pieceId = pieceId,
                moveKind = kind,
                dir = dir,
                slideDist = dist,
                isExit = isExit
            };
            return true;
        }

        internal static TraceShortcutAnalysis AnalyzeBfsSolutionTrace(
            LevelData level,
            SolverResult solver,
            DependencyPlan plan)
        {
            long taStart = System.Diagnostics.Stopwatch.GetTimestamp();
            var analysis = new TraceShortcutAnalysis();
            if (level?.pieces == null || solver.solutionTrace == null || solver.solutionTrace.Count == 0)
            {
                activeProfile?.Record(GenerationProfileStage.TraceAnalysis, taStart, false);
                return analysis;
            }

            int n = level.pieces.Count;
            var origins = new Vector2Int[n];
            var exited = new bool[n];
            var peeled = new bool[n];
            var offsets = new List<Vector2Int>[n];
            for (int i = 0; i < n; i++)
            {
                origins[i] = level.pieces[i].originPosition;
                offsets[i] = level.pieces[i].shape != null
                    ? level.pieces[i].GetOrientedOffsets()
                    : new List<Vector2Int> { Vector2Int.zero };
            }

            var firstMoveStepByPiece = new int[n];
            var exitStepByPiece = new int[n];
            for (int i = 0; i < n; i++)
            {
                firstMoveStepByPiece[i] = int.MaxValue;
                exitStepByPiece[i] = int.MaxValue;
            }

            int earlyCutoff = Mathf.Max(3, solver.solutionTrace.Count / 3);
            var seenCells = new HashSet<Vector2Int>();

            for (int s = 0; s < solver.solutionTrace.Count; s++)
            {
                if (!TryParseBfsMoveLine(level, solver.solutionTrace[s], s, out ParsedBfsTraceStep st))
                    continue;
                int pIdx = st.pieceIndex;
                st.fromOrigin = origins[pIdx];
                if (firstMoveStepByPiece[pIdx] == int.MaxValue)
                    firstMoveStepByPiece[pIdx] = s;

                if (st.moveKind == "Slide")
                {
                    st.toOrigin = st.fromOrigin + st.dir * st.slideDist;
                    origins[pIdx] = st.toOrigin;
                    if (s <= earlyCutoff)
                    {
                        analysis.escapeValveSlides.Add(st);
                        var pOffs = offsets[pIdx];
                        for (int k = 0; k < pOffs.Count; k++)
                        {
                            Vector2Int c = st.toOrigin + pOffs[k];
                            if (seenCells.Add(c))
                                analysis.escapeValveCells.Add(c);
                        }
                    }
                    WitnessApplyAutoExitClosure(level, offsets, n, origins, exited, peeled);
                }
                else if (st.moveKind == "SlideExit")
                {
                    st.toOrigin = st.fromOrigin + st.dir * st.slideDist;
                    origins[pIdx] = st.toOrigin;
                    exited[pIdx] = true;
                    exitStepByPiece[pIdx] = s;
                    if (s < earlyCutoff && !analysis.earlyExitPieceIndices.Contains(pIdx))
                        analysis.earlyExitPieceIndices.Add(pIdx);
                    WitnessApplyAutoExitClosure(level, offsets, n, origins, exited, peeled);
                }
                else if (st.moveKind == "ExitGate")
                {
                    st.toOrigin = st.fromOrigin;
                    exited[pIdx] = true;
                    exitStepByPiece[pIdx] = s;
                    if (s < earlyCutoff && !analysis.earlyExitPieceIndices.Contains(pIdx))
                        analysis.earlyExitPieceIndices.Add(pIdx);
                    WitnessApplyAutoExitClosure(level, offsets, n, origins, exited, peeled);
                }
                else if (st.moveKind == "SlidePeel")
                {
                    st.toOrigin = st.fromOrigin + st.dir * st.slideDist;
                    origins[pIdx] = st.toOrigin;
                    peeled[pIdx] = true;
                    WitnessApplyAutoExitClosure(level, offsets, n, origins, exited, peeled);
                }
                else if (st.moveKind == "Peel")
                {
                    st.toOrigin = st.fromOrigin;
                    peeled[pIdx] = true;
                    WitnessApplyAutoExitClosure(level, offsets, n, origins, exited, peeled);
                }

                for (int i = 0; i < n; i++)
                {
                    if (exited[i] && exitStepByPiece[i] == int.MaxValue)
                        exitStepByPiece[i] = s;
                }
                analysis.steps.Add(st);
            }

            // Detect bypassed planned dependencies ONLY for a valid board-bound Construction plan.
            // A ReconstructedFromBfsTrace plan merely describes the solver's path and must not claim construction bypasses.
            if (plan != null
                && plan.IsValidForBoard(level)
                && plan.provenance == DependencyPlanProvenance.Construction
                && plan.constraints.Count > 0)
            {
                var nodeById = new Dictionary<int, DependencyNode>(plan.nodes.Count);
                for (int i = 0; i < plan.nodes.Count; i++)
                    if (plan.nodes[i] != null) nodeById[plan.nodes[i].nodeId] = plan.nodes[i];
                for (int i = 0; i < plan.constraints.Count; i++)
                {
                    var c = plan.constraints[i];
                    if (c == null) continue;
                    if (c.blockingPieceIndex < 0 || c.blockingPieceIndex >= n || c.blockedPieceIndex < 0 || c.blockedPieceIndex >= n)
                        continue;
                    if (c.blockingPieceIndex == c.blockedPieceIndex) continue;
                    if (exitStepByPiece[c.blockedPieceIndex] < firstMoveStepByPiece[c.blockingPieceIndex])
                        analysis.dependencyBypassesDetected++;
                }
            }

            analysis.shortcutsIdentified = analysis.earlyExitPieceIndices.Count + analysis.escapeValveSlides.Count;
            activeProfile?.Record(GenerationProfileStage.TraceAnalysis, taStart, true);
            return analysis;
        }

        internal static bool TryBuildWitnessFromVerifiedBfsTrace(
            LevelData level,
            SolverResult solver,
            out ReverseWitness rebuiltWitness,
            out string error)
        {
            rebuiltWitness = null;
            error = null;
            if (!IsVerifiedSolutionForBoard(level, solver, false) || solver.solutionTrace == null || solver.solutionTrace.Count == 0)
            {
                error = "solver result is not verified for this board";
                return false;
            }

            int n = level.pieces.Count;
            var origins = new Vector2Int[n];
            var exited = new bool[n];
            var peeled = new bool[n];
            var offsets = new List<Vector2Int>[n];
            for (int i = 0; i < n; i++)
            {
                origins[i] = level.pieces[i].originPosition;
                offsets[i] = level.pieces[i].shape != null
                    ? level.pieces[i].GetOrientedOffsets()
                    : new List<Vector2Int> { Vector2Int.zero };
            }

            var simSteps = new List<ParsedBfsTraceStep>(solver.solutionTrace.Count);
            var autoExitList = new List<List<(int pieceIdx, Vector2Int pos)>>(solver.solutionTrace.Count);
            var preExited = new bool[n];

            for (int s = 0; s < solver.solutionTrace.Count; s++)
            {
                if (!TryParseBfsMoveLine(level, solver.solutionTrace[s], s, out ParsedBfsTraceStep st))
                {
                    error = $"failed to parse trace step {s}: {solver.solutionTrace[s]}";
                    return false;
                }
                if (st.moveKind == "Peel" || st.moveKind == "SlidePeel")
                {
                    error = "double-block peel witness rebuild unsupported";
                    return false;
                }
                int pIdx = st.pieceIndex;
                st.fromOrigin = origins[pIdx];
                if (st.moveKind == "Slide")
                {
                    st.toOrigin = st.fromOrigin + st.dir * st.slideDist;
                    origins[pIdx] = st.toOrigin;
                }
                else if (st.moveKind == "SlideExit")
                {
                    st.toOrigin = st.fromOrigin + st.dir * st.slideDist;
                    origins[pIdx] = st.toOrigin;
                    exited[pIdx] = true;
                }
                else if (st.moveKind == "ExitGate")
                {
                    st.toOrigin = st.fromOrigin;
                    exited[pIdx] = true;
                }
                Array.Copy(exited, preExited, n);
                WitnessApplyAutoExitClosure(level, offsets, n, origins, exited, peeled);
                var autoNow = new List<(int, Vector2Int)>();
                for (int i = 0; i < n; i++)
                    if (!preExited[i] && exited[i]) autoNow.Add((i, origins[i]));
                simSteps.Add(st);
                autoExitList.Add(autoNow);
            }

            var candidate = new ReverseWitness();
            for (int s = simSteps.Count - 1; s >= 0; s--)
            {
                var autos = autoExitList[s];
                for (int a = 0; a < autos.Count; a++)
                {
                    int ap = autos[a].pieceIdx;
                    candidate.operations.Add(new ReverseWitnessOp
                    {
                        kind = ReverseWitnessOpKind.Entrance,
                        pieceIndex = ap,
                        pieceId = level.pieces[ap].pieceId ?? "",
                        fromPos = autos[a].pos,
                        toPos = autos[a].pos
                    });
                }

                var st = simSteps[s];
                if (st.moveKind == "ExitGate")
                {
                    candidate.operations.Add(new ReverseWitnessOp
                    {
                        kind = ReverseWitnessOpKind.Entrance,
                        pieceIndex = st.pieceIndex,
                        pieceId = st.pieceId,
                        fromPos = st.fromOrigin,
                        toPos = st.fromOrigin
                    });
                }
                else if (st.moveKind == "SlideExit")
                {
                    candidate.operations.Add(new ReverseWitnessOp
                    {
                        kind = ReverseWitnessOpKind.Entrance,
                        pieceIndex = st.pieceIndex,
                        pieceId = st.pieceId,
                        fromPos = st.toOrigin,
                        toPos = st.toOrigin
                    });
                    candidate.operations.Add(new ReverseWitnessOp
                    {
                        kind = ReverseWitnessOpKind.Slide,
                        pieceIndex = st.pieceIndex,
                        pieceId = st.pieceId,
                        fromPos = st.toOrigin,
                        toPos = st.fromOrigin
                    });
                }
                else if (st.moveKind == "Slide")
                {
                    candidate.operations.Add(new ReverseWitnessOp
                    {
                        kind = ReverseWitnessOpKind.Slide,
                        pieceIndex = st.pieceIndex,
                        pieceId = st.pieceId,
                        fromPos = st.toOrigin,
                        toPos = st.fromOrigin
                    });
                }
            }

            if (!ReplayReverseWitness(level, candidate, out error, out _))
                return false;
            if (!ValidateWitnessBfsTransitionConsistency(level, candidate, 0, out WitnessBfsDivergence div, logOnDivergence: false))
            {
                error = div != null ? div.mismatchReason : "witness/BFS mismatch";
                return false;
            }
            rebuiltWitness = candidate;
            return true;
        }

        private static bool TryDirVectorToExitSide(Vector2Int dir, out ExitDirection side)
        {
            if (dir == Vector2Int.down) { side = ExitDirection.Down; return true; }
            if (dir == Vector2Int.up) { side = ExitDirection.Up; return true; }
            if (dir == Vector2Int.left) { side = ExitDirection.Left; return true; }
            if (dir == Vector2Int.right) { side = ExitDirection.Right; return true; }
            side = ExitDirection.Down;
            return false;
        }

        private static SharedGateSlot FindMatchingGateSlot(
            SharedGatePlan gatePlan,
            LegoPieceData piece,
            List<Vector2Int> offsets,
            Vector2Int origin,
            ExitDirection side)
        {
            if (gatePlan == null || piece == null || offsets == null || offsets.Count == 0)
                return null;
            if (!CanExitInDirection(piece.moveRestriction, side))
                return null;
            bool alongX = side == ExitDirection.Down || side == ExitDirection.Up;
            int cMin = int.MaxValue;
            int cMax = int.MinValue;
            for (int k = 0; k < offsets.Count; k++)
            {
                Vector2Int cell = origin + offsets[k];
                int coord = alongX ? cell.x : cell.y;
                if (coord < cMin) cMin = coord;
                if (coord > cMax) cMax = coord;
            }
            for (int i = 0; i < gatePlan.gates.Count; i++)
            {
                var g = gatePlan.gates[i];
                if (g == null || g.side != side) continue;
                if (g.gateColor != BlockColorType.Universal && g.gateColor != piece.colorType) continue;
                if (cMin >= g.gateStart && cMax <= g.gateStart + g.gateLen - 1)
                    return g;
            }
            return null;
        }

        private static SharedGateSlot FindAutoExitGateSlot(
            LevelData level,
            SharedGatePlan gatePlan,
            LegoPieceData piece,
            List<Vector2Int> offsets,
            Vector2Int origin)
        {
            ExitDirection[] sides = { ExitDirection.Down, ExitDirection.Up, ExitDirection.Left, ExitDirection.Right };
            int W = level.gridWidth;
            int H = level.gridHeight;
            for (int s = 0; s < 4; s++)
            {
                ExitDirection side = sides[s];
                var slot = FindMatchingGateSlot(gatePlan, piece, offsets, origin, side);
                if (slot == null) continue;
                bool touching = false;
                for (int k = 0; k < offsets.Count; k++)
                {
                    Vector2Int c = origin + offsets[k];
                    if ((side == ExitDirection.Down && c.y == 1)
                        || (side == ExitDirection.Up && c.y == H - 2)
                        || (side == ExitDirection.Left && c.x == 1)
                        || (side == ExitDirection.Right && c.x == W - 2))
                    {
                        touching = true;
                        break;
                    }
                }
                if (touching) return slot;
            }
            return null;
        }

        internal static bool TryRebuildDependencyPlanForBoard(
            LevelData level,
            SolverResult solver,
            out DependencyPlan rebuiltPlan,
            out string error)
        {
            long planStart = System.Diagnostics.Stopwatch.GetTimestamp();
            rebuiltPlan = null;
            error = null;

            if (level?.pieces == null || level.pieces.Count == 0)
            {
                error = "missing board or pieces";
                activeProfile?.Record(GenerationProfileStage.DependencyPlanGeneration, planStart, false);
                return false;
            }
            if (!IsVerifiedSolutionForBoard(level, solver, false) || solver.solutionTrace == null || solver.solutionTrace.Count == 0)
            {
                error = "solver result is not verified for current board";
                activeProfile?.Record(GenerationProfileStage.DependencyPlanGeneration, planStart, false);
                return false;
            }

            int W = level.gridWidth;
            int H = level.gridHeight;
            int n = level.pieces.Count;
            var plan = new DependencyPlan();

            // 1) Scan current perimeter gates and merge contiguous same-(exitDirection, gateColorType) intervals.
            ExitDirection[] allSides = { ExitDirection.Down, ExitDirection.Up, ExitDirection.Left, ExitDirection.Right };
            int nextGateId = 1;
            for (int s = 0; s < 4; s++)
            {
                ExitDirection side = allSides[s];
                bool alongX = side == ExitDirection.Down || side == ExitDirection.Up;
                int line = side == ExitDirection.Down ? 0 : side == ExitDirection.Up ? H - 1 : side == ExitDirection.Left ? 0 : W - 1;
                int borderLen = alongX ? W : H;
                int scan = 1;
                while (scan < borderLen - 1)
                {
                    Vector2Int bp = GetBorderCellPos(side, scan, W, H);
                    CellData gc = level.GetCell(bp.x, bp.y);
                    if ((gc.cellType == CellType.ExitGate || gc.cellType == CellType.HalfExitGate) && gc.exitDirection == side)
                    {
                        BlockColorType col = gc.gateColorType;
                        int end = scan;
                        while (end + 1 < borderLen - 1 && IsMatchingPerimeterGateCell(level, alongX, line, end + 1, side, col))
                            end++;
                        plan.sharedGatePlan.gates.Add(new SharedGateSlot
                        {
                            gateId = nextGateId++,
                            side = side,
                            gateStart = scan,
                            gateLen = end - scan + 1,
                            gateColor = col,
                            isSharedCorridor = false
                        });
                        scan = end + 1;
                    }
                    else
                    {
                        scan++;
                    }
                }
            }

            // 2) Initialize forward trace simulation state and InitialPosition nodes.
            var origins = new Vector2Int[n];
            var exited = new bool[n];
            var preExited = new bool[n];
            var peeled = new bool[n];
            var offsets = new List<Vector2Int>[n];
            var prevNodeByPiece = new int[n];
            var vacatingNodeGrid = new int[W, H];
            var vacatingPieceGrid = new int[W, H];
            var addedEdges = new HashSet<(int u, int v)>();
            int seq = 0;

            for (int x = 0; x < W; x++)
                for (int y = 0; y < H; y++)
                    vacatingPieceGrid[x, y] = -1;

            void AddEdgeOnce(int u, int v, string reason, ExitDirection side, int blockerIdx, int blockedIdx)
            {
                if (u <= 0 || v <= 0 || u == v) return;
                if (!addedEdges.Add((u, v))) return;
                plan.constraints.Add(new DependencyConstraint
                {
                    prerequisiteNodeId = u,
                    dependentNodeId = v,
                    reason = reason,
                    corridorSide = side,
                    blockingPieceIndex = blockerIdx,
                    blockedPieceIndex = blockedIdx
                });
            }

            for (int i = 0; i < n; i++)
            {
                var p = level.pieces[i];
                if (p == null)
                {
                    error = $"missing piece at index {i}";
                    activeProfile?.Record(GenerationProfileStage.DependencyPlanGeneration, planStart, false);
                    return false;
                }
                origins[i] = p.originPosition;
                offsets[i] = p.shape != null
                    ? p.GetOrientedOffsets()
                    : new List<Vector2Int> { Vector2Int.zero };
                int initId = plan.AllocateNodeId();
                plan.nodes.Add(new DependencyNode
                {
                    nodeId = initId,
                    pieceIndex = i,
                    pieceId = p.pieceId ?? "",
                    stageKind = DependencyStageKind.InitialPosition,
                    stageSequence = seq++,
                    fromOrigin = p.originPosition,
                    toOrigin = p.originPosition,
                    satisfied = true
                });
                prevNodeByPiece[i] = initId;
            }

            // 3) Replay verified BFS trace forward to reconstruct exact dependencies and gate assignments.
            var movedSet = new HashSet<Vector2Int>();
            for (int s = 0; s < solver.solutionTrace.Count; s++)
            {
                if (!TryParseBfsMoveLine(level, solver.solutionTrace[s], s, out ParsedBfsTraceStep st))
                {
                    error = $"failed to parse trace step {s}";
                    activeProfile?.Record(GenerationProfileStage.DependencyPlanGeneration, planStart, false);
                    return false;
                }
                if (st.moveKind == "Peel" || st.moveKind == "SlidePeel")
                {
                    error = "double-block peel dependency rebuild unsupported";
                    activeProfile?.Record(GenerationProfileStage.DependencyPlanGeneration, planStart, false);
                    return false;
                }

                int pIdx = st.pieceIndex;
                var piece = level.pieces[pIdx];
                var pOffs = offsets[pIdx];
                Vector2Int fromPos = origins[pIdx];
                int stepNodeId = prevNodeByPiece[pIdx];

                if (st.moveKind == "Slide")
                {
                    Vector2Int toPos = fromPos + st.dir * st.slideDist;
                    int nodeId = plan.AllocateNodeId();
                    plan.nodes.Add(new DependencyNode
                    {
                        nodeId = nodeId,
                        pieceIndex = pIdx,
                        pieceId = piece.pieceId ?? "",
                        stageKind = DependencyStageKind.Repositioning,
                        stageSequence = seq++,
                        fromOrigin = fromPos,
                        toOrigin = toPos,
                        satisfied = true
                    });
                    AddEdgeOnce(prevNodeByPiece[pIdx], nodeId, "multi_stage_sequence", ExitDirection.Down, pIdx, pIdx);

                    for (int dist = 1; dist <= st.slideDist; dist++)
                    {
                        Vector2Int cur = fromPos + st.dir * dist;
                        for (int k = 0; k < pOffs.Count; k++)
                        {
                            Vector2Int c = cur + pOffs[k];
                            if (c.x >= 1 && c.x <= W - 2 && c.y >= 1 && c.y <= H - 2)
                            {
                                int vNode = vacatingNodeGrid[c.x, c.y];
                                int vPiece = vacatingPieceGrid[c.x, c.y];
                                if (vNode > 0 && vPiece >= 0 && vPiece != pIdx)
                                    AddEdgeOnce(vNode, nodeId, "corridor_cleared", ExitDirection.Down, vPiece, pIdx);
                            }
                        }
                    }

                    movedSet.Clear();
                    for (int k = 0; k < pOffs.Count; k++) movedSet.Add(toPos + pOffs[k]);
                    for (int k = 0; k < pOffs.Count; k++)
                    {
                        Vector2Int oldC = fromPos + pOffs[k];
                        if (!movedSet.Contains(oldC) && oldC.x >= 1 && oldC.x <= W - 2 && oldC.y >= 1 && oldC.y <= H - 2)
                        {
                            vacatingNodeGrid[oldC.x, oldC.y] = nodeId;
                            vacatingPieceGrid[oldC.x, oldC.y] = pIdx;
                        }
                    }
                    origins[pIdx] = toPos;
                    prevNodeByPiece[pIdx] = nodeId;
                    stepNodeId = nodeId;
                }
                else if (st.moveKind == "SlideExit" || st.moveKind == "ExitGate")
                {
                    Vector2Int exitOrigin = st.moveKind == "SlideExit" ? fromPos + st.dir * st.slideDist : fromPos;
                    Vector2Int savedOrigin = origins[pIdx];
                    origins[pIdx] = exitOrigin;
                    int destroyEvents = WitnessCountDestroyEvents(level, n, exited, peeled);
                    BlockColorType effColor = GetEffectivePieceColor(piece, peeled[pIdx]);
                    Vector2Int actualExitDir = st.dir;
                    bool dirMatchesGate = TryDirVectorToExitSide(st.dir, out _)
                        && WitnessValidateGateExit(level, offsets, pIdx, exitOrigin, st.dir, origins, exited, effColor, destroyEvents, out _);
                    if (!dirMatchesGate)
                    {
                        // Handle perpendicular SlideExit (e.g. slide Left into an Up/Down gate, matching runtime/BFS semantics).
                        if (!WitnessCanExitAnywhere(level, offsets, pIdx, exitOrigin, origins, exited, peeled, destroyEvents, out actualExitDir, out string exitErr))
                        {
                            origins[pIdx] = savedOrigin;
                            error = $"piece {piece.pieceId} at {exitOrigin} has no legal gate exit ({exitErr})";
                            activeProfile?.Record(GenerationProfileStage.DependencyPlanGeneration, planStart, false);
                            return false;
                        }
                    }
                    if (!TryDirVectorToExitSide(actualExitDir, out ExitDirection exitSide))
                    {
                        origins[pIdx] = savedOrigin;
                        error = $"invalid exit direction {actualExitDir} at trace step {s}";
                        activeProfile?.Record(GenerationProfileStage.DependencyPlanGeneration, planStart, false);
                        return false;
                    }
                    var slot = FindMatchingGateSlot(plan.sharedGatePlan, piece, pOffs, exitOrigin, exitSide);
                    if (slot == null)
                    {
                        origins[pIdx] = savedOrigin;
                        error = $"no matching gate slot for piece {piece.pieceId} exiting {exitSide} at {exitOrigin}";
                        activeProfile?.Record(GenerationProfileStage.DependencyPlanGeneration, planStart, false);
                        return false;
                    }
                    origins[pIdx] = savedOrigin;
                    if (!slot.assignedPieceIndices.Contains(pIdx))
                        slot.assignedPieceIndices.Add(pIdx);
                    if (slot.assignedPieceIndices.Count >= 2)
                        slot.isSharedCorridor = true;

                    int accessId = plan.AllocateNodeId();
                    int exitId = plan.AllocateNodeId();
                    plan.nodes.Add(new DependencyNode
                    {
                        nodeId = accessId,
                        pieceIndex = pIdx,
                        pieceId = piece.pieceId ?? "",
                        stageKind = DependencyStageKind.GateAccess,
                        stageSequence = seq++,
                        fromOrigin = fromPos,
                        toOrigin = exitOrigin,
                        targetGateId = slot.gateId,
                        corridorSide = slot.side,
                        corridorCrossCoord = slot.gateStart,
                        satisfied = true
                    });
                    plan.nodes.Add(new DependencyNode
                    {
                        nodeId = exitId,
                        pieceIndex = pIdx,
                        pieceId = piece.pieceId ?? "",
                        stageKind = DependencyStageKind.FinalExit,
                        stageSequence = seq++,
                        fromOrigin = exitOrigin,
                        toOrigin = exitOrigin,
                        targetGateId = slot.gateId,
                        corridorSide = slot.side,
                        corridorCrossCoord = slot.gateStart,
                        satisfied = true
                    });
                    AddEdgeOnce(prevNodeByPiece[pIdx], accessId, "multi_stage_sequence", slot.side, pIdx, pIdx);
                    AddEdgeOnce(accessId, exitId, "exit_through_assigned_gate", slot.side, pIdx, pIdx);

                    int slideDist = st.moveKind == "SlideExit" ? st.slideDist : 0;
                    for (int dist = 1; dist <= slideDist; dist++)
                    {
                        Vector2Int cur = fromPos + st.dir * dist;
                        for (int k = 0; k < pOffs.Count; k++)
                        {
                            Vector2Int c = cur + pOffs[k];
                            if (c.x >= 1 && c.x <= W - 2 && c.y >= 1 && c.y <= H - 2)
                            {
                                int vNode = vacatingNodeGrid[c.x, c.y];
                                int vPiece = vacatingPieceGrid[c.x, c.y];
                                if (vNode > 0 && vPiece >= 0 && vPiece != pIdx)
                                    AddEdgeOnce(vNode, accessId, "clear_exit_corridor", slot.side, vPiece, pIdx);
                            }
                        }
                    }

                    for (int k = 0; k < pOffs.Count; k++)
                    {
                        Vector2Int oldC = fromPos + pOffs[k];
                        if (oldC.x >= 1 && oldC.x <= W - 2 && oldC.y >= 1 && oldC.y <= H - 2)
                        {
                            vacatingNodeGrid[oldC.x, oldC.y] = exitId;
                            vacatingPieceGrid[oldC.x, oldC.y] = pIdx;
                        }
                    }
                    origins[pIdx] = exitOrigin;
                    exited[pIdx] = true;
                    prevNodeByPiece[pIdx] = exitId;
                    stepNodeId = exitId;
                }

                // Handle any auto-exits unlocked by this step.
                Array.Copy(exited, preExited, n);
                WitnessApplyAutoExitClosure(level, offsets, n, origins, exited, peeled);
                for (int ap = 0; ap < n; ap++)
                {
                    if (preExited[ap] || !exited[ap]) continue;
                    var aPiece = level.pieces[ap];
                    var aOffs = offsets[ap];
                    SharedGateSlot aSlot = null;
                    exited[ap] = false;
                    int autoDestroyEvents = WitnessCountDestroyEvents(level, n, exited, peeled);
                    if (WitnessCanExitAnywhere(level, offsets, ap, origins[ap], origins, exited, peeled, autoDestroyEvents, out Vector2Int autoExitDir, out _)
                        && TryDirVectorToExitSide(autoExitDir, out ExitDirection autoExitSide))
                    {
                        aSlot = FindMatchingGateSlot(plan.sharedGatePlan, aPiece, aOffs, origins[ap], autoExitSide);
                    }
                    exited[ap] = true;
                    if (aSlot == null)
                        aSlot = FindAutoExitGateSlot(level, plan.sharedGatePlan, aPiece, aOffs, origins[ap]);
                    if (aSlot == null)
                    {
                        error = $"no matching gate slot for auto-exit piece {aPiece.pieceId} at {origins[ap]}";
                        activeProfile?.Record(GenerationProfileStage.DependencyPlanGeneration, planStart, false);
                        return false;
                    }
                    if (!aSlot.assignedPieceIndices.Contains(ap))
                        aSlot.assignedPieceIndices.Add(ap);
                    if (aSlot.assignedPieceIndices.Count >= 2)
                        aSlot.isSharedCorridor = true;

                    int aAccessId = plan.AllocateNodeId();
                    int aExitId = plan.AllocateNodeId();
                    plan.nodes.Add(new DependencyNode
                    {
                        nodeId = aAccessId,
                        pieceIndex = ap,
                        pieceId = aPiece.pieceId ?? "",
                        stageKind = DependencyStageKind.GateAccess,
                        stageSequence = seq++,
                        fromOrigin = origins[ap],
                        toOrigin = origins[ap],
                        targetGateId = aSlot.gateId,
                        corridorSide = aSlot.side,
                        corridorCrossCoord = aSlot.gateStart,
                        satisfied = true
                    });
                    plan.nodes.Add(new DependencyNode
                    {
                        nodeId = aExitId,
                        pieceIndex = ap,
                        pieceId = aPiece.pieceId ?? "",
                        stageKind = DependencyStageKind.FinalExit,
                        stageSequence = seq++,
                        fromOrigin = origins[ap],
                        toOrigin = origins[ap],
                        targetGateId = aSlot.gateId,
                        corridorSide = aSlot.side,
                        corridorCrossCoord = aSlot.gateStart,
                        satisfied = true
                    });
                    AddEdgeOnce(prevNodeByPiece[ap], aAccessId, "multi_stage_sequence", aSlot.side, ap, ap);
                    AddEdgeOnce(stepNodeId, aAccessId, "auto_exit_unlocked", aSlot.side, pIdx, ap);
                    AddEdgeOnce(aAccessId, aExitId, "exit_through_assigned_gate", aSlot.side, ap, ap);
                    for (int k = 0; k < aOffs.Count; k++)
                    {
                        Vector2Int oldC = origins[ap] + aOffs[k];
                        if (oldC.x >= 1 && oldC.x <= W - 2 && oldC.y >= 1 && oldC.y <= H - 2)
                        {
                            vacatingNodeGrid[oldC.x, oldC.y] = aExitId;
                            vacatingPieceGrid[oldC.x, oldC.y] = ap;
                        }
                    }
                    prevNodeByPiece[ap] = aExitId;
                }
            }

            plan.provenance = DependencyPlanProvenance.ReconstructedFromBfsTrace;
            if (!plan.Validate(level, out error))
            {
                activeProfile?.Record(GenerationProfileStage.DependencyPlanGeneration, planStart, false);
                return false;
            }
            rebuiltPlan = plan;
            activeProfile?.Record(GenerationProfileStage.DependencyPlanGeneration, planStart, true);
            return true;
        }

        internal enum ShortcutMutationKind
        {
            ReverseSlideBlocker,
            TwoPieceReverseShift,
            OppositeGateFlip,
            ObstacleRelocation
        }

        internal struct ShortcutMutationProposal
        {
            public ShortcutMutationKind kind;
            public int pieceA;
            public Vector2Int fromA, toA;
            public int pieceB;
            public Vector2Int fromB, toB;
            public ExitDirection oldSide, newSide;
            public int oldGateStart, oldGateLen, newGateStart, newGateLen;
            public BlockColorType newPieceColor, newGateColor;
            public bool reuseExistingGate;
            public Vector2Int obsFrom, obsTo;
            public int priority;
        }

        private static bool TryGetPieceUniqueGateSide(LevelData level, int pieceIdx, out ExitDirection side, out int gateStart, out int gateLen)
        {
            side = ExitDirection.Down;
            gateStart = -1;
            gateLen = 0;
            var p = level.pieces[pieceIdx];
            if (p == null) return false;
            int W = level.gridWidth;
            int H = level.gridHeight;
            ExitDirection[] sides = { ExitDirection.Down, ExitDirection.Up, ExitDirection.Left, ExitDirection.Right };
            int found = 0;
            for (int s = 0; s < 4; s++)
            {
                ExitDirection sd = sides[s];
                bool alongX = sd == ExitDirection.Down || sd == ExitDirection.Up;
                int line = sd == ExitDirection.Down ? 0 : sd == ExitDirection.Up ? H - 1 : sd == ExitDirection.Left ? 0 : W - 1;
                int borderLen = alongX ? W : H;
                int scan = 1;
                while (scan < borderLen - 1)
                {
                    Vector2Int bp = GetBorderCellPos(sd, scan, W, H);
                    CellData gc = level.GetCell(bp.x, bp.y);
                    if ((gc.cellType == CellType.ExitGate || gc.cellType == CellType.HalfExitGate)
                        && gc.exitDirection == sd && gc.gateColorType == p.colorType)
                    {
                        int end = scan;
                        while (end + 1 < borderLen - 1 && IsMatchingPerimeterGateCell(level, alongX, line, end + 1, sd, gc.gateColorType))
                            end++;
                        side = sd;
                        gateStart = scan;
                        gateLen = end - scan + 1;
                        found++;
                        scan = end + 1;
                    }
                    else scan++;
                }
            }
            return found == 1;
        }

        private static ExitDirection OppositeSide(ExitDirection side) => side switch
        {
            ExitDirection.Down => ExitDirection.Up,
            ExitDirection.Up => ExitDirection.Down,
            ExitDirection.Left => ExitDirection.Right,
            _ => ExitDirection.Left
        };

        private static int CountPiecesUsingColorOnSide(LevelData level, ExitDirection side, BlockColorType color, int excludeIdx)
        {
            int c = 0;
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (i == excludeIdx || level.pieces[i] == null) continue;
                var p = level.pieces[i];
                if (p.colorType == color && CanExitInDirection(p.moveRestriction, side))
                    c++;
            }
            return c;
        }

        private static bool ApplyShortcutMutation(LevelData level, ShortcutMutationProposal prop, out List<ReverseWitnessOp> appendedWitnessOps)
        {
            appendedWitnessOps = new List<ReverseWitnessOp>(2);
            int W = level.gridWidth;
            int H = level.gridHeight;

            if (prop.kind == ShortcutMutationKind.ReverseSlideBlocker)
            {
                var p = level.pieces[prop.pieceA];
                p.originPosition = prop.toA;
                appendedWitnessOps.Add(new ReverseWitnessOp
                {
                    kind = ReverseWitnessOpKind.Slide,
                    pieceIndex = prop.pieceA,
                    pieceId = p.pieceId ?? "",
                    fromPos = prop.fromA,
                    toPos = prop.toA
                });
                return true;
            }
            if (prop.kind == ShortcutMutationKind.TwoPieceReverseShift)
            {
                var pA = level.pieces[prop.pieceA];
                var pB = level.pieces[prop.pieceB];
                pA.originPosition = prop.toA;
                pB.originPosition = prop.toB;
                appendedWitnessOps.Add(new ReverseWitnessOp
                {
                    kind = ReverseWitnessOpKind.Slide,
                    pieceIndex = prop.pieceA,
                    pieceId = pA.pieceId ?? "",
                    fromPos = prop.fromA,
                    toPos = prop.toA
                });
                appendedWitnessOps.Add(new ReverseWitnessOp
                {
                    kind = ReverseWitnessOpKind.Slide,
                    pieceIndex = prop.pieceB,
                    pieceId = pB.pieceId ?? "",
                    fromPos = prop.fromB,
                    toPos = prop.toB
                });
                return true;
            }
            if (prop.kind == ShortcutMutationKind.OppositeGateFlip)
            {
                var p = level.pieces[prop.pieceA];
                // Only close old gate if no other piece needs it.
                if (CountPiecesUsingColorOnSide(level, prop.oldSide, p.colorType, prop.pieceA) == 0)
                {
                    ExitDirection inward = OppositeSide(prop.oldSide);
                    for (int gx = prop.oldGateStart; gx < prop.oldGateStart + prop.oldGateLen; gx++)
                    {
                        Vector2Int bp = GetBorderCellPos(prop.oldSide, gx, W, H);
                        level.SetCell(bp.x, bp.y, new CellData(bp, CellType.HalfObstacle) { exitDirection = inward });
                    }
                }
                p.colorType = prop.newPieceColor;
                if (!prop.reuseExistingGate)
                {
                    int alignment = prop.newSide switch
                    {
                        ExitDirection.Down => 0,
                        ExitDirection.Up => 1,
                        ExitDirection.Right => 2,
                        ExitDirection.Left => 3,
                        _ => 0
                    };
                    for (int gx = prop.newGateStart; gx < prop.newGateStart + prop.newGateLen; gx++)
                    {
                        Vector2Int bp = GetBorderCellPos(prop.newSide, gx, W, H);
                        level.SetCell(bp.x, bp.y, new CellData(bp, CellType.HalfExitGate)
                        {
                            exitDirection = prop.newSide,
                            gateColorType = prop.newGateColor,
                            gateAlignment = alignment
                        });
                    }
                }
                return true;
            }
            if (prop.kind == ShortcutMutationKind.ObstacleRelocation)
            {
                if (level.GetCell(prop.obsFrom.x, prop.obsFrom.y).cellType != CellType.Obstacle) return false;
                if (level.GetCell(prop.obsTo.x, prop.obsTo.y).cellType != CellType.Walkable) return false;
                level.SetCell(prop.obsFrom.x, prop.obsFrom.y, new CellData(prop.obsFrom, CellType.Walkable));
                level.SetCell(prop.obsTo.x, prop.obsTo.y, new CellData(prop.obsTo, CellType.Obstacle));
                return true;
            }
            return false;
        }

        private static bool IsCellOccupiedByAnyPiece(LevelData level, Vector2Int cell)
        {
            for (int i = 0; i < level.pieces.Count; i++)
            {
                var p = level.pieces[i];
                if (p?.shape == null) continue;
                var offs = p.GetOrientedOffsets();
                for (int k = 0; k < offs.Count; k++)
                    if (p.originPosition + offs[k] == cell) return true;
            }
            return false;
        }

        private static List<ShortcutMutationProposal> BuildShortcutMutationProposals(
            LevelData level,
            GenerationSettings settings,
            TraceShortcutAnalysis analysis,
            System.Random rng,
            int maxProposals)
        {
            var proposals = new List<ShortcutMutationProposal>(maxProposals * 2);
            int W = level.gridWidth;
            int H = level.gridHeight;
            int n = level.pieces.Count;
            var targetSet = new HashSet<Vector2Int>(analysis.escapeValveCells);

            // Also include cells along early-exiting pieces' exit rays.
            for (int ei = 0; ei < Mathf.Min(3, analysis.earlyExitPieceIndices.Count); ei++)
            {
                int pIdx = analysis.earlyExitPieceIndices[ei];
                var ep = level.pieces[pIdx];
                if (ep?.shape == null) continue;
                var offs = ep.GetOrientedOffsets();
                ExitDirection[] sides = { ExitDirection.Down, ExitDirection.Up, ExitDirection.Left, ExitDirection.Right };
                for (int s = 0; s < 4; s++)
                {
                    if (!CanExitInDirection(ep.moveRestriction, sides[s])) continue;
                    Vector2Int step = sides[s] switch
                    {
                        ExitDirection.Down => Vector2Int.down,
                        ExitDirection.Up => Vector2Int.up,
                        ExitDirection.Left => Vector2Int.left,
                        _ => Vector2Int.right
                    };
                    for (int k = 0; k < offs.Count; k++)
                    {
                        Vector2Int c = ep.originPosition + offs[k] + step;
                        while (c.x >= 1 && c.x <= W - 2 && c.y >= 1 && c.y <= H - 2)
                        {
                            targetSet.Add(c);
                            c += step;
                        }
                    }
                }
            }

            // Mutation A: 1-step legal reverse slides entering escape-valve or early-exit ray cells.
            Vector2Int[] dirs = { Vector2Int.left, Vector2Int.right, Vector2Int.down, Vector2Int.up };
            for (int i = 0; i < n; i++)
            {
                var p = level.pieces[i];
                if (p?.shape == null || p.isMovableBarrier) continue;
                var offs = p.GetOrientedOffsets();
                for (int d = 0; d < 4; d++)
                {
                    Vector2Int dir = dirs[d];
                    if (!CanMoveInDirection(p.moveRestriction, dir)) continue;
                    int maxD = dir.x != 0 ? W - 3 : H - 3;
                    Vector2Int orig = p.originPosition;
                    for (int dist = 1; dist <= maxD; dist++)
                    {
                        Vector2Int dest = orig + dir * dist;
                        if (!CanPieceFitAt(level, p, dest)) break;
                        // Stop probing immediately if this intermediate step would trigger an auto-exit.
                        p.originPosition = dest;
                        bool triggersImmediate = CountImmediateExits(level) > 0;
                        p.originPosition = orig;
                        if (triggersImmediate) break;
                        int hitCount = 0;
                        for (int k = 0; k < offs.Count; k++)
                            if (targetSet.Contains(dest + offs[k])) hitCount++;
                        int prio = hitCount * 10 + (analysis.earlyExitPieceIndices.Contains(i) ? 4 : 0) + (rng != null ? rng.Next(0, 4) : 0);
                        if (hitCount > 0 || (analysis.earlyExitPieceIndices.Contains(i) && DistanceToMatchingGate(level, p, dest) > DistanceToMatchingGate(level, p, p.originPosition)))
                        {
                            proposals.Add(new ShortcutMutationProposal
                            {
                                kind = ShortcutMutationKind.ReverseSlideBlocker,
                                pieceA = i,
                                fromA = p.originPosition,
                                toA = dest,
                                priority = prio
                            });
                        }
                    }
                }
            }

            // Mutation A2: Bounded 2-piece reverse shift (shift A aside, then slide B into a shortcut cell).
            int twoPieceAdded = 0;
            for (int a = 0; a < n && twoPieceAdded < 6; a++)
            {
                var pA = level.pieces[a];
                if (pA?.shape == null || pA.isMovableBarrier) continue;
                Vector2Int origA = pA.originPosition;
                for (int da = 0; da < 4 && twoPieceAdded < 6; da++)
                {
                    Vector2Int dirA = dirs[da];
                    if (!CanMoveInDirection(pA.moveRestriction, dirA)) continue;
                    Vector2Int destA = origA + dirA;
                    if (!CanPieceFitAt(level, pA, destA)) continue;
                    pA.originPosition = destA;
                    for (int b = 0; b < n && twoPieceAdded < 6; b++)
                    {
                        if (b == a) continue;
                        var pB = level.pieces[b];
                        if (pB?.shape == null || pB.isMovableBarrier) continue;
                        var offsB = pB.GetOrientedOffsets();
                        for (int db = 0; db < 4 && twoPieceAdded < 6; db++)
                        {
                            Vector2Int dirB = dirs[db];
                            if (!CanMoveInDirection(pB.moveRestriction, dirB)) continue;
                            Vector2Int destB = pB.originPosition + dirB;
                            if (!CanPieceFitAt(level, pB, destB)) continue;
                            bool entersTarget = false;
                            for (int k = 0; k < offsB.Count; k++)
                                if (targetSet.Contains(destB + offsB[k])) { entersTarget = true; break; }
                            if (entersTarget)
                            {
                                proposals.Add(new ShortcutMutationProposal
                                {
                                    kind = ShortcutMutationKind.TwoPieceReverseShift,
                                    pieceA = a, fromA = origA, toA = destA,
                                    pieceB = b, fromB = pB.originPosition, toB = destB,
                                    priority = 12 + (rng != null ? rng.Next(0, 3) : 0)
                                });
                                twoPieceAdded++;
                            }
                        }
                    }
                    pA.originPosition = origA;
                }
            }

            // Mutation B: Opposite-side gate flip / shared-gate consolidation for earliest exiting pieces.
            for (int ei = 0; ei < Mathf.Min(3, analysis.earlyExitPieceIndices.Count); ei++)
            {
                int pIdx = analysis.earlyExitPieceIndices[ei];
                var ep = level.pieces[pIdx];
                if (ep?.shape == null || ep.isMovableBarrier) continue;
                if (!TryGetPieceUniqueGateSide(level, pIdx, out ExitDirection oldSide, out int oldStart, out int oldLen))
                    continue;
                ExitDirection opp = OppositeSide(oldSide);
                if (!CanExitInDirection(ep.moveRestriction, opp)) continue;
                var offs = ep.GetOrientedOffsets();
                if (!TryGetExitEdge(offs, opp, out int crossMin, out int edgeLen, out _)) continue;
                bool alongX = opp == ExitDirection.Down || opp == ExitDirection.Up;
                int borderLen = alongX ? W : H;
                int rawStart = (alongX ? ep.originPosition.x : ep.originPosition.y) + crossMin;
                if (rawStart < 1 || rawStart + edgeLen - 1 > borderLen - 2) continue;
                int desiredStart = rawStart;

                // Try reusing an existing gate on opposite side first (shared-gate consolidation).
                bool allGate = true;
                bool allWall = true;
                bool hasFirstGateColor = false;
                BlockColorType reusedColor = ep.colorType;
                for (int gx = desiredStart; gx < desiredStart + edgeLen; gx++)
                {
                    Vector2Int bp = GetBorderCellPos(opp, gx, W, H);
                    CellData c = level.GetCell(bp.x, bp.y);
                    if (c.cellType != CellType.HalfObstacle) allWall = false;
                    bool matchGate = (c.cellType == CellType.ExitGate || c.cellType == CellType.HalfExitGate) && c.exitDirection == opp;
                    if (!matchGate)
                    {
                        allGate = false;
                    }
                    else if (!hasFirstGateColor)
                    {
                        hasFirstGateColor = true;
                        reusedColor = c.gateColorType;
                    }
                    else if (c.gateColorType != reusedColor)
                    {
                        allGate = false;
                    }
                }
                bool reusedColorAllowed = reusedColor == BlockColorType.Universal
                    || settings?.allowedColors == null
                    || settings.allowedColors.Count == 0
                    || settings.allowedColors.Contains(reusedColor);
                if (allGate && hasFirstGateColor && reusedColorAllowed)
                {
                    proposals.Add(new ShortcutMutationProposal
                    {
                        kind = ShortcutMutationKind.OppositeGateFlip,
                        pieceA = pIdx,
                        oldSide = oldSide, oldGateStart = oldStart, oldGateLen = oldLen,
                        newSide = opp, newGateStart = desiredStart, newGateLen = edgeLen,
                        newPieceColor = reusedColor == BlockColorType.Universal ? ep.colorType : reusedColor,
                        newGateColor = reusedColor,
                        reuseExistingGate = true,
                        priority = 22
                    });
                }
                else if (allWall)
                {
                    proposals.Add(new ShortcutMutationProposal
                    {
                        kind = ShortcutMutationKind.OppositeGateFlip,
                        pieceA = pIdx,
                        oldSide = oldSide, oldGateStart = oldStart, oldGateLen = oldLen,
                        newSide = opp, newGateStart = desiredStart, newGateLen = edgeLen,
                        newPieceColor = ep.colorType,
                        newGateColor = ep.colorType,
                        reuseExistingGate = false,
                        priority = 18
                    });
                }
            }

            // Mutation C: Legal obstacle relocation to an escape-valve cell (preserves exact obstacle count).
            if (settings != null && settings.allowObstacles)
            {
                var obsCells = new List<Vector2Int>();
                for (int y = 1; y <= H - 2; y++)
                    for (int x = 1; x <= W - 2; x++)
                        if (level.GetCell(x, y).cellType == CellType.Obstacle) obsCells.Add(new Vector2Int(x, y));
                if (obsCells.Count > 0 && analysis.escapeValveCells.Count > 0)
                {
                    for (int oi = 0; oi < Mathf.Min(2, obsCells.Count); oi++)
                    {
                        for (int ti = 0; ti < Mathf.Min(3, analysis.escapeValveCells.Count); ti++)
                        {
                            Vector2Int dest = analysis.escapeValveCells[ti];
                            if (dest.x < 1 || dest.x > W - 2 || dest.y < 1 || dest.y > H - 2) continue;
                            if (level.GetCell(dest.x, dest.y).cellType != CellType.Walkable) continue;
                            if (IsCellOccupiedByAnyPiece(level, dest)) continue;
                            proposals.Add(new ShortcutMutationProposal
                            {
                                kind = ShortcutMutationKind.ObstacleRelocation,
                                obsFrom = obsCells[oi],
                                obsTo = dest,
                                priority = 15
                            });
                        }
                    }
                }
            }

            proposals.Sort((a, b) => b.priority.CompareTo(a.priority));
            if (proposals.Count > maxProposals)
                proposals.RemoveRange(maxProposals, proposals.Count - maxProposals);
            return proposals;
        }

        internal static bool RunTraceGuidedShortcutElimination(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            ref SolverResult solver,
            ReverseWitness witness,
            DependencyPlan plan,
            DependencyConstructionMetrics metrics,
            int targetMoves,
            int minAcceptableMoves,
            float deadlineSeconds,
            int maxRounds = 12,
            int maxMutationsPerRound = 8,
            int fastBfsCap = 85000,
            Func<LevelData, List<ShortcutMutationProposal>> customProposalOverride = null,
            bool forcePlanRebuildFailureForTests = false)
        {
            if (level?.pieces == null || !IsVerifiedSolutionForBoard(level, solver, false))
                return false;

            if (plan != null && !plan.IsValidForBoard(level) && plan.isValid)
                plan.Invalidate("stale_board_fingerprint_at_trace_refine_start");

            if (metrics != null)
            {
                metrics.movesBeforeTraceRefine = solver.optimalMoves;
                metrics.movesAfterTraceRefine = solver.optimalMoves;
                metrics.PopulateFromPlan(plan, level);
            }

            var visitedFingerprints = new HashSet<string> { ComputeSearchFingerprint(level, false) };
            bool anyAccepted = false;
            long exclElimTicks = 0;

            for (int round = 0; round < maxRounds; round++)
            {
                if (activeSolveCancelled) break;
                if (activeSolveWatch != null && !float.IsPositiveInfinity(deadlineSeconds)
                    && activeSolveWatch.Elapsed.TotalSeconds >= deadlineSeconds)
                    break;
                if (solver.optimalMoves >= targetMoves && IsReallyHard(level, solver, targetMoves, out _))
                    break;

                if (plan != null && !plan.IsValidForBoard(level) && plan.isValid)
                    plan.Invalidate("stale_board_fingerprint_before_trace_analysis");

                // Trace analysis is timed exclusively under TraceAnalysis (excluded from ShortcutElimination).
                DependencyPlan validPlanForRound = (plan != null && plan.IsValidForBoard(level)) ? plan : null;
                TraceShortcutAnalysis analysis = AnalyzeBfsSolutionTrace(level, solver, validPlanForRound);
                if (metrics != null)
                {
                    metrics.shortcutsIdentified += analysis.shortcutsIdentified;
                    metrics.dependencyBypassesDetected += analysis.dependencyBypassesDetected;
                }

                long roundStart = System.Diagnostics.Stopwatch.GetTimestamp();
                List<ShortcutMutationProposal> proposals = customProposalOverride != null
                    ? customProposalOverride(level)
                    : BuildShortcutMutationProposals(level, settings, analysis, rng, maxMutationsPerRound);
                if (proposals == null || proposals.Count == 0)
                {
                    exclElimTicks += System.Diagnostics.Stopwatch.GetTimestamp() - roundStart;
                    break;
                }

                bool acceptedInRound = false;
                int oldNearGate = CountPiecesNearMatchingGate(level, 2);

                for (int pi = 0; pi < proposals.Count; pi++)
                {
                    if (activeSolveCancelled) break;
                    if (activeSolveWatch != null && !float.IsPositiveInfinity(deadlineSeconds)
                        && activeSolveWatch.Elapsed.TotalSeconds >= deadlineSeconds)
                        break;

                    var prop = proposals[pi];
                    LevelData snapBoard = CloneLevelData(level);
                    ReverseWitnessSnapshot snapWitnessMeta = witness != null ? witness.CaptureSnapshot() : default;
                    List<ReverseWitnessOp> snapWitnessOps = witness != null ? new List<ReverseWitnessOp>(witness.operations) : null;
                    DependencyPlan snapPlan = plan?.Clone();
                    SolverResult snapSolver = solver;

                    if (metrics != null) metrics.mutationsAttempted++;
                    bool applied = ApplyShortcutMutation(level, prop, out List<ReverseWitnessOp> appendedOps);
                    bool immediateOk = applied && CountImmediateExits(level) == 0;
                    bool geomOk = immediateOk && (prop.kind != ShortcutMutationKind.ObstacleRelocation
                        || ValidateCompactActiveAreaGeometry(level, level.pieces.Count + 4, settings.allowHorizontalOnly, settings.allowVerticalOnly, settings.allowFreeMove, settings.useShape1x1 ? 1 : 2));

                    if (!geomOk)
                    {
                        if (metrics != null) metrics.mutationsRejected++;
                        RestoreLevelData(level, snapBoard);
                        if (witness != null)
                        {
                            witness.operations.Clear();
                            witness.operations.AddRange(snapWitnessOps);
                            witness.RestoreSnapshot(snapWitnessMeta);
                        }
                        plan?.CopyFrom(snapPlan);
                        solver = snapSolver;
                        ClearParkedSearchForTests();
                        UnityEngine.Object.DestroyImmediate(snapBoard);
                        continue;
                    }

                    string fp = ComputeSearchFingerprint(level, false);
                    if (!visitedFingerprints.Add(fp))
                    {
                        if (metrics != null)
                        {
                            metrics.duplicateFingerprintsSkipped++;
                            metrics.mutationsRejected++;
                        }
                        RestoreLevelData(level, snapBoard);
                        if (witness != null)
                        {
                            witness.operations.Clear();
                            witness.operations.AddRange(snapWitnessOps);
                            witness.RestoreSnapshot(snapWitnessMeta);
                        }
                        plan?.CopyFrom(snapPlan);
                        solver = snapSolver;
                        ClearParkedSearchForTests();
                        UnityEngine.Object.DestroyImmediate(snapBoard);
                        continue;
                    }

                    // Always clear parked search cache after any board mutation.
                    ClearParkedSearchForTests();

                    int cap = Mathf.Max(20000, fastBfsCap);
                    SolverResult candSolver = SolveLevelBFS(level, cap, null, false, false);
                    if (metrics != null) metrics.refinementBfsCalls++;

                    if (candSolver.stopReason == BfsStopReason.LimitReached
                        && HasTimeForCandidateEscalation((long)candSolver.elapsedMs, candSolver.exploredStates, cap, HighTargetCustomBfsStates, hasAnySavedCandidate: true))
                    {
                        candSolver = SolveLevelBFS(level, HighTargetCustomBfsStates, null, false, true);
                        if (metrics != null) metrics.refinementBfsCalls++;
                    }

                    bool verifiedCand = IsVerifiedSolutionForBoard(level, candSolver, false);
                    int newNearGate = verifiedCand ? CountPiecesNearMatchingGate(level, 2) : oldNearGate;
                    bool improved = verifiedCand && (
                        candSolver.optimalMoves > solver.optimalMoves
                        || (candSolver.optimalMoves == solver.optimalMoves && solver.optimalMoves >= minAcceptableMoves && newNearGate < oldNearGate));

                    bool witnessOk = false;
                    ReverseWitness replacementWitness = null;
                    if (improved)
                    {
                        if (witness == null)
                        {
                            witnessOk = true;
                        }
                        else if (prop.kind == ShortcutMutationKind.ReverseSlideBlocker || prop.kind == ShortcutMutationKind.TwoPieceReverseShift)
                        {
                            witness.operations.AddRange(appendedOps);
                            witnessOk = ReplayReverseWitness(level, witness, out _, out _)
                                && ValidateWitnessBfsTransitionConsistency(level, witness, 0, out _, logOnDivergence: false);
                        }
                        else
                        {
                            if (ReplayReverseWitness(level, witness, out _, out _)
                                && ValidateWitnessBfsTransitionConsistency(level, witness, 0, out _, logOnDivergence: false))
                            {
                                witnessOk = true;
                            }
                            else if (TryBuildWitnessFromVerifiedBfsTrace(level, candSolver, out replacementWitness, out _))
                            {
                                witnessOk = true;
                            }
                        }
                    }

                    if (improved && witnessOk)
                    {
                        if (replacementWitness != null && witness != null)
                        {
                            witness.operations.Clear();
                            witness.operations.AddRange(replacementWitness.operations);
                            witness.replaySucceeded = replacementWitness.replaySucceeded;
                            witness.witnessMoves = replacementWitness.witnessMoves;
                            witness.boardFingerprint = replacementWitness.boardFingerprint;
                            witness.failureReason = null;
                            witness.failureOperationIndex = -1;
                        }
                        solver = candSolver;
                        if (plan != null)
                        {
                            long planRebuildStart = System.Diagnostics.Stopwatch.GetTimestamp();
                            DependencyPlan rebuiltPlan = null;
                            string planRebuildErr = null;
                            bool rebuiltOk = !forcePlanRebuildFailureForTests
                                && TryRebuildDependencyPlanForBoard(level, candSolver, out rebuiltPlan, out planRebuildErr);
                            if (rebuiltOk)
                            {
                                plan.CopyFrom(rebuiltPlan);
                            }
                            else
                            {
                                string reason = forcePlanRebuildFailureForTests
                                    ? $"forced_rebuild_failure_after_{prop.kind}"
                                    : $"rebuild_unavailable_after_{prop.kind}: {planRebuildErr}";
                                plan.Invalidate(reason);
                            }
                            long planRebuildTicks = System.Diagnostics.Stopwatch.GetTimestamp() - planRebuildStart;
                            if (planRebuildTicks > 0) exclElimTicks -= planRebuildTicks;
                        }
                        if (metrics != null)
                        {
                            metrics.mutationsAccepted++;
                            metrics.movesAfterTraceRefine = solver.optimalMoves;
                            metrics.PopulateFromPlan(plan, level);
                        }
                        anyAccepted = true;
                        acceptedInRound = true;
                        activeProfile?.AddEvent($"traceRefine r{round}: accepted {prop.kind} moves {snapSolver.optimalMoves}->{candSolver.optimalMoves} planAvail={(plan != null && plan.IsValidForBoard(level))}");
                        UnityEngine.Object.DestroyImmediate(snapBoard);
                        break;
                    }

                    if (metrics != null) metrics.mutationsRejected++;
                    RestoreLevelData(level, snapBoard);
                    if (witness != null)
                    {
                        witness.operations.Clear();
                        witness.operations.AddRange(snapWitnessOps);
                        witness.RestoreSnapshot(snapWitnessMeta);
                    }
                    plan?.CopyFrom(snapPlan);
                    solver = snapSolver;
                    ClearParkedSearchForTests();
                    UnityEngine.Object.DestroyImmediate(snapBoard);

                    if (candSolver.stopReason == BfsStopReason.TimeBudgetExceeded || candSolver.stopReason == BfsStopReason.Cancelled)
                    {
                        exclElimTicks += System.Diagnostics.Stopwatch.GetTimestamp() - roundStart;
                        activeProfile?.RecordDelta(GenerationProfileStage.ShortcutElimination, exclElimTicks, anyAccepted);
                        return anyAccepted;
                    }
                }

                exclElimTicks += System.Diagnostics.Stopwatch.GetTimestamp() - roundStart;
                if (!acceptedInRound)
                    break;
            }

            activeProfile?.RecordDelta(GenerationProfileStage.ShortcutElimination, exclElimTicks, anyAccepted);
            return anyAccepted;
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

        private static int CountFrozenPieces(LevelData level)
        {
            int count = 0;
            if (level?.pieces == null) return 0;
            for (int i = 0; i < level.pieces.Count; i++)
                if (level.pieces[i] != null && level.pieces[i].freezeCount > 0) count++;
            return count;
        }

        private static int CountFrozenGateGroups(LevelData level)
        {
            if (level == null) return 0;
            int count = 0;
            var groups = FindExitGateGroups(level);
            for (int g = 0; g < groups.Count; g++)
            {
                bool frozen = false;
                for (int c = 0; c < groups[g].Count; c++)
                {
                    if (level.GetCell(groups[g][c].x, groups[g][c].y).freezeCount > 0)
                    {
                        frozen = true;
                        break;
                    }
                }
                if (frozen) count++;
            }
            return count;
        }

        private static int CountDoubleBlocks(LevelData level)
        {
            int count = 0;
            if (level?.pieces == null) return 0;
            for (int i = 0; i < level.pieces.Count; i++)
                if (level.pieces[i] != null && level.pieces[i].isDoubleBlock) count++;
            return count;
        }

        private static int CountMovableBarriers(LevelData level)
        {
            int count = 0;
            if (level?.pieces == null) return 0;
            for (int i = 0; i < level.pieces.Count; i++)
                if (level.pieces[i] != null && level.pieces[i].isMovableBarrier) count++;
            return count;
        }

        private static SolverResult VerifyOptionalMechanicBoard(
            LevelData level,
            Vector2Int[] targetGateOrigins,
            bool useAdaptiveHighTargetBfs,
            bool treatBarriersAsStatic,
            int standardCap,
            string label)
        {
            if (GenerationBudgetExpired(out string abortReason))
            {
                return new SolverResult
                {
                    isSolvable = false,
                    stopReason = abortReason == "Cancelled"
                        ? BfsStopReason.Cancelled
                        : BfsStopReason.TimeBudgetExceeded,
                    solutionTrace = new List<string>()
                };
            }

            if (useAdaptiveHighTargetBfs && !treatBarriersAsStatic)
                return SolveHighTargetCandidateBfs(level, targetGateOrigins, label, log: false);

            return SolveLevelBFS(level, standardCap, targetGateOrigins, treatBarriersAsStatic, false);
        }

        internal static GenerationResult CommitLevelWithOptionalDoublesForTests(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            SolverResult baseSolver,
            bool useAdaptiveHighTargetBfs,
            float timeBudgetSeconds = 0f)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            return CommitLevelWithOptionalDoubles(level, settings, rng, null, baseSolver, sw, timeBudgetSeconds, useAdaptiveHighTargetBfs);
        }

        private static GenerationResult CommitLevelWithOptionalDoubles(
            LevelData level,
            GenerationSettings settings,
            System.Random rng,
            Vector2Int[] targetGateOrigins,
            SolverResult baseSolver,
            System.Diagnostics.Stopwatch sw = null,
            float timeBudgetSeconds = 0f,
            bool useAdaptiveHighTargetBfs = false)
        {
            var report = new OptionalMechanicsReport
            {
                requestedFrozenPieces = (settings != null && settings.allowFrozenPieces)
                    ? (settings.frozenPieceCount > 0 ? settings.frozenPieceCount : 1)
                    : 0,
                requestedFrozenGates = (settings != null && settings.allowFrozenGates)
                    ? (settings.frozenGateCount > 0 ? settings.frozenGateCount : 1)
                    : 0,
                requestedDoubleBlocks = (settings != null && settings.allowDoubleBlocks)
                    ? (settings.doubleBlockCount > 0 ? settings.doubleBlockCount : 1)
                    : 0,
                requestedMovableBarriers = (settings != null && settings.allowMovableBarriers)
                    ? (settings.movableBarrierCount > 0 ? settings.movableBarrierCount : 1)
                    : 0,
                requestedMysteryBlocks = (settings != null && settings.allowMysteryBlocks)
                    ? (settings.mysteryBlockCount > 0 ? settings.mysteryBlockCount : 1)
                    : 0
            };

            var result = new GenerationResult { success = true, levelData = level, mechanicsReport = report };
            SolverResult currentSolver = baseSolver;
            sw ??= System.Diagnostics.Stopwatch.StartNew();
            bool hasTimeLimit = timeBudgetSeconds > 0f;
            bool TimeLeft(float needSeconds = 3f) =>
                !hasTimeLimit || sw.Elapsed.TotalSeconds + needSeconds < timeBudgetSeconds;

            bool hadPreExistingFreeze = HasAnyPieceFreeze(level);
            // 1. Frozen Pieces (verified independently with full snapshot rollback on failure)
            if (settings != null && settings.allowFrozenPieces)
            {
                if (!TimeLeft(3f))
                {
                    report.RecordSkip("FrozenPieces", BfsStopReason.TimeBudgetExceeded, "insufficient remaining budget");
                }
                else
                {
                    LevelData snap = CloneLevelData(level);
                    SolverResult snapSolver = currentSolver;
                    if (!hadPreExistingFreeze)
                        ApplyFrozenPieces(level, settings, rng);
                    int placedFrozen = CountFrozenPieces(level);
                    if (placedFrozen == 0)
                    {
                        RestoreLevelData(level, snap);
                        currentSolver = snapSolver;
                        report.RecordSkip("FrozenPieces", BfsStopReason.Unknown, "no eligible pieces");
                    }
                    else
                    {
                        SolverResult iced = VerifyOptionalMechanicBoard(level, null, useAdaptiveHighTargetBfs, false, 100000, "frozen pieces");
                        if (IsVerifiedSolutionForBoard(level, iced, false) && iced.optimalMoves >= currentSolver.optimalMoves)
                        {
                            currentSolver = iced;
                            Debug.Log($"LegoLevelGenerator: заморожені блоки (×{placedFrozen}), розв'язок {iced.optimalMoves} ходів.");
                        }
                        else
                        {
                            RestoreLevelData(level, snap);
                            currentSolver = snapSolver;
                            BfsStopReason why = iced.stopReason == BfsStopReason.OptimalVerified
                                ? BfsStopReason.Unknown
                                : iced.stopReason;
                            report.RecordSkip("FrozenPieces", why,
                                iced.stopReason == BfsStopReason.OptimalVerified ? "shortened optimal moves" : null);
                            Debug.LogWarning($"LegoLevelGenerator: заморожені блоки відхилено ({iced.stopReason}) — відновлено попередню дошку.");
                        }
                    }
                    UnityEngine.Object.DestroyImmediate(snap);
                }
            }

            // 2. Frozen Gates (verified independently with full snapshot rollback on failure)
            if (settings != null && settings.allowFrozenGates)
            {
                if (!TimeLeft(3f))
                {
                    report.RecordSkip("FrozenGates", BfsStopReason.TimeBudgetExceeded, "insufficient remaining budget");
                }
                else
                {
                    LevelData snap = CloneLevelData(level);
                    SolverResult snapSolver = currentSolver;
                    ApplyFrozenGates(level, settings, rng);
                    int placedGateFreeze = CountFrozenGateGroups(level);
                    if (placedGateFreeze == 0)
                    {
                        RestoreLevelData(level, snap);
                        currentSolver = snapSolver;
                        report.RecordSkip("FrozenGates", BfsStopReason.Unknown, "no eligible exit gate groups");
                    }
                    else
                    {
                        SolverResult icedGates = VerifyOptionalMechanicBoard(level, null, useAdaptiveHighTargetBfs, false, 100000, "frozen gates");
                        if (IsVerifiedSolutionForBoard(level, icedGates, false) && icedGates.optimalMoves >= currentSolver.optimalMoves)
                        {
                            currentSolver = icedGates;
                            Debug.Log($"LegoLevelGenerator: крижані ворота (×{placedGateFreeze}), розв'язок {icedGates.optimalMoves} ходів.");
                        }
                        else
                        {
                            RestoreLevelData(level, snap);
                            currentSolver = snapSolver;
                            BfsStopReason why = icedGates.stopReason == BfsStopReason.OptimalVerified
                                ? BfsStopReason.Unknown
                                : icedGates.stopReason;
                            report.RecordSkip("FrozenGates", why,
                                icedGates.stopReason == BfsStopReason.OptimalVerified ? "shortened optimal moves" : null);
                            Debug.LogWarning($"LegoLevelGenerator: крижані ворота відхилено ({icedGates.stopReason}) — відновлено попередню дошку.");
                        }
                    }
                    UnityEngine.Object.DestroyImmediate(snap);
                }
            }

            // 3. Double Blocks
            if (settings != null && settings.allowDoubleBlocks)
            {
                if (!TimeLeft(4f))
                {
                    report.RecordSkip("DoubleBlocks", BfsStopReason.TimeBudgetExceeded, "insufficient remaining budget");
                }
                else
                {
                    LevelData snap = CloneLevelData(level);
                    SolverResult snapSolver = currentSolver;
                    if (TryApplySolvableDoubleBlocks(
                            level, settings, rng, targetGateOrigins, currentSolver,
                            out SolverResult withDoubles, out BfsStopReason doubleReason, useAdaptiveHighTargetBfs)
                        && IsVerifiedSolutionForBoard(level, withDoubles, false)
                        && withDoubles.optimalMoves >= currentSolver.optimalMoves)
                    {
                        currentSolver = withDoubles;
                        int placedDoubles = CountDoubleBlocks(level);
                        if (placedDoubles > 0)
                            Debug.Log($"LegoLevelGenerator: додано подвійні блоки (▣ ×{placedDoubles}), розв'язок {withDoubles.optimalMoves} ходів.");
                        if (placedDoubles < report.requestedDoubleBlocks)
                            report.RecordSkip("DoubleBlocks", doubleReason, $"applied {placedDoubles}/{report.requestedDoubleBlocks}");
                    }
                    else
                    {
                        RestoreLevelData(level, snap);
                        currentSolver = snapSolver;
                        BfsStopReason why = doubleReason == BfsStopReason.OptimalVerified ? BfsStopReason.Unknown : doubleReason;
                        report.RecordSkip("DoubleBlocks", why,
                            doubleReason == BfsStopReason.OptimalVerified ? "shortened optimal moves" : null);
                        Debug.LogWarning($"LegoLevelGenerator: не вдалося додати розв'язувані подвійні блоки ({doubleReason}) — відновлено попередню дошку.");
                    }
                    UnityEngine.Object.DestroyImmediate(snap);
                }
            }

            // 4. Movable Barriers (no artificial clamp to 2; capped only by BFS 16-piece limit and placement ceiling 6)
            if (settings != null && settings.allowMovableBarriers)
            {
                if (!TimeLeft(5f))
                {
                    report.RecordSkip("MovableBarriers", BfsStopReason.TimeBudgetExceeded, "insufficient remaining budget");
                }
                else
                {
                    LevelData snap = CloneLevelData(level);
                    SolverResult snapSolver = currentSolver;
                    int asked = settings.movableBarrierCount > 0 ? settings.movableBarrierCount : 1;
                    int room = Mathf.Max(0, 16 - (level.pieces != null ? level.pieces.Count : 0));
                    if (room == 0)
                    {
                        report.RecordSkip("MovableBarriers", BfsStopReason.InvalidInitialState, "BFS 16-piece limit reached");
                    }
                    else if (TryApplyMovableBarriers(
                            level, settings, rng, currentSolver,
                            out SolverResult withBarriers, out BfsStopReason barrierReason, useAdaptiveHighTargetBfs)
                        && IsVerifiedSolutionForBoard(level, withBarriers, false)
                        && withBarriers.optimalMoves >= currentSolver.optimalMoves)
                    {
                        currentSolver = withBarriers;
                        int placedBarriers = CountMovableBarriers(level);
                        if (placedBarriers > 0)
                            Debug.Log($"LegoLevelGenerator: додано рухомі бар'єри (🧱 ×{placedBarriers}/{asked}), розв'язок {withBarriers.optimalMoves} ходів.");
                        if (placedBarriers < asked)
                            report.RecordSkip("MovableBarriers", barrierReason, $"applied {placedBarriers}/{asked}");
                    }
                    else
                    {
                        RestoreLevelData(level, snap);
                        currentSolver = snapSolver;
                        BfsStopReason why = barrierReason == BfsStopReason.OptimalVerified ? BfsStopReason.Unknown : barrierReason;
                        report.RecordSkip("MovableBarriers", why,
                            barrierReason == BfsStopReason.OptimalVerified ? "shortened optimal moves" : null);
                        Debug.LogWarning($"LegoLevelGenerator: не вдалося додати рухомі бар'єри ({barrierReason}) — відновлено попередню дошку.");
                    }
                    UnityEngine.Object.DestroyImmediate(snap);
                }
            }

            // 5. Mystery Blocks
            if (settings != null && settings.allowMysteryBlocks)
            {
                if (!TimeLeft(2f))
                {
                    report.RecordSkip("MysteryBlocks", BfsStopReason.TimeBudgetExceeded, "insufficient remaining budget");
                }
                else
                {
                    LevelData snap = CloneLevelData(level);
                    SolverResult snapSolver = currentSolver;
                    if (TryApplyMysteryBlocks(level, settings, rng))
                    {
                        SolverResult mysteried = VerifyOptionalMechanicBoard(level, targetGateOrigins, useAdaptiveHighTargetBfs, false, 120000, "mystery blocks");
                        if (IsVerifiedSolutionForBoard(level, mysteried, false))
                        {
                            currentSolver = mysteried;
                            int placedMystery = CountMysteryBlocks(level);
                            if (placedMystery > 0)
                                Debug.Log($"LegoLevelGenerator: додано невідомі блоки (❓ ×{placedMystery}).");
                        }
                        else
                        {
                            RestoreLevelData(level, snap);
                            currentSolver = snapSolver;
                            report.RecordSkip("MysteryBlocks", mysteried.stopReason);
                            Debug.LogWarning($"LegoLevelGenerator: mystery-блоки не підтверджені ({mysteried.stopReason}) — властивості відновлено.");
                        }
                    }
                    else
                    {
                        RestoreLevelData(level, snap);
                        currentSolver = snapSolver;
                        report.RecordSkip("MysteryBlocks", BfsStopReason.Unknown, "no eligible pieces");
                        Debug.LogWarning("LegoLevelGenerator: не вдалося додати невідомі блоки — залишено рівень без них.");
                    }
                    UnityEngine.Object.DestroyImmediate(snap);
                }
            }

            SolverResult verifiedCommit = VerifyOptionalMechanicBoard(level, targetGateOrigins, useAdaptiveHighTargetBfs, false, 120000, "commit verify");
            if (IsVerifiedSolutionForBoard(level, verifiedCommit, false))
                currentSolver = verifiedCommit;
            else if (!IsVerifiedSolutionForBoard(level, currentSolver, false))
                currentSolver = default;

            report.appliedFrozenPieces = CountFrozenPieces(level);
            report.appliedFrozenGates = CountFrozenGateGroups(level);
            report.appliedDoubleBlocks = CountDoubleBlocks(level);
            report.appliedMovableBarriers = CountMovableBarriers(level);
            report.appliedMysteryBlocks = CountMysteryBlocks(level);
            report.RefreshSummary();

            result.mechanicsReport = report;
            result.hasMechanicWarning = report.HasUnmetRequestedMechanics;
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
            out SolverResult finalSolver,
            out BfsStopReason lastFailureReason,
            bool useAdaptiveHighTargetBfs = false)
        {
            finalSolver = baseSolver;
            lastFailureReason = BfsStopReason.Unknown;
            if (level == null || settings == null || !settings.allowMovableBarriers || level.pieces == null)
                return false;

            int asked = settings.movableBarrierCount > 0 ? settings.movableBarrierCount : 1;
            Debug.Log($"LegoLevelGenerator: 🧱 спроба додати бар'єри ×{asked} (деталей зараз: {level.pieces.Count}).");

            ClearMovableBarriers(level);

            int room = Mathf.Max(0, 16 - level.pieces.Count); // BFS hard cap
            if (room == 0)
            {
                lastFailureReason = BfsStopReason.InvalidInitialState;
                Debug.LogWarning("LegoLevelGenerator: немає місця під бар'єри (ліміт 16 деталей у BFS).");
                return false;
            }

            int desired = Mathf.Clamp(asked, 1, Mathf.Min(6, room));
            List<LegoShapeDefinition> barrierShapes = LoadShapesMatchingSettings(settings, out string barrierShapeErr, allowExplicitFallback: false);
            if (barrierShapes.Count == 0)
            {
                lastFailureReason = BfsStopReason.InvalidInitialState;
                Debug.LogWarning("LegoLevelGenerator: немає дозволених форм для рухомих бар'єрів — " + barrierShapeErr);
                return false;
            }

            List<Vector2Int> baseCandidates = CollectBarrierOriginCandidates(level);
            if (baseCandidates.Count == 0)
            {
                lastFailureReason = BfsStopReason.NoSolution;
                Debug.LogWarning("LegoLevelGenerator: немає вільних клітинок для рухомих бар'єрів.");
                return false;
            }

            PreferPeripheralBarrierCells(level, baseCandidates);

            for (int count = desired; count >= 1; count--)
            {
                if (GenerationBudgetExpired(out string budgetAbort))
                {
                    ClearMovableBarriers(level);
                    lastFailureReason = budgetAbort == "Cancelled" ? BfsStopReason.Cancelled : BfsStopReason.TimeBudgetExceeded;
                    finalSolver = baseSolver;
                    return false;
                }

                // Phase A: static solve is only a feasibility pre-check. Final metric must be movable.
                if (TryPlaceBarriersWithValidation(
                        level, barrierShapes, baseCandidates, count, rng,
                        treatAsStatic: true, maxStates: 25000, useAdaptiveHighTargetBfs: false,
                        out _, out BfsStopReason staticStop))
                {
                    SolverResult movableAfterStatic = VerifyOptionalMechanicBoard(
                        level, null, useAdaptiveHighTargetBfs, false, 45000, $"barrier movable x{count}");
                    if (IsVerifiedSolutionForBoard(level, movableAfterStatic, false))
                    {
                        finalSolver = movableAfterStatic;
                        if (count < asked)
                            lastFailureReason = BfsStopReason.Unknown;
                        return true;
                    }
                    lastFailureReason = movableAfterStatic.stopReason;
                    ClearMovableBarriers(level);
                    if (movableAfterStatic.stopReason == BfsStopReason.TimeBudgetExceeded
                        || movableAfterStatic.stopReason == BfsStopReason.Cancelled)
                    {
                        finalSolver = baseSolver;
                        return false;
                    }
                }
                else
                {
                    lastFailureReason = staticStop;
                    if (staticStop == BfsStopReason.TimeBudgetExceeded || staticStop == BfsStopReason.Cancelled)
                    {
                        finalSolver = baseSolver;
                        return false;
                    }
                }

                // Phase B: movable barriers — may need to be slid aside for the solution.
                if (TryPlaceBarriersWithValidation(
                        level, barrierShapes, baseCandidates, count, rng,
                        treatAsStatic: false, maxStates: 45000, useAdaptiveHighTargetBfs: useAdaptiveHighTargetBfs,
                        out finalSolver, out BfsStopReason movableStop)
                    && IsVerifiedSolutionForBoard(level, finalSolver, false))
                {
                    if (count < asked)
                        lastFailureReason = movableStop;
                    return true;
                }
                lastFailureReason = movableStop;
                if (movableStop == BfsStopReason.TimeBudgetExceeded || movableStop == BfsStopReason.Cancelled)
                {
                    ClearMovableBarriers(level);
                    finalSolver = baseSolver;
                    return false;
                }
            }

            // Phase C: last resort — try peripheral Free barriers with full movable verification.
            PreferPeripheralBarrierCells(level, baseCandidates);
            ClearMovableBarriers(level);
            int forced = PlaceFreeBarriers(level, barrierShapes, baseCandidates, desired, rng);
            if (forced > 0)
            {
                SolverResult movable = VerifyOptionalMechanicBoard(
                    level, null, useAdaptiveHighTargetBfs, false, 45000, "barrier phase C");
                if (IsVerifiedSolutionForBoard(level, movable, false))
                {
                    finalSolver = movable;
                    Debug.Log($"LegoLevelGenerator: 🧱 бар'єри ({forced}/{asked}) додано (movable verified).");
                    return true;
                }

                lastFailureReason = movable.stopReason;
                ClearMovableBarriers(level);
                finalSolver = baseSolver;
                Debug.LogWarning($"LegoLevelGenerator: 🧱 Phase C відхилено ({movable.stopReason}) — дошку відкотили.");
                return false;
            }

            ClearMovableBarriers(level);
            Debug.LogWarning($"LegoLevelGenerator: не вдалося розмістити рухомі бар'єри (просили {asked}, origins {baseCandidates.Count}, форм {barrierShapes.Count}, stop={lastFailureReason}).");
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
            bool useAdaptiveHighTargetBfs,
            out SolverResult finalSolver,
            out BfsStopReason lastFailureReason)
        {
            finalSolver = default;
            lastFailureReason = BfsStopReason.Unknown;
            int attempts = Mathf.Clamp(8 + count * 3, 8, 18);
            for (int attempt = 0; attempt < attempts; attempt++)
            {
                if (GenerationBudgetExpired(out string abortReason))
                {
                    ClearMovableBarriers(level);
                    lastFailureReason = abortReason == "Cancelled" ? BfsStopReason.Cancelled : BfsStopReason.TimeBudgetExceeded;
                    return false;
                }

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

                SolverResult solved = VerifyOptionalMechanicBoard(
                    level, null, useAdaptiveHighTargetBfs, treatAsStatic, maxStates,
                    treatAsStatic ? $"barrier static x{count}" : $"barrier movable try {attempt + 1}");
                if (!IsVerifiedSolutionForBoard(level, solved, treatAsStatic))
                {
                    lastFailureReason = solved.stopReason;
                    if (solved.stopReason == BfsStopReason.TimeBudgetExceeded || solved.stopReason == BfsStopReason.Cancelled)
                    {
                        ClearMovableBarriers(level);
                        return false;
                    }
                    continue;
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
            out SolverResult finalSolver,
            out BfsStopReason lastFailureReason,
            bool useAdaptiveHighTargetBfs = false)
        {
            finalSolver = baseSolver;
            lastFailureReason = BfsStopReason.Unknown;
            if (level == null || settings == null || !settings.allowDoubleBlocks)
                return true;
            if (level.pieces == null || level.pieces.Count == 0)
            {
                lastFailureReason = BfsStopReason.InvalidInitialState;
                return false;
            }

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

            var triedFingerprints = new HashSet<string>();

            // desired == 1: try each single piece systematically.
            if (desired <= 1)
            {
                for (int p = 0; p < pieceOrder.Count; p++)
                {
                    int pieceIdx = pieceOrder[p];
                    var piece = level.pieces[pieceIdx];
                    if (piece == null || piece.isMovableBarrier || piece.isMysteryBlock) continue;

                    for (int g = 0; g < innerPool.Count; g++)
                    {
                        if (GenerationBudgetExpired(out string abortReason))
                        {
                            ClearDoubleBlocks(level);
                            lastFailureReason = abortReason == "Cancelled" ? BfsStopReason.Cancelled : BfsStopReason.TimeBudgetExceeded;
                            return false;
                        }

                        BlockColorType inner = innerPool[g];
                        if (inner == piece.colorType || inner == BlockColorType.Universal)
                            continue;

                        ClearDoubleBlocks(level);
                        piece.isDoubleBlock = true;
                        piece.innerColorType = inner;

                        string fp = ComputeSearchFingerprint(level, false);
                        if (!triedFingerprints.Add(fp))
                            continue;

                        SolverResult solved = VerifyOptionalMechanicBoard(level, targetGateOrigins, useAdaptiveHighTargetBfs, false, 25000, "double single");
                        if (IsVerifiedSolutionForBoard(level, solved, false))
                        {
                            finalSolver = solved;
                            return true;
                        }
                        lastFailureReason = solved.stopReason;
                        if (solved.stopReason == BfsStopReason.TimeBudgetExceeded || solved.stopReason == BfsStopReason.Cancelled)
                        {
                            ClearDoubleBlocks(level);
                            return false;
                        }
                    }
                }

                ClearDoubleBlocks(level);
                return false;
            }

            // desired > 1: multi-assign attempts first (skipping duplicate fingerprints).
            for (int attempt = 0; attempt < 8; attempt++)
            {
                if (GenerationBudgetExpired(out string abortReason))
                {
                    ClearDoubleBlocks(level);
                    lastFailureReason = abortReason == "Cancelled" ? BfsStopReason.Cancelled : BfsStopReason.TimeBudgetExceeded;
                    return false;
                }

                ApplyDoubleBlocks(level, settings, rng, desired);
                if (!HasAnyDoubleBlock(level))
                    break;

                string fp = ComputeSearchFingerprint(level, false);
                if (!triedFingerprints.Add(fp))
                    continue;

                SolverResult solved = VerifyOptionalMechanicBoard(level, targetGateOrigins, useAdaptiveHighTargetBfs, false, 25000, $"double multi try {attempt + 1}");
                if (IsVerifiedSolutionForBoard(level, solved, false))
                {
                    finalSolver = solved;
                    return true;
                }
                lastFailureReason = solved.stopReason;
                if (solved.stopReason == BfsStopReason.TimeBudgetExceeded || solved.stopReason == BfsStopReason.Cancelled)
                {
                    ClearDoubleBlocks(level);
                    return false;
                }
            }

            // Fall back: try fewer doubles (still strictly verified and honestly reported).
            int singleTries = Mathf.Min(pieceOrder.Count, 6);
            for (int p = 0; p < singleTries; p++)
            {
                int pieceIdx = pieceOrder[p];
                var piece = level.pieces[pieceIdx];
                if (piece == null) continue;

                for (int g = 0; g < innerPool.Count; g++)
                {
                    if (GenerationBudgetExpired(out string abortReason))
                    {
                        ClearDoubleBlocks(level);
                        lastFailureReason = abortReason == "Cancelled" ? BfsStopReason.Cancelled : BfsStopReason.TimeBudgetExceeded;
                        return false;
                    }

                    BlockColorType inner = innerPool[g];
                    if (inner == piece.colorType || inner == BlockColorType.Universal)
                        continue;

                    ClearDoubleBlocks(level);
                    piece.isDoubleBlock = true;
                    piece.innerColorType = inner;

                    string fp = ComputeSearchFingerprint(level, false);
                    if (!triedFingerprints.Add(fp))
                        continue;

                    SolverResult solved = VerifyOptionalMechanicBoard(level, targetGateOrigins, useAdaptiveHighTargetBfs, false, 25000, "double fallback single");
                    if (IsVerifiedSolutionForBoard(level, solved, false))
                    {
                        finalSolver = solved;
                        return true;
                    }
                    lastFailureReason = solved.stopReason;
                    if (solved.stopReason == BfsStopReason.TimeBudgetExceeded || solved.stopReason == BfsStopReason.Cancelled)
                    {
                        ClearDoubleBlocks(level);
                        return false;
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

        private sealed class ConstructionScratch
        {
            public readonly int W;
            public readonly int H;
            public readonly bool[,] isWalkable;
            public readonly int[,] occGrid;
            public readonly int[,] stampGrid;
            public int stampId;
            public readonly List<Vector2Int>[] pieceOffsets;
            public readonly int[] localMinX;
            public readonly int[] localMaxX;
            public readonly int[] localMinY;
            public readonly int[] localMaxY;
            public readonly int[] sideGateCount = new int[4];
            public readonly List<(int x, int y, ExitDirection side, BlockColorType color)> gates =
                new List<(int x, int y, ExitDirection side, BlockColorType color)>(32);
            public int freeWalkableCells;

            public ConstructionScratch(int width, int height, int maxPieces)
            {
                W = width;
                H = height;
                isWalkable = new bool[width, height];
                occGrid = new int[width, height];
                stampGrid = new int[width, height];
                for (int x = 0; x < width; x++)
                    for (int y = 0; y < height; y++)
                        occGrid[x, y] = -1;
                pieceOffsets = new List<Vector2Int>[maxPieces];
                localMinX = new int[maxPieces];
                localMaxX = new int[maxPieces];
                localMinY = new int[maxPieces];
                localMaxY = new int[maxPieces];
            }

            public void SyncWalkable(LevelData level)
            {
                freeWalkableCells = 0;
                for (int y = 0; y < H; y++)
                {
                    for (int x = 0; x < W; x++)
                    {
                        bool walk = level.GetCell(x, y).cellType == CellType.Walkable;
                        isWalkable[x, y] = walk;
                        occGrid[x, y] = -1;
                        if (walk && x >= 1 && x <= W - 2 && y >= 1 && y <= H - 2)
                            freeWalkableCells++;
                    }
                }
            }

            public int NextStamp()
            {
                if (stampId == int.MaxValue)
                {
                    Array.Clear(stampGrid, 0, stampGrid.Length);
                    stampId = 1;
                }
                else
                {
                    stampId++;
                }
                return stampId;
            }

            public void SetPieceGeometry(int idx, List<Vector2Int> offsets)
            {
                pieceOffsets[idx] = offsets;
                int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
                if (offsets != null)
                {
                    for (int k = 0; k < offsets.Count; k++)
                    {
                        var o = offsets[k];
                        if (o.x < minX) minX = o.x;
                        if (o.x > maxX) maxX = o.x;
                        if (o.y < minY) minY = o.y;
                        if (o.y > maxY) maxY = o.y;
                    }
                }
                localMinX[idx] = minX;
                localMaxX[idx] = maxX;
                localMinY[idx] = minY;
                localMaxY[idx] = maxY;
            }

            public void PlacePiece(int idx, Vector2Int origin)
            {
                var offs = pieceOffsets[idx];
                if (offs == null) return;
                for (int k = 0; k < offs.Count; k++)
                {
                    int cx = origin.x + offs[k].x;
                    int cy = origin.y + offs[k].y;
                    if (cx >= 0 && cx < W && cy >= 0 && cy < H)
                        occGrid[cx, cy] = idx;
                }
                freeWalkableCells = Mathf.Max(0, freeWalkableCells - offs.Count);
            }

            public void RemovePiece(int idx, Vector2Int origin)
            {
                var offs = pieceOffsets[idx];
                if (offs == null) return;
                for (int k = 0; k < offs.Count; k++)
                {
                    int cx = origin.x + offs[k].x;
                    int cy = origin.y + offs[k].y;
                    if (cx >= 0 && cx < W && cy >= 0 && cy < H && occGrid[cx, cy] == idx)
                        occGrid[cx, cy] = -1;
                }
                freeWalkableCells += offs.Count;
            }

            public void MovePiece(int idx, Vector2Int oldOrigin, Vector2Int newOrigin)
            {
                if (oldOrigin == newOrigin) return;
                var offs = pieceOffsets[idx];
                if (offs == null) return;
                for (int k = 0; k < offs.Count; k++)
                {
                    int ox = oldOrigin.x + offs[k].x;
                    int oy = oldOrigin.y + offs[k].y;
                    if (ox >= 0 && ox < W && oy >= 0 && oy < H && occGrid[ox, oy] == idx)
                        occGrid[ox, oy] = -1;
                }
                for (int k = 0; k < offs.Count; k++)
                {
                    int nx = newOrigin.x + offs[k].x;
                    int ny = newOrigin.y + offs[k].y;
                    if (nx >= 0 && nx < W && ny >= 0 && ny < H)
                        occGrid[nx, ny] = idx;
                }
            }

            public void AddGate(int x, int y, ExitDirection side, BlockColorType color)
            {
                sideGateCount[(int)side]++;
                gates.Add((x, y, side, color));
            }

            public void RemoveGatesFrom(int savedCount, ExitDirection side, int removed)
            {
                if (gates.Count > savedCount)
                    gates.RemoveRange(savedCount, gates.Count - savedCount);
                sideGateCount[(int)side] = Mathf.Max(0, sideGateCount[(int)side] - removed);
            }
        }

        private struct PrecomputedShapeVariant
        {
            public LegoShapeDefinition shape;
            public int rot;
            public List<Vector2Int> offsets;
            public Vector2Int bounds;
            public int cellCount;
            public bool hasDown, hasUp, hasLeft, hasRight;
            public int downCrossMin, downEdgeLen, downEdgeDepth;
            public int upCrossMin, upEdgeLen, upEdgeDepth;
            public int leftCrossMin, leftEdgeLen, leftEdgeDepth;
            public int rightCrossMin, rightEdgeLen, rightEdgeDepth;

            public bool TryGetEdge(ExitDirection side, out int crossMin, out int edgeLen, out int edgeDepth)
            {
                switch (side)
                {
                    case ExitDirection.Down:
                        crossMin = downCrossMin; edgeLen = downEdgeLen; edgeDepth = downEdgeDepth; return hasDown;
                    case ExitDirection.Up:
                        crossMin = upCrossMin; edgeLen = upEdgeLen; edgeDepth = upEdgeDepth; return hasUp;
                    case ExitDirection.Left:
                        crossMin = leftCrossMin; edgeLen = leftEdgeLen; edgeDepth = leftEdgeDepth; return hasLeft;
                    case ExitDirection.Right:
                        crossMin = rightCrossMin; edgeLen = rightEdgeLen; edgeDepth = rightEdgeDepth; return hasRight;
                    default:
                        crossMin = 0; edgeLen = 0; edgeDepth = 0; return false;
                }
            }
        }

        private static bool CanFitAtFast(ConstructionScratch scratch, List<Vector2Int> offsets, Vector2Int origin, int ignorePieceIdx = -1)
        {
            if (scratch == null || offsets == null || offsets.Count == 0) return false;
            int maxX = scratch.W - 2;
            int maxY = scratch.H - 2;
            for (int k = 0; k < offsets.Count; k++)
            {
                int cx = origin.x + offsets[k].x;
                int cy = origin.y + offsets[k].y;
                if (cx < 1 || cx > maxX || cy < 1 || cy > maxY) return false;
                if (!scratch.isWalkable[cx, cy]) return false;
                int owner = scratch.occGrid[cx, cy];
                if (owner >= 0 && owner != ignorePieceIdx) return false;
            }
            return true;
        }

        private static bool AnyRequiredPieceCanAutoExitFast(LevelData level, ConstructionScratch scratch)
        {
            if (level?.pieces == null || scratch == null) return false;
            int n = level.pieces.Count;
            int maxInnerX = scratch.W - 2;
            int maxInnerY = scratch.H - 2;
            for (int i = 0; i < n; i++)
            {
                var p = level.pieces[i];
                if (p == null || p.isMovableBarrier) continue;
                MoveRestriction r = p.moveRestriction;
                if (!CanPerformAnyPlayerAction(r)) continue;
                Vector2Int o = p.originPosition;

                if (scratch.sideGateCount[(int)ExitDirection.Down] > 0
                    && o.y + scratch.localMinY[i] == 1
                    && CanExitInDirection(r, Vector2Int.down)
                    && CanExitImmediately(level, p, o, Vector2Int.down))
                    return true;
                if (scratch.sideGateCount[(int)ExitDirection.Up] > 0
                    && o.y + scratch.localMaxY[i] == maxInnerY
                    && CanExitInDirection(r, Vector2Int.up)
                    && CanExitImmediately(level, p, o, Vector2Int.up))
                    return true;
                if (scratch.sideGateCount[(int)ExitDirection.Left] > 0
                    && o.x + scratch.localMinX[i] == 1
                    && CanExitInDirection(r, Vector2Int.left)
                    && CanExitImmediately(level, p, o, Vector2Int.left))
                    return true;
                if (scratch.sideGateCount[(int)ExitDirection.Right] > 0
                    && o.x + scratch.localMaxX[i] == maxInnerX
                    && CanExitInDirection(r, Vector2Int.right)
                    && CanExitImmediately(level, p, o, Vector2Int.right))
                    return true;
            }
            return false;
        }

        private static int ScoreBlockingPlacementFast(LevelData level, ConstructionScratch scratch, int movingIdx, Vector2Int candidateOrigin)
        {
            if (level?.pieces == null || scratch == null || movingIdx < 0 || movingIdx >= level.pieces.Count)
                return 0;
            var movingPiece = level.pieces[movingIdx];
            var selfOffs = scratch.pieceOffsets[movingIdx];
            if (movingPiece == null || selfOffs == null || selfOffs.Count == 0)
                return 0;

            int minGateDist = int.MaxValue;
            int gateCount = scratch.gates.Count;
            int stamp = scratch.NextStamp();
            int W = scratch.W;
            int H = scratch.H;
            for (int k = 0; k < selfOffs.Count; k++)
            {
                int cx = candidateOrigin.x + selfOffs[k].x;
                int cy = candidateOrigin.y + selfOffs[k].y;
                if (cx >= 0 && cx < W && cy >= 0 && cy < H)
                    scratch.stampGrid[cx, cy] = stamp;

                for (int g = 0; g < gateCount; g++)
                {
                    var gate = scratch.gates[g];
                    if (gate.color != BlockColorType.Universal && gate.color != movingPiece.colorType) continue;
                    int d = Math.Abs(cx - gate.x) + Math.Abs(cy - gate.y);
                    if (d < minGateDist) minGateDist = d;
                }
            }
            int score = (minGateDist != int.MaxValue && minGateDist >= 3) ? 3 : 0;

            int n = level.pieces.Count;
            for (int i = 0; i < n; i++)
            {
                if (i == movingIdx) continue;
                var other = level.pieces[i];
                var oOffs = scratch.pieceOffsets[i];
                if (other == null || other.isMovableBarrier || oOffs == null || oOffs.Count == 0) continue;

                MoveRestriction r = other.moveRestriction;
                if (!CanPerformAnyPlayerAction(r)) continue;
                Vector2Int oPos = other.originPosition;
                bool blocksOther = false;

                for (int s = 0; s < 4 && !blocksOther; s++)
                {
                    ExitDirection side = (ExitDirection)s;
                    if (scratch.sideGateCount[s] == 0) continue;
                    if (!CanExitInDirection(r, side)) continue;
                    int stepX = side == ExitDirection.Left ? -1 : (side == ExitDirection.Right ? 1 : 0);
                    int stepY = side == ExitDirection.Down ? -1 : (side == ExitDirection.Up ? 1 : 0);

                    for (int k = 0; k < oOffs.Count && !blocksOther; k++)
                    {
                        int px = oPos.x + oOffs[k].x + stepX;
                        int py = oPos.y + oOffs[k].y + stepY;
                        while (px >= 1 && px <= W - 2 && py >= 1 && py <= H - 2)
                        {
                            if (scratch.stampGrid[px, py] == stamp)
                            {
                                int bx = side == ExitDirection.Left ? 0 : (side == ExitDirection.Right ? W - 1 : px);
                                int by = side == ExitDirection.Down ? 0 : (side == ExitDirection.Up ? H - 1 : py);
                                CellData gc = level.GetCell(bx, by);
                                if ((gc.cellType == CellType.ExitGate || gc.cellType == CellType.HalfExitGate)
                                    && gc.exitDirection == side
                                    && (gc.gateColorType == BlockColorType.Universal || gc.gateColorType == other.colorType))
                                {
                                    score += 4;
                                    blocksOther = true;
                                }
                                break;
                            }
                            if (!scratch.isWalkable[px, py]) break;
                            px += stepX;
                            py += stepY;
                        }
                    }
                }
            }
            return score;
        }

        private static bool BuildLevelWithReverseSolver(
            LevelData level,
            GenerationSettings settings,
            List<LegoShapeDefinition> shapePool,
            System.Random rng,
            out Vector2Int[] targetGateOrigins,
            out List<string> reverseSolutionTrace,
            out ReverseWitness builtWitness,
            out List<InternalRetryDiagnostic> retryDiagnostics,
            out string failureCategory,
            int outerAttemptIndex = 0,
            BoardArchetype? userRequestedArchetype = null,
            int scrambleStepsOverride = -1,
            List<ActiveAreaPlan> precomputedActivePlans = null)
        {
            return BuildLevelWithReverseSolver(
                level, settings, shapePool, rng,
                out targetGateOrigins, out reverseSolutionTrace, out builtWitness, out _,
                out retryDiagnostics, out failureCategory,
                outerAttemptIndex, userRequestedArchetype, scrambleStepsOverride, precomputedActivePlans);
        }

        private static bool BuildLevelWithReverseSolver(
            LevelData level,
            GenerationSettings settings,
            List<LegoShapeDefinition> shapePool,
            System.Random rng,
            out Vector2Int[] targetGateOrigins,
            out List<string> reverseSolutionTrace,
            out ReverseWitness builtWitness,
            out DependencyPlan builtPlan,
            out List<InternalRetryDiagnostic> retryDiagnostics,
            out string failureCategory,
            int outerAttemptIndex = 0,
            BoardArchetype? userRequestedArchetype = null,
            int scrambleStepsOverride = -1,
            List<ActiveAreaPlan> precomputedActivePlans = null)
        {
            targetGateOrigins = null;
            reverseSolutionTrace = new List<string>();
            builtWitness = null;
            builtPlan = null;
            retryDiagnostics = new List<InternalRetryDiagnostic>();
            failureCategory = "";
            LastBuildAbortReason = "";
            BoardArchetype reqArch = userRequestedArchetype ?? (settings != null ? settings.archetype : BoardArchetype.StandardArena);
            bool isCustomHigh = IsCustomHighTarget(settings);
            var activePlans = isCustomHigh ? precomputedActivePlans : null;
            if (isCustomHigh && (activePlans == null || activePlans.Count == 0))
            {
                long aaStart = System.Diagnostics.Stopwatch.GetTimestamp();
                activePlans = SelectAdaptiveActiveAreaCandidates(settings, shapePool);
                activeProfile?.Record(GenerationProfileStage.ActiveAreaSelection, aaStart, activePlans.Count > 0);
                if (activeProfile != null) activeProfile.activeAreaCacheMisses++;
            }

            int retries = settings != null && (settings.targetMinMoves >= 25 || settings.brutalFeel
                || settings.difficultyTier == DifficultyTier.Nightmare
                || settings.difficultyTier == DifficultyTier.Custom)
                ? 4
                : 2;

            var usedPlanIndices = isCustomHigh && activePlans != null && activePlans.Count > 0
                ? new HashSet<int>()
                : null;

            for (int retry = 0; retry < retries; retry++)
            {
                if (GenerationBudgetExpired(out string budgetReason))
                {
                    failureCategory = budgetReason;
                    return false;
                }

                GenerationSettings attemptSettings = CloneSettings(settings);
                ActiveAreaPlan? explicitPlan = null;
                if (isCustomHigh && activePlans != null && activePlans.Count > 0)
                {
                    int chosenIdx = -1;
                    if (retry < 2)
                    {
                        int baseIdx = Math.Abs(outerAttemptIndex * 2 + retry) % activePlans.Count;
                        for (int k = 0; k < activePlans.Count; k++)
                        {
                            int candIdx = (baseIdx + k) % activePlans.Count;
                            if (!usedPlanIndices.Contains(candIdx)) { chosenIdx = candIdx; break; }
                        }
                    }
                    else
                    {
                        // After earlier retries failed in this attempt, jump to a meaningfully roomier/less obstructed plan.
                        int bestIdx = -1;
                        int bestScore = int.MinValue;
                        for (int k = 0; k < activePlans.Count; k++)
                        {
                            if (usedPlanIndices.Contains(k)) continue;
                            var pl = activePlans[k];
                            int score = pl.activeWidth * pl.activeHeight * 10 - pl.targetObstacleCount * 8;
                            if (score > bestScore) { bestScore = score; bestIdx = k; }
                        }
                        chosenIdx = bestIdx;
                    }
                    if (chosenIdx < 0)
                        chosenIdx = Math.Abs(outerAttemptIndex * 3 + retry) % activePlans.Count;
                    usedPlanIndices.Add(chosenIdx);
                    var selected = activePlans[chosenIdx];
                    if (retry >= 3 && activePlans.Count > 0 && usedPlanIndices.Count >= activePlans.Count)
                    {
                        selected = new ActiveAreaPlan(
                            selected.activeWidth, selected.activeHeight, selected.totalWidth, selected.totalHeight,
                            Mathf.Max(0, selected.targetObstacleCount - 2), selected.pattern,
                            selected.expectedPieceCells, selected.expectedCombinedOccupancy);
                    }
                    explicitPlan = selected;
                    if (activeProfile != null) activeProfile.activeAreaCacheHits++;
                }
                else
                {
                    if (retry > 0 && attemptSettings.archetype == BoardArchetype.SwitchbackLabyrinth)
                        attemptSettings.archetype = retry % 2 == 0
                            ? BoardArchetype.CorridorMaze
                            : BoardArchetype.ChokepointChambers;
                    if (retry >= 2)
                        attemptSettings.obstacleCount = Mathf.Max(0, attemptSettings.obstacleCount - 2);
                }

                var retryDiag = new InternalRetryDiagnostic
                {
                    outerAttemptIndex = outerAttemptIndex,
                    internalRetryIndex = retry,
                    userRequestedArchetype = reqArch,
                    effectiveArchetype = attemptSettings.archetype,
                    pieceCount = attemptSettings.pieceCount,
                    shapePoolSize = shapePool != null ? shapePool.Count : 0,
                    globalTimeRemainingSeconds = GetRemainingBudgetSeconds()
                };

                // Fresh candidate-owned state before every inner retry (zero leak across retries).
                LastBuildAbortReason = "";
                level.pieces = new List<LegoPieceData>();
                ReverseWitness retryWitness = new ReverseWitness();
                string retryFailureCategory = "";
                long retryTimer = System.Diagnostics.Stopwatch.GetTimestamp();

                DependencyPlan retryPlan = null;
                bool built;
                if (isCustomHigh)
                {
                    built = TryBuildDependencyDrivenLevel(
                        level, attemptSettings, shapePool, rng,
                        out targetGateOrigins, out reverseSolutionTrace,
                        retryWitness, out retryPlan, retryDiag, out retryFailureCategory, scrambleStepsOverride,
                        outerAttemptIndex: outerAttemptIndex, internalRetryIndex: retry,
                        explicitActivePlan: explicitPlan, precomputedActivePlans: activePlans);
                }
                else
                {
                    built = TryBuildLevelWithReverseSolver(
                        level, attemptSettings, shapePool, rng,
                        out targetGateOrigins, out reverseSolutionTrace,
                        retryWitness, retryDiag, out retryFailureCategory, scrambleStepsOverride,
                        outerAttemptIndex: outerAttemptIndex, internalRetryIndex: retry,
                        explicitActivePlan: explicitPlan, precomputedActivePlans: activePlans);
                }

                double retryMs = (System.Diagnostics.Stopwatch.GetTimestamp() - retryTimer) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                retryDiag.globalTimeRemainingSeconds = GetRemainingBudgetSeconds();
                retryDiag.succeeded = built;
                retryDiagnostics.Add(retryDiag);
                LastInternalRetryDiagnostics.Add(retryDiag);
                activeProfile?.AddEvent(
                    $"retry {outerAttemptIndex}.{retry}: active={retryDiag.activeAreaWidth}x{retryDiag.activeAreaHeight} pat={retryDiag.compactPattern} " +
                    $"obs={retryDiag.actualObstacleCount} ok={built} fail={retryFailureCategory} ms={retryMs:0.0} remain={retryDiag.globalTimeRemainingSeconds:0.00}s");

                if (built)
                {
                    builtWitness = retryWitness;
                    builtPlan = retryPlan;
                    failureCategory = "";
                    return true;
                }

                // Clear/dispose abandoned witness so stale state never leaks into subsequent retries.
                retryWitness.Clear();
                failureCategory = retryFailureCategory;
                level.pieces = new List<LegoPieceData>();

                if (LastBuildAbortReason == "TimeBudgetExceeded" || LastBuildAbortReason == "Cancelled")
                    return false;
            }

            return false;
        }

        private static float GetRemainingBudgetSeconds()
        {
            if (activeSolveWatch == null || float.IsPositiveInfinity(activeSolveDeadline))
                return -1f;
            return Mathf.Max(0f, activeSolveDeadline - (float)activeSolveWatch.Elapsed.TotalSeconds);
        }

        internal static bool IsCustomHighTarget(GenerationSettings settings)
        {
            if (settings == null || settings.difficultyTier != DifficultyTier.Custom)
                return false;
            ComputeDifficultyCompensation(settings, out int targetMoves, out _, out _);
            return targetMoves >= 25;
        }

        internal static List<ActiveAreaPlan> SelectAdaptiveActiveAreaCandidates(
            GenerationSettings settings,
            List<LegoShapeDefinition> shapePool)
        {
            var result = new List<ActiveAreaPlan>();
            if (!IsCustomHighTarget(settings) || shapePool == null || shapePool.Count == 0)
                return result;

            int pieceCount = Mathf.Clamp(settings.pieceCount, 1, 16);
            float totalWeightedCells = 0f;
            float totalWeight = 0f;
            int maxDim = 1;
            int minEdgeLen = int.MaxValue;
            ExitDirection[] allSides = { ExitDirection.Down, ExitDirection.Up, ExitDirection.Left, ExitDirection.Right };

            for (int i = 0; i < shapePool.Count; i++)
            {
                var shape = shapePool[i];
                if (shape == null) continue;
                int cells = shape.localOccupiedCells != null ? Mathf.Max(1, shape.localOccupiedCells.Count) : 1;
                float weight = cells <= 1 ? 1f : (cells <= 2 ? 4f : 3f);
                totalWeightedCells += cells * weight;
                totalWeight += weight;

                int bx = Mathf.Max(1, shape.bounds.x);
                int by = Mathf.Max(1, shape.bounds.y);
                if (bx > maxDim) maxDim = bx;
                if (by > maxDim) maxDim = by;

                for (int r = 0; r < 4; r++)
                {
                    var offs = shape.GetRotatedOffsets(r);
                    if (offs == null || offs.Count == 0) continue;
                    for (int s = 0; s < allSides.Length; s++)
                    {
                        if (TryGetExitEdge(offs, allSides[s], out _, out int edgeLen, out _) && edgeLen > 0 && edgeLen < minEdgeLen)
                            minEdgeLen = edgeLen;
                    }
                }
            }

            if (totalWeight <= 0f) return result;
            if (minEdgeLen == int.MaxValue) minEdgeLen = 1;

            float avgCells = totalWeightedCells / totalWeight;
            float expectedPieceCells = pieceCount * avgCells;
            int minPlayableDim = Mathf.Max(4, maxDim + 2);
            int reqW = Mathf.Max(4, settings.gridWidth);
            int reqH = Mathf.Max(4, settings.gridHeight);
            int reqInnerW = Mathf.Max(4, reqW - 2);
            int reqInnerH = Mathf.Max(4, reqH - 2);

            var dims = new List<(int w, int h)>();
            void AddDim(int w, int h)
            {
                if (w < 4 || h < 4) return;
                for (int i = 0; i < dims.Count; i++)
                    if (dims[i].w == w && dims[i].h == h) return;
                dims.Add((w, h));
            }

            if (pieceCount <= 6)
            {
                AddDim(5, 6);
                AddDim(5, 7);
                AddDim(6, 6);
                AddDim(6, 7);
            }
            else if (pieceCount <= 8)
            {
                AddDim(6, 7);
                AddDim(6, 8);
                AddDim(7, 7);
                AddDim(7, 8);
            }
            else if (pieceCount <= 10)
            {
                AddDim(6, 7);
                AddDim(7, 7);
                AddDim(6, 8);
                AddDim(6, 9);
                AddDim(7, 8);
                AddDim(7, 9);
            }
            else
            {
                int idealArea = Mathf.CeilToInt(expectedPieceCells / 0.72f);
                int ah = Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(idealArea * 1.25f)), minPlayableDim, 14);
                int aw = Mathf.Clamp(Mathf.CeilToInt((float)idealArea / ah), minPlayableDim, 12);
                AddDim(aw, ah);
                AddDim(aw, Mathf.Min(14, ah + 1));
                AddDim(Mathf.Min(12, aw + 1), ah);
            }
            AddDim(reqInnerW, reqInnerH);

            CompactGeometryPattern[] patterns = !settings.allowFreeMove
                ? new[]
                {
                    CompactGeometryPattern.CrossRailPocketChamber,
                    CompactGeometryPattern.PinchedCentralCorridor,
                    CompactGeometryPattern.StaggeredChokepointBaffles,
                    CompactGeometryPattern.OffsetTwinPockets
                }
                : new[]
                {
                    CompactGeometryPattern.StaggeredChokepointBaffles,
                    CompactGeometryPattern.OffsetTwinPockets,
                    CompactGeometryPattern.PinchedCentralCorridor,
                    CompactGeometryPattern.CrossRailPocketChamber
                };

            int minSpareCells = Mathf.Max(6, pieceCount);
            // Phase 4 shared gates allow multiple compatible pieces to reuse perimeter gates across sides.
            int minPerimeterGates = Mathf.Min(pieceCount, 4) * minEdgeLen;
            bool anyFitsWithinRequested = false;
            for (int i = 0; i < dims.Count; i++)
            {
                int aw = dims[i].w;
                int ah = dims[i].h;
                int area = aw * ah;
                if (aw + 2 <= reqW && ah + 2 <= reqH
                    && aw >= minPlayableDim && ah >= minPlayableDim
                    && 2 * (aw + ah) >= minPerimeterGates
                    && area >= Mathf.CeilToInt(expectedPieceCells) + minSpareCells)
                {
                    anyFitsWithinRequested = true;
                    break;
                }
            }

            var inBand = new List<ActiveAreaPlan>();
            var fallbackPlans = new List<ActiveAreaPlan>();
            for (int i = 0; i < dims.Count; i++)
            {
                int aw = dims[i].w;
                int ah = dims[i].h;
                if (aw < minPlayableDim || ah < minPlayableDim) continue;
                if (anyFitsWithinRequested && (aw + 2 > reqW || ah + 2 > reqH)) continue;
                if (2 * (aw + ah) < minPerimeterGates) continue;

                int area = aw * ah;
                if (area < Mathf.CeilToInt(expectedPieceCells) + minSpareCells) continue;

                int obs = 0;
                if (settings.allowObstacles)
                {
                    int maxByDensity = Mathf.FloorToInt(area * 0.82f - expectedPieceCells);
                    int maxBySpare = area - Mathf.CeilToInt(expectedPieceCells) - minSpareCells;
                    int maxSafeObs = Mathf.Max(0, Mathf.Min(maxByDensity, maxBySpare));
                    int desiredObs = settings.obstacleCount > 0
                        ? settings.obstacleCount
                        : Mathf.Clamp(Mathf.RoundToInt(area * 0.10f), 2, 6);
                    obs = Mathf.Clamp(desiredObs, 0, maxSafeObs);
                }

                float combined = (expectedPieceCells + obs) / area;
                for (int p = 0; p < patterns.Length; p++)
                {
                    var plan = new ActiveAreaPlan(aw, ah, aw + 2, ah + 2, obs, patterns[p], expectedPieceCells, combined);
                    if (combined >= 0.65f && combined <= 0.82f)
                        inBand.Add(plan);
                    else
                        fallbackPlans.Add(plan);
                }
            }

            // Order preferred density band closest to 0.74, keeping pattern interleaving intact.
            inBand.Sort((a, b) =>
            {
                int da = Math.Abs(a.expectedCombinedOccupancy - 0.74f).CompareTo(Math.Abs(b.expectedCombinedOccupancy - 0.74f));
                if (da != 0) return da;
                int areaCmp = (a.activeWidth * a.activeHeight).CompareTo(b.activeWidth * b.activeHeight);
                if (areaCmp != 0) return areaCmp;
                return ((int)a.pattern).CompareTo((int)b.pattern);
            });
            fallbackPlans.Sort((a, b) =>
            {
                int areaCmp = (a.activeWidth * a.activeHeight).CompareTo(b.activeWidth * b.activeHeight);
                if (areaCmp != 0) return areaCmp;
                return ((int)a.pattern).CompareTo((int)b.pattern);
            });

            result.AddRange(inBand);
            result.AddRange(fallbackPlans);

            if (result.Count == 0)
            {
                int area = reqInnerW * reqInnerH;
                int obs = settings.allowObstacles
                    ? Mathf.Clamp(settings.obstacleCount, 0, Mathf.Max(0, area - Mathf.CeilToInt(expectedPieceCells) - 6))
                    : 0;
                float combined = area > 0 ? (expectedPieceCells + obs) / area : 0f;
                result.Add(new ActiveAreaPlan(
                    reqInnerW, reqInnerH, reqInnerW + 2, reqInnerH + 2,
                    obs, CompactGeometryPattern.CrossRailPocketChamber, expectedPieceCells, combined));
            }

            return result;
        }

        internal static bool ValidateCompactActiveAreaGeometry(
            LevelData level,
            int minWalkableCells,
            bool allowHorizontal,
            bool allowVertical,
            bool allowFree,
            int minShapeCells = 2)
        {
            if (level == null || level.gridWidth < 4 || level.gridHeight < 4)
                return false;

            int W = level.gridWidth;
            int H = level.gridHeight;
            int totalWalkable = 0;
            Vector2Int seed = new Vector2Int(-1, -1);

            for (int y = 1; y <= H - 2; y++)
            {
                for (int x = 1; x <= W - 2; x++)
                {
                    if (level.GetCell(x, y).cellType != CellType.Walkable) continue;
                    totalWalkable++;
                    if (seed.x < 0)
                        seed = new Vector2Int(x, y);

                    if (minShapeCells >= 2)
                    {
                        bool hasNeighbor =
                            (x > 1 && level.GetCell(x - 1, y).cellType == CellType.Walkable)
                            || (x < W - 2 && level.GetCell(x + 1, y).cellType == CellType.Walkable)
                            || (y > 1 && level.GetCell(x, y - 1).cellType == CellType.Walkable)
                            || (y < H - 2 && level.GetCell(x, y + 1).cellType == CellType.Walkable);
                        if (!hasNeighbor)
                            return false;
                    }
                }
            }

            if (totalWalkable < minWalkableCells || seed.x < 0)
                return false;

            // Single 4-connected playable region (no sealed pockets).
            var visited = new bool[W, H];
            var queue = new Queue<Vector2Int>(totalWalkable);
            visited[seed.x, seed.y] = true;
            queue.Enqueue(seed);
            int reached = 1;
            int[] dx = { 1, -1, 0, 0 };
            int[] dy = { 0, 0, 1, -1 };

            while (queue.Count > 0)
            {
                Vector2Int cur = queue.Dequeue();
                for (int d = 0; d < 4; d++)
                {
                    int nx = cur.x + dx[d];
                    int ny = cur.y + dy[d];
                    if (nx < 1 || nx > W - 2 || ny < 1 || ny > H - 2) continue;
                    if (visited[nx, ny]) continue;
                    if (level.GetCell(nx, ny).cellType != CellType.Walkable) continue;
                    visited[nx, ny] = true;
                    reached++;
                    queue.Enqueue(new Vector2Int(nx, ny));
                }
            }
            if (reached != totalWalkable)
                return false;

            if (allowHorizontal || allowFree)
            {
                int goodRows = 0;
                for (int y = 1; y <= H - 2; y++)
                {
                    int runLeft = 0;
                    for (int x = 1; x <= W - 2 && level.GetCell(x, y).cellType == CellType.Walkable; x++) runLeft++;
                    int runRight = 0;
                    for (int x = W - 2; x >= 1 && level.GetCell(x, y).cellType == CellType.Walkable; x--) runRight++;
                    if (runLeft >= 3 || runRight >= 3) goodRows++;
                }
                if (goodRows < 2)
                    return false;
            }

            if (allowVertical || allowFree)
            {
                int goodCols = 0;
                for (int x = 1; x <= W - 2; x++)
                {
                    int runBottom = 0;
                    for (int y = 1; y <= H - 2 && level.GetCell(x, y).cellType == CellType.Walkable; y++) runBottom++;
                    int runTop = 0;
                    for (int y = H - 2; y >= 1 && level.GetCell(x, y).cellType == CellType.Walkable; y--) runTop++;
                    if (runBottom >= 3 || runTop >= 3) goodCols++;
                }
                if (goodCols < 2)
                    return false;
            }

            return true;
        }

        internal static int ApplyCompactActiveAreaLayout(
            LevelData level,
            ActiveAreaPlan plan,
            GenerationSettings settings,
            System.Random rng)
        {
            if (level == null || settings == null || !settings.allowObstacles || plan.targetObstacleCount <= 0)
                return 0;

            int W = level.gridWidth;
            int H = level.gridHeight;
            int activeW = W - 2;
            int activeH = H - 2;
            if (activeW < 4 || activeH < 4)
                return 0;

            int midX = W / 2;
            int midY = H / 2;
            var candidates = new List<Vector2Int>(12);
            void AddCand(int x, int y)
            {
                if (x < 1 || x > W - 2 || y < 1 || y > H - 2) return;
                var pos = new Vector2Int(x, y);
                if (!candidates.Contains(pos))
                    candidates.Add(pos);
            }

            switch (plan.pattern)
            {
                case CompactGeometryPattern.CrossRailPocketChamber:
                    // Prioritize interior staggered chokepoints so perimeter shared-gate slots stay usable.
                    AddCand(2, midY);
                    AddCand(W - 3, Mathf.Clamp(midY - 1, 2, H - 3));
                    AddCand(midX, 2);
                    AddCand(Mathf.Clamp(midX - 1, 2, W - 3), H - 3);
                    AddCand(midX, midY);
                    AddCand(1, 1);
                    AddCand(W - 2, H - 2);
                    AddCand(W - 2, 1);
                    AddCand(1, H - 2);
                    break;

                case CompactGeometryPattern.PinchedCentralCorridor:
                    AddCand(midX, Mathf.Clamp(midY + 1, 2, H - 3));
                    AddCand(2, midY);
                    AddCand(W - 3, Mathf.Clamp(midY - 1, 2, H - 3));
                    AddCand(1, midY);
                    AddCand(W - 2, Mathf.Clamp(midY - 1, 2, H - 3));
                    AddCand(1, 1);
                    AddCand(W - 2, H - 2);
                    AddCand(W - 2, 1);
                    AddCand(1, H - 2);
                    break;

                case CompactGeometryPattern.StaggeredChokepointBaffles:
                {
                    int y1 = Mathf.Clamp(1 + activeH / 3, 2, H - 3);
                    int y2 = Mathf.Clamp(H - 2 - activeH / 3, 2, H - 3);
                    AddCand(2, y1);
                    if (activeW >= 6) AddCand(3, y1);
                    AddCand(W - 3, y2);
                    if (activeW >= 6) AddCand(W - 4, y2);
                    AddCand(1, 1);
                    AddCand(W - 2, H - 2);
                    AddCand(W - 2, 1);
                    AddCand(1, H - 2);
                    break;
                }

                case CompactGeometryPattern.OffsetTwinPockets:
                    AddCand(midX, midY);
                    if (activeH >= 8) AddCand(midX, Mathf.Clamp(midY - 1, 2, H - 3));
                    AddCand(1, H - 2);
                    AddCand(W - 2, 1);
                    AddCand(2, 2);
                    AddCand(W - 3, H - 3);
                    AddCand(1, 1);
                    AddCand(W - 2, H - 2);
                    break;
            }

            if (rng != null && candidates.Count > 2)
            {
                // Keep structural anchor order lightly varied without turning placement into pure noise.
                if (rng.Next(2) == 1)
                {
                    var tmp = candidates[0];
                    candidates[0] = candidates[1];
                    candidates[1] = tmp;
                }
            }

            int minWalkableNeeded = Mathf.CeilToInt(plan.expectedPieceCells) + Mathf.Max(6, settings.pieceCount);
            int minShapeCells = settings.useShape1x1 ? 1 : 2;
            int placed = 0;

            for (int i = 0; i < candidates.Count && placed < plan.targetObstacleCount; i++)
            {
                Vector2Int pos = candidates[i];
                CellData prev = level.GetCell(pos.x, pos.y);
                if (prev.cellType != CellType.Walkable) continue;

                level.SetCell(pos.x, pos.y, new CellData(pos, CellType.Obstacle));
                long valStart = System.Diagnostics.Stopwatch.GetTimestamp();
                bool geomOk = ValidateCompactActiveAreaGeometry(
                        level, minWalkableNeeded,
                        settings.allowHorizontalOnly, settings.allowVerticalOnly, settings.allowFreeMove,
                        minShapeCells);
                activeProfile?.Record(GenerationProfileStage.CompactGeometryValidation, valStart, geomOk);
                if (geomOk)
                {
                    placed++;
                }
                else
                {
                    level.SetCell(pos.x, pos.y, prev);
                }
            }

            return placed;
        }

        internal static BoardGeometryMetrics MeasureBoardGeometryMetrics(LevelData level)
        {
            var m = new BoardGeometryMetrics();
            if (level == null) return m;

            int W = level.gridWidth;
            int H = level.gridHeight;
            m.totalGridWidth = W;
            m.totalGridHeight = H;
            m.activeWidth = Mathf.Max(0, W - 2);
            m.activeHeight = Mathf.Max(0, H - 2);
            m.activeInteriorCells = m.activeWidth * m.activeHeight;
            m.pieceCount = level.pieces != null ? level.pieces.Count : 0;

            var occOwner = new int[W, H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    occOwner[x, y] = -1;

            int distinctPieceCells = 0;
            if (level.pieces != null)
            {
                for (int i = 0; i < level.pieces.Count; i++)
                {
                    var p = level.pieces[i];
                    if (p?.shape == null) continue;
                    var offs = p.GetOrientedOffsets();
                    for (int k = 0; k < offs.Count; k++)
                    {
                        Vector2Int c = p.originPosition + offs[k];
                        if (c.x >= 1 && c.x <= W - 2 && c.y >= 1 && c.y <= H - 2)
                        {
                            if (occOwner[c.x, c.y] < 0)
                            {
                                occOwner[c.x, c.y] = i;
                                distinctPieceCells++;
                            }
                        }
                    }
                }
            }

            int walkable = 0;
            int obstacles = 0;
            for (int y = 1; y <= H - 2; y++)
            {
                for (int x = 1; x <= W - 2; x++)
                {
                    CellType ct = level.GetCell(x, y).cellType;
                    if (ct == CellType.Walkable) walkable++;
                    else if (ct == CellType.Obstacle || ct == CellType.HalfObstacle || ct == CellType.QuarterObstacle) obstacles++;
                }
            }

            m.walkableInteriorCells = walkable;
            m.pieceCells = distinctPieceCells;
            m.obstacleCells = obstacles;
            m.emptyWalkableCells = Mathf.Max(0, walkable - distinctPieceCells);
            int denom = Mathf.Max(1, walkable + obstacles);
            m.pieceOccupancyPct = Mathf.RoundToInt(100f * distinctPieceCells / denom);
            m.obstacleOccupancyPct = Mathf.RoundToInt(100f * obstacles / denom);
            m.combinedOccupancyPct = Mathf.RoundToInt(100f * (distinctPieceCells + obstacles) / denom);
            m.emptyCellPct = walkable > 0 ? Mathf.RoundToInt(100f * m.emptyWalkableCells / walkable) : 0;
            m.nearGateCount = CountPiecesNearMatchingGate(level, 2);

            // Directed blocking graph over required non-barrier pieces.
            int n = m.pieceCount;
            if (n > 0 && level.pieces != null)
            {
                var adj = new HashSet<int>[n];
                for (int i = 0; i < n; i++) adj[i] = new HashSet<int>();
                ExitDirection[] sides = { ExitDirection.Down, ExitDirection.Up, ExitDirection.Left, ExitDirection.Right };

                for (int i = 0; i < n; i++)
                {
                    var p = level.pieces[i];
                    if (p == null || p.shape == null || p.isMovableBarrier || !p.isRequiredForWin) continue;
                    var offs = p.GetOrientedOffsets();
                    if (offs == null || offs.Count == 0) continue;

                    int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
                    for (int k = 0; k < offs.Count; k++)
                    {
                        Vector2Int c = p.originPosition + offs[k];
                        if (c.x < minX) minX = c.x;
                        if (c.x > maxX) maxX = c.x;
                        if (c.y < minY) minY = c.y;
                        if (c.y > maxY) maxY = c.y;
                    }

                    int alignedMatchingGates = 0;
                    int blockedAlignedGates = 0;

                    for (int s = 0; s < sides.Length; s++)
                    {
                        ExitDirection side = sides[s];
                        if (!CanExitInDirection(p.moveRestriction, side)) continue;
                        bool alongX = side == ExitDirection.Down || side == ExitDirection.Up;
                        int line = side == ExitDirection.Down ? 0 : side == ExitDirection.Up ? H - 1 : side == ExitDirection.Left ? 0 : W - 1;
                        int crossMin = alongX ? minX : minY;
                        int crossMax = alongX ? maxX : maxY;
                        int borderLen = alongX ? W : H;

                        // Check if any contiguous matching gate on this side covers [crossMin, crossMax].
                        bool hasAlignedGate = false;
                        int scan = 1;
                        while (scan < borderLen - 1)
                        {
                            int gx = alongX ? scan : line;
                            int gy = alongX ? line : scan;
                            CellData gc = level.GetCell(gx, gy);
                            if ((gc.cellType == CellType.ExitGate || gc.cellType == CellType.HalfExitGate)
                                && gc.exitDirection == side
                                && (gc.gateColorType == BlockColorType.Universal || gc.gateColorType == p.colorType))
                            {
                                int spanEnd = scan;
                                while (spanEnd + 1 < borderLen - 1 && IsMatchingPerimeterGateCell(level, alongX, line, spanEnd + 1, side, gc.gateColorType))
                                    spanEnd++;
                                if (crossMin >= scan && crossMax <= spanEnd)
                                {
                                    hasAlignedGate = true;
                                    break;
                                }
                                scan = spanEnd + 1;
                            }
                            else
                            {
                                scan++;
                            }
                        }
                        if (!hasAlignedGate) continue;
                        alignedMatchingGates++;

                        Vector2Int step = side switch
                        {
                            ExitDirection.Down => Vector2Int.down,
                            ExitDirection.Up => Vector2Int.up,
                            ExitDirection.Left => Vector2Int.left,
                            _ => Vector2Int.right
                        };

                        bool rayBlocked = false;
                        for (int k = 0; k < offs.Count; k++)
                        {
                            Vector2Int pos = p.originPosition + offs[k] + step;
                            while (pos.x >= 1 && pos.x <= W - 2 && pos.y >= 1 && pos.y <= H - 2)
                            {
                                int owner = occOwner[pos.x, pos.y];
                                if (owner == i) { pos += step; continue; }
                                if (owner >= 0)
                                {
                                    adj[i].Add(owner);
                                    rayBlocked = true;
                                    break;
                                }
                                if (level.GetCell(pos.x, pos.y).cellType != CellType.Walkable)
                                {
                                    rayBlocked = true;
                                    break;
                                }
                                pos += step;
                            }
                        }
                        if (rayBlocked) blockedAlignedGates++;
                    }

                    if (alignedMatchingGates > 0 && blockedAlignedGates == alignedMatchingGates)
                        m.piecesWithBlockedDirectExit++;
                }

                int edges = 0;
                for (int i = 0; i < n; i++) edges += adj[i].Count;
                m.blockingEdgeCount = edges;

                // 3-color DFS cycle detection.
                var color = new int[n];
                bool DfsHasCycle(int u)
                {
                    color[u] = 1;
                    foreach (int v in adj[u])
                    {
                        if (color[v] == 1) return true;
                        if (color[v] == 0 && DfsHasCycle(v)) return true;
                    }
                    color[u] = 2;
                    return false;
                }
                for (int i = 0; i < n; i++)
                {
                    if (color[i] == 0 && DfsHasCycle(i))
                    {
                        m.hasBlockingCycle = true;
                        break;
                    }
                }
            }

            return m;
        }

        private static int ScoreBlockingPlacement(LevelData level, LegoPieceData movingPiece, Vector2Int candidateOrigin)
        {
            if (level?.pieces == null || movingPiece?.shape == null) return 0;
            int score = DistanceToMatchingGate(level, movingPiece, candidateOrigin) >= 3 ? 3 : 0;

            int W = level.gridWidth;
            int H = level.gridHeight;
            var candCells = new HashSet<Vector2Int>();
            var selfOffs = movingPiece.GetOrientedOffsets();
            for (int k = 0; k < selfOffs.Count; k++)
                candCells.Add(candidateOrigin + selfOffs[k]);

            ExitDirection[] sides = { ExitDirection.Down, ExitDirection.Up, ExitDirection.Left, ExitDirection.Right };
            for (int i = 0; i < level.pieces.Count; i++)
            {
                var other = level.pieces[i];
                if (other == null || other == movingPiece || other.shape == null || other.isMovableBarrier) continue;
                var oOffs = other.GetOrientedOffsets();
                bool blocksOther = false;
                for (int s = 0; s < sides.Length && !blocksOther; s++)
                {
                    ExitDirection side = sides[s];
                    if (!CanExitInDirection(other.moveRestriction, side)) continue;
                    Vector2Int step = side switch
                    {
                        ExitDirection.Down => Vector2Int.down,
                        ExitDirection.Up => Vector2Int.up,
                        ExitDirection.Left => Vector2Int.left,
                        _ => Vector2Int.right
                    };
                    for (int k = 0; k < oOffs.Count && !blocksOther; k++)
                    {
                        Vector2Int pos = other.originPosition + oOffs[k] + step;
                        while (pos.x >= 1 && pos.x <= W - 2 && pos.y >= 1 && pos.y <= H - 2)
                        {
                            if (candCells.Contains(pos))
                            {
                                // Check matching gate further along the same ray.
                                Vector2Int borderPos = side switch
                                {
                                    ExitDirection.Down => new Vector2Int(pos.x, 0),
                                    ExitDirection.Up => new Vector2Int(pos.x, H - 1),
                                    ExitDirection.Left => new Vector2Int(0, pos.y),
                                    _ => new Vector2Int(W - 1, pos.y)
                                };
                                CellData gc = level.GetCell(borderPos.x, borderPos.y);
                                if ((gc.cellType == CellType.ExitGate || gc.cellType == CellType.HalfExitGate)
                                    && gc.exitDirection == side
                                    && (gc.gateColorType == BlockColorType.Universal || gc.gateColorType == other.colorType))
                                {
                                    score += 4;
                                    blocksOther = true;
                                }
                                break;
                            }
                            if (level.GetCell(pos.x, pos.y).cellType != CellType.Walkable) break;
                            pos += step;
                        }
                    }
                }
            }
            return score;
        }

        internal static bool BuildLevelWithReverseSolverForTests(
            LevelData level,
            GenerationSettings settings,
            List<LegoShapeDefinition> shapePool,
            System.Random rng,
            out ReverseWitness witness,
            out InternalRetryDiagnostic retryDiag,
            out string failureCategory,
            int outerAttemptIndex = 0,
            int internalRetryIndex = 0)
        {
            witness = new ReverseWitness();
            retryDiag = new InternalRetryDiagnostic
            {
                outerAttemptIndex = outerAttemptIndex,
                internalRetryIndex = internalRetryIndex,
                userRequestedArchetype = settings != null ? settings.archetype : BoardArchetype.StandardArena,
                effectiveArchetype = settings != null ? settings.archetype : BoardArchetype.StandardArena,
                pieceCount = settings != null ? settings.pieceCount : 0,
                shapePoolSize = shapePool != null ? shapePool.Count : 0
            };
            level.pieces = new List<LegoPieceData>();
            bool ok = TryBuildLevelWithReverseSolver(
                level, settings, shapePool, rng,
                out _, out _, witness, retryDiag, out failureCategory,
                scrambleStepsOverride: -1,
                outerAttemptIndex: outerAttemptIndex,
                internalRetryIndex: internalRetryIndex);
            retryDiag.succeeded = ok;
            return ok;
        }

        internal readonly struct BorderTouchFootprint : IEquatable<BorderTouchFootprint>
        {
            public readonly int pieceIndex;
            public readonly ExitDirection side;
            public readonly BlockColorType pieceColor;
            public readonly int crossMin;
            public readonly int crossMax;

            public BorderTouchFootprint(
                int pieceIndex,
                ExitDirection side,
                BlockColorType pieceColor,
                int crossMin,
                int crossMax)
            {
                this.pieceIndex = pieceIndex;
                this.side = side;
                this.pieceColor = pieceColor;
                this.crossMin = crossMin;
                this.crossMax = crossMax;
            }

            public bool Equals(BorderTouchFootprint other)
            {
                return pieceIndex == other.pieceIndex
                    && side == other.side
                    && pieceColor == other.pieceColor
                    && crossMin == other.crossMin
                    && crossMax == other.crossMax;
            }

            public override bool Equals(object obj)
            {
                return obj is BorderTouchFootprint other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = pieceIndex;
                    hash = (hash * 397) ^ (int)side;
                    hash = (hash * 397) ^ (int)pieceColor;
                    hash = (hash * 397) ^ crossMin;
                    hash = (hash * 397) ^ crossMax;
                    return hash;
                }
            }
        }

        private static Vector2Int GetBorderCellPos(ExitDirection side, int cross, int width, int height)
        {
            return side switch
            {
                ExitDirection.Down => new Vector2Int(cross, 0),
                ExitDirection.Up => new Vector2Int(cross, height - 1),
                ExitDirection.Left => new Vector2Int(0, cross),
                _ => new Vector2Int(width - 1, cross)
            };
        }

        private static bool IsMatchingPerimeterGateCell(
            LevelData level,
            bool alongX,
            int line,
            int cross,
            ExitDirection side,
            BlockColorType gateColor)
        {
            int x = alongX ? cross : line;
            int y = alongX ? line : cross;
            if (!level.IsInsideGrid(x, y)) return false;

            CellData cell = level.GetCell(x, y);
            return (cell.cellType == CellType.ExitGate || cell.cellType == CellType.HalfExitGate)
                && cell.exitDirection == side
                && cell.gateColorType == gateColor;
        }

        internal static void RecordPieceBorderFootprints(
            LevelData level,
            int pieceIndex,
            LegoPieceData piece,
            Vector2Int origin,
            List<BorderTouchFootprint> footprints,
            HashSet<BorderTouchFootprint> seen)
        {
            if (level == null || piece == null || piece.shape == null || piece.isMovableBarrier || footprints == null)
                return;
            if (!CanPerformAnyPlayerAction(piece.moveRestriction))
                return;

            var offsets = piece.GetOrientedOffsets();
            if (offsets == null || offsets.Count == 0)
                return;

            int minX = int.MaxValue;
            int maxX = int.MinValue;
            int minY = int.MaxValue;
            int maxY = int.MinValue;
            for (int k = 0; k < offsets.Count; k++)
            {
                Vector2Int c = origin + offsets[k];
                if (c.x < minX) minX = c.x;
                if (c.x > maxX) maxX = c.x;
                if (c.y < minY) minY = c.y;
                if (c.y > maxY) maxY = c.y;
            }

            if (minY == 1 && CanExitInDirection(piece.moveRestriction, ExitDirection.Down))
            {
                var fp = new BorderTouchFootprint(pieceIndex, ExitDirection.Down, piece.colorType, minX, maxX);
                if (seen == null || seen.Add(fp))
                    footprints.Add(fp);
            }
            if (maxY == level.gridHeight - 2 && CanExitInDirection(piece.moveRestriction, ExitDirection.Up))
            {
                var fp = new BorderTouchFootprint(pieceIndex, ExitDirection.Up, piece.colorType, minX, maxX);
                if (seen == null || seen.Add(fp))
                    footprints.Add(fp);
            }
            if (minX == 1 && CanExitInDirection(piece.moveRestriction, ExitDirection.Left))
            {
                var fp = new BorderTouchFootprint(pieceIndex, ExitDirection.Left, piece.colorType, minY, maxY);
                if (seen == null || seen.Add(fp))
                    footprints.Add(fp);
            }
            if (maxX == level.gridWidth - 2 && CanExitInDirection(piece.moveRestriction, ExitDirection.Right))
            {
                var fp = new BorderTouchFootprint(pieceIndex, ExitDirection.Right, piece.colorType, minY, maxY);
                if (seen == null || seen.Add(fp))
                    footprints.Add(fp);
            }
        }

        internal static void RecordSlideBorderFootprints(
            LevelData level,
            int pieceIndex,
            LegoPieceData piece,
            Vector2Int from,
            Vector2Int to,
            List<BorderTouchFootprint> footprints,
            HashSet<BorderTouchFootprint> seen,
            bool includeFrom)
        {
            if (from == to)
            {
                if (includeFrom)
                    RecordPieceBorderFootprints(level, pieceIndex, piece, from, footprints, seen);
                return;
            }

            Vector2Int delta = to - from;
            if (delta.x != 0 && delta.y != 0)
                return;

            int dist = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y));
            Vector2Int dir = new Vector2Int(Math.Sign(delta.x), Math.Sign(delta.y));
            int startStep = includeFrom ? 0 : 1;
            for (int step = startStep; step <= dist; step++)
                RecordPieceBorderFootprints(level, pieceIndex, piece, from + dir * step, footprints, seen);
        }

        internal static bool WouldFutureGateConflictWithFootprints(
            LevelData level,
            ExitDirection side,
            int gateStart,
            int gateLen,
            BlockColorType gateColor,
            List<BorderTouchFootprint> footprints)
        {
            if (level == null || footprints == null || footprints.Count == 0)
                return false;

            bool alongX = side == ExitDirection.Down || side == ExitDirection.Up;
            int line = side == ExitDirection.Down ? 0
                : side == ExitDirection.Up ? level.gridHeight - 1
                : side == ExitDirection.Left ? 0
                : level.gridWidth - 1;

            int mergedMin = gateStart;
            int mergedMax = gateStart + gateLen - 1;
            while (IsMatchingPerimeterGateCell(level, alongX, line, mergedMin - 1, side, gateColor)) mergedMin--;
            while (IsMatchingPerimeterGateCell(level, alongX, line, mergedMax + 1, side, gateColor)) mergedMax++;

            for (int i = 0; i < footprints.Count; i++)
            {
                var fp = footprints[i];
                if (fp.side != side) continue;
                if (gateColor != BlockColorType.Universal && fp.pieceColor != gateColor) continue;
                if (fp.crossMin >= mergedMin && fp.crossMax <= mergedMax)
                    return true;
            }
            return false;
        }

        internal static bool TryInsertPieceAtGateTransactional(
            LevelData level,
            int pieceIndex,
            LegoShapeDefinition shape,
            int rot,
            ExitDirection side,
            int gateStart,
            int gateLen,
            Vector2Int entranceOrigin,
            BlockColorType pieceColor,
            BlockColorType gateColor,
            MoveRestriction restriction,
            Dictionary<ExitDirection, HashSet<int>> borderUsed,
            List<LegoPieceData> pieceList,
            Vector2Int[] targetGateOrigins,
            List<GeneratorStepTrace> stepTrace,
            List<BorderTouchFootprint> borderFootprints,
            HashSet<BorderTouchFootprint> seenFootprints,
            out LegoPieceData placedPiece,
            out Vector2Int inwardOrigin,
            bool preferDeepInward = false)
        {
            return TryInsertPieceAtGateTransactionalInternal(
                level, pieceIndex, shape, rot, side, gateStart, gateLen, entranceOrigin,
                pieceColor, gateColor, restriction, borderUsed, pieceList, targetGateOrigins,
                stepTrace, borderFootprints, seenFootprints, out placedPiece, out inwardOrigin,
                preferDeepInward, scratch: null, precomputedOffsets: null);
        }

        private static bool TryInsertPieceAtGateTransactionalInternal(
            LevelData level,
            int pieceIndex,
            LegoShapeDefinition shape,
            int rot,
            ExitDirection side,
            int gateStart,
            int gateLen,
            Vector2Int entranceOrigin,
            BlockColorType pieceColor,
            BlockColorType gateColor,
            MoveRestriction restriction,
            Dictionary<ExitDirection, HashSet<int>> borderUsed,
            List<LegoPieceData> pieceList,
            Vector2Int[] targetGateOrigins,
            List<GeneratorStepTrace> stepTrace,
            List<BorderTouchFootprint> borderFootprints,
            HashSet<BorderTouchFootprint> seenFootprints,
            out LegoPieceData placedPiece,
            out Vector2Int inwardOrigin,
            bool preferDeepInward,
            ConstructionScratch scratch,
            List<Vector2Int> precomputedOffsets)
        {
            placedPiece = null;
            inwardOrigin = entranceOrigin;
            if (level == null || shape == null || borderUsed == null || pieceList == null || stepTrace == null)
                return false;
            bool fitsEntrance = scratch != null && precomputedOffsets != null
                ? CanFitAtFast(scratch, precomputedOffsets, entranceOrigin)
                : CanFitAt(level, shape, rot, entranceOrigin, pieceList);
            if (!fitsEntrance)
                return false;
            if (WouldFutureGateConflictWithFootprints(level, side, gateStart, gateLen, gateColor, borderFootprints))
                return false;

            int W = level.gridWidth;
            int H = level.gridHeight;
            var savedBorderCells = new CellData[gateLen];
            var addedBorderUsed = new bool[gateLen];
            int savedGatesCount = scratch != null ? scratch.gates.Count : 0;
            bool hasTargetSlot = targetGateOrigins != null && pieceIndex >= 0 && pieceIndex < targetGateOrigins.Length;
            Vector2Int savedTargetOrigin = hasTargetSlot ? targetGateOrigins[pieceIndex] : Vector2Int.zero;

            int alignment = side switch
            {
                ExitDirection.Down => 0,  // Top half (▀) -> offset +Z
                ExitDirection.Up => 1,    // Bottom half (▄) -> offset -Z
                ExitDirection.Right => 2, // Left half (▌) -> offset -X
                ExitDirection.Left => 3,  // Right half (▐) -> offset +X
                _ => 0
            };

            for (int k = 0; k < gateLen; k++)
            {
                int gx = gateStart + k;
                Vector2Int gatePos = GetBorderCellPos(side, gx, W, H);
                savedBorderCells[k] = level.GetCell(gatePos.x, gatePos.y);
                addedBorderUsed[k] = borderUsed[side].Add(gx);

                var gateCell = new CellData(gatePos, CellType.HalfExitGate)
                {
                    exitDirection = side,
                    gateColorType = gateColor,
                    gateAlignment = alignment
                };
                level.SetCell(gatePos.x, gatePos.y, gateCell);
                scratch?.AddGate(gatePos.x, gatePos.y, side, gateColor);
            }

            var newPiece = new LegoPieceData
            {
                pieceId = $"Piece_{pieceIndex + 1}",
                shape = shape,
                rotationSteps = rot,
                originPosition = entranceOrigin,
                colorType = pieceColor,
                moveRestriction = restriction,
                isRequiredForWin = true
            };
            int addedIdx = pieceList.Count;
            pieceList.Add(newPiece);
            level.pieces = pieceList;
            if (scratch != null)
            {
                var offs = precomputedOffsets ?? shape.GetRotatedOffsets(rot);
                scratch.SetPieceGeometry(addedIdx, offs);
                scratch.PlacePiece(addedIdx, entranceOrigin);
            }
            if (hasTargetSlot)
                targetGateOrigins[pieceIndex] = entranceOrigin;

            // Зсуваємо щойно додану деталь вглиб поля від воріт.
            // Один записаний слайд: зворотний шлях має зупинитися на першій клітинці авто-виходу.
            Vector2Int inwardDir = side switch
            {
                ExitDirection.Down => Vector2Int.up,
                ExitDirection.Up => Vector2Int.down,
                ExitDirection.Left => Vector2Int.right,
                _ => Vector2Int.left
            };

            int maxInward = Mathf.Max(W, H);
            if (preferDeepInward)
            {
                bool reachedSafe = false;
                Vector2Int lastSafe = entranceOrigin;
                Vector2Int probe = entranceOrigin;
                for (int d = 1; d <= maxInward; d++)
                {
                    Vector2Int testPos = probe + inwardDir;
                    bool fits = scratch != null
                        ? CanFitAtFast(scratch, scratch.pieceOffsets[addedIdx], testPos, addedIdx)
                        : CanFitAt(level, newPiece.shape, newPiece.rotationSteps, testPos, pieceList, newPiece);
                    if (!fits)
                        break;
                    Vector2Int prevPos = probe;
                    probe = testPos;
                    newPiece.originPosition = probe;
                    scratch?.MovePiece(addedIdx, prevPos, probe);
                    level.pieces = pieceList;
                    bool safeHere = scratch != null
                        ? !AnyRequiredPieceCanAutoExitFast(level, scratch)
                        : (!CanPieceExitAnywhereImmediate(level, newPiece) && CountImmediateExits(level) == 0);
                    if (safeHere)
                    {
                        reachedSafe = true;
                        lastSafe = probe;
                    }
                    else if (reachedSafe)
                    {
                        break;
                    }
                }
                Vector2Int finalPos = reachedSafe ? lastSafe : probe;
                scratch?.MovePiece(addedIdx, probe, finalPos);
                inwardOrigin = finalPos;
                newPiece.originPosition = inwardOrigin;
            }
            else
            {
                for (int d = 1; d <= maxInward; d++)
                {
                    Vector2Int testPos = inwardOrigin + inwardDir;
                    bool fits = scratch != null
                        ? CanFitAtFast(scratch, scratch.pieceOffsets[addedIdx], testPos, addedIdx)
                        : CanFitAt(level, newPiece.shape, newPiece.rotationSteps, testPos, pieceList, newPiece);
                    if (!fits)
                        break;
                    Vector2Int prevPos = inwardOrigin;
                    inwardOrigin = testPos;
                    newPiece.originPosition = inwardOrigin;
                    scratch?.MovePiece(addedIdx, prevPos, inwardOrigin);
                    level.pieces = pieceList;
                    if (!CanPieceExitAnywhereImmediate(level, newPiece))
                        break;
                }
            }

            level.pieces = pieceList;
            bool valid = inwardOrigin != entranceOrigin
                && (scratch != null
                    ? !AnyRequiredPieceCanAutoExitFast(level, scratch)
                    : (!CanPieceExitAnywhereImmediate(level, newPiece) && CountImmediateExits(level) == 0));
            if (!valid)
            {
                scratch?.RemovePiece(addedIdx, newPiece.originPosition);
                scratch?.RemoveGatesFrom(savedGatesCount, side, gateLen);
                pieceList.RemoveAt(pieceList.Count - 1);
                level.pieces = pieceList;
                if (hasTargetSlot)
                    targetGateOrigins[pieceIndex] = savedTargetOrigin;
                for (int k = 0; k < gateLen; k++)
                {
                    int gx = gateStart + k;
                    if (addedBorderUsed[k])
                        borderUsed[side].Remove(gx);
                    Vector2Int gatePos = GetBorderCellPos(side, gx, W, H);
                    level.SetCell(gatePos.x, gatePos.y, savedBorderCells[k]);
                }
                inwardOrigin = entranceOrigin;
                return false;
            }

            stepTrace.Add(new GeneratorStepTrace { pieceIdx = pieceIndex, fromPos = entranceOrigin, toPos = entranceOrigin, isEntrance = true });
            stepTrace.Add(new GeneratorStepTrace { pieceIdx = pieceIndex, fromPos = entranceOrigin, toPos = inwardOrigin, isEntrance = false });
            if (borderFootprints != null)
                RecordSlideBorderFootprints(level, pieceIndex, newPiece, entranceOrigin, inwardOrigin, borderFootprints, seenFootprints, includeFrom: false);
            placedPiece = newPiece;
            return true;
        }

        // ===== Phase 4: Shared Gates & Compatibility Validation =====

        internal static bool ValidateSharedGateCompatibility(
            LevelData level,
            LegoShapeDefinition shape,
            int rot,
            MoveRestriction restriction,
            BlockColorType pieceColor,
            ExitDirection side,
            int gateStart,
            int gateLen,
            SharedGateSlot existingGate,
            List<BorderTouchFootprint> footprints,
            out int mergedStart,
            out int mergedLen,
            out string reason)
        {
            mergedStart = gateStart;
            mergedLen = gateLen;
            reason = null;

            if (level == null || shape == null || gateLen <= 0)
            {
                reason = "missing level, shape, or invalid gate length";
                return false;
            }
            if (!CanExitInDirection(restriction, side))
            {
                reason = $"wrong exit direction ({restriction} cannot exit {side})";
                return false;
            }

            int W = level.gridWidth;
            int H = level.gridHeight;
            bool alongX = side == ExitDirection.Down || side == ExitDirection.Up;
            int borderLen = alongX ? W : H;
            int gateEnd = gateStart + gateLen - 1;
            if (gateStart < 1 || gateEnd > borderLen - 2)
            {
                reason = $"gate span [{gateStart},{gateEnd}] out of perimeter bounds [1,{borderLen - 2}]";
                return false;
            }

            var offsets = shape.GetRotatedOffsets(rot);
            if (!TryGetExitEdge(offsets, side, out _, out int edgeLen, out _) || edgeLen > gateLen)
            {
                reason = $"piece edgeLen {edgeLen} exceeds gateLen {gateLen} on {side}";
                return false;
            }

            BlockColorType effectiveGateColor = pieceColor;
            if (existingGate != null)
            {
                if (existingGate.side != side)
                {
                    reason = $"side mismatch (existing={existingGate.side}, requested={side})";
                    return false;
                }
                if (existingGate.gateColor != BlockColorType.Universal && existingGate.gateColor != pieceColor)
                {
                    reason = $"incompatible gate color (gate={existingGate.gateColor}, piece={pieceColor})";
                    return false;
                }
                effectiveGateColor = existingGate.gateColor;
                int exStart = existingGate.gateStart;
                int exEnd = existingGate.gateStart + existingGate.gateLen - 1;
                if (gateEnd < exStart - 1 || gateStart > exEnd + 1)
                {
                    reason = $"non-contiguous gate span [{gateStart},{gateEnd}] vs existing [{exStart},{exEnd}]";
                    return false;
                }
                mergedStart = Mathf.Min(exStart, gateStart);
                int mergedEnd = Mathf.Max(exEnd, gateEnd);
                mergedLen = mergedEnd - mergedStart + 1;
                if (mergedStart < 1 || mergedEnd > borderLen - 2)
                {
                    reason = $"merged gate span [{mergedStart},{mergedEnd}] out of bounds";
                    return false;
                }
            }

            int addedNewCells = 0;
            for (int gx = mergedStart; gx < mergedStart + mergedLen; gx++)
            {
                Vector2Int bp = GetBorderCellPos(side, gx, W, H);
                CellData cell = level.GetCell(bp.x, bp.y);
                bool isMatchingExisting = (cell.cellType == CellType.ExitGate || cell.cellType == CellType.HalfExitGate)
                    && cell.exitDirection == side
                    && cell.gateColorType == effectiveGateColor;
                if (existingGate != null && isMatchingExisting)
                    continue;
                if (cell.cellType == CellType.HalfObstacle)
                {
                    addedNewCells++;
                    continue;
                }
                if (isMatchingExisting && existingGate == null)
                {
                    reason = $"border cell ({bp.x},{bp.y}) already belongs to another gate slot";
                    return false;
                }
                reason = $"border cell ({bp.x},{bp.y}) is incompatible ({cell.cellType}, dir={cell.exitDirection}, color={cell.gateColorType})";
                return false;
            }

            if (addedNewCells > 0 && WouldFutureGateConflictWithFootprints(level, side, mergedStart, mergedLen, effectiveGateColor, footprints))
            {
                reason = "future gate conflicts with earlier border touch footprint";
                return false;
            }

            return true;
        }

        internal static bool TryInsertPieceAtSharedGateTransactional(
            LevelData level,
            int pieceIndex,
            LegoShapeDefinition shape,
            int rot,
            ExitDirection side,
            int gateStart,
            int gateLen,
            Vector2Int entranceOrigin,
            BlockColorType pieceColor,
            BlockColorType gateColor,
            MoveRestriction restriction,
            SharedGateSlot existingGate,
            SharedGatePlan sharedGatePlan,
            Dictionary<ExitDirection, HashSet<int>> borderUsed,
            List<LegoPieceData> pieceList,
            Vector2Int[] targetGateOrigins,
            List<GeneratorStepTrace> stepTrace,
            List<BorderTouchFootprint> borderFootprints,
            HashSet<BorderTouchFootprint> seenFootprints,
            out LegoPieceData placedPiece,
            out Vector2Int inwardOrigin,
            out SharedGateSlot usedSlot,
            out string failureReason,
            bool preferDeepInward = true)
        {
            return TryInsertPieceAtSharedGateTransactionalInternal(
                level, pieceIndex, shape, rot, side, gateStart, gateLen, entranceOrigin,
                pieceColor, gateColor, restriction, existingGate, sharedGatePlan,
                borderUsed, pieceList, targetGateOrigins, stepTrace, borderFootprints, seenFootprints,
                out placedPiece, out inwardOrigin, out usedSlot, out failureReason,
                preferDeepInward, scratch: null, precomputedOffsets: null);
        }

        private static bool TryInsertPieceAtSharedGateTransactionalInternal(
            LevelData level,
            int pieceIndex,
            LegoShapeDefinition shape,
            int rot,
            ExitDirection side,
            int gateStart,
            int gateLen,
            Vector2Int entranceOrigin,
            BlockColorType pieceColor,
            BlockColorType gateColor,
            MoveRestriction restriction,
            SharedGateSlot existingGate,
            SharedGatePlan sharedGatePlan,
            Dictionary<ExitDirection, HashSet<int>> borderUsed,
            List<LegoPieceData> pieceList,
            Vector2Int[] targetGateOrigins,
            List<GeneratorStepTrace> stepTrace,
            List<BorderTouchFootprint> borderFootprints,
            HashSet<BorderTouchFootprint> seenFootprints,
            out LegoPieceData placedPiece,
            out Vector2Int inwardOrigin,
            out SharedGateSlot usedSlot,
            out string failureReason,
            bool preferDeepInward = true,
            ConstructionScratch scratch = null,
            List<Vector2Int> precomputedOffsets = null)
        {
            long sgStart = System.Diagnostics.Stopwatch.GetTimestamp();
            placedPiece = null;
            inwardOrigin = entranceOrigin;
            usedSlot = null;
            failureReason = null;

            if (level == null || shape == null || borderUsed == null || pieceList == null || stepTrace == null)
            {
                failureReason = "missing arguments";
                activeProfile?.Record(GenerationProfileStage.SharedGateConstruction, sgStart, false);
                return false;
            }

            bool fitsEntrance = scratch != null && precomputedOffsets != null
                ? CanFitAtFast(scratch, precomputedOffsets, entranceOrigin)
                : CanFitAt(level, shape, rot, entranceOrigin, pieceList);
            if (!fitsEntrance)
            {
                failureReason = "entrance blocked";
                activeProfile?.Record(GenerationProfileStage.SharedGateConstruction, sgStart, false);
                return false;
            }

            BlockColorType effGateColor = existingGate != null ? existingGate.gateColor : gateColor;
            if (!ValidateSharedGateCompatibility(
                level, shape, rot, restriction, pieceColor, side, gateStart, gateLen,
                existingGate, borderFootprints, out int mergedStart, out int mergedLen, out failureReason))
            {
                if (sharedGatePlan != null) sharedGatePlan.rejectedSharedGateAttempts++;
                activeProfile?.Record(GenerationProfileStage.SharedGateConstruction, sgStart, false);
                return false;
            }

            // Validate explicit gateColor compatibility when creating a brand-new gate (e.g. Universal allowed only if requested).
            if (existingGate == null && effGateColor != BlockColorType.Universal && effGateColor != pieceColor)
            {
                failureReason = $"new gate color {effGateColor} incompatible with piece {pieceColor}";
                if (sharedGatePlan != null) sharedGatePlan.rejectedSharedGateAttempts++;
                activeProfile?.Record(GenerationProfileStage.SharedGateConstruction, sgStart, false);
                return false;
            }

            int W = level.gridWidth;
            int H = level.gridHeight;
            var wasExistingCell = new bool[mergedLen];
            var savedBorderCells = new CellData[mergedLen];
            var addedBorderUsed = new bool[mergedLen];
            int savedGatesCount = scratch != null ? scratch.gates.Count : 0;
            int addedGateCells = 0;

            bool hasTargetSlot = targetGateOrigins != null && pieceIndex >= 0 && pieceIndex < targetGateOrigins.Length;
            Vector2Int savedTargetOrigin = hasTargetSlot ? targetGateOrigins[pieceIndex] : Vector2Int.zero;

            int alignment = side switch
            {
                ExitDirection.Down => 0,
                ExitDirection.Up => 1,
                ExitDirection.Right => 2,
                ExitDirection.Left => 3,
                _ => 0
            };

            for (int k = 0; k < mergedLen; k++)
            {
                int gx = mergedStart + k;
                Vector2Int gatePos = GetBorderCellPos(side, gx, W, H);
                CellData prevCell = level.GetCell(gatePos.x, gatePos.y);
                bool alreadyMatching = existingGate != null
                    && (prevCell.cellType == CellType.ExitGate || prevCell.cellType == CellType.HalfExitGate)
                    && prevCell.exitDirection == side
                    && prevCell.gateColorType == effGateColor;
                wasExistingCell[k] = alreadyMatching;
                savedBorderCells[k] = prevCell;
                if (alreadyMatching)
                    continue;

                addedBorderUsed[k] = borderUsed[side].Add(gx);
                var gateCell = new CellData(gatePos, CellType.HalfExitGate)
                {
                    exitDirection = side,
                    gateColorType = effGateColor,
                    gateAlignment = alignment
                };
                level.SetCell(gatePos.x, gatePos.y, gateCell);
                scratch?.AddGate(gatePos.x, gatePos.y, side, effGateColor);
                addedGateCells++;
            }

            var newPiece = new LegoPieceData
            {
                pieceId = $"Piece_{pieceIndex + 1}",
                shape = shape,
                rotationSteps = rot,
                originPosition = entranceOrigin,
                colorType = pieceColor,
                moveRestriction = restriction,
                isRequiredForWin = true
            };
            int addedIdx = pieceList.Count;
            pieceList.Add(newPiece);
            level.pieces = pieceList;
            if (scratch != null)
            {
                var offs = precomputedOffsets ?? shape.GetRotatedOffsets(rot);
                scratch.SetPieceGeometry(addedIdx, offs);
                scratch.PlacePiece(addedIdx, entranceOrigin);
            }
            if (hasTargetSlot)
                targetGateOrigins[pieceIndex] = entranceOrigin;

            Vector2Int inwardDir = side switch
            {
                ExitDirection.Down => Vector2Int.up,
                ExitDirection.Up => Vector2Int.down,
                ExitDirection.Left => Vector2Int.right,
                _ => Vector2Int.left
            };

            int maxInward = Mathf.Max(W, H);
            if (preferDeepInward)
            {
                bool reachedSafe = false;
                Vector2Int lastSafe = entranceOrigin;
                Vector2Int probe = entranceOrigin;
                for (int d = 1; d <= maxInward; d++)
                {
                    Vector2Int testPos = probe + inwardDir;
                    bool fits = scratch != null
                        ? CanFitAtFast(scratch, scratch.pieceOffsets[addedIdx], testPos, addedIdx)
                        : CanFitAt(level, newPiece.shape, newPiece.rotationSteps, testPos, pieceList, newPiece);
                    if (!fits) break;
                    Vector2Int prevPos = probe;
                    probe = testPos;
                    newPiece.originPosition = probe;
                    scratch?.MovePiece(addedIdx, prevPos, probe);
                    level.pieces = pieceList;
                    bool safeHere = scratch != null
                        ? !AnyRequiredPieceCanAutoExitFast(level, scratch)
                        : (!CanPieceExitAnywhereImmediate(level, newPiece) && CountImmediateExits(level) == 0);
                    if (safeHere)
                    {
                        reachedSafe = true;
                        lastSafe = probe;
                    }
                    else if (reachedSafe)
                    {
                        break;
                    }
                }
                Vector2Int finalPos = reachedSafe ? lastSafe : probe;
                scratch?.MovePiece(addedIdx, probe, finalPos);
                inwardOrigin = finalPos;
                newPiece.originPosition = inwardOrigin;
            }
            else
            {
                for (int d = 1; d <= maxInward; d++)
                {
                    Vector2Int testPos = inwardOrigin + inwardDir;
                    bool fits = scratch != null
                        ? CanFitAtFast(scratch, scratch.pieceOffsets[addedIdx], testPos, addedIdx)
                        : CanFitAt(level, newPiece.shape, newPiece.rotationSteps, testPos, pieceList, newPiece);
                    if (!fits) break;
                    Vector2Int prevPos = inwardOrigin;
                    inwardOrigin = testPos;
                    newPiece.originPosition = inwardOrigin;
                    scratch?.MovePiece(addedIdx, prevPos, inwardOrigin);
                    level.pieces = pieceList;
                    if (!CanPieceExitAnywhereImmediate(level, newPiece))
                        break;
                }
            }

            level.pieces = pieceList;
            bool movedInward = inwardOrigin != entranceOrigin;
            bool valid = movedInward
                && (scratch != null
                    ? !AnyRequiredPieceCanAutoExitFast(level, scratch)
                    : (!CanPieceExitAnywhereImmediate(level, newPiece) && CountImmediateExits(level) == 0));
            if (!valid)
            {
                scratch?.RemovePiece(addedIdx, newPiece.originPosition);
                if (addedGateCells > 0)
                    scratch?.RemoveGatesFrom(savedGatesCount, side, addedGateCells);
                pieceList.RemoveAt(pieceList.Count - 1);
                level.pieces = pieceList;
                if (hasTargetSlot)
                    targetGateOrigins[pieceIndex] = savedTargetOrigin;
                for (int k = 0; k < mergedLen; k++)
                {
                    if (wasExistingCell[k]) continue;
                    int gx = mergedStart + k;
                    if (addedBorderUsed[k])
                        borderUsed[side].Remove(gx);
                    Vector2Int gatePos = GetBorderCellPos(side, gx, W, H);
                    level.SetCell(gatePos.x, gatePos.y, savedBorderCells[k]);
                }
                inwardOrigin = entranceOrigin;
                failureReason = !movedInward ? "no safe inward stop without auto-exit" : "auto-exit triggered";
                activeProfile?.Record(GenerationProfileStage.SharedGateConstruction, sgStart, false);
                return false;
            }

            // Commit SharedGateSlot only after full validation passes.
            if (existingGate != null)
            {
                existingGate.gateStart = mergedStart;
                existingGate.gateLen = mergedLen;
                if (!existingGate.assignedPieceIndices.Contains(pieceIndex))
                    existingGate.assignedPieceIndices.Add(pieceIndex);
                if (existingGate.assignedPieceIndices.Count >= 2)
                    existingGate.isSharedCorridor = true;
                usedSlot = existingGate;
            }
            else
            {
                int nextId = sharedGatePlan != null ? sharedGatePlan.gates.Count + 1 : 1;
                var slot = new SharedGateSlot
                {
                    gateId = nextId,
                    side = side,
                    gateStart = mergedStart,
                    gateLen = mergedLen,
                    gateColor = effGateColor,
                    isSharedCorridor = false
                };
                slot.assignedPieceIndices.Add(pieceIndex);
                sharedGatePlan?.gates.Add(slot);
                usedSlot = slot;
            }

            stepTrace.Add(new GeneratorStepTrace { pieceIdx = pieceIndex, fromPos = entranceOrigin, toPos = entranceOrigin, isEntrance = true });
            stepTrace.Add(new GeneratorStepTrace { pieceIdx = pieceIndex, fromPos = entranceOrigin, toPos = inwardOrigin, isEntrance = false });
            if (borderFootprints != null)
                RecordSlideBorderFootprints(level, pieceIndex, newPiece, entranceOrigin, inwardOrigin, borderFootprints, seenFootprints, includeFrom: false);
            placedPiece = newPiece;
            activeProfile?.Record(GenerationProfileStage.SharedGateConstruction, sgStart, true);
            return true;
        }

        // ===== Phase 4: Dependency-Driven Multi-Stage Construction =====

        private sealed class LockEvalScratch
        {
            public readonly bool[,] blocks;
            public readonly int[] outDeg;
            public readonly int[] bfsQueue;
            public readonly int[] visitedStamp;
            public int stamp;

            public LockEvalScratch(int maxPieces)
            {
                blocks = new bool[maxPieces, maxPieces];
                outDeg = new int[maxPieces];
                bfsQueue = new int[maxPieces];
                visitedStamp = new int[maxPieces];
            }

            public void ClearEdges(int n)
            {
                for (int i = 0; i < n; i++)
                {
                    outDeg[i] = 0;
                    for (int j = 0; j < n; j++) blocks[i, j] = false;
                }
            }

            public int NextStamp()
            {
                if (stamp == int.MaxValue)
                {
                    Array.Clear(visitedStamp, 0, visitedStamp.Length);
                    stamp = 1;
                }
                else stamp++;
                return stamp;
            }
        }

        private static bool PieceBlocksTargetRayFast(
            LevelData level,
            ConstructionScratch scratch,
            int targetIdx,
            int potentialBlockerIdx,
            out ExitDirection blockedSide)
        {
            blockedSide = ExitDirection.Down;
            var piece = level.pieces[targetIdx];
            if (piece == null || piece.isMovableBarrier || !piece.isRequiredForWin) return false;
            var offs = scratch.pieceOffsets[targetIdx];
            if (offs == null || offs.Count == 0) return false;
            Vector2Int orig = piece.originPosition;
            int W = scratch.W;
            int H = scratch.H;
            int minX = orig.x + scratch.localMinX[targetIdx];
            int maxX = orig.x + scratch.localMaxX[targetIdx];
            int minY = orig.y + scratch.localMinY[targetIdx];
            int maxY = orig.y + scratch.localMaxY[targetIdx];

            for (int g = 0; g < scratch.gates.Count; g++)
            {
                var gate = scratch.gates[g];
                if (gate.color != BlockColorType.Universal && gate.color != piece.colorType) continue;
                if (!CanExitInDirection(piece.moveRestriction, gate.side)) continue;
                // Check cross-span compatibility quickly.
                bool alongX = gate.side == ExitDirection.Down || gate.side == ExitDirection.Up;
                int cMin = alongX ? minX : minY;
                int cMax = alongX ? maxX : maxY;
                if (gate.side == ExitDirection.Down || gate.side == ExitDirection.Up)
                {
                    if (gate.x < cMin || gate.x > cMax) continue;
                }
                else
                {
                    if (gate.y < cMin || gate.y > cMax) continue;
                }

                Vector2Int step = gate.side switch
                {
                    ExitDirection.Down => Vector2Int.down,
                    ExitDirection.Up => Vector2Int.up,
                    ExitDirection.Left => Vector2Int.left,
                    _ => Vector2Int.right
                };
                for (int k = 0; k < offs.Count; k++)
                {
                    int px = orig.x + offs[k].x + step.x;
                    int py = orig.y + offs[k].y + step.y;
                    while (px >= 1 && px <= W - 2 && py >= 1 && py <= H - 2)
                    {
                        int owner = scratch.occGrid[px, py];
                        if (owner == targetIdx) { px += step.x; py += step.y; continue; }
                        if (owner == potentialBlockerIdx)
                        {
                            blockedSide = gate.side;
                            return true;
                        }
                        if (owner >= 0 || !scratch.isWalkable[px, py]) break;
                        px += step.x;
                        py += step.y;
                    }
                }
            }
            return false;
        }

        private static int EvaluateLockStateFast(
            LevelData level,
            ConstructionScratch scratch,
            LockEvalScratch eval,
            out int unblockedExits,
            out int cyclePieceCount,
            out int blockingEdges,
            out int retreatLockedBlockers,
            out int nearGate,
            out int sumDistFromGate)
        {
            int n = level.pieces.Count;
            int W = scratch.W;
            int H = scratch.H;
            eval.ClearEdges(n);

            unblockedExits = 0;
            blockingEdges = 0;
            nearGate = 0;
            sumDistFromGate = 0;

            ExitDirection[] sides = { ExitDirection.Down, ExitDirection.Up, ExitDirection.Left, ExitDirection.Right };
            for (int i = 0; i < n; i++)
            {
                var p = level.pieces[i];
                if (p == null || p.isMovableBarrier || !p.isRequiredForWin) continue;
                var offs = scratch.pieceOffsets[i];
                if (offs == null || offs.Count == 0) continue;

                Vector2Int orig = p.originPosition;
                int minX = orig.x + scratch.localMinX[i];
                int maxX = orig.x + scratch.localMaxX[i];
                int minY = orig.y + scratch.localMinY[i];
                int maxY = orig.y + scratch.localMaxY[i];

                // Fast min Manhattan distance to any matching gate.
                int bestDist = int.MaxValue;
                for (int g = 0; g < scratch.gates.Count; g++)
                {
                    var gate = scratch.gates[g];
                    if (gate.color != BlockColorType.Universal && gate.color != p.colorType) continue;
                    for (int k = 0; k < offs.Count; k++)
                    {
                        int d = Math.Abs(orig.x + offs[k].x - gate.x) + Math.Abs(orig.y + offs[k].y - gate.y);
                        if (d < bestDist) bestDist = d;
                    }
                }
                if (bestDist != int.MaxValue)
                {
                    sumDistFromGate += bestDist;
                    if (bestDist <= 2) nearGate++;
                }

                // Check each aligned gate side for blockers.
                int alignedSides = 0;
                int blockedSides = 0;
                for (int s = 0; s < 4; s++)
                {
                    ExitDirection side = sides[s];
                    if (!CanExitInDirection(p.moveRestriction, side)) continue;
                    bool alongX = side == ExitDirection.Down || side == ExitDirection.Up;
                    int cMin = alongX ? minX : minY;
                    int cMax = alongX ? maxX : maxY;
                    int line = side == ExitDirection.Down ? 0 : side == ExitDirection.Up ? H - 1 : side == ExitDirection.Left ? 0 : W - 1;
                    int borderLen = alongX ? W : H;

                    bool hasSpan = false;
                    int scan = 1;
                    while (scan < borderLen - 1)
                    {
                        int gx = alongX ? scan : line;
                        int gy = alongX ? line : scan;
                        CellData gc = level.GetCell(gx, gy);
                        if ((gc.cellType == CellType.ExitGate || gc.cellType == CellType.HalfExitGate)
                            && gc.exitDirection == side
                            && (gc.gateColorType == BlockColorType.Universal || gc.gateColorType == p.colorType))
                        {
                            int spanEnd = scan;
                            while (spanEnd + 1 < borderLen - 1 && IsMatchingPerimeterGateCell(level, alongX, line, spanEnd + 1, side, gc.gateColorType))
                                spanEnd++;
                            if (cMin >= scan && cMax <= spanEnd) { hasSpan = true; break; }
                            scan = spanEnd + 1;
                        }
                        else scan++;
                    }
                    if (!hasSpan) continue;
                    alignedSides++;

                    Vector2Int step = side switch
                    {
                        ExitDirection.Down => Vector2Int.down,
                        ExitDirection.Up => Vector2Int.up,
                        ExitDirection.Left => Vector2Int.left,
                        _ => Vector2Int.right
                    };
                    bool rayBlocked = false;
                    for (int k = 0; k < offs.Count; k++)
                    {
                        int px = orig.x + offs[k].x + step.x;
                        int py = orig.y + offs[k].y + step.y;
                        while (px >= 1 && px <= W - 2 && py >= 1 && py <= H - 2)
                        {
                            int owner = scratch.occGrid[px, py];
                            if (owner == i) { px += step.x; py += step.y; continue; }
                            if (owner >= 0)
                            {
                                if (!eval.blocks[i, owner])
                                {
                                    eval.blocks[i, owner] = true;
                                    eval.outDeg[i]++;
                                    blockingEdges++;
                                }
                                rayBlocked = true;
                                break;
                            }
                            if (!scratch.isWalkable[px, py])
                            {
                                rayBlocked = true;
                                break;
                            }
                            px += step.x;
                            py += step.y;
                        }
                    }
                    if (rayBlocked) blockedSides++;
                }

                if (alignedSides > 0 && blockedSides < alignedSides)
                    unblockedExits++;
            }

            // Exact cycle membership count (piece i lies on a directed cycle of length >= 2).
            cyclePieceCount = 0;
            int multiBlockers = 0;
            retreatLockedBlockers = 0;
            for (int i = 0; i < n; i++)
            {
                int st = eval.NextStamp();
                int head = 0, tail = 0;
                for (int v = 0; v < n; v++)
                {
                    if (eval.blocks[i, v])
                    {
                        eval.visitedStamp[v] = st;
                        eval.bfsQueue[tail++] = v;
                    }
                }
                bool inCycle = false;
                while (head < tail)
                {
                    int cur = eval.bfsQueue[head++];
                    if (cur == i) { inCycle = true; break; }
                    for (int nxt = 0; nxt < n; nxt++)
                    {
                        if (eval.blocks[cur, nxt] && eval.visitedStamp[nxt] != st)
                        {
                            eval.visitedStamp[nxt] = st;
                            eval.bfsQueue[tail++] = nxt;
                        }
                    }
                }
                if (inCycle) cyclePieceCount++;

                int blocksCount = 0;
                for (int target = 0; target < n; target++)
                    if (eval.blocks[target, i]) blocksCount++;
                if (blocksCount >= 2) multiBlockers++;

                // Check if blocker i cannot even step 1 cell along its axis (pinned / retreat-locked).
                if (blocksCount > 0)
                {
                    var p = level.pieces[i];
                    var offs = scratch.pieceOffsets[i];
                    if (p != null && offs != null)
                    {
                        int legalOneStep = 0;
                        Vector2Int[] dirs = { Vector2Int.left, Vector2Int.right, Vector2Int.down, Vector2Int.up };
                        for (int d = 0; d < 4; d++)
                        {
                            if (!CanMoveInDirection(p.moveRestriction, dirs[d])) continue;
                            if (CanFitAtFast(scratch, offs, p.originPosition + dirs[d], i))
                                legalOneStep++;
                        }
                        if (legalOneStep == 0) retreatLockedBlockers += 2;
                        else if (legalOneStep == 1) retreatLockedBlockers += 1;
                    }
                }
            }

            return (n - unblockedExits) * 45
                 + cyclePieceCount * 35
                 + multiBlockers * 12
                 + retreatLockedBlockers * 16
                 + blockingEdges * 8
                 - nearGate * 12
                 + sumDistFromGate * 2;
        }

        private static void RecordDependencySlide(
            DependencyPlan plan,
            int[] lastActionNodeId,
            int[] gateAccessNodeId,
            LevelData level,
            ConstructionScratch scratch,
            int pieceIdx,
            Vector2Int fromPos,
            Vector2Int toPos,
            DependencyStageKind kind,
            int sequence,
            List<int> newlyBlockedTargets)
        {
            if (plan == null || fromPos == toPos) return;
            var piece = level.pieces[pieceIdx];
            // Reverse construction performed fromPos -> toPos; forward player performs toPos -> fromPos.
            int nodeId = plan.AllocateNodeId();
            var node = new DependencyNode
            {
                nodeId = nodeId,
                pieceIndex = pieceIdx,
                pieceId = piece.pieceId ?? "",
                stageKind = kind,
                stageSequence = sequence,
                fromOrigin = toPos,
                toOrigin = fromPos,
                satisfied = true
            };
            plan.nodes.Add(node);

            if (lastActionNodeId[pieceIdx] > 0)
            {
                plan.constraints.Add(new DependencyConstraint
                {
                    prerequisiteNodeId = nodeId,
                    dependentNodeId = lastActionNodeId[pieceIdx],
                    reason = "multi_stage_sequence",
                    blockingPieceIndex = pieceIdx,
                    blockedPieceIndex = pieceIdx
                });
            }
            if (newlyBlockedTargets != null)
            {
                for (int t = 0; t < newlyBlockedTargets.Count; t++)
                {
                    int targetIdx = newlyBlockedTargets[t];
                    if (targetIdx == pieceIdx || gateAccessNodeId[targetIdx] <= 0) continue;
                    plan.constraints.Add(new DependencyConstraint
                    {
                        prerequisiteNodeId = nodeId,
                        dependentNodeId = gateAccessNodeId[targetIdx],
                        reason = "clear_exit_corridor",
                        blockingPieceIndex = pieceIdx,
                        blockedPieceIndex = targetIdx
                    });
                }
            }
            lastActionNodeId[pieceIdx] = nodeId;
        }

        private static int ApplyDependencyRelockMoves(
            LevelData level,
            List<LegoPieceData> pieceList,
            ConstructionScratch scratch,
            LockEvalScratch eval,
            DependencyPlan plan,
            int[] lastActionNodeId,
            int[] gateAccessNodeId,
            List<GeneratorStepTrace> stepTrace,
            List<BorderTouchFootprint> borderFootprints,
            HashSet<BorderTouchFootprint> seenFootprints,
            int focusPieceIdx,
            int maxMoves,
            System.Random rng,
            ref int seqCounter)
        {
            long dcStart = System.Diagnostics.Stopwatch.GetTimestamp();
            int n = pieceList.Count;
            if (n < 2)
            {
                activeProfile?.Record(GenerationProfileStage.DependencyConstruction, dcStart, true);
                return 0;
            }
            level.pieces = pieceList;
            if (AnyRequiredPieceCanAutoExitFast(level, scratch))
            {
                activeProfile?.Record(GenerationProfileStage.DependencyConstruction, dcStart, false);
                return 0;
            }

            int performed = 0;
            Vector2Int[] dirs = { Vector2Int.left, Vector2Int.right, Vector2Int.down, Vector2Int.up };
            var newlyBlocked = new List<int>(4);
            var blockedBefore = new bool[n];

            for (int iter = 0; iter < maxMoves; iter++)
            {
                if (GenerationBudgetExpired(out _)) break;
                int baseScore = EvaluateLockStateFast(level, scratch, eval, out int baseUnblocked, out int baseCycle, out _, out _, out _, out _);

                int bestPiece = -1;
                Vector2Int bestDest = Vector2Int.zero;
                int bestDelta = 0;
                int bestGainCycle = 0;
                int bestReduceUnblocked = 0;

                for (int b = 0; b < n; b++)
                {
                    if (b == focusPieceIdx && iter == 0 && n > 2) continue;
                    var bp = pieceList[b];
                    var offs = scratch.pieceOffsets[b];
                    if (bp == null || offs == null) continue;
                    Vector2Int orig = bp.originPosition;

                    for (int d = 0; d < 4; d++)
                    {
                        Vector2Int dir = dirs[d];
                        if (!CanMoveInDirection(bp.moveRestriction, dir)) continue;
                        int maxD = dir.x != 0 ? scratch.W - 3 : scratch.H - 3;
                        Vector2Int probe = orig;
                        for (int dist = 1; dist <= maxD; dist++)
                        {
                            Vector2Int cand = orig + dir * dist;
                            if (!CanFitAtFast(scratch, offs, cand, b)) break;
                            bp.originPosition = cand;
                            scratch.MovePiece(b, probe, cand);
                            probe = cand;
                            // Stop probing along this ray immediately if an intermediate step triggers auto-exit.
                            if (AnyRequiredPieceCanAutoExitFast(level, scratch))
                                break;
                            int sc = EvaluateLockStateFast(level, scratch, eval, out int u, out int cy, out _, out _, out _, out _);
                            int delta = sc - baseScore;
                            if (PieceBlocksTargetRayFast(level, scratch, focusPieceIdx, b, out _))
                                delta += 18;
                            if (delta > bestDelta || (delta == bestDelta && delta > 0 && rng.Next(3) == 0))
                            {
                                bestDelta = delta;
                                bestPiece = b;
                                bestDest = cand;
                                bestGainCycle = cy - baseCycle;
                                bestReduceUnblocked = baseUnblocked - u;
                            }
                        }
                        bp.originPosition = orig;
                        scratch.MovePiece(b, probe, orig);
                    }
                }

                if (bestPiece < 0 || bestDelta <= 0)
                    break;

                var chosen = pieceList[bestPiece];
                Vector2Int fromPos = chosen.originPosition;
                for (int t = 0; t < n; t++)
                    blockedBefore[t] = t != bestPiece && PieceBlocksTargetRayFast(level, scratch, t, bestPiece, out _);

                chosen.originPosition = bestDest;
                scratch.MovePiece(bestPiece, fromPos, bestDest);
                if (AnyRequiredPieceCanAutoExitFast(level, scratch))
                {
                    chosen.originPosition = fromPos;
                    scratch.MovePiece(bestPiece, bestDest, fromPos);
                    break;
                }

                newlyBlocked.Clear();
                for (int t = 0; t < n; t++)
                {
                    if (t == bestPiece || blockedBefore[t]) continue;
                    if (PieceBlocksTargetRayFast(level, scratch, t, bestPiece, out _))
                        newlyBlocked.Add(t);
                }

                stepTrace.Add(new GeneratorStepTrace { pieceIdx = bestPiece, fromPos = fromPos, toPos = bestDest, isEntrance = false });
                RecordSlideBorderFootprints(level, bestPiece, chosen, fromPos, bestDest, borderFootprints, seenFootprints, includeFrom: true);

                var stageKind = (bestReduceUnblocked > 0 || newlyBlocked.Count > 0)
                    ? DependencyStageKind.CorridorClearance
                    : (bestGainCycle > 0 ? DependencyStageKind.TemporaryParking : DependencyStageKind.Repositioning);
                RecordDependencySlide(plan, lastActionNodeId, gateAccessNodeId, level, scratch, bestPiece, fromPos, bestDest, stageKind, seqCounter++, newlyBlocked);
                performed++;
            }

            activeProfile?.Record(GenerationProfileStage.DependencyConstruction, dcStart, performed > 0 || n < 3);
            return performed;
        }

        private static bool ExecuteDependencyCycleLocking(
            LevelData level,
            ConstructionScratch scratch,
            LockEvalScratch eval,
            DependencyPlan plan,
            int[] lastActionNodeId,
            int[] gateAccessNodeId,
            List<GeneratorStepTrace> stepTrace,
            List<BorderTouchFootprint> borderFootprints,
            HashSet<BorderTouchFootprint> seenFootprints,
            int maxSteps,
            System.Random rng,
            ref int seqCounter)
        {
            long dcStart = System.Diagnostics.Stopwatch.GetTimestamp();
            int n = level.pieces.Count;
            if (n == 0)
            {
                activeProfile?.Record(GenerationProfileStage.DependencyConstruction, dcStart, false);
                return false;
            }
            if (AnyRequiredPieceCanAutoExitFast(level, scratch))
            {
                activeProfile?.Record(GenerationProfileStage.DependencyConstruction, dcStart, false);
                return false;
            }

            Vector2Int[] dirs = { Vector2Int.left, Vector2Int.right, Vector2Int.down, Vector2Int.up };
            var topCandidates = new List<(int pieceIdx, Vector2Int dest, int score)>(8);
            var newlyBlocked = new List<int>(4);
            var blockedBefore = new bool[n];
            int lastPiece = -1;
            Vector2Int lastFrom = Vector2Int.zero;
            int stagnantSteps = 0;

            for (int step = 0; step < maxSteps; step++)
            {
                if ((step & 3) == 0 && GenerationBudgetExpired(out _))
                {
                    activeProfile?.Record(GenerationProfileStage.DependencyConstruction, dcStart, false);
                    return false;
                }
                if (AnyRequiredPieceCanAutoExitFast(level, scratch))
                {
                    activeProfile?.Record(GenerationProfileStage.DependencyConstruction, dcStart, false);
                    return false;
                }

                int curScore = EvaluateLockStateFast(level, scratch, eval, out int curUnblocked, out int curCycle, out _, out _, out int curNear, out _);
                bool explorePhase = step < (maxSteps * 2) / 3;
                topCandidates.Clear();

                for (int pIdx = 0; pIdx < n; pIdx++)
                {
                    var p = level.pieces[pIdx];
                    var offs = scratch.pieceOffsets[pIdx];
                    if (p == null || offs == null) continue;
                    Vector2Int orig = p.originPosition;

                    for (int d = 0; d < 4; d++)
                    {
                        Vector2Int dir = dirs[d];
                        if (!CanMoveInDirection(p.moveRestriction, dir)) continue;
                        int maxD = dir.x != 0 ? scratch.W - 3 : scratch.H - 3;
                        Vector2Int probe = orig;
                        for (int dist = 1; dist <= maxD; dist++)
                        {
                            Vector2Int cand = orig + dir * dist;
                            if (!CanFitAtFast(scratch, offs, cand, pIdx)) break;
                            p.originPosition = cand;
                            scratch.MovePiece(pIdx, probe, cand);
                            probe = cand;
                            // Stop probing along this ray immediately if any intermediate step triggers auto-exit.
                            // Never use continue here: a piece cannot legally slide across an auto-exit cell.
                            if (AnyRequiredPieceCanAutoExitFast(level, scratch)) break;
                            if (pIdx == lastPiece && cand == lastFrom) continue;

                            int sc = EvaluateLockStateFast(level, scratch, eval, out _, out _, out _, out _, out _, out _);
                            int adjScore = sc + (explorePhase ? rng.Next(0, 14) : 0);
                            if (topCandidates.Count < 4 || adjScore > topCandidates[topCandidates.Count - 1].score)
                            {
                                int ins = topCandidates.Count;
                                for (int k = 0; k < topCandidates.Count; k++)
                                {
                                    if (adjScore > topCandidates[k].score) { ins = k; break; }
                                }
                                if (topCandidates.Count < 4)
                                    topCandidates.Insert(ins, (pIdx, cand, adjScore));
                                else
                                {
                                    topCandidates.Insert(ins, (pIdx, cand, adjScore));
                                    topCandidates.RemoveAt(4);
                                }
                            }
                        }
                        p.originPosition = orig;
                        scratch.MovePiece(pIdx, probe, orig);
                    }
                }

                if (topCandidates.Count == 0)
                    break;

                int pickIdx = explorePhase ? rng.Next(Mathf.Min(topCandidates.Count, 3)) : 0;
                var pick = topCandidates[pickIdx];
                if (!explorePhase && pick.score <= curScore)
                {
                    stagnantSteps++;
                    if (stagnantSteps >= 3 || (curUnblocked == 0 && curCycle >= 3 && curNear <= Mathf.Max(1, n / 5)))
                        break;
                    continue;
                }
                stagnantSteps = 0;

                var chosen = level.pieces[pick.pieceIdx];
                Vector2Int fromPos = chosen.originPosition;
                for (int t = 0; t < n; t++)
                    blockedBefore[t] = t != pick.pieceIdx && PieceBlocksTargetRayFast(level, scratch, t, pick.pieceIdx, out _);

                chosen.originPosition = pick.dest;
                scratch.MovePiece(pick.pieceIdx, fromPos, pick.dest);
                if (AnyRequiredPieceCanAutoExitFast(level, scratch))
                {
                    chosen.originPosition = fromPos;
                    scratch.MovePiece(pick.pieceIdx, pick.dest, fromPos);
                    break;
                }

                newlyBlocked.Clear();
                for (int t = 0; t < n; t++)
                {
                    if (t == pick.pieceIdx || blockedBefore[t]) continue;
                    if (PieceBlocksTargetRayFast(level, scratch, t, pick.pieceIdx, out _))
                        newlyBlocked.Add(t);
                }

                stepTrace.Add(new GeneratorStepTrace { pieceIdx = pick.pieceIdx, fromPos = fromPos, toPos = pick.dest, isEntrance = false });
                RecordSlideBorderFootprints(level, pick.pieceIdx, chosen, fromPos, pick.dest, borderFootprints, seenFootprints, includeFrom: true);

                var stageKind = newlyBlocked.Count > 0
                    ? DependencyStageKind.CorridorClearance
                    : (explorePhase ? DependencyStageKind.TemporaryParking : DependencyStageKind.Repositioning);
                RecordDependencySlide(plan, lastActionNodeId, gateAccessNodeId, level, scratch, pick.pieceIdx, fromPos, pick.dest, stageKind, seqCounter++, newlyBlocked);

                lastPiece = pick.pieceIdx;
                lastFrom = fromPos;
            }

            bool ok = !AnyRequiredPieceCanAutoExitFast(level, scratch);
            activeProfile?.Record(GenerationProfileStage.DependencyConstruction, dcStart, ok);
            return ok;
        }

        private static bool TryBuildDependencyDrivenLevel(
            LevelData level,
            GenerationSettings settings,
            List<LegoShapeDefinition> shapePool,
            System.Random rng,
            out Vector2Int[] targetGateOrigins,
            out List<string> reverseSolutionTrace,
            ReverseWitness witness,
            out DependencyPlan dependencyPlan,
            InternalRetryDiagnostic retryDiag,
            out string failureCategory,
            int scrambleStepsOverride = -1,
            int outerAttemptIndex = 0,
            int internalRetryIndex = 0,
            ActiveAreaPlan? explicitActivePlan = null,
            List<ActiveAreaPlan> precomputedActivePlans = null)
        {
            reverseSolutionTrace = new List<string>();
            dependencyPlan = new DependencyPlan { provenance = DependencyPlanProvenance.Construction };
            failureCategory = "";
            witness?.Clear();
            var stepTrace = new List<GeneratorStepTrace>();

            ActiveAreaPlan activePlan = default;
            int W = settings.gridWidth;
            int H = settings.gridHeight;
            if (explicitActivePlan.HasValue && explicitActivePlan.Value.activeWidth > 0)
            {
                activePlan = explicitActivePlan.Value;
                W = activePlan.totalWidth;
                H = activePlan.totalHeight;
            }
            else
            {
                List<ActiveAreaPlan> activePlans = precomputedActivePlans;
                if (activePlans == null || activePlans.Count == 0)
                {
                    long aaStart = System.Diagnostics.Stopwatch.GetTimestamp();
                    activePlans = SelectAdaptiveActiveAreaCandidates(settings, shapePool);
                    activeProfile?.Record(GenerationProfileStage.ActiveAreaSelection, aaStart, activePlans.Count > 0);
                    if (activeProfile != null) activeProfile.activeAreaCacheMisses++;
                }
                else if (activeProfile != null)
                {
                    activeProfile.activeAreaCacheHits++;
                }
                if (activePlans.Count > 0)
                {
                    int planIdx = Math.Abs(outerAttemptIndex * 3 + internalRetryIndex) % activePlans.Count;
                    activePlan = activePlans[planIdx];
                    W = activePlan.totalWidth;
                    H = activePlan.totalHeight;
                }
            }

            if (level.gridWidth != W || level.gridHeight != H)
            {
                level.gridWidth = W;
                level.gridHeight = H;
                level.EnsureGridCapacity();
            }
            if (retryDiag != null)
            {
                retryDiag.effectiveArchetype = settings.archetype;
                retryDiag.actualGridWidth = W;
                retryDiag.actualGridHeight = H;
                retryDiag.activeAreaWidth = activePlan.activeWidth > 0 ? activePlan.activeWidth : Mathf.Max(0, W - 2);
                retryDiag.activeAreaHeight = activePlan.activeHeight > 0 ? activePlan.activeHeight : Mathf.Max(0, H - 2);
                retryDiag.compactPattern = activePlan.pattern;
                retryDiag.shapePoolSize = shapePool != null ? shapePool.Count : 0;
            }

            int count = Mathf.Clamp(settings.pieceCount, 1, 16);
            targetGateOrigins = new Vector2Int[count];

            // Build inward perimeter.
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    Vector2Int pos = new Vector2Int(x, y);
                    if (x == 0 && y == 0) level.SetCell(x, y, new CellData(pos, CellType.QuarterObstacle) { exitDirection = ExitDirection.Up });
                    else if (x == W - 1 && y == 0) level.SetCell(x, y, new CellData(pos, CellType.QuarterObstacle) { exitDirection = ExitDirection.Left });
                    else if (x == 0 && y == H - 1) level.SetCell(x, y, new CellData(pos, CellType.QuarterObstacle) { exitDirection = ExitDirection.Right });
                    else if (x == W - 1 && y == H - 1) level.SetCell(x, y, new CellData(pos, CellType.QuarterObstacle) { exitDirection = ExitDirection.Down });
                    else if (y == 0) level.SetCell(x, y, new CellData(pos, CellType.HalfObstacle) { exitDirection = ExitDirection.Up });
                    else if (y == H - 1) level.SetCell(x, y, new CellData(pos, CellType.HalfObstacle) { exitDirection = ExitDirection.Down });
                    else if (x == 0) level.SetCell(x, y, new CellData(pos, CellType.HalfObstacle) { exitDirection = ExitDirection.Right });
                    else if (x == W - 1) level.SetCell(x, y, new CellData(pos, CellType.HalfObstacle) { exitDirection = ExitDirection.Left });
                    else level.SetCell(x, y, new CellData(pos, CellType.Walkable));
                }
            }

            long obsStart = System.Diagnostics.Stopwatch.GetTimestamp();
            if (activePlan.activeWidth > 0)
            {
                int obsPlaced = ApplyCompactActiveAreaLayout(level, activePlan, settings, rng);
                activeProfile?.Record(GenerationProfileStage.ObstaclePlacement, obsStart, obsPlaced >= 0);
            }
            else
            {
                activeProfile?.Record(GenerationProfileStage.ObstaclePlacement, obsStart, true);
            }
            if (retryDiag != null)
                retryDiag.actualObstacleCount = CountObstacles(level);

            // Prepare restrictions strictly respecting Custom settings.
            var restrictions = new List<MoveRestriction>(count);
            var sliderRestrictions = new List<MoveRestriction>(2);
            if (settings.allowHorizontalOnly) sliderRestrictions.Add(MoveRestriction.HorizontalOnly);
            if (settings.allowVerticalOnly) sliderRestrictions.Add(MoveRestriction.VerticalOnly);
            bool hasFree = settings.allowFreeMove;
            if (!hasFree && sliderRestrictions.Count == 0)
                sliderRestrictions.Add(MoveRestriction.Free);

            for (int i = 0; i < count; i++)
            {
                if (hasFree && sliderRestrictions.Count > 0)
                    restrictions.Add(rng.NextDouble() < 0.65 ? sliderRestrictions[rng.Next(sliderRestrictions.Count)] : MoveRestriction.Free);
                else if (sliderRestrictions.Count == 2)
                    restrictions.Add(((i + outerAttemptIndex + internalRetryIndex) % 2 == 0) ? MoveRestriction.HorizontalOnly : MoveRestriction.VerticalOnly);
                else if (sliderRestrictions.Count == 1)
                    restrictions.Add(sliderRestrictions[0]);
                else
                    restrictions.Add(MoveRestriction.Free);
            }

            List<BlockColorType> colors = (settings.allowedColors != null && settings.allowedColors.Count > 0)
                ? new List<BlockColorType>(settings.allowedColors)
                : new List<BlockColorType> { BlockColorType.Red, BlockColorType.Yellow, BlockColorType.Blue, BlockColorType.Green, BlockColorType.Purple, BlockColorType.Orange };

            // Canonical color per perimeter side enables compatible shared gates and prevents cross-wall nearGate inflation.
            int colorShift = (outerAttemptIndex * 3 + internalRetryIndex + rng.Next(colors.Count)) % colors.Count;
            var sideColors = new Dictionary<ExitDirection, BlockColorType>
            {
                { ExitDirection.Down, colors[colorShift % colors.Count] },
                { ExitDirection.Up, colors[(colorShift + 1) % colors.Count] },
                { ExitDirection.Left, colors[(colorShift + 2) % colors.Count] },
                { ExitDirection.Right, colors[(colorShift + 3) % colors.Count] }
            };

            var borderUsed = new Dictionary<ExitDirection, HashSet<int>>
            {
                { ExitDirection.Down, new HashSet<int>() },
                { ExitDirection.Up, new HashSet<int>() },
                { ExitDirection.Left, new HashSet<int>() },
                { ExitDirection.Right, new HashSet<int>() }
            };
            var pieceList = new List<LegoPieceData>(count);
            var borderFootprints = new List<BorderTouchFootprint>(64);
            var seenFootprints = new HashSet<BorderTouchFootprint>();
            var scratch = new ConstructionScratch(W, H, count);
            scratch.SyncWalkable(level);
            var lockEval = new LockEvalScratch(count);
            var gateAccessNodeId = new int[count];
            var lastActionNodeId = new int[count];
            int seqCounter = 0;

            ExitDirection[] allSides = { ExitDirection.Down, ExitDirection.Up, ExitDirection.Left, ExitDirection.Right };
            int shapeCount = shapePool != null ? shapePool.Count : 0;
            int totalVariants = shapeCount * 4;
            var variants = new PrecomputedShapeVariant[totalVariants];
            var shapeWeights = new int[shapeCount];
            int totalShapeWeight = 0;
            int minShapeCells = int.MaxValue;
            for (int si = 0; si < shapeCount; si++)
            {
                var sh = shapePool[si];
                int cells = sh != null && sh.localOccupiedCells != null ? Mathf.Max(1, sh.localOccupiedCells.Count) : 1;
                if (cells < minShapeCells) minShapeCells = cells;
                // Favor compact bars/2-cell blocks on tight grids so multi-stage blocking cycles fit naturally.
                int w = cells <= 1 ? 1 : (cells == 2 ? 7 : 2);
                shapeWeights[si] = w;
                totalShapeWeight += w;
                for (int r = 0; r < 4; r++)
                {
                    var offs = sh != null ? sh.GetRotatedOffsets(r) : new List<Vector2Int> { Vector2Int.zero };
                    var bnds = sh != null ? sh.GetRotatedBounds(r) : Vector2Int.one;
                    var v = new PrecomputedShapeVariant
                    {
                        shape = sh,
                        rot = r,
                        offsets = offs,
                        bounds = bnds,
                        cellCount = offs != null ? offs.Count : 1
                    };
                    v.hasDown = TryGetExitEdge(offs, ExitDirection.Down, out v.downCrossMin, out v.downEdgeLen, out v.downEdgeDepth);
                    v.hasUp = TryGetExitEdge(offs, ExitDirection.Up, out v.upCrossMin, out v.upEdgeLen, out v.upEdgeDepth);
                    v.hasLeft = TryGetExitEdge(offs, ExitDirection.Left, out v.leftCrossMin, out v.leftEdgeLen, out v.leftEdgeDepth);
                    v.hasRight = TryGetExitEdge(offs, ExitDirection.Right, out v.rightCrossMin, out v.rightEdgeLen, out v.rightEdgeDepth);
                    variants[si * 4 + r] = v;
                }
            }
            if (minShapeCells == int.MaxValue) minShapeCells = 1;

            var triedVariant = new bool[totalVariants];
            var candidateSides = new List<ExitDirection>(4);
            var sideCounts = new int[4];
            var gateAttempts = new List<(SharedGateSlot slot, int gateStart)>(16);

            for (int i = 0; i < count; i++)
            {
                if (GenerationBudgetExpired(out string abort))
                {
                    failureCategory = abort;
                    return false;
                }
                if (scratch.freeWalkableCells < (count - i) * minShapeCells)
                {
                    if (retryDiag != null)
                    {
                        retryDiag.placementSucceeded = false;
                        retryDiag.placementFailureReason = $"insufficient_walkable_space_for_piece_{i + 1}_of_{count}";
                        retryDiag.selectedShapeIds.AddRange(GetSelectedShapeIds(level));
                    }
                    failureCategory = "PlacementFailure";
                    return false;
                }

                MoveRestriction restriction = restrictions[i];
                bool placed = false;
                Array.Clear(triedVariant, 0, totalVariants);
                int untriedVariants = totalVariants;

                while (untriedVariants > 0 && !placed)
                {
                    if ((untriedVariants & 7) == 0 && GenerationBudgetExpired(out string abortLoop))
                    {
                        failureCategory = abortLoop;
                        return false;
                    }

                    int pickedShapeIdx = 0;
                    if (shapeCount > 1 && totalShapeWeight > 0)
                    {
                        int roll = rng.Next(totalShapeWeight);
                        int acc = 0;
                        for (int si = 0; si < shapeCount; si++)
                        {
                            acc += shapeWeights[si];
                            if (roll < acc) { pickedShapeIdx = si; break; }
                        }
                    }
                    // Prefer axis-aligned bars on H/V sliders so narrow lanes interlock instead of jamming.
                    int rotPick = rng.Next(4);
                    if (restriction == MoveRestriction.HorizontalOnly && rng.Next(4) < 3)
                    {
                        var v0 = variants[pickedShapeIdx * 4];
                        if (v0.cellCount == 2 && v0.bounds.x < v0.bounds.y) rotPick = rng.Next(2) == 0 ? 1 : 3;
                    }
                    else if (restriction == MoveRestriction.VerticalOnly && rng.Next(4) < 3)
                    {
                        var v0 = variants[pickedShapeIdx * 4];
                        if (v0.cellCount == 2 && v0.bounds.y < v0.bounds.x) rotPick = rng.Next(2) == 0 ? 1 : 3;
                    }
                    int variantIdx = pickedShapeIdx * 4 + rotPick;
                    if (triedVariant[variantIdx])
                    {
                        int found = -1;
                        for (int scan = 1; scan < totalVariants; scan++)
                        {
                            int cand = (variantIdx + scan) % totalVariants;
                            if (!triedVariant[cand]) { found = cand; break; }
                        }
                        if (found < 0) break;
                        variantIdx = found;
                    }
                    triedVariant[variantIdx] = true;
                    untriedVariants--;

                    var variant = variants[variantIdx];
                    candidateSides.Clear();
                    for (int sIdx = 0; sIdx < allSides.Length; sIdx++)
                        if (CanExitInDirection(restriction, allSides[sIdx]))
                            candidateSides.Add(allSides[sIdx]);
                    if (candidateSides.Count == 0) continue;

                    ShuffleList(candidateSides, rng);
                    candidateSides.Sort((a, b) => sideCounts[(int)a].CompareTo(sideCounts[(int)b]));

                    foreach (var side in candidateSides)
                    {
                        if (!variant.TryGetEdge(side, out int crossMin, out int edgeLen, out int edgeDepth))
                            continue;
                        bool isHorizontalGate = side == ExitDirection.Down || side == ExitDirection.Up;
                        int borderLength = isHorizontalGate ? W : H;
                        int maxStart = (borderLength - 1) - edgeLen;
                        if (maxStart < 1) continue;

                        BlockColorType pieceColor = sideColors[side];
                        BlockColorType gateColor = (settings.allowUniversalGates && rng.NextDouble() < 0.12)
                            ? BlockColorType.Universal
                            : pieceColor;

                        gateAttempts.Clear();
                        // 1) Shared-gate-first: reuse or safely widen existing compatible slots on this side.
                        for (int gs = 0; gs < dependencyPlan.sharedGatePlan.gates.Count; gs++)
                        {
                            var slot = dependencyPlan.sharedGatePlan.gates[gs];
                            if (slot == null || slot.side != side) continue;
                            if (slot.gateColor != BlockColorType.Universal && slot.gateColor != pieceColor) continue;
                            int sMin = Mathf.Max(1, slot.gateStart - 1);
                            int sMax = Mathf.Min(maxStart, slot.gateStart + slot.gateLen);
                            for (int g = sMin; g <= sMax; g++)
                                gateAttempts.Add((slot, g));
                        }

                        // 2) Fallback: open a new gate slot on this side (prefer interior cells over corners).
                        var freshStarts = new List<int>(maxStart);
                        for (int g = 1; g <= maxStart; g++)
                        {
                            bool overlaps = false;
                            for (int gx = g; gx < g + edgeLen; gx++)
                            {
                                Vector2Int bp = GetBorderCellPos(side, gx, W, H);
                                CellType bt = level.GetCell(bp.x, bp.y).cellType;
                                if (bt != CellType.HalfObstacle) { overlaps = true; break; }
                            }
                            if (!overlaps) freshStarts.Add(g);
                        }
                        ShuffleList(freshStarts, rng);
                        for (int fi = 0; fi < freshStarts.Count; fi++)
                            gateAttempts.Add((null, freshStarts[fi]));

                        for (int ai = 0; ai < gateAttempts.Count; ai++)
                        {
                            var att = gateAttempts[ai];
                            int g = att.gateStart;

                            // Quick runway check before invoking full transactional shared-gate insertion.
                            int inwardDepth = isHorizontalGate ? variant.bounds.y : variant.bounds.x;
                            bool runwayBlocked = false;
                            for (int gx = g; gx < g + edgeLen && !runwayBlocked; gx++)
                            {
                                for (int step = 1; step <= inwardDepth && !runwayBlocked; step++)
                                {
                                    int cx = side == ExitDirection.Left ? step : (side == ExitDirection.Right ? W - 1 - step : gx);
                                    int cy = side == ExitDirection.Down ? step : (side == ExitDirection.Up ? H - 1 - step : gx);
                                    if (cx >= 0 && cx < W && cy >= 0 && cy < H && !scratch.isWalkable[cx, cy])
                                        runwayBlocked = true;
                                }
                            }
                            if (runwayBlocked) continue;

                            Vector2Int entranceOrigin = side switch
                            {
                                ExitDirection.Down => new Vector2Int(g - crossMin, 1 - edgeDepth),
                                ExitDirection.Up => new Vector2Int(g - crossMin, (H - 2) - edgeDepth),
                                ExitDirection.Left => new Vector2Int(1 - edgeDepth, g - crossMin),
                                _ => new Vector2Int((W - 2) - edgeDepth, g - crossMin)
                            };
                            if (!CanFitAtFast(scratch, variant.offsets, entranceOrigin))
                                continue;

                            bool inserted = TryInsertPieceAtSharedGateTransactionalInternal(
                                level, i, variant.shape, variant.rot, side, g, edgeLen, entranceOrigin,
                                pieceColor, att.slot != null ? att.slot.gateColor : gateColor, restriction,
                                att.slot, dependencyPlan.sharedGatePlan, borderUsed, pieceList, targetGateOrigins,
                                stepTrace, borderFootprints, seenFootprints,
                                out LegoPieceData placedPiece, out Vector2Int inwardOrigin, out SharedGateSlot usedSlot,
                                out _, preferDeepInward: true, scratch: scratch, precomputedOffsets: variant.offsets);
                            if (!inserted) continue;

                            sideCounts[(int)side]++;
                            long planStart = System.Diagnostics.Stopwatch.GetTimestamp();
                            int accessId = dependencyPlan.AllocateNodeId();
                            int exitId = dependencyPlan.AllocateNodeId();
                            dependencyPlan.nodes.Add(new DependencyNode
                            {
                                nodeId = accessId,
                                pieceIndex = i,
                                pieceId = placedPiece.pieceId,
                                stageKind = DependencyStageKind.GateAccess,
                                stageSequence = seqCounter++,
                                fromOrigin = inwardOrigin,
                                toOrigin = entranceOrigin,
                                targetGateId = usedSlot != null ? usedSlot.gateId : -1,
                                corridorSide = side,
                                corridorCrossCoord = g,
                                satisfied = true
                            });
                            dependencyPlan.nodes.Add(new DependencyNode
                            {
                                nodeId = exitId,
                                pieceIndex = i,
                                pieceId = placedPiece.pieceId,
                                stageKind = DependencyStageKind.FinalExit,
                                stageSequence = seqCounter++,
                                fromOrigin = entranceOrigin,
                                toOrigin = entranceOrigin,
                                targetGateId = usedSlot != null ? usedSlot.gateId : -1,
                                corridorSide = side,
                                corridorCrossCoord = g,
                                satisfied = true
                            });
                            dependencyPlan.constraints.Add(new DependencyConstraint
                            {
                                prerequisiteNodeId = accessId,
                                dependentNodeId = exitId,
                                reason = "exit_through_assigned_gate",
                                corridorSide = side,
                                blockingPieceIndex = i,
                                blockedPieceIndex = i
                            });
                            gateAccessNodeId[i] = accessId;
                            lastActionNodeId[i] = accessId;
                            activeProfile?.Record(GenerationProfileStage.DependencyPlanGeneration, planStart, true);

                            // Immediately relock newly inserted piece using perpendicular existing pieces.
                            if (i >= 1)
                            {
                                ApplyDependencyRelockMoves(
                                    level, pieceList, scratch, lockEval, dependencyPlan,
                                    lastActionNodeId, gateAccessNodeId, stepTrace,
                                    borderFootprints, seenFootprints, i, maxMoves: 3, rng, ref seqCounter);
                            }

                            // Light room-opening mini-scramble only while more pieces remain to be inserted.
                            if (i < count - 1)
                            {
                                int traceBeforeMini = stepTrace.Count;
                                long miniStart = System.Diagnostics.Stopwatch.GetTimestamp();
                                ExecuteMiniScramble(level, pieceList, 10, rng, stepTrace, preferDeepBlocking: true, scratch: scratch);
                                activeProfile?.Record(GenerationProfileStage.ReverseScrambling, miniStart, true);
                                for (int t = traceBeforeMini; t < stepTrace.Count; t++)
                                {
                                    var st = stepTrace[t];
                                    if (!st.isEntrance && st.pieceIdx >= 0 && st.pieceIdx < pieceList.Count)
                                    {
                                        RecordSlideBorderFootprints(level, st.pieceIdx, pieceList[st.pieceIdx], st.fromPos, st.toPos, borderFootprints, seenFootprints, includeFrom: true);
                                        RecordDependencySlide(dependencyPlan, lastActionNodeId, gateAccessNodeId, level, scratch, st.pieceIdx, st.fromPos, st.toPos, DependencyStageKind.Repositioning, seqCounter++, null);
                                    }
                                }
                            }

                            if (AnyRequiredPieceCanAutoExitFast(level, scratch))
                            {
                                failureCategory = "MiniScrambleImmediateExit";
                                if (retryDiag != null)
                                    retryDiag.miniScrambleResult = "immediate_exit";
                                return false;
                            }
                            if (retryDiag != null)
                                retryDiag.miniScrambleResult = $"ok(lastPiece={i + 1},sharedGates={dependencyPlan.sharedGatePlan.SharedGateCount})";

                            placed = true;
                            break;
                        }
                        if (placed) break;
                    }
                }

                if (!placed)
                {
                    if (retryDiag != null)
                    {
                        retryDiag.placementSucceeded = false;
                        retryDiag.placementFailureReason = $"could_not_place_piece_{i + 1}_of_{count}";
                        retryDiag.selectedShapeIds.AddRange(GetSelectedShapeIds(level));
                    }
                    failureCategory = "PlacementFailure";
                    if (activeProfile != null) activeProfile.dependencyMetrics.dependencyConstructionFailures++;
                    return false;
                }
            }

            level.pieces = pieceList;
            if (retryDiag != null)
            {
                retryDiag.placementSucceeded = true;
                retryDiag.selectedShapeIds.AddRange(GetSelectedShapeIds(level));
                retryDiag.pieceCount = pieceList.Count;
            }

            // Guided multi-stage dependency cycle-locking instead of blind random deep scramble.
            int traceBeforeDeep = stepTrace.Count;
            int lockSteps = scrambleStepsOverride > 0 ? Mathf.Clamp(scrambleStepsOverride / 2, 28, 52) : 45;
            bool lockOk = ExecuteDependencyCycleLocking(
                level, scratch, lockEval, dependencyPlan, lastActionNodeId, gateAccessNodeId,
                stepTrace, borderFootprints, seenFootprints, lockSteps, rng, ref seqCounter);
            int deepOps = stepTrace.Count - traceBeforeDeep;
            if (!lockOk)
            {
                string abort = !string.IsNullOrEmpty(LastBuildAbortReason) ? LastBuildAbortReason : "dependency_lock_failed";
                if (retryDiag != null)
                    retryDiag.deepScrambleResult = $"failed:{abort}(ops={deepOps})";
                failureCategory = (abort == "TimeBudgetExceeded" || abort == "Cancelled") ? abort : "DeepScrambleFailure";
                if (activeProfile != null) activeProfile.dependencyMetrics.dependencyConstructionFailures++;
                return false;
            }
            if (retryDiag != null)
                retryDiag.deepScrambleResult = $"ok(lockOps={deepOps})";

            // Mark shared corridors where another piece crosses a gate runway.
            for (int gs = 0; gs < dependencyPlan.sharedGatePlan.gates.Count; gs++)
            {
                var slot = dependencyPlan.sharedGatePlan.gates[gs];
                if (slot != null && slot.assignedPieceIndices.Count >= 2)
                    slot.isSharedCorridor = true;
            }

            long valPlanStart = System.Diagnostics.Stopwatch.GetTimestamp();
            bool planValid = dependencyPlan.Validate(level, out string planErr);
            activeProfile?.Record(GenerationProfileStage.DependencyPlanGeneration, valPlanStart, planValid);
            if (!planValid)
            {
                if (activeProfile != null) activeProfile.dependencyMetrics.rejectedDependencyPlans++;
                if (retryDiag != null)
                    retryDiag.reverseWitnessResult = $"plan_invalid:{planErr}";
                failureCategory = "DependencyPlanInvalid";
                return false;
            }

            reverseSolutionTrace = BuildReverseSolutionTrace(level, stepTrace);
            long witStart = System.Diagnostics.Stopwatch.GetTimestamp();
            if (!AppendTraceToWitness(witness, level, stepTrace, out string buildWitnessError))
            {
                activeProfile?.Record(GenerationProfileStage.ReverseWitnessValidation, witStart, false);
                if (retryDiag != null)
                    retryDiag.reverseWitnessResult = $"build_failed:{buildWitnessError}";
                failureCategory = "ReverseWitnessFailure";
                Debug.LogWarning("LegoLevelGenerator: dependency witness build failed — " + buildWitnessError);
                return false;
            }
            if (!ReplayReverseWitness(level, witness, out string witnessReason, out int witnessMoves))
            {
                activeProfile?.Record(GenerationProfileStage.ReverseWitnessValidation, witStart, false);
                if (retryDiag != null)
                    retryDiag.reverseWitnessResult = $"replay_failed:{witnessReason}";
                failureCategory = "ReverseWitnessFailure";
                Debug.LogWarning("LegoLevelGenerator: dependency witness failed — " + witnessReason);
                return false;
            }
            activeProfile?.Record(GenerationProfileStage.ReverseWitnessValidation, witStart, true);
            if (retryDiag != null)
                retryDiag.reverseWitnessResult = $"ok(moves={witnessMoves},ops={witness.operations.Count},depDepth={dependencyPlan.dependencyDepth},sharedGates={dependencyPlan.sharedGatePlan.SharedGateCount})";
            return true;
        }

        internal static bool BuildDependencyDrivenLevelForTests(
            LevelData level,
            GenerationSettings settings,
            List<LegoShapeDefinition> shapePool,
            System.Random rng,
            out ReverseWitness witness,
            out DependencyPlan dependencyPlan,
            out InternalRetryDiagnostic retryDiag,
            out string failureCategory,
            int outerAttemptIndex = 0,
            int internalRetryIndex = 0)
        {
            witness = new ReverseWitness();
            retryDiag = new InternalRetryDiagnostic
            {
                outerAttemptIndex = outerAttemptIndex,
                internalRetryIndex = internalRetryIndex,
                userRequestedArchetype = settings != null ? settings.archetype : BoardArchetype.StandardArena,
                effectiveArchetype = settings != null ? settings.archetype : BoardArchetype.StandardArena,
                pieceCount = settings != null ? settings.pieceCount : 0,
                shapePoolSize = shapePool != null ? shapePool.Count : 0
            };
            level.pieces = new List<LegoPieceData>();
            bool ok = TryBuildDependencyDrivenLevel(
                level, settings, shapePool, rng,
                out _, out _, witness, out dependencyPlan, retryDiag, out failureCategory,
                scrambleStepsOverride: -1,
                outerAttemptIndex: outerAttemptIndex,
                internalRetryIndex: internalRetryIndex);
            retryDiag.succeeded = ok;
            return ok;
        }

        internal static bool RunDependencyCycleLockingForTests(
            LevelData level,
            int maxSteps,
            System.Random rng,
            List<GeneratorStepTrace> stepTrace)
        {
            if (level?.pieces == null || level.pieces.Count == 0 || stepTrace == null)
                return false;
            int W = level.gridWidth;
            int H = level.gridHeight;
            int n = level.pieces.Count;
            var scratch = new ConstructionScratch(W, H, n);
            scratch.SyncWalkable(level);
            for (int y = 0; y < H; y++)
            {
                for (int x = 0; x < W; x++)
                {
                    CellData c = level.GetCell(x, y);
                    if (c.cellType == CellType.ExitGate || c.cellType == CellType.HalfExitGate)
                        scratch.AddGate(x, y, c.exitDirection, c.gateColorType);
                }
            }
            for (int i = 0; i < n; i++)
            {
                var p = level.pieces[i];
                var offs = p.shape != null ? p.GetOrientedOffsets() : new List<Vector2Int> { Vector2Int.zero };
                scratch.SetPieceGeometry(i, offs);
                scratch.PlacePiece(i, p.originPosition);
            }
            var eval = new LockEvalScratch(n);
            var plan = new DependencyPlan();
            var lastNode = new int[n];
            var gateNode = new int[n];
            var fps = new List<BorderTouchFootprint>(16);
            var seenFps = new HashSet<BorderTouchFootprint>();
            int seq = 0;
            return ExecuteDependencyCycleLocking(level, scratch, eval, plan, lastNode, gateNode, stepTrace, fps, seenFps, maxSteps, rng, ref seq);
        }

        private static bool TryBuildLevelWithReverseSolver(
            LevelData level,
            GenerationSettings settings,
            List<LegoShapeDefinition> shapePool,
            System.Random rng,
            out Vector2Int[] targetGateOrigins,
            out List<string> reverseSolutionTrace,
            ReverseWitness witness,
            InternalRetryDiagnostic retryDiag,
            out string failureCategory,
            int scrambleStepsOverride = -1,
            int outerAttemptIndex = 0,
            int internalRetryIndex = 0,
            ActiveAreaPlan? explicitActivePlan = null,
            List<ActiveAreaPlan> precomputedActivePlans = null)
        {
            reverseSolutionTrace = new List<string>();
            failureCategory = "";
            witness?.Clear();
            var stepTrace = new List<GeneratorStepTrace>();
            bool isCustomHighTarget = IsCustomHighTarget(settings);
            ActiveAreaPlan activePlan = default;
            int W = settings.gridWidth;
            int H = settings.gridHeight;
            if (isCustomHighTarget)
            {
                if (explicitActivePlan.HasValue && explicitActivePlan.Value.activeWidth > 0)
                {
                    activePlan = explicitActivePlan.Value;
                    W = activePlan.totalWidth;
                    H = activePlan.totalHeight;
                }
                else
                {
                    List<ActiveAreaPlan> activePlans = precomputedActivePlans;
                    if (activePlans == null || activePlans.Count == 0)
                    {
                        long aaStart = System.Diagnostics.Stopwatch.GetTimestamp();
                        activePlans = SelectAdaptiveActiveAreaCandidates(settings, shapePool);
                        activeProfile?.Record(GenerationProfileStage.ActiveAreaSelection, aaStart, activePlans.Count > 0);
                        if (activeProfile != null) activeProfile.activeAreaCacheMisses++;
                    }
                    else if (activeProfile != null)
                    {
                        activeProfile.activeAreaCacheHits++;
                    }
                    if (activePlans.Count > 0)
                    {
                        int planIdx = Math.Abs(outerAttemptIndex * 3 + internalRetryIndex) % activePlans.Count;
                        activePlan = activePlans[planIdx];
                        W = activePlan.totalWidth;
                        H = activePlan.totalHeight;
                    }
                }
            }
            else
            {
                // Силуетні архетипи потребують прямокутного аспекту (не квадрат).
                AdjustAspectForArchetype(settings.archetype, ref W, ref H);
            }
            if (level.gridWidth != W || level.gridHeight != H)
            {
                level.gridWidth = W;
                level.gridHeight = H;
                level.EnsureGridCapacity();
            }
            if (retryDiag != null)
            {
                retryDiag.effectiveArchetype = settings.archetype;
                retryDiag.actualGridWidth = W;
                retryDiag.actualGridHeight = H;
                retryDiag.activeAreaWidth = isCustomHighTarget && activePlan.activeWidth > 0 ? activePlan.activeWidth : Mathf.Max(0, W - 2);
                retryDiag.activeAreaHeight = isCustomHighTarget && activePlan.activeHeight > 0 ? activePlan.activeHeight : Mathf.Max(0, H - 2);
                retryDiag.compactPattern = isCustomHighTarget ? activePlan.pattern : CompactGeometryPattern.None;
                retryDiag.shapePoolSize = shapePool != null ? shapePool.Count : 0;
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

            // КРОК 2: Застосування компактної активної зони (Custom ≥25) або архетипу поля та додаткових перешкод
            long obsStart = System.Diagnostics.Stopwatch.GetTimestamp();
            if (isCustomHighTarget && activePlan.activeWidth > 0)
            {
                int obsPlaced = ApplyCompactActiveAreaLayout(level, activePlan, settings, rng);
                activeProfile?.Record(GenerationProfileStage.ObstaclePlacement, obsStart, obsPlaced >= 0);
            }
            else
            {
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
                activeProfile?.Record(GenerationProfileStage.ObstaclePlacement, obsStart, true);
            }
            if (retryDiag != null)
                retryDiag.actualObstacleCount = CountObstacles(level);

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
                        if (isCustomHighTarget && sliderRestrictions.Count == 2)
                            restrictions.Add(((i + outerAttemptIndex + internalRetryIndex) % 2 == 0)
                                ? MoveRestriction.HorizontalOnly
                                : MoveRestriction.VerticalOnly);
                        else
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

            List<LegoPieceData> pieceList = new List<LegoPieceData>(count);
            var borderFootprints = new List<BorderTouchFootprint>(64);
            var seenFootprints = new HashSet<BorderTouchFootprint>();
            var scratch = new ConstructionScratch(W, H, count);
            scratch.SyncWalkable(level);
            ExitDirection[] allSides = { ExitDirection.Down, ExitDirection.Up, ExitDirection.Left, ExitDirection.Right };

            // Precompute all (shapeIdx, rot) variants once per layout retry.
            int shapeCount = shapePool != null ? shapePool.Count : 0;
            int totalVariants = shapeCount * 4;
            var variants = new PrecomputedShapeVariant[totalVariants];
            var shapeWeights = new int[shapeCount];
            int totalShapeWeight = 0;
            int minShapeCells = int.MaxValue;
            for (int si = 0; si < shapeCount; si++)
            {
                var sh = shapePool[si];
                int cells = sh != null && sh.localOccupiedCells != null ? Mathf.Max(1, sh.localOccupiedCells.Count) : 1;
                if (cells < minShapeCells) minShapeCells = cells;
                int w = isCustomHighTarget
                    ? (cells <= 1 ? 1 : (cells <= 2 ? 4 : 3))
                    : (preferBulkierShapes ? (cells <= 1 ? 1 : cells * cells) : cells);
                shapeWeights[si] = w;
                totalShapeWeight += w;

                for (int r = 0; r < 4; r++)
                {
                    var offs = sh != null ? sh.GetRotatedOffsets(r) : new List<Vector2Int> { Vector2Int.zero };
                    var bnds = sh != null ? sh.GetRotatedBounds(r) : Vector2Int.one;
                    var v = new PrecomputedShapeVariant
                    {
                        shape = sh,
                        rot = r,
                        offsets = offs,
                        bounds = bnds,
                        cellCount = offs != null ? offs.Count : 1
                    };
                    v.hasDown = TryGetExitEdge(offs, ExitDirection.Down, out v.downCrossMin, out v.downEdgeLen, out v.downEdgeDepth);
                    v.hasUp = TryGetExitEdge(offs, ExitDirection.Up, out v.upCrossMin, out v.upEdgeLen, out v.upEdgeDepth);
                    v.hasLeft = TryGetExitEdge(offs, ExitDirection.Left, out v.leftCrossMin, out v.leftEdgeLen, out v.leftEdgeDepth);
                    v.hasRight = TryGetExitEdge(offs, ExitDirection.Right, out v.rightCrossMin, out v.rightEdgeLen, out v.rightEdgeDepth);
                    variants[si * 4 + r] = v;
                }
            }
            if (minShapeCells == int.MaxValue) minShapeCells = 1;

            var triedVariant = new bool[totalVariants];
            var candidateSides = new List<ExitDirection>(4);
            var validGateStarts = new List<int>(Mathf.Max(W, H));
            long piecePlacementStart = System.Diagnostics.Stopwatch.GetTimestamp();

            for (int i = 0; i < count; i++)
            {
                if (GenerationBudgetExpired(out _))
                {
                    activeProfile?.Record(GenerationProfileStage.PiecePlacement, piecePlacementStart, false);
                    return false;
                }
                if (scratch.freeWalkableCells < (count - i) * minShapeCells)
                {
                    activeProfile?.Record(GenerationProfileStage.PiecePlacement, piecePlacementStart, false);
                    if (retryDiag != null)
                    {
                        retryDiag.placementSucceeded = false;
                        retryDiag.placementFailureReason = $"insufficient_walkable_space_for_piece_{i + 1}_of_{count}";
                        retryDiag.selectedShapeIds.AddRange(GetSelectedShapeIds(level));
                    }
                    failureCategory = "PlacementFailure";
                    return false;
                }

                var restriction = restrictions[i];
                bool placed = false;
                Array.Clear(triedVariant, 0, totalVariants);
                int untriedVariants = totalVariants;

                while (untriedVariants > 0 && !placed)
                {
                    if ((untriedVariants & 7) == 0 && GenerationBudgetExpired(out _))
                    {
                        activeProfile?.Record(GenerationProfileStage.PiecePlacement, piecePlacementStart, false);
                        return false;
                    }

                    int pickedShapeIdx = 0;
                    if (shapeCount > 1 && totalShapeWeight > 0)
                    {
                        int roll = rng.Next(totalShapeWeight);
                        int acc = 0;
                        for (int si = 0; si < shapeCount; si++)
                        {
                            acc += shapeWeights[si];
                            if (roll < acc) { pickedShapeIdx = si; break; }
                        }
                    }
                    int variantIdx = pickedShapeIdx * 4 + rng.Next(4);
                    if (triedVariant[variantIdx])
                    {
                        int found = -1;
                        for (int scan = 1; scan < totalVariants; scan++)
                        {
                            int cand = (variantIdx + scan) % totalVariants;
                            if (!triedVariant[cand]) { found = cand; break; }
                        }
                        if (found < 0) break;
                        variantIdx = found;
                    }
                    triedVariant[variantIdx] = true;
                    untriedVariants--;

                    var variant = variants[variantIdx];
                    var shape = variant.shape;
                    int rot = variant.rot;
                    var offsets = variant.offsets;
                    Vector2Int bounds = variant.bounds;

                    candidateSides.Clear();
                    for (int sIdx = 0; sIdx < allSides.Length; sIdx++)
                    {
                        if (CanExitInDirection(restriction, allSides[sIdx]))
                            candidateSides.Add(allSides[sIdx]);
                    }
                    if (candidateSides.Count == 0)
                        continue;

                    ShuffleList(candidateSides, rng);

                    foreach (var side in candidateSides)
                    {
                        if (!variant.TryGetEdge(side, out int crossMin, out int edgeLen, out int edgeDepth))
                            continue;

                        bool isHorizontalGate = (side == ExitDirection.Down || side == ExitDirection.Up);
                        int gateLen = edgeLen;
                        int borderLength = isHorizontalGate ? W : H;
                        int maxStart = (borderLength - 1) - gateLen;
                        if (maxStart < 1) continue;

                        validGateStarts.Clear();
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
                                        int cx = side == ExitDirection.Left ? step : (side == ExitDirection.Right ? W - 1 - step : gx);
                                        int cy = side == ExitDirection.Down ? step : (side == ExitDirection.Up ? H - 1 - step : gx);
                                        if (cx >= 0 && cx < W && cy >= 0 && cy < H && !scratch.isWalkable[cx, cy])
                                            runwayBlocked = true;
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

                            if (CanFitAtFast(scratch, offsets, entranceOrigin))
                            {
                                BlockColorType color = colors[i % colors.Count];
                                BlockColorType gateColor = (settings.allowUniversalGates && rng.NextDouble() < 0.15)
                                    ? BlockColorType.Universal
                                    : color;

                                long insStart = System.Diagnostics.Stopwatch.GetTimestamp();
                                bool inserted = TryInsertPieceAtGateTransactionalInternal(
                                    level, i, shape, rot, side, g, gateLen, entranceOrigin,
                                    color, gateColor, restriction, borderUsed, pieceList,
                                    targetGateOrigins, stepTrace, borderFootprints, seenFootprints,
                                    out _, out _, preferDeepInward: isCustomHighTarget,
                                    scratch: scratch, precomputedOffsets: offsets);
                                activeProfile?.Record(GenerationProfileStage.PieceInsertionRetries, insStart, inserted, inserted ? 0 : 1);
                                if (!inserted)
                                {
                                    continue;
                                }

                                // Міні-скрембл для звільнення проходу під наступну деталь
                                int traceBeforeMini = stepTrace.Count;
                                long miniStart = System.Diagnostics.Stopwatch.GetTimestamp();
                                ExecuteMiniScramble(level, pieceList, 25, rng, stepTrace, preferDeepBlocking: isCustomHighTarget, scratch: scratch);
                                activeProfile?.Record(GenerationProfileStage.ReverseScrambling, miniStart, true);
                                for (int t = traceBeforeMini; t < stepTrace.Count; t++)
                                {
                                    var st = stepTrace[t];
                                    if (!st.isEntrance && st.pieceIdx >= 0 && st.pieceIdx < pieceList.Count)
                                        RecordSlideBorderFootprints(level, st.pieceIdx, pieceList[st.pieceIdx], st.fromPos, st.toPos, borderFootprints, seenFootprints, includeFrom: true);
                                }
                                int miniOps = stepTrace.Count - traceBeforeMini;
                                if (GenerationBudgetExpired(out string miniAbort))
                                {
                                    activeProfile?.Record(GenerationProfileStage.PiecePlacement, piecePlacementStart, false);
                                    if (retryDiag != null)
                                    {
                                        retryDiag.selectedShapeIds.AddRange(GetSelectedShapeIds(level));
                                        retryDiag.miniScrambleResult = $"aborted:{miniAbort}";
                                    }
                                    failureCategory = miniAbort;
                                    return false;
                                }
                                if (AnyRequiredPieceCanAutoExitFast(level, scratch))
                                {
                                    activeProfile?.Record(GenerationProfileStage.PiecePlacement, piecePlacementStart, false);
                                    if (retryDiag != null)
                                    {
                                        retryDiag.selectedShapeIds.AddRange(GetSelectedShapeIds(level));
                                        retryDiag.miniScrambleResult = $"immediate_exit_after_{miniOps}_ops";
                                    }
                                    failureCategory = "MiniScrambleImmediateExit";
                                    return false;
                                }
                                if (retryDiag != null)
                                    retryDiag.miniScrambleResult = $"ok(lastPiece={i + 1},ops={miniOps})";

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
                    activeProfile?.Record(GenerationProfileStage.PiecePlacement, piecePlacementStart, false);
                    if (retryDiag != null)
                    {
                        retryDiag.placementSucceeded = false;
                        retryDiag.placementFailureReason = $"could_not_place_piece_{i + 1}_of_{count}";
                        retryDiag.selectedShapeIds.AddRange(GetSelectedShapeIds(level));
                    }
                    failureCategory = "PlacementFailure";
                    return false;
                }
            }
            activeProfile?.Record(GenerationProfileStage.PiecePlacement, piecePlacementStart, true);

            level.pieces = pieceList;
            if (retryDiag != null)
            {
                retryDiag.placementSucceeded = true;
                retryDiag.selectedShapeIds.AddRange(GetSelectedShapeIds(level));
                retryDiag.pieceCount = pieceList.Count;
            }

            // КРОК 5: Глибокий Scramble та усунення негайних виходів
            int traceBeforeDeep = stepTrace.Count;
            long deepStart = System.Diagnostics.Stopwatch.GetTimestamp();
            bool scrambleOk = ExecuteDeepReverseScramble(level, scrambleSteps, rng, targetGateOrigins, stepTrace, preferDeepBlocking: isCustomHighTarget, scratch: scratch);
            activeProfile?.Record(GenerationProfileStage.ReverseScrambling, deepStart, scrambleOk);
            int deepOps = stepTrace.Count - traceBeforeDeep;
            if (!scrambleOk)
            {
                string abort = !string.IsNullOrEmpty(LastBuildAbortReason) ? LastBuildAbortReason : "failed_or_immediate_exit";
                if (retryDiag != null)
                    retryDiag.deepScrambleResult = $"failed:{abort}(ops={deepOps})";
                failureCategory = (abort == "TimeBudgetExceeded" || abort == "Cancelled") ? abort : "DeepScrambleFailure";
                return false;
            }
            if (retryDiag != null)
                retryDiag.deepScrambleResult = $"ok(ops={deepOps})";

            reverseSolutionTrace = BuildReverseSolutionTrace(level, stepTrace);
            long witStart = System.Diagnostics.Stopwatch.GetTimestamp();
            if (!AppendTraceToWitness(witness, level, stepTrace, out string buildWitnessError))
            {
                activeProfile?.Record(GenerationProfileStage.ReverseWitnessValidation, witStart, false);
                if (retryDiag != null)
                    retryDiag.reverseWitnessResult = $"build_failed:{buildWitnessError}";
                failureCategory = "ReverseWitnessFailure";
                Debug.LogWarning("LegoLevelGenerator: reverse witness build failed — " + buildWitnessError);
                return false;
            }
            if (!ReplayReverseWitness(level, witness, out string witnessReason, out int witnessMoves))
            {
                activeProfile?.Record(GenerationProfileStage.ReverseWitnessValidation, witStart, false);
                if (retryDiag != null)
                    retryDiag.reverseWitnessResult = $"replay_failed:{witnessReason}";
                failureCategory = "ReverseWitnessFailure";
                Debug.LogWarning("LegoLevelGenerator: reverse witness failed — " + witnessReason);
                return false;
            }
            activeProfile?.Record(GenerationProfileStage.ReverseWitnessValidation, witStart, true);
            if (retryDiag != null)
                retryDiag.reverseWitnessResult = $"ok(moves={witnessMoves},ops={witness.operations.Count})";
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
            List<GeneratorStepTrace> trace = null,
            bool preferDeepBlocking = false,
            ConstructionScratch scratch = null)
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

            bool immediateInit = scratch != null
                ? AnyRequiredPieceCanAutoExitFast(level, scratch)
                : CountImmediateExits(level) > 0;
            if (immediateInit)
                return false;

            var validDirs = new List<Vector2Int>(4);
            var validSteps = new List<Vector2Int>(Mathf.Max(W, H));

            for (int step = 0; step < totalSteps; step++)
            {
                if ((step & 7) == 0 && GenerationBudgetExpired(out _))
                    return false;
                bool immediateStep = scratch != null
                    ? AnyRequiredPieceCanAutoExitFast(level, scratch)
                    : CountImmediateExits(level) > 0;
                if (immediateStep)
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

                validDirs.Clear();
                for (int dIdx = 0; dIdx < dirs.Length; dIdx++)
                {
                    if (CanMoveInDirection(p.moveRestriction, dirs[dIdx]))
                        validDirs.Add(dirs[dIdx]);
                }
                if (validDirs.Count == 0)
                    continue;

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
                    validSteps.Clear();

                    if (scratch != null)
                    {
                        Vector2Int orig = p.originPosition;
                        Vector2Int probe = orig;
                        var offsets = scratch.pieceOffsets[pIndex];
                        for (int dist = 1; dist <= maxDistance; dist++)
                        {
                            Vector2Int candidateOrigin = orig + dir * dist;
                            if (!CanFitAtFast(scratch, offsets, candidateOrigin, pIndex))
                                break;
                            p.originPosition = candidateOrigin;
                            scratch.MovePiece(pIndex, probe, candidateOrigin);
                            probe = candidateOrigin;
                            if (AnyRequiredPieceCanAutoExitFast(level, scratch))
                                break;
                            validSteps.Add(candidateOrigin);
                        }
                        p.originPosition = orig;
                        scratch.MovePiece(pIndex, probe, orig);
                    }
                    else
                    {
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
                    }

                    if (validSteps.Count > 0)
                    {
                        Vector2Int chosen;
                        if (preferDeepBlocking && rng.NextDouble() < 0.75)
                        {
                            chosen = validSteps[validSteps.Count - 1];
                            int bestScore = scratch != null
                                ? ScoreBlockingPlacementFast(level, scratch, pIndex, chosen)
                                : ScoreBlockingPlacement(level, p, chosen);
                            for (int v = 0; v < validSteps.Count - 1; v++)
                            {
                                int sc = scratch != null
                                    ? ScoreBlockingPlacementFast(level, scratch, pIndex, validSteps[v])
                                    : ScoreBlockingPlacement(level, p, validSteps[v]);
                                if (sc > bestScore)
                                {
                                    bestScore = sc;
                                    chosen = validSteps[v];
                                }
                            }
                        }
                        else
                        {
                            chosen = (validSteps.Count >= 2 && rng.NextDouble() < 0.7)
                                ? validSteps[validSteps.Count - 1]
                                : validSteps[rng.Next(validSteps.Count)];
                        }

                        Vector2Int previous = p.originPosition;
                        p.originPosition = chosen;
                        scratch?.MovePiece(pIndex, previous, chosen);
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
            return scratch != null ? !AnyRequiredPieceCanAutoExitFast(level, scratch) : CountImmediateExits(level) == 0;
        }

        private static bool CanPieceExitAnywhereImmediate(LevelData level, LegoPieceData piece, Vector2Int origin, Vector2Int[] origins = null, bool[] exited = null, BlockColorType? colorOverride = null, int destroyEvents = 0, MoveRestriction? restrictionOverride = null)
        {
            if (piece == null || piece.isMovableBarrier) return false;
            MoveRestriction restriction = restrictionOverride ?? piece.moveRestriction;
            if (!CanPerformAnyPlayerAction(restriction)) return false;
            foreach (var dir in BfsDirs)
            {
                if (!CanExitInDirection(restriction, dir))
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

        internal static int CountImmediateExitsForTests(LevelData level)
        {
            return level == null ? 0 : CountImmediateExits(level);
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
            return TryApplyMovableBarriers(level, settings, rng, baseSolver, out finalSolver, out _, useAdaptiveHighTargetBfs: false);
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
            bool log = true,
            bool hasAnySavedCandidate = true)
        {
            return SolveAdaptiveCandidateBfs(
                level, targetGateOrigins, label, HighTargetCustomBfsStates, HighTargetEscalateBfsStates, log, hasAnySavedCandidate);
        }

        internal static SolverResult SolveAdaptiveCandidateBfsForTests(
            LevelData level,
            int firstCap,
            int escalateCap)
        {
            return SolveAdaptiveCandidateBfs(level, null, "test", firstCap, escalateCap, false, true);
        }

        private static SolverResult SolveAdaptiveCandidateBfs(
            LevelData level,
            Vector2Int[] targetGateOrigins,
            string label,
            int firstCap,
            int escalateCap,
            bool log,
            bool hasAnySavedCandidate = true)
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
                activeProfile?.AddEvent($"bfs({label}): 1st={first.stopReason}(exp={first.exploredStates},ms={firstMs},moves={first.optimalMoves}) escalated=False");
                if (log) LogCandidateBfs(label, first, first.exploredStates, firstMs, false, 0, 0);
                return first;
            }

            if (first.stopReason != BfsStopReason.LimitReached)
            {
                activeProfile?.AddEvent($"bfs({label}): 1st={first.stopReason}(exp={first.exploredStates},ms={firstMs}) escalated=False");
                if (log) LogCandidateBfs(label, first, first.exploredStates, firstMs, false, 0, 0);
                return first;
            }

            if (escalateCap <= firstCap || !HasTimeForCandidateEscalation(firstMs, first.exploredStates, firstCap, escalateCap, hasAnySavedCandidate))
            {
                ClearParkedSearchForTests();
                activeProfile?.AddEvent($"bfs({label}): 1st={first.stopReason}(exp={first.exploredStates},ms={firstMs}) escalated=False(budgetGuard,hasSaved={hasAnySavedCandidate})");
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
            activeProfile?.AddEvent($"bfs({label}): 1st={first.stopReason}(exp={first.exploredStates},ms={firstMs}) esc={escalated.stopReason}(exp={escalated.exploredStates},ms={escalateMs},moves={escalated.optimalMoves},resumed={escalated.resumedSearch})");
            if (log) LogCandidateBfs(label, escalated, first.exploredStates, firstMs, true, escalated.exploredStates, escalateMs);
            return escalated;
        }

        private static bool HasTimeForCandidateEscalation(
            long firstMs,
            int firstExplored,
            int firstCap,
            int escalateCap,
            bool hasAnySavedCandidate)
        {
            if (activeSolveCancelled) return false;
            if (activeSolveWatch == null) return true;
            if (float.IsPositiveInfinity(activeSolveDeadline)) return true;

            double remainSec = activeSolveDeadline - activeSolveWatch.Elapsed.TotalSeconds;
            double estEscalateSec = (firstExplored > 0 && firstMs > 0)
                ? (firstMs / 1000.0) * ((double)(escalateCap - firstCap) / firstExplored)
                : 8.0;

            if (remainSec <= Math.Max(8.0, estEscalateSec * 0.85 + 2.5))
                return false;
            if (!hasAnySavedCandidate && estEscalateSec > remainSec * 0.60)
                return false;
            return true;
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

        private struct ProductionTransition
        {
            public StateKey nextKey;
            public byte pieceIndex;
            public BfsMoveKind moveKind;
            public sbyte dirX;
            public sbyte dirY;
            public byte slideDist;
        }

        private static readonly Vector2Int[] BfsDirs = new Vector2Int[]
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        private sealed class BfsSearchContext
        {
            public readonly int n;
            public readonly int W;
            public readonly int H;
            public readonly int corridorLimit;
            public readonly bool[,] isWalkable;
            public readonly CellData[,] cells;
            public readonly bool[,] isGateCell;
            public readonly int[,] gateSpanMin;
            public readonly int[,] gateSpanMax;

            public readonly Vector2Int[][] pieceOffsets;
            public readonly bool[] isBarrier;
            public readonly bool[] isDoubleBlock;
            public readonly bool[] hasShape;
            public readonly int[] freezeCount;
            public readonly MoveRestriction[] baseRestriction;
            public readonly BlockColorType[] baseColor;
            public readonly BlockColorType[] innerColor;

            // Indexed by [pieceIdx, dirIdx] where BfsDirs = { Up, Down, Left, Right }.
            public readonly int[,] localExtreme;
            public readonly int[,] localMinCross;
            public readonly int[,] localMaxCross;
            public readonly int[,][] leadingCrossOffsets;

            // Isolated per-search scratch grids with overflow-safe generation stamps.
            public readonly int[,] occStampGrid;
            public readonly byte[,] occOwnerGrid;
            public int occStamp;

            public readonly int[,] corridorOwnStamp;
            public readonly int[,] corridorBlockedStamp;
            public int corridorStamp;

            public BfsSearchContext(LevelData level)
            {
                n = level.pieces != null ? level.pieces.Count : 0;
                W = level.gridWidth;
                H = level.gridHeight;
                corridorLimit = Math.Max(W, H) + 2;

                isWalkable = new bool[W, H];
                cells = new CellData[W, H];
                isGateCell = new bool[W, H];
                gateSpanMin = new int[W, H];
                gateSpanMax = new int[W, H];

                for (int y = 0; y < H; y++)
                {
                    for (int x = 0; x < W; x++)
                    {
                        CellData c = level.GetCell(x, y);
                        cells[x, y] = c;
                        isWalkable[x, y] = c.cellType == CellType.Walkable;
                        isGateCell[x, y] = c.cellType == CellType.ExitGate || c.cellType == CellType.HalfExitGate;
                    }
                }

                for (int y = 0; y < H; y++)
                {
                    for (int x = 0; x < W; x++)
                    {
                        if (!isGateCell[x, y]) continue;
                        CellData sample = cells[x, y];
                        bool alongX = sample.exitDirection == ExitDirection.Up || sample.exitDirection == ExitDirection.Down;
                        int line = alongX ? y : x;
                        int min = alongX ? x : y;
                        int max = min;
                        while (IsSameCachedGate(alongX, line, min - 1, sample)) min--;
                        while (IsSameCachedGate(alongX, line, max + 1, sample)) max++;
                        gateSpanMin[x, y] = min;
                        gateSpanMax[x, y] = max;
                    }
                }

                pieceOffsets = new Vector2Int[n][];
                isBarrier = new bool[n];
                isDoubleBlock = new bool[n];
                hasShape = new bool[n];
                freezeCount = new int[n];
                baseRestriction = new MoveRestriction[n];
                baseColor = new BlockColorType[n];
                innerColor = new BlockColorType[n];

                localExtreme = new int[n, 4];
                localMinCross = new int[n, 4];
                localMaxCross = new int[n, 4];
                leadingCrossOffsets = new int[n, 4][];

                var uniqueCross = new HashSet<int>();
                for (int i = 0; i < n; i++)
                {
                    LegoPieceData p = level.pieces[i];
                    if (p == null)
                    {
                        pieceOffsets[i] = Array.Empty<Vector2Int>();
                        for (int d = 0; d < 4; d++)
                            leadingCrossOffsets[i, d] = Array.Empty<int>();
                        continue;
                    }

                    isBarrier[i] = p.isMovableBarrier;
                    isDoubleBlock[i] = p.isDoubleBlock;
                    hasShape[i] = p.shape != null;
                    freezeCount[i] = p.freezeCount;
                    baseRestriction[i] = p.moveRestriction;
                    baseColor[i] = p.colorType;
                    innerColor[i] = p.innerColorType;

                    List<Vector2Int> offs = p.shape != null
                        ? p.GetOrientedOffsets()
                        : new List<Vector2Int> { Vector2Int.zero };
                    var arr = new Vector2Int[offs.Count];
                    for (int k = 0; k < offs.Count; k++)
                        arr[k] = offs[k];
                    pieceOffsets[i] = arr;

                    for (int d = 0; d < 4; d++)
                    {
                        if (arr.Length == 0)
                        {
                            leadingCrossOffsets[i, d] = Array.Empty<int>();
                            continue;
                        }

                        bool alongX = d == 0 || d == 1;       // Up/Down
                        bool towardMin = d == 1 || d == 2;    // Down/Left
                        int extreme = towardMin ? int.MaxValue : int.MinValue;
                        int minCross = int.MaxValue;
                        int maxCross = int.MinValue;

                        for (int k = 0; k < arr.Length; k++)
                        {
                            int depth = alongX ? arr[k].y : arr[k].x;
                            int cross = alongX ? arr[k].x : arr[k].y;
                            if (towardMin)
                            {
                                if (depth < extreme) extreme = depth;
                            }
                            else if (depth > extreme)
                            {
                                extreme = depth;
                            }
                            if (cross < minCross) minCross = cross;
                            if (cross > maxCross) maxCross = cross;
                        }

                        uniqueCross.Clear();
                        for (int k = 0; k < arr.Length; k++)
                        {
                            int depth = alongX ? arr[k].y : arr[k].x;
                            if (depth == extreme)
                                uniqueCross.Add(alongX ? arr[k].x : arr[k].y);
                        }

                        var leadArr = new int[uniqueCross.Count];
                        int idx = 0;
                        foreach (int c in uniqueCross)
                            leadArr[idx++] = c;

                        localExtreme[i, d] = extreme;
                        localMinCross[i, d] = minCross;
                        localMaxCross[i, d] = maxCross;
                        leadingCrossOffsets[i, d] = leadArr;
                    }
                }

                occStampGrid = new int[W, H];
                occOwnerGrid = new byte[W, H];
                occStamp = 0;
                corridorOwnStamp = new int[W, H];
                corridorBlockedStamp = new int[W, H];
                corridorStamp = 0;
            }

            private bool IsSameCachedGate(bool alongX, int line, int cross, CellData sample)
            {
                int x = alongX ? cross : line;
                int y = alongX ? line : cross;
                if (x < 0 || x >= W || y < 0 || y >= H) return false;
                if (!isGateCell[x, y]) return false;
                CellData other = cells[x, y];
                return other.exitDirection == sample.exitDirection
                    && other.gateColorType == sample.gateColorType;
            }

            public void AdvanceOccupancyStamp()
            {
                if (occStamp == int.MaxValue)
                {
                    Array.Clear(occStampGrid, 0, occStampGrid.Length);
                    occStamp = 1;
                }
                else
                {
                    occStamp++;
                }
            }

            public void AdvanceCorridorStamp()
            {
                if (corridorStamp == int.MaxValue)
                {
                    Array.Clear(corridorOwnStamp, 0, corridorOwnStamp.Length);
                    Array.Clear(corridorBlockedStamp, 0, corridorBlockedStamp.Length);
                    corridorStamp = 1;
                }
                else
                {
                    corridorStamp++;
                }
            }

            public void BuildOccupancy(Vector2Int[] origins, bool[] exited)
            {
                AdvanceOccupancyStamp();
                int stamp = occStamp;
                for (int p = 0; p < n; p++)
                {
                    if (exited[p] || !hasShape[p]) continue;
                    Vector2Int o = origins[p];
                    Vector2Int[] offs = pieceOffsets[p];
                    byte owner = (byte)p;
                    for (int k = 0; k < offs.Length; k++)
                    {
                        int cx = o.x + offs[k].x;
                        int cy = o.y + offs[k].y;
                        if ((uint)cx < (uint)W && (uint)cy < (uint)H)
                        {
                            occStampGrid[cx, cy] = stamp;
                            occOwnerGrid[cx, cy] = owner;
                        }
                    }
                }
            }
        }

        internal static bool TestStampOverflowResetForTests(out string detail)
        {
            var level = ScriptableObject.CreateInstance<LevelData>();
            level.gridWidth = 6;
            level.gridHeight = 6;
            level.EnsureGridCapacity();
            level.pieces = new List<LegoPieceData>();
            var ctx = new BfsSearchContext(level);
            ctx.occStamp = int.MaxValue - 1;
            ctx.corridorStamp = int.MaxValue - 1;
            ctx.AdvanceOccupancyStamp();
            ctx.occStampGrid[2, 2] = ctx.occStamp;
            ctx.AdvanceOccupancyStamp();
            ctx.AdvanceCorridorStamp();
            ctx.corridorOwnStamp[3, 3] = ctx.corridorStamp;
            ctx.corridorBlockedStamp[3, 3] = ctx.corridorStamp;
            ctx.AdvanceCorridorStamp();
            bool ok = ctx.occStamp == 1
                      && ctx.occStampGrid[2, 2] == 0
                      && ctx.corridorStamp == 1
                      && ctx.corridorOwnStamp[3, 3] == 0
                      && ctx.corridorBlockedStamp[3, 3] == 0;
            detail = $"occStamp={ctx.occStamp} occCell={ctx.occStampGrid[2, 2]} corridorStamp={ctx.corridorStamp} ownCell={ctx.corridorOwnStamp[3, 3]} blockedCell={ctx.corridorBlockedStamp[3, 3]}";
            UnityEngine.Object.DestroyImmediate(level);
            return ok;
        }

        private static bool CanBfsPieceFitFast(BfsSearchContext ctx, int pieceIdx, Vector2Int newOrigin)
        {
            Vector2Int[] offsets = ctx.pieceOffsets[pieceIdx];
            int maxW = ctx.W - 2;
            int maxH = ctx.H - 2;
            int stamp = ctx.occStamp;
            for (int k = 0; k < offsets.Length; k++)
            {
                int cx = newOrigin.x + offsets[k].x;
                int cy = newOrigin.y + offsets[k].y;
                if (cx < 1 || cx > maxW || cy < 1 || cy > maxH)
                    return false;
                if (!ctx.isWalkable[cx, cy])
                    return false;
                if (ctx.occStampGrid[cx, cy] == stamp && ctx.occOwnerGrid[cx, cy] != pieceIdx)
                    return false;
            }
            return true;
        }

        private static int CountBfsDestroyEventsFast(BfsSearchContext ctx, bool[] exited, bool[] peeled)
        {
            int destroyEvents = 0;
            int n = ctx.n;
            for (int e = 0; e < n; e++)
            {
                if (exited[e])
                {
                    destroyEvents++;
                    if (ctx.isDoubleBlock[e])
                        destroyEvents++;
                }
                else if (peeled[e])
                {
                    destroyEvents++;
                }
            }
            return destroyEvents;
        }

        private static bool GeneratorExitCorridorClearFast(
            BfsSearchContext ctx,
            int selfIdx,
            Vector2Int origin,
            int dirIdx,
            ExitDirection expectedExitDir,
            Vector2Int[] origins,
            bool[] exited,
            BlockColorType effectiveColor)
        {
            Vector2Int[] selfOffsets = ctx.pieceOffsets[selfIdx];
            if (selfOffsets.Length == 0) return false;

            ctx.AdvanceCorridorStamp();
            int stamp = ctx.corridorStamp;
            int W = ctx.W;
            int H = ctx.H;

            for (int i = 0; i < selfOffsets.Length; i++)
            {
                int ox = origin.x + selfOffsets[i].x;
                int oy = origin.y + selfOffsets[i].y;
                if ((uint)ox < (uint)W && (uint)oy < (uint)H)
                    ctx.corridorOwnStamp[ox, oy] = stamp;
            }

            for (int p = 0; p < ctx.n; p++)
            {
                if (p == selfIdx || !ctx.hasShape[p] || exited[p]) continue;
                Vector2Int otherOrigin = origins[p];
                Vector2Int[] otherOffsets = ctx.pieceOffsets[p];
                for (int c = 0; c < otherOffsets.Length; c++)
                {
                    int bx = otherOrigin.x + otherOffsets[c].x;
                    int by = otherOrigin.y + otherOffsets[c].y;
                    if ((uint)bx < (uint)W && (uint)by < (uint)H)
                        ctx.corridorBlockedStamp[bx, by] = stamp;
                }
            }

            Vector2Int dir = BfsDirs[dirIdx];
            int dx = dir.x;
            int dy = dir.y;
            int limit = ctx.corridorLimit;
            for (int i = 0; i < selfOffsets.Length; i++)
            {
                int px = origin.x + selfOffsets[i].x + dx;
                int py = origin.y + selfOffsets[i].y + dy;
                for (int guard = 0; guard < limit; guard++)
                {
                    if ((uint)px >= (uint)W || (uint)py >= (uint)H) return false;
                    if (ctx.corridorOwnStamp[px, py] == stamp)
                    {
                        px += dx;
                        py += dy;
                        continue;
                    }
                    if (ctx.corridorBlockedStamp[px, py] == stamp) return false;
                    if (ctx.isGateCell[px, py])
                    {
                        CellData cell = ctx.cells[px, py];
                        if (cell.exitDirection != expectedExitDir) return false;
                        if (cell.gateColorType != BlockColorType.Universal && cell.gateColorType != effectiveColor)
                            return false;
                        break;
                    }
                    if (!ctx.isWalkable[px, py])
                        return false;

                    px += dx;
                    py += dy;
                }
            }
            return true;
        }

        private static bool CanExitImmediatelyFast(
            BfsSearchContext ctx,
            int pieceIdx,
            Vector2Int origin,
            int dirIdx,
            Vector2Int[] origins,
            bool[] exited,
            BlockColorType effectiveColor,
            int destroyEvents)
        {
            if (!ctx.hasShape[pieceIdx] || ctx.isBarrier[pieceIdx]) return false;

            int W = ctx.W;
            int H = ctx.H;
            int extreme = ctx.localExtreme[pieceIdx, dirIdx];
            // O(1) boundary alignment rejection before any cell/corridor checks.
            if (dirIdx == 0)
            {
                if (origin.y + extreme != H - 2) return false;
            }
            else if (dirIdx == 1)
            {
                if (origin.y + extreme != 1) return false;
            }
            else if (dirIdx == 2)
            {
                if (origin.x + extreme != 1) return false;
            }
            else
            {
                if (origin.x + extreme != W - 2) return false;
            }

            int[] leadCross = ctx.leadingCrossOffsets[pieceIdx, dirIdx];
            if (leadCross.Length == 0) return false;

            bool alongX = dirIdx == 0 || dirIdx == 1;
            int line = dirIdx == 0 ? H - 1 : dirIdx == 1 ? 0 : dirIdx == 2 ? 0 : W - 1;
            ExitDirection expectedExitDir = dirIdx == 0 ? ExitDirection.Up
                : dirIdx == 1 ? ExitDirection.Down
                : dirIdx == 2 ? ExitDirection.Left
                : ExitDirection.Right;
            int originCross = alongX ? origin.x : origin.y;

            int sampleGx = 0;
            int sampleGy = 0;
            for (int k = 0; k < leadCross.Length; k++)
            {
                int coord = originCross + leadCross[k];
                int gx = alongX ? coord : line;
                int gy = alongX ? line : coord;
                if ((uint)gx >= (uint)W || (uint)gy >= (uint)H || !ctx.isGateCell[gx, gy])
                    return false;
                CellData gateCell = ctx.cells[gx, gy];
                if (gateCell.exitDirection != expectedExitDir)
                    return false;
                if (gateCell.gateColorType != BlockColorType.Universal && gateCell.gateColorType != effectiveColor)
                    return false;
                if (gateCell.freezeCount > destroyEvents)
                    return false;

                if (k == 0)
                {
                    sampleGx = gx;
                    sampleGy = gy;
                }
            }

            int minSpan = ctx.gateSpanMin[sampleGx, sampleGy];
            int maxSpan = ctx.gateSpanMax[sampleGx, sampleGy];
            if (originCross + ctx.localMinCross[pieceIdx, dirIdx] < minSpan
                || originCross + ctx.localMaxCross[pieceIdx, dirIdx] > maxSpan)
                return false;

            return GeneratorExitCorridorClearFast(ctx, pieceIdx, origin, dirIdx, expectedExitDir, origins, exited, effectiveColor);
        }

        private static bool CanPieceExitAnywhereImmediateFast(
            BfsSearchContext ctx,
            int pieceIdx,
            Vector2Int origin,
            Vector2Int[] origins,
            bool[] exited,
            BlockColorType effectiveColor,
            int destroyEvents,
            MoveRestriction restriction)
        {
            if (ctx.isBarrier[pieceIdx] || !CanPerformAnyPlayerAction(restriction)) return false;
            for (int d = 0; d < 4; d++)
            {
                if (!CanExitInDirection(restriction, BfsDirs[d]))
                    continue;
                if (CanExitImmediatelyFast(ctx, pieceIdx, origin, d, origins, exited, effectiveColor, destroyEvents))
                    return true;
            }
            return false;
        }

        private static void ApplyBfsAutoExitClosureFast(
            BfsSearchContext ctx,
            Vector2Int[] origins,
            bool[] exited,
            bool[] peeled)
        {
            int n = ctx.n;
            bool changed = true;
            int guard = 0;
            while (changed && guard++ < n * 4 + 4)
            {
                changed = false;
                int destroyEvents = CountBfsDestroyEventsFast(ctx, exited, peeled);
                for (int i = 0; i < n; i++)
                {
                    if (exited[i] || !ctx.hasShape[i] || ctx.isBarrier[i]) continue;
                    if (ctx.freezeCount[i] > destroyEvents) continue;

                    bool isPeeled = peeled[i];
                    MoveRestriction restriction = (ctx.isDoubleBlock[i] && isPeeled)
                        ? MoveRestriction.Free
                        : ctx.baseRestriction[i];
                    BlockColorType color = (ctx.isDoubleBlock[i] && isPeeled)
                        ? ctx.innerColor[i]
                        : ctx.baseColor[i];
                    if (!CanPieceExitAnywhereImmediateFast(ctx, i, origins[i], origins, exited, color, destroyEvents, restriction))
                        continue;

                    if (ctx.isDoubleBlock[i] && !isPeeled)
                        peeled[i] = true;
                    else
                        exited[i] = true;
                    changed = true;
                }
            }
        }

        private static void ExpandBfsStateSuccessors(
            BfsSearchContext ctx,
            bool treatBarriersAsStatic,
            Vector2Int[] tempOrigins,
            bool[] tempExited,
            bool[] tempPeeled,
            Vector2Int[] nextOrigins,
            bool[] nextExited,
            bool[] nextPeeled,
            List<ProductionTransition> output)
        {
            output.Clear();
            int n = ctx.n;
            int W = ctx.W;
            int H = ctx.H;
            int destroyEvents = CountBfsDestroyEventsFast(ctx, tempExited, tempPeeled);
            ctx.BuildOccupancy(tempOrigins, tempExited);

            for (int i = 0; i < n; i++)
            {
                if (tempExited[i] || !ctx.hasShape[i]) continue;

                bool isBarrier = ctx.isBarrier[i];
                if (treatBarriersAsStatic && isBarrier)
                    continue;
                if (ctx.freezeCount[i] > destroyEvents)
                    continue;

                var restriction = (!isBarrier && ctx.isDoubleBlock[i] && tempPeeled[i])
                    ? MoveRestriction.Free
                    : ctx.baseRestriction[i];
                if (!CanPerformAnyPlayerAction(restriction))
                    continue;

                BlockColorType effectiveColor = (!isBarrier && ctx.isDoubleBlock[i] && tempPeeled[i])
                    ? ctx.innerColor[i]
                    : ctx.baseColor[i];
                bool needsPeel = !isBarrier && ctx.isDoubleBlock[i] && !tempPeeled[i];

                // 1. Direct exit without slide (preserving exact BfsDirs order: Up, Down, Left, Right)
                if (!isBarrier)
                {
                    for (int d = 0; d < 4; d++)
                    {
                        var dir = BfsDirs[d];
                        if (!CanExitInDirection(restriction, dir))
                            continue;

                        if (CanExitImmediatelyFast(ctx, i, tempOrigins[i], d, tempOrigins, tempExited, effectiveColor, destroyEvents))
                        {
                            Array.Copy(tempOrigins, nextOrigins, n);
                            Array.Copy(tempExited, nextExited, n);
                            Array.Copy(tempPeeled, nextPeeled, n);

                            BfsMoveKind exitKind;
                            if (needsPeel)
                            {
                                nextPeeled[i] = true;
                                exitKind = BfsMoveKind.Peel;
                            }
                            else
                            {
                                nextExited[i] = true;
                                exitKind = BfsMoveKind.ExitGate;
                            }

                            ApplyBfsAutoExitClosureFast(ctx, nextOrigins, nextExited, nextPeeled);
                            StateKey exitKey = PackBfsKey(n, nextOrigins, nextExited, nextPeeled);
                            output.Add(new ProductionTransition
                            {
                                nextKey = exitKey,
                                pieceIndex = (byte)i,
                                moveKind = exitKind,
                                dirX = (sbyte)dir.x,
                                dirY = (sbyte)dir.y,
                                slideDist = 0
                            });
                        }
                    }
                }

                // 2. Slides inside the board (preserving exact BfsDirs order and dist 1..maxDist)
                for (int d = 0; d < 4; d++)
                {
                    var dir = BfsDirs[d];
                    if (!CanMoveInDirection(restriction, dir))
                        continue;

                    int maxDist = (dir.x != 0) ? Mathf.Max(1, W - 2) : Mathf.Max(1, H - 2);
                    for (int dist = 1; dist <= maxDist; dist++)
                    {
                        Vector2Int newOrigin = tempOrigins[i] + dir * dist;

                        if (!CanBfsPieceFitFast(ctx, i, newOrigin))
                            break;

                        Array.Copy(tempOrigins, nextOrigins, n);
                        Array.Copy(tempExited, nextExited, n);
                        Array.Copy(tempPeeled, nextPeeled, n);
                        nextOrigins[i] = newOrigin;

                        if (!isBarrier && CanPieceExitAnywhereImmediateFast(ctx, i, newOrigin, nextOrigins, tempExited, effectiveColor, destroyEvents, restriction))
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

                            ApplyBfsAutoExitClosureFast(ctx, nextOrigins, nextExited, nextPeeled);
                            StateKey exitKey = PackBfsKey(n, nextOrigins, nextExited, nextPeeled);
                            output.Add(new ProductionTransition
                            {
                                nextKey = exitKey,
                                pieceIndex = (byte)i,
                                moveKind = slideExitKind,
                                dirX = (sbyte)dir.x,
                                dirY = (sbyte)dir.y,
                                slideDist = (byte)dist
                            });
                            break;
                        }
                        else
                        {
                            ApplyBfsAutoExitClosureFast(ctx, nextOrigins, nextExited, nextPeeled);
                            StateKey slideKey = PackBfsKey(n, nextOrigins, nextExited, nextPeeled);
                            output.Add(new ProductionTransition
                            {
                                nextKey = slideKey,
                                pieceIndex = (byte)i,
                                moveKind = BfsMoveKind.Slide,
                                dirX = (sbyte)dir.x,
                                dirY = (sbyte)dir.y,
                                slideDist = (byte)dist
                            });
                        }
                    }
                }
            }
        }

        private static void ExpandBfsStateSuccessors(
            LevelData level,
            int n,
            int W,
            int H,
            List<Vector2Int>[] pieceOffsets,
            bool[,] isWalkable,
            bool treatBarriersAsStatic,
            Vector2Int[] tempOrigins,
            bool[] tempExited,
            bool[] tempPeeled,
            Vector2Int[] nextOrigins,
            bool[] nextExited,
            bool[] nextPeeled,
            List<ProductionTransition> output)
        {
            output.Clear();
            // Destroy events unlock freeze: full exits + peeled top layers of double blocks.
            int destroyEvents = CountBfsDestroyEvents(level, n, tempExited, tempPeeled);

            for (int i = 0; i < n; i++)
            {
                if (tempExited[i]) continue;

                var pieceData = level.pieces[i];
                if (pieceData == null) continue;
                bool isBarrier = pieceData.isMovableBarrier;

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
                if (!CanPerformAnyPlayerAction(restriction))
                    continue;

                BlockColorType effectiveColor = GetEffectivePieceColor(pieceData, tempPeeled[i]);
                bool needsPeel = !isBarrier && pieceData.isDoubleBlock && !tempPeeled[i];

                // 1. Прямий вихід у ворота без слайду (бар'єри ніколи не виходять)
                if (!isBarrier)
                {
                    for (int d = 0; d < BfsDirs.Length; d++)
                    {
                        var dir = BfsDirs[d];
                        if (!CanExitInDirection(restriction, dir))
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
                            output.Add(new ProductionTransition
                            {
                                nextKey = exitKey,
                                pieceIndex = (byte)i,
                                moveKind = exitKind,
                                dirX = (sbyte)dir.x,
                                dirY = (sbyte)dir.y,
                                slideDist = 0
                            });
                        }
                    }
                }

                // 2. Слайди всередині поля (бар'єри теж рухаються і блокують шлях)
                for (int d = 0; d < BfsDirs.Length; d++)
                {
                    var dir = BfsDirs[d];
                    if (!CanMoveInDirection(restriction, dir))
                        continue;

                    int maxDist = (dir.x != 0) ? Mathf.Max(1, W - 2) : Mathf.Max(1, H - 2);
                    for (int dist = 1; dist <= maxDist; dist++)
                    {
                        Vector2Int newOrigin = tempOrigins[i] + dir * dist;

                        if (!CanBfsPieceFit(level, pieceOffsets, i, newOrigin, tempOrigins, tempExited, isWalkable, W, H))
                            break;

                        Array.Copy(tempOrigins, nextOrigins, n);
                        Array.Copy(tempExited, nextExited, n);
                        Array.Copy(tempPeeled, nextPeeled, n);
                        nextOrigins[i] = newOrigin;

                        if (!isBarrier && CanPieceExitAnywhereImmediate(level, pieceData, newOrigin, nextOrigins, tempExited, effectiveColor, destroyEvents, restriction))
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
                            output.Add(new ProductionTransition
                            {
                                nextKey = exitKey,
                                pieceIndex = (byte)i,
                                moveKind = slideExitKind,
                                dirX = (sbyte)dir.x,
                                dirY = (sbyte)dir.y,
                                slideDist = (byte)dist
                            });
                            // Runtime exits as soon as the drag reaches an aligned cell, so the slide cannot continue past it.
                            break;
                        }
                        else
                        {
                            ApplyBfsAutoExitClosure(level, n, nextOrigins, nextExited, nextPeeled);
                            StateKey slideKey = PackBfsKey(n, nextOrigins, nextExited, nextPeeled);
                            output.Add(new ProductionTransition
                            {
                                nextKey = slideKey,
                                pieceIndex = (byte)i,
                                moveKind = BfsMoveKind.Slide,
                                dirX = (sbyte)dir.x,
                                dirY = (sbyte)dir.y,
                                slideDist = (byte)dist
                            });
                        }
                    }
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
            if (activeProfile != null) activeProfile.bfsCalls++;
            var bfsTimer = System.Diagnostics.Stopwatch.StartNew();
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
                result.elapsedMs = bfsTimer.Elapsed.TotalMilliseconds;
                return result;
            }

            if (!ValidateInitialBoard(level, out string invalidReason))
            {
                parkedSearch = null;
                result.stopReason = BfsStopReason.InvalidInitialState;
                result.discoveredStates = 0;
                result.elapsedMs = bfsTimer.Elapsed.TotalMilliseconds;
                Debug.LogWarning("LegoLevelGenerator: невалідна початкова дошка — " + invalidReason);
                return result;
            }

            int n = level.pieces != null ? level.pieces.Count : 0;
            if (n > 16)
            {
                parkedSearch = null;
                result.stopReason = BfsStopReason.InvalidInitialState;
                result.discoveredStates = 0;
                result.elapsedMs = bfsTimer.Elapsed.TotalMilliseconds;
                return result;
            }

            int W = level.gridWidth;
            int H = level.gridHeight;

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

            var bfsCtx = new BfsSearchContext(level);
            ApplyBfsAutoExitClosureFast(bfsCtx, currentOrigins, currentExited, currentPeeled);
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
                result.elapsedMs = bfsTimer.Elapsed.TotalMilliseconds;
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

            Vector2Int[] tempOrigins = new Vector2Int[n];
            bool[] tempExited = new bool[n];
            bool[] tempPeeled = new bool[n];
            Vector2Int[] nextOrigins = new Vector2Int[n];
            bool[] nextExited = new bool[n];
            bool[] nextPeeled = new bool[n];
            List<ProductionTransition> transitions = new List<ProductionTransition>(64);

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
                    result.elapsedMs = bfsTimer.Elapsed.TotalMilliseconds;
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
                    result.elapsedMs = bfsTimer.Elapsed.TotalMilliseconds;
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
                    result.elapsedMs = bfsTimer.Elapsed.TotalMilliseconds;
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
                    result.elapsedMs = bfsTimer.Elapsed.TotalMilliseconds;
                    return StampVerifiedBoard(result, level, treatBarriersAsStatic);
                }

                ExpandBfsStateSuccessors(
                    bfsCtx, treatBarriersAsStatic,
                    tempOrigins, tempExited, tempPeeled,
                    nextOrigins, nextExited, nextPeeled,
                    transitions);

                for (int tIdx = 0; tIdx < transitions.Count; tIdx++)
                {
                    var tr = transitions[tIdx];
                    if (visited.Add(tr.nextKey))
                    {
                        int nextIdx = statePool.Count;
                        statePool.Add(new BfsState
                        {
                            key = tr.nextKey,
                            moves = state.moves + 1,
                            parentIndex = stateIdx,
                            pieceIndex = tr.pieceIndex,
                            moveKind = tr.moveKind,
                            dirX = tr.dirX,
                            dirY = tr.dirY,
                            slideDist = tr.slideDist
                        });
                        frontier.Enqueue(nextIdx);
                    }
                }
            }

            if (!result.isSolvable && result.stopReason == BfsStopReason.Unknown)
                result.stopReason = BfsStopReason.NoSolution;
            parkedSearch = null;
            result.discoveredStates = statePool.Count;
            result.rootInitializations = rootInitializations;
            result.elapsedMs = bfsTimer.Elapsed.TotalMilliseconds;
            return result;
        }

        /// <summary>
        /// Exact unoptimized baseline FIFO BFS kept solely for Phase 1 equivalence testing and benchmarking.
        /// Does not touch parkedSearch.
        /// </summary>
        internal static SolverResult SolveLevelBFSBaselineUnoptimizedForBenchmark(
            LevelData level,
            int maxStates = 60000,
            Vector2Int[] targetGateOrigins = null,
            bool treatBarriersAsStatic = false)
        {
            var result = new SolverResult
            {
                isSolvable = false,
                optimalMoves = 0,
                solutionTrace = new List<string>(),
                exploredStates = 0,
                stopReason = BfsStopReason.Unknown
            };

            if (level == null || !ValidateInitialBoard(level, out _))
            {
                result.stopReason = BfsStopReason.InvalidInitialState;
                return result;
            }

            int n = level.pieces != null ? level.pieces.Count : 0;
            if (n > 16)
            {
                result.stopReason = BfsStopReason.InvalidInitialState;
                return result;
            }

            int W = level.gridWidth;
            int H = level.gridHeight;
            bool[,] isWalkable = new bool[W, H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    isWalkable[x, y] = (level.GetCell(x, y).cellType == CellType.Walkable);

            List<Vector2Int>[] pieceOffsets = new List<Vector2Int>[n];
            for (int i = 0; i < n; i++)
            {
                var p = level.pieces[i];
                pieceOffsets[i] = p.shape != null
                    ? p.GetOrientedOffsets()
                    : new List<Vector2Int> { Vector2Int.zero };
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
            if (AllRequiredPiecesExited(n, mustExit, currentExited))
            {
                result.isSolvable = true;
                result.optimalMoves = 0;
                result.solutionTrace = new List<string>();
                result.stopReason = BfsStopReason.OptimalVerified;
                result.discoveredStates = 1;
                result.rootInitializations = 1;
                return StampVerifiedBoard(result, level, treatBarriersAsStatic);
            }

            int poolCapacity = Mathf.Max(16, Mathf.Min(maxStates, HighTargetEscalateBfsStates));
            var statePool = new List<BfsState>(poolCapacity);
            var frontier = new Queue<int>(poolCapacity);
            var visited = new HashSet<StateKey>(poolCapacity);
            statePool.Add(new BfsState
            {
                key = initialKey,
                moves = 0,
                parentIndex = -1,
                moveKind = BfsMoveKind.Start
            });
            visited.Add(initialKey);
            frontier.Enqueue(0);
            result.rootInitializations = 1;

            var tempOrigins = new Vector2Int[n];
            var tempExited = new bool[n];
            var tempPeeled = new bool[n];
            var nextOrigins = new Vector2Int[n];
            var nextExited = new bool[n];
            var nextPeeled = new bool[n];
            var transitions = new List<ProductionTransition>(64);

            while (frontier.Count > 0)
            {
                if (activeSolveCancelled
                    || (activeSolveWatch != null && activeSolveWatch.Elapsed.TotalSeconds >= activeSolveDeadline))
                {
                    result.isSolvable = false;
                    result.stopReason = activeSolveCancelled
                        ? BfsStopReason.Cancelled
                        : BfsStopReason.TimeBudgetExceeded;
                    result.discoveredStates = statePool.Count;
                    return result;
                }
                if (result.exploredStates >= maxStates)
                {
                    result.isSolvable = false;
                    result.stopReason = BfsStopReason.StateLimitReached;
                    result.discoveredStates = statePool.Count;
                    return result;
                }

                int stateIdx = frontier.Dequeue();
                var state = statePool[stateIdx];
                result.exploredStates++;
                UnpackBfsKey(state.key, n, tempOrigins, tempExited, tempPeeled);

                if (AllRequiredPiecesExited(n, mustExit, tempExited))
                {
                    result.optimalMoves = state.moves;
                    result.discoveredStates = statePool.Count;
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

                ExpandBfsStateSuccessors(
                    level, n, W, H, pieceOffsets, isWalkable, treatBarriersAsStatic,
                    tempOrigins, tempExited, tempPeeled,
                    nextOrigins, nextExited, nextPeeled,
                    transitions);

                for (int tIdx = 0; tIdx < transitions.Count; tIdx++)
                {
                    var tr = transitions[tIdx];
                    if (visited.Add(tr.nextKey))
                    {
                        int nextIdx = statePool.Count;
                        statePool.Add(new BfsState
                        {
                            key = tr.nextKey,
                            moves = state.moves + 1,
                            parentIndex = stateIdx,
                            pieceIndex = tr.pieceIndex,
                            moveKind = tr.moveKind,
                            dirX = tr.dirX,
                            dirY = tr.dirY,
                            slideDist = tr.slideDist
                        });
                        frontier.Enqueue(nextIdx);
                    }
                }
            }

            result.stopReason = BfsStopReason.NoSolution;
            result.discoveredStates = statePool.Count;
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
            bool preferBulkier,
            bool balancedCompact = false)
        {
            if (pool == null || pool.Count == 0) return null;
            if (pool.Count == 1 || rng == null) return pool[0];

            int total = 0;
            int[] weights = new int[pool.Count];
            for (int i = 0; i < pool.Count; i++)
            {
                int cells = pool[i].localOccupiedCells != null ? pool[i].localOccupiedCells.Count : 1;
                cells = Mathf.Max(1, cells);
                if (balancedCompact)
                    weights[i] = cells <= 1 ? 1 : (cells <= 2 ? 4 : 3);
                // 1x1 залишаємо рідкісним, коли є інші форми — інакше рівні «розсипаються».
                else if (preferBulkier)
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

        internal static string DescribeRequestedShapeFlags(GenerationSettings settings)
        {
            if (settings == null) return "none";
            var enabled = new List<string>();
            if (settings.useShape1x1) enabled.Add("1x1");
            if (settings.useShape1x2) enabled.Add("1x2");
            if (settings.useShape1x3) enabled.Add("1x3");
            if (settings.useShape2x2) enabled.Add("2x2");
            if (settings.useShapeL) enabled.Add("L");
            if (settings.useShapeL2x2) enabled.Add("L2x2");
            if (settings.useShapeT3x2) enabled.Add("T3x2");
            if (settings.useShapeCross3x3) enabled.Add("Cross3x3");
            return enabled.Count > 0
                ? $"enabled=[{string.Join(", ", enabled)}], allowShapeFallbackToAll={settings.allowShapeFallbackToAll}"
                : $"enabled=[], allowShapeFallbackToAll={settings.allowShapeFallbackToAll}";
        }

        internal static List<string> GetSelectedShapeIds(LevelData level)
        {
            var ids = new List<string>();
            if (level?.pieces == null) return ids;
            for (int i = 0; i < level.pieces.Count; i++)
            {
                var p = level.pieces[i];
                if (p?.shape == null) continue;
                string id = string.IsNullOrEmpty(p.shape.shapeId) ? p.shape.name : p.shape.shapeId;
                if (!string.IsNullOrEmpty(id) && !ids.Contains(id))
                    ids.Add(id);
            }
            return ids;
        }

        internal static bool ValidatePiecesBelongToShapePool(
            LevelData level,
            IList<LegoShapeDefinition> allowedPool,
            out string error)
        {
            error = null;
            if (level?.pieces == null) return true;
            if (allowedPool == null || allowedPool.Count == 0)
            {
                error = "allowed shape pool is empty";
                return false;
            }
            var allowedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < allowedPool.Count; i++)
            {
                var s = allowedPool[i];
                if (s == null) continue;
                if (!string.IsNullOrEmpty(s.shapeId)) allowedIds.Add(s.shapeId);
                if (!string.IsNullOrEmpty(s.name)) allowedIds.Add(s.name);
            }
            for (int i = 0; i < level.pieces.Count; i++)
            {
                var p = level.pieces[i];
                if (p == null) continue;
                if (p.shape == null)
                {
                    error = $"piece {p.pieceId} has null shape";
                    return false;
                }
                bool match = false;
                for (int a = 0; a < allowedPool.Count; a++)
                {
                    if (ReferenceEquals(allowedPool[a], p.shape)) { match = true; break; }
                }
                if (!match)
                {
                    string id = string.IsNullOrEmpty(p.shape.shapeId) ? p.shape.name : p.shape.shapeId;
                    if (!allowedIds.Contains(id))
                    {
                        error = $"piece {p.pieceId} uses disallowed shape '{id}'";
                        return false;
                    }
                }
            }
            return true;
        }

        private static bool ShapeMatchesSettings(LegoShapeDefinition shape, GenerationSettings settings)
        {
            if (shape == null || settings == null) return false;
            string name = (string.IsNullOrEmpty(shape.shapeId) ? shape.name : shape.shapeId).ToLowerInvariant();
            int cellCount = shape.localOccupiedCells != null ? shape.localOccupiedCells.Count : 0;
            bool is1x2Bounds = (shape.bounds.x == 2 && shape.bounds.y == 1) || (shape.bounds.x == 1 && shape.bounds.y == 2);
            bool is1x3Bounds = (shape.bounds.x == 3 && shape.bounds.y == 1) || (shape.bounds.x == 1 && shape.bounds.y == 3);

            if (settings.useShape1x1 && (name.Contains("1x1") || cellCount == 1))
                return true;
            if (settings.useShape1x2 && (name.Contains("1x2") || (is1x2Bounds && cellCount == 2)))
                return true;
            if (settings.useShape1x3 && (name.Contains("1x3") || (is1x3Bounds && cellCount == 3)))
                return true;
            if (settings.useShape2x2 && (name.Contains("2x2") && !name.Contains("l") && cellCount == 4))
                return true;
            if (settings.useShapeL && (name.Contains("shape_l") && !name.Contains("2x2")))
                return true;
            if (settings.useShapeL2x2 && name.Contains("l_2x2"))
                return true;
            if (settings.useShapeT3x2 && name.Contains("t_3x2"))
                return true;
            if (settings.useShapeCross3x3 && name.Contains("cross"))
                return true;
            return false;
        }

        internal static List<LegoShapeDefinition> LoadShapesMatchingSettings(
            GenerationSettings settings,
            out string configError,
            bool allowExplicitFallback = false,
            IList<LegoShapeDefinition> availableShapes = null)
        {
            configError = null;
            List<LegoShapeDefinition> allShapes;
            if (availableShapes != null)
            {
                allShapes = new List<LegoShapeDefinition>(availableShapes.Count);
                for (int i = 0; i < availableShapes.Count; i++)
                    if (availableShapes[i] != null) allShapes.Add(availableShapes[i]);
            }
            else
            {
                allShapes = new List<LegoShapeDefinition>();
                string[] guids = AssetDatabase.FindAssets("t:LegoShapeDefinition");
                foreach (var guid in guids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    var shape = AssetDatabase.LoadAssetAtPath<LegoShapeDefinition>(path);
                    if (shape != null) allShapes.Add(shape);
                }
            }

            List<LegoShapeDefinition> result = new List<LegoShapeDefinition>();
            for (int i = 0; i < allShapes.Count; i++)
            {
                if (ShapeMatchesSettings(allShapes[i], settings) && !result.Contains(allShapes[i]))
                    result.Add(allShapes[i]);
            }

            if (result.Count == 0)
            {
                bool explicitFallback = allowExplicitFallback || (settings != null && settings.allowShapeFallbackToAll);
                if (explicitFallback && allShapes.Count > 0)
                {
                    Debug.LogWarning(
                        $"LegoLevelGenerator: явний fallback форм активовано для {DescribeRequestedShapeFlags(settings)} — завантажено всі {allShapes.Count} форм.");
                    return allShapes;
                }

                configError =
                    $"Помилка конфігурації форм: порожній пул LegoShapeDefinition для прапорців ({DescribeRequestedShapeFlags(settings)}). " +
                    "Увімкніть хоча б одну підтримувану форму або явно увімкніть allowShapeFallbackToAll.";
            }

            return result;
        }

        private static List<LegoShapeDefinition> LoadShapesMatchingSettings(GenerationSettings settings)
        {
            return LoadShapesMatchingSettings(settings, out _, allowExplicitFallback: false, availableShapes: null);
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
