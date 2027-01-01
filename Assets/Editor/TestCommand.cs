using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>
    /// Runs edit mode and play mode tests in a single Unity launch.
    /// Unity's own "-runTests" needs one launch for each mode, and launching takes longer than the tests.
    /// Used by Tools/run-tests.ps1, which checks that every mode left its results.
    /// </summary>
    public static class TestCommand
    {
        // Play mode reloads the scripts, which clears every static field. Session state survives it.
        const string PendingKey = "DontMess.TestCommand.Pending";
        const string FailedKey = "DontMess.TestCommand.Failed";
        const string None = "";
        const string Finish = "Finish";

        public static void Run()
        {
            if (LaunchOptions.Current.Has("rebuildAssets"))
            {
                BigFootClips.Rebuild();
                YogurtAssets.Rebuild();
                BigFootCharacter.Rebuild();
                CameraAssets.Rebuild();
                DistractionAssets.Rebuild();
                PhotographerPrefab.Rebuild();
                ProofAssets.Rebuild();
                GameScene.Rebuild();
            }
            else if (LaunchOptions.Current.Has("rebuildInterface"))
            {
                CameraAssets.Rebuild();
                DistractionAssets.Rebuild();
                PhotographerPrefab.Rebuild();
                GameScene.RebuildInterface();
                RoutinePlaces.RebuildEverything();
            }

            else if (LaunchOptions.Current.Has("rebuildPeople"))
            {
                PhotographerPrefab.Rebuild();
                GameScene.RebuildMenu();
            }

            string modes = LaunchOptions.Current.Get("tests", "EditMode,PlayMode");
            SessionState.SetString(PendingKey, modes + "," + Finish);
            SessionState.SetBool(FailedKey, false);
            Continue();
        }

        // Called by Run() the first time, and by Unity after each script reload during the run.
        [InitializeOnLoadMethod]
        static void Continue()
        {
            if (SessionState.GetString(PendingKey, None) != None)
            {
                TestRunnerApi.RegisterTestCallback(new Results());
                EditorApplication.update += StartNextWhenIdle;
            }
        }

        static void StartNextWhenIdle()
        {
            string pending = SessionState.GetString(PendingKey, None);
            if (pending == None || IsRunActive() || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            {
                return;
            }

            string[] parts = pending.Split(',', 2);
            SessionState.SetString(PendingKey, parts.Length > 1 ? parts[1] : None);
            if (parts[0] == Finish)
            {
                End();
                return;
            }

            string filter = LaunchOptions.Current.Get("filter");
            ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter
            {
                testMode = Enum.Parse<TestMode>(parts[0]),
                groupNames = filter.Length > 0 ? new[] { filter } : null,
            }));
        }

        // The end of the tests is not the end of the run: Unity still has to clean up, and only this knows about it.
        static bool IsRunActive()
        {
            MethodInfo check = typeof(TestRunnerApi).GetMethod("IsRunActive", BindingFlags.Static | BindingFlags.NonPublic);
            if (check == null)
            {
                Debug.LogError("TestRunnerApi.IsRunActive is gone. TestCommand needs another way to wait for a test run.");
                EditorApplication.Exit(1);
                return true;
            }

            return (bool)check.Invoke(null, null);
        }

        static void End()
        {
            EditorApplication.Exit(SessionState.GetBool(FailedKey, false) ? 1 : 0);
        }

        sealed class Results : IErrorCallbacks
        {
            public void RunStarted(ITestAdaptor tests)
            {
            }

            public void TestStarted(ITestAdaptor test)
            {
            }

            public void TestFinished(ITestResultAdaptor result)
            {
            }

            public void RunFinished(ITestResultAdaptor result)
            {
                string folder = LaunchOptions.Current.Get("results");
                Directory.CreateDirectory(folder);
                TestRunnerApi.SaveResultToFile(result, Path.Combine(folder, result.Test.TestMode + ".xml"));
                if (result.FailCount > 0)
                {
                    SessionState.SetBool(FailedKey, true);
                }
            }

            public void OnError(string message)
            {
                Debug.LogError("The test run failed: " + message);
                EditorApplication.Exit(1);
            }
        }
    }
}
