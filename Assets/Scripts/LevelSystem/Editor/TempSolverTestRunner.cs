#if UNITY_EDITOR
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LegoPuzzle.Editor
{
    [InitializeOnLoad]
    public static class TempSolverTestRunner
    {
        private const string ResultPath = "Temp/solver-test-results.txt";
        private const string SessionKey = "LegoPuzzle.TempSolverTestRunner.Ran.v45";

        static TempSolverTestRunner()
        {
            EditorApplication.delayCall += TryRun;
        }

        private static void TryRun()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += TryRun;
                return;
            }

            if (SessionState.GetBool(SessionKey, false))
                return;
            SessionState.SetBool(SessionKey, true);

            var log = new StringBuilder();
            Application.LogCallback callback = (condition, stackTrace, type) =>
            {
                if (condition.StartsWith("PASS ") || condition.StartsWith("FAIL ")
                    || condition.Contains("LegoGeneratorRepairTests")
                    || condition.Contains("error CS"))
                    log.AppendLine(condition);
            };
            Application.logMessageReceived += callback;
            int failed;
            try
            {
                failed = LegoGeneratorRepairTests.RunAll();
            }
            catch (System.Exception ex)
            {
                failed = -1;
                log.AppendLine("EXCEPTION " + ex);
            }
            finally
            {
                Application.logMessageReceived -= callback;
            }

            log.AppendLine("failed=" + failed);
            log.AppendLine(failed == 0 ? "ALL_PASS" : "HAS_FAILURES");
            Directory.CreateDirectory("Temp");
            File.WriteAllText(ResultPath, log.ToString());
            Debug.Log("TempSolverTestRunner wrote " + ResultPath + " failed=" + failed);
        }
    }
}
#endif
