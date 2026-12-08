using UnityEngine;

namespace Game.Performance
{
    [RequireComponent(typeof(UnityEngine.Camera))]
    public sealed class TvWorldPresenter : MonoBehaviour
    {
        public RenderTexture Source { get; set; }

        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            // Unity's built-in blit handles render texture orientation on GLES and desktop.
            Graphics.Blit(Source != null ? Source : source, destination);
        }
    }
}
