using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GeminiGames.Shoal
{
    /// <summary>
    /// Evening_Shoal (汐见湾站 · 18:15) 动态海洋与平面反射控制器。
    /// 对应 UE 工程中的 MPC_Ocean 参数集与 Water reflection SceneCapture2D。
    /// </summary>
    [ExecuteAlways]
    public sealed class ShoalOceanController : MonoBehaviour
    {
        [Header("MPC_Ocean Parameters")]
        [Range(0.0f, 1.85f)] public float waveHeight = 1.0f;
        [Range(0.0f, 3.0f)] public float seaSpeed = 1.0f;
        [Range(0.0f, 2.5f)] public float rippleStrength = 1.0f;
        [Range(0.0f, 2.5f)] public float foamAmount = 1.0f;

        [Header("Planar Reflection (Water reflection)")]
        public Camera reflectionCamera;
        public int reflectionWidth = 1536;
        public int reflectionHeight = 864;
        public bool updateReflectionEveryFrame = true;
        public bool animateInEditMode = true;
        [Tooltip("编辑模式下平面反射刷新间隔（秒），波浪/泡沫/船体每帧更新")]
        public float editModeReflectionInterval = 0.08f;

        [Header("Time")]
        public float frozenTime = 0.0f;

        static readonly int WaveHeightId = Shader.PropertyToID("_ShoalWaveHeight");
        static readonly int SeaSpeedId = Shader.PropertyToID("_ShoalSeaSpeed");
        static readonly int RippleStrengthId = Shader.PropertyToID("_ShoalRippleStrength");
        static readonly int FoamAmountId = Shader.PropertyToID("_ShoalFoamAmount");
        static readonly int ShoalTimeId = Shader.PropertyToID("_ShoalTime");
        static readonly int ReefReflectionTexId = Shader.PropertyToID("_ReefReflectionTex");

        RenderTexture m_ReflectionRT;
        Renderer m_OceanRenderer;
        Renderer m_TimeRenderer;
        bool m_IsRenderingReflection;
        double m_LastEditReflTime;

        void OnEnable()
        {
            CacheRenderers();
            EnsureReflectionRT();
            PushGlobals();
            RenderReflectionNow();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= OnEditorUpdate;
            UnityEditor.EditorApplication.update += OnEditorUpdate;
#endif
        }

        void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.update -= OnEditorUpdate;
#endif
            if (reflectionCamera != null && reflectionCamera.targetTexture == m_ReflectionRT)
                reflectionCamera.targetTexture = null;
            if (m_ReflectionRT != null)
            {
                m_ReflectionRT.Release();
                if (Application.isPlaying) Destroy(m_ReflectionRT);
                else DestroyImmediate(m_ReflectionRT);
                m_ReflectionRT = null;
            }
        }

#if UNITY_EDITOR
        void OnEditorUpdate()
        {
            if (Application.isPlaying || !animateInEditMode || !isActiveAndEnabled)
                return;

            PushGlobals();
            double now = UnityEditor.EditorApplication.timeSinceStartup;
            if (updateReflectionEveryFrame && now - m_LastEditReflTime >= editModeReflectionInterval)
            {
                m_LastEditReflTime = now;
                RenderReflectionNow();
            }
            UnityEditor.SceneView.RepaintAll();
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
        }
#endif

        void LateUpdate()
        {
            PushGlobals();
            if (updateReflectionEveryFrame && Application.isPlaying)
                RenderReflectionNow();
        }

        void OnValidate()
        {
            PushGlobals();
        }

        void CacheRenderers()
        {
            if (m_OceanRenderer == null)
            {
                var oceanGo = GameObject.Find("Ocean");
                if (oceanGo != null) m_OceanRenderer = oceanGo.GetComponentInChildren<Renderer>(true);
            }
            if (m_TimeRenderer == null)
            {
                var timeGo = GameObject.Find("Time");
                if (timeGo != null) m_TimeRenderer = timeGo.GetComponentInChildren<Renderer>(true);
            }
        }

        void EnsureReflectionRT()
        {
            if (m_ReflectionRT != null && m_ReflectionRT.width == reflectionWidth && m_ReflectionRT.height == reflectionHeight)
                return;
            if (m_ReflectionRT != null)
            {
                m_ReflectionRT.Release();
                if (Application.isPlaying) Destroy(m_ReflectionRT);
                else DestroyImmediate(m_ReflectionRT);
            }
            m_ReflectionRT = new RenderTexture(reflectionWidth, reflectionHeight, 16, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = "RT_ShoalReefReflection",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            m_ReflectionRT.Create();
            Shader.SetGlobalTexture(ReefReflectionTexId, m_ReflectionRT);
        }

        public void PushGlobals()
        {
            Shader.SetGlobalFloat(WaveHeightId, waveHeight);
            Shader.SetGlobalFloat(SeaSpeedId, seaSpeed);
            Shader.SetGlobalFloat(RippleStrengthId, rippleStrength);
            Shader.SetGlobalFloat(FoamAmountId, foamAmount);
            float t = Application.isPlaying ? Time.time : (animateInEditMode ? (float)
#if UNITY_EDITOR
                UnityEditor.EditorApplication.timeSinceStartup
#else
                Time.realtimeSinceStartup
#endif
                : frozenTime);
            Shader.SetGlobalFloat(ShoalTimeId, t);
            if (m_ReflectionRT != null)
                Shader.SetGlobalTexture(ReefReflectionTexId, m_ReflectionRT);
        }

        [ContextMenu("Render Reflection Now")]
        public void RenderReflectionNow()
        {
            if (m_IsRenderingReflection || reflectionCamera == null)
                return;

            m_IsRenderingReflection = true;
            CacheRenderers();
            EnsureReflectionRT();

            bool oceanWasOn = m_OceanRenderer != null && m_OceanRenderer.enabled;
            bool timeWasOn = m_TimeRenderer != null && m_TimeRenderer.enabled;
            if (m_OceanRenderer != null) m_OceanRenderer.enabled = false;
            if (m_TimeRenderer != null) m_TimeRenderer.enabled = false;

            var prevTarget = reflectionCamera.targetTexture;
            var prevEnabled = reflectionCamera.enabled;
            reflectionCamera.enabled = false;
            reflectionCamera.targetTexture = m_ReflectionRT;

            try
            {
                // Avoid recursive SRP render warnings inside OnEnable
                reflectionCamera.Render();
            }
            finally
            {
                reflectionCamera.targetTexture = prevTarget;
                reflectionCamera.enabled = prevEnabled;
                if (m_OceanRenderer != null) m_OceanRenderer.enabled = oceanWasOn;
                if (m_TimeRenderer != null) m_TimeRenderer.enabled = timeWasOn;
                m_IsRenderingReflection = false;
            }
        }
    }
}
