using UnityEngine;

namespace Game.Performance
{
    // Render the world into a smaller HDR target, then present it before the native-resolution HUD.
    [RequireComponent(typeof(UnityEngine.Camera))]
    public sealed class TvWorldRenderer : MonoBehaviour
    {
        UnityEngine.Camera world;
        UnityEngine.Camera presenter;
        TvWorldPresenter output;
        RenderTexture target;
        bool failed;

        public static Vector2Int RenderSize(int width, int height)
        {
            if (width <= 0 || height <= 0) return Vector2Int.one;
            float scale = Mathf.Min(1f, Mathf.Min(1280f / width, 720f / height));
            return new Vector2Int(Mathf.Max(1, Mathf.RoundToInt(width * scale)),
                Mathf.Max(1, Mathf.RoundToInt(height * scale)));
        }

        void OnEnable()
        {
            world = GetComponent<UnityEngine.Camera>();
            failed = false;
            var child = new GameObject("PolyRaceWorldPresenter");
            child.transform.SetParent(transform, false);
            presenter = child.AddComponent<UnityEngine.Camera>();
            presenter.cullingMask = 0;
            presenter.clearFlags = CameraClearFlags.SolidColor;
            presenter.backgroundColor = Color.black;
            presenter.allowHDR = false;
            presenter.allowMSAA = false;
            presenter.useOcclusionCulling = false;
            output = child.AddComponent<TvWorldPresenter>();
            UpdateTarget();
        }

        void OnPreCull() { UpdateTarget(); }

        void UpdateTarget()
        {
            if (failed || world == null || presenter == null) return;
            presenter.depth = world.depth + .5f;
            presenter.rect = world.rect;
            presenter.targetDisplay = world.targetDisplay;
            var size = RenderSize(Mathf.RoundToInt(Screen.width * world.rect.width),
                Mathf.RoundToInt(Screen.height * world.rect.height));
            if (target != null && target.width == size.x && target.height == size.y && target.IsCreated()) return;
            ReleaseTarget();
            var format = world.allowHDR && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.DefaultHDR)
                ? RenderTextureFormat.DefaultHDR : RenderTextureFormat.Default;
            target = new RenderTexture(size.x, size.y, 24, format) {
                name = "PolyRace720pWorld", antiAliasing = 1, filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp, useMipMap = false, autoGenerateMips = false
            };
            if (!target.Create())
            {
                Debug.LogWarning("[POLYRACE_PERF] world target allocation failed; fallback=native");
                ReleaseTarget();
                presenter.enabled = false;
                failed = true;
                return;
            }
            world.targetTexture = target;
            output.Source = target;
            Debug.Log("[POLYRACE_PERF] render world=" + size.x + "x" + size.y
                + " output=" + Screen.width + "x" + Screen.height + " format=" + target.format
                + " worldDepth=" + world.depth + " presentDepth=" + presenter.depth + " hudDepth=2");
        }

        void ReleaseTarget()
        {
            if (target == null) return;
            if (world != null && world.targetTexture == target) world.targetTexture = null;
            if (output != null) output.Source = null;
            target.Release();
            Destroy(target);
            target = null;
        }

        void OnDisable()
        {
            if (presenter != null)
            {
                presenter.enabled = false;
                Destroy(presenter.gameObject);
            }
            ReleaseTarget();
        }
    }
}
