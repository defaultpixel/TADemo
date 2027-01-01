using UnityEngine;
using UnityEngine.UI;

namespace RedVigil
{
    /// <summary>
    /// 仅在桌面端播放时对展台做二倍边长的超采样。
    /// 主相机仍然实时渲染三维场景。最后一次双线性采样合并相邻四个样本，
    /// 保护面甲镂空、锁甲和金线，不修改工程管线或其他场景的抗锯齿设置。
    /// </summary>
    [RequireComponent(typeof(Camera)), DisallowMultipleComponent]
    public sealed class PortraitSampling : MonoBehaviour
    {
        [SerializeField] bool supersample = true;
        [SerializeField, Range(2, 14)] int maxMegapixels = 10;

        Camera portrait;
        RenderTexture buffer;
        GameObject output;
        RawImage resolve;

        void OnEnable() => portrait = GetComponent<Camera>();

        void LateUpdate()
        {
            if (Application.isMobilePlatform || !supersample || !portrait.enabled ||
                (portrait.targetTexture && portrait.targetTexture != buffer))
            {
                Release();
                return;
            }

            int w = Screen.width * 2;
            int h = Screen.height * 2;
            if (w < 32 || h < 32 || (long)w * h > maxMegapixels * 1000000L ||
                w > SystemInfo.maxTextureSize || h > SystemInfo.maxTextureSize)
            {
                Release();
                return;
            }
            if (buffer && buffer.width == w && buffer.height == h && buffer.IsCreated()) return;
            Release();
            buffer = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                name = "Red Vigil 2x",
                hideFlags = HideFlags.DontSave,
                filterMode = FilterMode.Bilinear,
                useMipMap = false,
                autoGenerateMips = false,
                wrapMode = TextureWrapMode.Clamp
            };
            if (!buffer.Create())
            {
                supersample = false;
                Release();
                return;
            }

            // 空相机只负责建立屏幕帧缓冲。呈现层无交互、无文字，仅显示本帧三维渲染。
            output = new GameObject("Portrait resolve") { hideFlags = HideFlags.DontSave };
            output.transform.SetParent(transform, false);
            var screen = output.AddComponent<Camera>();
            screen.cullingMask = 0;
            screen.depth = portrait.depth + 1;
            screen.clearFlags = CameraClearFlags.SolidColor;
            screen.backgroundColor = Color.black;
            screen.allowHDR = screen.allowMSAA = false;

            var canvas = new GameObject("Resolve", typeof(Canvas)).GetComponent<Canvas>();
            canvas.gameObject.hideFlags = HideFlags.DontSave;
            canvas.transform.SetParent(output.transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -2000;
            resolve = new GameObject("Downsample", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage)).GetComponent<RawImage>();
            resolve.transform.SetParent(canvas.transform, false);
            resolve.raycastTarget = false;
            resolve.rectTransform.anchorMin = Vector2.zero;
            resolve.rectTransform.anchorMax = Vector2.one;
            resolve.rectTransform.offsetMin = resolve.rectTransform.offsetMax = Vector2.zero;
            resolve.texture = buffer;
            portrait.targetTexture = buffer;
        }

        void OnDisable() => Release();

        void Release()
        {
            if (portrait && buffer && portrait.targetTexture == buffer) portrait.targetTexture = null;
            if (resolve) resolve.texture = null;
            if (output)
            {
                output.SetActive(false);
                Destroy(output);
            }
            if (buffer)
            {
                buffer.Release();
                Destroy(buffer);
            }
            output = null;
            buffer = null;
            resolve = null;
        }
    }
}
