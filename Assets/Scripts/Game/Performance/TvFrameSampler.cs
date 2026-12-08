using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Profiling;

namespace Game.Performance
{
    // No per-frame strings, allocations, scene searches or file writes.
    public sealed class TvFrameSampler : MonoBehaviour
    {
        readonly float[] samples = new float[4096];
        readonly FrameTiming[] timing = new FrameTiming[1];
        FlowManager flow;
        GameState state;
        bool paused;
        bool suspended;
        int count;
        int slow50;
        int slow100;
        int gcStart;
        int cpuCount;
        int gpuCount;
        double cpuTotal;
        double gpuTotal;
        double seconds;
        bool skipFrame = true;

        void Start()
        {
            flow = FindObjectOfType<FlowManager>();
            ResetWindow();
        }

        void Update()
        {
            if (suspended) return;
            var nextState = flow != null ? flow.PerformanceState : GameState.None;
            bool nextPaused = flow != null && flow.PerformancePaused;
            if (nextState != state || nextPaused != paused)
            {
                Report("stage-change");
                state = nextState;
                paused = nextPaused;
                ResetWindow();
                Debug.Log("[POLYRACE_PERF] stage=" + state + " paused=" + paused);
                skipFrame = true;
            }
            if (skipFrame) { skipFrame = false; return; }
            float delta = Time.unscaledDeltaTime;
            if (delta <= 0 || float.IsNaN(delta) || float.IsInfinity(delta)) return;
            samples[count++] = delta * 1000;
            seconds += delta;
            if (delta > .05f) slow50++;
            if (delta > .1f) slow100++;
            uint available = FrameTimingManager.GetLatestTimings(1, timing);
            // Unity 2019 exposes no frame timestamp. Count valid reads, not unique GPU frames.
            if (available > 0)
            {
                if (timing[0].cpuFrameTime > 0) { cpuTotal += timing[0].cpuFrameTime; cpuCount++; }
                if (timing[0].gpuFrameTime > 0) { gpuTotal += timing[0].gpuFrameTime; gpuCount++; }
            }
            FrameTimingManager.CaptureFrameTimings();
            if (seconds >= 10 || count == samples.Length)
            {
                Report("window");
                ResetWindow();
            }
        }

        void ResetWindow()
        {
            count = slow50 = slow100 = cpuCount = gpuCount = 0;
            seconds = cpuTotal = gpuTotal = 0;
            gcStart = GC.CollectionCount(0);
        }

        void Report(string reason)
        {
            if (count == 0) return;
            Array.Sort(samples, 0, count);
            float p95 = samples[Mathf.Clamp(Mathf.CeilToInt(count * .95f) - 1, 0, count - 1)];
            float p99 = samples[Mathf.Clamp(Mathf.CeilToInt(count * .99f) - 1, 0, count - 1)];
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "[POLYRACE_PERF] sample build={0} mode={1} stage={2} paused={3} reason={4} frames={5} seconds={6:F3} fps={7:F2} avgMs={8:F2} p95Ms={9:F2} p99Ms={10:F2} maxMs={11:F2} over50={12} over100={13} gc0={14} monoMB={15:F1} cpuMs={16} cpuReadings={17} gpuMs={18} gpuReadings={19} screen={20}x{21} quality={22}",
                TvPerformance.BuildId, TvPerformance.Mode, state, paused, reason, count, seconds,
                count / seconds, seconds * 1000 / count, p95, p99, samples[count - 1], slow50, slow100,
                GC.CollectionCount(0) - gcStart, Profiler.GetMonoUsedSizeLong() / 1048576d,
                cpuCount > 0 ? (cpuTotal / cpuCount).ToString("F2", CultureInfo.InvariantCulture) : "unavailable", cpuCount,
                gpuCount > 0 ? (gpuTotal / gpuCount).ToString("F2", CultureInfo.InvariantCulture) : "unavailable", gpuCount,
                Screen.width, Screen.height, QualitySettings.GetQualityLevel()));
        }

        void OnApplicationPause(bool value)
        {
            if (value) Report("app-pause");
            suspended = value;
            ResetWindow();
            skipFrame = true;
        }

        void OnApplicationQuit() { Report("quit"); }
    }
}
