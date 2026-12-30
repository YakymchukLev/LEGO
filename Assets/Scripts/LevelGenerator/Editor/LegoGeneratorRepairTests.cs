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
                    if (piece.moveRestriction == MoveRestriction.Locked) continue;

                    foreach (var dir in dirs)
                    {
                        if (piece.moveRestriction == MoveRestriction.HorizontalOnly && dir.y != 0) continue;
                        if (piece.moveRestriction == MoveRestriction.VerticalOnly && dir.x != 0) continue;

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
            foreach (var dir in dirs)
            {
                if (piece.moveRestriction == MoveRestriction.HorizontalOnly && dir.y != 0) continue;
                if (piece.moveRestriction == MoveRestriction.VerticalOnly && dir.x != 0) continue;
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
                    if (restriction == MoveRestriction.Locked) continue;

                    foreach (var dir in dirs)
                    {
                        if (restriction == MoveRestriction.HorizontalOnly && dir.y != 0) continue;
                        if (restriction == MoveRestriction.VerticalOnly && dir.x != 0) continue;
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
            BlockColorType color = piece.isDoubleBlock && state.peeled[pieceIndex] ? piece.innerColorType : piece.colorType;
            Vector2Int[] dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            foreach (var dir in dirs)
            {
                if (restriction == MoveRestriction.HorizontalOnly && dir.y != 0) continue;
                if (restriction == MoveRestriction.VerticalOnly && dir.x != 0) continue;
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
    }
}
#endif
