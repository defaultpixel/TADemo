#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MiniMaxPBR.EditorTools
{
    /// <summary>
    /// 一键生成 PBR 基础模型展示场景：粗糙度 × 金属度球阵、常见材质球、基础几何体、
    /// 主光 + 点光 + 聚光、摄影棚环境与后处理体积。
    /// 菜单：MiniMax PBR / Build Showcase Scene
    /// </summary>
    public class MiniMaxPBRShowcaseBuilder
    {
        const string RootFolder = "Assets/Study/DeepSeekGames/MiniMax_PBR";
        const string ScenesFolder = RootFolder + "/Scenes";
        const string MaterialsFolder = RootFolder + "/Materials";
        const string ScenePath = ScenesFolder + "/MiniMaxPBR_Showcase.unity";
        const string VolumeProfilePath = RootFolder + "/MiniMaxPBR_VolumeProfile.asset";
        const string SkyMaterialPath = MaterialsFolder + "/StudioSky.mat";

        Shader s_SurfaceShader;
        Shader s_SkyShader;

        [MenuItem("MiniMax PBR/Build Showcase Scene", priority = 100)]
        public static void BuildShowcaseScene()
        {
            new MiniMaxPBRShowcaseBuilder().Build();
        }

        void Build()
        {
            s_SurfaceShader = Shader.Find("MiniMax/PBR/Surface");
            s_SkyShader = Shader.Find("MiniMax/PBR/StudioSky");
            if (s_SurfaceShader == null || s_SkyShader == null)
            {
                Debug.LogError("[MiniMax PBR] 找不到 MiniMax/PBR/Surface 或 MiniMax/PBR/StudioSky 着色器，请等脚本编译完成后再运行。");
                return;
            }

            // 批处理（-batchmode）下不能弹窗：有未保存改动时直接返回，由调用方先保存
            if (!Application.isBatchMode &&
                EditorSceneManager.GetActiveScene().isDirty &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            EnsureFolder(ScenesFolder);
            EnsureFolder(MaterialsFolder);

            Material skyMaterial = CreateSkyMaterial();
            VolumeProfile volumeProfile = CreateVolumeProfile();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---------------- 环境 ----------------
            var environmentObject = new GameObject("MiniMax PBR Environment");
            var environment = environmentObject.AddComponent<MiniMaxPBREnvironment>();
            environment.source = MiniMaxPBREnvSource.Studio;
            environment.intensity = 1f;
            environment.captureShader = Shader.Find("MiniMax/PBR/EnvCapture");
            environment.prefilterShader = Shader.Find("MiniMax/PBR/EnvPrefilter");

            RenderSettings.skybox = skyMaterial;
            // 表面着色器不使用 Unity 的环境光；这里设成三色环境，避免 Unity 为天空盒额外烘焙环境探针
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.05f, 0.05f, 0.055f);
            RenderSettings.ambientEquatorColor = new Color(0.04f, 0.04f, 0.045f);
            RenderSettings.ambientGroundColor = new Color(0.02f, 0.02f, 0.02f);
            RenderSettings.fog = false;

            // ---------------- 地面 ----------------
            Transform groundGroup = new GameObject("Ground").transform;
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground Plane";
            ground.transform.SetParent(groundGroup);
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            ground.GetComponent<MeshRenderer>().sharedMaterial =
                CreateMaterial("Ground", new Color(0.22f, 0.22f, 0.24f), 0f, 0.55f);

            // ---------------- 粗糙度 × 金属度球阵 ----------------
            float[] roughnessColumns = { 0.05f, 0.15f, 0.30f, 0.45f, 0.60f, 0.75f, 0.90f, 1.00f };
            const float columnSpacing = 1.3f;
            const float rowSpacing = 2.2f;
            float x0 = -columnSpacing * (roughnessColumns.Length - 1) * 0.5f;

            var gridRows = new[]
            {
                new GridRow("Dielectric", new Color(0.04f, 0.20f, 0.70f), 0f),
                new GridRow("HalfMetal", new Color(0.80f, 0.80f, 0.80f), 0.5f),
                new GridRow("Metal", new Color(1.00f, 0.766f, 0.336f), 1f)
            };

            Transform gridGroup = new GameObject("Roughness x Metallic Grid").transform;
            for (int r = 0; r < gridRows.Length; r++)
            {
                for (int c = 0; c < roughnessColumns.Length; c++)
                {
                    GridRow row = gridRows[r];
                    float roughness = roughnessColumns[c];
                    string label = row.Name + " R" + roughness.ToString("0.00");
                    Material material = CreateMaterial("Grid_" + row.Name + "_R" + roughness.ToString("0.00"),
                        row.BaseColor, row.Metallic, roughness);
                    CreatePrimitive(PrimitiveType.Sphere, "Sphere " + label,
                        new Vector3(x0 + c * columnSpacing, 0.5f, r * rowSpacing), material, gridGroup);
                }
            }

            // ---------------- 常见材质 ----------------
            var samples = new[]
            {
                new MaterialSample("Gold", new Color(1.000f, 0.766f, 0.336f), 1f, 0.25f),
                new MaterialSample("Copper", new Color(0.955f, 0.638f, 0.538f), 1f, 0.30f),
                new MaterialSample("Silver", new Color(0.972f, 0.960f, 0.915f), 1f, 0.15f),
                new MaterialSample("Aluminum", new Color(0.913f, 0.922f, 0.924f), 1f, 0.40f),
                new MaterialSample("Iron", new Color(0.560f, 0.570f, 0.580f), 1f, 0.50f),
                new MaterialSample("Titanium", new Color(0.542f, 0.497f, 0.449f), 1f, 0.35f),
                new MaterialSample("Plastic", new Color(0.800f, 0.800f, 0.800f), 0f, 0.35f),
                new MaterialSample("Rubber", new Color(0.030f, 0.030f, 0.030f), 0f, 0.85f)
            };

            Transform sampleGroup = new GameObject("Material Samples").transform;
            float sampleRowZ = gridRows.Length * rowSpacing;
            for (int i = 0; i < samples.Length; i++)
            {
                MaterialSample sample = samples[i];
                Material material = CreateMaterial("Sample_" + sample.Name, sample.BaseColor, sample.Metallic, sample.Roughness);
                CreatePrimitive(PrimitiveType.Sphere, "Sphere " + sample.Name,
                    new Vector3(x0 + i * columnSpacing, 0.5f, sampleRowZ), material, sampleGroup);
            }

            // ---------------- 基础几何体 ----------------
            Transform primitiveGroup = new GameObject("Primitives").transform;
            float primitiveRowZ = sampleRowZ + rowSpacing;
            CreatePrimitive(PrimitiveType.Capsule, "Capsule Copper",
                new Vector3(-3.9f, 1.0f, primitiveRowZ), CreateMaterial("Prim_Copper", samples[1].BaseColor, 1f, 0.30f), primitiveGroup);
            CreatePrimitive(PrimitiveType.Cube, "Cube Aluminum",
                new Vector3(-1.3f, 0.5f, primitiveRowZ), CreateMaterial("Prim_Aluminum", samples[3].BaseColor, 1f, 0.35f), primitiveGroup);
            CreatePrimitive(PrimitiveType.Cylinder, "Cylinder Red Plastic",
                new Vector3(1.3f, 1.0f, primitiveRowZ), CreateMaterial("Prim_RedPlastic", new Color(0.60f, 0.05f, 0.04f), 0f, 0.30f), primitiveGroup);

            Material emissive = CreateMaterial("Prim_Emissive", Color.black, 0f, 0.4f);
            emissive.SetColor("_EmissionColor", new Color(4.0f, 2.4f, 1.1f, 1f));
            EditorUtility.SetDirty(emissive);
            CreatePrimitive(PrimitiveType.Sphere, "Sphere Emissive",
                new Vector3(3.9f, 0.5f, primitiveRowZ), emissive, primitiveGroup);

            // ---------------- 灯光 ----------------
            Transform lightGroup = new GameObject("Lights").transform;

            // 主光方向与摄影棚天空里的主柔光箱一致（高光与反射里的柔光箱位置对得上）
            Vector3 keyToLight = new Vector3(0.55f, 0.62f, -0.56f).normalized;
            Light keyLight = CreateDirectionalLight("Key Light", -keyToLight, new Color(1f, 0.95f, 0.88f), 3.5f);
            keyLight.transform.SetParent(lightGroup);

            Light warmPoint = CreatePointLight("Warm Point Light", new Vector3(-7.0f, 2.2f, 1.2f), new Color(1f, 0.72f, 0.45f), 16f, 10f);
            warmPoint.transform.SetParent(lightGroup);

            Light coolPoint = CreatePointLight("Cool Point Light", new Vector3(7.0f, 2.2f, 4.5f), new Color(0.45f, 0.68f, 1f), 14f, 10f);
            coolPoint.transform.SetParent(lightGroup);

            Light spot = CreateSpotLight("Spot Light", new Vector3(0f, 7f, primitiveRowZ - 3.3f),
                new Vector3(0f, 0f, primitiveRowZ), Color.white, 40f, 14f, 55f);
            spot.transform.SetParent(lightGroup);

            // ---------------- 相机 ----------------
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.fieldOfView = 50f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 300f;
            camera.allowHDR = true;
            cameraObject.transform.position = new Vector3(0f, 10.5f, -8.5f);
            cameraObject.transform.rotation = Quaternion.LookRotation(
                (new Vector3(0f, 0.3f, 4.0f) - cameraObject.transform.position).normalized, Vector3.up);
            UniversalAdditionalCameraData cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraObject.AddComponent<AudioListener>();

            // ---------------- 后处理体积 ----------------
            var volumeObject = new GameObject("Global Volume");
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = volumeProfile;

            // ---------------- 保存 ----------------
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                Debug.LogError("[MiniMax PBR] 场景保存失败：" + ScenePath);
                return;
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MiniMax PBR] 展示场景已生成：" + ScenePath);
        }

        struct GridRow
        {
            public readonly string Name;
            public readonly Color BaseColor;
            public readonly float Metallic;

            public GridRow(string name, Color baseColor, float metallic)
            {
                Name = name;
                BaseColor = baseColor;
                Metallic = metallic;
            }
        }

        struct MaterialSample
        {
            public readonly string Name;
            public readonly Color BaseColor;
            public readonly float Metallic;
            public readonly float Roughness;

            public MaterialSample(string name, Color baseColor, float metallic, float roughness)
            {
                Name = name;
                BaseColor = baseColor;
                Metallic = metallic;
                Roughness = roughness;
            }
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string leaf = Path.GetFileName(path);
            if (!AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        Material CreateMaterial(string name, Color baseColor, float metallic, float roughness)
        {
            string path = MaterialsFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(s_SurfaceShader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", baseColor);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Roughness", roughness);
            material.SetFloat("_Reflectance", 0.5f);
            material.SetFloat("_DebugMode", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        Material CreateSkyMaterial()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(SkyMaterialPath);
            if (material == null)
            {
                material = new Material(s_SkyShader);
                AssetDatabase.CreateAsset(material, SkyMaterialPath);
            }
            material.SetFloat("_Intensity", 1f);
            EditorUtility.SetDirty(material);
            return material;
        }

        static VolumeProfile CreateVolumeProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            bool isNew = profile == null;
            if (isNew)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            Tonemapping tonemapping;
            if (!profile.TryGet(out tonemapping))
                tonemapping = RegisterComponent(profile, profile.Add<Tonemapping>(true));
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = TonemappingMode.Neutral;

            // URP 建立颜色查找表时要求栈里有 ColorAdjustments（不覆盖任何参数也可以）
            ColorAdjustments colorAdjustments;
            if (!profile.TryGet(out colorAdjustments))
                RegisterComponent(profile, profile.Add<ColorAdjustments>(true));

            Bloom bloom;
            if (!profile.TryGet(out bloom))
                bloom = RegisterComponent(profile, profile.Add<Bloom>(true));
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.12f;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.2f;

            EditorUtility.SetDirty(profile);
            return profile;
        }

        static T RegisterComponent<T>(VolumeProfile profile, T component) where T : VolumeComponent
        {
            if (component != null && AssetDatabase.Contains(profile))
                AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        static GameObject CreatePrimitive(PrimitiveType type, string name, Vector3 position, Material material, Transform parent)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = position;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        static Light CreateDirectionalLight(string name, Vector3 forward, Color color, float intensity)
        {
            var go = new GameObject(name);
            Light light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 1f;
            go.transform.rotation = Quaternion.LookRotation(forward.normalized, Vector3.up);
            return light;
        }

        static Light CreatePointLight(string name, Vector3 position, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            go.transform.position = position;
            return light;
        }

        static Light CreateSpotLight(string name, Vector3 position, Vector3 target, Color color, float intensity, float range, float angle)
        {
            var go = new GameObject(name);
            Light light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * 0.6f;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 1f;
            go.transform.position = position;
            go.transform.rotation = Quaternion.LookRotation((target - position).normalized, Vector3.up);
            return light;
        }

        // =====================================================================
        // 其它着色模型的展示场景（Unlit / Subsurface / Cloth / SpecularGlossiness）
        // 共用同一套环境、地面、灯光、相机与后处理体积，只有场景内容与材质不同。
        // =====================================================================

        const string ModelsFolder = RootFolder + "/Models";

        VolumeProfile m_VolumeProfile;

        [MenuItem("MiniMax PBR/Build Unlit Showcase", priority = 110)]
        public static void BuildUnlitShowcase() { new MiniMaxPBRShowcaseBuilder().BuildUnlit(); }

        [MenuItem("MiniMax PBR/Build Subsurface Showcase", priority = 111)]
        public static void BuildSubsurfaceShowcase() { new MiniMaxPBRShowcaseBuilder().BuildSubsurface(); }

        [MenuItem("MiniMax PBR/Build Cloth Showcase", priority = 112)]
        public static void BuildClothShowcase() { new MiniMaxPBRShowcaseBuilder().BuildCloth(); }

        [MenuItem("MiniMax PBR/Build Specular Glossiness Showcase", priority = 113)]
        public static void BuildSpecularGlossinessShowcase() { new MiniMaxPBRShowcaseBuilder().BuildSpecularGlossiness(); }

        [MenuItem("MiniMax PBR/Build Anisotropy Showcase", priority = 114)]
        public static void BuildAnisotropyShowcase() { new MiniMaxPBRShowcaseBuilder().BuildAnisotropy(); }

        [MenuItem("MiniMax PBR/Build All Model Showcases", priority = 120)]
        public static void BuildAllModelShowcases()
        {
            var builder = new MiniMaxPBRShowcaseBuilder();
            builder.BuildUnlit();
            builder.BuildSubsurface();
            builder.BuildCloth();
            builder.BuildSpecularGlossiness();
            builder.BuildAnisotropy();
        }

        // ---------------- Unlit ----------------
        void BuildUnlit()
        {
            Shader unlit = Shader.Find("MiniMax/PBR/Unlit");
            if (unlit == null) { Debug.LogError("[MiniMax PBR] 找不到 MiniMax/PBR/Unlit 着色器。"); return; }
            if (!BeginModelScene()) return;

            Transform group = new GameObject("Unlit Objects").transform;

            // 纯基色：finalColor = baseColor
            var colors = new (string Name, Color Color)[]
            {
                ("Red", new Color(0.80f, 0.10f, 0.10f)),
                ("Green", new Color(0.10f, 0.70f, 0.20f)),
                ("Blue", new Color(0.10f, 0.30f, 0.90f)),
                ("Yellow", new Color(0.90f, 0.80f, 0.10f)),
                ("White", new Color(0.90f, 0.90f, 0.90f)),
                ("Black", new Color(0.02f, 0.02f, 0.02f))
            };
            for (int i = 0; i < colors.Length; i++)
            {
                (string name, Color color) = colors[i];
                Material material = CreateModelMaterial(unlit, "Unlit_" + name, m => SetupUnlit(m, color, Color.black, false));
                CreatePrimitive(PrimitiveType.Sphere, "Sphere " + name,
                    new Vector3(-3.25f + i * 1.3f, 0.5f, 0f), material, group);
            }

            // 基色 + 自发光：finalColor = baseColor + emissive
            var emissive = new (string Name, Color Base, Color Emission)[]
            {
                ("Warm", new Color(0.05f, 0.03f, 0.02f), new Color(4.0f, 2.4f, 1.1f, 1f)),
                ("Cool", new Color(0.02f, 0.03f, 0.05f), new Color(0.6f, 1.6f, 4.0f, 1f)),
                ("Green", new Color(0.02f, 0.05f, 0.02f), new Color(0.4f, 3.0f, 0.8f, 1f)),
                ("Mixed", new Color(0.60f, 0.20f, 0.10f), new Color(1.2f, 0.4f, 0.2f, 1f))
            };
            for (int i = 0; i < emissive.Length; i++)
            {
                (string name, Color baseColor, Color emission) = emissive[i];
                Material material = CreateModelMaterial(unlit, "Unlit_Emissive_" + name,
                    m => SetupUnlit(m, baseColor, emission, false));
                CreatePrimitive(PrimitiveType.Sphere, "Sphere Emissive " + name,
                    new Vector3(-1.95f + i * 1.3f, 0.5f, 2.2f), material, group);
            }

            // Filament 的模型文件（assets/models）
            Material cubeMaterial = CreateModelMaterial(unlit, "Unlit_RoundedCube",
                m => SetupUnlit(m, new Color(0.35f, 0.55f, 0.85f), Color.black, false));
            CreateModel("rounded_cube", "Rounded Cube (unlit)", new Vector3(-3.2f, 0.5f, 4.4f),
                new Vector3(0f, 25f, 0f), 0.5f, group, cubeMaterial);

            Material torusMaterial = CreateModelMaterial(unlit, "Unlit_Torus",
                m => SetupUnlit(m, new Color(0.90f, 0.55f, 0.15f), Color.black, false));
            CreateModel("torus", "Torus (unlit)", new Vector3(-1.3f, 1.25f, 4.4f),
                new Vector3(0f, 20f, 0f), 0.5f, group, torusMaterial);

            // AR 风格的"隐形阴影平面"：shadowMultiplier + 透明混合
            Material table = CreateMaterial("Unlit_Table", new Color(0.55f, 0.55f, 0.58f), 0f, 0.6f);
            GameObject tableObject = CreatePrimitive(PrimitiveType.Cube, "Table",
                new Vector3(3.4f, 0.15f, 4.6f), table, group);
            tableObject.transform.localScale = new Vector3(3f, 0.3f, 3f);

            Material shadowPlane = CreateModelMaterial(unlit, "Unlit_ShadowPlane", m =>
            {
                SetupUnlit(m, new Color(0f, 0f, 0f, 0.7f), Color.black, true);
                m.SetFloat("_SrcBlend", (float)BlendMode.One);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.renderQueue = (int)RenderQueue.Transparent;
            });
            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Shadow Catcher Plane";
            plane.transform.SetParent(group);
            plane.transform.position = new Vector3(3.4f, 0.31f, 4.6f);
            plane.transform.localScale = new Vector3(0.3f, 1f, 0.3f);
            MeshRenderer planeRenderer = plane.GetComponent<MeshRenderer>();
            planeRenderer.sharedMaterial = shadowPlane;
            planeRenderer.shadowCastingMode = ShadowCastingMode.Off;

            Material caster = CreateMaterial("Unlit_Caster", new Color(0.80f, 0.20f, 0.15f), 0f, 0.35f);
            CreatePrimitive(PrimitiveType.Sphere, "Shadow Caster",
                new Vector3(3.4f, 1.5f, 4.6f), caster, group);

            FinishModelScene("MiniMaxPBR_Showcase_Unlit.unity",
                new Vector3(0f, 9.5f, -8.0f), new Vector3(0f, 0.4f, 2.8f));
        }

        static void SetupUnlit(Material material, Color baseColor, Color emission, bool shadowMultiplier)
        {
            material.SetColor("_BaseColor", baseColor);
            material.SetColor("_EmissionColor", emission);
            material.SetFloat("_ShadowMultiplier", shadowMultiplier ? 1f : 0f);
            material.SetFloat("_ShadowStrength", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.Zero);
            material.SetFloat("_ZWrite", 1f);
            material.SetFloat("_Cull", (float)CullMode.Back);
            material.SetFloat("_DebugMode", 0f);
            material.renderQueue = (int)RenderQueue.Geometry;
        }

        // ---------------- Subsurface ----------------
        void BuildSubsurface()
        {
            Shader subsurface = Shader.Find("MiniMax/PBR/Subsurface");
            if (subsurface == null) { Debug.LogError("[MiniMax PBR] 找不到 MiniMax/PBR/Subsurface 着色器。"); return; }
            if (!BeginModelScene()) return;

            Transform group = new GameObject("Subsurface Objects").transform;
            Color skinBase = new Color(0.90f, 0.62f, 0.52f);
            Color skinScatter = new Color(1.00f, 0.35f, 0.25f);

            // 厚度：thickness 越大，背光透过来的光越少
            float[] thickness = { 0.00f, 0.20f, 0.40f, 0.60f, 0.80f, 1.00f };
            for (int i = 0; i < thickness.Length; i++)
            {
                float value = thickness[i];
                Material material = CreateModelMaterial(subsurface, "SSS_Thickness_" + value.ToString("0.00"), m =>
                    SetupSubsurface(m, skinBase, 0f, 0.5f, 0.5f, value, 12.234f, skinScatter));
                CreatePrimitive(PrimitiveType.Sphere, "Sphere Thickness " + value.ToString("0.00"),
                    new Vector3(-3.25f + i * 1.3f, 0.5f, 0f), material, group);
            }

            // 散射功率：subsurfacePower 越大，前向散射的波瓣越窄
            float[] powers = { 1f, 4f, 8f, 12.234f, 24f, 48f };
            for (int i = 0; i < powers.Length; i++)
            {
                float value = powers[i];
                Material material = CreateModelMaterial(subsurface, "SSS_Power_" + value.ToString("0.0"), m =>
                    SetupSubsurface(m, skinBase, 0f, 0.5f, 0.5f, 0.5f, value, skinScatter));
                CreatePrimitive(PrimitiveType.Sphere, "Sphere Power " + value.ToString("0.0"),
                    new Vector3(-3.25f + i * 1.3f, 0.5f, 2.2f), material, group);
            }

            // 散射颜色
            var scatterColors = new (string Name, Color Color)[]
            {
                ("White", new Color(1.00f, 1.00f, 1.00f)),
                ("Red", new Color(1.00f, 0.15f, 0.10f)),
                ("Green", new Color(0.15f, 1.00f, 0.25f)),
                ("Blue", new Color(0.20f, 0.35f, 1.00f))
            };
            for (int i = 0; i < scatterColors.Length; i++)
            {
                (string name, Color color) = scatterColors[i];
                Material material = CreateModelMaterial(subsurface, "SSS_Color_" + name, m =>
                    SetupSubsurface(m, skinBase, 0f, 0.5f, 0.5f, 0.4f, 12.234f, color));
                CreatePrimitive(PrimitiveType.Sphere, "Sphere Scatter " + name,
                    new Vector3(-3.25f + i * 1.3f, 0.5f, 4.4f), material, group);
            }

            Material cubeMaterial = CreateModelMaterial(subsurface, "SSS_RoundedCube", m =>
                SetupSubsurface(m, new Color(0.85f, 0.80f, 0.70f), 0f, 0.45f, 0.5f, 0.35f, 12.234f, new Color(1f, 0.5f, 0.3f)));
            CreateModel("rounded_cube", "Rounded Cube (subsurface)", new Vector3(2.1f, 0.5f, 4.4f),
                new Vector3(0f, 25f, 0f), 0.5f, group, cubeMaterial);

            Material torusMaterial = CreateModelMaterial(subsurface, "SSS_Torus", m =>
                SetupSubsurface(m, new Color(0.60f, 0.85f, 0.70f), 0f, 0.45f, 0.5f, 0.35f, 12.234f, new Color(0.3f, 1f, 0.4f)));
            CreateModel("torus", "Torus (subsurface)", new Vector3(3.7f, 1.25f, 4.4f),
                new Vector3(0f, 20f, 0f), 0.5f, group, torusMaterial);

            // 背后加一盏点光，让透射项（不乘 NoL 的那部分）显出来
            Light backLight = CreatePointLight("Back Light", new Vector3(0f, 1.2f, 7.2f), new Color(1f, 0.85f, 0.7f), 30f, 12f);
            backLight.transform.SetParent(GameObject.Find("Lights").transform);

            FinishModelScene("MiniMaxPBR_Showcase_Subsurface.unity",
                new Vector3(0f, 9.5f, -8.0f), new Vector3(0f, 0.4f, 2.8f));
        }

        static void SetupSubsurface(Material material, Color baseColor, float metallic, float roughness,
            float reflectance, float thickness, float subsurfacePower, Color subsurfaceColor)
        {
            material.SetColor("_BaseColor", baseColor);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Roughness", roughness);
            material.SetFloat("_Reflectance", reflectance);
            material.SetFloat("_Thickness", thickness);
            material.SetFloat("_SubsurfacePower", subsurfacePower);
            material.SetColor("_SubsurfaceColor", subsurfaceColor);
            material.SetColor("_EmissionColor", Color.black);
            material.SetFloat("_NormalScale", 1f);
            material.SetFloat("_DebugMode", 0f);
        }

        // ---------------- Cloth ----------------
        void BuildCloth()
        {
            Shader cloth = Shader.Find("MiniMax/PBR/Cloth");
            if (cloth == null) { Debug.LogError("[MiniMax PBR] 找不到 MiniMax/PBR/Cloth 着色器。"); return; }
            if (!BeginModelScene()) return;

            Transform group = new GameObject("Cloth Objects").transform;
            Color fabric = new Color(0.45f, 0.10f, 0.12f);

            // 粗糙度
            float[] roughness = { 0.20f, 0.40f, 0.60f, 0.80f, 1.00f };
            for (int i = 0; i < roughness.Length; i++)
            {
                float value = roughness[i];
                Material material = CreateModelMaterial(cloth, "Cloth_Roughness_" + value.ToString("0.00"), m =>
                    SetupCloth(m, fabric, value, Color.white, false, Color.black, false));
                CreatePrimitive(PrimitiveType.Sphere, "Sphere Roughness " + value.ToString("0.00"),
                    new Vector3(-2.6f + i * 1.3f, 0.5f, 0f), material, group);
            }

            // 光泽颜色强度（f0 = sheenColor）
            float[] sheen = { 0.00f, 0.25f, 0.50f, 0.75f, 1.00f };
            for (int i = 0; i < sheen.Length; i++)
            {
                float value = sheen[i];
                Material material = CreateModelMaterial(cloth, "Cloth_Sheen_" + value.ToString("0.00"), m =>
                    SetupCloth(m, fabric, 0.6f, new Color(value, value, value), false, Color.black, false));
                CreatePrimitive(PrimitiveType.Sphere, "Sphere Sheen " + value.ToString("0.00"),
                    new Vector3(-2.6f + i * 1.3f, 0.5f, 2.2f), material, group);
            }

            // subsurfaceColor：开启时用环绕漫反射，关闭时是纯 Lambert
            var scatter = new (string Name, bool Enabled, Color Color)[]
            {
                ("Off", false, Color.black),
                ("On_Black", true, Color.black),
                ("On_Warm", true, new Color(0.60f, 0.25f, 0.10f)),
                ("On_White", true, Color.white)
            };
            for (int i = 0; i < scatter.Length; i++)
            {
                (string name, bool enabled, Color color) = scatter[i];
                Material material = CreateModelMaterial(cloth, "Cloth_Subsurface_" + name, m =>
                    SetupCloth(m, fabric, 0.6f, Color.white, enabled, color, false));
                CreatePrimitive(PrimitiveType.Sphere, "Sphere Subsurface " + name,
                    new Vector3(-2.6f + i * 1.3f, 0.5f, 4.4f), material, group);
            }

            // Filament 的布料模型：一张搭在材质球上的布
            Material clothPlane = CreateModelMaterial(cloth, "Cloth_Plane", m =>
                SetupCloth(m, new Color(0.55f, 0.12f, 0.14f), 0.7f, new Color(0.9f, 0.9f, 0.9f), true,
                    new Color(0.5f, 0.2f, 0.1f), true));
            Material clothSphere = CreateModelMaterial(cloth, "Cloth_Sphere", m =>
                SetupCloth(m, new Color(0.30f, 0.32f, 0.38f), 0.5f, new Color(0.8f, 0.8f, 0.8f), false, Color.black, false));
            CreateModel("cloth", "Filament Cloth Model", new Vector3(0f, 1.2f, 8.2f),
                Vector3.zero, 1f, group, renderer =>
                    (renderer.name + "|" + (renderer.GetComponent<MeshFilter>()?.sharedMesh?.name ?? string.Empty))
                        .IndexOf("Cloth", StringComparison.OrdinalIgnoreCase) >= 0 ? clothPlane : clothSphere);

            FinishModelScene("MiniMaxPBR_Showcase_Cloth.unity",
                new Vector3(0f, 10.5f, -8.5f), new Vector3(0f, 0.4f, 4.2f));
        }

        static void SetupCloth(Material material, Color baseColor, float roughness, Color sheenColor,
            bool subsurface, Color subsurfaceColor, bool doubleSided)
        {
            material.SetColor("_BaseColor", baseColor);
            material.SetFloat("_Roughness", roughness);
            material.SetColor("_SheenColor", sheenColor);
            material.SetColor("_SubsurfaceColor", subsurfaceColor);
            material.SetFloat("_ClothSubsurface", subsurface ? 1f : 0f);
            if (subsurface) material.EnableKeyword("_CLOTH_SUBSURFACE");
            else material.DisableKeyword("_CLOTH_SUBSURFACE");
            material.SetColor("_EmissionColor", Color.black);
            material.SetFloat("_NormalScale", 1f);
            material.SetFloat("_Cull", (float)(doubleSided ? CullMode.Off : CullMode.Back));
            material.SetFloat("_DebugMode", 0f);
        }

        // ---------------- SpecularGlossiness ----------------
        void BuildSpecularGlossiness()
        {
            Shader specGloss = Shader.Find("MiniMax/PBR/SpecularGlossiness");
            if (specGloss == null) { Debug.LogError("[MiniMax PBR] 找不到 MiniMax/PBR/SpecularGlossiness 着色器。"); return; }
            if (!BeginModelScene()) return;

            Transform group = new GameObject("SpecularGlossiness Objects").transform;
            float[] glossiness = { 0.05f, 0.20f, 0.40f, 0.60f, 0.80f, 1.00f };

            // 电介质：specularColor = 0.04
            for (int i = 0; i < glossiness.Length; i++)
            {
                float value = glossiness[i];
                Material material = CreateModelMaterial(specGloss, "SpecGloss_Dielectric_G" + value.ToString("0.00"), m =>
                    SetupSpecGloss(m, new Color(0.04f, 0.20f, 0.70f), new Color(0.04f, 0.04f, 0.04f), value));
                CreatePrimitive(PrimitiveType.Sphere, "Sphere Dielectric G" + value.ToString("0.00"),
                    new Vector3(-3.25f + i * 1.3f, 0.5f, 0f), material, group);
            }

            // 金属：specularColor 决定 f0，max3(specularColor) 当作金属度
            for (int i = 0; i < glossiness.Length; i++)
            {
                float value = glossiness[i];
                Material material = CreateModelMaterial(specGloss, "SpecGloss_Gold_G" + value.ToString("0.00"), m =>
                    SetupSpecGloss(m, Color.black, new Color(1.00f, 0.766f, 0.336f), value));
                CreatePrimitive(PrimitiveType.Sphere, "Sphere Gold G" + value.ToString("0.00"),
                    new Vector3(-3.25f + i * 1.3f, 0.5f, 2.2f), material, group);
            }

            // 与标准模型的等价性：specularColor = 0.04、baseColor = 1、glossiness = 0.6
            //   ≡ 标准模型 baseColor = 0.96、metallic = 0、reflectance = 0.5、roughness = 0.4
            Material equivalent = CreateModelMaterial(specGloss, "SpecGloss_Equivalent", m =>
                SetupSpecGloss(m, Color.white, new Color(0.04f, 0.04f, 0.04f), 0.6f));
            CreatePrimitive(PrimitiveType.Sphere, "Sphere SpecGloss (equivalent)",
                new Vector3(-3.25f, 0.5f, 4.4f), equivalent, group);

            Material standardEquivalent = CreateMaterial("SpecGloss_StandardEquivalent",
                new Color(0.96f, 0.96f, 0.96f), 0f, 0.4f);
            CreatePrimitive(PrimitiveType.Sphere, "Sphere Standard (equivalent)",
                new Vector3(-1.95f, 0.5f, 4.4f), standardEquivalent, group);

            Material torusMaterial = CreateModelMaterial(specGloss, "SpecGloss_Torus", m =>
                SetupSpecGloss(m, new Color(0.75f, 0.10f, 0.10f), new Color(0.08f, 0.08f, 0.08f), 0.85f));
            CreateModel("torus", "Torus (specular glossiness)", new Vector3(0.6f, 1.25f, 4.4f),
                new Vector3(0f, 20f, 0f), 0.5f, group, torusMaterial);

            Material cubeMaterial = CreateModelMaterial(specGloss, "SpecGloss_RoundedCube", m =>
                SetupSpecGloss(m, Color.black, new Color(0.955f, 0.638f, 0.538f), 0.7f));
            CreateModel("rounded_cube", "Rounded Cube (specular glossiness)", new Vector3(3.2f, 0.5f, 4.4f),
                new Vector3(0f, 25f, 0f), 0.5f, group, cubeMaterial);

            FinishModelScene("MiniMaxPBR_Showcase_SpecularGlossiness.unity",
                new Vector3(0f, 9.5f, -8.0f), new Vector3(0f, 0.4f, 2.8f));
        }

        static void SetupSpecGloss(Material material, Color baseColor, Color specularColor, float glossiness)
        {
            material.SetColor("_BaseColor", baseColor);
            material.SetColor("_SpecularColor", specularColor);
            material.SetFloat("_Glossiness", glossiness);
            material.SetColor("_EmissionColor", Color.black);
            material.SetFloat("_NormalScale", 1f);
            material.SetFloat("_DebugMode", 0f);
        }

        // ---------------- Anisotropy ----------------
        void BuildAnisotropy()
        {
            Shader anisotropy = Shader.Find("MiniMax/PBR/Anisotropy");
            if (anisotropy == null) { Debug.LogError("[MiniMax PBR] 找不到 MiniMax/PBR/Anisotropy 着色器。"); return; }
            if (!BeginModelScene()) return;

            Transform group = new GameObject("Anisotropy Objects").transform;
            Color steel = new Color(0.75f, 0.77f, 0.80f);

            // 各向异性强度：> 0 时 at > ab，沿切线方向更粗糙（高光沿切线方向拉长）；< 0 时沿副切线方向更粗糙
            float[] strengths = { -1.00f, -0.60f, -0.20f, 0.00f, 0.20f, 0.60f, 1.00f };
            for (int i = 0; i < strengths.Length; i++)
            {
                float value = strengths[i];
                Material material = CreateModelMaterial(anisotropy, "Aniso_Strength_" + value.ToString("0.00"), m =>
                    SetupAnisotropy(m, steel, 1f, 0.35f, value, new Vector3(1f, 0f, 0f)));
                CreatePrimitive(PrimitiveType.Sphere, "Sphere Anisotropy " + value.ToString("0.00"),
                    new Vector3(-3.3f + i * 1.1f, 0.5f, 0f), material, group);
            }

            // 粗糙度：各向异性固定 0.7
            float[] roughness = { 0.15f, 0.30f, 0.45f, 0.60f };
            for (int i = 0; i < roughness.Length; i++)
            {
                float value = roughness[i];
                Material material = CreateModelMaterial(anisotropy, "Aniso_Roughness_" + value.ToString("0.00"), m =>
                    SetupAnisotropy(m, steel, 1f, value, 0.7f, new Vector3(1f, 0f, 0f)));
                CreatePrimitive(PrimitiveType.Sphere, "Sphere Roughness " + value.ToString("0.00"),
                    new Vector3(-3.25f + i * 1.3f, 0.5f, 2.2f), material, group);
            }

            // 与标准模型的等价性：anisotropy = 0 时应当与标准模型完全一致
            Material equivalent = CreateModelMaterial(anisotropy, "Aniso_Equivalent", m =>
                SetupAnisotropy(m, new Color(0.96f, 0.96f, 0.96f), 0f, 0.4f, 0f, new Vector3(1f, 0f, 0f)));
            CreatePrimitive(PrimitiveType.Sphere, "Sphere Anisotropy (equivalent)",
                new Vector3(1.95f, 0.5f, 2.2f), equivalent, group);

            Material standardEquivalent = CreateMaterial("Aniso_StandardEquivalent",
                new Color(0.96f, 0.96f, 0.96f), 0f, 0.4f);
            CreatePrimitive(PrimitiveType.Sphere, "Sphere Standard (equivalent)",
                new Vector3(3.25f, 0.5f, 2.2f), standardEquivalent, group);

            // 各向异性方向：在切线空间里绕法线旋转
            float[] angles = { 0f, 30f, 60f, 90f };
            for (int i = 0; i < angles.Length; i++)
            {
                float radians = angles[i] * Mathf.Deg2Rad;
                Vector3 direction = new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f);
                Material material = CreateModelMaterial(anisotropy, "Aniso_Direction_" + angles[i].ToString("0") + "deg", m =>
                    SetupAnisotropy(m, new Color(1.00f, 0.766f, 0.336f), 1f, 0.35f, 0.8f, direction));
                CreatePrimitive(PrimitiveType.Sphere, "Sphere Direction " + angles[i].ToString("0") + "deg",
                    new Vector3(-3.25f + i * 1.3f, 0.5f, 4.4f), material, group);
            }

            Material torusMaterial = CreateModelMaterial(anisotropy, "Aniso_Torus", m =>
                SetupAnisotropy(m, new Color(0.955f, 0.638f, 0.538f), 1f, 0.40f, 0.7f, new Vector3(1f, 0f, 0f)));
            CreateModel("torus", "Torus (anisotropy)", new Vector3(1.95f, 1.25f, 4.4f),
                new Vector3(0f, 20f, 0f), 0.5f, group, torusMaterial);

            Material cubeMaterial = CreateModelMaterial(anisotropy, "Aniso_RoundedCube", m =>
                SetupAnisotropy(m, steel, 1f, 0.45f, 0.6f, new Vector3(0f, 1f, 0f)));
            CreateModel("rounded_cube", "Rounded Cube (anisotropy)", new Vector3(3.25f, 0.5f, 4.4f),
                new Vector3(0f, 25f, 0f), 0.5f, group, cubeMaterial);

            FinishModelScene("MiniMaxPBR_Showcase_Anisotropy.unity",
                new Vector3(0f, 9.5f, -8.0f), new Vector3(0f, 0.4f, 2.8f));
        }

        static void SetupAnisotropy(Material material, Color baseColor, float metallic, float roughness,
            float anisotropy, Vector3 direction)
        {
            material.SetColor("_BaseColor", baseColor);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Roughness", roughness);
            material.SetFloat("_Reflectance", 0.5f);
            material.SetFloat("_Anisotropy", anisotropy);
            material.SetVector("_AnisotropyDirection", new Vector4(direction.x, direction.y, direction.z, 0f));
            material.SetColor("_EmissionColor", Color.black);
            material.SetFloat("_NormalScale", 1f);
            material.SetFloat("_DebugMode", 0f);
        }

        // ---------------- 共用部分 ----------------
        bool BeginModelScene()
        {
            s_SurfaceShader = Shader.Find("MiniMax/PBR/Surface");
            s_SkyShader = Shader.Find("MiniMax/PBR/StudioSky");
            if (s_SurfaceShader == null || s_SkyShader == null)
            {
                Debug.LogError("[MiniMax PBR] 找不到 MiniMax/PBR/Surface 或 MiniMax/PBR/StudioSky 着色器，请等脚本编译完成后再运行。");
                return false;
            }

            if (!Application.isBatchMode &&
                EditorSceneManager.GetActiveScene().isDirty &&
                !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return false;

            EnsureFolder(ScenesFolder);
            EnsureFolder(MaterialsFolder);
            EnsureFolder(ModelsFolder);

            Material skyMaterial = CreateSkyMaterial();
            m_VolumeProfile = CreateVolumeProfile();

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 环境
            var environmentObject = new GameObject("MiniMax PBR Environment");
            var environment = environmentObject.AddComponent<MiniMaxPBREnvironment>();
            environment.source = MiniMaxPBREnvSource.Studio;
            environment.intensity = 1f;
            environment.captureShader = Shader.Find("MiniMax/PBR/EnvCapture");
            environment.prefilterShader = Shader.Find("MiniMax/PBR/EnvPrefilter");

            RenderSettings.skybox = skyMaterial;
            // 表面着色器不使用 Unity 的环境光；这里设成三色环境，避免 Unity 为天空盒额外烘焙环境探针
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.05f, 0.05f, 0.055f);
            RenderSettings.ambientEquatorColor = new Color(0.04f, 0.04f, 0.045f);
            RenderSettings.ambientGroundColor = new Color(0.02f, 0.02f, 0.02f);
            RenderSettings.fog = false;

            // 地面
            Transform groundGroup = new GameObject("Ground").transform;
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground Plane";
            ground.transform.SetParent(groundGroup);
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(6f, 1f, 6f);
            ground.GetComponent<MeshRenderer>().sharedMaterial =
                CreateMaterial("Ground", new Color(0.22f, 0.22f, 0.24f), 0f, 0.55f);

            // 灯光
            Transform lightGroup = new GameObject("Lights").transform;
            Vector3 keyToLight = new Vector3(0.55f, 0.62f, -0.56f).normalized;
            Light keyLight = CreateDirectionalLight("Key Light", -keyToLight, new Color(1f, 0.95f, 0.88f), 3.5f);
            keyLight.transform.SetParent(lightGroup);
            Light warmPoint = CreatePointLight("Warm Point Light", new Vector3(-7.0f, 2.2f, 1.2f), new Color(1f, 0.72f, 0.45f), 16f, 10f);
            warmPoint.transform.SetParent(lightGroup);
            Light coolPoint = CreatePointLight("Cool Point Light", new Vector3(7.0f, 2.2f, 4.5f), new Color(0.45f, 0.68f, 1f), 14f, 10f);
            coolPoint.transform.SetParent(lightGroup);
            Light spot = CreateSpotLight("Spot Light", new Vector3(0f, 7f, 1.1f), new Vector3(0f, 0f, 4.4f), Color.white, 40f, 14f, 55f);
            spot.transform.SetParent(lightGroup);

            return true;
        }

        void FinishModelScene(string sceneFileName, Vector3 cameraPosition, Vector3 cameraTarget)
        {
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.fieldOfView = 50f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 300f;
            camera.allowHDR = true;
            cameraObject.transform.position = cameraPosition;
            cameraObject.transform.rotation = Quaternion.LookRotation((cameraTarget - cameraPosition).normalized, Vector3.up);
            UniversalAdditionalCameraData cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            cameraData.renderPostProcessing = true;
            cameraObject.AddComponent<AudioListener>();

            var volumeObject = new GameObject("Global Volume");
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = m_VolumeProfile;

            Scene scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            string path = ScenesFolder + "/" + sceneFileName;
            if (!EditorSceneManager.SaveScene(scene, path))
            {
                Debug.LogError("[MiniMax PBR] 场景保存失败：" + path);
                return;
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MiniMax PBR] 展示场景已生成：" + path);
        }

        Material CreateModelMaterial(Shader shader, string name, Action<Material> setup)
        {
            string path = MaterialsFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }
            setup(material);
            EditorUtility.SetDirty(material);
            return material;
        }

        GameObject CreateModel(string modelName, string objectName, Vector3 position, Vector3 eulerAngles,
            float scale, Transform parent, Material material)
        {
            string path = ModelsFolder + "/" + modelName + ".obj";
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                Debug.LogWarning("[MiniMax PBR] 找不到模型文件：" + path);
                return null;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            if (instance == null)
            {
                Debug.LogWarning("[MiniMax PBR] 模型实例化失败：" + path);
                return null;
            }

            instance.name = objectName;
            instance.transform.SetParent(parent);
            instance.transform.position = position;
            instance.transform.rotation = Quaternion.Euler(eulerAngles);
            instance.transform.localScale = Vector3.one * scale;

            foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                renderer.sharedMaterial = material;
                Debug.Log("[MiniMax PBR] 模型 " + modelName + " 的渲染器：" + renderer.name
                    + "（网格 " + (renderer.GetComponent<MeshFilter>()?.sharedMesh?.name ?? "null") + "）");
            }
            return instance;
        }

        GameObject CreateModel(string modelName, string objectName, Vector3 position, Vector3 eulerAngles,
            float scale, Transform parent, Func<MeshRenderer, Material> materialSelector)
        {
            string path = ModelsFolder + "/" + modelName + ".obj";
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null)
            {
                Debug.LogWarning("[MiniMax PBR] 找不到模型文件：" + path);
                return null;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            if (instance == null)
            {
                Debug.LogWarning("[MiniMax PBR] 模型实例化失败：" + path);
                return null;
            }

            instance.name = objectName;
            instance.transform.SetParent(parent);
            instance.transform.position = position;
            instance.transform.rotation = Quaternion.Euler(eulerAngles);
            instance.transform.localScale = Vector3.one * scale;

            foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material material = materialSelector(renderer);
                renderer.sharedMaterial = material;
                Debug.Log("[MiniMax PBR] 模型 " + modelName + " 的渲染器：" + renderer.name
                    + "（网格 " + (renderer.GetComponent<MeshFilter>()?.sharedMesh?.name ?? "null") + "）→ " + material.name);
            }
            return instance;
        }
    }
}
#endif
