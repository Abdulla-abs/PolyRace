using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.SceneManagement;

namespace Game.Performance
{
    public enum TvPerformanceMode { Baseline, Effects, Optimized }

    // Runtime-only policy. Source profiles, quality options and UI cameras stay intact.
    public sealed class TvPerformance : MonoBehaviour
    {
        public const string BuildId = "polyrace-perf-p0p1-20261208-v1";
        public const string ModeFile = "polyrace-performance-mode.txt";
        public static TvPerformanceMode Mode { get; private set; }
        static TvPerformance instance;
        PostProcessProfile overrides;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (instance != null) return;
            var root = new GameObject("PolyRacePerformance");
            DontDestroyOnLoad(root);
            instance = root.AddComponent<TvPerformance>();
            Mode = SelectMode(SystemInfo.graphicsDeviceName, ReadMode());
            Debug.Log("[POLYRACE_PERF] boot build=" + BuildId + " mode=" + Mode
                + " gpu=" + SystemInfo.graphicsDeviceName + " api=" + SystemInfo.graphicsDeviceVersion
                + " screen=" + Screen.width + "x" + Screen.height + " quality=" + QualitySettings.GetQualityLevel()
                + " targetFps=" + Application.targetFrameRate + " vsync=" + QualitySettings.vSyncCount
                + " modeFile=" + Path.Combine(Application.persistentDataPath, ModeFile));
            if (Mode != TvPerformanceMode.Baseline) instance.CreateOverrides();
            root.AddComponent<TvFrameSampler>();
            SceneManager.sceneLoaded += instance.OnSceneLoaded;
#endif
        }

        static string ReadMode()
        {
            try
            {
                var path = Path.Combine(Application.persistentDataPath, ModeFile);
                return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[POLYRACE_PERF] mode read failed reason=" + error.GetType().Name);
                return null;
            }
        }

        public static TvPerformanceMode SelectMode(string gpu, string requested)
        {
            if (string.Equals(requested, "baseline", StringComparison.OrdinalIgnoreCase)) return TvPerformanceMode.Baseline;
            if (string.Equals(requested, "effects", StringComparison.OrdinalIgnoreCase)) return TvPerformanceMode.Effects;
            if (string.Equals(requested, "optimized", StringComparison.OrdinalIgnoreCase)) return TvPerformanceMode.Optimized;
            // Only the verified .133 GPU family is opted in. Do not guess from RAM or GPU memory.
            return IsTargetGpu(gpu) ? TvPerformanceMode.Optimized : TvPerformanceMode.Baseline;
        }

        public static bool IsTargetGpu(string gpu)
        {
            if (string.IsNullOrEmpty(gpu)) return false;
            const string family = "Mali-G52";
            int start = gpu.IndexOf(family, StringComparison.OrdinalIgnoreCase);
            if (start < 0) return false;
            int end = start + family.Length;
            return end == gpu.Length || !char.IsDigit(gpu[end]);
        }

        void CreateOverrides()
        {
            overrides = CreateEffectOverrides();
            var volume = gameObject.AddComponent<PostProcessVolume>();
            gameObject.layer = 18; // Existing camera post-process volume mask.
            volume.isGlobal = true;
            volume.priority = 1000;
            volume.weight = 1;
            volume.sharedProfile = overrides;
        }

        public static PostProcessProfile CreateEffectOverrides()
        {
            var profile = ScriptableObject.CreateInstance<PostProcessProfile>();
            profile.name = "PolyRace low GPU runtime overrides";
            profile.AddSettings<AmbientOcclusion>().enabled.Override(false);
            profile.AddSettings<ChromaticAberration>().enabled.Override(false);
            // Override only the sampling mode; keep the authored Bloom intensity and colour.
            var bloom = profile.AddSettings<Bloom>();
            bloom.enabled.overrideState = false;
            bloom.fastMode.Override(true);
            return profile;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (var camera in FindObjectsOfType<UnityEngine.Camera>()) ConfigureCamera(camera);
        }

        public static void ConfigureCamera(UnityEngine.Camera camera)
        {
            if (instance == null || camera == null) return;
            var layer = camera.GetComponent<PostProcessLayer>();
            if (layer == null) return; // In particular, leave the HUD camera alone.
            if (Mode != TvPerformanceMode.Baseline)
            {
                layer.antialiasingMode = PostProcessLayer.Antialiasing.FastApproximateAntialiasing;
                layer.fastApproximateAntialiasing.fastMode = true;
            }
            bool canScale = CanScaleWorld(camera);
            if (Mode == TvPerformanceMode.Optimized && canScale && camera.GetComponent<TvWorldRenderer>() == null)
                camera.gameObject.AddComponent<TvWorldRenderer>();
            Debug.Log("[POLYRACE_PERF] camera=" + camera.name + " mode=" + Mode
                + " aa=" + layer.antialiasingMode + " hdr=" + camera.allowHDR
                + " worldScale=" + (Mode == TvPerformanceMode.Optimized && canScale)
                + " mask=" + camera.cullingMask + " depth=" + camera.depth);
        }

        public static bool CanScaleWorld(UnityEngine.Camera camera)
        {
            // Layer 16 is the existing screen-space HUD. Also protect authored render textures.
            return camera.targetTexture == null && (camera.cullingMask & (1 << 16)) == 0;
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (overrides != null)
            {
                foreach (var setting in overrides.settings) Destroy(setting);
                Destroy(overrides);
            }
            if (instance == this) instance = null;
        }
    }
}
