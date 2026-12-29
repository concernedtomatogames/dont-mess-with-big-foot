using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DontMess.Editor
{
    /// <summary>Builds the game from the command line. Throws if it fails, so Unity exits with an error code.</summary>
    public static class GameBuild
    {
        const string PlaytestFolder = "Builds/Playtest";

        /// <summary>
        /// The build that Tools/playtest.ps1 runs. It is not a Unity development build, because those are slower and
        /// would spoil the frame times. PLAYTEST adds the bots; a release build doesn't have them.
        /// </summary>
        [MenuItem("Tools/Big Foot/Build For Playtests")]
        public static void Playtest()
        {
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = PlaytestFolder + "/DontMess.exe",
                target = BuildTarget.StandaloneWindows64,
                extraScriptingDefines = new[] { "PLAYTEST" },
            });

            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException("Build failed: " + report.SummarizeErrors());
            }

            File.WriteAllText(PlaytestFolder + "/build-time.txt", DateTime.UtcNow.ToString("o"));
            Debug.Log("Built in " + report.summary.totalTime);
        }
    }
}
