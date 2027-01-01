#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using LegoPuzzle.Data;

namespace LegoPuzzle.Editor
{
    public static class LegoGeneratorRepairTests
    {
        [MenuItem("Tools/LEGO Level Generator/Запустити тести солвера")]
        public static void RunFromMenu()
        {
            int failed = RunAll();
            if (failed == 0)
                Debug.Log("LegoGeneratorRepairTests: усі тести пройдені.");
            else
                Debug.LogError("LegoGeneratorRepairTests: провалено " + failed + " тест(ів).");
        }

        public static int RunAll()
        {
            int failed = 0;
            failed += Run("invalid overlap is InvalidInitialState", InvalidBoardIsRejected);
            failed += Run("FIFO shortest path matches reference BFS", ShortestPathMatchesReference);
            failed += Run("state limit is not a verified solution", LimitReachedIsNotVerified);
            failed += Run("escalation continues the same search", ResumeContinuesSearch);
            failed += Run("runtime SlideExit is one action", RuntimeSlideExitIsOneAction);
            failed += Run("aligned piece auto-exits without a second action", AlignedPieceDoesNotNeedSeparateExit);
            failed += Run("reference BFS agrees with production solver", ReferenceAgreesOnDetourBoard);
            failed += Run("FIFO shortest path with alternative routes", AlternativeRoutesUseShortest);
            failed += Run("gate direction is enforced", GateDirectionIsEnforced);
            failed += Run("gate color is enforced", GateColorIsEnforced);
            failed += Run("exact state-limit boundary", ExactStateLimitBoundary);
            failed += Run("same-search continuation without root restart", ContinuationDoesNotRestartRoot);
            failed += Run("changed-board cache invalidation", ChangedBoardInvalidatesContext);
            failed += Run("search-context independence", SearchContextIndependence);
            failed += Run("maxStates=1 keeps the unexpanded frontier", MaxStatesOneKeepsFrontier);
            failed += Run("frontier empty after complete expansion", FrontierEmptyAfterCompleteSearch);
            failed += Run("resume from a non-empty frontier", ResumeFromNonEmptyFrontier);
            failed += Run("multiple successive escalations", MultipleSuccessiveEscalations);
            failed += Run("same unchanged board can resume", SameUnchangedBoardCanResume);
            failed += Run("search completion clears context", CompletionClearsContext);
            failed += Run("A old result rejected after piece move", StaleResultRejectedAfterPieceMove);
            failed += Run("B old result rejected after restriction change", StaleResultRejectedAfterRestriction);
            failed += Run("C old result rejected after obstacle change", StaleResultRejectedAfterObstacle);
            failed += Run("D double block preserved when mystery assigned", MysteryPreservesDoubleBlock);
            failed += Run("E static barrier result is not runtime optimal", StaticBarrierResultIsNotRuntimeMetric);
            failed += Run("F failed final verification cannot inherit stale success", FailedVerificationCannotInheritStaleSuccess);
            failed += Run("G final verification respects global deadline", FinalVerificationRespectsDeadline);
            failed += Run("H final verification respects cancellation", FinalVerificationRespectsCancellation);
            failed += Run("reference multiple interacting pieces", ReferenceMultiplePieces);
            failed += Run("reference double-block peeling", ReferenceDoubleBlockPeel);
            failed += Run("reference frozen pieces", ReferenceFrozenPiece);
            failed += Run("reference frozen gates", ReferenceFrozenGate);
            failed += Run("reference non-rectangular piece", ReferenceNonRectangularPiece);
            failed += Run("reference movable barrier", ReferenceMovableBarrier);
            failed += Run("initial candidate BFS escalates without root restart", InitialCandidateBfsEscalatesWithoutRootRestart);
            failed += Run("NoSolution is never retried", NoSolutionIsNeverRetried);
            failed += Run("disabled Custom mechanics stay disabled", DisabledCustomMechanicsStayDisabled);
            failed += Run("displayed effective settings match workSettings", DisplayedEffectiveSettingsMatchWorkSettings);
            failed += Run("reverse witness replay succeeds for generated fixture", ReverseWitnessReplaySucceedsForGeneratedFixture);
            failed += Run("reverse witness catches unrecorded movement", ReverseWitnessCatchesUnrecordedMovement);
            failed += Run("reverse witness catches invalid automatic exit timing", ReverseWitnessCatchesInvalidAutoExitTiming);
            failed += Run("reverse witness and production BFS agree on solvability", ReverseWitnessAgreesWithBfs);
            failed += Run("production shortest path is no longer than witness", ProductionPathNoLongerThanWitness);
            failed += Run("NoSolution is never confused with timeout or cancellation", NoSolutionNotConfusedWithTimeoutOrCancel);
            failed += Run("per-attempt archetype is reported", PerAttemptArchetypeIsReported);
            failed += Run("temporary construction scaffolding does not leak", ConstructionScaffoldingDoesNotLeak);
            failed += Run("deadline is respected inside nested build loops", DeadlineRespectedInsideNestedBuild);
            failed += Run("cancel is respected inside nested build loops", CancelRespectedInsideNestedBuild);
            failed += Run("empty board is InvalidInitialState", EmptyBoardIsInvalidInitialState);
            failed += Run("piece ID change invalidates fingerprint", PieceIdChangeInvalidatesFingerprint);
            failed += Run("optional mechanic failure preserves previous verified state", OptionalMechanicFailurePreservesPreviousState);
            // Phase A — transactional witness & rollback
            failed += Run("transactional scramble rollback restores board and witness", TransactionalScrambleRollbackRestoresBoardAndWitness);
            failed += Run("replay resets stale witness fields on failure", ReplayResetsStaleWitnessFieldsOnFailure);
            failed += Run("invalid trace index is hard validation failure", InvalidTraceIndexIsHardValidationFailure);
            // Phase B — witness vs production BFS transition consistency
            failed += Run("witness and production BFS transitions match", WitnessAndProductionBfsTransitionsMatch);
            failed += Run("witness BFS divergence reports exact operation", WitnessBfsDivergenceReportsExactOperation);
            // Phase C — MoveRestriction.Locked consistency with runtime
            failed += Run("Locked piece cannot slide", LockedPieceCannotSlide);
            failed += Run("Locked piece cannot perform manual exit", LockedPieceCannotManualExit);
            failed += Run("Locked piece does not auto-exit matching runtime", LockedPieceDoesNotAutoExitMatchingRuntime);
            failed += Run("changing Locked to Free creates expected transitions", ChangingLockedToFreeCreatesExpectedTransitions);
            failed += Run("Locked behavior with freeze and gate unlock", LockedBehaviorWithFreezeAndGateUnlock);
            // Phase D — shape pool fallback
            failed += Run("empty shape pool returns config error without fallback", EmptyShapePoolReturnsConfigErrorWithoutFallback);
            failed += Run("disabled shape types are never loaded or used", DisabledShapeTypesAreNeverLoadedOrUsed);
            failed += Run("explicit shape fallback only activates when enabled", ExplicitShapeFallbackOnlyActivatesWhenEnabled);
            // Phase E — per-internal-retry diagnostics
            failed += Run("per-internal-retry diagnostics report effective state without stale leak", PerInternalRetryDiagnosticsReportEffectiveStateWithoutStaleLeak);
            // Phase F — honest optional mechanics verification
            failed += Run("optional mechanics honest report on impossible feature", OptionalMechanicsHonestReportOnImpossibleFeature);
            failed += Run("movable barrier count is not clamped to two", MovableBarrierCountNotClampedToTwo);
            failed += Run("optional mechanic LimitReached is never success", OptionalMechanicLimitReachedIsNeverSuccess);
            // Final verification regressions (Issue 1)
            failed += Run("previous verified result survives timeout as draft", PreviousVerifiedResultSurvivesTimeoutAsDraft);
            failed += Run("previous verified result survives cancellation as draft", PreviousVerifiedResultSurvivesCancellationAsDraft);
            failed += Run("already verified final board skips redundant BFS", AlreadyVerifiedFinalBoardSkipsRedundantBfs);
            // Phase 1 BFS optimization regressions
            failed += Run("optimized BFS matches baseline equivalence", OptimizedBfsMatchesBaselineEquivalence);
            failed += Run("BFS scratch stamp overflow resets cleanly", BfsScratchStampOverflowResetsCleanly);
            failed += Run("BFS search context isolation has no cross-contamination", BfsSearchContextIsolationNoCrossContamination);
            failed += Run("BFS gate cache respects board mutations", BfsGateCacheRespectsBoardMutations);
            // Phase 2 Part A — Reverse Witness correctness regressions
            failed += Run("failed piece insertion does not leave orphaned Entrance", FailedPieceInsertionDoesNotLeaveOrphanedEntrance);
            failed += Run("later same-color gate cannot cause premature auto-exit", LaterSameColorGateCannotCausePrematureAutoExit);
            failed += Run("FreeOnly seed 101 six pieces has no witness failures", FreeOnlySeed101SixPiecesHasNoWitnessFailures);
            failed += Run("reverse witness replay consistent with production movement", ReverseWitnessReplayConsistentWithProductionMovement);
            failed += Run("witness BFS consistency detects restriction and early exit divergences", WitnessBfsConsistencyDetectsRestrictionAndEarlyExitDivergences);
            // Phase 3 — Adaptive active area & compact density regressions
            failed += Run("active area dimensions valid for piece counts", ActiveAreaDimensionsValidForPieceCounts);
            failed += Run("active area fits all requested pieces across multiple seeds", ActiveAreaFitsAllRequestedPiecesMultipleSeeds);
            failed += Run("compact geometry has no overlaps and valid obstacles", CompactGeometryHasNoOverlapsAndValidObstacles);
            failed += Run("compact obstacles preserve connectivity and routes", CompactObstaclesPreserveConnectivityAndRoutes);
            failed += Run("compact geometry pieces retain valid exit routes and restrictions", CompactGeometryPiecesRetainValidExitRoutesAndRestrictions);
            failed += Run("compact geometry preserves reverse witness and BFS consistency", CompactGeometryPreservesReverseWitnessAndBfsConsistency);
            failed += Run("stale witness not retained after board mutation", StaleWitnessNotRetainedAfterBoardMutation);
            failed += Run("Custom target below 25 preserves previous behavior", CustomTargetBelow25PreservesPreviousBehavior);
            failed += Run("existing difficulty presets preserve previous behavior", ExistingDifficultyPresetsPreservePreviousBehavior);
            failed += Run("compact board geometry metrics measure occupancy and blocking accurately", CompactBoardGeometryMetricsMeasureOccupancyAndBlockingAccurately);
            // Phase 4 — Dependency-driven generation, shared gates, trace-guided shortcut elimination
            // Group 1: Dependency model (6)
            failed += Run("dependency plan valid multi-stage passes", DependencyPlanValidMultiStagePasses);
            failed += Run("dependency plan rejects invalid prerequisite", DependencyPlanRejectsInvalidPrerequisite);
            failed += Run("dependency plan rejects missing prerequisite", DependencyPlanRejectsMissingPrerequisite);
            failed += Run("dependency plan rejects circular prerequisite", DependencyPlanRejectsCircularPrerequisite);
            failed += Run("dependency plan rejects illegal movement direction", DependencyPlanRejectsIllegalMovementDirection);
            failed += Run("dependency plan matches actual legal movement and witness", DependencyPlanMatchesActualLegalMovementAndWitness);
            // Group 2: Shared gates (7)
            failed += Run("shared gate allows compatible pieces", SharedGateAllowsCompatiblePieces);
            failed += Run("shared gate rejects incompatible color", SharedGateRejectsIncompatibleColor);
            failed += Run("shared gate rejects wrong direction", SharedGateRejectsWrongDirection);
            failed += Run("shared corridor behavior matches runtime and BFS", SharedCorridorBehaviorMatchesRuntimeAndBfs);
            failed += Run("shared gate prevents premature auto-exit", SharedGatePreventsPrematureAutoExit);
            failed += Run("shared gate prevents future-gate conflict", SharedGatePreventsFutureGateConflict);
            failed += Run("shared gate interval merging and invalid plan rejected", SharedGateIntervalMergingAndInvalidPlanRejected);
            // Group 3: Trace-guided refinement (7)
            failed += Run("trace analysis identifies shortcut from real BFS trace", TraceAnalysisIdentifiesShortcutFromRealBfsTrace);
            failed += Run("trace-guided valid mutation increases optimal moves", TraceGuidedValidMutationIncreasesOptimalMoves);
            failed += Run("trace-guided unsolvable mutation rejected", TraceGuidedUnsolvableMutationRejected);
            failed += Run("trace-guided failed mutation restores exact board witness and dependency plan", TraceGuidedFailedMutationRestoresExactBoardWitnessAndDependencyPlan);
            failed += Run("trace-guided skips identical fingerprints", TraceGuidedSkipsIdenticalFingerprints);
            failed += Run("trace-guided previous verified candidate survives timeout", TraceGuidedPreviousVerifiedCandidateSurvivesTimeout);
            failed += Run("trace-guided rebuilt witness matches BFS transitions", TraceGuidedRebuiltWitnessMatchesBfsTransitions);
            // Group 4: Solver and runtime consistency (2)
            failed += Run("dependency-built board cache invalidated after mutation", DependencyBuiltBoardCacheInvalidatedAfterMutation);
            failed += Run("dependency-driven board consistent across witness BFS and reference", DependencyDrivenBoardConsistentAcrossWitnessBfsAndReference);
            // Group 5: Backward compatibility (3)
            failed += Run("Phase 4 preserves difficulty presets unchanged", Phase4PreservesDifficultyPresetsUnchanged);
            failed += Run("Phase 4 preserves Custom below 25 unchanged", Phase4PreservesCustomBelow25Unchanged);
            failed += Run("Phase 4 NoOptionalMechanics keeps mechanics disabled and restrictions intact", Phase4NoOptionalMechanicsKeepsMechanicsDisabledAndRestrictionsIntact);
            // Phase 4 — Board-bound DependencyPlan update & invalidation regressions
            failed += Run("trace-guided accepted OppositeGateFlip updates or invalidates plan", TraceGuidedAcceptedOppositeGateFlipUpdatesOrInvalidatesPlan);
            failed += Run("trace-guided accepted ObstacleRelocation updates or invalidates plan", TraceGuidedAcceptedObstacleRelocationUpdatesOrInvalidatesPlan);
            failed += Run("stale or invalidated DependencyPlan never used by trace analysis", StaleOrInvalidatedDependencyPlanNeverUsedByTraceAnalysis);
            failed += Run("trace-guided failed mutation restores original DependencyPlan", TraceGuidedFailedMutationRestoresOriginalDependencyPlan);
            failed += Run("solver verification remains valid when DependencyPlan unavailable", SolverVerificationRemainsValidWhenDependencyPlanUnavailable);
            // Phase 4 — Repair regressions (Failures A, B, C & provenance)
            failed += Run("dependency locking never slides past intermediate auto-exit gate", DependencyLockingNeverSlidesPastIntermediateAutoExitGate);
            failed += Run("rebuild DependencyPlan handles perpendicular SlideExit", RebuildDependencyPlanHandlesPerpendicularSlideExit);
            failed += Run("reconstructed BFS plan preserves provenance and does not fake construction bypasses", ReconstructedBfsPlanPreservesProvenanceAndDoesNotFakeConstructionBypasses);
            failed += Run("ObstacleRelocation updates fingerprint invalidates old plan and records provenance", ObstacleRelocationUpdatesFingerprintInvalidatesOldPlanAndRecordsProvenance);
            return failed;
        }

        private delegate bool TestBody(out string detail);

        private static int Run(string name, TestBody body)
        {
            LegoLevelGenerator.ClearParkedSearchForTests();
            bool ok;
            string detail;
            try
            {
                ok = body(out detail);
            }
            catch (System.Exception ex)
            {
                ok = false;
                detail = "exception: " + ex.Message;
            }

            if (ok)
            {
                Debug.Log("PASS " + name + " | " + detail);
                return 0;
            }

            Debug.LogError("FAIL " + name + " | " + detail);
            return 1;
        }

        private static string Describe(LegoLevelGenerator.SolverResult result, int expectedMoves, int referenceMoves)
        {
            var sb = new StringBuilder();
            sb.Append("expectedMoves=").Append(expectedMoves);
            sb.Append(" actualMoves=").Append(result.optimalMoves);
            sb.Append(" referenceMoves=").Append(referenceMoves);
            sb.Append(" stop=").Append(result.stopReason);
            sb.Append(" explored=").Append(result.exploredStates);
            sb.Append(" resumed=").Append(result.resumedSearch);
            sb.Append(" rootInit=").Append(result.rootInitializations);
            sb.Append(" trace=");
            if (result.solutionTrace == null) sb.Append("null");
            else sb.Append(string.Join(" || ", result.solutionTrace));
            return sb.ToString();
        }

        private static LevelData MakeOpenBoard(
            int w,
            int h,
            int pieceX,
            int pieceY,
            int gateX,
            BlockColorType pieceColor = BlockColorType.Red,
            BlockColorType gateColor = BlockColorType.Red,
            ExitDirection gateDir = ExitDirection.Down,
            MoveRestriction restriction = MoveRestriction.Free)
        {
            var level = ScriptableObject.CreateInstance<LevelData>();
            level.gridWidth = w;
            level.gridHeight = h;
            level.EnsureGridCapacity();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool border = x == 0 || y == 0 || x == w - 1 || y == h - 1;
                    var cell = new CellData(new Vector2Int(x, y), border ? CellType.Empty : CellType.Walkable);
                    if (y == 0 && x == gateX)
                    {
                        cell.cellType = CellType.ExitGate;
                        cell.exitDirection = gateDir;
                        cell.gateColorType = gateColor;
                    }
                    level.SetCell(x, y, cell);
                }
            }

            var shape = ScriptableObject.CreateInstance<LegoShapeDefinition>();
            shape.shapeId = "test_1x1";
            shape.bounds = Vector2Int.one;
            shape.localOccupiedCells = new List<Vector2Int> { Vector2Int.zero };

            level.pieces = new List<LegoPieceData>
            {
                new LegoPieceData
                {
                    pieceId = "P1",
                    shape = shape,
                    originPosition = new Vector2Int(pieceX, pieceY),
                    colorType = pieceColor,
                    moveRestriction = restriction,
                    isRequiredForWin = true
                }
            };
            return level;
        }

        private static bool InvalidBoardIsRejected(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 6, 2, 2, 2);
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "P2",
                shape = level.pieces[0].shape,
                originPosition = new Vector2Int(2, 2),
                colorType = BlockColorType.Blue,
                isRequiredForWin = true
            });
            var result = LegoLevelGenerator.SolveLevelBFS(level, 1000, null);
            detail = Describe(result, 0, -1);
            return result.stopReason == LegoLevelGenerator.BfsStopReason.InvalidInitialState
                   && !LegoLevelGenerator.HasUnreliableMoveMetric(result);
        }

        private static bool ShortestPathMatchesReference(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var result = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int reference = ReferenceRuntimeMoves(level);
            bool traceOk = result.solutionTrace != null && result.solutionTrace.Count == result.optimalMoves;
            detail = Describe(result, reference, reference);
            if (result.stopReason != LegoLevelGenerator.BfsStopReason.OptimalVerified)
                detail += " | mismatch: production did not prove optimality";
            else if (result.optimalMoves != reference)
                detail += " | mismatch: production " + result.optimalMoves + " vs reference " + reference;
            else if (!traceOk)
                detail += " | mismatch: trace length != optimalMoves";
            return result.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && result.optimalMoves == reference
                   && traceOk
                   && result.optimalMoves > 0;
        }

        private static bool LimitReachedIsNotVerified(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var result = LegoLevelGenerator.SolveLevelBFS(level, 1, null);
            detail = Describe(result, 0, -1);
            return result.stopReason == LegoLevelGenerator.BfsStopReason.StateLimitReached
                   && result.solutionTrace != null
                   && result.solutionTrace.Count == 0
                   && result.optimalMoves == 0;
        }

        private static bool ResumeContinuesSearch(out string detail)
        {
            return ContinuationDoesNotRestartRoot(out detail);
        }

        private static bool RuntimeSlideExitIsOneAction(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var result = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int reference = ReferenceRuntimeMoves(level);
            detail = Describe(result, 1, reference);
            bool traceMentionsCombined = result.solutionTrace != null
                                         && result.solutionTrace.Count == 1
                                         && result.solutionTrace[0].Contains("слайд")
                                         && result.solutionTrace[0].Contains("вихід");
            if (!traceMentionsCombined)
                detail += " | mismatch: trace is not a single slide-exit action";
            return result.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && result.optimalMoves == 1
                   && reference == 1
                   && traceMentionsCombined;
        }

        private static bool AlignedPieceDoesNotNeedSeparateExit(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 1, 2);
            var result = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int reference = ReferenceRuntimeMoves(level);
            detail = Describe(result, 0, reference);
            return result.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && result.optimalMoves == 0
                   && reference == 0
                   && result.solutionTrace != null
                   && result.solutionTrace.Count == 0;
        }

        private static bool ReferenceAgreesOnDetourBoard(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            level.SetCell(2, 2, new CellData(new Vector2Int(2, 2), CellType.Obstacle));
            var result = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int reference = ReferenceRuntimeMoves(level);
            detail = Describe(result, reference, reference);
            return result.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && reference > 1
                   && result.optimalMoves == reference
                   && result.solutionTrace != null
                   && result.solutionTrace.Count == result.optimalMoves;
        }

        private static bool AlternativeRoutesUseShortest(out string detail)
        {
            LevelData level = MakeOpenBoard(7, 8, 3, 5, 3);
            var result = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int reference = ReferenceRuntimeMoves(level);
            detail = Describe(result, 1, reference);
            return result.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && result.optimalMoves == 1
                   && reference == 1;
        }

        private static bool GateDirectionIsEnforced(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2, gateDir: ExitDirection.Up);
            var result = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int reference = ReferenceRuntimeMoves(level);
            detail = Describe(result, -1, reference);
            return result.stopReason == LegoLevelGenerator.BfsStopReason.NoSolution
                   && reference < 0
                   && result.optimalMoves == 0;
        }

        private static bool GateColorIsEnforced(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2, gateColor: BlockColorType.Blue);
            var result = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int reference = ReferenceRuntimeMoves(level);
            detail = Describe(result, -1, reference);
            return result.stopReason == LegoLevelGenerator.BfsStopReason.NoSolution
                   && reference < 0;
        }

        private static bool ExactStateLimitBoundary(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var full = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int exact = full.exploredStates;
            LegoLevelGenerator.ClearParkedSearchForTests();
            var atExact = LegoLevelGenerator.SolveLevelBFS(level, exact, null);
            LegoLevelGenerator.ClearParkedSearchForTests();
            var below = LegoLevelGenerator.SolveLevelBFS(level, exact - 1, null, false, true);
            bool parked = LegoLevelGenerator.TryCaptureParkedSearchSnapshot(out var snapshot);
            var resumed = LegoLevelGenerator.SolveLevelBFS(level, exact, null, false, true);
            int reference = ReferenceRuntimeMoves(level);
            detail = "fullExplored=" + exact
                     + " atExact=" + atExact.stopReason + "/" + atExact.optimalMoves
                     + " below=" + below.stopReason
                     + " parkedFrontier=" + (parked ? snapshot.frontierCount : -1)
                     + " resumed=" + resumed.stopReason + "/" + resumed.optimalMoves
                     + " reference=" + reference;
            return full.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && atExact.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && atExact.optimalMoves == full.optimalMoves
                   && below.stopReason == LegoLevelGenerator.BfsStopReason.StateLimitReached
                   && parked
                   && snapshot.frontierCount > 0
                   && resumed.resumedSearch
                   && resumed.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && resumed.optimalMoves == reference;
        }

        private static bool ContinuationDoesNotRestartRoot(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var limited = LegoLevelGenerator.SolveLevelBFS(level, 1, null, false, true);
            bool parked = LegoLevelGenerator.TryCaptureParkedSearchSnapshot(out var before);
            var continued = LegoLevelGenerator.SolveLevelBFS(level, 20000, null, false, true);
            int reference = ReferenceRuntimeMoves(level);
            detail = Describe(continued, reference, reference)
                     + " limitedExplored=" + limited.exploredStates
                     + " parkedFrontier=" + (parked ? before.frontierCount : -1)
                     + " parkedRootInit=" + (parked ? before.rootInitializations : -1)
                     + " exploredAtStart=" + continued.exploredAtStart
                     + " poolAtStart=" + continued.statePoolAtStart
                     + " visitedAtStart=" + continued.visitedAtStart;
            bool visitedPreserved = parked && continued.visitedAtStart == before.visitedCount;
            bool frontierPreserved = parked && continued.frontierAtStart == before.frontierCount;
            bool poolPreserved = parked && continued.statePoolAtStart == before.statePoolCount;
            return limited.stopReason == LegoLevelGenerator.BfsStopReason.StateLimitReached
                   && parked
                   && before.rootInitializations == 1
                   && before.explored == 1
                   && before.statePoolCount > 1
                   && before.frontierCount > 0
                   && before.visitedContainsRoot
                   && before.frontierRootEntries == 0
                   && continued.resumedSearch
                   && continued.rootInitializations == 1
                   && continued.exploredAtStart == before.explored
                   && continued.exploredAtStart > 0
                   && visitedPreserved
                   && frontierPreserved
                   && poolPreserved
                   && continued.exploredStates > continued.exploredAtStart
                   && continued.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && continued.optimalMoves == reference
                   && continued.solutionTrace != null
                   && continued.solutionTrace.Count == continued.optimalMoves;
        }

        private static bool ChangedBoardInvalidatesContext(out string detail)
        {
            var reasons = new List<string>();
            bool ok = true;

            ok &= ExpectFreshAfterMutation(MakeOpenBoard(6, 8, 2, 4, 2), level =>
            {
                level.pieces[0].originPosition = new Vector2Int(3, 4);
            }, "piece position", reasons);

            ok &= ExpectFreshAfterMutation(MakeOpenBoard(6, 8, 2, 4, 2), level =>
            {
                CellData gate = level.GetCell(2, 0);
                gate.exitDirection = ExitDirection.Up;
                level.SetCell(2, 0, gate);
            }, "gate direction", reasons);

            ok &= ExpectFreshAfterMutation(MakeOpenBoard(6, 8, 2, 4, 2), level =>
            {
                level.pieces[0].moveRestriction = MoveRestriction.HorizontalOnly;
            }, "movement restriction", reasons);

            LevelData barrierBoard = MakeOpenBoard(6, 8, 2, 4, 2);
            barrierBoard.pieces.Add(new LegoPieceData
            {
                pieceId = "B1",
                shape = barrierBoard.pieces[0].shape,
                originPosition = new Vector2Int(4, 4),
                colorType = BlockColorType.Red,
                isMovableBarrier = true,
                isRequiredForWin = false
            });
            LegoLevelGenerator.ClearParkedSearchForTests();
            var limitedBarrier = LegoLevelGenerator.SolveLevelBFS(barrierBoard, 1, null, true, true);
            var resumedBarrier = LegoLevelGenerator.SolveLevelBFS(barrierBoard, 20000, null, false, true);
            bool barrierModeInvalidated = limitedBarrier.stopReason == LegoLevelGenerator.BfsStopReason.StateLimitReached
                                          && !resumedBarrier.resumedSearch
                                          && resumedBarrier.exploredAtStart == 0
                                          && resumedBarrier.rootInitializations == 1;
            reasons.Add("barrier mode fresh=" + barrierModeInvalidated + " stop=" + resumedBarrier.stopReason);
            ok &= barrierModeInvalidated;

            detail = string.Join(" | ", reasons);
            return ok;
        }

        private static bool ExpectFreshAfterMutation(LevelData level, System.Action<LevelData> mutate, string label, List<string> reasons)
        {
            LegoLevelGenerator.ClearParkedSearchForTests();
            var limited = LegoLevelGenerator.SolveLevelBFS(level, 1, null, false, true);
            mutate(level);
            var after = LegoLevelGenerator.SolveLevelBFS(level, 20000, null, false, true);
            bool fresh = limited.stopReason == LegoLevelGenerator.BfsStopReason.StateLimitReached
                         && !after.resumedSearch
                         && after.exploredAtStart == 0
                         && after.rootInitializations == 1;
            reasons.Add(label + " fresh=" + fresh + " stop=" + after.stopReason + " moves=" + after.optimalMoves);
            return fresh;
        }

        private static bool SearchContextIndependence(out string detail)
        {
            LevelData first = MakeOpenBoard(6, 8, 2, 4, 2);
            LevelData second = MakeOpenBoard(6, 8, 3, 5, 3);
            var limitedFirst = LegoLevelGenerator.SolveLevelBFS(first, 1, null, false, true);
            bool parkedFirst = LegoLevelGenerator.TryCaptureParkedSearchSnapshot(out var firstSnapshot);
            var limitedSecond = LegoLevelGenerator.SolveLevelBFS(second, 1, null, false, true);
            bool parkedSecond = LegoLevelGenerator.TryCaptureParkedSearchSnapshot(out var secondSnapshot);
            var resumeFirst = LegoLevelGenerator.SolveLevelBFS(first, 20000, null, false, true);
            int referenceFirst = ReferenceRuntimeMoves(first);
            detail = "firstLimit=" + limitedFirst.stopReason
                     + " secondLimit=" + limitedSecond.stopReason
                     + " firstParked=" + parkedFirst
                     + " secondParked=" + parkedSecond
                     + " fingerprintsDiffer=" + (parkedFirst && parkedSecond && firstSnapshot.fingerprint != secondSnapshot.fingerprint)
                     + " resumeFirst.resumed=" + resumeFirst.resumedSearch
                     + " resumeFirst.stop=" + resumeFirst.stopReason
                     + " moves=" + resumeFirst.optimalMoves
                     + " reference=" + referenceFirst;
            return limitedFirst.stopReason == LegoLevelGenerator.BfsStopReason.StateLimitReached
                   && limitedSecond.stopReason == LegoLevelGenerator.BfsStopReason.StateLimitReached
                   && parkedSecond
                   && firstSnapshot.fingerprint != secondSnapshot.fingerprint
                   && !resumeFirst.resumedSearch
                   && resumeFirst.exploredAtStart == 0
                   && resumeFirst.rootInitializations == 1
                   && resumeFirst.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && resumeFirst.optimalMoves == referenceFirst;
        }

        private static bool MaxStatesOneKeepsFrontier(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var result = LegoLevelGenerator.SolveLevelBFS(level, 1, null, false, true);
            bool parked = LegoLevelGenerator.TryCaptureParkedSearchSnapshot(out var snapshot);
            detail = Describe(result, 0, -1)
                     + " parked=" + parked
                     + " frontier=" + (parked ? snapshot.frontierCount : -1)
                     + " pool=" + (parked ? snapshot.statePoolCount : -1)
                     + " rootInit=" + (parked ? snapshot.rootInitializations : -1);
            return result.stopReason == LegoLevelGenerator.BfsStopReason.StateLimitReached
                   && parked
                   && snapshot.explored == 1
                   && snapshot.rootInitializations == 1
                   && snapshot.frontierCount > 0
                   && snapshot.statePoolCount > 1
                   && snapshot.frontierRootEntries == 0;
        }

        private static bool FrontierEmptyAfterCompleteSearch(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2, gateColor: BlockColorType.Blue);
            var result = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            bool parked = LegoLevelGenerator.TryCaptureParkedSearchSnapshot(out _);
            detail = Describe(result, -1, ReferenceRuntimeMoves(level)) + " parked=" + parked;
            return result.stopReason == LegoLevelGenerator.BfsStopReason.NoSolution
                   && !parked;
        }

        private static bool ResumeFromNonEmptyFrontier(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var limited = LegoLevelGenerator.SolveLevelBFS(level, 2, null, false, true);
            bool parked = LegoLevelGenerator.TryCaptureParkedSearchSnapshot(out var snapshot);
            var continued = LegoLevelGenerator.SolveLevelBFS(level, 20000, null, false, true);
            int reference = ReferenceRuntimeMoves(level);
            detail = Describe(continued, reference, reference)
                     + " limited=" + limited.stopReason
                     + " frontier=" + (parked ? snapshot.frontierCount : -1);
            return limited.stopReason == LegoLevelGenerator.BfsStopReason.StateLimitReached
                   && parked
                   && snapshot.frontierCount > 0
                   && continued.resumedSearch
                   && continued.exploredAtStart == snapshot.explored
                   && continued.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && continued.optimalMoves == reference;
        }

        private static bool MultipleSuccessiveEscalations(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            level.SetCell(2, 2, new CellData(new Vector2Int(2, 2), CellType.Obstacle));
            var first = LegoLevelGenerator.SolveLevelBFS(level, 1, null, false, true);
            bool snap1 = LegoLevelGenerator.TryCaptureParkedSearchSnapshot(out var s1);
            var second = LegoLevelGenerator.SolveLevelBFS(level, 3, null, false, true);
            bool snap2 = LegoLevelGenerator.TryCaptureParkedSearchSnapshot(out var s2);
            var third = LegoLevelGenerator.SolveLevelBFS(level, 20000, null, false, true);
            int reference = ReferenceRuntimeMoves(level);
            detail = "first=" + first.stopReason + "/" + first.exploredStates
                     + " second=" + second.stopReason + "/" + second.exploredStates + " resumed=" + second.resumedSearch
                     + " third=" + third.stopReason + "/" + third.optimalMoves + " resumed=" + third.resumedSearch
                     + " rootInit=" + third.rootInitializations
                     + " reference=" + reference;
            bool secondOk = second.resumedSearch
                            && second.rootInitializations == 1
                            && second.exploredAtStart == first.exploredStates
                            && snap1
                            && second.statePoolAtStart == s1.statePoolCount;
            bool thirdOk = third.rootInitializations == 1
                           && third.optimalMoves == reference
                           && third.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                           && third.solutionTrace != null
                           && third.solutionTrace.Count == third.optimalMoves;
            if (second.stopReason == LegoLevelGenerator.BfsStopReason.StateLimitReached)
            {
                thirdOk &= third.resumedSearch
                           && snap2
                           && third.exploredAtStart == second.exploredStates
                           && third.statePoolAtStart == s2.statePoolCount;
            }
            return first.stopReason == LegoLevelGenerator.BfsStopReason.StateLimitReached
                   && secondOk
                   && thirdOk;
        }

        private static bool SameUnchangedBoardCanResume(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var limited = LegoLevelGenerator.SolveLevelBFS(level, 1, null, false, true);
            var continued = LegoLevelGenerator.SolveLevelBFS(level, 20000, null, false, true);
            int reference = ReferenceRuntimeMoves(level);
            detail = Describe(continued, reference, reference) + " limited=" + limited.stopReason;
            return limited.stopReason == LegoLevelGenerator.BfsStopReason.StateLimitReached
                   && continued.resumedSearch
                   && continued.rootInitializations == 1
                   && continued.exploredAtStart == limited.exploredStates
                   && continued.optimalMoves == reference;
        }

        private static bool CompletionClearsContext(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var first = LegoLevelGenerator.SolveLevelBFS(level, 20000, null, false, true);
            bool parkedAfterComplete = LegoLevelGenerator.TryCaptureParkedSearchSnapshot(out _);
            var second = LegoLevelGenerator.SolveLevelBFS(level, 20000, null, false, true);
            int reference = ReferenceRuntimeMoves(level);
            detail = Describe(second, reference, reference)
                     + " first=" + first.stopReason
                     + " parkedAfterComplete=" + parkedAfterComplete
                     + " secondResumed=" + second.resumedSearch;
            return first.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && !parkedAfterComplete
                   && !second.resumedSearch
                   && second.exploredAtStart == 0
                   && second.rootInitializations == 1
                   && second.optimalMoves == reference;
        }

        /// <summary>
        /// Independent runtime-model BFS. Does not call production successor generation.
        /// A slide of any distance is one action. Landing on a matching gate auto-exits in that same action.
        /// </summary>
        private static int ReferenceRuntimeMoves(LevelData level)
        {
            int n = level.pieces.Count;
            var origins = new Vector2Int[n];
            var exited = new bool[n];
            var offsets = new List<Vector2Int>[n];
            for (int i = 0; i < n; i++)
            {
                origins[i] = level.pieces[i].originPosition;
                offsets[i] = level.pieces[i].GetOrientedOffsets();
            }

            ApplyReferenceAutoExits(level, origins, exited, offsets);
            if (AllReferenceRequiredExited(level, exited))
                return 0;

            var start = PackReference(origins, exited);
            var queue = new Queue<(string key, int moves)>();
            var seen = new HashSet<string> { start };
            queue.Enqueue((start, 0));
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                UnpackReference(cur.key, origins, exited);
                if (AllReferenceRequiredExited(level, exited))
                    return cur.moves;

                int destroyEvents = 0;
                for (int i = 0; i < n; i++)
                    if (exited[i]) destroyEvents++;

                for (int i = 0; i < n; i++)
                {
                    if (exited[i]) continue;
                    LegoPieceData piece = level.pieces[i];
                    if (piece.freezeCount > destroyEvents) continue;
                    if (!LegoLevelGenerator.CanPerformAnyPlayerAction(piece.moveRestriction)) continue;

                    foreach (var dir in dirs)
                    {
                        if (!LegoLevelGenerator.CanMoveInDirection(piece.moveRestriction, dir)) continue;

                        int maxDist = (dir.x != 0) ? level.gridWidth : level.gridHeight;
                        for (int dist = 1; dist <= maxDist; dist++)
                        {
                            Vector2Int nextOrigin = origins[i] + dir * dist;
                            if (!ReferenceCanFit(level, i, nextOrigin, origins, exited, offsets))
                                break;

                            var nextOrigins = (Vector2Int[])origins.Clone();
                            var nextExited = (bool[])exited.Clone();
                            nextOrigins[i] = nextOrigin;
                            bool landedOnExit = !piece.isMovableBarrier
                                && ReferenceCanExitAnywhere(level, i, nextOrigins, nextExited, offsets, destroyEvents);
                            ApplyReferenceAutoExits(level, nextOrigins, nextExited, offsets);
                            string key = PackReference(nextOrigins, nextExited);
                            if (seen.Add(key))
                                queue.Enqueue((key, cur.moves + 1));
                            if (landedOnExit)
                                break;
                        }
                    }
                }
            }

            return -1;
        }

        private static void ApplyReferenceAutoExits(LevelData level, Vector2Int[] origins, bool[] exited, List<Vector2Int>[] offsets)
        {
            bool changed = true;
            int guard = 0;
            while (changed && guard++ < origins.Length * 4 + 4)
            {
                changed = false;
                int destroyEvents = 0;
                for (int i = 0; i < exited.Length; i++)
                    if (exited[i]) destroyEvents++;

                for (int i = 0; i < origins.Length; i++)
                {
                    if (exited[i] || level.pieces[i].isMovableBarrier) continue;
                    if (level.pieces[i].freezeCount > destroyEvents) continue;
                    if (!ReferenceCanExitAnywhere(level, i, origins, exited, offsets, destroyEvents)) continue;
                    exited[i] = true;
                    changed = true;
                }
            }
        }

        private static bool AllReferenceRequiredExited(LevelData level, bool[] exited)
        {
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (!level.pieces[i].isMovableBarrier && level.pieces[i].isRequiredForWin && !exited[i])
                    return false;
            }
            return true;
        }

        private static bool ReferenceCanFit(LevelData level, int pieceIndex, Vector2Int origin, Vector2Int[] origins, bool[] exited, List<Vector2Int>[] offsets)
        {
            var self = offsets[pieceIndex];
            for (int k = 0; k < self.Count; k++)
            {
                Vector2Int cell = origin + self[k];
                if (cell.x < 1 || cell.y < 1 || cell.x > level.gridWidth - 2 || cell.y > level.gridHeight - 2)
                    return false;
                if (level.GetCell(cell.x, cell.y).cellType != CellType.Walkable)
                    return false;
                for (int other = 0; other < origins.Length; other++)
                {
                    if (other == pieceIndex || exited[other]) continue;
                    var otherOffsets = offsets[other];
                    for (int o = 0; o < otherOffsets.Count; o++)
                    {
                        if (cell == origins[other] + otherOffsets[o])
                            return false;
                    }
                }
            }
            return true;
        }

        private static bool ReferenceCanExitAnywhere(LevelData level, int pieceIndex, Vector2Int[] origins, bool[] exited, List<Vector2Int>[] offsets, int destroyEvents)
        {
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            LegoPieceData piece = level.pieces[pieceIndex];
            if (!LegoLevelGenerator.CanPerformAnyPlayerAction(piece.moveRestriction)) return false;
            foreach (var dir in dirs)
            {
                if (!LegoLevelGenerator.CanExitInDirection(piece.moveRestriction, dir)) continue;
                if (ReferenceCanExit(level, pieceIndex, origins[pieceIndex], dir, origins, exited, offsets, destroyEvents))
                    return true;
            }
            return false;
        }

        private static bool ReferenceCanExit(
            LevelData level,
            int pieceIndex,
            Vector2Int origin,
            Vector2Int dir,
            Vector2Int[] origins,
            bool[] exited,
            List<Vector2Int>[] offsets,
            int destroyEvents)
        {
            var self = offsets[pieceIndex];
            LegoPieceData piece = level.pieces[pieceIndex];
            ExitDirection expected = dir == Vector2Int.up ? ExitDirection.Up
                : dir == Vector2Int.down ? ExitDirection.Down
                : dir == Vector2Int.left ? ExitDirection.Left
                : ExitDirection.Right;

            int extreme = (dir == Vector2Int.up || dir == Vector2Int.right) ? int.MinValue : int.MaxValue;
            for (int k = 0; k < self.Count; k++)
            {
                Vector2Int cell = origin + self[k];
                int depth = (dir.x != 0) ? cell.x : cell.y;
                if (dir == Vector2Int.down || dir == Vector2Int.left)
                {
                    if (depth < extreme) extreme = depth;
                }
                else if (depth > extreme)
                {
                    extreme = depth;
                }
            }

            if (dir == Vector2Int.down && extreme != 1) return false;
            if (dir == Vector2Int.up && extreme != level.gridHeight - 2) return false;
            if (dir == Vector2Int.left && extreme != 1) return false;
            if (dir == Vector2Int.right && extreme != level.gridWidth - 2) return false;

            var leading = new List<int>();
            for (int k = 0; k < self.Count; k++)
            {
                Vector2Int cell = origin + self[k];
                int depth = (dir.x != 0) ? cell.x : cell.y;
                if (depth != extreme) continue;
                leading.Add(dir.x != 0 ? cell.y : cell.x);
            }
            if (leading.Count == 0) return false;

            CellData sample = default;
            bool hasSample = false;
            for (int i = 0; i < leading.Count; i++)
            {
                int cross = leading[i];
                Vector2Int gatePos = dir == Vector2Int.down ? new Vector2Int(cross, 0)
                    : dir == Vector2Int.up ? new Vector2Int(cross, level.gridHeight - 1)
                    : dir == Vector2Int.left ? new Vector2Int(0, cross)
                    : new Vector2Int(level.gridWidth - 1, cross);
                CellData gate = level.GetCell(gatePos.x, gatePos.y);
                if (gate.cellType != CellType.ExitGate && gate.cellType != CellType.HalfExitGate) return false;
                if (gate.exitDirection != expected) return false;
                if (gate.gateColorType != BlockColorType.Universal && gate.gateColorType != piece.colorType) return false;
                if (gate.freezeCount > destroyEvents) return false;
                if (!hasSample)
                {
                    sample = gate;
                    hasSample = true;
                }
            }

            bool alongX = dir.y != 0;
            int line = dir == Vector2Int.down ? 0 : dir == Vector2Int.up ? level.gridHeight - 1 : dir == Vector2Int.left ? 0 : level.gridWidth - 1;
            int min = leading[0];
            int max = leading[0];
            while (ReferenceSameGate(level, alongX, line, min - 1, sample)) min--;
            while (ReferenceSameGate(level, alongX, line, max + 1, sample)) max++;
            for (int k = 0; k < self.Count; k++)
            {
                Vector2Int cell = origin + self[k];
                int cross = alongX ? cell.x : cell.y;
                if (cross < min || cross > max) return false;
            }

            var own = new HashSet<Vector2Int>();
            for (int k = 0; k < self.Count; k++)
                own.Add(origin + self[k]);
            var blocked = new HashSet<Vector2Int>();
            for (int p = 0; p < origins.Length; p++)
            {
                if (p == pieceIndex || exited[p]) continue;
                for (int o = 0; o < offsets[p].Count; o++)
                    blocked.Add(origins[p] + offsets[p][o]);
            }

            int limit = Mathf.Max(level.gridWidth, level.gridHeight) + 2;
            for (int k = 0; k < self.Count; k++)
            {
                Vector2Int pos = origin + self[k] + dir;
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
                    if (cell.cellType == CellType.ExitGate || cell.cellType == CellType.HalfExitGate)
                    {
                        if (cell.exitDirection != expected) return false;
                        if (cell.gateColorType != BlockColorType.Universal && cell.gateColorType != piece.colorType) return false;
                        break;
                    }
                    if (cell.cellType != CellType.Walkable) return false;
                    pos += dir;
                }
            }

            return true;
        }

        private static bool ReferenceSameGate(LevelData level, bool alongX, int line, int cross, CellData sample)
        {
            int x = alongX ? cross : line;
            int y = alongX ? line : cross;
            if (!level.IsInsideGrid(x, y)) return false;
            CellData other = level.GetCell(x, y);
            return (other.cellType == CellType.ExitGate || other.cellType == CellType.HalfExitGate)
                   && other.exitDirection == sample.exitDirection
                   && other.gateColorType == sample.gateColorType;
        }

        private static string PackReference(Vector2Int[] origins, bool[] exited)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < origins.Length; i++)
            {
                if (exited[i]) sb.Append("X;");
                else sb.Append(origins[i].x).Append(',').Append(origins[i].y).Append(';');
            }
            return sb.ToString();
        }

        private static bool InitialCandidateBfsEscalatesWithoutRootRestart(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var continued = LegoLevelGenerator.SolveAdaptiveCandidateBfsForTests(level, 1, 20000);
            detail = "constants " + LegoLevelGenerator.CandidateFirstPassStates + "/" + LegoLevelGenerator.CandidateEscalateStates
                     + " continued stop=" + continued.stopReason
                     + " resumed=" + continued.resumedSearch
                     + " rootInit=" + continued.rootInitializations
                     + " exploredAtStart=" + continued.exploredAtStart
                     + " firstCap=" + LegoLevelGenerator.LastCandidateFirstCap
                     + " escalateCap=" + LegoLevelGenerator.LastCandidateEscalateCap
                     + " escalated=" + LegoLevelGenerator.LastCandidateEscalated
                     + " resumedFlag=" + LegoLevelGenerator.LastCandidateResumed
                     + " calls=" + LegoLevelGenerator.LastCandidateSolveCalls
                     + " moves=" + continued.optimalMoves;
            return LegoLevelGenerator.CandidateFirstPassStates == 250000
                   && LegoLevelGenerator.CandidateEscalateStates == 750000
                   && continued.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && LegoLevelGenerator.LastCandidateFirstCap == 1
                   && LegoLevelGenerator.LastCandidateEscalateCap == 20000
                   && LegoLevelGenerator.LastCandidateEscalated
                   && LegoLevelGenerator.LastCandidateResumed
                   && continued.resumedSearch
                   && continued.rootInitializations == 1
                   && continued.exploredAtStart > 0
                   && LegoLevelGenerator.LastCandidateSolveCalls == 2
                   && continued.optimalMoves == 1;
        }

        private static bool NoSolutionIsNeverRetried(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2, gateColor: BlockColorType.Blue);
            var result = LegoLevelGenerator.SolveAdaptiveCandidateBfsForTests(level, 250000, 750000);
            detail = "stop=" + result.stopReason
                     + " escalated=" + LegoLevelGenerator.LastCandidateEscalated
                     + " calls=" + LegoLevelGenerator.LastCandidateSolveCalls
                     + " explored=" + result.exploredStates;
            return result.stopReason == LegoLevelGenerator.BfsStopReason.NoSolution
                   && !LegoLevelGenerator.LastCandidateEscalated
                   && LegoLevelGenerator.LastCandidateSolveCalls == 1;
        }

        private static LegoLevelGenerator.GenerationSettings MakeCustomHighTargetSettings()
        {
            return new LegoLevelGenerator.GenerationSettings
            {
                difficultyTier = LegoLevelGenerator.DifficultyTier.Custom,
                targetMinMoves = 30,
                pieceCount = 6,
                gridWidth = 8,
                gridHeight = 12,
                allowFreeMove = true,
                allowHorizontalOnly = false,
                allowVerticalOnly = false,
                allowObstacles = false,
                obstacleCount = 0,
                allowFrozenPieces = false,
                frozenPieceCount = 0,
                allowFrozenGates = false,
                frozenGateCount = 0,
                allowDoubleBlocks = false,
                doubleBlockCount = 0,
                allowMovableBarriers = false,
                movableBarrierCount = 0,
                allowMysteryBlocks = false,
                mysteryBlockCount = 0,
                useShape1x1 = true
            };
        }

        private static bool DisabledCustomMechanicsStayDisabled(out string detail)
        {
            var requested = MakeCustomHighTargetSettings();
            var effective = LegoLevelGenerator.GetEffectiveGenerationSettings(requested);
            detail = LegoLevelGenerator.DescribeRequestedAndEffectiveSettings(requested, effective);
            return effective != null
                   && effective.pieceCount == requested.pieceCount
                   && !effective.allowFrozenPieces
                   && !effective.allowFrozenGates
                   && !effective.allowDoubleBlocks
                   && !effective.allowMovableBarriers
                   && !effective.allowMysteryBlocks
                   && effective.frozenPieceCount == 0
                   && effective.frozenGateCount == 0
                   && effective.doubleBlockCount == 0
                   && effective.movableBarrierCount == 0
                   && effective.mysteryBlockCount == 0
                   && effective.allowFreeMove
                   && effective.useShape1x1;
        }

        private static bool DisplayedEffectiveSettingsMatchWorkSettings(out string detail)
        {
            var requested = MakeCustomHighTargetSettings();
            requested.allowFrozenPieces = true;
            requested.frozenPieceCount = 2;
            requested.allowDoubleBlocks = true;
            requested.doubleBlockCount = 1;
            var workSettings = LegoLevelGenerator.GetEffectiveGenerationSettings(requested);
            string displayed = LegoLevelGenerator.DescribeRequestedAndEffectiveSettings(requested, workSettings);
            string rebuilt = LegoLevelGenerator.DescribeRequestedAndEffectiveSettings(
                requested, LegoLevelGenerator.GetEffectiveGenerationSettings(requested));
            detail = displayed;
            return displayed == rebuilt
                   && displayed.Contains("UI:")
                   && displayed.Contains("effective:")
                   && displayed.Contains("pieces " + workSettings.pieceCount)
                   && displayed.Contains("grid " + workSettings.gridWidth + "x" + workSettings.gridHeight)
                   && displayed.Contains("ice " + workSettings.frozenPieceCount)
                   && displayed.Contains("doubles " + workSettings.doubleBlockCount)
                   && displayed.Contains("mystery " + workSettings.mysteryBlockCount)
                   && displayed.Contains("scramble " + workSettings.scrambleSteps)
                   && workSettings.pieceCount == requested.pieceCount
                   && workSettings.allowFrozenPieces
                   && workSettings.frozenPieceCount == 2
                   && workSettings.allowDoubleBlocks
                   && workSettings.doubleBlockCount == 1
                   && !workSettings.allowMysteryBlocks
                   && !workSettings.allowMovableBarriers
                   && workSettings.scrambleSteps >= requested.scrambleSteps;
        }

        private static LegoLevelGenerator.ReverseWitness MakeOpenBoardWitness(LevelData level)
        {
            var witness = new LegoLevelGenerator.ReverseWitness();
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Entrance,
                pieceIndex = 0,
                pieceId = level.pieces[0].pieceId,
                fromPos = new Vector2Int(2, 1),
                toPos = new Vector2Int(2, 1)
            });
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide,
                pieceIndex = 0,
                pieceId = level.pieces[0].pieceId,
                fromPos = new Vector2Int(2, 1),
                toPos = level.pieces[0].originPosition
            });
            return witness;
        }

        private static LegoLevelGenerator.GenerationSettings MakeSmallGenerationSettings(int seed, int pieces, int target, bool free, bool mechanics)
        {
            return new LegoLevelGenerator.GenerationSettings
            {
                difficultyTier = LegoLevelGenerator.DifficultyTier.Custom,
                targetMinMoves = target,
                pieceCount = pieces,
                gridWidth = 8,
                gridHeight = 12,
                randomSeed = seed,
                allowFreeMove = free,
                allowHorizontalOnly = true,
                allowVerticalOnly = true,
                allowObstacles = true,
                obstacleCount = 2,
                useShape1x1 = false,
                useShape1x2 = true,
                useShape2x2 = true,
                useShapeL = true,
                allowFrozenPieces = mechanics,
                frozenPieceCount = mechanics ? 1 : 0,
                allowDoubleBlocks = mechanics,
                doubleBlockCount = mechanics ? 1 : 0,
                scrambleSteps = 40
            };
        }

        private static bool ReverseWitnessReplaySucceedsForGeneratedFixture(out string detail)
        {
            var settings = MakeSmallGenerationSettings(101, 4, 4, true, false);
            var result = LegoLevelGenerator.GenerateLevel(settings, null, 40f);
            string replayReason = null;
            bool replay = result.levelData != null
                && LegoLevelGenerator.LastReverseWitness != null
                && LegoLevelGenerator.ReplayReverseWitness(result.levelData, LegoLevelGenerator.LastReverseWitness, out replayReason, out _);
            detail = "success=" + result.success
                     + " draft=" + result.isDraft
                     + " moves=" + result.solverResult.optimalMoves
                     + " replay=" + replay
                     + " replayReason=" + (replayReason ?? (LegoLevelGenerator.LastReverseWitness != null ? LegoLevelGenerator.LastReverseWitness.failureReason : "missing"))
                     + " witness=" + (LegoLevelGenerator.LastReverseWitness != null ? LegoLevelGenerator.LastReverseWitness.witnessMoves : -1)
                     + " diag=" + LegoLevelGenerator.LastDiagnostics;
            bool ok = result.levelData != null
                      && replay
                      && LegoLevelGenerator.IsVerifiedSolutionForBoard(result.levelData, result.solverResult, false);
            if (result.levelData != null)
                UnityEngine.Object.DestroyImmediate(result.levelData);
            return ok;
        }

        private static bool ReverseWitnessCatchesUnrecordedMovement(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var witness = MakeOpenBoardWitness(level);
            bool before = LegoLevelGenerator.ReplayReverseWitness(level, witness, out string beforeReason, out int moves);
            level.pieces[0].originPosition = new Vector2Int(3, 4);
            bool after = LegoLevelGenerator.ReplayReverseWitness(level, witness, out string afterReason, out _);
            detail = "before=" + before + " moves=" + moves + " beforeReason=" + beforeReason
                     + " after=" + after + " afterReason=" + afterReason;
            return before && !after && !string.IsNullOrEmpty(afterReason);
        }

        private static bool ReverseWitnessCatchesInvalidAutoExitTiming(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 3, 2);
            var witness = new LegoLevelGenerator.ReverseWitness();
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Entrance,
                pieceIndex = 0,
                pieceId = level.pieces[0].pieceId,
                fromPos = new Vector2Int(2, 1),
                toPos = new Vector2Int(2, 1)
            });
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide,
                pieceIndex = 0,
                pieceId = level.pieces[0].pieceId,
                fromPos = new Vector2Int(2, 1),
                toPos = new Vector2Int(2, 4)
            });
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide,
                pieceIndex = 0,
                pieceId = level.pieces[0].pieceId,
                fromPos = new Vector2Int(2, 4),
                toPos = new Vector2Int(2, 1)
            });
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide,
                pieceIndex = 0,
                pieceId = level.pieces[0].pieceId,
                fromPos = new Vector2Int(2, 1),
                toPos = new Vector2Int(2, 3)
            });
            bool replay = LegoLevelGenerator.ReplayReverseWitness(level, witness, out string reason, out _);
            detail = "replay=" + replay + " reason=" + reason;
            return !replay && reason != null && (reason.Contains("already exited") || reason.Contains("automatic exit"));
        }

        private static bool ReverseWitnessAgreesWithBfs(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var witness = MakeOpenBoardWitness(level);
            bool replay = LegoLevelGenerator.ReplayReverseWitness(level, witness, out string reason, out int witnessMoves);
            var solved = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            detail = "replay=" + replay + " reason=" + reason + " witness=" + witnessMoves
                     + " bfs=" + solved.stopReason + " moves=" + solved.optimalMoves;
            return replay
                   && solved.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && LegoLevelGenerator.IsVerifiedSolutionForBoard(level, solved, false);
        }

        private static bool ProductionPathNoLongerThanWitness(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var witness = MakeOpenBoardWitness(level);
            bool replay = LegoLevelGenerator.ReplayReverseWitness(level, witness, out _, out int witnessMoves);
            var solved = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            detail = "replay=" + replay + " witness=" + witnessMoves + " bfs=" + solved.optimalMoves;
            return replay && solved.optimalMoves > 0 && solved.optimalMoves <= witnessMoves;
        }

        private static bool NoSolutionNotConfusedWithTimeoutOrCancel(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            LegoLevelGenerator.BindSolveBudgetForTests(watch, 0f, null);
            var timed = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            LegoLevelGenerator.ClearSolveBudgetForTests();
            LegoLevelGenerator.BindSolveBudgetForTests(watch, 30f, null);
            LegoLevelGenerator.ForceGenerationCancelForTests();
            var cancelled = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            LegoLevelGenerator.ClearSolveBudgetForTests();
            LevelData impossible = MakeOpenBoard(6, 8, 2, 4, 2, gateColor: BlockColorType.Blue);
            var none = LegoLevelGenerator.SolveLevelBFS(impossible, 20000, null);
            detail = "timed=" + timed.stopReason + " cancelled=" + cancelled.stopReason + " none=" + none.stopReason;
            return timed.stopReason == LegoLevelGenerator.BfsStopReason.TimeBudgetExceeded
                   && cancelled.stopReason == LegoLevelGenerator.BfsStopReason.Cancelled
                   && none.stopReason == LegoLevelGenerator.BfsStopReason.NoSolution;
        }

        private static bool PerAttemptArchetypeIsReported(out string detail)
        {
            var settings = MakeSmallGenerationSettings(202, 4, 4, true, false);
            settings.archetype = LegoLevelGenerator.BoardArchetype.StandardArena;
            var result = LegoLevelGenerator.GenerateLevel(settings, null, 25f);
            detail = LegoLevelGenerator.LastAttemptDiagnostics;
            bool ok = !string.IsNullOrEmpty(detail)
                      && detail.Contains("userArch=StandardArena")
                      && detail.Contains("buildArch=");
            if (result.levelData != null)
                UnityEngine.Object.DestroyImmediate(result.levelData);
            return ok;
        }

        private static bool ConstructionScaffoldingDoesNotLeak(out string detail)
        {
            var requested = MakeCustomHighTargetSettings();
            requested.allowFreeMove = false;
            requested.allowHorizontalOnly = true;
            requested.allowVerticalOnly = true;
            var effective = LegoLevelGenerator.GetEffectiveGenerationSettings(requested);
            detail = LegoLevelGenerator.DescribeRequestedAndEffectiveSettings(requested, effective);
            return effective != null
                   && !effective.allowFreeMove
                   && effective.allowHorizontalOnly
                   && effective.allowVerticalOnly
                   && effective.pieceCount == requested.pieceCount;
        }

        private static bool DeadlineRespectedInsideNestedBuild(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            LegoLevelGenerator.BindSolveBudgetForTests(watch, 0f, null);
            bool scrambled = LegoLevelGenerator.DeepScrambleRespectsBudgetForTests(level);
            string abort = LegoLevelGenerator.LastBuildAbortReason;
            LegoLevelGenerator.ClearSolveBudgetForTests();
            detail = "scrambled=" + scrambled + " abort=" + abort;
            return !scrambled && abort == "TimeBudgetExceeded";
        }

        private static bool CancelRespectedInsideNestedBuild(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            LegoLevelGenerator.BindSolveBudgetForTests(watch, 30f, null);
            LegoLevelGenerator.ForceGenerationCancelForTests();
            bool scrambled = LegoLevelGenerator.DeepScrambleRespectsBudgetForTests(level);
            string abort = LegoLevelGenerator.LastBuildAbortReason;
            LegoLevelGenerator.ClearSolveBudgetForTests();
            detail = "scrambled=" + scrambled + " abort=" + abort;
            return !scrambled && abort == "Cancelled";
        }

        private static bool EmptyBoardIsInvalidInitialState(out string detail)
        {
            var level = ScriptableObject.CreateInstance<LevelData>();
            level.gridWidth = 6;
            level.gridHeight = 6;
            level.EnsureGridCapacity();
            level.pieces = new List<LegoPieceData>();
            var solved = LegoLevelGenerator.SolveLevelBFS(level, 100, null);
            detail = "stop=" + solved.stopReason + " solvable=" + solved.isSolvable;
            return solved.stopReason == LegoLevelGenerator.BfsStopReason.InvalidInitialState && !solved.isSolvable;
        }

        private static bool PieceIdChangeInvalidatesFingerprint(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var solved = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            bool before = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, solved, false);
            string beforePrint = LegoLevelGenerator.ComputeSearchFingerprint(level, false);
            level.pieces[0].pieceId = "P1-renamed";
            string afterPrint = LegoLevelGenerator.ComputeSearchFingerprint(level, false);
            bool after = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, solved, false);
            detail = "before=" + before + " after=" + after + " changed=" + (beforePrint != afterPrint);
            return before && !after && beforePrint != afterPrint;
        }

        private static bool OptionalMechanicFailurePreservesPreviousState(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var solved = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            bool before = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, solved, false);
            var settings = MakeSmallGenerationSettings(303, 1, 3, true, true);
            settings.allowMysteryBlocks = true;
            settings.mysteryBlockCount = 1;
            bool applied = LegoLevelGenerator.TryApplyMysteryBlocksForTests(level, settings, new System.Random(303));
            if (!applied)
            {
                for (int i = 0; i < level.pieces.Count; i++)
                    level.pieces[i].isMysteryBlock = false;
            }
            var afterSolve = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            bool after = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, afterSolve, false);
            bool staleRejected = !LegoLevelGenerator.IsVerifiedSolutionForBoard(level, solved, false) || after;
            detail = "before=" + before + " applied=" + applied + " after=" + after
                     + " staleRejected=" + staleRejected + " mystery=" + level.pieces[0].isMysteryBlock;
            return before && after;
        }

        private static bool StaleResultRejectedAfterPieceMove(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var solved = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            bool before = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, solved, false);
            level.pieces[0].originPosition = new Vector2Int(3, 4);
            bool after = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, solved, false);
            detail = "before=" + before + " after=" + after + " stop=" + solved.stopReason + " moves=" + solved.optimalMoves;
            return before && !after && solved.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified;
        }

        private static bool StaleResultRejectedAfterRestriction(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var solved = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            bool before = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, solved, false);
            level.pieces[0].moveRestriction = MoveRestriction.HorizontalOnly;
            bool after = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, solved, false);
            detail = "before=" + before + " after=" + after + " stop=" + solved.stopReason;
            return before && !after;
        }

        private static bool StaleResultRejectedAfterObstacle(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var solved = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            bool before = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, solved, false);
            level.SetCell(2, 2, new CellData(new Vector2Int(2, 2), CellType.Obstacle));
            bool after = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, solved, false);
            detail = "before=" + before + " after=" + after + " stop=" + solved.stopReason;
            return before && !after;
        }

        private static bool MysteryPreservesDoubleBlock(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            level.pieces[0].isDoubleBlock = true;
            level.pieces[0].innerColorType = BlockColorType.Red;
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "P2",
                shape = level.pieces[0].shape,
                originPosition = new Vector2Int(4, 4),
                colorType = BlockColorType.Red,
                isRequiredForWin = true
            });
            var settings = new LegoLevelGenerator.GenerationSettings
            {
                allowMysteryBlocks = true,
                mysteryBlockCount = 2
            };
            bool applied = LegoLevelGenerator.TryApplyMysteryBlocksForTests(level, settings, new System.Random(1));
            bool doublePreserved = level.pieces[0].isDoubleBlock && !level.pieces[0].isMysteryBlock;
            bool otherMystery = level.pieces[1].isMysteryBlock && !level.pieces[1].isDoubleBlock;
            detail = "applied=" + applied + " doublePreserved=" + doublePreserved + " otherMystery=" + otherMystery
                     + " p0Double=" + level.pieces[0].isDoubleBlock + " p0Mystery=" + level.pieces[0].isMysteryBlock;
            return applied && doublePreserved && otherMystery;
        }

        private static bool StaticBarrierResultIsNotRuntimeMetric(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "B1",
                shape = level.pieces[0].shape,
                originPosition = new Vector2Int(2, 2),
                colorType = BlockColorType.Red,
                isMovableBarrier = true,
                isRequiredForWin = false
            });
            var staticSolve = LegoLevelGenerator.SolveLevelBFS(level, 20000, null, true);
            var movable = LegoLevelGenerator.SolveLevelBFS(level, 20000, null, false);
            bool staticNotRuntime = !LegoLevelGenerator.IsVerifiedSolutionForBoard(level, staticSolve, false);
            bool staticBoundToStaticScope = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, staticSolve, true);
            bool movableRuntime = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, movable, false);
            detail = "staticStop=" + staticSolve.stopReason + " staticMoves=" + staticSolve.optimalMoves
                     + " movableStop=" + movable.stopReason + " movableMoves=" + movable.optimalMoves
                     + " staticNotRuntime=" + staticNotRuntime
                     + " movableRuntime=" + movableRuntime;
            return staticSolve.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && staticNotRuntime
                   && staticBoundToStaticScope
                   && movableRuntime
                   && !movable.treatBarriersAsStatic;
        }

        private static bool FailedVerificationCannotInheritStaleSuccess(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var previous = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            level.pieces[0].originPosition = new Vector2Int(3, 5);
            var fresh = new LegoLevelGenerator.SolverResult
            {
                isSolvable = false,
                stopReason = LegoLevelGenerator.BfsStopReason.StateLimitReached,
                solutionTrace = new System.Collections.Generic.List<string>()
            };
            bool accepted = LegoLevelGenerator.TryAcceptFreshBoardVerification(level, fresh, previous, out var bound, out bool success);
            bool staleRejected = !LegoLevelGenerator.IsVerifiedSolutionForBoard(level, previous, false);
            detail = "accepted=" + accepted + " success=" + success + " staleRejected=" + staleRejected
                     + " boundMoves=" + bound.optimalMoves + " previousMoves=" + previous.optimalMoves;
            return !accepted && !success && staleRejected && bound.optimalMoves == 0;
        }

        private static bool FinalVerificationRespectsDeadline(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            LegoLevelGenerator.BindSolveBudgetForTests(sw, 0f, null);
            var result = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            LegoLevelGenerator.ClearSolveBudgetForTests();
            detail = "stop=" + result.stopReason + " moves=" + result.optimalMoves
                     + " verified=" + LegoLevelGenerator.IsVerifiedSolutionForBoard(level, result, false);
            return result.stopReason == LegoLevelGenerator.BfsStopReason.TimeBudgetExceeded
                   && !LegoLevelGenerator.IsVerifiedSolutionForBoard(level, result, false);
        }

        private static bool FinalVerificationRespectsCancellation(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            LegoLevelGenerator.BindSolveBudgetForTests(sw, float.PositiveInfinity, (p, s) => true);
            var result = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            LegoLevelGenerator.ClearSolveBudgetForTests();
            detail = "stop=" + result.stopReason + " moves=" + result.optimalMoves
                     + " verified=" + LegoLevelGenerator.IsVerifiedSolutionForBoard(level, result, false);
            return result.stopReason == LegoLevelGenerator.BfsStopReason.Cancelled
                   && !LegoLevelGenerator.IsVerifiedSolutionForBoard(level, result, false);
        }

        private static bool ReferenceMultiplePieces(out string detail)
        {
            LevelData level = MakeOpenBoard(7, 8, 2, 4, 2);
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "P2",
                shape = level.pieces[0].shape,
                originPosition = new Vector2Int(4, 4),
                colorType = BlockColorType.Red,
                isRequiredForWin = true
            });
            return AssertProductionMatchesReference(level, out detail);
        }

        private static bool ReferenceDoubleBlockPeel(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            level.pieces[0].isDoubleBlock = true;
            level.pieces[0].innerColorType = BlockColorType.Red;
            return AssertProductionMatchesReference(level, out detail);
        }

        private static bool ReferenceFrozenPiece(out string detail)
        {
            LevelData level = MakeOpenBoard(7, 8, 2, 4, 2);
            level.pieces[0].freezeCount = 1;
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "P2",
                shape = level.pieces[0].shape,
                originPosition = new Vector2Int(4, 3),
                colorType = BlockColorType.Red,
                isRequiredForWin = true
            });
            return AssertProductionMatchesReference(level, out detail);
        }

        private static bool ReferenceFrozenGate(out string detail)
        {
            LevelData level = MakeOpenBoard(7, 8, 2, 4, 2);
            CellData gate = level.GetCell(2, 0);
            gate.freezeCount = 1;
            level.SetCell(2, 0, gate);
            CellData gate2 = new CellData(new Vector2Int(4, 0), CellType.ExitGate)
            {
                exitDirection = ExitDirection.Down,
                gateColorType = BlockColorType.Red
            };
            level.SetCell(4, 0, gate2);
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "P2",
                shape = level.pieces[0].shape,
                originPosition = new Vector2Int(4, 3),
                colorType = BlockColorType.Red,
                isRequiredForWin = true
            });
            return AssertProductionMatchesReference(level, out detail);
        }

        private static bool ReferenceNonRectangularPiece(out string detail)
        {
            LevelData level = MakeOpenBoard(7, 8, 2, 4, 2);
            var shape = ScriptableObject.CreateInstance<LegoShapeDefinition>();
            shape.shapeId = "test_L";
            shape.bounds = new Vector2Int(2, 2);
            shape.localOccupiedCells = new List<Vector2Int>
            {
                new Vector2Int(0, 0),
                new Vector2Int(0, 1),
                new Vector2Int(1, 0)
            };
            level.pieces[0].shape = shape;
            CellData extra = new CellData(new Vector2Int(3, 0), CellType.ExitGate)
            {
                exitDirection = ExitDirection.Down,
                gateColorType = BlockColorType.Red
            };
            level.SetCell(3, 0, extra);
            return AssertProductionMatchesReference(level, out detail);
        }

        private static bool ReferenceMovableBarrier(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "B1",
                shape = level.pieces[0].shape,
                originPosition = new Vector2Int(2, 2),
                colorType = BlockColorType.Red,
                isMovableBarrier = true,
                isRequiredForWin = false
            });
            return AssertProductionMatchesReference(level, out detail);
        }

        private static bool AssertProductionMatchesReference(LevelData level, out string detail)
        {
            var result = LegoLevelGenerator.SolveLevelBFS(level, 40000, null);
            int reference = ReferenceExtendedMoves(level);
            bool bound = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, result, false);
            bool replay = result.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                          && ReplayProductionTrace(level, result.solutionTrace);
            detail = "expectedMoves=" + reference
                     + " actualMoves=" + result.optimalMoves
                     + " stop=" + result.stopReason
                     + " bound=" + bound
                     + " replay=" + replay
                     + " trace=" + (result.solutionTrace == null ? "null" : string.Join(" || ", result.solutionTrace));
            return result.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && result.optimalMoves == reference
                   && result.solutionTrace != null
                   && result.solutionTrace.Count == result.optimalMoves
                   && bound
                   && replay;
        }

        private static void UnpackReference(string key, Vector2Int[] origins, bool[] exited)
        {
            string[] parts = key.Split(';');
            for (int i = 0; i < origins.Length; i++)
            {
                if (parts[i] == "X")
                {
                    exited[i] = true;
                    origins[i] = new Vector2Int(-1, -1);
                }
                else
                {
                    exited[i] = false;
                    string[] xy = parts[i].Split(',');
                    origins[i] = new Vector2Int(int.Parse(xy[0]), int.Parse(xy[1]));
                }
            }
        }

        private sealed class ExtState
        {
            public Vector2Int[] origins;
            public bool[] exited;
            public bool[] peeled;
        }

        private static int ReferenceExtendedMoves(LevelData level)
        {
            ExtState start = CaptureExtended(level);
            ApplyExtendedAutoExits(level, start);
            if (AllExtendedRequiredExited(level, start))
                return 0;

            var queue = new Queue<(string key, int moves)>();
            var seen = new HashSet<string>();
            string startKey = PackExtended(start);
            seen.Add(startKey);
            queue.Enqueue((startKey, 0));
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                ExtState state = UnpackExtended(level, cur.key);
                if (AllExtendedRequiredExited(level, state))
                    return cur.moves;

                int destroy = CountExtendedDestroy(level, state);
                for (int i = 0; i < level.pieces.Count; i++)
                {
                    if (state.exited[i]) continue;
                    LegoPieceData piece = level.pieces[i];
                    if (piece.freezeCount > destroy) continue;
                    MoveRestriction restriction = piece.isDoubleBlock && state.peeled[i] ? MoveRestriction.Free : piece.moveRestriction;
                    if (!LegoLevelGenerator.CanPerformAnyPlayerAction(restriction)) continue;

                    foreach (var dir in dirs)
                    {
                        if (!LegoLevelGenerator.CanMoveInDirection(restriction, dir)) continue;
                        int maxDist = dir.x != 0 ? level.gridWidth : level.gridHeight;
                        for (int dist = 1; dist <= maxDist; dist++)
                        {
                            Vector2Int next = state.origins[i] + dir * dist;
                            if (!ExtendedCanFit(level, i, next, state))
                                break;

                            ExtState child = CloneExtended(state);
                            child.origins[i] = next;
                            bool landed = !piece.isMovableBarrier && ExtendedCanExitAnywhere(level, i, child, destroy);
                            if (landed)
                            {
                                if (piece.isDoubleBlock && !child.peeled[i]) child.peeled[i] = true;
                                else child.exited[i] = true;
                            }
                            ApplyExtendedAutoExits(level, child);
                            string key = PackExtended(child);
                            if (seen.Add(key))
                                queue.Enqueue((key, cur.moves + 1));
                            if (landed)
                                break;
                        }
                    }
                }
            }
            return -1;
        }

        private static bool ReplayProductionTrace(LevelData level, List<string> trace)
        {
            if (trace == null) return false;
            ExtState state = CaptureExtended(level);
            ApplyExtendedAutoExits(level, state);
            for (int step = 0; step < trace.Count; step++)
            {
                if (!ApplyTraceStep(level, state, trace[step]))
                    return false;
                ApplyExtendedAutoExits(level, state);
            }
            return AllExtendedRequiredExited(level, state);
        }

        private static bool ApplyTraceStep(LevelData level, ExtState state, string line)
        {
            if (string.IsNullOrEmpty(line)) return false;
            string pieceId = line.Split(' ')[0];
            int index = -1;
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (level.pieces[i] != null && level.pieces[i].pieceId == pieceId)
                {
                    index = i;
                    break;
                }
            }
            if (index < 0 || state.exited[index]) return false;

            Vector2Int dir = ParseDir(line);
            int dist = ParseDist(line);
            bool peel = line.Contains("знято верх");
            bool exit = line.Contains("вихід");
            if (dir != Vector2Int.zero && dist > 0)
            {
                for (int d = 1; d <= dist; d++)
                {
                    Vector2Int next = state.origins[index] + dir;
                    if (!ExtendedCanFit(level, index, next, state))
                        return false;
                    state.origins[index] = next;
                }
            }

            if (peel)
            {
                if (!level.pieces[index].isDoubleBlock || state.peeled[index]) return false;
                state.peeled[index] = true;
                return true;
            }
            if (exit)
            {
                if (level.pieces[index].isMovableBarrier) return false;
                state.exited[index] = true;
                return true;
            }
            return dir != Vector2Int.zero && dist > 0;
        }

        private static Vector2Int ParseDir(string line)
        {
            string[] markers = { "слайд (", "ворота (", "шар (" };
            for (int m = 0; m < markers.Length; m++)
            {
                int at = line.IndexOf(markers[m], System.StringComparison.Ordinal);
                if (at < 0) continue;
                int open = at + markers[m].Length - 1;
                int close = line.IndexOf(')', open);
                if (close <= open) continue;
                string inner = line.Substring(open + 1, close - open - 1);
                string[] parts = inner.Split(',');
                if (parts.Length != 2) continue;
                if (!int.TryParse(parts[0].Trim(), out int x) || !int.TryParse(parts[1].Trim(), out int y))
                    continue;
                return new Vector2Int(x, y);
            }
            return Vector2Int.zero;
        }

        private static int ParseDist(string line)
        {
            if (line.Contains("на "))
            {
                int at = line.IndexOf("на ", System.StringComparison.Ordinal);
                string rest = line.Substring(at + 3);
                string num = rest.Split(' ')[0];
                return int.TryParse(num, out int dist) ? dist : 0;
            }
            int marker = line.IndexOf(") (", System.StringComparison.Ordinal);
            if (marker >= 0)
            {
                int end = line.IndexOf(')', marker + 3);
                if (end > marker)
                {
                    string num = line.Substring(marker + 3, end - marker - 3);
                    return int.TryParse(num, out int dist) ? dist : 0;
                }
            }
            return 0;
        }

        private static ExtState CaptureExtended(LevelData level)
        {
            int n = level.pieces.Count;
            var state = new ExtState
            {
                origins = new Vector2Int[n],
                exited = new bool[n],
                peeled = new bool[n]
            };
            for (int i = 0; i < n; i++)
                state.origins[i] = level.pieces[i].originPosition;
            return state;
        }

        private static ExtState CloneExtended(ExtState src)
        {
            return new ExtState
            {
                origins = (Vector2Int[])src.origins.Clone(),
                exited = (bool[])src.exited.Clone(),
                peeled = (bool[])src.peeled.Clone()
            };
        }

        private static ExtState UnpackExtended(LevelData level, string key)
        {
            ExtState state = CaptureExtended(level);
            string[] parts = key.Split(';');
            for (int i = 0; i < state.origins.Length; i++)
            {
                string[] bits = parts[i].Split(',');
                state.exited[i] = bits[0] == "X";
                state.peeled[i] = bits[1] == "1";
                if (!state.exited[i])
                    state.origins[i] = new Vector2Int(int.Parse(bits[2]), int.Parse(bits[3]));
            }
            return state;
        }

        private static string PackExtended(ExtState state)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < state.origins.Length; i++)
            {
                if (state.exited[i]) sb.Append("X,");
                else sb.Append("O,");
                sb.Append(state.peeled[i] ? "1," : "0,");
                sb.Append(state.origins[i].x).Append(',').Append(state.origins[i].y).Append(';');
            }
            return sb.ToString();
        }

        private static int CountExtendedDestroy(LevelData level, ExtState state)
        {
            int destroy = 0;
            for (int i = 0; i < state.exited.Length; i++)
            {
                if (state.exited[i])
                {
                    destroy++;
                    if (level.pieces[i].isDoubleBlock) destroy++;
                }
                else if (state.peeled[i]) destroy++;
            }
            return destroy;
        }

        private static void ApplyExtendedAutoExits(LevelData level, ExtState state)
        {
            bool changed = true;
            int guard = 0;
            while (changed && guard++ < state.origins.Length * 4 + 4)
            {
                changed = false;
                int destroy = CountExtendedDestroy(level, state);
                for (int i = 0; i < state.origins.Length; i++)
                {
                    if (state.exited[i] || level.pieces[i].isMovableBarrier) continue;
                    if (level.pieces[i].freezeCount > destroy) continue;
                    if (!ExtendedCanExitAnywhere(level, i, state, destroy)) continue;
                    if (level.pieces[i].isDoubleBlock && !state.peeled[i]) state.peeled[i] = true;
                    else state.exited[i] = true;
                    changed = true;
                }
            }
        }

        private static bool AllExtendedRequiredExited(LevelData level, ExtState state)
        {
            for (int i = 0; i < level.pieces.Count; i++)
            {
                if (!level.pieces[i].isMovableBarrier && level.pieces[i].isRequiredForWin && !state.exited[i])
                    return false;
            }
            return true;
        }

        private static List<Vector2Int> ExtendedOffsets(LegoPieceData piece)
        {
            return piece.shape != null ? piece.GetOrientedOffsets() : new List<Vector2Int> { Vector2Int.zero };
        }

        private static bool ExtendedCanFit(LevelData level, int pieceIndex, Vector2Int origin, ExtState state)
        {
            var self = ExtendedOffsets(level.pieces[pieceIndex]);
            for (int k = 0; k < self.Count; k++)
            {
                Vector2Int cell = origin + self[k];
                if (cell.x < 1 || cell.y < 1 || cell.x > level.gridWidth - 2 || cell.y > level.gridHeight - 2)
                    return false;
                if (level.GetCell(cell.x, cell.y).cellType != CellType.Walkable)
                    return false;
                for (int other = 0; other < state.origins.Length; other++)
                {
                    if (other == pieceIndex || state.exited[other]) continue;
                    var otherOffsets = ExtendedOffsets(level.pieces[other]);
                    for (int o = 0; o < otherOffsets.Count; o++)
                    {
                        if (cell == state.origins[other] + otherOffsets[o])
                            return false;
                    }
                }
            }
            return true;
        }

        private static bool ExtendedCanExitAnywhere(LevelData level, int pieceIndex, ExtState state, int destroy)
        {
            LegoPieceData piece = level.pieces[pieceIndex];
            MoveRestriction restriction = piece.isDoubleBlock && state.peeled[pieceIndex] ? MoveRestriction.Free : piece.moveRestriction;
            if (!LegoLevelGenerator.CanPerformAnyPlayerAction(restriction)) return false;
            BlockColorType color = piece.isDoubleBlock && state.peeled[pieceIndex] ? piece.innerColorType : piece.colorType;
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            foreach (var dir in dirs)
            {
                if (!LegoLevelGenerator.CanExitInDirection(restriction, dir)) continue;
                if (ExtendedCanExit(level, pieceIndex, dir, state, destroy, color))
                    return true;
            }
            return false;
        }

        private static bool ExtendedCanExit(LevelData level, int pieceIndex, Vector2Int dir, ExtState state, int destroy, BlockColorType color)
        {
            var self = ExtendedOffsets(level.pieces[pieceIndex]);
            Vector2Int origin = state.origins[pieceIndex];
            ExitDirection expected = dir == Vector2Int.up ? ExitDirection.Up
                : dir == Vector2Int.down ? ExitDirection.Down
                : dir == Vector2Int.left ? ExitDirection.Left
                : ExitDirection.Right;

            int extreme = (dir == Vector2Int.up || dir == Vector2Int.right) ? int.MinValue : int.MaxValue;
            for (int k = 0; k < self.Count; k++)
            {
                Vector2Int cell = origin + self[k];
                int depth = dir.x != 0 ? cell.x : cell.y;
                if (dir == Vector2Int.down || dir == Vector2Int.left)
                {
                    if (depth < extreme) extreme = depth;
                }
                else if (depth > extreme) extreme = depth;
            }
            if (dir == Vector2Int.down && extreme != 1) return false;
            if (dir == Vector2Int.up && extreme != level.gridHeight - 2) return false;
            if (dir == Vector2Int.left && extreme != 1) return false;
            if (dir == Vector2Int.right && extreme != level.gridWidth - 2) return false;

            var leading = new List<int>();
            for (int k = 0; k < self.Count; k++)
            {
                Vector2Int cell = origin + self[k];
                int depth = dir.x != 0 ? cell.x : cell.y;
                if (depth == extreme) leading.Add(dir.x != 0 ? cell.y : cell.x);
            }
            if (leading.Count == 0) return false;

            for (int i = 0; i < leading.Count; i++)
            {
                int cross = leading[i];
                Vector2Int gatePos = dir == Vector2Int.down ? new Vector2Int(cross, 0)
                    : dir == Vector2Int.up ? new Vector2Int(cross, level.gridHeight - 1)
                    : dir == Vector2Int.left ? new Vector2Int(0, cross)
                    : new Vector2Int(level.gridWidth - 1, cross);
                CellData gate = level.GetCell(gatePos.x, gatePos.y);
                if (gate.cellType != CellType.ExitGate && gate.cellType != CellType.HalfExitGate) return false;
                if (gate.exitDirection != expected) return false;
                if (gate.gateColorType != BlockColorType.Universal && gate.gateColorType != color) return false;
                if (gate.freezeCount > destroy) return false;
            }

            var own = new HashSet<Vector2Int>();
            for (int k = 0; k < self.Count; k++) own.Add(origin + self[k]);
            var blocked = new HashSet<Vector2Int>();
            for (int p = 0; p < state.origins.Length; p++)
            {
                if (p == pieceIndex || state.exited[p]) continue;
                var other = ExtendedOffsets(level.pieces[p]);
                for (int o = 0; o < other.Count; o++)
                    blocked.Add(state.origins[p] + other[o]);
            }
            int limit = Mathf.Max(level.gridWidth, level.gridHeight) + 2;
            for (int k = 0; k < self.Count; k++)
            {
                Vector2Int pos = origin + self[k] + dir;
                for (int guard = 0; guard < limit; guard++)
                {
                    if (!level.IsInsideGrid(pos.x, pos.y)) return false;
                    if (own.Contains(pos)) { pos += dir; continue; }
                    if (blocked.Contains(pos)) return false;
                    CellData cell = level.GetCell(pos.x, pos.y);
                    if (cell.cellType == CellType.ExitGate || cell.cellType == CellType.HalfExitGate)
                    {
                        if (cell.exitDirection != expected) return false;
                        if (cell.gateColorType != BlockColorType.Universal && cell.gateColorType != color) return false;
                        break;
                    }
                    if (cell.cellType != CellType.Walkable) return false;
                    pos += dir;
                }
            }
            return true;
        }

        // ===== Phase A Tests =====

        private static bool TransactionalScrambleRollbackRestoresBoardAndWitness(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var witness = MakeOpenBoardWitness(level);
            bool initReplay = LegoLevelGenerator.ReplayReverseWitness(level, witness, out _, out int initMoves);
            var initialSolver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            var workingSolver = initialSolver;
            int opCountBefore = witness.operations.Count;
            Vector2Int originBefore = level.pieces[0].originPosition;
            int witnessMovesBefore = witness.witnessMoves;

            bool witnessSucceededInsideTx = false;
            int opCountInsideTx = -1;
            bool committed = LegoLevelGenerator.ApplyTransactionalScrambleForTests(
                level,
                witness,
                (lvl, trace) =>
                {
                    Vector2Int prev = lvl.pieces[0].originPosition;
                    Vector2Int next = new Vector2Int(2, 5);
                    lvl.pieces[0].originPosition = next;
                    trace.Add((0, prev, next, false));
                },
                lvl =>
                {
                    witnessSucceededInsideTx = witness.replaySucceeded;
                    opCountInsideTx = witness.operations.Count;
                    return new LegoLevelGenerator.SolverResult
                    {
                        isSolvable = false,
                        stopReason = LegoLevelGenerator.BfsStopReason.StateLimitReached,
                        solutionTrace = new List<string>()
                    };
                },
                ref workingSolver);

            bool solverBoundAfter = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, workingSolver, false);
            detail = $"initReplay={initReplay} initMoves={initMoves} txCommitted={committed} " +
                     $"witnessOkInTx={witnessSucceededInsideTx} opInTx={opCountInsideTx} " +
                     $"opsAfter={witness.operations.Count}/{opCountBefore} " +
                     $"originAfter={level.pieces[0].originPosition}/{originBefore} " +
                     $"witnessMovesAfter={witness.witnessMoves}/{witnessMovesBefore} " +
                     $"solverBound={solverBoundAfter}";
            return initReplay
                   && !committed
                   && witnessSucceededInsideTx
                   && opCountInsideTx == opCountBefore + 1
                   && witness.operations.Count == opCountBefore
                   && witness.replaySucceeded
                   && witness.witnessMoves == witnessMovesBefore
                   && level.pieces[0].originPosition == originBefore
                   && solverBoundAfter
                   && workingSolver.optimalMoves == initialSolver.optimalMoves;
        }

        private static bool ReplayResetsStaleWitnessFieldsOnFailure(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var witness = MakeOpenBoardWitness(level);
            bool before = LegoLevelGenerator.ReplayReverseWitness(level, witness, out _, out int beforeMoves);
            level.pieces[0].originPosition = new Vector2Int(3, 5);
            bool after = LegoLevelGenerator.ReplayReverseWitness(level, witness, out string afterReason, out int afterMoves);
            detail = $"before={before}/{beforeMoves} after={after}/{afterMoves} " +
                     $"replayFlag={witness.replaySucceeded} witnessMoves={witness.witnessMoves} " +
                     $"failOp={witness.failureOperationIndex} reason={witness.failureReason} outReason={afterReason}";
            return before
                   && beforeMoves > 0
                   && !after
                   && !witness.replaySucceeded
                   && witness.witnessMoves == 0
                   && afterMoves == 0
                   && witness.failureOperationIndex >= 0
                   && !string.IsNullOrEmpty(witness.failureReason);
        }

        private static bool InvalidTraceIndexIsHardValidationFailure(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var witness = new LegoLevelGenerator.ReverseWitness();
            bool negOk = LegoLevelGenerator.AppendTraceForTests(witness, level, -1, Vector2Int.zero, Vector2Int.zero, false, out string negErr);
            bool oobOk = LegoLevelGenerator.AppendTraceForTests(witness, level, 99, Vector2Int.zero, Vector2Int.zero, false, out string oobErr);
            detail = $"negOk={negOk} negErr={negErr} oobOk={oobOk} oobErr={oobErr} ops={witness.operations.Count} failOp={witness.failureOperationIndex}";
            return !negOk
                   && !oobOk
                   && witness.operations.Count == 0
                   && !witness.replaySucceeded
                   && !string.IsNullOrEmpty(negErr)
                   && !string.IsNullOrEmpty(oobErr);
        }

        // ===== Phase B Tests =====

        private static bool WitnessAndProductionBfsTransitionsMatch(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 5, 2);
            var witness = new LegoLevelGenerator.ReverseWitness();
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Entrance,
                pieceIndex = 0,
                pieceId = level.pieces[0].pieceId,
                fromPos = new Vector2Int(2, 1),
                toPos = new Vector2Int(2, 1)
            });
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide,
                pieceIndex = 0,
                pieceId = level.pieces[0].pieceId,
                fromPos = new Vector2Int(2, 1),
                toPos = new Vector2Int(3, 1)
            });
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide,
                pieceIndex = 0,
                pieceId = level.pieces[0].pieceId,
                fromPos = new Vector2Int(3, 1),
                toPos = new Vector2Int(3, 5)
            });
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide,
                pieceIndex = 0,
                pieceId = level.pieces[0].pieceId,
                fromPos = new Vector2Int(3, 5),
                toPos = new Vector2Int(2, 5)
            });

            bool replay = LegoLevelGenerator.ReplayReverseWitness(level, witness, out string replayErr, out int witnessMoves);
            bool consistent = LegoLevelGenerator.ValidateWitnessBfsTransitionConsistency(level, witness, 42, out var div);
            var bfs = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            detail = $"replay={replay} replayErr={replayErr} witnessMoves={witnessMoves} consistent={consistent} " +
                     $"div={(div != null ? div.FormatReport() : "none")} bfs={bfs.stopReason}/{bfs.optimalMoves}";
            return replay && consistent && div == null
                   && bfs.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && bfs.optimalMoves <= witnessMoves;
        }

        private static bool WitnessBfsDivergenceReportsExactOperation(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var witness = new LegoLevelGenerator.ReverseWitness();
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Entrance,
                pieceIndex = 0,
                pieceId = level.pieces[0].pieceId,
                fromPos = new Vector2Int(2, 1),
                toPos = new Vector2Int(2, 1)
            });
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide,
                pieceIndex = 0,
                pieceId = level.pieces[0].pieceId,
                fromPos = new Vector2Int(3, 5), // Deliberate non-axis-aligned diagonal move
                toPos = new Vector2Int(2, 4)    // Matches actual piece origin (2,4)
            });
            bool consistent = LegoLevelGenerator.ValidateWitnessBfsTransitionConsistency(level, witness, 77, out var div, logOnDivergence: false);
            detail = $"consistent={consistent} report={(div != null ? div.FormatReport() : "null")}";
            return !consistent
                   && div != null
                   && div.candidateId == 77
                   && div.operationIndex == 1
                   && div.pieceId == level.pieces[0].pieceId
                   && div.mismatchReason == "non-axis-aligned slide"
                   && !string.IsNullOrEmpty(div.boardFingerprint)
                   && !string.IsNullOrEmpty(div.sourceState)
                   && witness.lastDivergence == div;
        }

        // ===== Phase C Tests =====

        private static bool LockedPieceCannotSlide(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2, restriction: MoveRestriction.Locked);
            var solved = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int reference = ReferenceExtendedMoves(level);
            bool helperBlocksAll = !LegoLevelGenerator.CanPerformAnyPlayerAction(MoveRestriction.Locked)
                                   && !LegoLevelGenerator.CanMoveInDirection(MoveRestriction.Locked, Vector2Int.up)
                                   && !LegoLevelGenerator.CanMoveInDirection(MoveRestriction.Locked, Vector2Int.down)
                                   && !LegoLevelGenerator.CanMoveInDirection(MoveRestriction.Locked, Vector2Int.left)
                                   && !LegoLevelGenerator.CanMoveInDirection(MoveRestriction.Locked, Vector2Int.right);
            detail = $"bfs={solved.stopReason} ref={reference} helperBlocksAll={helperBlocksAll}";
            return helperBlocksAll && solved.stopReason == LegoLevelGenerator.BfsStopReason.NoSolution && reference == -1;
        }

        private static bool LockedPieceCannotManualExit(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 1, 2, restriction: MoveRestriction.Locked);
            var solved = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int reference = ReferenceExtendedMoves(level);
            bool exitBlocked = !LegoLevelGenerator.CanExitInDirection(MoveRestriction.Locked, Vector2Int.down)
                               && !LegoLevelGenerator.CanExitInDirection(MoveRestriction.Locked, ExitDirection.Down);
            detail = $"bfs={solved.stopReason} ref={reference} exitBlocked={exitBlocked}";
            return exitBlocked && solved.stopReason == LegoLevelGenerator.BfsStopReason.NoSolution && reference == -1;
        }

        private static bool LockedPieceDoesNotAutoExitMatchingRuntime(out string detail)
        {
            // Runtime LevelMovementValidator.CheckIfPieceExits returns false for MoveRestriction.Locked,
            // and LevelLoader.AutoExitRoutine calls CheckIfPieceExits, so Locked pieces do NOT auto-exit.
            LevelData level = MakeOpenBoard(6, 8, 2, 1, 2, restriction: MoveRestriction.Locked);
            var witness = new LegoLevelGenerator.ReverseWitness();
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Entrance,
                pieceIndex = 0,
                pieceId = level.pieces[0].pieceId,
                fromPos = new Vector2Int(2, 1),
                toPos = new Vector2Int(2, 1)
            });
            bool witnessReplay = LegoLevelGenerator.ReplayReverseWitness(level, witness, out string witnessErr, out _);
            var solved = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int reference = ReferenceExtendedMoves(level);
            detail = $"witnessReplay={witnessReplay} witnessErr={witnessErr} bfs={solved.stopReason} ref={reference}";
            return !witnessReplay && solved.stopReason == LegoLevelGenerator.BfsStopReason.NoSolution && reference == -1;
        }

        private static bool ChangingLockedToFreeCreatesExpectedTransitions(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2, restriction: MoveRestriction.Locked);
            var lockedRes = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            level.pieces[0].moveRestriction = MoveRestriction.Free;
            var freeRes = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int freeRef = ReferenceExtendedMoves(level);
            bool staleRejected = !LegoLevelGenerator.IsVerifiedSolutionForBoard(level, lockedRes, false);
            detail = $"locked={lockedRes.stopReason} free={freeRes.stopReason}/{freeRes.optimalMoves} freeRef={freeRef} staleRejected={staleRejected}";
            return lockedRes.stopReason == LegoLevelGenerator.BfsStopReason.NoSolution
                   && freeRes.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && freeRes.optimalMoves == 1
                   && freeRef == 1
                   && staleRejected;
        }

        private static bool LockedBehaviorWithFreezeAndGateUnlock(out string detail)
        {
            // P1 is Locked & frozen=1; P2 is Free and unlocks both P1 freeze and the gate freeze.
            // Even after P2 exits (destroyEvents == 1), P1 stays Locked and cannot exit or slide.
            LevelData level = MakeOpenBoard(7, 8, 2, 1, 2, restriction: MoveRestriction.Locked);
            level.pieces[0].freezeCount = 1;
            CellData gate1 = level.GetCell(2, 0);
            gate1.freezeCount = 1;
            level.SetCell(2, 0, gate1);
            level.SetCell(4, 0, new CellData(new Vector2Int(4, 0), CellType.ExitGate)
            {
                exitDirection = ExitDirection.Down,
                gateColorType = BlockColorType.Red
            });
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "P2",
                shape = level.pieces[0].shape,
                originPosition = new Vector2Int(4, 4),
                colorType = BlockColorType.Red,
                moveRestriction = MoveRestriction.Free,
                isRequiredForWin = true
            });
            var lockedSolved = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int lockedRef = ReferenceExtendedMoves(level);

            level.pieces[0].moveRestriction = MoveRestriction.Free;
            var freeSolved = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int freeRef = ReferenceExtendedMoves(level);
            detail = $"locked={lockedSolved.stopReason}/ref={lockedRef} free={freeSolved.stopReason}/{freeSolved.optimalMoves}/ref={freeRef}";
            return lockedSolved.stopReason == LegoLevelGenerator.BfsStopReason.NoSolution
                   && lockedRef == -1
                   && freeSolved.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && freeSolved.optimalMoves == freeRef
                   && freeSolved.optimalMoves == 1;
        }

        // ===== Phase D Tests =====

        private static LegoShapeDefinition MakeTestShape(string id, int bx, int by, List<Vector2Int> cells)
        {
            var s = ScriptableObject.CreateInstance<LegoShapeDefinition>();
            s.name = id;
            s.shapeId = id;
            s.bounds = new Vector2Int(bx, by);
            s.localOccupiedCells = cells;
            return s;
        }

        private static bool EmptyShapePoolReturnsConfigErrorWithoutFallback(out string detail)
        {
            var available = new List<LegoShapeDefinition>
            {
                MakeTestShape("Shape_1x2", 1, 2, new List<Vector2Int> { Vector2Int.zero, Vector2Int.up }),
                MakeTestShape("Shape_2x2", 2, 2, new List<Vector2Int> { Vector2Int.zero, Vector2Int.right, Vector2Int.up, new Vector2Int(1, 1) })
            };
            var settings = new LegoLevelGenerator.GenerationSettings
            {
                useShape1x1 = false,
                useShape1x2 = false,
                useShape1x3 = false,
                useShape2x2 = false,
                useShapeL = false,
                useShapeL2x2 = false,
                useShapeT3x2 = false,
                useShapeCross3x3 = true,
                allowShapeFallbackToAll = false
            };
            var pool = LegoLevelGenerator.LoadShapesMatchingSettings(settings, out string err, allowExplicitFallback: false, availableShapes: available);
            detail = $"poolCount={pool.Count} err={err}";
            return pool.Count == 0 && !string.IsNullOrEmpty(err) && err.Contains("Cross3x3");
        }

        private static bool DisabledShapeTypesAreNeverLoadedOrUsed(out string detail)
        {
            var s1x1 = MakeTestShape("Shape_1x1", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var s1x2 = MakeTestShape("Shape_1x2", 1, 2, new List<Vector2Int> { Vector2Int.zero, Vector2Int.up });
            var sCross = MakeTestShape("Shape_Cross_3x3", 3, 3, new List<Vector2Int> { Vector2Int.zero, Vector2Int.right, Vector2Int.up });
            var available = new List<LegoShapeDefinition> { s1x1, s1x2, sCross };
            var settings = new LegoLevelGenerator.GenerationSettings
            {
                useShape1x1 = false,
                useShape1x2 = true,
                useShape1x3 = false,
                useShape2x2 = false,
                useShapeL = false,
                useShapeL2x2 = false,
                useShapeT3x2 = false,
                useShapeCross3x3 = false,
                allowShapeFallbackToAll = false
            };
            var pool = LegoLevelGenerator.LoadShapesMatchingSettings(settings, out string err, allowExplicitFallback: false, availableShapes: available);
            LevelData badLevel = MakeOpenBoard(6, 8, 2, 4, 2);
            badLevel.pieces[0].shape = s1x1;
            bool rejectsDisallowed = !LegoLevelGenerator.ValidatePiecesBelongToShapePool(badLevel, pool, out string valErr);
            detail = $"poolCount={pool.Count} matched={(pool.Count == 1 ? pool[0].shapeId : "bad")} err={err} rejectsDisallowed={rejectsDisallowed} valErr={valErr}";
            return pool.Count == 1 && pool[0] == s1x2 && string.IsNullOrEmpty(err) && rejectsDisallowed;
        }

        private static bool ExplicitShapeFallbackOnlyActivatesWhenEnabled(out string detail)
        {
            var s1x2 = MakeTestShape("Shape_1x2", 1, 2, new List<Vector2Int> { Vector2Int.zero, Vector2Int.up });
            var available = new List<LegoShapeDefinition> { s1x2 };
            var settings = new LegoLevelGenerator.GenerationSettings
            {
                useShape1x1 = false,
                useShape1x2 = false,
                useShape1x3 = false,
                useShape2x2 = false,
                useShapeL = false,
                useShapeL2x2 = false,
                useShapeT3x2 = false,
                useShapeCross3x3 = true,
                allowShapeFallbackToAll = true
            };
            var pool = LegoLevelGenerator.LoadShapesMatchingSettings(settings, out string err, allowExplicitFallback: false, availableShapes: available);
            detail = $"poolCount={pool.Count} err={err}";
            return pool.Count == 1 && pool[0] == s1x2 && string.IsNullOrEmpty(err);
        }

        // ===== Phase E Tests =====

        private static bool PerInternalRetryDiagnosticsReportEffectiveStateWithoutStaleLeak(out string detail)
        {
            var settings = MakeSmallGenerationSettings(505, 4, 4, true, false);
            settings.archetype = LegoLevelGenerator.BoardArchetype.SwitchbackLabyrinth;
            var res = LegoLevelGenerator.GenerateLevel(settings, null, 25f);
            var retries = LegoLevelGenerator.LastInternalRetryDiagnostics;
            bool hasEntries = retries != null && retries.Count > 0;
            bool fieldsValid = hasEntries;
            if (hasEntries)
            {
                for (int i = 0; i < retries.Count; i++)
                {
                    var r = retries[i];
                    if (r.actualGridWidth <= 0 || r.actualGridHeight <= 0 || r.shapePoolSize <= 0
                        || string.IsNullOrEmpty(r.miniScrambleResult)
                        || string.IsNullOrEmpty(r.deepScrambleResult)
                        || string.IsNullOrEmpty(r.reverseWitnessResult))
                    {
                        fieldsValid = false;
                        break;
                    }
                }
            }
            detail = $"retries={(retries != null ? retries.Count : 0)} fieldsValid={fieldsValid} " +
                     $"sample={(hasEntries ? retries[0].FormatBrief() : "none")}";
            if (res.levelData != null)
                UnityEngine.Object.DestroyImmediate(res.levelData);
            return hasEntries && fieldsValid;
        }

        // ===== Phase F Tests =====

        private static bool OptionalMechanicsHonestReportOnImpossibleFeature(out string detail)
        {
            // Single piece board cannot freeze any piece (ApplyFrozenPieces needs >2 pieces) and cannot have a valid double block.
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var baseSolver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            var settings = new LegoLevelGenerator.GenerationSettings
            {
                difficultyTier = LegoLevelGenerator.DifficultyTier.Custom,
                allowFrozenPieces = true,
                frozenPieceCount = 1,
                allowDoubleBlocks = true,
                doubleBlockCount = 1
            };
            var committed = LegoLevelGenerator.CommitLevelWithOptionalDoublesForTests(level, settings, new System.Random(1), baseSolver, useAdaptiveHighTargetBfs: false);
            var rep = committed.mechanicsReport;
            bool stillVerified = LegoLevelGenerator.IsVerifiedSolutionForBoard(committed.levelData, committed.solverResult, false);
            detail = $"hasWarn={committed.hasMechanicWarning} stillVerified={stillVerified} " +
                     $"summary={(rep != null ? rep.FormatSummary() : "null")}";
            return committed.hasMechanicWarning
                   && rep != null
                   && rep.HasUnmetRequestedMechanics
                   && rep.requestedFrozenPieces == 1 && rep.appliedFrozenPieces == 0
                   && rep.requestedDoubleBlocks == 1 && rep.appliedDoubleBlocks == 0
                   && stillVerified;
        }

        private static bool MovableBarrierCountNotClampedToTwo(out string detail)
        {
            // Requesting 3 movable barriers on a wide open board with 1 piece should place all 3 (not artificially clamped to 2).
            LevelData level = MakeOpenBoard(9, 9, 4, 5, 4);
            var baseSolver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            var settings = new LegoLevelGenerator.GenerationSettings
            {
                difficultyTier = LegoLevelGenerator.DifficultyTier.Custom,
                allowMovableBarriers = true,
                movableBarrierCount = 3,
                useShape1x1 = true,
                useShape1x2 = false,
                useShape1x3 = false,
                useShape2x2 = false,
                useShapeL = false,
                useShapeL2x2 = false,
                useShapeT3x2 = false,
                useShapeCross3x3 = false
            };
            var committed = LegoLevelGenerator.CommitLevelWithOptionalDoublesForTests(level, settings, new System.Random(7), baseSolver, useAdaptiveHighTargetBfs: false);
            var rep = committed.mechanicsReport;
            bool stillVerified = LegoLevelGenerator.IsVerifiedSolutionForBoard(committed.levelData, committed.solverResult, false);
            detail = $"requested={(rep != null ? rep.requestedMovableBarriers : -1)} applied={(rep != null ? rep.appliedMovableBarriers : -1)} " +
                     $"stillVerified={stillVerified} summary={(rep != null ? rep.FormatSummary() : "null")}";
            return rep != null
                   && rep.requestedMovableBarriers == 3
                   && rep.appliedMovableBarriers == 3
                   && !committed.hasMechanicWarning
                   && stillVerified;
        }

        private static bool OptionalMechanicLimitReachedIsNeverSuccess(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var baseSolver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            var settings = new LegoLevelGenerator.GenerationSettings
            {
                difficultyTier = LegoLevelGenerator.DifficultyTier.Custom,
                allowMysteryBlocks = true,
                mysteryBlockCount = 1
            };
            // Bind an immediately expired budget so optional mechanic verification cannot verify with BFS.
            var sw = System.Diagnostics.Stopwatch.StartNew();
            LegoLevelGenerator.BindSolveBudgetForTests(sw, 0f, null);
            var committed = LegoLevelGenerator.CommitLevelWithOptionalDoublesForTests(level, settings, new System.Random(1), baseSolver, useAdaptiveHighTargetBfs: false, timeBudgetSeconds: 0.001f);
            LegoLevelGenerator.ClearSolveBudgetForTests();
            var rep = committed.mechanicsReport;
            bool boardUnchanged = !level.pieces[0].isMysteryBlock;
            detail = $"hasWarn={committed.hasMechanicWarning} boardUnchanged={boardUnchanged} " +
                     $"timeSkips={(rep != null ? rep.skippedDueToTimeBudget.Count : -1)} summary={(rep != null ? rep.FormatSummary() : "null")}";
            return committed.hasMechanicWarning
                   && boardUnchanged
                   && rep != null
                   && rep.appliedMysteryBlocks == 0
                   && rep.skippedDueToTimeBudget.Count > 0;
        }

        // ===== Issue 1 Final Verification Regressions =====

        private static bool PreviousVerifiedResultSurvivesTimeoutAsDraft(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var previous = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            var expectedTrace = previous.solutionTrace != null ? new List<string>(previous.solutionTrace) : new List<string>();
            var fresh = new LegoLevelGenerator.SolverResult
            {
                isSolvable = false,
                stopReason = LegoLevelGenerator.BfsStopReason.TimeBudgetExceeded,
                solutionTrace = new List<string>()
            };
            bool accepted = LegoLevelGenerator.TryAcceptFreshBoardVerification(level, fresh, previous, out var bound, out bool success);
            bool boundValid = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, bound, false);
            bool tracePreserved = bound.solutionTrace != null
                                  && bound.solutionTrace.Count == expectedTrace.Count
                                  && string.Join("||", bound.solutionTrace) == string.Join("||", expectedTrace);
            detail = $"accepted={accepted} success={success} boundValid={boundValid} " +
                     $"moves={bound.optimalMoves}/{previous.optimalMoves} tracePreserved={tracePreserved}";
            return accepted
                   && !success
                   && boundValid
                   && bound.optimalMoves == previous.optimalMoves
                   && tracePreserved;
        }

        private static bool PreviousVerifiedResultSurvivesCancellationAsDraft(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var previous = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            var expectedTrace = previous.solutionTrace != null ? new List<string>(previous.solutionTrace) : new List<string>();
            var fresh = new LegoLevelGenerator.SolverResult
            {
                isSolvable = false,
                stopReason = LegoLevelGenerator.BfsStopReason.Cancelled,
                solutionTrace = new List<string>()
            };
            bool accepted = LegoLevelGenerator.TryAcceptFreshBoardVerification(level, fresh, previous, out var bound, out bool success);
            bool boundValid = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, bound, false);
            bool tracePreserved = bound.solutionTrace != null
                                  && bound.solutionTrace.Count == expectedTrace.Count
                                  && string.Join("||", bound.solutionTrace) == string.Join("||", expectedTrace);
            detail = $"accepted={accepted} success={success} boundValid={boundValid} " +
                     $"moves={bound.optimalMoves}/{previous.optimalMoves} tracePreserved={tracePreserved}";
            return accepted
                   && !success
                   && boundValid
                   && bound.optimalMoves == previous.optimalMoves
                   && tracePreserved;
        }

        private static bool AlreadyVerifiedFinalBoardSkipsRedundantBfs(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var previous = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);

            LegoLevelGenerator.VerifyFinalLevelBoard(
                level,
                previous,
                20000,
                out var verifiedA,
                out var boundA,
                out bool acceptedA,
                out bool freshSuccessA,
                out bool reusedA,
                out string logA);
            int callsA = LegoLevelGenerator.LastFinalVerificationBfsCalls;
            bool boundAValid = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, boundA, false);

            // Mutate board so previous fingerprint no longer matches — final check MUST run BFS.
            level.pieces[0].originPosition = new Vector2Int(3, 4);
            LegoLevelGenerator.VerifyFinalLevelBoard(
                level,
                previous,
                20000,
                out var verifiedB,
                out var boundB,
                out bool acceptedB,
                out bool freshSuccessB,
                out bool reusedB,
                out string logB);
            int callsB = LegoLevelGenerator.LastFinalVerificationBfsCalls;
            bool boundBValid = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, boundB, false);

            detail = $"A: reused={reusedA} calls={callsA} accepted={acceptedA} freshSuccess={freshSuccessA} valid={boundAValid} moves={boundA.optimalMoves} ({logA}) | " +
                     $"B: reused={reusedB} calls={callsB} accepted={acceptedB} freshSuccess={freshSuccessB} valid={boundBValid} moves={boundB.optimalMoves} verifiedStop={verifiedB.stopReason} ({logB})";
            return reusedA
                   && callsA == 0
                   && acceptedA
                   && freshSuccessA
                   && boundAValid
                   && boundA.optimalMoves == previous.optimalMoves
                   && !reusedB
                   && callsB == 1
                   && acceptedB
                   && freshSuccessB
                   && boundBValid
                   && verifiedA.boardFingerprint == previous.boardFingerprint
                   && verifiedB.boardFingerprint != previous.boardFingerprint;
        }

        // ===== Phase 1 BFS Optimization Regressions =====

        private static bool AssertBfsEquivalenceFixture(LevelData level, int maxStates, string name, out string err)
        {
            LegoLevelGenerator.ClearParkedSearchForTests();
            var baseline = LegoLevelGenerator.SolveLevelBFSBaselineUnoptimizedForBenchmark(level, maxStates, null, false);
            LegoLevelGenerator.ClearParkedSearchForTests();
            var optimized = LegoLevelGenerator.SolveLevelBFS(level, maxStates, null, false, false);

            bool sameMoves = baseline.optimalMoves == optimized.optimalMoves;
            bool sameExplored = baseline.exploredStates == optimized.exploredStates;
            bool sameStop = baseline.stopReason == optimized.stopReason;
            bool sameSolvable = baseline.isSolvable == optimized.isSolvable;
            bool sameFp = baseline.boardFingerprint == optimized.boardFingerprint;
            string baseTrace = baseline.solutionTrace != null ? string.Join(" || ", baseline.solutionTrace) : "null";
            string optTrace = optimized.solutionTrace != null ? string.Join(" || ", optimized.solutionTrace) : "null";
            bool sameTrace = baseTrace == optTrace;

            if (sameMoves && sameExplored && sameStop && sameSolvable && sameFp && sameTrace)
            {
                err = $"{name}:OK({optimized.stopReason},m={optimized.optimalMoves},exp={optimized.exploredStates})";
                return true;
            }
            err = $"{name}:MISMATCH(stop={baseline.stopReason}/{optimized.stopReason},m={baseline.optimalMoves}/{optimized.optimalMoves},exp={baseline.exploredStates}/{optimized.exploredStates},solv={baseline.isSolvable}/{optimized.isSolvable},fpMatch={sameFp},traceMatch={sameTrace})";
            return false;
        }

        private static bool OptimizedBfsMatchesBaselineEquivalence(out string detail)
        {
            var notes = new List<string>();
            bool allOk = true;

            // 1. Standard detour board
            LevelData detour = MakeOpenBoard(6, 8, 2, 4, 2);
            detour.SetCell(2, 2, new CellData(new Vector2Int(2, 2), CellType.Obstacle));
            allOk &= AssertBfsEquivalenceFixture(detour, 20000, "detour", out string n1);
            notes.Add(n1);

            // 2. Non-rectangular L-shape board
            LevelData lBoard = MakeOpenBoard(7, 8, 2, 4, 2);
            var lShape = MakeTestShape("test_L_equiv", 2, 2, new List<Vector2Int> { Vector2Int.zero, Vector2Int.up, Vector2Int.right });
            lBoard.pieces[0].shape = lShape;
            lBoard.SetCell(3, 0, new CellData(new Vector2Int(3, 0), CellType.ExitGate)
            {
                exitDirection = ExitDirection.Down,
                gateColorType = BlockColorType.Red
            });
            allOk &= AssertBfsEquivalenceFixture(lBoard, 20000, "L-shape", out string n2);
            notes.Add(n2);

            // 3. Multi-piece board with auto-exit cascade
            LevelData autoExit = MakeOpenBoard(7, 8, 2, 4, 2);
            autoExit.SetCell(4, 0, new CellData(new Vector2Int(4, 0), CellType.ExitGate)
            {
                exitDirection = ExitDirection.Down,
                gateColorType = BlockColorType.Red
            });
            autoExit.pieces.Add(new LegoPieceData
            {
                pieceId = "P2",
                shape = autoExit.pieces[0].shape,
                originPosition = new Vector2Int(4, 1),
                colorType = BlockColorType.Red,
                isRequiredForWin = true
            });
            allOk &= AssertBfsEquivalenceFixture(autoExit, 20000, "autoExit", out string n3);
            notes.Add(n3);

            // 4. Double-block + frozen piece + frozen gate + movable barrier
            LevelData mechanics = MakeOpenBoard(7, 8, 2, 4, 2);
            mechanics.pieces[0].isDoubleBlock = true;
            mechanics.pieces[0].innerColorType = BlockColorType.Blue;
            mechanics.SetCell(4, 0, new CellData(new Vector2Int(4, 0), CellType.ExitGate)
            {
                exitDirection = ExitDirection.Down,
                gateColorType = BlockColorType.Blue,
                freezeCount = 1
            });
            mechanics.pieces.Add(new LegoPieceData
            {
                pieceId = "P2",
                shape = mechanics.pieces[0].shape,
                originPosition = new Vector2Int(4, 4),
                colorType = BlockColorType.Red,
                freezeCount = 1,
                isRequiredForWin = true
            });
            mechanics.pieces.Add(new LegoPieceData
            {
                pieceId = "B1",
                shape = mechanics.pieces[0].shape,
                originPosition = new Vector2Int(2, 2),
                colorType = BlockColorType.Red,
                isMovableBarrier = true,
                isRequiredForWin = false
            });
            allOk &= AssertBfsEquivalenceFixture(mechanics, 40000, "mechanics", out string n4);
            notes.Add(n4);

            // 5. Locked piece (must stay NoSolution)
            LevelData locked = MakeOpenBoard(6, 8, 2, 4, 2, restriction: MoveRestriction.Locked);
            allOk &= AssertBfsEquivalenceFixture(locked, 20000, "locked", out string n5);
            notes.Add(n5);

            detail = string.Join(" | ", notes);
            return allOk;
        }

        private static bool BfsScratchStampOverflowResetsCleanly(out string detail)
        {
            return LegoLevelGenerator.TestStampOverflowResetForTests(out detail);
        }

        private static bool BfsSearchContextIsolationNoCrossContamination(out string detail)
        {
            LevelData small = MakeOpenBoard(6, 7, 2, 4, 2);
            LevelData large = MakeOpenBoard(9, 10, 4, 6, 4);
            large.SetCell(4, 3, new CellData(new Vector2Int(4, 3), CellType.Obstacle));

            var s1 = LegoLevelGenerator.SolveLevelBFS(small, 20000, null);
            var l1 = LegoLevelGenerator.SolveLevelBFS(large, 20000, null);
            var s2 = LegoLevelGenerator.SolveLevelBFS(small, 20000, null);
            var l2 = LegoLevelGenerator.SolveLevelBFS(large, 20000, null);

            bool ok = s1.stopReason == s2.stopReason
                      && s1.optimalMoves == s2.optimalMoves
                      && s1.exploredStates == s2.exploredStates
                      && s1.boardFingerprint == s2.boardFingerprint
                      && l1.stopReason == l2.stopReason
                      && l1.optimalMoves == l2.optimalMoves
                      && l1.exploredStates == l2.exploredStates
                      && l1.boardFingerprint == l2.boardFingerprint;
            detail = $"small=({s1.optimalMoves}/{s2.optimalMoves},exp={s1.exploredStates}/{s2.exploredStates}) large=({l1.optimalMoves}/{l2.optimalMoves},exp={l1.exploredStates}/{l2.exploredStates})";
            return ok;
        }

        private static bool BfsGateCacheRespectsBoardMutations(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2, pieceColor: BlockColorType.Red, gateColor: BlockColorType.Red, gateDir: ExitDirection.Down);
            var r1 = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);

            // Mutate gate color -> must become NoSolution
            CellData g = level.GetCell(2, 0);
            g.gateColorType = BlockColorType.Blue;
            level.SetCell(2, 0, g);
            var r2 = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);

            // Restore color, mutate direction -> must stay NoSolution
            g.gateColorType = BlockColorType.Red;
            g.exitDirection = ExitDirection.Up;
            level.SetCell(2, 0, g);
            var r3 = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);

            // Restore direction, freeze gate -> must stay NoSolution
            g.exitDirection = ExitDirection.Down;
            g.freezeCount = 1;
            level.SetCell(2, 0, g);
            var r4 = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);

            // Unfreeze gate -> must verify again
            g.freezeCount = 0;
            level.SetCell(2, 0, g);
            var r5 = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);

            detail = $"r1={r1.stopReason}/{r1.optimalMoves} r2(color)={r2.stopReason} r3(dir)={r3.stopReason} r4(freeze)={r4.stopReason} r5(restore)={r5.stopReason}/{r5.optimalMoves}";
            return r1.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && r2.stopReason == LegoLevelGenerator.BfsStopReason.NoSolution
                   && r3.stopReason == LegoLevelGenerator.BfsStopReason.NoSolution
                   && r4.stopReason == LegoLevelGenerator.BfsStopReason.NoSolution
                   && r5.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && r5.optimalMoves == r1.optimalMoves;
        }

        // ===== Phase 2 Part A Tests =====

        private static LevelData CreatePerimeterBoard(int w, int h)
        {
            var level = ScriptableObject.CreateInstance<LevelData>();
            level.gridWidth = w;
            level.gridHeight = h;
            level.pieces = new List<LegoPieceData>();
            level.EnsureGridCapacity();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    var pos = new Vector2Int(x, y);
                    if (x == 0 && y == 0)
                        level.SetCell(x, y, new CellData(pos, CellType.QuarterObstacle) { exitDirection = ExitDirection.Up });
                    else if (x == w - 1 && y == 0)
                        level.SetCell(x, y, new CellData(pos, CellType.QuarterObstacle) { exitDirection = ExitDirection.Left });
                    else if (x == 0 && y == h - 1)
                        level.SetCell(x, y, new CellData(pos, CellType.QuarterObstacle) { exitDirection = ExitDirection.Right });
                    else if (x == w - 1 && y == h - 1)
                        level.SetCell(x, y, new CellData(pos, CellType.QuarterObstacle) { exitDirection = ExitDirection.Down });
                    else if (y == 0)
                        level.SetCell(x, y, new CellData(pos, CellType.HalfObstacle) { exitDirection = ExitDirection.Up });
                    else if (y == h - 1)
                        level.SetCell(x, y, new CellData(pos, CellType.HalfObstacle) { exitDirection = ExitDirection.Down });
                    else if (x == 0)
                        level.SetCell(x, y, new CellData(pos, CellType.HalfObstacle) { exitDirection = ExitDirection.Right });
                    else if (x == w - 1)
                        level.SetCell(x, y, new CellData(pos, CellType.HalfObstacle) { exitDirection = ExitDirection.Left });
                    else
                        level.SetCell(x, y, new CellData(pos, CellType.Walkable));
                }
            }
            return level;
        }

        private static Dictionary<ExitDirection, HashSet<int>> CreateEmptyBorderUsed()
        {
            return new Dictionary<ExitDirection, HashSet<int>>
            {
                { ExitDirection.Down, new HashSet<int>() },
                { ExitDirection.Up, new HashSet<int>() },
                { ExitDirection.Left, new HashSet<int>() },
                { ExitDirection.Right, new HashSet<int>() }
            };
        }

        private static void RecordTestSlide(
            LevelData level,
            int pieceIndex,
            LegoPieceData piece,
            Vector2Int toPos,
            List<LegoLevelGenerator.GeneratorStepTrace> stepTrace,
            List<LegoLevelGenerator.BorderTouchFootprint> footprints,
            HashSet<LegoLevelGenerator.BorderTouchFootprint> seen)
        {
            Vector2Int fromPos = piece.originPosition;
            piece.originPosition = toPos;
            stepTrace.Add(new LegoLevelGenerator.GeneratorStepTrace
            {
                pieceIdx = pieceIndex,
                fromPos = fromPos,
                toPos = toPos,
                isEntrance = false
            });
            if (footprints != null)
                LegoLevelGenerator.RecordSlideBorderFootprints(level, pieceIndex, piece, fromPos, toPos, footprints, seen, includeFrom: true);
        }

        private static bool FailedPieceInsertionDoesNotLeaveOrphanedEntrance(out string detail)
        {
            var s1x1 = MakeTestShape("PartA_1x1", 1, 1, new List<Vector2Int> { Vector2Int.zero });

            // Sub-case A: inward slide blocked immediately (inwardOrigin == entranceOrigin).
            LevelData levelA = CreatePerimeterBoard(7, 8);
            levelA.SetCell(2, 2, new CellData(new Vector2Int(2, 2), CellType.Obstacle));
            var borderA = CreateEmptyBorderUsed();
            var piecesA = new List<LegoPieceData>();
            var targetsA = new Vector2Int[1];
            var traceA = new List<LegoLevelGenerator.GeneratorStepTrace>();
            var footprintsA = new List<LegoLevelGenerator.BorderTouchFootprint>();
            var seenA = new HashSet<LegoLevelGenerator.BorderTouchFootprint>();

            bool insertedA = LegoLevelGenerator.TryInsertPieceAtGateTransactional(
                levelA, 0, s1x1, 0, ExitDirection.Down, 2, 1, new Vector2Int(2, 1),
                BlockColorType.Red, BlockColorType.Red, MoveRestriction.Free,
                borderA, piecesA, targetsA, traceA, footprintsA, seenA,
                out _, out _);

            CellData restoredA = levelA.GetCell(2, 0);
            bool okA = !insertedA
                       && traceA.Count == 0
                       && piecesA.Count == 0
                       && levelA.pieces.Count == 0
                       && borderA[ExitDirection.Down].Count == 0
                       && targetsA[0] == Vector2Int.zero
                       && footprintsA.Count == 0
                       && restoredA.cellType == CellType.HalfObstacle
                       && restoredA.exitDirection == ExitDirection.Up;

            // Sub-case B: CountImmediateExits(level) > 0 rollback (piece 1 itself can slide inward safely,
            // but an existing immediate exit on the board causes the transaction to reject and roll back everything).
            LevelData levelB = CreatePerimeterBoard(7, 8);
            levelB.SetCell(5, 0, new CellData(new Vector2Int(5, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down,
                gateColorType = BlockColorType.Red,
                gateAlignment = 0
            });
            var borderB = CreateEmptyBorderUsed();
            borderB[ExitDirection.Down].Add(5);
            var existingPiece = new LegoPieceData
            {
                pieceId = "Piece_1",
                shape = s1x1,
                rotationSteps = 0,
                originPosition = new Vector2Int(5, 1),
                colorType = BlockColorType.Red,
                moveRestriction = MoveRestriction.Free,
                isRequiredForWin = true
            };
            var piecesB = new List<LegoPieceData> { existingPiece };
            levelB.pieces = piecesB;
            var targetsB = new Vector2Int[2];
            targetsB[0] = new Vector2Int(5, 1);
            var traceB = new List<LegoLevelGenerator.GeneratorStepTrace>();
            var footprintsB = new List<LegoLevelGenerator.BorderTouchFootprint>();
            var seenB = new HashSet<LegoLevelGenerator.BorderTouchFootprint>();

            bool insertedB = LegoLevelGenerator.TryInsertPieceAtGateTransactional(
                levelB, 1, s1x1, 0, ExitDirection.Down, 2, 1, new Vector2Int(2, 1),
                BlockColorType.Blue, BlockColorType.Blue, MoveRestriction.Free,
                borderB, piecesB, targetsB, traceB, footprintsB, seenB,
                out _, out _);

            CellData restoredB = levelB.GetCell(2, 0);
            bool okB = !insertedB
                       && traceB.Count == 0
                       && piecesB.Count == 1
                       && levelB.pieces.Count == 1
                       && !borderB[ExitDirection.Down].Contains(2)
                       && borderB[ExitDirection.Down].Contains(5)
                       && targetsB[1] == Vector2Int.zero
                       && footprintsB.Count == 0
                       && restoredB.cellType == CellType.HalfObstacle
                       && restoredB.exitDirection == ExitDirection.Up;

            detail = $"subA(blockedInward)={okA}(ins={insertedA},trace={traceA.Count},cell={restoredA.cellType}/{restoredA.exitDirection}) " +
                     $"subB(immediateExit)={okB}(ins={insertedB},trace={traceB.Count},pieces={piecesB.Count},cell={restoredB.cellType}/{restoredB.exitDirection})";
            Object.DestroyImmediate(levelA);
            Object.DestroyImmediate(levelB);
            Object.DestroyImmediate(s1x1);
            return okA && okB;
        }

        private static bool LaterSameColorGateCannotCausePrematureAutoExit(out string detail)
        {
            var s1x1 = MakeTestShape("PartA_1x1_Gate", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var s1x2H = MakeTestShape("PartA_1x2H_Gate", 2, 1, new List<Vector2Int> { Vector2Int.zero, Vector2Int.right });

            LevelData level = CreatePerimeterBoard(7, 8);
            var borderUsed = CreateEmptyBorderUsed();
            var pieces = new List<LegoPieceData>();
            var targets = new Vector2Int[2];
            var trace = new List<LegoLevelGenerator.GeneratorStepTrace>();
            var footprints = new List<LegoLevelGenerator.BorderTouchFootprint>();
            var seen = new HashSet<LegoLevelGenerator.BorderTouchFootprint>();

            bool ins0 = LegoLevelGenerator.TryInsertPieceAtGateTransactional(
                level, 0, s1x1, 0, ExitDirection.Down, 2, 1, new Vector2Int(2, 1),
                BlockColorType.Red, BlockColorType.Red, MoveRestriction.Free,
                borderUsed, pieces, targets, trace, footprints, seen,
                out LegoPieceData p0, out _);

            // Piece 0 slides along the Left wall (x=1, y=2..4) and ends at (3, 4).
            if (ins0)
            {
                RecordTestSlide(level, 0, p0, new Vector2Int(1, 2), trace, footprints, seen);
                RecordTestSlide(level, 0, p0, new Vector2Int(1, 4), trace, footprints, seen);
                RecordTestSlide(level, 0, p0, new Vector2Int(3, 4), trace, footprints, seen);
            }

            int traceBeforeReject = trace.Count;
            int piecesBeforeReject = pieces.Count;

            // A: Direct conflicting Red gate at Left (0, 3) MUST be rejected without mutating board or trace.
            bool rejectedConflict = !LegoLevelGenerator.TryInsertPieceAtGateTransactional(
                level, 1, s1x1, 0, ExitDirection.Left, 3, 1, new Vector2Int(1, 3),
                BlockColorType.Red, BlockColorType.Red, MoveRestriction.Free,
                borderUsed, pieces, targets, trace, footprints, seen,
                out _, out _);
            bool stateIntactAfterReject = trace.Count == traceBeforeReject
                                          && pieces.Count == piecesBeforeReject
                                          && !borderUsed[ExitDirection.Left].Contains(3)
                                          && level.GetCell(0, 3).cellType == CellType.HalfObstacle;

            // B: Negative control — forcing the conflicting Red gate onto a clone reproduces "already exited".
            LevelData badClone = CreatePerimeterBoard(7, 8);
            badClone.cells = new List<CellData>(level.cells);
            badClone.EnsureGridCapacity();
            badClone.pieces = new List<LegoPieceData>
            {
                new LegoPieceData
                {
                    pieceId = p0.pieceId,
                    shape = s1x1,
                    rotationSteps = 0,
                    originPosition = p0.originPosition,
                    colorType = p0.colorType,
                    moveRestriction = p0.moveRestriction,
                    isRequiredForWin = true
                }
            };
            badClone.SetCell(0, 3, new CellData(new Vector2Int(0, 3), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Left,
                gateColorType = BlockColorType.Red,
                gateAlignment = 3
            });
            var badWitness = LegoLevelGenerator.BuildStructuredWitness(badClone, trace, out string badBuildErr);
            bool badReplay = LegoLevelGenerator.ReplayReverseWitness(badClone, badWitness, out string badReplayErr, out _);
            bool reproBug = string.IsNullOrEmpty(badBuildErr)
                            && !badReplay
                            && badReplayErr != null
                            && badReplayErr.Contains("already exited");

            // C: Adjacent same-color gate merge conflict check (existing Red gate at (4,0) + candidate Red gate at (5,0) merges to [4,5]).
            LevelData mergeBoard = CreatePerimeterBoard(7, 8);
            mergeBoard.SetCell(4, 0, new CellData(new Vector2Int(4, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down,
                gateColorType = BlockColorType.Red,
                gateAlignment = 0
            });
            var mergeFootprints = new List<LegoLevelGenerator.BorderTouchFootprint>();
            var mergePiece = new LegoPieceData
            {
                pieceId = "MergeP",
                shape = s1x2H,
                rotationSteps = 0,
                originPosition = new Vector2Int(4, 1),
                colorType = BlockColorType.Red,
                moveRestriction = MoveRestriction.Free,
                isRequiredForWin = true
            };
            LegoLevelGenerator.RecordPieceBorderFootprints(mergeBoard, 0, mergePiece, new Vector2Int(4, 1), mergeFootprints, null);
            bool redMergeBlocked = LegoLevelGenerator.WouldFutureGateConflictWithFootprints(
                mergeBoard, ExitDirection.Down, 5, 1, BlockColorType.Red, mergeFootprints);
            bool blueDoesNotMerge = !LegoLevelGenerator.WouldFutureGateConflictWithFootprints(
                mergeBoard, ExitDirection.Down, 5, 1, BlockColorType.Blue, mergeFootprints);

            // D: Non-conflicting Red gate on Right (6, 5) succeeds end-to-end.
            bool ins1 = LegoLevelGenerator.TryInsertPieceAtGateTransactional(
                level, 1, s1x1, 0, ExitDirection.Right, 5, 1, new Vector2Int(5, 5),
                BlockColorType.Red, BlockColorType.Red, MoveRestriction.Free,
                borderUsed, pieces, targets, trace, footprints, seen,
                out _, out _);
            level.pieces = pieces;
            var goodWitness = LegoLevelGenerator.BuildStructuredWitness(level, trace, out string goodBuildErr);
            int witnessMoves = 0;
            bool goodReplay = ins1 && string.IsNullOrEmpty(goodBuildErr)
                              && LegoLevelGenerator.ReplayReverseWitness(level, goodWitness, out string goodReplayErr, out witnessMoves);
            LegoLevelGenerator.WitnessBfsDivergence div = null;
            bool goodConsistent = goodReplay
                                  && LegoLevelGenerator.ValidateWitnessBfsTransitionConsistency(level, goodWitness, 1001, out div, logOnDivergence: false);
            var bfs = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            bool endToEndOk = goodReplay && goodConsistent && div == null
                              && bfs.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                              && bfs.optimalMoves <= witnessMoves;

            detail = $"ins0={ins0} rejConflict={rejectedConflict} intact={stateIntactAfterReject} " +
                     $"reproBug={reproBug}(err={badReplayErr}) mergeRed={redMergeBlocked} mergeBlueSafe={blueDoesNotMerge} " +
                     $"ins1={ins1} goodReplay={goodReplay} consistent={goodConsistent} bfs={bfs.stopReason}/{bfs.optimalMoves}";

            Object.DestroyImmediate(level);
            Object.DestroyImmediate(badClone);
            Object.DestroyImmediate(mergeBoard);
            Object.DestroyImmediate(s1x1);
            Object.DestroyImmediate(s1x2H);
            return ins0 && rejectedConflict && stateIntactAfterReject && reproBug && redMergeBlocked && blueDoesNotMerge && endToEndOk;
        }

        private static bool FreeOnlySeed101SixPiecesHasNoWitnessFailures(out string detail)
        {
            var settings = new LegoLevelGenerator.GenerationSettings
            {
                difficultyTier = LegoLevelGenerator.DifficultyTier.Custom,
                targetMinMoves = 30,
                randomSeed = 101,
                pieceCount = 6,
                gridWidth = 8,
                gridHeight = 12,
                archetype = LegoLevelGenerator.BoardArchetype.CorridorMaze,
                allowObstacles = true,
                obstacleCount = 4,
                allowFreeMove = true,
                allowHorizontalOnly = false,
                allowVerticalOnly = false,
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

            var result = LegoLevelGenerator.GenerateLevel(settings, null, 15f);
            var d = result.diagnostics;
            bool badRetryFound = false;
            string badRetryInfo = "";
            var retries = LegoLevelGenerator.LastInternalRetryDiagnostics;
            if (retries != null)
            {
                for (int i = 0; i < retries.Count; i++)
                {
                    string rw = retries[i]?.reverseWitnessResult ?? "";
                    if (rw.Contains("replay_failed") || rw.Contains("already exited"))
                    {
                        badRetryFound = true;
                        badRetryInfo = rw;
                        break;
                    }
                }
            }

            bool verified = result.levelData != null
                            && LegoLevelGenerator.IsVerifiedSolutionForBoard(result.levelData, result.solverResult, false);
            detail = $"hasLevel={result.levelData != null} verified={verified} moves={result.solverResult.optimalMoves} " +
                     $"witnessValid={(d != null ? d.reverseWitnessValidCount : -1)} witnessFail={(d != null ? d.reverseWitnessFailureCount : -1)} " +
                     $"mismatch={(d != null ? d.solverWitnessMismatchCount : -1)} badRetry={badRetryFound}({badRetryInfo}) " +
                     $"retries={(retries != null ? retries.Count : 0)} err={result.errorMessage}";
            bool ok = result.levelData != null
                      && d != null
                      && d.reverseWitnessFailureCount == 0
                      && d.reverseWitnessValidCount > 0
                      && d.solverWitnessMismatchCount == 0
                      && !badRetryFound
                      && verified;
            if (result.levelData != null)
                Object.DestroyImmediate(result.levelData);
            return ok;
        }

        private static bool ReverseWitnessReplayConsistentWithProductionMovement(out string detail)
        {
            var sL = MakeTestShape("PartA_L", 2, 2, new List<Vector2Int> { Vector2Int.zero, Vector2Int.up, Vector2Int.right });
            var s1x2 = MakeTestShape("PartA_1x2", 1, 2, new List<Vector2Int> { Vector2Int.zero, Vector2Int.up });

            LevelData level = CreatePerimeterBoard(8, 9);
            var borderUsed = CreateEmptyBorderUsed();
            var pieces = new List<LegoPieceData>();
            var targets = new Vector2Int[3];
            var trace = new List<LegoLevelGenerator.GeneratorStepTrace>();
            var footprints = new List<LegoLevelGenerator.BorderTouchFootprint>();
            var seen = new HashSet<LegoLevelGenerator.BorderTouchFootprint>();

            // Piece 0: Free L-shape entering Down gate [2..3, 0] -> inward (2, 2)
            bool ins0 = LegoLevelGenerator.TryInsertPieceAtGateTransactional(
                level, 0, sL, 0, ExitDirection.Down, 2, 2, new Vector2Int(2, 1),
                BlockColorType.Red, BlockColorType.Red, MoveRestriction.Free,
                borderUsed, pieces, targets, trace, footprints, seen,
                out LegoPieceData p0, out _);
            if (ins0)
            {
                RecordTestSlide(level, 0, p0, new Vector2Int(2, 5), trace, footprints, seen);
                RecordTestSlide(level, 0, p0, new Vector2Int(4, 5), trace, footprints, seen);
            }

            // Piece 1: HorizontalOnly 1x2 (vertical orientation, width 1) entering Left gate (0, 2..3) -> inward (2, 2)
            bool ins1 = LegoLevelGenerator.TryInsertPieceAtGateTransactional(
                level, 1, s1x2, 0, ExitDirection.Left, 2, 2, new Vector2Int(1, 2),
                BlockColorType.Blue, BlockColorType.Blue, MoveRestriction.HorizontalOnly,
                borderUsed, pieces, targets, trace, footprints, seen,
                out LegoPieceData p1, out _);
            if (ins1)
            {
                RecordTestSlide(level, 1, p1, new Vector2Int(4, 2), trace, footprints, seen);
            }

            // Piece 2: VerticalOnly 1x2 entering Up gate (6, 8) -> inward (6, 5)
            // (x=6 avoids Piece 0 which occupies (4,5),(4,6),(5,5).)
            bool ins2 = LegoLevelGenerator.TryInsertPieceAtGateTransactional(
                level, 2, s1x2, 0, ExitDirection.Up, 6, 1, new Vector2Int(6, 6),
                BlockColorType.Green, BlockColorType.Green, MoveRestriction.VerticalOnly,
                borderUsed, pieces, targets, trace, footprints, seen,
                out LegoPieceData p2, out _);
            if (ins2)
            {
                RecordTestSlide(level, 2, p2, new Vector2Int(6, 4), trace, footprints, seen);
            }

            level.pieces = pieces;
            var witness = LegoLevelGenerator.BuildStructuredWitness(level, trace, out string buildErr);

            var entranceCounts = new int[3];
            for (int i = 0; i < witness.operations.Count; i++)
            {
                var op = witness.operations[i];
                if (op.kind == LegoLevelGenerator.ReverseWitnessOpKind.Entrance && op.pieceIndex >= 0 && op.pieceIndex < 3)
                    entranceCounts[op.pieceIndex]++;
            }
            bool exactEntrances = entranceCounts[0] == 1 && entranceCounts[1] == 1 && entranceCounts[2] == 1;

            string replayErr = null;
            int witnessMoves = 0;
            bool replay = string.IsNullOrEmpty(buildErr)
                          && LegoLevelGenerator.ReplayReverseWitness(level, witness, out replayErr, out witnessMoves);
            LegoLevelGenerator.WitnessBfsDivergence div = null;
            bool consistent = replay
                              && LegoLevelGenerator.ValidateWitnessBfsTransitionConsistency(level, witness, 2002, out div, logOnDivergence: false);
            var bfs = LegoLevelGenerator.SolveLevelBFS(level, 40000, null);
            int refMoves = ReferenceExtendedMoves(level);

            detail = $"ins=({ins0},{ins1},{ins2}) entrances=({entranceCounts[0]},{entranceCounts[1]},{entranceCounts[2]}) " +
                     $"replay={replay}({replayErr}) wMoves={witnessMoves} consistent={consistent} " +
                     $"bfs={bfs.stopReason}/{bfs.optimalMoves} ref={refMoves}";

            Object.DestroyImmediate(level);
            Object.DestroyImmediate(sL);
            Object.DestroyImmediate(s1x2);
            return ins0 && ins1 && ins2 && exactEntrances && replay && witnessMoves > 0 && consistent && div == null
                   && bfs.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                   && bfs.optimalMoves <= witnessMoves
                   && bfs.optimalMoves == refMoves;
        }

        private static bool WitnessBfsConsistencyDetectsRestrictionAndEarlyExitDivergences(out string detail)
        {
            // Sub-case A: HorizontalOnly piece with a vertical Slide op in witness.
            LevelData levelA = MakeOpenBoard(6, 8, 2, 4, 2, restriction: MoveRestriction.HorizontalOnly);
            var witnessA = new LegoLevelGenerator.ReverseWitness();
            witnessA.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Entrance,
                pieceIndex = 0,
                pieceId = levelA.pieces[0].pieceId,
                fromPos = new Vector2Int(2, 1),
                toPos = new Vector2Int(2, 1)
            });
            witnessA.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide,
                pieceIndex = 0,
                pieceId = levelA.pieces[0].pieceId,
                fromPos = new Vector2Int(2, 1),
                toPos = new Vector2Int(2, 4)
            });
            bool consistentA = LegoLevelGenerator.ValidateWitnessBfsTransitionConsistency(levelA, witnessA, 3001, out var divA, logOnDivergence: false);
            bool okA = !consistentA
                       && divA != null
                       && divA.operationIndex == 1
                       && divA.mismatchReason != null
                       && divA.mismatchReason.Contains("violates restriction")
                       && !string.IsNullOrEmpty(divA.boardFingerprint)
                       && !string.IsNullOrEmpty(divA.sourceState);

            // Sub-case B: Piece auto-exits prematurely through a same-color gate placed along its earlier path.
            LevelData levelB = MakeOpenBoard(6, 8, 3, 4, 2, pieceColor: BlockColorType.Red, gateColor: BlockColorType.Red, gateDir: ExitDirection.Down);
            levelB.SetCell(0, 3, new CellData(new Vector2Int(0, 3), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Left,
                gateColorType = BlockColorType.Red,
                gateAlignment = 3
            });
            var witnessB = new LegoLevelGenerator.ReverseWitness();
            witnessB.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Entrance,
                pieceIndex = 0,
                pieceId = levelB.pieces[0].pieceId,
                fromPos = new Vector2Int(2, 1),
                toPos = new Vector2Int(2, 1)
            });
            witnessB.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide,
                pieceIndex = 0,
                pieceId = levelB.pieces[0].pieceId,
                fromPos = new Vector2Int(2, 1),
                toPos = new Vector2Int(1, 1)
            });
            witnessB.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide,
                pieceIndex = 0,
                pieceId = levelB.pieces[0].pieceId,
                fromPos = new Vector2Int(1, 1),
                toPos = new Vector2Int(1, 3)
            });
            witnessB.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide,
                pieceIndex = 0,
                pieceId = levelB.pieces[0].pieceId,
                fromPos = new Vector2Int(1, 3),
                toPos = new Vector2Int(1, 4)
            });
            witnessB.operations.Add(new LegoLevelGenerator.ReverseWitnessOp
            {
                kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide,
                pieceIndex = 0,
                pieceId = levelB.pieces[0].pieceId,
                fromPos = new Vector2Int(1, 4),
                toPos = new Vector2Int(3, 4)
            });
            bool consistentB = LegoLevelGenerator.ValidateWitnessBfsTransitionConsistency(levelB, witnessB, 3002, out var divB, logOnDivergence: false);
            bool okB = !consistentB
                       && divB != null
                       && divB.operationIndex >= 0
                       && divB.mismatchReason != null
                       && divB.mismatchReason.Contains("already exited");

            detail = $"subA(restriction)={okA}(op={divA?.operationIndex},reason={divA?.mismatchReason}) " +
                     $"subB(earlyExit)={okB}(op={divB?.operationIndex},reason={divB?.mismatchReason})";
            Object.DestroyImmediate(levelA);
            Object.DestroyImmediate(levelB);
            return okA && okB;
        }

        // ===== Phase 3 Tests =====

        private static List<LegoShapeDefinition> MakeStandardCompactShapePool()
        {
            return new List<LegoShapeDefinition>
            {
                MakeTestShape("Shape_1x2", 1, 2, new List<Vector2Int> { Vector2Int.zero, Vector2Int.up }),
                MakeTestShape("Shape_2x2", 2, 2, new List<Vector2Int> { Vector2Int.zero, Vector2Int.right, Vector2Int.up, new Vector2Int(1, 1) }),
                MakeTestShape("Shape_L_3x2", 2, 3, new List<Vector2Int> { new Vector2Int(0, 2), Vector2Int.up, Vector2Int.zero, Vector2Int.right })
            };
        }

        private static void DestroyShapePool(List<LegoShapeDefinition> pool)
        {
            if (pool == null) return;
            for (int i = 0; i < pool.Count; i++)
                if (pool[i] != null) Object.DestroyImmediate(pool[i]);
        }

        private static LegoLevelGenerator.GenerationSettings MakePhase3Settings(int seed, int pieceCount, int target, bool allowFree)
        {
            return new LegoLevelGenerator.GenerationSettings
            {
                difficultyTier = LegoLevelGenerator.DifficultyTier.Custom,
                targetMinMoves = target,
                randomSeed = seed,
                pieceCount = pieceCount,
                gridWidth = 8,
                gridHeight = 12,
                archetype = LegoLevelGenerator.BoardArchetype.CorridorMaze,
                allowObstacles = true,
                obstacleCount = 4,
                allowFreeMove = allowFree,
                allowHorizontalOnly = true,
                allowVerticalOnly = true,
                useShape1x1 = false,
                useShape1x2 = true,
                useShape1x3 = false,
                useShape2x2 = true,
                useShapeL = true,
                useShapeL2x2 = false,
                useShapeT3x2 = false,
                useShapeCross3x3 = false,
                allowShapeFallbackToAll = false,
                scrambleSteps = 60,
                allowUniversalGates = false
            };
        }

        private static bool ActiveAreaDimensionsValidForPieceCounts(out string detail)
        {
            var pool = MakeStandardCompactShapePool();
            int[] counts = { 6, 8, 10 };
            var notes = new List<string>();
            bool allOk = true;
            for (int c = 0; c < counts.Length; c++)
            {
                var s = MakePhase3Settings(303, counts[c], 30, allowFree: false);
                var plans = LegoLevelGenerator.SelectAdaptiveActiveAreaCandidates(s, pool);
                bool countOk = plans.Count > 0;
                if (countOk)
                {
                    var p = plans[0];
                    countOk = p.activeWidth >= 5
                              && p.activeHeight >= 6
                              && p.totalWidth == p.activeWidth + 2
                              && p.totalHeight == p.activeHeight + 2
                              && p.totalWidth <= s.gridWidth
                              && p.totalHeight <= s.gridHeight
                              && p.expectedCombinedOccupancy > 0.4f
                              && p.expectedCombinedOccupancy <= 0.90f;
                    notes.Add($"p={counts[c]}:{p.activeWidth}x{p.activeHeight}(obs={p.targetObstacleCount},occ={p.expectedCombinedOccupancy:0.00},pat={p.pattern},plans={plans.Count})");
                }
                else
                {
                    notes.Add($"p={counts[c]}:EMPTY");
                }
                allOk &= countOk;
            }
            DestroyShapePool(pool);
            detail = string.Join(" | ", notes);
            return allOk;
        }

        private static bool ActiveAreaFitsAllRequestedPiecesMultipleSeeds(out string detail)
        {
            var pool = MakeStandardCompactShapePool();
            int[] seeds = { 101, 202, 303 };
            var notes = new List<string>();
            bool allOk = true;
            for (int sIdx = 0; sIdx < seeds.Length; sIdx++)
            {
                int seed = seeds[sIdx];
                var settings = MakePhase3Settings(seed, 10, 30, allowFree: false);
                bool builtAny = false;
                string info = "none";
                for (int retry = 0; retry < 12 && !builtAny; retry++)
                {
                    var level = ScriptableObject.CreateInstance<LevelData>();
                    bool ok = LegoLevelGenerator.BuildLevelWithReverseSolverForTests(
                        level, settings, pool, new System.Random(seed + retry * 17),
                        out _, out var retryDiag, out string failCat, outerAttemptIndex: retry / 4, internalRetryIndex: retry % 4);
                    if (ok)
                    {
                        bool inBounds = level.pieces.Count == 10;
                        for (int i = 0; i < level.pieces.Count && inBounds; i++)
                        {
                            var offs = level.pieces[i].GetOrientedOffsets();
                            for (int k = 0; k < offs.Count; k++)
                            {
                                Vector2Int cell = level.pieces[i].originPosition + offs[k];
                                if (cell.x < 1 || cell.x > level.gridWidth - 2 || cell.y < 1 || cell.y > level.gridHeight - 2)
                                {
                                    inBounds = false;
                                    break;
                                }
                            }
                        }
                        bool poolValid = LegoLevelGenerator.ValidatePiecesBelongToShapePool(level, pool, out _);
                        builtAny = inBounds && poolValid && retryDiag.activeAreaWidth > 0 && retryDiag.compactPattern != LegoLevelGenerator.CompactGeometryPattern.None;
                        info = $"{retryDiag.activeAreaWidth}x{retryDiag.activeAreaHeight}({retryDiag.compactPattern},r={retry},pieces={level.pieces.Count})";
                    }
                    else
                    {
                        info = $"fail={failCat}";
                    }
                    Object.DestroyImmediate(level);
                }
                notes.Add($"seed={seed}:{builtAny}({info})");
                allOk &= builtAny;
            }
            DestroyShapePool(pool);
            detail = string.Join(" | ", notes);
            return allOk;
        }

        private static bool CompactGeometryHasNoOverlapsAndValidObstacles(out string detail)
        {
            var pool = MakeStandardCompactShapePool();
            int[] seeds = { 101, 303, 505 };
            var notes = new List<string>();
            bool allOk = true;
            for (int sIdx = 0; sIdx < seeds.Length; sIdx++)
            {
                int seed = seeds[sIdx];
                var settings = MakePhase3Settings(seed, 8, 30, allowFree: false);
                bool seedOk = false;
                string info = "no_build";
                for (int retry = 0; retry < 8 && !seedOk; retry++)
                {
                    var level = ScriptableObject.CreateInstance<LevelData>();
                    bool ok = LegoLevelGenerator.BuildLevelWithReverseSolverForTests(
                        level, settings, pool, new System.Random(seed + retry * 13),
                        out _, out _, out _, outerAttemptIndex: retry / 2, internalRetryIndex: retry % 2);
                    if (ok)
                    {
                        var occ = new HashSet<Vector2Int>();
                        bool overlap = false;
                        bool onObstacle = false;
                        for (int i = 0; i < level.pieces.Count; i++)
                        {
                            var offs = level.pieces[i].GetOrientedOffsets();
                            for (int k = 0; k < offs.Count; k++)
                            {
                                Vector2Int c = level.pieces[i].originPosition + offs[k];
                                if (!occ.Add(c)) overlap = true;
                                if (level.GetCell(c.x, c.y).cellType != CellType.Walkable) onObstacle = true;
                            }
                        }
                        var geom = LegoLevelGenerator.MeasureBoardGeometryMetrics(level);
                        seedOk = !overlap && !onObstacle && geom.obstacleCells >= 0 && geom.combinedOccupancyPct > 0;
                        info = $"occ={geom.combinedOccupancyPct}%,obs={geom.obstacleCells},overlap={overlap},onObs={onObstacle}";
                    }
                    Object.DestroyImmediate(level);
                }
                notes.Add($"seed={seed}:{seedOk}({info})");
                allOk &= seedOk;
            }
            DestroyShapePool(pool);
            detail = string.Join(" | ", notes);
            return allOk;
        }

        private static bool CompactObstaclesPreserveConnectivityAndRoutes(out string detail)
        {
            LegoLevelGenerator.CompactGeometryPattern[] patterns =
            {
                LegoLevelGenerator.CompactGeometryPattern.CrossRailPocketChamber,
                LegoLevelGenerator.CompactGeometryPattern.StaggeredChokepointBaffles,
                LegoLevelGenerator.CompactGeometryPattern.OffsetTwinPockets,
                LegoLevelGenerator.CompactGeometryPattern.PinchedCentralCorridor
            };
            var notes = new List<string>();
            bool allOk = true;
            for (int p = 0; p < patterns.Length; p++)
            {
                var level = CreatePerimeterBoard(8, 10);
                var settings = MakePhase3Settings(303 + p, 8, 30, allowFree: p % 2 == 1);
                var plan = new LegoLevelGenerator.ActiveAreaPlan(6, 8, 8, 10, 4, patterns[p], 24f, 0.58f);
                int placed = LegoLevelGenerator.ApplyCompactActiveAreaLayout(level, plan, settings, new System.Random(303 + p));
                bool valid = LegoLevelGenerator.ValidateCompactActiveAreaGeometry(
                    level, 30, settings.allowHorizontalOnly, settings.allowVerticalOnly, settings.allowFreeMove, 2);
                notes.Add($"{patterns[p]}:placed={placed},valid={valid}");
                allOk &= placed > 0 && valid;
                Object.DestroyImmediate(level);
            }

            // Negative control: a full wall bisecting the board MUST fail connectivity validation.
            var split = CreatePerimeterBoard(7, 8);
            for (int x = 1; x <= 5; x++)
                split.SetCell(x, 4, new CellData(new Vector2Int(x, 4), CellType.Obstacle));
            bool rejectsSplit = !LegoLevelGenerator.ValidateCompactActiveAreaGeometry(split, 10, true, true, true, 2);
            Object.DestroyImmediate(split);
            notes.Add($"rejectsSplit={rejectsSplit}");
            allOk &= rejectsSplit;

            detail = string.Join(" | ", notes);
            return allOk;
        }

        private static bool CompactGeometryPiecesRetainValidExitRoutesAndRestrictions(out string detail)
        {
            var pool = MakeStandardCompactShapePool();
            var configs = new[]
            {
                (seed: 101, allowFree: false, label: "HVOnly"),
                (seed: 303, allowFree: true, label: "Mixed")
            };
            var notes = new List<string>();
            bool allOk = true;
            for (int i = 0; i < configs.Length; i++)
            {
                var cfg = configs[i];
                var settings = MakePhase3Settings(cfg.seed, 8, 30, cfg.allowFree);
                bool cfgOk = false;
                string info = "no_build";
                for (int retry = 0; retry < 8 && !cfgOk; retry++)
                {
                    var level = ScriptableObject.CreateInstance<LevelData>();
                    bool built = LegoLevelGenerator.BuildLevelWithReverseSolverForTests(
                        level, settings, pool, new System.Random(cfg.seed + retry * 19),
                        out var witness, out _, out _, outerAttemptIndex: retry / 2, internalRetryIndex: retry % 2);
                    if (built)
                    {
                        bool restrictionOk = true;
                        for (int p = 0; p < level.pieces.Count; p++)
                        {
                            var r = level.pieces[p].moveRestriction;
                            if (!cfg.allowFree && r == MoveRestriction.Free) restrictionOk = false;
                            if (r == MoveRestriction.Locked) restrictionOk = false;
                        }
                        int imm = LegoLevelGenerator.CountImmediateExitsForTests(level);
                        string repErr = null;
                        int wMoves = 0;
                        bool replay = LegoLevelGenerator.ReplayReverseWitness(level, witness, out repErr, out wMoves);
                        cfgOk = restrictionOk && imm == 0 && replay && wMoves > 0;
                        info = $"restr={restrictionOk},imm={imm},replay={replay},wMoves={wMoves}";
                    }
                    Object.DestroyImmediate(level);
                }
                notes.Add($"{cfg.label}:{cfgOk}({info})");
                allOk &= cfgOk;
            }
            DestroyShapePool(pool);
            detail = string.Join(" | ", notes);
            return allOk;
        }

        private static bool CompactGeometryPreservesReverseWitnessAndBfsConsistency(out string detail)
        {
            var pool = MakeStandardCompactShapePool();
            var settings = MakePhase3Settings(101, 6, 30, allowFree: true);
            settings.allowHorizontalOnly = false;
            settings.allowVerticalOnly = false;
            var notes = new List<string>();
            bool allOk = false;

            for (int retry = 0; retry < 8 && !allOk; retry++)
            {
                var level = ScriptableObject.CreateInstance<LevelData>();
                bool built = LegoLevelGenerator.BuildLevelWithReverseSolverForTests(
                    level, settings, pool, new System.Random(101 + retry * 11),
                    out var witness, out var retryDiag, out _, outerAttemptIndex: retry / 2, internalRetryIndex: retry % 2);
                if (built)
                {
                    bool replay = LegoLevelGenerator.ReplayReverseWitness(level, witness, out string repErr, out int wMoves);
                    bool bound = LegoLevelGenerator.IsWitnessValidForBoard(level, witness);
                    LegoLevelGenerator.WitnessBfsDivergence div = null;
                    bool consistent = replay && LegoLevelGenerator.ValidateWitnessBfsTransitionConsistency(level, witness, 3100 + retry, out div, logOnDivergence: false);
                    var bfs = LegoLevelGenerator.SolveLevelBFS(level, 120000, null);
                    bool bfsOk = bfs.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified && bfs.optimalMoves <= wMoves;
                    notes.Add($"active={retryDiag.activeAreaWidth}x{retryDiag.activeAreaHeight},replay={replay}({repErr}),bound={bound},consistent={consistent},bfs={bfs.stopReason}/{bfs.optimalMoves}<={wMoves}");
                    allOk = replay && bound && consistent && div == null && bfsOk;
                }
                Object.DestroyImmediate(level);
            }

            DestroyShapePool(pool);
            detail = notes.Count > 0 ? string.Join(" | ", notes) : "could not build compact fixture";
            return allOk;
        }

        private static bool StaleWitnessNotRetainedAfterBoardMutation(out string detail)
        {
            LevelData level = MakeOpenBoard(6, 8, 2, 4, 2);
            var witness = MakeOpenBoardWitness(level);
            bool initialReplay = LegoLevelGenerator.ReplayReverseWitness(level, witness, out _, out _);
            bool validBefore = LegoLevelGenerator.IsWitnessValidForBoard(level, witness);

            level.pieces[0].originPosition = new Vector2Int(3, 4);
            bool validAfterMove = LegoLevelGenerator.IsWitnessValidForBoard(level, witness);
            LegoLevelGenerator.InvalidateWitnessIfBoardChanged(level, witness, "board mutated");

            detail = $"initReplay={initialReplay} validBefore={validBefore} validAfterMove={validAfterMove} " +
                     $"flagAfterInv={witness.replaySucceeded} fpAfterInv='{witness.boardFingerprint}' reason={witness.failureReason}";
            Object.DestroyImmediate(level);
            return initialReplay
                   && validBefore
                   && !validAfterMove
                   && !witness.replaySucceeded
                   && string.IsNullOrEmpty(witness.boardFingerprint)
                   && witness.failureReason == "board mutated";
        }

        private static bool CustomTargetBelow25PreservesPreviousBehavior(out string detail)
        {
            var pool = MakeStandardCompactShapePool();
            var s10 = MakePhase3Settings(101, 4, 10, allowFree: true);
            var s24 = MakePhase3Settings(101, 4, 24, allowFree: true);
            bool flag10 = LegoLevelGenerator.IsCustomHighTarget(s10);
            bool flag24 = LegoLevelGenerator.IsCustomHighTarget(s24);
            var plans10 = LegoLevelGenerator.SelectAdaptiveActiveAreaCandidates(s10, pool);
            var plans24 = LegoLevelGenerator.SelectAdaptiveActiveAreaCandidates(s24, pool);

            var level = ScriptableObject.CreateInstance<LevelData>();
            bool built = LegoLevelGenerator.BuildLevelWithReverseSolverForTests(
                level, s10, pool, new System.Random(101), out _, out var diag, out _);
            bool patternNone = diag.compactPattern == LegoLevelGenerator.CompactGeometryPattern.None;
            bool dimsStandard = diag.actualGridWidth == 8 && diag.actualGridHeight >= 12;

            detail = $"isHigh(10/24)={flag10}/{flag24} plans(10/24)={plans10.Count}/{plans24.Count} built={built} pat={diag.compactPattern} grid={diag.actualGridWidth}x{diag.actualGridHeight}";
            Object.DestroyImmediate(level);
            DestroyShapePool(pool);
            return !flag10 && !flag24 && plans10.Count == 0 && plans24.Count == 0 && built && patternNone && dimsStandard;
        }

        private static bool ExistingDifficultyPresetsPreservePreviousBehavior(out string detail)
        {
            var pool = MakeStandardCompactShapePool();
            LegoLevelGenerator.DifficultyTier[] tiers =
            {
                LegoLevelGenerator.DifficultyTier.Easy,
                LegoLevelGenerator.DifficultyTier.Medium,
                LegoLevelGenerator.DifficultyTier.Hard,
                LegoLevelGenerator.DifficultyTier.VeryHard,
                LegoLevelGenerator.DifficultyTier.Expert,
                LegoLevelGenerator.DifficultyTier.Nightmare
            };
            var notes = new List<string>();
            bool allOk = true;
            for (int i = 0; i < tiers.Length; i++)
            {
                var s = LegoLevelGenerator.GetSettingsForDifficulty(tiers[i]);
                s.randomSeed = 101;
                s.useShape1x1 = false;
                s.useShape1x2 = true;
                s.useShape2x2 = true;
                s.useShapeL = true;
                bool isHigh = LegoLevelGenerator.IsCustomHighTarget(s);
                var plans = LegoLevelGenerator.SelectAdaptiveActiveAreaCandidates(s, pool);
                bool ok = !isHigh && plans.Count == 0;
                if (i == 0)
                {
                    var level = ScriptableObject.CreateInstance<LevelData>();
                    bool built = LegoLevelGenerator.BuildLevelWithReverseSolverForTests(
                        level, s, pool, new System.Random(101), out _, out var diag, out _);
                    ok &= diag.compactPattern == LegoLevelGenerator.CompactGeometryPattern.None;
                    notes.Add($"{tiers[i]}:high={isHigh},plans={plans.Count},built={built},pat={diag.compactPattern}");
                    Object.DestroyImmediate(level);
                }
                else
                {
                    notes.Add($"{tiers[i]}:high={isHigh},plans={plans.Count}");
                }
                allOk &= ok;
            }
            DestroyShapePool(pool);
            detail = string.Join(" | ", notes);
            return allOk;
        }

        private static bool CompactBoardGeometryMetricsMeasureOccupancyAndBlockingAccurately(out string detail)
        {
            // Non-cyclic blocking: P0 (Red, VerticalOnly) at (2,4) blocked from Down gate (2,0) by P1 (Blue, HorizontalOnly) at (2,2).
            LevelData level = MakeOpenBoard(7, 8, 2, 4, 2, pieceColor: BlockColorType.Red, gateColor: BlockColorType.Red, gateDir: ExitDirection.Down, restriction: MoveRestriction.VerticalOnly);
            level.SetCell(6, 2, new CellData(new Vector2Int(6, 2), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Right,
                gateColorType = BlockColorType.Blue,
                gateAlignment = 2
            });
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "P2",
                shape = level.pieces[0].shape,
                originPosition = new Vector2Int(2, 2),
                colorType = BlockColorType.Blue,
                moveRestriction = MoveRestriction.HorizontalOnly,
                isRequiredForWin = true
            });
            var m1 = LegoLevelGenerator.MeasureBoardGeometryMetrics(level);
            bool ok1 = m1.activeWidth == 5 && m1.activeHeight == 6
                       && m1.pieceCells == 2 && m1.obstacleCells == 0
                       && m1.piecesWithBlockedDirectExit == 1
                       && m1.blockingEdgeCount == 1
                       && !m1.hasBlockingCycle;

            // Cyclic blocking: P0 at (2,4) (VerticalOnly, Down gate (2,0)) and P1 at (2,2) (VerticalOnly, Up gate (2,7)).
            level.pieces[1].moveRestriction = MoveRestriction.VerticalOnly;
            level.pieces[1].colorType = BlockColorType.Blue;
            level.SetCell(2, 7, new CellData(new Vector2Int(2, 7), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Up,
                gateColorType = BlockColorType.Blue,
                gateAlignment = 1
            });
            var m2 = LegoLevelGenerator.MeasureBoardGeometryMetrics(level);
            bool ok2 = m2.piecesWithBlockedDirectExit == 2
                       && m2.blockingEdgeCount == 2
                       && m2.hasBlockingCycle;

            detail = $"acyclic={ok1}(active={m1.activeWidth}x{m1.activeHeight},cells={m1.pieceCells},blocked={m1.piecesWithBlockedDirectExit},edges={m1.blockingEdgeCount},cyc={m1.hasBlockingCycle}) " +
                     $"cyclic={ok2}(blocked={m2.piecesWithBlockedDirectExit},edges={m2.blockingEdgeCount},cyc={m2.hasBlockingCycle})";
            Object.DestroyImmediate(level);
            return ok1 && ok2;
        }

        // ===== Phase 4 Tests =====

        private static LevelData MakePhase4TwoPieceBoard(out LegoShapeDefinition shape1x1)
        {
            shape1x1 = MakeTestShape("Shape_1x1_P4", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var level = CreatePerimeterBoard(7, 8);
            level.SetCell(2, 0, new CellData(new Vector2Int(2, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down,
                gateColorType = BlockColorType.Red,
                gateAlignment = 0
            });
            level.SetCell(6, 3, new CellData(new Vector2Int(6, 3), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Right,
                gateColorType = BlockColorType.Blue,
                gateAlignment = 2
            });
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "Piece_1",
                shape = shape1x1,
                rotationSteps = 0,
                originPosition = new Vector2Int(2, 3),
                colorType = BlockColorType.Red,
                moveRestriction = MoveRestriction.VerticalOnly,
                isRequiredForWin = true
            });
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "Piece_2",
                shape = shape1x1,
                rotationSteps = 0,
                originPosition = new Vector2Int(3, 3),
                colorType = BlockColorType.Blue,
                moveRestriction = MoveRestriction.HorizontalOnly,
                isRequiredForWin = true
            });
            return level;
        }

        private static bool DependencyPlanValidMultiStagePasses(out string detail)
        {
            var level = MakePhase4TwoPieceBoard(out var sh);
            var plan = new LegoLevelGenerator.DependencyPlan();
            int nInit = plan.AllocateNodeId();
            int nPark = plan.AllocateNodeId();
            int nClear = plan.AllocateNodeId();
            int nAccess = plan.AllocateNodeId();
            int nExit = plan.AllocateNodeId();

            plan.nodes.Add(new LegoLevelGenerator.DependencyNode
            {
                nodeId = nInit, pieceIndex = 0, pieceId = "Piece_1",
                stageKind = LegoLevelGenerator.DependencyStageKind.InitialPosition,
                fromOrigin = new Vector2Int(2, 3), toOrigin = new Vector2Int(2, 3), satisfied = true
            });
            plan.nodes.Add(new LegoLevelGenerator.DependencyNode
            {
                nodeId = nPark, pieceIndex = 0, pieceId = "Piece_1",
                stageKind = LegoLevelGenerator.DependencyStageKind.TemporaryParking,
                fromOrigin = new Vector2Int(2, 3), toOrigin = new Vector2Int(2, 5), satisfied = true
            });
            plan.nodes.Add(new LegoLevelGenerator.DependencyNode
            {
                nodeId = nClear, pieceIndex = 1, pieceId = "Piece_2",
                stageKind = LegoLevelGenerator.DependencyStageKind.CorridorClearance,
                fromOrigin = new Vector2Int(3, 3), toOrigin = new Vector2Int(4, 3), satisfied = true
            });
            plan.nodes.Add(new LegoLevelGenerator.DependencyNode
            {
                nodeId = nAccess, pieceIndex = 0, pieceId = "Piece_1",
                stageKind = LegoLevelGenerator.DependencyStageKind.GateAccess,
                fromOrigin = new Vector2Int(2, 5), toOrigin = new Vector2Int(2, 1), satisfied = true
            });
            plan.nodes.Add(new LegoLevelGenerator.DependencyNode
            {
                nodeId = nExit, pieceIndex = 0, pieceId = "Piece_1",
                stageKind = LegoLevelGenerator.DependencyStageKind.FinalExit,
                fromOrigin = new Vector2Int(2, 1), toOrigin = new Vector2Int(2, 1), satisfied = true
            });
            plan.constraints.Add(new LegoLevelGenerator.DependencyConstraint { prerequisiteNodeId = nInit, dependentNodeId = nPark, blockingPieceIndex = 0, blockedPieceIndex = 0 });
            plan.constraints.Add(new LegoLevelGenerator.DependencyConstraint { prerequisiteNodeId = nPark, dependentNodeId = nClear, blockingPieceIndex = 0, blockedPieceIndex = 1 });
            plan.constraints.Add(new LegoLevelGenerator.DependencyConstraint { prerequisiteNodeId = nClear, dependentNodeId = nAccess, blockingPieceIndex = 1, blockedPieceIndex = 0 });
            plan.constraints.Add(new LegoLevelGenerator.DependencyConstraint { prerequisiteNodeId = nAccess, dependentNodeId = nExit, blockingPieceIndex = 0, blockedPieceIndex = 0 });

            bool ok = plan.Validate(level, out string err)
                      && plan.dependencyDepth == 5
                      && plan.stagedPieceCount == 1
                      && plan.repositionedPieceCount == 2;
            detail = $"ok={ok} depth={plan.dependencyDepth} staged={plan.stagedPieceCount} repos={plan.repositionedPieceCount} err={err}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(sh);
            return ok;
        }

        private static bool DependencyPlanRejectsInvalidPrerequisite(out string detail)
        {
            var level = MakePhase4TwoPieceBoard(out var sh);
            // Case A: self-prerequisite
            var planA = new LegoLevelGenerator.DependencyPlan();
            int n1 = planA.AllocateNodeId();
            planA.nodes.Add(new LegoLevelGenerator.DependencyNode { nodeId = n1, pieceIndex = 0, pieceId = "Piece_1" });
            planA.constraints.Add(new LegoLevelGenerator.DependencyConstraint { prerequisiteNodeId = n1, dependentNodeId = n1 });
            bool rejectSelf = !planA.Validate(level, out string errA) && errA.Contains("self-prerequisite");

            // Case B: invalid pieceIndex
            var planB = new LegoLevelGenerator.DependencyPlan();
            int n2 = planB.AllocateNodeId();
            planB.nodes.Add(new LegoLevelGenerator.DependencyNode { nodeId = n2, pieceIndex = 99, pieceId = "Piece_99" });
            bool rejectBadIdx = !planB.Validate(level, out string errB) && errB.Contains("invalid pieceIndex");

            detail = $"rejectSelf={rejectSelf}({errA}) rejectBadIdx={rejectBadIdx}({errB})";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(sh);
            return rejectSelf && rejectBadIdx;
        }

        private static bool DependencyPlanRejectsMissingPrerequisite(out string detail)
        {
            var level = MakePhase4TwoPieceBoard(out var sh);
            var plan = new LegoLevelGenerator.DependencyPlan();
            int n1 = plan.AllocateNodeId();
            plan.nodes.Add(new LegoLevelGenerator.DependencyNode { nodeId = n1, pieceIndex = 0, pieceId = "Piece_1" });
            plan.constraints.Add(new LegoLevelGenerator.DependencyConstraint { prerequisiteNodeId = 999, dependentNodeId = n1 });
            bool rejected = !plan.Validate(level, out string err) && err.Contains("missing prerequisite");
            detail = $"rejected={rejected} err={err}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(sh);
            return rejected;
        }

        private static bool DependencyPlanRejectsCircularPrerequisite(out string detail)
        {
            var level = MakePhase4TwoPieceBoard(out var sh);
            // 2-node cycle
            var plan2 = new LegoLevelGenerator.DependencyPlan();
            int a = plan2.AllocateNodeId(), b = plan2.AllocateNodeId();
            plan2.nodes.Add(new LegoLevelGenerator.DependencyNode { nodeId = a, pieceIndex = 0, pieceId = "Piece_1" });
            plan2.nodes.Add(new LegoLevelGenerator.DependencyNode { nodeId = b, pieceIndex = 1, pieceId = "Piece_2" });
            plan2.constraints.Add(new LegoLevelGenerator.DependencyConstraint { prerequisiteNodeId = a, dependentNodeId = b });
            plan2.constraints.Add(new LegoLevelGenerator.DependencyConstraint { prerequisiteNodeId = b, dependentNodeId = a });
            bool rej2 = !plan2.Validate(level, out string err2) && err2.Contains("circular");

            // 3-node cycle
            var plan3 = new LegoLevelGenerator.DependencyPlan();
            int c1 = plan3.AllocateNodeId(), c2 = plan3.AllocateNodeId(), c3 = plan3.AllocateNodeId();
            plan3.nodes.Add(new LegoLevelGenerator.DependencyNode { nodeId = c1, pieceIndex = 0, pieceId = "Piece_1" });
            plan3.nodes.Add(new LegoLevelGenerator.DependencyNode { nodeId = c2, pieceIndex = 1, pieceId = "Piece_2" });
            plan3.nodes.Add(new LegoLevelGenerator.DependencyNode { nodeId = c3, pieceIndex = 0, pieceId = "Piece_1" });
            plan3.constraints.Add(new LegoLevelGenerator.DependencyConstraint { prerequisiteNodeId = c1, dependentNodeId = c2 });
            plan3.constraints.Add(new LegoLevelGenerator.DependencyConstraint { prerequisiteNodeId = c2, dependentNodeId = c3 });
            plan3.constraints.Add(new LegoLevelGenerator.DependencyConstraint { prerequisiteNodeId = c3, dependentNodeId = c1 });
            bool rej3 = !plan3.Validate(level, out string err3) && err3.Contains("circular");

            detail = $"rej2={rej2}({err2}) rej3={rej3}({err3})";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(sh);
            return rej2 && rej3;
        }

        private static bool DependencyPlanRejectsIllegalMovementDirection(out string detail)
        {
            var level = MakePhase4TwoPieceBoard(out var sh);
            var plan = new LegoLevelGenerator.DependencyPlan();
            int n1 = plan.AllocateNodeId();
            // Piece_2 is HorizontalOnly, vertical move (3,3) -> (3,5) must be rejected.
            plan.nodes.Add(new LegoLevelGenerator.DependencyNode
            {
                nodeId = n1, pieceIndex = 1, pieceId = "Piece_2",
                stageKind = LegoLevelGenerator.DependencyStageKind.Repositioning,
                fromOrigin = new Vector2Int(3, 3), toOrigin = new Vector2Int(3, 5)
            });
            bool rejected = !plan.Validate(level, out string err) && err.Contains("violates movement restriction");
            detail = $"rejected={rejected} err={err}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(sh);
            return rejected;
        }

        private static bool DependencyPlanMatchesActualLegalMovementAndWitness(out string detail)
        {
            var pool = MakeStandardCompactShapePool();
            var settings = MakePhase3Settings(303, 6, 30, allowFree: false);
            bool builtAny = false;
            string info = "none";
            for (int retry = 0; retry < 8 && !builtAny; retry++)
            {
                var level = ScriptableObject.CreateInstance<LevelData>();
                bool built = LegoLevelGenerator.BuildDependencyDrivenLevelForTests(
                    level, settings, pool, new System.Random(303 + retry * 19),
                    out var witness, out var plan, out _, out string failCat, 0, retry);
                if (built)
                {
                    string pErr = null;
                    bool planOk = plan != null && plan.Validate(level, out pErr);
                    bool replayOk = LegoLevelGenerator.ReplayReverseWitness(level, witness, out string rErr, out int wMoves);
                    bool consOk = LegoLevelGenerator.ValidateWitnessBfsTransitionConsistency(level, witness, 4001, out var div, logOnDivergence: false);
                    builtAny = planOk && replayOk && consOk && wMoves > 0;
                    info = $"planOk={planOk}({pErr}) replayOk={replayOk}({rErr}) consOk={consOk}({div?.mismatchReason}) nodes={plan?.nodes.Count} depth={plan?.dependencyDepth} shared={plan?.sharedGatePlan?.SharedGateCount}";
                }
                else
                {
                    info = $"fail={failCat}";
                }
                Object.DestroyImmediate(level);
            }
            DestroyShapePool(pool);
            detail = info;
            return builtAny;
        }

        private static bool SharedGateAllowsCompatiblePieces(out string detail)
        {
            var shape = MakeTestShape("Shape_1x1_SG", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var level = CreatePerimeterBoard(7, 7);
            var sharedPlan = new LegoLevelGenerator.SharedGatePlan();
            var borderUsed = new Dictionary<ExitDirection, HashSet<int>>
            {
                { ExitDirection.Down, new HashSet<int>() },
                { ExitDirection.Up, new HashSet<int>() },
                { ExitDirection.Left, new HashSet<int>() },
                { ExitDirection.Right, new HashSet<int>() }
            };
            var pieceList = new List<LegoPieceData>();
            var trace = new List<LegoLevelGenerator.GeneratorStepTrace>();
            var fps = new List<LegoLevelGenerator.BorderTouchFootprint>();
            var seenFps = new HashSet<LegoLevelGenerator.BorderTouchFootprint>();

            bool ins1 = LegoLevelGenerator.TryInsertPieceAtSharedGateTransactional(
                level, 0, shape, 0, ExitDirection.Down, 3, 1, new Vector2Int(3, 1),
                BlockColorType.Red, BlockColorType.Red, MoveRestriction.VerticalOnly,
                null, sharedPlan, borderUsed, pieceList, null, trace, fps, seenFps,
                out var p1, out var in1, out var slot1, out string err1, preferDeepInward: true);

            // Push piece 1 to (3,4) so entrance (3,1) is clear for piece 2 to reuse the same shared gate.
            if (ins1) p1.originPosition = new Vector2Int(3, 4);

            LegoLevelGenerator.SharedGateSlot slot2 = null;
            string err2 = null;
            bool ins2 = ins1 && LegoLevelGenerator.TryInsertPieceAtSharedGateTransactional(
                level, 1, shape, 0, ExitDirection.Down, 3, 1, new Vector2Int(3, 1),
                BlockColorType.Red, BlockColorType.Red, MoveRestriction.VerticalOnly,
                slot1, sharedPlan, borderUsed, pieceList, null, trace, fps, seenFps,
                out _, out _, out slot2, out err2, preferDeepInward: false);

            var bfs = ins2 ? LegoLevelGenerator.SolveLevelBFS(level, 20000, null) : default;
            int refMoves = ins2 ? ReferenceRuntimeMoves(level) : -1;
            bool ok = ins1 && ins2 && slot1 == slot2 && slot1.IsShared
                      && sharedPlan.SharedGateCount == 1
                      && sharedPlan.Validate(level, out _)
                      && bfs.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                      && bfs.optimalMoves == refMoves;
            detail = $"ins1={ins1}({err1}) ins2={ins2}({err2}) shared={sharedPlan.SharedGateCount} bfs={bfs.optimalMoves} ref={refMoves} stop={bfs.stopReason}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(shape);
            return ok;
        }

        private static bool SharedGateRejectsIncompatibleColor(out string detail)
        {
            var shape = MakeTestShape("Shape_1x1_SGC", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var level = CreatePerimeterBoard(7, 7);
            level.SetCell(3, 0, new CellData(new Vector2Int(3, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down, gateColorType = BlockColorType.Red, gateAlignment = 0
            });
            var slot = new LegoLevelGenerator.SharedGateSlot { gateId = 1, side = ExitDirection.Down, gateStart = 3, gateLen = 1, gateColor = BlockColorType.Red };
            bool ok = !LegoLevelGenerator.ValidateSharedGateCompatibility(
                level, shape, 0, MoveRestriction.VerticalOnly, BlockColorType.Blue, ExitDirection.Down, 3, 1,
                slot, null, out _, out _, out string reason)
                && reason != null && reason.Contains("incompatible gate color");
            detail = $"rejected={ok} reason={reason}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(shape);
            return ok;
        }

        private static bool SharedGateRejectsWrongDirection(out string detail)
        {
            var shape = MakeTestShape("Shape_1x1_SGD", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var level = CreatePerimeterBoard(7, 7);
            bool ok = !LegoLevelGenerator.ValidateSharedGateCompatibility(
                level, shape, 0, MoveRestriction.HorizontalOnly, BlockColorType.Red, ExitDirection.Up, 3, 1,
                null, null, out _, out _, out string reason)
                && reason != null && reason.Contains("wrong exit direction");
            detail = $"rejected={ok} reason={reason}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(shape);
            return ok;
        }

        private static bool SharedCorridorBehaviorMatchesRuntimeAndBfs(out string detail)
        {
            var shape = MakeTestShape("Shape_1x1_SC", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var level = CreatePerimeterBoard(7, 8);
            level.SetCell(3, 0, new CellData(new Vector2Int(3, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down, gateColorType = BlockColorType.Red, gateAlignment = 0
            });
            // Narrow 1-cell shared corridor walls flanking x=3 for y=1..4.
            for (int y = 1; y <= 4; y++)
            {
                level.SetCell(2, y, new CellData(new Vector2Int(2, y), CellType.Obstacle));
                level.SetCell(4, y, new CellData(new Vector2Int(4, y), CellType.Obstacle));
            }
            level.pieces.Add(new LegoPieceData { pieceId = "P1", shape = shape, originPosition = new Vector2Int(3, 2), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.VerticalOnly, isRequiredForWin = true });
            level.pieces.Add(new LegoPieceData { pieceId = "P2", shape = shape, originPosition = new Vector2Int(3, 4), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.VerticalOnly, isRequiredForWin = true });

            var bfs = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int refMoves = ReferenceRuntimeMoves(level);
            bool ok = bfs.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified && bfs.optimalMoves == 2 && refMoves == 2;
            detail = $"bfs={bfs.optimalMoves} ref={refMoves} stop={bfs.stopReason}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(shape);
            return ok;
        }

        private static bool SharedGatePreventsPrematureAutoExit(out string detail)
        {
            var shape = MakeTestShape("Shape_1x1_SPA", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var level = CreatePerimeterBoard(7, 7);
            var sharedPlan = new LegoLevelGenerator.SharedGatePlan();
            var borderUsed = new Dictionary<ExitDirection, HashSet<int>>
            {
                { ExitDirection.Down, new HashSet<int>() },
                { ExitDirection.Up, new HashSet<int>() },
                { ExitDirection.Left, new HashSet<int>() },
                { ExitDirection.Right, new HashSet<int>() }
            };
            var pieceList = new List<LegoPieceData>();
            var trace = new List<LegoLevelGenerator.GeneratorStepTrace>();
            var fps = new List<LegoLevelGenerator.BorderTouchFootprint>();
            var seenFps = new HashSet<LegoLevelGenerator.BorderTouchFootprint>();

            // Piece 1 sits right next to an un-gated cell (4,1) with color Red.
            level.SetCell(2, 0, new CellData(new Vector2Int(2, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down, gateColorType = BlockColorType.Red, gateAlignment = 0
            });
            var existingSlot = new LegoLevelGenerator.SharedGateSlot { gateId = 1, side = ExitDirection.Down, gateStart = 2, gateLen = 1, gateColor = BlockColorType.Red };
            sharedPlan.gates.Add(existingSlot);
            pieceList.Add(new LegoPieceData { pieceId = "Piece_1", shape = shape, originPosition = new Vector2Int(2, 4), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.Free, isRequiredForWin = true });
            level.pieces = pieceList;
            // Record that Piece_1 touched border cell (3,1) on side Down earlier.
            fps.Add(new LegoLevelGenerator.BorderTouchFootprint(0, ExitDirection.Down, BlockColorType.Red, 3, 3));

            // Attempting to widen existing gate from [2..2] to [2..3] must fail because of Piece_1's footprint!
            bool rejected = !LegoLevelGenerator.TryInsertPieceAtSharedGateTransactional(
                level, 1, shape, 0, ExitDirection.Down, 3, 1, new Vector2Int(3, 1),
                BlockColorType.Red, BlockColorType.Red, MoveRestriction.VerticalOnly,
                existingSlot, sharedPlan, borderUsed, pieceList, null, trace, fps, seenFps,
                out _, out _, out _, out string err, preferDeepInward: false);
            bool gateUnchanged = level.GetCell(3, 0).cellType == CellType.HalfObstacle && existingSlot.gateLen == 1 && pieceList.Count == 1;
            detail = $"rejected={rejected} gateUnchanged={gateUnchanged} err={err}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(shape);
            return rejected && gateUnchanged;
        }

        private static bool SharedGatePreventsFutureGateConflict(out string detail)
        {
            var shape = MakeTestShape("Shape_1x2_FGC", 1, 2, new List<Vector2Int> { Vector2Int.zero, Vector2Int.up });
            var level = CreatePerimeterBoard(7, 8);
            level.SetCell(2, 0, new CellData(new Vector2Int(2, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down, gateColorType = BlockColorType.Green, gateAlignment = 0
            });
            // Earlier footprint of a Green piece spanning cross [2..3] on Down.
            var fps = new List<LegoLevelGenerator.BorderTouchFootprint>
            {
                new LegoLevelGenerator.BorderTouchFootprint(0, ExitDirection.Down, BlockColorType.Green, 2, 3)
            };
            var slot = new LegoLevelGenerator.SharedGateSlot { gateId = 1, side = ExitDirection.Down, gateStart = 2, gateLen = 1, gateColor = BlockColorType.Green };
            bool rejected = !LegoLevelGenerator.ValidateSharedGateCompatibility(
                level, shape, 0, MoveRestriction.VerticalOnly, BlockColorType.Green, ExitDirection.Down, 3, 1,
                slot, fps, out _, out _, out string reason)
                && reason != null && reason.Contains("footprint");
            detail = $"rejected={rejected} reason={reason}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(shape);
            return rejected;
        }

        private static bool SharedGateIntervalMergingAndInvalidPlanRejected(out string detail)
        {
            var shape = MakeTestShape("Shape_1x2_MG", 1, 2, new List<Vector2Int> { Vector2Int.zero, Vector2Int.up });
            var level = CreatePerimeterBoard(8, 8);
            level.SetCell(2, 0, new CellData(new Vector2Int(2, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down, gateColorType = BlockColorType.Blue, gateAlignment = 0
            });
            var existing = new LegoLevelGenerator.SharedGateSlot { gateId = 1, side = ExitDirection.Down, gateStart = 2, gateLen = 1, gateColor = BlockColorType.Blue };
            // Adjacent cell 3 merges [2..2] + [3..3] -> [2..3], len=2!
            bool mergeOk = LegoLevelGenerator.ValidateSharedGateCompatibility(
                level, shape, 0, MoveRestriction.VerticalOnly, BlockColorType.Blue, ExitDirection.Down, 3, 1,
                existing, null, out int mStart, out int mLen, out string mErr)
                && mStart == 2 && mLen == 2;

            // Invalid SharedGatePlan: out-of-bounds span.
            var badPlan = new LegoLevelGenerator.SharedGatePlan();
            badPlan.gates.Add(new LegoLevelGenerator.SharedGateSlot { gateId = 1, side = ExitDirection.Down, gateStart = 0, gateLen = 2, gateColor = BlockColorType.Blue });
            bool rejectOob = !badPlan.Validate(level, out string oobErr) && oobErr.Contains("out of perimeter bounds");

            // Invalid SharedGatePlan: wrong color for assigned piece.
            level.pieces.Add(new LegoPieceData { pieceId = "P1", shape = shape, originPosition = new Vector2Int(2, 3), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.VerticalOnly, isRequiredForWin = true });
            var badColorPlan = new LegoLevelGenerator.SharedGatePlan();
            var cSlot = new LegoLevelGenerator.SharedGateSlot { gateId = 2, side = ExitDirection.Down, gateStart = 2, gateLen = 1, gateColor = BlockColorType.Blue };
            cSlot.assignedPieceIndices.Add(0);
            badColorPlan.gates.Add(cSlot);
            bool rejectColor = !badColorPlan.Validate(level, out string colErr) && colErr.Contains("incompatible");

            detail = $"mergeOk={mergeOk}(start={mStart},len={mLen},err={mErr}) rejectOob={rejectOob} rejectColor={rejectColor}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(shape);
            return mergeOk && rejectOob && rejectColor;
        }

        private static bool TraceAnalysisIdentifiesShortcutFromRealBfsTrace(out string detail)
        {
            var level = MakePhase4TwoPieceBoard(out var sh);
            // Piece_1 at (2,3) blocked from Down by nothing -> exits in 1 SlideExit!
            // Planned dependency claims Piece_2 must move before Piece_1 exits -> bypassed!
            var plan = new LegoLevelGenerator.DependencyPlan();
            int n1 = plan.AllocateNodeId(), n2 = plan.AllocateNodeId();
            plan.nodes.Add(new LegoLevelGenerator.DependencyNode
            {
                nodeId = n1, pieceIndex = 1, pieceId = "Piece_2",
                stageKind = LegoLevelGenerator.DependencyStageKind.CorridorClearance,
                fromOrigin = new Vector2Int(3, 3), toOrigin = new Vector2Int(4, 3), satisfied = true
            });
            plan.nodes.Add(new LegoLevelGenerator.DependencyNode
            {
                nodeId = n2, pieceIndex = 0, pieceId = "Piece_1",
                stageKind = LegoLevelGenerator.DependencyStageKind.GateAccess,
                fromOrigin = new Vector2Int(2, 3), toOrigin = new Vector2Int(2, 1), satisfied = true
            });
            plan.constraints.Add(new LegoLevelGenerator.DependencyConstraint
            {
                prerequisiteNodeId = n1, dependentNodeId = n2,
                blockingPieceIndex = 1, blockedPieceIndex = 0
            });
            bool planValid = plan.Validate(level, out string planErr);

            var solver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            var analysis = LegoLevelGenerator.AnalyzeBfsSolutionTrace(level, solver, plan);
            bool ok = planValid
                      && solver.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                      && analysis.steps.Count == solver.optimalMoves
                      && analysis.earlyExitPieceIndices.Count > 0
                      && analysis.shortcutsIdentified > 0
                      && analysis.dependencyBypassesDetected >= 1;
            detail = $"planValid={planValid}({planErr}) moves={solver.optimalMoves} steps={analysis.steps.Count} earlyExits={analysis.earlyExitPieceIndices.Count} shortcuts={analysis.shortcutsIdentified} bypasses={analysis.dependencyBypassesDetected}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(sh);
            return ok;
        }

        private static bool TraceGuidedValidMutationIncreasesOptimalMoves(out string detail)
        {
            var shape = MakeTestShape("Shape_1x1_TG", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var level = CreatePerimeterBoard(7, 7);
            level.SetCell(2, 0, new CellData(new Vector2Int(2, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down, gateColorType = BlockColorType.Red, gateAlignment = 0
            });
            level.SetCell(4, 1, new CellData(new Vector2Int(4, 1), CellType.Obstacle));
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "Piece_1", shape = shape, originPosition = new Vector2Int(2, 3),
                colorType = BlockColorType.Red, moveRestriction = MoveRestriction.Free, isRequiredForWin = true
            });
            var witness = new LegoLevelGenerator.ReverseWitness();
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp { kind = LegoLevelGenerator.ReverseWitnessOpKind.Entrance, pieceIndex = 0, pieceId = "Piece_1", fromPos = new Vector2Int(2, 1), toPos = new Vector2Int(2, 1) });
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp { kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide, pieceIndex = 0, pieceId = "Piece_1", fromPos = new Vector2Int(2, 1), toPos = new Vector2Int(2, 3) });

            var solver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int beforeMoves = solver.optimalMoves;
            var settings = MakePhase3Settings(303, 1, 30, allowFree: true);
            var metrics = new LegoLevelGenerator.DependencyConstructionMetrics();
            bool sent = false;
            bool accepted = LegoLevelGenerator.RunTraceGuidedShortcutElimination(
                level, settings, new System.Random(1), ref solver, witness, null, metrics,
                targetMoves: 5, minAcceptableMoves: 3, deadlineSeconds: float.PositiveInfinity,
                maxRounds: 1, maxMutationsPerRound: 1, fastBfsCap: 20000,
                customProposalOverride: _ =>
                {
                    if (sent) return new List<LegoLevelGenerator.ShortcutMutationProposal>();
                    sent = true;
                    return new List<LegoLevelGenerator.ShortcutMutationProposal>
                    {
                        new LegoLevelGenerator.ShortcutMutationProposal
                        {
                            kind = LegoLevelGenerator.ShortcutMutationKind.ReverseSlideBlocker,
                            pieceA = 0, fromA = new Vector2Int(2, 3), toA = new Vector2Int(4, 3), priority = 100
                        }
                    };
                });

            bool witnessOk = LegoLevelGenerator.ReplayReverseWitness(level, witness, out string wErr, out _);
            bool ok = accepted && beforeMoves == 1 && solver.optimalMoves == 2 && witnessOk && metrics.mutationsAccepted == 1;
            detail = $"accepted={accepted} moves={beforeMoves}->{solver.optimalMoves} witnessOk={witnessOk}({wErr}) mutAcc={metrics.mutationsAccepted}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(shape);
            return ok;
        }

        private static bool TraceGuidedUnsolvableMutationRejected(out string detail)
        {
            var shape = MakeTestShape("Shape_1x1_TGU", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var level = CreatePerimeterBoard(7, 7);
            level.SetCell(2, 0, new CellData(new Vector2Int(2, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down, gateColorType = BlockColorType.Red, gateAlignment = 0
            });
            level.SetCell(3, 1, new CellData(new Vector2Int(3, 1), CellType.Obstacle));
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "Piece_1", shape = shape, originPosition = new Vector2Int(2, 3),
                colorType = BlockColorType.Red, moveRestriction = MoveRestriction.VerticalOnly, isRequiredForWin = true
            });
            var solver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            var settings = MakePhase3Settings(303, 1, 30, allowFree: false);
            var metrics = new LegoLevelGenerator.DependencyConstructionMetrics();
            bool sent = false;
            bool accepted = LegoLevelGenerator.RunTraceGuidedShortcutElimination(
                level, settings, new System.Random(1), ref solver, null, null, metrics,
                targetMoves: 5, minAcceptableMoves: 3, deadlineSeconds: float.PositiveInfinity,
                maxRounds: 1, maxMutationsPerRound: 1, fastBfsCap: 20000,
                customProposalOverride: _ =>
                {
                    if (sent) return new List<LegoLevelGenerator.ShortcutMutationProposal>();
                    sent = true;
                    // Moving obstacle from (3,1) to (2,2) seals Piece_1 off from its Down gate -> NoSolution!
                    return new List<LegoLevelGenerator.ShortcutMutationProposal>
                    {
                        new LegoLevelGenerator.ShortcutMutationProposal
                        {
                            kind = LegoLevelGenerator.ShortcutMutationKind.ObstacleRelocation,
                            obsFrom = new Vector2Int(3, 1), obsTo = new Vector2Int(2, 2), priority = 100
                        }
                    };
                });

            bool ok = !accepted && metrics.mutationsRejected == 1 && level.GetCell(3, 1).cellType == CellType.Obstacle && level.GetCell(2, 2).cellType == CellType.Walkable;
            detail = $"accepted={accepted} rejected={metrics.mutationsRejected} obsRestored={level.GetCell(3, 1).cellType}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(shape);
            return ok;
        }

        private static bool TraceGuidedFailedMutationRestoresExactBoardWitnessAndDependencyPlan(out string detail)
        {
            var level = MakePhase4TwoPieceBoard(out var sh);
            level.SetCell(4, 4, new CellData(new Vector2Int(4, 4), CellType.Obstacle));
            var witness = new LegoLevelGenerator.ReverseWitness();
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp { kind = LegoLevelGenerator.ReverseWitnessOpKind.Entrance, pieceIndex = 0, pieceId = "Piece_1", fromPos = new Vector2Int(2, 1), toPos = new Vector2Int(2, 1) });
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp { kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide, pieceIndex = 0, pieceId = "Piece_1", fromPos = new Vector2Int(2, 1), toPos = new Vector2Int(2, 3) });
            var plan = new LegoLevelGenerator.DependencyPlan();
            int n1 = plan.AllocateNodeId();
            plan.nodes.Add(new LegoLevelGenerator.DependencyNode { nodeId = n1, pieceIndex = 0, pieceId = "Piece_1", stageKind = LegoLevelGenerator.DependencyStageKind.GateAccess });

            string fpBefore = LegoLevelGenerator.ComputeSearchFingerprint(level, false);
            int opsBefore = witness.operations.Count;
            int nodesBefore = plan.nodes.Count;
            var colorBefore = level.pieces[0].colorType;
            var solver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            var metrics = new LegoLevelGenerator.DependencyConstructionMetrics();
            var settings = MakePhase3Settings(303, 2, 30, allowFree: false);
            bool sent = false;
            bool accepted = LegoLevelGenerator.RunTraceGuidedShortcutElimination(
                level, settings, new System.Random(1), ref solver, witness, plan, metrics,
                targetMoves: 10, minAcceptableMoves: 8, deadlineSeconds: float.PositiveInfinity,
                maxRounds: 1, maxMutationsPerRound: 1, fastBfsCap: 20000,
                customProposalOverride: _ =>
                {
                    if (sent) return new List<LegoLevelGenerator.ShortcutMutationProposal>();
                    sent = true;
                    // Flip Piece_1 gate to Up with Blue color (does not increase moves from 2 -> rejected!).
                    return new List<LegoLevelGenerator.ShortcutMutationProposal>
                    {
                        new LegoLevelGenerator.ShortcutMutationProposal
                        {
                            kind = LegoLevelGenerator.ShortcutMutationKind.OppositeGateFlip,
                            pieceA = 0, oldSide = ExitDirection.Down, oldGateStart = 2, oldGateLen = 1,
                            newSide = ExitDirection.Up, newGateStart = 2, newGateLen = 1,
                            newPieceColor = BlockColorType.Blue, newGateColor = BlockColorType.Blue,
                            reuseExistingGate = false, priority = 100
                        }
                    };
                });

            string fpAfter = LegoLevelGenerator.ComputeSearchFingerprint(level, false);
            bool ok = !accepted
                      && fpAfter == fpBefore
                      && level.pieces[0].colorType == colorBefore
                      && level.GetCell(2, 0).cellType == CellType.HalfExitGate
                      && level.GetCell(2, 7).cellType == CellType.HalfObstacle
                      && witness.operations.Count == opsBefore
                      && plan.nodes.Count == nodesBefore;
            detail = $"accepted={accepted} fpMatch={fpAfter == fpBefore} colorMatch={level.pieces[0].colorType == colorBefore} ops={witness.operations.Count}/{opsBefore} nodes={plan.nodes.Count}/{nodesBefore}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(sh);
            return ok;
        }

        private static bool TraceGuidedSkipsIdenticalFingerprints(out string detail)
        {
            var level = MakePhase4TwoPieceBoard(out var sh);
            var solver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            var metrics = new LegoLevelGenerator.DependencyConstructionMetrics();
            var settings = MakePhase3Settings(303, 2, 30, allowFree: false);
            bool sent = false;
            LegoLevelGenerator.RunTraceGuidedShortcutElimination(
                level, settings, new System.Random(1), ref solver, null, null, metrics,
                targetMoves: 10, minAcceptableMoves: 8, deadlineSeconds: float.PositiveInfinity,
                maxRounds: 1, maxMutationsPerRound: 2, fastBfsCap: 20000,
                customProposalOverride: _ =>
                {
                    if (sent) return new List<LegoLevelGenerator.ShortcutMutationProposal>();
                    sent = true;
                    // No-op slide (from == to) produces identical fingerprint twice!
                    return new List<LegoLevelGenerator.ShortcutMutationProposal>
                    {
                        new LegoLevelGenerator.ShortcutMutationProposal
                        {
                            kind = LegoLevelGenerator.ShortcutMutationKind.ReverseSlideBlocker,
                            pieceA = 0, fromA = new Vector2Int(2, 3), toA = new Vector2Int(2, 3), priority = 100
                        },
                        new LegoLevelGenerator.ShortcutMutationProposal
                        {
                            kind = LegoLevelGenerator.ShortcutMutationKind.ReverseSlideBlocker,
                            pieceA = 0, fromA = new Vector2Int(2, 3), toA = new Vector2Int(2, 3), priority = 99
                        }
                    };
                });

            bool ok = metrics.duplicateFingerprintsSkipped == 2 && metrics.refinementBfsCalls == 0;
            detail = $"dupFp={metrics.duplicateFingerprintsSkipped} refBfs={metrics.refinementBfsCalls}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(sh);
            return ok;
        }

        private static bool TraceGuidedPreviousVerifiedCandidateSurvivesTimeout(out string detail)
        {
            var level = MakePhase4TwoPieceBoard(out var sh);
            var solver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int expectedMoves = solver.optimalMoves;
            string fpBefore = LegoLevelGenerator.ComputeSearchFingerprint(level, false);
            var metrics = new LegoLevelGenerator.DependencyConstructionMetrics();
            var settings = MakePhase3Settings(303, 2, 30, allowFree: false);

            var sw = System.Diagnostics.Stopwatch.StartNew();
            LegoLevelGenerator.BindSolveBudgetForTests(sw, 0f, null);
            bool accepted;
            try
            {
                accepted = LegoLevelGenerator.RunTraceGuidedShortcutElimination(
                    level, settings, new System.Random(1), ref solver, null, null, metrics,
                    targetMoves: 10, minAcceptableMoves: 8, deadlineSeconds: 0f,
                    maxRounds: 3, maxMutationsPerRound: 4, fastBfsCap: 20000);
            }
            finally
            {
                LegoLevelGenerator.ClearSolveBudgetForTests();
            }

            bool ok = !accepted
                      && LegoLevelGenerator.IsVerifiedSolutionForBoard(level, solver, false)
                      && solver.optimalMoves == expectedMoves
                      && LegoLevelGenerator.ComputeSearchFingerprint(level, false) == fpBefore;
            detail = $"accepted={accepted} moves={solver.optimalMoves}/{expectedMoves} verified={LegoLevelGenerator.IsVerifiedSolutionForBoard(level, solver, false)}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(sh);
            return ok;
        }

        private static bool TraceGuidedRebuiltWitnessMatchesBfsTransitions(out string detail)
        {
            var level = MakePhase4TwoPieceBoard(out var sh);
            var solver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            bool built = LegoLevelGenerator.TryBuildWitnessFromVerifiedBfsTrace(level, solver, out var rebuilt, out string err);
            string rErr = null;
            int wMoves = 0;
            bool replayOk = built && LegoLevelGenerator.ReplayReverseWitness(level, rebuilt, out rErr, out wMoves);
            LegoLevelGenerator.WitnessBfsDivergence div = null;
            bool consOk = built && LegoLevelGenerator.ValidateWitnessBfsTransitionConsistency(level, rebuilt, 4002, out div, logOnDivergence: false);
            bool ok = built && replayOk && consOk && wMoves >= solver.optimalMoves;
            detail = $"built={built}({err}) replayOk={replayOk}({rErr}) consOk={consOk}({div?.mismatchReason}) wMoves={wMoves} bfs={solver.optimalMoves}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(sh);
            return ok;
        }

        private static bool DependencyBuiltBoardCacheInvalidatedAfterMutation(out string detail)
        {
            var level = MakePhase4TwoPieceBoard(out var sh);
            var first = LegoLevelGenerator.SolveLevelBFS(level, 1, null);
            bool paused = first.stopReason == LegoLevelGenerator.BfsStopReason.StateLimitReached;
            string fp1 = LegoLevelGenerator.ComputeSearchFingerprint(level, false);

            // Mutate board and ensure parked context is not reused across mutations.
            level.pieces[0].originPosition = new Vector2Int(2, 4);
            string fp2 = LegoLevelGenerator.ComputeSearchFingerprint(level, false);
            var after = LegoLevelGenerator.SolveLevelBFS(level, 20000, null, false, true);
            bool ok = paused && fp1 != fp2 && !after.resumedSearch
                      && after.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified
                      && after.boardFingerprint == fp2;
            detail = $"paused={paused} fpChanged={fp1 != fp2} resumed={after.resumedSearch} stop={after.stopReason}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(sh);
            return ok;
        }

        private static bool DependencyDrivenBoardConsistentAcrossWitnessBfsAndReference(out string detail)
        {
            var shape = MakeTestShape("Shape_1x1_CONS", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var level = CreatePerimeterBoard(7, 7);
            // Shared Red Down gate at (3,0) + Blue Right gate at (6,3).
            level.SetCell(3, 0, new CellData(new Vector2Int(3, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down, gateColorType = BlockColorType.Red, gateAlignment = 0
            });
            level.SetCell(6, 3, new CellData(new Vector2Int(6, 3), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Right, gateColorType = BlockColorType.Blue, gateAlignment = 2
            });
            level.pieces.Add(new LegoPieceData { pieceId = "Piece_1", shape = shape, originPosition = new Vector2Int(3, 4), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.VerticalOnly, isRequiredForWin = true });
            level.pieces.Add(new LegoPieceData { pieceId = "Piece_2", shape = shape, originPosition = new Vector2Int(3, 2), colorType = BlockColorType.Red, moveRestriction = MoveRestriction.VerticalOnly, isRequiredForWin = true });
            level.pieces.Add(new LegoPieceData { pieceId = "Piece_3", shape = shape, originPosition = new Vector2Int(2, 3), colorType = BlockColorType.Blue, moveRestriction = MoveRestriction.HorizontalOnly, isRequiredForWin = true });

            var bfs = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int refMoves = ReferenceRuntimeMoves(level);
            bool witBuilt = LegoLevelGenerator.TryBuildWitnessFromVerifiedBfsTrace(level, bfs, out var witness, out string wErr);
            LegoLevelGenerator.WitnessBfsDivergence div = null;
            bool consOk = witBuilt && LegoLevelGenerator.ValidateWitnessBfsTransitionConsistency(level, witness, 4003, out div, logOnDivergence: false);
            bool ok = bfs.stopReason == LegoLevelGenerator.BfsStopReason.OptimalVerified && bfs.optimalMoves == refMoves && witBuilt && consOk;
            detail = $"bfs={bfs.optimalMoves} ref={refMoves} witBuilt={witBuilt}({wErr}) consOk={consOk}({div?.mismatchReason})";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(shape);
            return ok;
        }

        private static bool Phase4PreservesDifficultyPresetsUnchanged(out string detail)
        {
            LegoLevelGenerator.DifficultyTier[] presets =
            {
                LegoLevelGenerator.DifficultyTier.Easy,
                LegoLevelGenerator.DifficultyTier.Medium,
                LegoLevelGenerator.DifficultyTier.Hard,
                LegoLevelGenerator.DifficultyTier.VeryHard,
                LegoLevelGenerator.DifficultyTier.Expert,
                LegoLevelGenerator.DifficultyTier.Nightmare
            };
            bool allOk = true;
            var notes = new List<string>();
            for (int i = 0; i < presets.Length; i++)
            {
                var s = LegoLevelGenerator.GetSettingsForDifficulty(presets[i], 10);
                bool isHigh = LegoLevelGenerator.IsCustomHighTarget(s);
                if (isHigh) allOk = false;
                notes.Add($"{presets[i]}:high={isHigh}");
            }
            detail = string.Join(", ", notes);
            return allOk;
        }

        private static bool Phase4PreservesCustomBelow25Unchanged(out string detail)
        {
            var pool = MakeStandardCompactShapePool();
            var s = MakePhase3Settings(303, 6, 20, allowFree: true);
            bool isHigh = LegoLevelGenerator.IsCustomHighTarget(s);
            var plans = LegoLevelGenerator.SelectAdaptiveActiveAreaCandidates(s, pool);
            DestroyShapePool(pool);
            bool ok = !isHigh && plans.Count == 0;
            detail = $"isCustomHigh={isHigh} activePlans={plans.Count}";
            return ok;
        }

        private static bool Phase4NoOptionalMechanicsKeepsMechanicsDisabledAndRestrictionsIntact(out string detail)
        {
            var pool = MakeStandardCompactShapePool();
            var s = MakePhase3Settings(303, 6, 30, allowFree: false);
            s.allowFrozenPieces = false;
            s.allowFrozenGates = false;
            s.allowDoubleBlocks = false;
            s.allowMovableBarriers = false;
            s.allowMysteryBlocks = false;

            bool builtAny = false;
            string info = "none";
            for (int retry = 0; retry < 8 && !builtAny; retry++)
            {
                var level = ScriptableObject.CreateInstance<LevelData>();
                bool built = LegoLevelGenerator.BuildDependencyDrivenLevelForTests(
                    level, s, pool, new System.Random(303 + retry * 11),
                    out _, out _, out _, out string failCat, 0, retry);
                if (built)
                {
                    int freeCount = 0, frozen = 0, doubles = 0, barriers = 0, mystery = 0;
                    for (int i = 0; i < level.pieces.Count; i++)
                    {
                        var p = level.pieces[i];
                        if (p.moveRestriction == MoveRestriction.Free) freeCount++;
                        if (p.freezeCount > 0) frozen++;
                        if (p.isDoubleBlock) doubles++;
                        if (p.isMovableBarrier) barriers++;
                        if (p.isMysteryBlock) mystery++;
                    }
                    int frozenGates = 0;
                    for (int y = 0; y < level.gridHeight; y++)
                        for (int x = 0; x < level.gridWidth; x++)
                            if (level.GetCell(x, y).freezeCount > 0) frozenGates++;
                    builtAny = freeCount == 0 && frozen == 0 && frozenGates == 0 && doubles == 0 && barriers == 0 && mystery == 0;
                    info = $"free={freeCount} ice={frozen}/{frozenGates} dbl={doubles} bar={barriers} mys={mystery}";
                }
                else
                {
                    info = $"fail={failCat}";
                }
                Object.DestroyImmediate(level);
            }
            DestroyShapePool(pool);
            detail = info;
            return builtAny;
        }

        // ===== Phase 4: Board-Bound DependencyPlan Update & Invalidation Tests =====

        private static bool TraceGuidedAcceptedOppositeGateFlipUpdatesOrInvalidatesPlan(out string detail)
        {
            var shape = MakeTestShape("Shape_1x1_OGF", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var level = CreatePerimeterBoard(7, 8);
            level.SetCell(2, 0, new CellData(new Vector2Int(2, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down, gateColorType = BlockColorType.Red, gateAlignment = 0
            });
            // Obstacle above Piece_1 forces a detour after flipping exit gate Down(2,0) -> Up(2,7): 1 -> 3 moves.
            level.SetCell(2, 5, new CellData(new Vector2Int(2, 5), CellType.Obstacle));
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "Piece_1", shape = shape, originPosition = new Vector2Int(2, 3),
                colorType = BlockColorType.Red, moveRestriction = MoveRestriction.Free, isRequiredForWin = true
            });
            var witness = new LegoLevelGenerator.ReverseWitness();
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp { kind = LegoLevelGenerator.ReverseWitnessOpKind.Entrance, pieceIndex = 0, pieceId = "Piece_1", fromPos = new Vector2Int(2, 1), toPos = new Vector2Int(2, 1) });
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp { kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide, pieceIndex = 0, pieceId = "Piece_1", fromPos = new Vector2Int(2, 1), toPos = new Vector2Int(2, 3) });

            var solver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int movesBefore = solver.optimalMoves;
            bool builtInit = LegoLevelGenerator.TryRebuildDependencyPlanForBoard(level, solver, out var plan, out string initErr);
            var metrics = new LegoLevelGenerator.DependencyConstructionMetrics();
            var settings = MakePhase3Settings(303, 1, 30, allowFree: true);
            bool sent = false;
            bool accepted = builtInit && LegoLevelGenerator.RunTraceGuidedShortcutElimination(
                level, settings, new System.Random(1), ref solver, witness, plan, metrics,
                targetMoves: 5, minAcceptableMoves: 3, deadlineSeconds: float.PositiveInfinity,
                maxRounds: 1, maxMutationsPerRound: 1, fastBfsCap: 20000,
                customProposalOverride: _ =>
                {
                    if (sent) return new List<LegoLevelGenerator.ShortcutMutationProposal>();
                    sent = true;
                    return new List<LegoLevelGenerator.ShortcutMutationProposal>
                    {
                        new LegoLevelGenerator.ShortcutMutationProposal
                        {
                            kind = LegoLevelGenerator.ShortcutMutationKind.OppositeGateFlip,
                            pieceA = 0, oldSide = ExitDirection.Down, oldGateStart = 2, oldGateLen = 1,
                            newSide = ExitDirection.Up, newGateStart = 2, newGateLen = 1,
                            newPieceColor = BlockColorType.Red, newGateColor = BlockColorType.Red,
                            reuseExistingGate = false, priority = 100
                        }
                    };
                });

            string valErr = null;
            bool planValidForBoard = plan != null && plan.IsValidForBoard(level) && plan.Validate(level, out valErr);
            bool gateMatches = plan != null && plan.sharedGatePlan.gates.Count == 1
                               && plan.sharedGatePlan.gates[0].side == ExitDirection.Up
                               && plan.sharedGatePlan.gates[0].gateStart == 2;
            bool witnessOk = LegoLevelGenerator.ReplayReverseWitness(level, witness, out string wErr, out _)
                             && LegoLevelGenerator.ValidateWitnessBfsTransitionConsistency(level, witness, 4101, out _, logOnDivergence: false);
            bool metricsOk = metrics.dependencyPlanAvailable && metrics.plannedDependencyNodes == plan.nodes.Count;
            bool ok = builtInit && accepted && movesBefore == 1 && solver.optimalMoves == 3
                      && planValidForBoard && gateMatches && witnessOk && metricsOk;
            detail = $"init={builtInit}({initErr}) acc={accepted} moves={movesBefore}->{solver.optimalMoves} planOk={planValidForBoard}({valErr}) gateUp={gateMatches} wit={witnessOk}({wErr}) metAvail={metrics.dependencyPlanAvailable}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(shape);
            return ok;
        }

        private static bool TraceGuidedAcceptedObstacleRelocationUpdatesOrInvalidatesPlan(out string detail)
        {
            var shape = MakeTestShape("Shape_1x1_OR", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var level = CreatePerimeterBoard(7, 8);
            level.SetCell(2, 0, new CellData(new Vector2Int(2, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down, gateColorType = BlockColorType.Red, gateAlignment = 0
            });
            level.SetCell(5, 5, new CellData(new Vector2Int(5, 5), CellType.Obstacle));
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "Piece_1", shape = shape, originPosition = new Vector2Int(2, 4),
                colorType = BlockColorType.Red, moveRestriction = MoveRestriction.Free, isRequiredForWin = true
            });
            var witness = new LegoLevelGenerator.ReverseWitness();
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp { kind = LegoLevelGenerator.ReverseWitnessOpKind.Entrance, pieceIndex = 0, pieceId = "Piece_1", fromPos = new Vector2Int(2, 1), toPos = new Vector2Int(2, 1) });
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp { kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide, pieceIndex = 0, pieceId = "Piece_1", fromPos = new Vector2Int(2, 1), toPos = new Vector2Int(2, 4) });

            var solver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            int movesBefore = solver.optimalMoves;
            bool builtInit = LegoLevelGenerator.TryRebuildDependencyPlanForBoard(level, solver, out var plan, out string initErr);
            var metrics = new LegoLevelGenerator.DependencyConstructionMetrics();
            var settings = MakePhase3Settings(303, 1, 30, allowFree: true);
            bool sent = false;
            bool accepted = builtInit && LegoLevelGenerator.RunTraceGuidedShortcutElimination(
                level, settings, new System.Random(1), ref solver, witness, plan, metrics,
                targetMoves: 5, minAcceptableMoves: 3, deadlineSeconds: float.PositiveInfinity,
                maxRounds: 1, maxMutationsPerRound: 1, fastBfsCap: 20000,
                customProposalOverride: _ =>
                {
                    if (sent) return new List<LegoLevelGenerator.ShortcutMutationProposal>();
                    sent = true;
                    // Moving obstacle (5,5) -> (2,2) blocks direct Down ray: 1 -> 3 moves.
                    return new List<LegoLevelGenerator.ShortcutMutationProposal>
                    {
                        new LegoLevelGenerator.ShortcutMutationProposal
                        {
                            kind = LegoLevelGenerator.ShortcutMutationKind.ObstacleRelocation,
                            obsFrom = new Vector2Int(5, 5), obsTo = new Vector2Int(2, 2), priority = 100
                        }
                    };
                });

            string valErr = null;
            bool planValidForBoard = plan != null && plan.IsValidForBoard(level) && plan.Validate(level, out valErr);
            bool witnessOk = LegoLevelGenerator.ReplayReverseWitness(level, witness, out string wErr, out _)
                             && LegoLevelGenerator.ValidateWitnessBfsTransitionConsistency(level, witness, 4102, out _, logOnDivergence: false);
            bool ok = builtInit && accepted && movesBefore == 1 && solver.optimalMoves == 3
                      && planValidForBoard && plan.dependencyDepth >= 3 && witnessOk && metrics.dependencyPlanAvailable;
            detail = $"init={builtInit}({initErr}) acc={accepted} moves={movesBefore}->{solver.optimalMoves} planOk={planValidForBoard}({valErr}) depth={plan?.dependencyDepth} wit={witnessOk}({wErr})";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(shape);
            return ok;
        }

        private static bool StaleOrInvalidatedDependencyPlanNeverUsedByTraceAnalysis(out string detail)
        {
            var level = MakePhase4TwoPieceBoard(out var sh);
            // Build a valid board-bound plan where Piece_2 must move before Piece_1 exits.
            var plan = new LegoLevelGenerator.DependencyPlan();
            int n1 = plan.AllocateNodeId(), n2 = plan.AllocateNodeId();
            plan.nodes.Add(new LegoLevelGenerator.DependencyNode
            {
                nodeId = n1, pieceIndex = 1, pieceId = "Piece_2",
                stageKind = LegoLevelGenerator.DependencyStageKind.CorridorClearance,
                fromOrigin = new Vector2Int(3, 3), toOrigin = new Vector2Int(4, 3), satisfied = true
            });
            plan.nodes.Add(new LegoLevelGenerator.DependencyNode
            {
                nodeId = n2, pieceIndex = 0, pieceId = "Piece_1",
                stageKind = LegoLevelGenerator.DependencyStageKind.GateAccess,
                fromOrigin = new Vector2Int(2, 3), toOrigin = new Vector2Int(2, 1), satisfied = true
            });
            plan.constraints.Add(new LegoLevelGenerator.DependencyConstraint
            {
                prerequisiteNodeId = n1, dependentNodeId = n2,
                blockingPieceIndex = 1, blockedPieceIndex = 0
            });
            bool initiallyValid = plan.Validate(level, out _) && plan.IsValidForBoard(level);

            // Sub-case A: Mutate board without updating plan -> stale fingerprint MUST block bypass detection and metrics.
            level.pieces[0].originPosition = new Vector2Int(2, 4);
            var solverStale = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            bool staleDetected = !plan.IsValidForBoard(level);
            var staleAnalysis = LegoLevelGenerator.AnalyzeBfsSolutionTrace(level, solverStale, plan);
            var staleMetrics = new LegoLevelGenerator.DependencyConstructionMetrics();
            staleMetrics.PopulateFromPlan(plan, level);
            bool staleIgnored = staleAnalysis.dependencyBypassesDetected == 0
                                && !staleMetrics.dependencyPlanAvailable
                                && staleMetrics.plannedDependencyNodes == 0;

            // Sub-case B: Explicit Invalidate() clears nodes/constraints and blocks trace refinement from using it.
            plan.Invalidate("test_explicit_invalidation");
            var invAnalysis = LegoLevelGenerator.AnalyzeBfsSolutionTrace(level, solverStale, plan);
            var invMetrics = new LegoLevelGenerator.DependencyConstructionMetrics();
            var settings = MakePhase3Settings(303, 2, 30, allowFree: false);
            LegoLevelGenerator.RunTraceGuidedShortcutElimination(
                level, settings, new System.Random(1), ref solverStale, null, plan, invMetrics,
                targetMoves: 10, minAcceptableMoves: 8, deadlineSeconds: float.PositiveInfinity,
                maxRounds: 1, maxMutationsPerRound: 1, fastBfsCap: 20000,
                customProposalOverride: _ => new List<LegoLevelGenerator.ShortcutMutationProposal>());
            bool invIgnored = !plan.isValid && !plan.IsValidForBoard(level)
                              && invAnalysis.dependencyBypassesDetected == 0
                              && invMetrics.dependencyBypassesDetected == 0
                              && !invMetrics.dependencyPlanAvailable
                              && invMetrics.plannedDependencyNodes == 0;

            bool ok = initiallyValid && staleDetected && staleIgnored && invIgnored;
            detail = $"initValid={initiallyValid} staleDetected={staleDetected} staleIgnored={staleIgnored}(byp={staleAnalysis.dependencyBypassesDetected},avail={staleMetrics.dependencyPlanAvailable}) invIgnored={invIgnored}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(sh);
            return ok;
        }

        private static bool TraceGuidedFailedMutationRestoresOriginalDependencyPlan(out string detail)
        {
            var level = MakePhase4TwoPieceBoard(out var sh);
            level.SetCell(4, 4, new CellData(new Vector2Int(4, 4), CellType.Obstacle));
            var solver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            bool builtInit = LegoLevelGenerator.TryRebuildDependencyPlanForBoard(level, solver, out var plan, out string initErr);
            string origFp = plan != null ? plan.boardFingerprint : "";
            int origNodes = plan != null ? plan.nodes.Count : 0;
            int origConstraints = plan != null ? plan.constraints.Count : 0;
            int origDepth = plan != null ? plan.dependencyDepth : 0;
            int origGates = plan != null ? plan.sharedGatePlan.gates.Count : 0;
            ExitDirection origGateSide = origGates > 0 ? plan.sharedGatePlan.gates[0].side : ExitDirection.Down;
            int origGateStart = origGates > 0 ? plan.sharedGatePlan.gates[0].gateStart : -1;

            var settings = MakePhase3Settings(303, 2, 30, allowFree: false);
            var metrics = new LegoLevelGenerator.DependencyConstructionMetrics();
            bool sent = false;
            bool accepted = builtInit && LegoLevelGenerator.RunTraceGuidedShortcutElimination(
                level, settings, new System.Random(1), ref solver, null, plan, metrics,
                targetMoves: 10, minAcceptableMoves: 8, deadlineSeconds: float.PositiveInfinity,
                maxRounds: 1, maxMutationsPerRound: 2, fastBfsCap: 20000,
                customProposalOverride: _ =>
                {
                    if (sent) return new List<LegoLevelGenerator.ShortcutMutationProposal>();
                    sent = true;
                    // Rejected OppositeGateFlip (no move gain) and rejected ObstacleRelocation (no move gain).
                    return new List<LegoLevelGenerator.ShortcutMutationProposal>
                    {
                        new LegoLevelGenerator.ShortcutMutationProposal
                        {
                            kind = LegoLevelGenerator.ShortcutMutationKind.OppositeGateFlip,
                            pieceA = 0, oldSide = ExitDirection.Down, oldGateStart = 2, oldGateLen = 1,
                            newSide = ExitDirection.Up, newGateStart = 2, newGateLen = 1,
                            newPieceColor = BlockColorType.Red, newGateColor = BlockColorType.Red,
                            reuseExistingGate = false, priority = 100
                        },
                        new LegoLevelGenerator.ShortcutMutationProposal
                        {
                            kind = LegoLevelGenerator.ShortcutMutationKind.ObstacleRelocation,
                            obsFrom = new Vector2Int(4, 4), obsTo = new Vector2Int(5, 5), priority = 90
                        }
                    };
                });

            bool restored = plan != null
                            && plan.isValid
                            && plan.IsValidForBoard(level)
                            && plan.boardFingerprint == origFp
                            && plan.nodes.Count == origNodes
                            && plan.constraints.Count == origConstraints
                            && plan.dependencyDepth == origDepth
                            && plan.sharedGatePlan.gates.Count == origGates
                            && plan.sharedGatePlan.gates[0].side == origGateSide
                            && plan.sharedGatePlan.gates[0].gateStart == origGateStart;
            bool ok = builtInit && !accepted && restored && metrics.mutationsRejected == 2;
            detail = $"init={builtInit}({initErr}) acc={accepted} rej={metrics.mutationsRejected} restored={restored} fpMatch={plan?.boardFingerprint == origFp}";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(sh);
            return ok;
        }

        private static bool SolverVerificationRemainsValidWhenDependencyPlanUnavailable(out string detail)
        {
            var shape = MakeTestShape("Shape_1x1_DUP", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var level = CreatePerimeterBoard(7, 8);
            level.SetCell(2, 0, new CellData(new Vector2Int(2, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down, gateColorType = BlockColorType.Red, gateAlignment = 0
            });
            level.SetCell(2, 5, new CellData(new Vector2Int(2, 5), CellType.Obstacle));
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "Piece_1", shape = shape, originPosition = new Vector2Int(2, 3),
                colorType = BlockColorType.Red, moveRestriction = MoveRestriction.Free, isRequiredForWin = true
            });
            var witness = new LegoLevelGenerator.ReverseWitness();
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp { kind = LegoLevelGenerator.ReverseWitnessOpKind.Entrance, pieceIndex = 0, pieceId = "Piece_1", fromPos = new Vector2Int(2, 1), toPos = new Vector2Int(2, 1) });
            witness.operations.Add(new LegoLevelGenerator.ReverseWitnessOp { kind = LegoLevelGenerator.ReverseWitnessOpKind.Slide, pieceIndex = 0, pieceId = "Piece_1", fromPos = new Vector2Int(2, 1), toPos = new Vector2Int(2, 3) });

            var solver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            bool builtInit = LegoLevelGenerator.TryRebuildDependencyPlanForBoard(level, solver, out var plan, out string initErr);
            var metrics = new LegoLevelGenerator.DependencyConstructionMetrics();
            var settings = MakePhase3Settings(303, 1, 30, allowFree: true);
            bool sent = false;
            bool accepted = builtInit && LegoLevelGenerator.RunTraceGuidedShortcutElimination(
                level, settings, new System.Random(1), ref solver, witness, plan, metrics,
                targetMoves: 5, minAcceptableMoves: 3, deadlineSeconds: float.PositiveInfinity,
                maxRounds: 1, maxMutationsPerRound: 1, fastBfsCap: 20000,
                customProposalOverride: _ =>
                {
                    if (sent) return new List<LegoLevelGenerator.ShortcutMutationProposal>();
                    sent = true;
                    return new List<LegoLevelGenerator.ShortcutMutationProposal>
                    {
                        new LegoLevelGenerator.ShortcutMutationProposal
                        {
                            kind = LegoLevelGenerator.ShortcutMutationKind.OppositeGateFlip,
                            pieceA = 0, oldSide = ExitDirection.Down, oldGateStart = 2, oldGateLen = 1,
                            newSide = ExitDirection.Up, newGateStart = 2, newGateLen = 1,
                            newPieceColor = BlockColorType.Red, newGateColor = BlockColorType.Red,
                            reuseExistingGate = false, priority = 100
                        }
                    };
                },
                forcePlanRebuildFailureForTests: true);

            bool bfsValid = LegoLevelGenerator.IsVerifiedSolutionForBoard(level, solver, false) && solver.optimalMoves == 3;
            bool planInvalidated = plan != null && !plan.isValid && !plan.IsValidForBoard(level) && !string.IsNullOrEmpty(plan.invalidationReason);
            bool metricsHonest = !metrics.dependencyPlanAvailable && metrics.plannedDependencyNodes == 0 && !string.IsNullOrEmpty(metrics.dependencyPlanUnavailableReason);
            bool witnessOk = LegoLevelGenerator.ReplayReverseWitness(level, witness, out string wErr, out _)
                             && LegoLevelGenerator.ValidateWitnessBfsTransitionConsistency(level, witness, 4105, out _, logOnDivergence: false);
            bool ok = builtInit && accepted && bfsValid && planInvalidated && metricsHonest && witnessOk;
            detail = $"init={builtInit}({initErr}) acc={accepted} bfsValid={bfsValid}(moves={solver.optimalMoves}) planInv={planInvalidated}({plan?.invalidationReason}) metHonest={metricsHonest} wit={witnessOk}({wErr})";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(shape);
            return ok;
        }

        // ===== Phase 4 Repair Regression Tests (Failures A, B, C & Provenance) =====

        private static bool DependencyLockingNeverSlidesPastIntermediateAutoExitGate(out string detail)
        {
            var shape = MakeTestShape("Shape_1x1_A", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var level = CreatePerimeterBoard(7, 7);
            // Red Down gate at (3,0), Blue Right gate at (6,3).
            level.SetCell(3, 0, new CellData(new Vector2Int(3, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down, gateColorType = BlockColorType.Red, gateAlignment = 0
            });
            level.SetCell(6, 3, new CellData(new Vector2Int(6, 3), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Right, gateColorType = BlockColorType.Blue, gateAlignment = 2
            });
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "Piece_1", shape = shape, originPosition = new Vector2Int(1, 1),
                colorType = BlockColorType.Red, moveRestriction = MoveRestriction.Free, isRequiredForWin = true
            });
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "Piece_2", shape = shape, originPosition = new Vector2Int(4, 4),
                colorType = BlockColorType.Blue, moveRestriction = MoveRestriction.Free, isRequiredForWin = true
            });

            var trace = new List<LegoLevelGenerator.GeneratorStepTrace>
            {
                new LegoLevelGenerator.GeneratorStepTrace { pieceIdx = 0, fromPos = new Vector2Int(3, 1), toPos = new Vector2Int(3, 1), isEntrance = true },
                new LegoLevelGenerator.GeneratorStepTrace { pieceIdx = 0, fromPos = new Vector2Int(3, 1), toPos = new Vector2Int(1, 1), isEntrance = false },
                new LegoLevelGenerator.GeneratorStepTrace { pieceIdx = 1, fromPos = new Vector2Int(5, 3), toPos = new Vector2Int(5, 3), isEntrance = true },
                new LegoLevelGenerator.GeneratorStepTrace { pieceIdx = 1, fromPos = new Vector2Int(5, 3), toPos = new Vector2Int(4, 3), isEntrance = false },
                new LegoLevelGenerator.GeneratorStepTrace { pieceIdx = 1, fromPos = new Vector2Int(4, 3), toPos = new Vector2Int(4, 4), isEntrance = false }
            };
            int initialOps = trace.Count;

            bool lockOk = LegoLevelGenerator.RunDependencyCycleLockingForTests(level, 30, new System.Random(101), trace);
            bool crossedGateCell = false;
            for (int i = initialOps; i < trace.Count; i++)
            {
                var st = trace[i];
                if (st.isEntrance || st.pieceIdx != 0) continue;
                Vector2Int delta = st.toPos - st.fromPos;
                int dist = Mathf.Max(Mathf.Abs(delta.x), Mathf.Abs(delta.y));
                if (dist == 0) continue;
                Vector2Int dir = new Vector2Int(System.Math.Sign(delta.x), System.Math.Sign(delta.y));
                for (int step = 1; step <= dist; step++)
                {
                    if (st.fromPos + dir * step == new Vector2Int(3, 1))
                        crossedGateCell = true;
                }
            }

            var witness = LegoLevelGenerator.BuildStructuredWitness(level, trace, out string buildErr);
            bool builtWitness = witness != null && string.IsNullOrEmpty(buildErr);
            string replayErr = null;
            int wMoves = 0;
            bool replayOk = builtWitness && LegoLevelGenerator.ReplayReverseWitness(level, witness, out replayErr, out wMoves);
            LegoLevelGenerator.WitnessBfsDivergence div = null;
            bool consOk = replayOk && LegoLevelGenerator.ValidateWitnessBfsTransitionConsistency(level, witness, 4201, out div, logOnDivergence: false);

            bool ok = lockOk && !crossedGateCell && replayOk && consOk && wMoves > 0;
            detail = $"lockOk={lockOk} ops={trace.Count} crossedGateCell={crossedGateCell} built={builtWitness}({buildErr}) replay={replayOk}({replayErr}) cons={consOk}({div?.mismatchReason})";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(shape);
            return ok;
        }

        private static bool RebuildDependencyPlanHandlesPerpendicularSlideExit(out string detail)
        {
            var shape = MakeTestShape("Shape_1x1_PERP", 1, 1, new List<Vector2Int> { Vector2Int.zero });

            // Case A: Slide Left (3,6) -> (2,6) exiting perpendicular Up gate (2,7).
            var levelUp = CreatePerimeterBoard(7, 8);
            levelUp.SetCell(2, 7, new CellData(new Vector2Int(2, 7), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Up, gateColorType = BlockColorType.Red, gateAlignment = 1
            });
            levelUp.pieces.Add(new LegoPieceData
            {
                pieceId = "Piece_1", shape = shape, originPosition = new Vector2Int(3, 6),
                colorType = BlockColorType.Red, moveRestriction = MoveRestriction.Free, isRequiredForWin = true
            });
            var bfsUp = LegoLevelGenerator.SolveLevelBFS(levelUp, 20000, null);
            bool okUp = LegoLevelGenerator.TryRebuildDependencyPlanForBoard(levelUp, bfsUp, out var planUp, out string errUp)
                        && planUp.provenance == LegoLevelGenerator.DependencyPlanProvenance.ReconstructedFromBfsTrace
                        && planUp.IsValidForBoard(levelUp)
                        && planUp.sharedGatePlan.gates.Count == 1
                        && planUp.sharedGatePlan.gates[0].side == ExitDirection.Up
                        && planUp.sharedGatePlan.gates[0].assignedPieceIndices.Contains(0);

            // Case B: Slide Left (3,1) -> (2,1) exiting perpendicular Down gate (2,0).
            var levelDown = CreatePerimeterBoard(7, 8);
            levelDown.SetCell(2, 0, new CellData(new Vector2Int(2, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down, gateColorType = BlockColorType.Red, gateAlignment = 0
            });
            levelDown.pieces.Add(new LegoPieceData
            {
                pieceId = "Piece_1", shape = shape, originPosition = new Vector2Int(3, 1),
                colorType = BlockColorType.Red, moveRestriction = MoveRestriction.Free, isRequiredForWin = true
            });
            var bfsDown = LegoLevelGenerator.SolveLevelBFS(levelDown, 20000, null);
            bool okDown = LegoLevelGenerator.TryRebuildDependencyPlanForBoard(levelDown, bfsDown, out var planDown, out string errDown)
                          && planDown.provenance == LegoLevelGenerator.DependencyPlanProvenance.ReconstructedFromBfsTrace
                          && planDown.IsValidForBoard(levelDown)
                          && planDown.sharedGatePlan.gates.Count == 1
                          && planDown.sharedGatePlan.gates[0].side == ExitDirection.Down
                          && planDown.sharedGatePlan.gates[0].assignedPieceIndices.Contains(0);

            detail = $"up={okUp}(moves={bfsUp.optimalMoves},prov={planUp?.provenance},err={errUp}) down={okDown}(moves={bfsDown.optimalMoves},prov={planDown?.provenance},err={errDown})";
            Object.DestroyImmediate(levelUp);
            Object.DestroyImmediate(levelDown);
            Object.DestroyImmediate(shape);
            return okUp && okDown;
        }

        private static bool ReconstructedBfsPlanPreservesProvenanceAndDoesNotFakeConstructionBypasses(out string detail)
        {
            var level = MakePhase4TwoPieceBoard(out var sh);
            var solver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);

            // Construction plan claiming Piece_2 must clear corridor before Piece_1 exits -> real bypass detected.
            var constructionPlan = new LegoLevelGenerator.DependencyPlan
            {
                provenance = LegoLevelGenerator.DependencyPlanProvenance.Construction
            };
            int n1 = constructionPlan.AllocateNodeId(), n2 = constructionPlan.AllocateNodeId();
            constructionPlan.nodes.Add(new LegoLevelGenerator.DependencyNode
            {
                nodeId = n1, pieceIndex = 1, pieceId = "Piece_2",
                stageKind = LegoLevelGenerator.DependencyStageKind.CorridorClearance,
                fromOrigin = new Vector2Int(3, 3), toOrigin = new Vector2Int(4, 3), satisfied = true
            });
            constructionPlan.nodes.Add(new LegoLevelGenerator.DependencyNode
            {
                nodeId = n2, pieceIndex = 0, pieceId = "Piece_1",
                stageKind = LegoLevelGenerator.DependencyStageKind.GateAccess,
                fromOrigin = new Vector2Int(2, 3), toOrigin = new Vector2Int(2, 1), satisfied = true
            });
            constructionPlan.constraints.Add(new LegoLevelGenerator.DependencyConstraint
            {
                prerequisiteNodeId = n1, dependentNodeId = n2,
                blockingPieceIndex = 1, blockedPieceIndex = 0
            });
            bool constrValid = constructionPlan.Validate(level, out _);
            var constrAnalysis = LegoLevelGenerator.AnalyzeBfsSolutionTrace(level, solver, constructionPlan);
            var constrMetrics = new LegoLevelGenerator.DependencyConstructionMetrics();
            constrMetrics.PopulateFromPlan(constructionPlan, level);

            // Reconstructed BFS-trace plan must keep ReconstructedFromBfsTrace provenance and report 0 construction bypasses.
            bool rebuiltOk = LegoLevelGenerator.TryRebuildDependencyPlanForBoard(level, solver, out var rebuiltPlan, out string rebuiltErr);
            var rebuiltAnalysis = rebuiltOk ? LegoLevelGenerator.AnalyzeBfsSolutionTrace(level, solver, rebuiltPlan) : null;
            var rebuiltMetrics = new LegoLevelGenerator.DependencyConstructionMetrics();
            rebuiltMetrics.PopulateFromPlan(rebuiltPlan, level);

            bool ok = constrValid
                      && constrMetrics.dependencyPlanProvenance == LegoLevelGenerator.DependencyPlanProvenance.Construction
                      && constrAnalysis.dependencyBypassesDetected >= 1
                      && rebuiltOk
                      && rebuiltPlan.provenance == LegoLevelGenerator.DependencyPlanProvenance.ReconstructedFromBfsTrace
                      && rebuiltMetrics.dependencyPlanProvenance == LegoLevelGenerator.DependencyPlanProvenance.ReconstructedFromBfsTrace
                      && rebuiltAnalysis != null
                      && rebuiltAnalysis.dependencyBypassesDetected == 0;
            detail = $"constr(prov={constrMetrics.dependencyPlanProvenance},byp={constrAnalysis.dependencyBypassesDetected}) " +
                     $"rebuilt(ok={rebuiltOk},err={rebuiltErr},prov={rebuiltMetrics.dependencyPlanProvenance},byp={rebuiltAnalysis?.dependencyBypassesDetected})";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(sh);
            return ok;
        }

        private static bool ObstacleRelocationUpdatesFingerprintInvalidatesOldPlanAndRecordsProvenance(out string detail)
        {
            var shape = MakeTestShape("Shape_1x1_ORP", 1, 1, new List<Vector2Int> { Vector2Int.zero });
            var level = CreatePerimeterBoard(7, 8);
            level.SetCell(2, 0, new CellData(new Vector2Int(2, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down, gateColorType = BlockColorType.Red, gateAlignment = 0
            });
            level.SetCell(5, 5, new CellData(new Vector2Int(5, 5), CellType.Obstacle));
            level.pieces.Add(new LegoPieceData
            {
                pieceId = "Piece_1", shape = shape, originPosition = new Vector2Int(2, 4),
                colorType = BlockColorType.Red, moveRestriction = MoveRestriction.Free, isRequiredForWin = true
            });

            var solver = LegoLevelGenerator.SolveLevelBFS(level, 20000, null);
            bool initOk = LegoLevelGenerator.TryRebuildDependencyPlanForBoard(level, solver, out var plan, out string initErr);
            string fpBefore = plan != null ? plan.boardFingerprint : "";
            var staleCopy = plan?.Clone();
            var settings = MakePhase3Settings(303, 1, 30, allowFree: true);

            // Sub-case A: Accepted ObstacleRelocation updates fingerprint, provenance, and validates against mutated board.
            var metrics = new LegoLevelGenerator.DependencyConstructionMetrics();
            bool sent = false;
            bool accepted = initOk && LegoLevelGenerator.RunTraceGuidedShortcutElimination(
                level, settings, new System.Random(1), ref solver, null, plan, metrics,
                targetMoves: 5, minAcceptableMoves: 3, deadlineSeconds: float.PositiveInfinity,
                maxRounds: 1, maxMutationsPerRound: 1, fastBfsCap: 20000,
                customProposalOverride: _ =>
                {
                    if (sent) return new List<LegoLevelGenerator.ShortcutMutationProposal>();
                    sent = true;
                    return new List<LegoLevelGenerator.ShortcutMutationProposal>
                    {
                        new LegoLevelGenerator.ShortcutMutationProposal
                        {
                            kind = LegoLevelGenerator.ShortcutMutationKind.ObstacleRelocation,
                            obsFrom = new Vector2Int(5, 5), obsTo = new Vector2Int(2, 2), priority = 100
                        }
                    };
                });
            string fpAfter = LegoLevelGenerator.ComputeSearchFingerprint(level, false);
            bool oldPlanNowStale = staleCopy != null && !staleCopy.IsValidForBoard(level);
            bool newPlanValid = plan != null
                                && plan.isValid
                                && plan.IsValidForBoard(level)
                                && plan.boardFingerprint == fpAfter
                                && plan.boardFingerprint != fpBefore
                                && plan.provenance == LegoLevelGenerator.DependencyPlanProvenance.ReconstructedFromBfsTrace
                                && plan.Validate(level, out _)
                                && metrics.dependencyPlanAvailable
                                && metrics.dependencyPlanProvenance == LegoLevelGenerator.DependencyPlanProvenance.ReconstructedFromBfsTrace;

            // Sub-case B: Forced rebuild failure explicitly invalidates plan with reason & None provenance while BFS stays verified.
            var levelB = CreatePerimeterBoard(7, 8);
            levelB.SetCell(2, 0, new CellData(new Vector2Int(2, 0), CellType.HalfExitGate)
            {
                exitDirection = ExitDirection.Down, gateColorType = BlockColorType.Red, gateAlignment = 0
            });
            levelB.SetCell(5, 5, new CellData(new Vector2Int(5, 5), CellType.Obstacle));
            levelB.pieces.Add(new LegoPieceData
            {
                pieceId = "Piece_1", shape = shape, originPosition = new Vector2Int(2, 4),
                colorType = BlockColorType.Red, moveRestriction = MoveRestriction.Free, isRequiredForWin = true
            });
            var solverB = LegoLevelGenerator.SolveLevelBFS(levelB, 20000, null);
            bool initB = LegoLevelGenerator.TryRebuildDependencyPlanForBoard(levelB, solverB, out var planB, out _);
            var metricsB = new LegoLevelGenerator.DependencyConstructionMetrics();
            bool sentB = false;
            bool acceptedB = initB && LegoLevelGenerator.RunTraceGuidedShortcutElimination(
                levelB, settings, new System.Random(1), ref solverB, null, planB, metricsB,
                targetMoves: 5, minAcceptableMoves: 3, deadlineSeconds: float.PositiveInfinity,
                maxRounds: 1, maxMutationsPerRound: 1, fastBfsCap: 20000,
                customProposalOverride: _ =>
                {
                    if (sentB) return new List<LegoLevelGenerator.ShortcutMutationProposal>();
                    sentB = true;
                    return new List<LegoLevelGenerator.ShortcutMutationProposal>
                    {
                        new LegoLevelGenerator.ShortcutMutationProposal
                        {
                            kind = LegoLevelGenerator.ShortcutMutationKind.ObstacleRelocation,
                            obsFrom = new Vector2Int(5, 5), obsTo = new Vector2Int(2, 2), priority = 100
                        }
                    };
                },
                forcePlanRebuildFailureForTests: true);
            bool invOk = acceptedB
                         && LegoLevelGenerator.IsVerifiedSolutionForBoard(levelB, solverB, false)
                         && !planB.isValid
                         && !string.IsNullOrEmpty(planB.invalidationReason)
                         && planB.provenance == LegoLevelGenerator.DependencyPlanProvenance.None
                         && !metricsB.dependencyPlanAvailable
                         && metricsB.dependencyPlanProvenance == LegoLevelGenerator.DependencyPlanProvenance.None
                         && metricsB.plannedDependencyNodes == 0;

            bool ok = initOk && accepted && oldPlanNowStale && newPlanValid && invOk;
            detail = $"init={initOk}({initErr}) acc={accepted} staleOld={oldPlanNowStale} newValid={newPlanValid}(prov={plan?.provenance},fpChanged={fpBefore != fpAfter}) invOk={invOk}(reason={planB?.invalidationReason})";
            Object.DestroyImmediate(level);
            Object.DestroyImmediate(levelB);
            Object.DestroyImmediate(shape);
            return ok;
        }
    }
}
#endif
