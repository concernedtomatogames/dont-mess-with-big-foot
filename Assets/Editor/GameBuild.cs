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
            Build(BuildOptions.None);
            File.WriteAllText(PlaytestFolder + "/build-time.txt", DateTime.UtcNow.ToString("o"));
        }

        /// <summary>
        /// Only compiles the code into the build that is already there. Tools/build.ps1 does this first, in a launch of its
        /// own, so the compilers and the shaders don't need memory at the same time.
        /// </summary>
        public static void PlaytestCode() => Build(BuildOptions.BuildScriptsOnly);

        static void Build(BuildOptions options)
        {
            // Each import worker is another copy of Unity, of almost 1 GB, and a build only has a scene or two for them.
            AssetDatabase.DesiredWorkerCount = 1;
            AssetDatabase.ForceToDesiredWorkerCount();

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = PlaytestFolder + "/DontMess.exe",
                target = BuildTarget.StandaloneWindows64,
                extraScriptingDefines = new[] { "PLAYTEST" },
                options = options,
            });

            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException("Build failed: " + report.SummarizeErrors());
            }

            Debug.Log("Built in " + report.summary.totalTime);
        }
    }
}
