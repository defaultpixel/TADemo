using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace MiniMaxPBR
{
    /// <summary>环境光来源。</summary>
    public enum MiniMaxPBREnvSource
    {
        /// <summary>程序化摄影棚：渐变房间 + 矩形柔光箱。</summary>
        Studio = 0,
        /// <summary>纯白环境，用于验证能量守恒（白色熔炉测试）。</summary>
        WhiteFurnace = 1,
        /// <summary>自定义立方体贴图（线性 HDR）。</summary>
        CustomCubemap = 2
    }

    /// <summary>
    /// 烘焙并向 MiniMax/PBR/* 提供间接光数据：
    ///   1. 把环境源采集进一张带 mip 的立方体贴图；
    ///   2. 按 GGX 预滤波（split-sum 的 LD 项），粗糙度越大存越高的 mip；
    ///   3. 在 CPU 上把环境投影成 9 个球谐系数（已预卷积 cos，系数内含 1/π）；
    ///   4. 共享静态缓存的 DFG 查找表（64×64，GGX + 精确重要性采样 Charlie），支持指定预烘焙资产。
    /// 结果是瞬时资源（不写入磁盘），场景里放一个这样的组件即可；仅修改影响烘焙的参数时才重新烘焙。
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("MiniMax PBR/MiniMax PBR Environment")]
    public sealed class MiniMaxPBREnvironment : MonoBehaviour
    {
        const string CaptureShaderName = "MiniMax/PBR/EnvCapture";
        const string PrefilterShaderName = "MiniMax/PBR/EnvPrefilter";

        const int DfgLutSize = 64;
        const int DfgSamples = 512;
        const int DfgCharlieSamples = 1024;
        const int ShReadbackWidth = 128;
        const int ShReadbackHeight = 64;

        static readonly int EnvMapId = Shader.PropertyToID("_MiniMaxPBR_EnvMap");
        static readonly int DfgLutId = Shader.PropertyToID("_MiniMaxPBR_DFGLUT");
        static readonly int ShId = Shader.PropertyToID("_MiniMaxPBR_SH");
        static readonly int EnvParamsId = Shader.PropertyToID("_MiniMaxPBR_EnvParams");

        static readonly int FaceIndexId = Shader.PropertyToID("_FaceIndex");
        static readonly int OutputModeId = Shader.PropertyToID("_OutputMode");
        static readonly int SourceModeId = Shader.PropertyToID("_SourceMode");
        static readonly int SourceIntensityId = Shader.PropertyToID("_SourceIntensity");
        static readonly int SourceCubeId = Shader.PropertyToID("_SourceCube");
        static readonly int PerceptualRoughnessId = Shader.PropertyToID("_PerceptualRoughness");
        static readonly int SampleCountId = Shader.PropertyToID("_SampleCount");
        static readonly int SourceSizeId = Shader.PropertyToID("_SourceSize");

        // DFG LUT 与环境无关，静态缓存避免每次启用组件 / 切换 Play 模式重复积分
        static Texture2D s_SharedDfgLut;

        [Header("Environment Source")]
        public MiniMaxPBREnvSource source = MiniMaxPBREnvSource.Studio;
        [Tooltip("source = CustomCubemap 时使用的立方体贴图（线性 HDR）")]
        public Cubemap customCubemap;
        [Min(0f)] public float sourceIntensity = 1f;

        [Header("Bake")]
        [Tooltip("采集贴图边长；它的 mip 供预滤波的滤波重要性采样使用")]
        [Range(32, 512)] public int captureSize = 256;
        [Tooltip("预滤波贴图边长")]
        [Range(32, 512)] public int prefilterSize = 256;
        [Tooltip("预滤波每个纹素的重要性采样数")]
        [Range(16, 1024)] public int prefilterSamples = 128;
        [Tooltip("可选：指定预烘焙的 DFG LUT 资产（留空则使用静态缓存的运行时积分表）")]
        public Texture2D prebakedDfgLut;

        [Header("Runtime")]
        [Tooltip("环境光强度，同时作用于镜面与漫反射间接光（修改不会触发重烘焙）")]
        [Min(0f)] public float intensity = 1f;

        [Header("Shaders")]
        public Shader captureShader;
        public Shader prefilterShader;

        RenderTexture m_CaptureTexture;
        RenderTexture m_PrefilterTexture;
        Material m_CaptureMaterial;
        Material m_PrefilterMaterial;
        readonly Vector4[] m_Sh = new Vector4[9];
        int m_RoughnessOneLevel = 4;
        float m_AppliedIntensity = -1f;
        bool m_Dirty = true;

        // 上次烘焙参数快照，避免仅调整 runtime intensity 时触发无谓的重烘焙与 GPU 读回
        MiniMaxPBREnvSource m_LastSource;
        Cubemap m_LastCustomCubemap;
        float m_LastSourceIntensity = -1f;
        int m_LastCaptureSize = -1;
        int m_LastPrefilterSize = -1;
        int m_LastPrefilterSamples = -1;
        Shader m_LastCaptureShader;
        Shader m_LastPrefilterShader;
        Texture2D m_LastPrebakedDfg;

        /// <summary>预滤波后的环境立方体贴图。</summary>
        public Texture EnvMap { get { return m_PrefilterTexture; } }

        /// <summary>当前生效的 DFG 查找表。</summary>
        public Texture2D DfgLut { get { return GetActiveDfgLut(); } }

        /// <summary>粗糙度 1 所在的 mip 级（着色器里 lod = L·pr·(2 − pr)）。</summary>
        public int RoughnessOneLevel { get { return m_RoughnessOneLevel; } }

        /// <summary>预卷积 cos 的球谐系数（rgb 有效）。</summary>
        public Vector4[] IrradianceSH { get { return m_Sh; } }

        void Reset()
        {
            ResolveShaders();
            m_Dirty = true;
        }

        void OnEnable()
        {
            ResolveShaders();
            m_Dirty = true;
        }

        void OnValidate()
        {
            ResolveShaders();
            // 仅当影响烘焙结果的参数变化时才标脏；修改 intensity 不再触发重烘焙
            if (NeedsRebake())
            {
                m_Dirty = true;
            }
            else if (m_PrefilterTexture != null)
            {
                ApplyGlobals();
            }
        }

        void Update()
        {
            if (m_Dirty)
            {
                Bake();
            }
            else if (!Mathf.Approximately(m_AppliedIntensity, intensity) || m_LastPrebakedDfg != prebakedDfgLut)
            {
                ApplyGlobals();
            }
        }

        void OnDisable()
        {
            ReleaseResources();
            ClearGlobals();
        }

        bool NeedsRebake()
        {
            if (m_PrefilterTexture == null || m_CaptureTexture == null)
                return true;
            return m_LastSource != source
                || m_LastCustomCubemap != customCubemap
                || !Mathf.Approximately(m_LastSourceIntensity, sourceIntensity)
                || m_LastCaptureSize != captureSize
                || m_LastPrefilterSize != prefilterSize
                || m_LastPrefilterSamples != prefilterSamples
                || m_LastCaptureShader != captureShader
                || m_LastPrefilterShader != prefilterShader;
        }

        void RecordBakeParams()
        {
            m_LastSource = source;
            m_LastCustomCubemap = customCubemap;
            m_LastSourceIntensity = sourceIntensity;
            m_LastCaptureSize = captureSize;
            m_LastPrefilterSize = prefilterSize;
            m_LastPrefilterSamples = prefilterSamples;
            m_LastCaptureShader = captureShader;
            m_LastPrefilterShader = prefilterShader;
        }

        /// <summary>标记为需要重新烘焙。</summary>
        public void MarkDirty()
        {
            m_Dirty = true;
        }

        [ContextMenu("Bake Now")]
        public void Bake()
        {
            m_Dirty = false;

            if (!ResolveShaders())
            {
                Debug.LogWarning("[MiniMax PBR] 找不到环境烘焙着色器（" + CaptureShaderName + "、" + PrefilterShaderName + "）。", this);
                return;
            }

            MiniMaxPBREnvSource effectiveSource = source;
            if (effectiveSource == MiniMaxPBREnvSource.CustomCubemap && customCubemap == null)
            {
                Debug.LogWarning("[MiniMax PBR] source = CustomCubemap 但没有指定立方体贴图，本次改用 Studio。", this);
                effectiveSource = MiniMaxPBREnvSource.Studio;
            }

            EnsureTextures();
            EnsureMaterials();

            // 1) 采集：环境源 → 带 mip 的立方体贴图
            ConfigureCaptureMaterial(effectiveSource, 0);
            for (int face = 0; face < 6; face++)
            {
                m_CaptureMaterial.SetInt(FaceIndexId, face);
                DrawFullscreen(m_CaptureMaterial, m_CaptureTexture, 0, (CubemapFace)face);
            }
            m_CaptureTexture.GenerateMips();

            // 2) GGX 预滤波：mip 0 = 粗糙度 0，mip L = 粗糙度 1
            int mipCount = m_PrefilterTexture.mipmapCount;
            m_RoughnessOneLevel = Mathf.Clamp(mipCount - 5, 1, mipCount - 1);
            m_PrefilterMaterial.SetTexture(SourceCubeId, m_CaptureTexture);
            m_PrefilterMaterial.SetFloat(SourceSizeId, m_CaptureTexture.width);
            for (int mip = 0; mip < mipCount; mip++)
            {
                int sourceMip = Mathf.Min(mip, m_RoughnessOneLevel);
                float perceptualRoughness = 1f - Mathf.Sqrt(1f - (float)sourceMip / m_RoughnessOneLevel);
                // mip > L 采样器不会命中，使用轻量样本数仅保证贴图内存初始化有效
                int sampleCount = mip <= m_RoughnessOneLevel ? prefilterSamples : Mathf.Min(prefilterSamples, 16);
                m_PrefilterMaterial.SetInt(SampleCountId, sampleCount);
                m_PrefilterMaterial.SetFloat(PerceptualRoughnessId, perceptualRoughness);
                for (int face = 0; face < 6; face++)
                {
                    m_PrefilterMaterial.SetInt(FaceIndexId, face);
                    DrawFullscreen(m_PrefilterMaterial, m_PrefilterTexture, mip, (CubemapFace)face);
                }
            }

            // 3) 球谐辐照度
            ComputeIrradianceSH(effectiveSource);

            // 4) 确保静态缓存 DFG 查找表存在
            GetActiveDfgLut();

            // 5) 记录快照并写入全局量
            RecordBakeParams();
            ApplyGlobals();
        }

#if UNITY_EDITOR
        [ContextMenu("Save DFG LUT Asset")]
        void SaveDfgLutAsset()
        {
            Texture2D lut = GetOrCreateSharedDfgLut();
            string path = UnityEditor.EditorUtility.SaveFilePanelInProject(
                "Save MiniMax PBR DFG LUT",
                "MiniMaxPBR_DFGLUT",
                "exr",
                "Select a path inside Assets to save the prebaked DFG LUT.");
            if (string.IsNullOrEmpty(path))
                return;

            byte[] exr = lut.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat);
            System.IO.File.WriteAllBytes(path, exr);
            UnityEditor.AssetDatabase.ImportAsset(path);

            var importer = UnityEditor.AssetImporter.GetAtPath(path) as UnityEditor.TextureImporter;
            if (importer != null)
            {
                importer.sRGBTexture = false;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = UnityEditor.TextureImporterCompression.Uncompressed;
                importer.npotScale = UnityEditor.TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }

            prebakedDfgLut = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            ApplyGlobals();
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif

        Texture2D GetActiveDfgLut()
        {
            if (prebakedDfgLut != null)
                return prebakedDfgLut;
            return GetOrCreateSharedDfgLut();
        }

        static Texture2D GetOrCreateSharedDfgLut()
        {
            if (s_SharedDfgLut == null)
                s_SharedDfgLut = BuildDfgLut();
            return s_SharedDfgLut;
        }

        bool ResolveShaders()
        {
            if (captureShader == null)
                captureShader = Shader.Find(CaptureShaderName);
            if (prefilterShader == null)
                prefilterShader = Shader.Find(PrefilterShaderName);
            return captureShader != null && prefilterShader != null;
        }

        void ConfigureCaptureMaterial(MiniMaxPBREnvSource effectiveSource, int outputMode)
        {
            m_CaptureMaterial.SetInt(OutputModeId, outputMode);
            m_CaptureMaterial.SetInt(SourceModeId, (int)effectiveSource);
            m_CaptureMaterial.SetFloat(SourceIntensityId, sourceIntensity);
            m_CaptureMaterial.SetTexture(SourceCubeId,
                effectiveSource == MiniMaxPBREnvSource.CustomCubemap ? customCubemap : null);
        }

        void EnsureTextures()
        {
            captureSize = Mathf.Clamp(Mathf.ClosestPowerOfTwo(captureSize), 32, 1024);
            prefilterSize = Mathf.Clamp(Mathf.ClosestPowerOfTwo(prefilterSize), 32, 1024);

            if (m_CaptureTexture == null || m_CaptureTexture.width != captureSize)
            {
                ReleaseTexture(ref m_CaptureTexture);
                m_CaptureTexture = CreateCubeTexture("MiniMaxPBR_EnvCapture", captureSize);
            }
            if (m_PrefilterTexture == null || m_PrefilterTexture.width != prefilterSize)
            {
                ReleaseTexture(ref m_PrefilterTexture);
                m_PrefilterTexture = CreateCubeTexture("MiniMaxPBR_EnvPrefilter", prefilterSize);
            }
        }

        static RenderTexture CreateCubeTexture(string name, int size)
        {
            var texture = new RenderTexture(size, size, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            {
                name = name,
                dimension = TextureDimension.Cube,
                useMipMap = true,
                autoGenerateMips = false,
                filterMode = FilterMode.Trilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.Create();
            return texture;
        }

        void EnsureMaterials()
        {
            if (m_CaptureMaterial == null || m_CaptureMaterial.shader != captureShader)
            {
                DestroyResource(m_CaptureMaterial);
                m_CaptureMaterial = new Material(captureShader) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (m_PrefilterMaterial == null || m_PrefilterMaterial.shader != prefilterShader)
            {
                DestroyResource(m_PrefilterMaterial);
                m_PrefilterMaterial = new Material(prefilterShader) { hideFlags = HideFlags.HideAndDontSave };
            }
        }

        static void DrawFullscreen(Material material, RenderTexture target, int mip = 0, CubemapFace face = CubemapFace.Unknown)
        {
            var cmd = new CommandBuffer { name = "MiniMaxPBR Fullscreen" };
            cmd.SetRenderTarget(target, mip, face);
            cmd.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Dispose();
        }

        // ---------------------------------------------------------------------
        // 球谐辐照度：等距柱状图读回 → 9 系数
        //   E(n)/π = Σ_i sh[i]·b_i(n)，b = (1, y, z, x, xy, yz, 3z²−1, zx, x²−y²)
        //   系数 = c_l·k_lm²·Σ L(ω)·b_lm(ω)·dΩ，c = (1, 2/3, 1/4)
        // ---------------------------------------------------------------------
        void ComputeIrradianceSH(MiniMaxPBREnvSource effectiveSource)
        {
            RenderTexture rt = RenderTexture.GetTemporary(ShReadbackWidth, ShReadbackHeight, 0,
                RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
            rt.filterMode = FilterMode.Point;

            ConfigureCaptureMaterial(effectiveSource, 1);
            DrawFullscreen(m_CaptureMaterial, rt);

            Color[] pixels = Readback(rt);
            RenderTexture.ReleaseTemporary(rt);

            var acc = new Vector3[9];
            float dPhi = 2f * Mathf.PI / ShReadbackWidth;
            float dTheta = Mathf.PI / ShReadbackHeight;
            for (int y = 0; y < ShReadbackHeight; y++)
            {
                float theta = (0.5f - (y + 0.5f) / ShReadbackHeight) * Mathf.PI;
                float cosTheta = Mathf.Cos(theta);
                float sinTheta = Mathf.Sin(theta);
                float solidAngle = cosTheta * dTheta * dPhi;
                for (int x = 0; x < ShReadbackWidth; x++)
                {
                    float phi = (x + 0.5f) / ShReadbackWidth * 2f * Mathf.PI;
                    float dx = cosTheta * Mathf.Cos(phi);
                    float dy = sinTheta;
                    float dz = cosTheta * Mathf.Sin(phi);

                    Color c = pixels[y * ShReadbackWidth + x];
                    Vector3 radiance = new Vector3(c.r, c.g, c.b) * solidAngle;

                    acc[0] += radiance;
                    acc[1] += radiance * dy;
                    acc[2] += radiance * dz;
                    acc[3] += radiance * dx;
                    acc[4] += radiance * (dy * dx);
                    acc[5] += radiance * (dy * dz);
                    acc[6] += radiance * (3f * dz * dz - 1f);
                    acc[7] += radiance * (dz * dx);
                    acc[8] += radiance * (dx * dx - dy * dy);
                }
            }

            for (int i = 0; i < 9; i++)
                m_Sh[i] = Vector4.zero;

            SetSH(0, acc[0] * 0.0795774715f); // 1/(4π)
            SetSH(1, acc[1] * 0.1591549431f); // 1/(2π)
            SetSH(2, acc[2] * 0.1591549431f);
            SetSH(3, acc[3] * 0.1591549431f);
            SetSH(4, acc[4] * 0.2984155183f);
            SetSH(5, acc[5] * 0.2984155183f);
            SetSH(6, acc[6] * 0.0248679599f);
            SetSH(7, acc[7] * 0.2984155183f);
            SetSH(8, acc[8] * 0.0746038796f);
        }

        void SetSH(int index, Vector3 value)
        {
            m_Sh[index] = new Vector4(value.x, value.y, value.z, 0f);
        }

        static Color[] Readback(RenderTexture rt)
        {
            TextureFormat format = SystemInfo.IsFormatSupported(GraphicsFormat.R16G16B16A16_SFloat, GraphicsFormatUsage.ReadPixels)
                ? TextureFormat.RGBAHalf
                : TextureFormat.RGBAFloat;
            var texture = new Texture2D(rt.width, rt.height, format, false, true);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
            texture.Apply(false, false);
            RenderTexture.active = previous;
            Color[] pixels = texture.GetPixels();
            DestroyResource(texture);
            return pixels;
        }

        // ---------------------------------------------------------------------
        // DFG 查找表（[F] "Pre-integration for multiscattering"）
        //   R = DFG1 = (4/N)·Σ Fc·V·VoH/NoH·NoL
        //   G = DFG2 = (4/N)·Σ V·VoH/NoH·NoL = r
        //   B = DFG_Charlie（闭式 CDF 重要性采样）
        //   x = NoV，y = 感知粗糙度；纹素中心对应 [0,1] 的两个端点
        // ---------------------------------------------------------------------
        static Texture2D BuildDfgLut()
        {
            var texture = new Texture2D(DfgLutSize, DfgLutSize, TextureFormat.RGBAHalf, false, true)
            {
                name = "MiniMaxPBR_DFGLUT",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };

            var colors = new Color[DfgLutSize * DfgLutSize];
            for (int y = 0; y < DfgLutSize; y++)
            {
                float perceptualRoughness = (float)y / (DfgLutSize - 1);
                float alpha = perceptualRoughness * perceptualRoughness;
                for (int x = 0; x < DfgLutSize; x++)
                {
                    float NoV = (float)x / (DfgLutSize - 1);
                    IntegrateDfg(NoV, alpha, out float dfg1, out float dfg2, out float dfgCloth);
                    colors[y * DfgLutSize + x] = new Color(dfg1, dfg2, dfgCloth, 1f);
                }
            }
            texture.SetPixels(colors);
            texture.Apply(false, false);
            return texture;
        }

        static void IntegrateDfg(float NoV, float alpha, out float dfg1, out float dfg2, out float dfgCloth)
        {
            NoV = Mathf.Max(NoV, 1e-3f);
            float a2 = alpha * alpha;
            var V = new Vector3(Mathf.Sqrt(Mathf.Max(0f, 1f - NoV * NoV)), 0f, NoV);
            float sum1 = 0f;
            float sum2 = 0f;

            for (int i = 0; i < DfgSamples; i++)
            {
                float u1 = (i + 0.5f) / DfgSamples;
                float u2 = RadicalInverse((uint)i);

                // GGX 法线分布重要性采样
                float phi = 2f * Mathf.PI * u1;
                float cosTheta2 = (1f - u2) / (1f + (a2 - 1f) * u2);
                float cosTheta = Mathf.Sqrt(Mathf.Max(cosTheta2, 1e-8f));
                float sinTheta = Mathf.Sqrt(Mathf.Max(0f, 1f - cosTheta2));
                var H = new Vector3(Mathf.Cos(phi) * sinTheta, Mathf.Sin(phi) * sinTheta, cosTheta);

                float VoH = Vector3.Dot(V, H);
                if (VoH <= 0f)
                    continue;

                Vector3 L = 2f * VoH * H - V;
                float NoL = L.z;
                if (NoL <= 0f)
                    continue;

                float NoH = Mathf.Max(H.z, 1e-4f);
                float Vis = V_SmithGGXCorrelated(alpha, NoV, NoL);
                float Gv = Vis * VoH / NoH * NoL;
                float Fc = Mathf.Pow(1f - VoH, 5f);

                sum1 += Gv * Fc;
                sum2 += Gv;
            }

            dfg1 = Mathf.Clamp01(sum1 * 4f / DfgSamples);
            dfg2 = Mathf.Clamp(sum2 * 4f / DfgSamples, 1e-4f, 1f);
            dfgCloth = IntegrateDfgCharlie(NoV, alpha);
        }

        // 布料 / 光泽层的 DFG（查找表 b 通道）
        // 使用 D_Charlie(θ)·cosθ 的精确闭式逆 CDF 重要性采样：
        //   p(sinθ) = (2 + 1/α)·sinθ^(1 + 1/α)  ⇒  sinθ = u^(1 / (2 + 1/α))
        //   权重 = 4·V_Neubelt·VoH·NoL / NoH（比均匀半球采样方差显著降低且快 2 倍）
        static float IntegrateDfgCharlie(float NoV, float alpha)
        {
            alpha = Mathf.Max(alpha, 0.002025f);
            float invAlpha = 1f / alpha;
            float invExp = 1f / (2f + invAlpha);
            var V = new Vector3(Mathf.Sqrt(Mathf.Max(0f, 1f - NoV * NoV)), 0f, NoV);
            float sum = 0f;

            for (int i = 0; i < DfgCharlieSamples; i++)
            {
                float u1 = (i + 0.5f) / DfgCharlieSamples;
                float u2 = RadicalInverse((uint)i);

                float phi = 2f * Mathf.PI * u1;
                float sinTheta = Mathf.Min(Mathf.Pow(u2, invExp), 0.999999f);
                float cosTheta = Mathf.Sqrt(Mathf.Max(0f, 1f - sinTheta * sinTheta));
                var H = new Vector3(Mathf.Cos(phi) * sinTheta, Mathf.Sin(phi) * sinTheta, cosTheta);

                float VoH = Vector3.Dot(V, H);
                if (VoH <= 0f)
                    continue;

                Vector3 L = 2f * VoH * H - V;
                float NoL = L.z;
                if (NoL <= 0f)
                    continue;

                float NoH = Mathf.Max(H.z, 1e-4f);
                float visibility = 1f / Mathf.Max(4f * (NoL + NoV - NoL * NoV), 1e-9f);
                sum += 4f * visibility * VoH * NoL / NoH;
            }

            return Mathf.Clamp01(sum / DfgCharlieSamples);
        }

        static float V_SmithGGXCorrelated(float roughness, float NoV, float NoL)
        {
            float a2 = roughness * roughness;
            float lambdaV = NoL * Mathf.Sqrt((NoV - a2 * NoV) * NoV + a2);
            float lambdaL = NoV * Mathf.Sqrt((NoL - a2 * NoL) * NoL + a2);
            return 0.5f / Mathf.Max(lambdaV + lambdaL, 1e-9f);
        }

        static float RadicalInverse(uint bits)
        {
            bits = (bits << 16) | (bits >> 16);
            bits = ((bits & 0x55555555u) << 1) | ((bits & 0xAAAAAAAAu) >> 1);
            bits = ((bits & 0x33333333u) << 2) | ((bits & 0xCCCCCCCCu) >> 2);
            bits = ((bits & 0x0F0F0F0Fu) << 4) | ((bits & 0xF0F0F0F0u) >> 4);
            bits = ((bits & 0x00FF00FFu) << 8) | ((bits & 0xFF00FF00u) >> 8);
            return bits * 2.3283064365386963e-10f;
        }

        void ApplyGlobals()
        {
            Texture2D dfg = GetActiveDfgLut();
            Shader.SetGlobalTexture(EnvMapId, m_PrefilterTexture);
            Shader.SetGlobalTexture(DfgLutId, dfg);
            Shader.SetGlobalVectorArray(ShId, m_Sh);
            Shader.SetGlobalVector(EnvParamsId, new Vector4(m_RoughnessOneLevel, intensity, dfg != null ? dfg.width : 0f, 0f));
            m_AppliedIntensity = intensity;
            m_LastPrebakedDfg = prebakedDfgLut;
        }

        static void ClearGlobals()
        {
            Shader.SetGlobalTexture(EnvMapId, null);
            Shader.SetGlobalTexture(DfgLutId, null);
            Shader.SetGlobalVectorArray(ShId, new Vector4[9]);
            Shader.SetGlobalVector(EnvParamsId, Vector4.zero);
        }

        void ReleaseResources()
        {
            DestroyResource(m_CaptureMaterial);
            m_CaptureMaterial = null;
            DestroyResource(m_PrefilterMaterial);
            m_PrefilterMaterial = null;
            ReleaseTexture(ref m_CaptureTexture);
            ReleaseTexture(ref m_PrefilterTexture);
            // s_SharedDfgLut 为静态共享缓存，不在组件禁用时销毁
        }

        static void ReleaseTexture(ref RenderTexture texture)
        {
            if (texture == null)
                return;
            texture.Release();
            DestroyResource(texture);
            texture = null;
        }

        static void DestroyResource(Object obj)
        {
            if (obj == null)
                return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }
    }
}
