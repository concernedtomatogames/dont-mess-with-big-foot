using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Profiling;

namespace DontMess.Playtest
{
    /// <summary>
    /// What a slow frame spent its time on. The markers of Unity's profiler are only in the build that Tools/build.ps1 -Kind Profiled
    /// makes. The others only know about the garbage.
    /// </summary>
    public sealed class FrameCauses : IDisposable
    {
        const double LeastMilliseconds = 3.0;

        // Some contain others, so they don't add up.
        static readonly (string Name, ProfilerCategory Category)[] Markers =
        {
            ("GC.Collect", ProfilerCategory.Memory),
            ("GarbageCollector.CollectIncremental", ProfilerCategory.Memory),
            ("Shader.CreateGPUProgram", ProfilerCategory.Render),
            ("CreateGpuProgram", ProfilerCategory.Render),
            ("Gfx.WaitForPresentOnGfxThread", ProfilerCategory.Render),
            ("Gfx.WaitForGfxCommandsFromMainThread", ProfilerCategory.Render),
            ("Gfx.PresentFrame", ProfilerCategory.Render),
            ("Gfx.UploadTexture", ProfilerCategory.Render),
            ("Camera.Render", ProfilerCategory.Render),
            ("PostLateUpdate.FinishFrameRendering", ProfilerCategory.Internal),
            ("PostLateUpdate.PlayerUpdateCanvases", ProfilerCategory.Internal),
            ("Canvas.SendWillRenderCanvases()", ProfilerCategory.Render),
            ("Font.CacheFontForText", ProfilerCategory.Render),
            ("Loading.UpdatePreloading", ProfilerCategory.Loading),
            ("Physics.Simulate", ProfilerCategory.Physics),
            ("BehaviourUpdate", ProfilerCategory.Scripts),
            ("LateBehaviourUpdate", ProfilerCategory.Scripts),
            ("FixedBehaviourUpdate", ProfilerCategory.Scripts),
            ("CoroutinesDelayedCalls", ProfilerCategory.Scripts),
            ("Instantiate", ProfilerCategory.Scripts),
        };

        readonly List<(string Name, ProfilerRecorder Recorder)> recorders = new();
        int collections;

        public FrameCauses()
        {
            foreach ((string name, ProfilerCategory category) in Markers)
            {
                recorders.Add((name, ProfilerRecorder.StartNew(category, name)));
            }
        }

        /// <summary>Call it in every frame. True if the garbage was collected since the last time.</summary>
        public bool CollectedGarbage()
        {
            int before = collections;
            collections = GC.CollectionCount(0);
            return collections != before;
        }

        /// <summary>The last whole frame, with its longest parts first.</summary>
        public string Describe()
        {
            string parts = string.Join(", ", recorders
                .Where(one => one.Recorder.Valid && one.Recorder.LastValue / 1e6 >= LeastMilliseconds)
                .OrderByDescending(one => one.Recorder.LastValue)
                .Select(one => $"{one.Name} {one.Recorder.LastValue / 1e6:0}"));
            return parts.Length > 0 ? parts : "nothing known";
        }

        public void Dispose()
        {
            foreach ((string _, ProfilerRecorder recorder) in recorders)
            {
                recorder.Dispose();
            }
        }
    }
}
