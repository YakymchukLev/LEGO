#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using LegoPuzzle.Data;

namespace LegoPuzzle.Editor
{
    /// <summary>
    /// Repeatable Phase 1 benchmark comparing unoptimized baseline FIFO BFS vs optimized
    /// BfsSearchContext FIFO BFS for exact behavioral equivalence and performance.
    /// </summary>
    public static class LegoGeneratorBfsBenchmark
    {
        private const int WarmupRuns = 1;
        private const int MeasuredRuns = 5;

        private static readonly MethodInfo GetAllocBytesMethod =
            typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread", BindingFlags.Public | BindingFlags.Static);

        private sealed class Fixture
        {
            public string name;
            public LevelData level;
            public int maxStates;
        }

        private sealed class BenchStats
        {
            public double medianMs;
            public long medianAllocBytes; // -1 when API unavailable
            public int exploredStates;
            public int optimalMoves;
            public LegoLevelGenerator.BfsStopReason stopReason;
            public string boardFingerprint;
            public string traceJoined;
            public bool isSolvable;
            public int invocations;
        }

        [MenuItem("Tools/LEGO Level Generator/Бенчмарк BFS (Phase 1 Before-After)")]
        public static void RunPhase1BenchmarkFromMenu()
        {
            RunPhase1Benchmark();
        }

        public static void RunPhase1Benchmark()
        {
            var fixtures = BuildFixtures();
            var sb = new StringBuilder();
            sb.AppendLine("# Phase 1 BFS Benchmark (Before vs After)");
            sb.AppendLine($"WarmupRuns={WarmupRuns}, MeasuredRuns={MeasuredRuns}, AllocApiAvailable={(GetAllocBytesMethod != null)}");
            sb.AppendLine();
            sb.AppendLine("| Fixture | Metric | Before | After | Speedup |");
            sb.AppendLine("|---|---|---:|---:|---:|");

            bool allEquivalent = true;
            try
            {
                for (int i = 0; i < fixtures.Count; i++)
                {
                    Fixture f = fixtures[i];
                    EditorUtility.DisplayProgressBar(
                        "Phase 1 BFS Benchmark",
                        $"[{i + 1}/{fixtures.Count}] {f.name}",
                        (float)i / Mathf.Max(1, fixtures.Count + 2));

                    BenchStats before = Measure(f.level, f.maxStates, useOptimized: false);
                    BenchStats after = Measure(f.level, f.maxStates, useOptimized: true);

                    bool eq = before.stopReason == after.stopReason
                              && before.optimalMoves == after.optimalMoves
                              && before.exploredStates == after.exploredStates
                              && before.isSolvable == after.isSolvable
                              && before.boardFingerprint == after.boardFingerprint
                              && before.traceJoined == after.traceJoined;
                    if (!eq) allEquivalent = false;

                    string speedup = after.medianMs > 0.0001
                        ? $"{(before.medianMs / after.medianMs):0.00}x"
                        : "n/a";
                    string beforeAlloc = before.medianAllocBytes >= 0 ? before.medianAllocBytes.ToString() : "n/a";
                    string afterAlloc = after.medianAllocBytes >= 0 ? after.medianAllocBytes.ToString() : "n/a";
                    string allocRatio = (before.medianAllocBytes >= 0 && after.medianAllocBytes > 0)
                        ? $"{(before.medianAllocBytes / (double)after.medianAllocBytes):0.00}x"
                        : "n/a";

                    sb.AppendLine($"| {f.name} | BFS elapsed ms (median) | {before.medianMs:0.00} | {after.medianMs:0.00} | {speedup} |");
                    sb.AppendLine($"| {f.name} | GC allocated bytes (median) | {beforeAlloc} | {afterAlloc} | {allocRatio} |");
                    sb.AppendLine($"| {f.name} | Explored states | {before.exploredStates} | {after.exploredStates} | {(before.exploredStates == after.exploredStates ? "EQUAL" : "DIFF")} |");
                    sb.AppendLine($"| {f.name} | Optimal moves | {before.optimalMoves} | {after.optimalMoves} | {(before.optimalMoves == after.optimalMoves ? "EQUAL" : "DIFF")} |");
                    sb.AppendLine($"| {f.name} | Stop reason | {before.stopReason} | {after.stopReason} | {(before.stopReason == after.stopReason ? "EQUAL" : "DIFF")} |");
                    sb.AppendLine($"| {f.name} | BFS invocations (measured) | {before.invocations} | {after.invocations} | — |");
                    sb.AppendLine($"| {f.name} | Equivalence | — | — | {(eq ? "IDENTICAL" : "MISMATCH")} |");

                    string line = $"BFS_BENCH [{f.name}] eq={eq} before={before.medianMs:0.00}ms/{beforeAlloc}B after={after.medianMs:0.00}ms/{afterAlloc}B speedup={speedup} stop={after.stopReason} moves={after.optimalMoves} explored={after.exploredStates}";
                    if (eq) UnityEngine.Debug.Log(line);
                    else UnityEngine.Debug.LogError(line + $" (traceEqual={before.traceJoined == after.traceJoined}, fpEqual={before.boardFingerprint == after.boardFingerprint})");
                }

                // Small fixed-seed representative generation check (25s budget unchanged).
                sb.AppendLine();
                sb.AppendLine("## Representative Generation Budget Check (unchanged 25s budget)");
                int[] seeds = { 101, 202 };
                for (int si = 0; si < seeds.Length; si++)
                {
                    int seed = seeds[si];
                    EditorUtility.DisplayProgressBar(
                        "Phase 1 BFS Benchmark",
                        $"Custom 30 generation check (seed={seed})",
                        (float)(fixtures.Count + si) / Mathf.Max(1, fixtures.Count + 2));

                    var settings = LegoGeneratorHighTargetIntegrationTests.BuildSettings(
                        30, seed, 8, LegoGeneratorHighTargetIntegrationTests.ConfigProfile.HVOnly);
                    var genSw = Stopwatch.StartNew();
                    var res = LegoLevelGenerator.GenerateLevel(settings, null, 25f);
                    genSw.Stop();
                    var d = res.diagnostics ?? new LegoLevelGenerator.GenerationDiagnosticsSnapshot();
                    string genLine =
                        $"- seed={seed}: elapsed={genSw.Elapsed.TotalSeconds:0.00}s success={res.success} draft={res.isDraft} " +
                        $"finalMoves={res.solverResult.optimalMoves} attempts={d.buildAttempts} innerRetries={d.internalRetries} " +
                        $"saved={d.verifiedCandidatesSaved} candBFS(1st/esc)={d.candidateBfsFirstPasses}/{d.candidateBfsEscalations} " +
                        $"BFS(V/N/L/T)={d.bfsVerifiedCount}/{d.bfsNoSolutionCount}/{d.bfsStateLimitReachedCount}/{d.bfsTimeBudgetExceededCount} " +
                        $"refineStarted={d.refinementStarted} movesBeforeAfter={d.movesBeforeRefinement}->{d.movesAfterRefinement} " +
                        $"empty={d.finalEmptyCellPct}% nearGate={d.finalNearGateCount} err={res.errorMessage}";
                    sb.AppendLine(genLine);
                    UnityEngine.Debug.Log("BFS_BENCH_GEN " + genLine);
                    if (res.levelData != null)
                        UnityEngine.Object.DestroyImmediate(res.levelData);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                for (int i = 0; i < fixtures.Count; i++)
                {
                    if (fixtures[i].level != null)
                        UnityEngine.Object.DestroyImmediate(fixtures[i].level);
                }
            }

            sb.AppendLine();
            sb.AppendLine($"ALL_EQUIVALENT={allEquivalent}");
            Directory.CreateDirectory("Temp");
            string outPath = "Temp/bfs-phase1-benchmark.txt";
            File.WriteAllText(outPath, sb.ToString());
            UnityEngine.Debug.Log($"LegoGeneratorBfsBenchmark wrote {outPath} ALL_EQUIVALENT={allEquivalent}");
        }

        private static BenchStats Measure(LevelData level, int maxStates, bool useOptimized)
        {
            for (int w = 0; w < WarmupRuns; w++)
            {
                LegoLevelGenerator.ClearParkedSearchForTests();
                if (useOptimized)
                    LegoLevelGenerator.SolveLevelBFS(level, maxStates, null, false, false);
                else
                    LegoLevelGenerator.SolveLevelBFSBaselineUnoptimizedForBenchmark(level, maxStates, null, false);
            }

            var times = new double[MeasuredRuns];
            var allocs = new long[MeasuredRuns];
            LegoLevelGenerator.SolverResult last = default;

            for (int r = 0; r < MeasuredRuns; r++)
            {
                LegoLevelGenerator.ClearParkedSearchForTests();
                long allocBefore = GetAllocatedBytes();
                var sw = Stopwatch.StartNew();
                last = useOptimized
                    ? LegoLevelGenerator.SolveLevelBFS(level, maxStates, null, false, false)
                    : LegoLevelGenerator.SolveLevelBFSBaselineUnoptimizedForBenchmark(level, maxStates, null, false);
                sw.Stop();
                long allocAfter = GetAllocatedBytes();

                times[r] = sw.Elapsed.TotalMilliseconds;
                allocs[r] = (allocBefore >= 0 && allocAfter >= 0) ? Math.Max(0, allocAfter - allocBefore) : -1;
            }

            Array.Sort(times);
            Array.Sort(allocs);
            return new BenchStats
            {
                medianMs = times[times.Length / 2],
                medianAllocBytes = allocs[allocs.Length / 2],
                exploredStates = last.exploredStates,
                optimalMoves = last.optimalMoves,
                stopReason = last.stopReason,
                boardFingerprint = last.boardFingerprint,
                traceJoined = last.solutionTrace != null ? string.Join(" || ", last.solutionTrace) : "",
                isSolvable = last.isSolvable,
                invocations = MeasuredRuns
            };
        }

        private static long GetAllocatedBytes()
        {
            if (GetAllocBytesMethod == null) return -1;
            try
            {
                return (long)GetAllocBytesMethod.Invoke(null, null);
            }
            catch
            {
                return -1;
            }
        }

        private static LegoShapeDefinition MakeShape(string id, int bx, int by, List<Vector2Int> cells)
        {
            var s = ScriptableObject.CreateInstance<LegoShapeDefinition>();
            s.name = id;
            s.shapeId = id;
            s.bounds = new Vector2Int(bx, by);
            s.localOccupiedCells = cells;
            return s;
        }

        private static LevelData MakeBoardBase(int w, int h)
        {
            var level = ScriptableObject.CreateInstance<LevelData>();
            level.gridWidth = w;
            level.gridHeight = h;
            level.EnsureGridCapacity();
            level.pieces = new List<LegoPieceData>();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool border = x == 0 || y == 0 || x == w - 1 || y == h - 1;
                    level.SetCell(x, y, new CellData(new Vector2Int(x, y), border ? CellType.Empty : CellType.Walkable));
                }
            }
            return level;
        }

        private static void SetGate(LevelData level, int x, int y, ExitDirection dir, BlockColorType color, int freeze = 0)
        {
            level.SetCell(x, y, new CellData(new Vector2Int(x, y), CellType.ExitGate)
            {
                exitDirection = dir,
                gateColorType = color,
                freezeCount = freeze
            });
        }

        private static List<Fixture> BuildFixtures()
        {
            var s1x1 = MakeShape("bench_1x1", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var s1x2 = MakeShape("bench_1x2", 1, 2, new List<Vector2Int> { Vector2Int.zero, Vector2Int.up });
            var sL = MakeShape("bench_L", 2, 2, new List<Vector2Int> { Vector2Int.zero, Vector2Int.up, Vector2Int.right });

            // 1. 8-piece board (HVOnly, capped at 5000 states for repeatable timing)
            LevelData b8 = MakeBoardBase(8, 12);
            SetGate(b8, 2, 0, ExitDirection.Down, BlockColorType.Red);
            SetGate(b8, 4, 0, ExitDirection.Down, BlockColorType.Yellow);
            SetGate(b8, 0, 3, ExitDirection.Left, BlockColorType.Blue);
            SetGate(b8, 7, 5, ExitDirection.Right, BlockColorType.Red);
            SetGate(b8, 3, 11, ExitDirection.Up, BlockColorType.Yellow);
            SetGate(b8, 5, 11, ExitDirection.Up, BlockColorType.Blue);
            SetGate(b8, 0, 7, ExitDirection.Left, BlockColorType.Red);
            SetGate(b8, 7, 8, ExitDirection.Right, BlockColorType.Yellow);
            b8.SetCell(3, 5, new CellData(new Vector2Int(3, 5), CellType.Obstacle));
            b8.SetCell(4, 6, new CellData(new Vector2Int(4, 6), CellType.Obstacle));
            b8.pieces.Add(new LegoPieceData { pieceId = "P1", shape = s1x1, originPosition = new Vector2Int(2, 4), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.VerticalOnly, isRequiredForWin = true });
            b8.pieces.Add(new LegoPieceData { pieceId = "P2", shape = s1x1, originPosition = new Vector2Int(4, 3), colorType = BlockColorType.Yellow, moveRestriction = MoveRestriction.VerticalOnly, isRequiredForWin = true });
            b8.pieces.Add(new LegoPieceData { pieceId = "P3", shape = s1x1, originPosition = new Vector2Int(5, 3), colorType = BlockColorType.Blue, moveRestriction = MoveRestriction.HorizontalOnly, isRequiredForWin = true });
            b8.pieces.Add(new LegoPieceData { pieceId = "P4", shape = s1x1, originPosition = new Vector2Int(1, 5), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.HorizontalOnly, isRequiredForWin = true });
            b8.pieces.Add(new LegoPieceData { pieceId = "P5", shape = s1x1, originPosition = new Vector2Int(3, 7), colorType = BlockColorType.Yellow, moveRestriction = MoveRestriction.VerticalOnly, isRequiredForWin = true });
            b8.pieces.Add(new LegoPieceData { pieceId = "P6", shape = s1x1, originPosition = new Vector2Int(5, 8), colorType = BlockColorType.Blue, moveRestriction = MoveRestriction.VerticalOnly, isRequiredForWin = true });
            b8.pieces.Add(new LegoPieceData { pieceId = "P7", shape = s1x1, originPosition = new Vector2Int(4, 7), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.HorizontalOnly, isRequiredForWin = true });
            b8.pieces.Add(new LegoPieceData { pieceId = "P8", shape = s1x1, originPosition = new Vector2Int(2, 8), colorType = BlockColorType.Yellow, moveRestriction = MoveRestriction.HorizontalOnly, isRequiredForWin = true });

            // 2. 10-piece board (capped at 4000 states)
            LevelData b10 = MakeBoardBase(8, 12);
            SetGate(b10, 2, 0, ExitDirection.Down, BlockColorType.Red);
            SetGate(b10, 5, 0, ExitDirection.Down, BlockColorType.Yellow);
            SetGate(b10, 0, 2, ExitDirection.Left, BlockColorType.Blue);
            SetGate(b10, 7, 4, ExitDirection.Right, BlockColorType.Red);
            SetGate(b10, 3, 11, ExitDirection.Up, BlockColorType.Yellow);
            SetGate(b10, 6, 11, ExitDirection.Up, BlockColorType.Blue);
            SetGate(b10, 0, 6, ExitDirection.Left, BlockColorType.Red);
            SetGate(b10, 7, 7, ExitDirection.Right, BlockColorType.Yellow);
            SetGate(b10, 0, 9, ExitDirection.Left, BlockColorType.Blue);
            SetGate(b10, 4, 11, ExitDirection.Up, BlockColorType.Red);
            b10.SetCell(3, 5, new CellData(new Vector2Int(3, 5), CellType.Obstacle));
            b10.pieces.Add(new LegoPieceData { pieceId = "P1", shape = s1x1, originPosition = new Vector2Int(2, 3), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.VerticalOnly, isRequiredForWin = true });
            b10.pieces.Add(new LegoPieceData { pieceId = "P2", shape = s1x1, originPosition = new Vector2Int(5, 4), colorType = BlockColorType.Yellow, moveRestriction = MoveRestriction.VerticalOnly, isRequiredForWin = true });
            b10.pieces.Add(new LegoPieceData { pieceId = "P3", shape = s1x1, originPosition = new Vector2Int(3, 2), colorType = BlockColorType.Blue, moveRestriction = MoveRestriction.HorizontalOnly, isRequiredForWin = true });
            b10.pieces.Add(new LegoPieceData { pieceId = "P4", shape = s1x1, originPosition = new Vector2Int(2, 4), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.HorizontalOnly, isRequiredForWin = true });
            b10.pieces.Add(new LegoPieceData { pieceId = "P5", shape = s1x1, originPosition = new Vector2Int(3, 7), colorType = BlockColorType.Yellow, moveRestriction = MoveRestriction.VerticalOnly, isRequiredForWin = true });
            b10.pieces.Add(new LegoPieceData { pieceId = "P6", shape = s1x1, originPosition = new Vector2Int(6, 7), colorType = BlockColorType.Blue, moveRestriction = MoveRestriction.VerticalOnly, isRequiredForWin = true });
            b10.pieces.Add(new LegoPieceData { pieceId = "P7", shape = s1x1, originPosition = new Vector2Int(4, 6), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.HorizontalOnly, isRequiredForWin = true });
            b10.pieces.Add(new LegoPieceData { pieceId = "P8", shape = s1x1, originPosition = new Vector2Int(2, 7), colorType = BlockColorType.Yellow, moveRestriction = MoveRestriction.HorizontalOnly, isRequiredForWin = true });
            b10.pieces.Add(new LegoPieceData { pieceId = "P9", shape = s1x1, originPosition = new Vector2Int(5, 9), colorType = BlockColorType.Blue, moveRestriction = MoveRestriction.HorizontalOnly, isRequiredForWin = true });
            b10.pieces.Add(new LegoPieceData { pieceId = "P10", shape = s1x1, originPosition = new Vector2Int(4, 8), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.VerticalOnly, isRequiredForWin = true });

            // 3. Non-rectangular L-shape board
            LevelData bL = MakeBoardBase(7, 9);
            SetGate(bL, 2, 0, ExitDirection.Down, BlockColorType.Red);
            SetGate(bL, 3, 0, ExitDirection.Down, BlockColorType.Red);
            SetGate(bL, 5, 8, ExitDirection.Up, BlockColorType.Blue);
            bL.SetCell(2, 3, new CellData(new Vector2Int(2, 3), CellType.Obstacle));
            bL.pieces.Add(new LegoPieceData { pieceId = "L1", shape = sL, originPosition = new Vector2Int(2, 5), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.Free, isRequiredForWin = true });
            bL.pieces.Add(new LegoPieceData { pieceId = "P2", shape = s1x2, originPosition = new Vector2Int(4, 4), colorType = BlockColorType.Blue, moveRestriction = MoveRestriction.Free, isRequiredForWin = true });

            // 4. Multi-piece board with automatic exits
            LevelData bAuto = MakeBoardBase(7, 8);
            SetGate(bAuto, 2, 0, ExitDirection.Down, BlockColorType.Red);
            SetGate(bAuto, 4, 0, ExitDirection.Down, BlockColorType.Red);
            bAuto.pieces.Add(new LegoPieceData { pieceId = "A1", shape = s1x1, originPosition = new Vector2Int(2, 4), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.Free, isRequiredForWin = true });
            bAuto.pieces.Add(new LegoPieceData { pieceId = "A2", shape = s1x1, originPosition = new Vector2Int(4, 1), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.Free, isRequiredForWin = true });
            bAuto.pieces.Add(new LegoPieceData { pieceId = "A3", shape = s1x1, originPosition = new Vector2Int(2, 2), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.Free, isRequiredForWin = true });

            // 5. Optional mechanics board (double block + frozen piece + frozen gate + movable barrier)
            LevelData bMech = MakeBoardBase(7, 8);
            SetGate(bMech, 2, 0, ExitDirection.Down, BlockColorType.Red);
            SetGate(bMech, 4, 0, ExitDirection.Down, BlockColorType.Blue, freeze: 1);
            bMech.pieces.Add(new LegoPieceData { pieceId = "M1", shape = s1x1, originPosition = new Vector2Int(2, 4), colorType = BlockColorType.Red, isDoubleBlock = true, innerColorType = BlockColorType.Blue, isRequiredForWin = true });
            bMech.pieces.Add(new LegoPieceData { pieceId = "M2", shape = s1x1, originPosition = new Vector2Int(4, 4), colorType = BlockColorType.Blue, freezeCount = 1, isRequiredForWin = true });
            bMech.pieces.Add(new LegoPieceData { pieceId = "B1", shape = s1x1, originPosition = new Vector2Int(2, 2), colorType = BlockColorType.Red, isMovableBarrier = true, isRequiredForWin = false });

            return new List<Fixture>
            {
                new Fixture { name = "8-piece HVOnly", level = b8, maxStates = 5000 },
                new Fixture { name = "10-piece HVOnly", level = b10, maxStates = 4000 },
                new Fixture { name = "Non-rect L-shape", level = bL, maxStates = 15000 },
                new Fixture { name = "Multi-piece AutoExit", level = bAuto, maxStates = 15000 },
                new Fixture { name = "Optional Mechanics", level = bMech, maxStates = 20000 }
            };
        }
    }
}
#endif
