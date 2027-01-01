#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using LegoPuzzle.Data;

namespace LegoPuzzle.Editor
{
    /// <summary>
    /// Separate integration test suite for Custom high-target generation (30 / 40 / 50).
    /// Intentionally isolated from LegoGeneratorRepairTests.RunAll() because real high-target
    /// generation takes seconds to minutes per run.
    /// </summary>
    public static class LegoGeneratorHighTargetIntegrationTests
    {
        public static readonly int[] Targets = { 30, 40, 50 };
        public static readonly int[] Seeds = { 101, 202, 303, 404, 505, 1379, 2026 };
        public static readonly int[] PieceCounts = { 6, 8, 10 };

        public enum ConfigProfile
        {
            FreeOnly = 0,
            MixedFreeHV = 1,
            HVOnly = 2,
            NoOptionalMechanics = 3,
            SelectedOptionalMechanics = 4
        }

        public sealed class IntegrationRunRecord
        {
            public string label;
            public int target;
            public int seed;
            public int pieces;
            public ConfigProfile profile;
            public string userSettings;
            public string effectiveSettings;
            public int outerAttemptsStarted;
            public int buildAttempts;
            public int internalRetries;
            public int layoutsConstructed;
            public int layoutsRejectedBeforeBfs;
            public int bfsCalls;
            public int reverseWitnessValidCount;
            public int reverseWitnessFailureCount;
            public bool finalWitnessValid;
            public bool finalWitnessInvalidatedByRefinement;
            public int solverWitnessMismatchCount;
            public int bfsVerified;
            public int bfsNoSolution;
            public int bfsStateLimitReached;
            public int bfsTimeBudgetExceeded;
            public int bfsCancelled;
            public int bfsInvalidInitial;
            public int bfsOptimalityUnproven;
            public int candidateBfsFirstPasses;
            public int candidateBfsEscalations;
            public int verifiedCandidatesSaved;
            public bool refinementStarted;
            public int movesBeforeRefinement;
            public int movesAfterRefinement;
            public int emptyCellPct;
            public int nearGateCount;
            public int activeAreaWidth;
            public int activeAreaHeight;
            public int gridWidth;
            public int gridHeight;
            public LegoLevelGenerator.CompactGeometryPattern compactPattern;
            public int pieceOccupancyPct;
            public int obstacleOccupancyPct;
            public int combinedOccupancyPct;
            public int obstacleCount;
            public int piecesWithBlockedDirectExit;
            public int blockingEdgeCount;
            public bool hasBlockingCycle;
            public int finalBfsExploredStates;
            public double finalBfsElapsedMs;
            public double elapsedSeconds;
            public double remainingBudgetSeconds;
            public string stopReason;
            public int finalMoves;
            public bool success;
            public bool isDraft;
            public bool usedFallback;
            public bool hasMechanicWarning;
            public bool structuralAssertionPassed;
            public string structuralFailureReason;
            public string mechanicsSummary;
            public string errorMessage;
            public string timeoutStage;
            public string dependencySummary;
            public bool dependencyPlanAvailable;
            public LegoLevelGenerator.DependencyPlanProvenance dependencyPlanProvenance;
            public int depNodes;
            public int depEdges;
            public int depDepth;
            public int stagedPieces;
            public int repositionedPieces;
            public int sharedGates;
            public int sharedCorridors;
            public int piecesSharedGate;
            public int shortcutsIdentified;
            public int dependencyBypasses;
            public int mutAttempted;
            public int mutAccepted;
            public int mutRejected;
            public int dupFpSkipped;
            public int refineBfsCalls;
            public int traceMovesBefore;
            public int traceMovesAfter;

            public string FormatLine()
            {
                return $"[{label}] target={target} seed={seed} pieces={pieces} profile={profile} " +
                       $"success={success} draft={isDraft} fallback={usedFallback} mechWarn={hasMechanicWarning} " +
                       $"finalMoves={finalMoves} structOk={structuralAssertionPassed}" +
                       (string.IsNullOrEmpty(structuralFailureReason) ? "" : $"({structuralFailureReason})") +
                       $" | geom={activeAreaWidth}x{activeAreaHeight}(grid={gridWidth}x{gridHeight},pat={compactPattern}) " +
                       $"occ(piece/obs/comb)={pieceOccupancyPct}%/{obstacleOccupancyPct}%/{combinedOccupancyPct}% obs={obstacleCount} " +
                       $"block(pieces/edges/cycle)={piecesWithBlockedDirectExit}/{blockingEdgeCount}/{hasBlockingCycle} " +
                       $"| {dependencySummary} " +
                       $"| attempts(started/done)={outerAttemptsStarted}/{buildAttempts} innerRetries={internalRetries} " +
                       $"layouts(ok/rejPreBfs)={layoutsConstructed}/{layoutsRejectedBeforeBfs} bfsCalls={bfsCalls} " +
                       $"witnessValid={reverseWitnessValidCount} witnessFail={reverseWitnessFailureCount} finalWitness={finalWitnessValid} refInv={finalWitnessInvalidatedByRefinement} mismatch={solverWitnessMismatchCount} " +
                       $"| BFS(V/N/L/T/C/I/U)={bfsVerified}/{bfsNoSolution}/{bfsStateLimitReached}/{bfsTimeBudgetExceeded}/{bfsCancelled}/{bfsInvalidInitial}/{bfsOptimalityUnproven} " +
                       $"finalBFS(states/ms)={finalBfsExploredStates}/{finalBfsElapsedMs:0.0} " +
                       $"candBFS(1st/esc)={candidateBfsFirstPasses}/{candidateBfsEscalations} saved={verifiedCandidatesSaved} " +
                       $"| refine={refinementStarted} moves={movesBeforeRefinement}->{movesAfterRefinement} traceMoves={traceMovesBefore}->{traceMovesAfter} " +
                       $"empty={emptyCellPct}% nearGate={nearGateCount} " +
                       $"time={elapsedSeconds:0.00}s remain={remainingBudgetSeconds:0.00}s stop={stopReason}" +
                       (string.IsNullOrEmpty(timeoutStage) ? "" : $" timeoutStage=({timeoutStage})") +
                       $" | {mechanicsSummary} | user=({userSettings}) | eff=({effectiveSettings})" +
                       (string.IsNullOrEmpty(errorMessage) ? "" : $" | err={errorMessage}");
            }
        }

        [MenuItem("Tools/LEGO Level Generator/Фаза 4 — Прототип Custom 30 (seed 303, 10 деталей)")]
        public static void RunPhase4PrototypeFromMenu()
        {
            RunPhase4Prototype(25f);
        }

        public static List<IntegrationRunRecord> RunPhase4Prototype(float perRunBudgetSeconds = 25f)
        {
            var cases = new List<(int target, int seed, int pieces, ConfigProfile profile)>
            {
                (30, 303, 10, ConfigProfile.NoOptionalMechanics)
            };
            return ExecuteCases(
                cases, perRunBudgetSeconds, "phase4-prototype",
                "Temp/phase4-prototype-results.txt",
                "Temp/phase4-profiling-results.txt");
        }

        [MenuItem("Tools/LEGO Level Generator/Фаза 3 — Прототип Custom 30 (seed 303, 10 деталей)")]
        public static void RunPhase3PrototypeFromMenu()
        {
            RunPhase3Prototype(25f);
        }

        [MenuItem("Tools/LEGO Level Generator/Фаза 3 — Серія тестів (seed sweep + Custom 40)")]
        public static void RunPhase3SweepFromMenu()
        {
            RunPhase3SeedSweep(25f);
        }

        public static List<IntegrationRunRecord> RunPhase3Prototype(float perRunBudgetSeconds = 25f)
        {
            var cases = new List<(int target, int seed, int pieces, ConfigProfile profile)>
            {
                (30, 303, 10, ConfigProfile.NoOptionalMechanics)
            };
            return ExecuteCases(
                cases, perRunBudgetSeconds, "phase3-prototype",
                "Temp/phase3-prototype-results.txt",
                "Temp/phase3-profiling-results.txt");
        }

        public static List<IntegrationRunRecord> RunPhase3SeedSweep(float perRunBudgetSeconds = 25f)
        {
            var cases = new List<(int target, int seed, int pieces, ConfigProfile profile)>
            {
                (30, 101, 10, ConfigProfile.NoOptionalMechanics),
                (30, 202, 10, ConfigProfile.NoOptionalMechanics),
                (30, 303, 10, ConfigProfile.NoOptionalMechanics),
                (30, 404, 10, ConfigProfile.NoOptionalMechanics),
                (30, 505, 10, ConfigProfile.NoOptionalMechanics),
                (40, 1379, 10, ConfigProfile.NoOptionalMechanics),
                (40, 303, 8, ConfigProfile.MixedFreeHV)
            };
            return ExecuteCases(cases, perRunBudgetSeconds, "phase3-sweep", "Temp/phase3-sweep-results.txt");
        }

        [MenuItem("Tools/LEGO Level Generator/Інтеграційні тести Custom 30-40-50 (представницька матриця)")]
        public static void RunRepresentativeMatrixFromMenu()
        {
            RunRepresentativeMatrix(25f);
        }

        [MenuItem("Tools/LEGO Level Generator/Інтеграційні тести Custom 30-40-50 (повна матриця)")]
        public static void RunFullMatrixFromMenu()
        {
            RunFullMatrix(30f);
        }

        public static List<IntegrationRunRecord> RunRepresentativeMatrix(float perRunBudgetSeconds = 25f)
        {
            var cases = new List<(int target, int seed, int pieces, ConfigProfile profile)>();

            // Dedicated Custom 30 sweep across all 7 deterministic seeds (8 pieces, HVOnly).
            for (int i = 0; i < Seeds.Length; i++)
                cases.Add((30, Seeds[i], 8, ConfigProfile.HVOnly));

            // Cover all piece counts (6, 8, 10) and all 5 configuration profiles at target 30.
            cases.Add((30, 101, 6, ConfigProfile.FreeOnly));
            cases.Add((30, 202, 8, ConfigProfile.MixedFreeHV));
            cases.Add((30, 303, 10, ConfigProfile.NoOptionalMechanics));
            cases.Add((30, 404, 8, ConfigProfile.SelectedOptionalMechanics));

            // Cover target 40 across piece counts, seeds, and representative profiles.
            cases.Add((40, 101, 6, ConfigProfile.FreeOnly));
            cases.Add((40, 303, 8, ConfigProfile.MixedFreeHV));
            cases.Add((40, 505, 8, ConfigProfile.HVOnly));
            cases.Add((40, 1379, 10, ConfigProfile.NoOptionalMechanics));
            cases.Add((40, 2026, 10, ConfigProfile.SelectedOptionalMechanics));

            // Cover target 50 across piece counts, seeds, and representative profiles.
            cases.Add((50, 202, 6, ConfigProfile.FreeOnly));
            cases.Add((50, 404, 8, ConfigProfile.MixedFreeHV));
            cases.Add((50, 505, 10, ConfigProfile.HVOnly));
            cases.Add((50, 1379, 8, ConfigProfile.NoOptionalMechanics));
            cases.Add((50, 2026, 10, ConfigProfile.SelectedOptionalMechanics));

            return ExecuteCases(cases, perRunBudgetSeconds, "representative");
        }

        public static List<IntegrationRunRecord> RunFullMatrix(float perRunBudgetSeconds = 30f)
        {
            var cases = new List<(int target, int seed, int pieces, ConfigProfile profile)>();
            ConfigProfile[] profiles =
            {
                ConfigProfile.FreeOnly,
                ConfigProfile.MixedFreeHV,
                ConfigProfile.HVOnly,
                ConfigProfile.NoOptionalMechanics,
                ConfigProfile.SelectedOptionalMechanics
            };
            foreach (int target in Targets)
            {
                foreach (int pieces in PieceCounts)
                {
                    foreach (ConfigProfile profile in profiles)
                    {
                        foreach (int seed in Seeds)
                        {
                            cases.Add((target, seed, pieces, profile));
                        }
                    }
                }
            }
            return ExecuteCases(cases, perRunBudgetSeconds, "full");
        }

        public static LegoLevelGenerator.GenerationSettings BuildSettings(int target, int seed, int pieces, ConfigProfile profile)
        {
            var s = new LegoLevelGenerator.GenerationSettings
            {
                difficultyTier = LegoLevelGenerator.DifficultyTier.Custom,
                targetMinMoves = target,
                randomSeed = seed,
                pieceCount = pieces,
                gridWidth = 8,
                gridHeight = 12,
                archetype = LegoLevelGenerator.BoardArchetype.CorridorMaze,
                allowObstacles = true,
                obstacleCount = 4,
                useShape1x1 = false,
                useShape1x2 = true,
                useShape1x3 = false,
                useShape2x2 = true,
                useShapeL = true,
                useShapeL2x2 = false,
                useShapeT3x2 = false,
                useShapeCross3x3 = false,
                allowShapeFallbackToAll = false,
                scrambleSteps = 160,
                allowUniversalGates = false
            };

            switch (profile)
            {
                case ConfigProfile.FreeOnly:
                    s.allowFreeMove = true;
                    s.allowHorizontalOnly = false;
                    s.allowVerticalOnly = false;
                    break;
                case ConfigProfile.MixedFreeHV:
                    s.allowFreeMove = true;
                    s.allowHorizontalOnly = true;
                    s.allowVerticalOnly = true;
                    break;
                case ConfigProfile.HVOnly:
                    s.allowFreeMove = false;
                    s.allowHorizontalOnly = true;
                    s.allowVerticalOnly = true;
                    break;
                case ConfigProfile.NoOptionalMechanics:
                    s.allowFreeMove = false;
                    s.allowHorizontalOnly = true;
                    s.allowVerticalOnly = true;
                    s.allowFrozenPieces = false;
                    s.allowFrozenGates = false;
                    s.allowDoubleBlocks = false;
                    s.allowMovableBarriers = false;
                    s.allowMysteryBlocks = false;
                    break;
                case ConfigProfile.SelectedOptionalMechanics:
                    s.allowFreeMove = true;
                    s.allowHorizontalOnly = true;
                    s.allowVerticalOnly = true;
                    s.allowFrozenPieces = true;
                    s.frozenPieceCount = 1;
                    s.maxFreezeCount = 2;
                    s.allowFrozenGates = true;
                    s.frozenGateCount = 1;
                    s.maxGateFreezeCount = 1;
                    s.allowDoubleBlocks = true;
                    s.doubleBlockCount = 1;
                    s.allowMovableBarriers = true;
                    s.movableBarrierCount = 1;
                    s.allowMysteryBlocks = true;
                    s.mysteryBlockCount = 1;
                    break;
            }

            return s;
        }

        private static List<IntegrationRunRecord> ExecuteCases(
            List<(int target, int seed, int pieces, ConfigProfile profile)> cases,
            float perRunBudgetSeconds,
            string modeLabel,
            string outputFilePath = "Temp/high-target-integration-results.txt",
            string profilingOutputPath = null)
        {
            var records = new List<IntegrationRunRecord>(cases.Count);
            var sb = new StringBuilder();
            var profSb = profilingOutputPath != null ? new StringBuilder() : null;
            sb.AppendLine($"=== LegoGeneratorHighTargetIntegrationTests ({modeLabel}) count={cases.Count} budgetPerRun={perRunBudgetSeconds:0}s ===");
            int successCount = 0;
            int draftCount = 0;
            int structuralFailures = 0;

            try
            {
                for (int i = 0; i < cases.Count; i++)
                {
                    var c = cases[i];
                    EditorUtility.DisplayProgressBar(
                        "High-Target Integration Tests",
                        $"[{i + 1}/{cases.Count}] Custom {c.target} p={c.pieces} seed={c.seed} {c.profile}",
                        (float)i / Mathf.Max(1, cases.Count));

                    var settings = BuildSettings(c.target, c.seed, c.pieces, c.profile);
                    var allowedPool = LegoLevelGenerator.LoadShapesMatchingSettings(settings, out string poolErr, allowExplicitFallback: false);
                    var result = LegoLevelGenerator.GenerateLevel(settings, null, perRunBudgetSeconds);
                    var d = result.diagnostics ?? new LegoLevelGenerator.GenerationDiagnosticsSnapshot();

                    if (result.success) successCount++;
                    else if (result.isDraft) draftCount++;

                    // Independent structural evaluation: ALWAYS runs for both success=true and draft/failed outputs.
                    int minRequired = Mathf.Max(2, Mathf.RoundToInt(c.target * 0.9f));
                    if (c.target == 30) minRequired = Mathf.Max(27, minRequired);
                    var structIssues = new List<string>();
                    if (result.levelData == null)
                    {
                        structIssues.Add("null levelData");
                    }
                    else
                    {
                        if (!LegoLevelGenerator.IsVerifiedSolutionForBoard(result.levelData, result.solverResult, false))
                            structIssues.Add("unverified BFS");
                        if (result.solverResult.optimalMoves < minRequired)
                            structIssues.Add($"moves={result.solverResult.optimalMoves}<{minRequired}");
                        if (d.finalEmptyCellPct > 40)
                            structIssues.Add($"empty={d.finalEmptyCellPct}%>40%");
                        int nearLimit = Mathf.Max(1, d.finalPieceCount / 5);
                        if (d.finalNearGateCount > nearLimit)
                            structIssues.Add($"nearGate={d.finalNearGateCount}>{nearLimit}");
                        int immediate = LegoLevelGenerator.CountImmediateExitsForTests(result.levelData);
                        if (immediate > 0)
                            structIssues.Add($"immediateExit={immediate}");
                        if (!LegoLevelGenerator.ValidatePiecesBelongToShapePool(result.levelData, allowedPool, out string disallowedErr))
                            structIssues.Add("disallowedShape:" + disallowedErr);
                        if (result.hasMechanicWarning || (result.mechanicsReport != null && result.mechanicsReport.HasUnmetRequestedMechanics))
                            structIssues.Add("unmetMechanics");
                        if (!d.passesStructuralRequirements)
                            structIssues.Add("IsReallyHard=false");
                    }

                    bool structOk = structIssues.Count == 0;
                    string structErr = string.Join("; ", structIssues);
                    if (!structOk) structuralFailures++;

                    var rec = new IntegrationRunRecord
                    {
                        label = $"{i + 1}/{cases.Count}",
                        target = c.target,
                        seed = c.seed,
                        pieces = c.pieces,
                        profile = c.profile,
                        userSettings = d.userSettingsSummary,
                        effectiveSettings = d.effectiveSettingsSummary,
                        outerAttemptsStarted = d.outerAttemptsStarted,
                        buildAttempts = d.buildAttempts,
                        internalRetries = d.internalRetries,
                        layoutsConstructed = d.layoutsConstructed,
                        layoutsRejectedBeforeBfs = d.layoutsRejectedBeforeBfs,
                        bfsCalls = d.bfsCalls,
                        reverseWitnessValidCount = d.reverseWitnessValidCount,
                        reverseWitnessFailureCount = d.reverseWitnessFailureCount,
                        finalWitnessValid = d.finalWitnessValid,
                        finalWitnessInvalidatedByRefinement = d.finalWitnessInvalidatedByRefinement,
                        solverWitnessMismatchCount = d.solverWitnessMismatchCount,
                        bfsVerified = d.bfsVerifiedCount,
                        bfsNoSolution = d.bfsNoSolutionCount,
                        bfsStateLimitReached = d.bfsStateLimitReachedCount,
                        bfsTimeBudgetExceeded = d.bfsTimeBudgetExceededCount,
                        bfsCancelled = d.bfsCancelledCount,
                        bfsInvalidInitial = d.bfsInvalidInitialCount,
                        bfsOptimalityUnproven = d.bfsOptimalityUnprovenCount,
                        candidateBfsFirstPasses = d.candidateBfsFirstPasses,
                        candidateBfsEscalations = d.candidateBfsEscalations,
                        verifiedCandidatesSaved = d.verifiedCandidatesSaved,
                        refinementStarted = d.refinementStarted,
                        movesBeforeRefinement = d.movesBeforeRefinement,
                        movesAfterRefinement = d.movesAfterRefinement,
                        emptyCellPct = d.finalEmptyCellPct,
                        nearGateCount = d.finalNearGateCount,
                        activeAreaWidth = d.activeAreaWidth,
                        activeAreaHeight = d.activeAreaHeight,
                        gridWidth = d.finalGridWidth,
                        gridHeight = d.finalGridHeight,
                        compactPattern = d.compactPattern,
                        pieceOccupancyPct = d.pieceOccupancyPct,
                        obstacleOccupancyPct = d.obstacleOccupancyPct,
                        combinedOccupancyPct = d.combinedOccupancyPct,
                        obstacleCount = d.finalObstacleCount,
                        piecesWithBlockedDirectExit = d.piecesWithBlockedDirectExit,
                        blockingEdgeCount = d.blockingEdgeCount,
                        hasBlockingCycle = d.hasBlockingCycle,
                        finalBfsExploredStates = d.finalBfsExploredStates,
                        finalBfsElapsedMs = d.finalBfsElapsedMs,
                        elapsedSeconds = d.elapsedSeconds,
                        remainingBudgetSeconds = d.remainingBudgetSeconds,
                        stopReason = d.stopReason,
                        finalMoves = result.solverResult.optimalMoves,
                        success = result.success,
                        isDraft = result.isDraft,
                        usedFallback = result.usedFallback,
                        hasMechanicWarning = result.hasMechanicWarning,
                        structuralAssertionPassed = structOk,
                        structuralFailureReason = string.IsNullOrEmpty(poolErr) ? structErr : $"poolErr={poolErr}; {structErr}",
                        mechanicsSummary = result.mechanicsReport != null ? result.mechanicsReport.FormatSummary() : "механіки: n/a",
                        errorMessage = result.errorMessage,
                        timeoutStage = LegoLevelGenerator.LastRunProfilingReport != null ? LegoLevelGenerator.LastRunProfilingReport.timeoutStage : "",
                        dependencySummary = d.dependencyMetrics != null ? d.dependencyMetrics.FormatSummary() : "dep: n/a",
                        dependencyPlanAvailable = d.dependencyMetrics != null && d.dependencyMetrics.dependencyPlanAvailable,
                        dependencyPlanProvenance = d.dependencyMetrics != null ? d.dependencyMetrics.dependencyPlanProvenance : LegoLevelGenerator.DependencyPlanProvenance.None,
                        depNodes = d.dependencyMetrics != null ? d.dependencyMetrics.plannedDependencyNodes : 0,
                        depEdges = d.dependencyMetrics != null ? d.dependencyMetrics.plannedDependencyEdges : 0,
                        depDepth = d.dependencyMetrics != null ? d.dependencyMetrics.dependencyDepth : 0,
                        stagedPieces = d.dependencyMetrics != null ? d.dependencyMetrics.stagedPieceCount : 0,
                        repositionedPieces = d.dependencyMetrics != null ? d.dependencyMetrics.repositionedPieceCount : 0,
                        sharedGates = d.dependencyMetrics != null ? d.dependencyMetrics.sharedGateCount : 0,
                        sharedCorridors = d.dependencyMetrics != null ? d.dependencyMetrics.sharedCorridorCount : 0,
                        piecesSharedGate = d.dependencyMetrics != null ? d.dependencyMetrics.piecesUsingSharedGates : 0,
                        shortcutsIdentified = d.dependencyMetrics != null ? d.dependencyMetrics.shortcutsIdentified : 0,
                        dependencyBypasses = d.dependencyMetrics != null ? d.dependencyMetrics.dependencyBypassesDetected : 0,
                        mutAttempted = d.dependencyMetrics != null ? d.dependencyMetrics.mutationsAttempted : 0,
                        mutAccepted = d.dependencyMetrics != null ? d.dependencyMetrics.mutationsAccepted : 0,
                        mutRejected = d.dependencyMetrics != null ? d.dependencyMetrics.mutationsRejected : 0,
                        dupFpSkipped = d.dependencyMetrics != null ? d.dependencyMetrics.duplicateFingerprintsSkipped : 0,
                        refineBfsCalls = d.dependencyMetrics != null ? d.dependencyMetrics.refinementBfsCalls : 0,
                        traceMovesBefore = d.dependencyMetrics != null ? d.dependencyMetrics.movesBeforeTraceRefine : 0,
                        traceMovesAfter = d.dependencyMetrics != null ? d.dependencyMetrics.movesAfterTraceRefine : 0
                    };
                    records.Add(rec);
                    string line = rec.FormatLine();
                    sb.AppendLine(line);
                    if (profSb != null && LegoLevelGenerator.LastRunProfilingReport != null)
                    {
                        profSb.AppendLine(LegoLevelGenerator.LastRunProfilingReport.FormatReport());
                        profSb.AppendLine();
                    }
                    if (structOk)
                        Debug.Log("INTEGRATION " + line);
                    else
                        Debug.LogWarning("INTEGRATION STRUCT_FAIL " + line);

                    if (result.levelData != null)
                        UnityEngine.Object.DestroyImmediate(result.levelData);
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            sb.AppendLine($"=== SUMMARY: total={records.Count} success={successCount} draft={draftCount} structuralFailures={structuralFailures} ===");
            Directory.CreateDirectory("Temp");
            File.WriteAllText(outputFilePath, sb.ToString());
            if (profilingOutputPath != null && profSb != null)
            {
                File.WriteAllText(profilingOutputPath, profSb.ToString());
                Debug.Log($"LegoGeneratorHighTargetIntegrationTests wrote {profilingOutputPath}");
            }
            Debug.Log($"LegoGeneratorHighTargetIntegrationTests wrote {outputFilePath}: success={successCount}/{records.Count}, draft={draftCount}, structuralFailures={structuralFailures}");
            return records;
        }
    }
}
#endif
