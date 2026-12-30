using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ShediaoLogin
{
    /// <summary>
    /// Four subpixel positions for the thread and feather silhouettes. Only this portrait camera
    /// is affected. Accumulate linear HDR radiance before the grade, never the UI.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class ShediaoSampling : MonoBehaviour
    {
        [SerializeField] Shader resolveShader;
        [SerializeField, Range(0f, 1.5f)] float radius = 1;
        [SerializeField] Light keyLight;
        [SerializeField] Renderer[] subjects;
        static readonly Vector2[] Pattern =
        {
            new(-.125f,-.375f), new(.375f,-.125f), new(.125f,.375f), new(-.375f,.125f)
        };
        static readonly int Weight = Shader.PropertyToID("_Weight");
        Camera studio;
        RenderTexture history;
        Material resolve;
        int sequence, accumulated, lastState;
        bool jittered;

        void OnEnable()
        {
            studio = GetComponent<Camera>();
            ResetHistory();
#if UNITY_EDITOR
            if (!Application.isPlaying) UnityEditor.EditorApplication.delayCall += PreparePreview;
#endif
            RenderPipelineManager.beginCameraRendering += BeginView;
            RenderPipelineManager.endCameraRendering += EndView;
        }

        void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall -= PreparePreview;
#endif
            RenderPipelineManager.beginCameraRendering -= BeginView;
            RenderPipelineManager.endCameraRendering -= EndView;
            RestoreCamera();
            ReleaseHistory();
            if (resolve) Dispose(resolve);
        }

#if UNITY_EDITOR
        // An inactive Game tab may receive only one repaint after a scene is loaded.
        void PreparePreview()
        {
            if (!this || !isActiveAndEnabled || !studio || !studio.targetTexture || !resolveShader ||
                UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) return;
            int missing = Mathf.Max(0, 4 - accumulated);
            for (int i = 0; i < missing; i++) studio.Render();
            Canvas.ForceUpdateCanvases();
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
        }
#endif

        static void Dispose(Object obj)
        {
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        void ReleaseHistory()
        {
            if (!history) return;
            history.Release();
            Dispose(history);
            history = null;
        }

        void RestoreCamera()
        {
            if (jittered && studio) studio.ResetProjectionMatrix();
            jittered = false;
        }

        public void ResetHistory()
        {
            sequence = accumulated = 0;
        }

        // A new pose or camera must never leave a trail from the previous one.
        int PoseState()
        {
            unchecked
            {
                int key = studio.worldToCameraMatrix.GetHashCode();
                key = key * 31 + studio.projectionMatrix.GetHashCode();
                key = key * 31 + radius.GetHashCode();
                if (keyLight)
                {
                    key = key * 31 + keyLight.transform.rotation.GetHashCode();
                    key = key * 31 + keyLight.color.GetHashCode();
                    key = key * 31 + (keyLight.isActiveAndEnabled ? keyLight.intensity.GetHashCode() : 0);
                }
                if (subjects == null) return key;
                foreach (var r in subjects)
                {
                    if (!r || !r.enabled || !r.gameObject.activeInHierarchy || r.forceRenderingOff) continue;
                    key = key * 31 + r.localToWorldMatrix.GetHashCode();
                    if (r is SkinnedMeshRenderer sk && sk.sharedMesh && sk.sharedMesh.blendShapeCount > 0)
                        key = key * 31 + sk.GetBlendShapeWeight(0).GetHashCode();
                    var material = r.sharedMaterial;
                    if (material) key = key * 31 + material.ComputeCRC();
                }
                return key;
            }
        }

        void BeginView(ScriptableRenderContext context, Camera cam)
        {
            if (cam != studio || !resolveShader || radius <= 0f || !cam.targetTexture) return;
            RestoreCamera();
            var target = cam.targetTexture;
            if (!history || history.width != target.width || history.height != target.height ||
                history.graphicsFormat != target.graphicsFormat || !history.IsCreated())
            {
                ReleaseHistory();
                var desc = target.descriptor;
                desc.depthBufferBits = 0;
                desc.useMipMap = false;
                desc.mipCount = 1;
                desc.autoGenerateMips = false;
                desc.msaaSamples = 1;
                history = new RenderTexture(desc)
                {
                    name = "Shediao · Linear sample history", hideFlags = HideFlags.HideAndDontSave
                };
                history.Create();
                ResetHistory();
            }
            if (!resolve) resolve = new Material(resolveShader) { hideFlags = HideFlags.HideAndDontSave };
            int state = PoseState();
            if (state != lastState) ResetHistory();
            lastState = state;
            float scale = UniversalRenderPipeline.asset ? UniversalRenderPipeline.asset.renderScale : 1f;
            Vector2 offset = Pattern[sequence] * (2 * radius / Mathf.Max(.1f, scale));
            var projection = cam.projectionMatrix;
            projection.m02 += offset.x / target.width;
            projection.m12 += offset.y / target.height;
            cam.projectionMatrix = projection;
            jittered = true;
        }

        void EndView(ScriptableRenderContext context, Camera cam)
        {
            if (cam != studio || !jittered) return;
            RestoreCamera();
            RenderTexture source = cam.targetTexture;
            if (!source || !history || !resolve) return;
            var previous = RenderTexture.active;
            try
            {
                accumulated = Mathf.Min(accumulated + 1, 24);
                resolve.SetFloat(Weight, 1f / accumulated);
                Graphics.Blit(source, history, resolve);
                Graphics.CopyTexture(history, 0, 0, source, 0, 0);
                if (source.useMipMap && !source.autoGenerateMips) source.GenerateMips();
                sequence = (sequence + 1) & 3;
            }
            finally { RenderTexture.active = previous; }
#if UNITY_EDITOR
            if (!Application.isPlaying && accumulated < 4)
                UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
#endif
        }
    }
}
