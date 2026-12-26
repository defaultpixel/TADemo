using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GeminiGames.Shoal.Editor
{
    public static class ShoalSceneBuilder
    {
        const string RootDir = "Assets/Study/GeminiGames/Shoal";
        const string ManifestPath = RootDir + "/scene_manifest.json";
        const string MeshesDir = RootDir + "/Meshes";
        const string MatsDir = RootDir + "/Materials";
        const string ScenesDir = RootDir + "/Scenes";
        const string ScenePath = ScenesDir + "/Evening_Shoal.unity";
        const string ProfilePath = RootDir + "/Shoal_VolumeProfile.asset";

        [Serializable]
        class Manifest
        {
            public List<ActorEntry> actors;
        }

        [Serializable]
        class ActorEntry
        {
            public string label;
            public string @class;
            public string folder;
            public float[] location_cm;
            public float[] rotation_deg;
            public float[] scale;
            public bool hidden;
            public string mesh;
            public string[] materials;
            public bool cast_shadow;
            public bool hidden_in_scene_capture;
            public float fov;
            public float aspect;
            public float intensity;
            public float radius;
            public float[] color_rgb;
        }

        // Exact LH rotation UE (X=Fwd, Y=Right, Z=Up, cm) -> Unity (X=Right, Y=Up, Z=Fwd, m)
        // Verified empirically against SM_Buoys.fbx: det = +1, zero mirroring
        static Vector3 UePosToUnity(float[] cm)
        {
            return new Vector3(-cm[0] * 0.01f, cm[2] * 0.01f, cm[1] * 0.01f);
        }

        static Vector3 UeDirToUnity(float pitchDeg, float yawDeg)
        {
            float p = pitchDeg * Mathf.Deg2Rad;
            float y = yawDeg * Mathf.Deg2Rad;
            float cp = Mathf.Cos(p);
            Vector3 dirUE = new Vector3(cp * Mathf.Cos(y), cp * Mathf.Sin(y), Mathf.Sin(p));
            return new Vector3(-dirUE.x, dirUE.z, dirUE.y).normalized;
        }

        static float HorizontalToVerticalFov(float hFovDeg, float aspect)
        {
            float halfH = hFovDeg * 0.5f * Mathf.Deg2Rad;
            return 2f * Mathf.Atan(Mathf.Tan(halfH) / aspect) * Mathf.Rad2Deg;
        }

        static Material GetOrCreateMaterial(string matName, string shaderName, Action<Material> configure = null)
        {
            string path = $"{MatsDir}/{matName}.mat";
            var shader = Shader.Find(shaderName);
            if (shader == null)
                throw new Exception($"Shader not found: {shaderName}");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = matName };
                configure?.Invoke(mat);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
                configure?.Invoke(mat);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        static VolumeProfile CreateVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            // 移除旧的子资产，确保每次重建都把 VolumeComponent 真正持久化写入磁盘
            foreach (var obj in AssetDatabase.LoadAllAssetsAtPath(ProfilePath))
            {
                if (obj != profile && obj != null)
                    UnityEngine.Object.DestroyImmediate(obj, true);
            }
            profile.components.Clear();

            T AddComponentPersistent<T>() where T : VolumeComponent
            {
                var c = ScriptableObject.CreateInstance<T>();
                c.name = typeof(T).Name;
                c.active = true;
                AssetDatabase.AddObjectToAsset(c, profile);
                profile.components.Add(c);
                return c;
            }

            var tone = AddComponentPersistent<Tonemapping>();
            tone.mode.Override(TonemappingMode.ACES);

            var bloom = AddComponentPersistent<Bloom>();
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(0.52f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1.0f, 0.93f, 0.84f, 1.0f));

            var colorAdj = AddComponentPersistent<ColorAdjustments>();
            colorAdj.postExposure.Override(0.15f);
            colorAdj.contrast.Override(12f);
            colorAdj.saturation.Override(8f);

            var wb = AddComponentPersistent<WhiteBalance>();
            wb.temperature.Override(8f);
            wb.tint.Override(3f);

            var split = AddComponentPersistent<SplitToning>();
            split.shadows.Override(new Color(0.43f, 0.48f, 0.57f, 1.0f));
            split.highlights.Override(new Color(0.64f, 0.53f, 0.46f, 1.0f));
            split.balance.Override(10f);

            var vignette = AddComponentPersistent<Vignette>();
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.45f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        [MenuItem("Tools/Shoal/Build Evening_Shoal Scene")]
        public static string BuildScene()
        {
            Directory.CreateDirectory(MatsDir);
            Directory.CreateDirectory(ScenesDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
            if (manifest == null || manifest.actors == null || manifest.actors.Count == 0)
                throw new Exception("Failed to parse scene_manifest.json");

            // Create all 8 materials
            var matMap = new Dictionary<string, Material>
            {
                ["M_Patina"] = GetOrCreateMaterial("M_Patina", "Shoal/Patina", m => { m.SetFloat("_IsBuoyancy", 0f); m.SetFloat("_RoughnessScale", 1f); }),
                ["M_MooredHull"] = GetOrCreateMaterial("M_MooredHull", "Shoal/Patina", m => { m.SetFloat("_IsBuoyancy", 1f); m.SetFloat("_RoughnessScale", 1f); }),
                ["M_FloatingBuoy"] = GetOrCreateMaterial("M_FloatingBuoy", "Shoal/Patina", m => { m.SetFloat("_IsBuoyancy", 2f); m.SetFloat("_RoughnessScale", 1f); }),
                ["M_CoastalForest"] = GetOrCreateMaterial("M_CoastalForest", "Shoal/CoastalForest", m => { m.SetFloat("_Clip", 0.42f); }),
                ["M_Evening"] = GetOrCreateMaterial("M_DynamicSkybox", "Shoal/DynamicAtmosphere"),
                ["M_Seabed"] = GetOrCreateMaterial("M_Seabed", "Shoal/Seabed", m => { m.SetFloat("_Caustics", 1f); }),
                ["M_Shoal"] = GetOrCreateMaterial("M_Shoal", "Shoal/Ocean", m => { m.SetFloat("_Clarity", 1f); m.SetFloat("_Distortion", 1f); }),
                ["M_Time"] = GetOrCreateMaterial("M_Time", "Shoal/TimeGraphic"),
            };

            var profile = CreateVolumeProfile();
            AssetDatabase.SaveAssets();

            // Fresh scene
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var skyMat = GetOrCreateMaterial("M_EveningHarborCubemap", "Skybox/Cubemap");
            RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            // 全局线性暮雾（近景保持清晰，中远景隧道/灯塔/山体层次分明融入暮色地平线）
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.62f, 0.57f, 0.58f, 1.0f);
            RenderSettings.fogStartDistance = 38.0f;
            RenderSettings.fogEndDistance = 265.0f;

            var rootGo = new GameObject("Shiomi");
            var folderMap = new Dictionary<string, Transform>();
            Transform GetFolder(string folderPath)
            {
                if (string.IsNullOrEmpty(folderPath)) return rootGo.transform;
                if (folderMap.TryGetValue(folderPath, out var t)) return t;
                var parts = folderPath.Split('/');
                Transform parent = rootGo.transform;
                string acc = "";
                foreach (var p in parts)
                {
                    if (p == "Shiomi") continue;
                    acc = string.IsNullOrEmpty(acc) ? p : acc + "/" + p;
                    if (!folderMap.TryGetValue(acc, out var child))
                    {
                        var g = new GameObject(p);
                        g.transform.SetParent(parent, false);
                        child = g.transform;
                        folderMap[acc] = child;
                    }
                    parent = child;
                }
                return parent;
            }

            Camera mainCam = null;
            Camera reflCam = null;
            int meshCount = 0;
            int lightCount = 0;

            foreach (var a in manifest.actors)
            {
                var parent = GetFolder(a.folder);
                var pos = UePosToUnity(a.location_cm);

                if (a.@class == "StaticMeshActor" && !string.IsNullOrEmpty(a.mesh))
                {
                    string fbxPath = $"{MeshesDir}/{a.mesh}.fbx";
                    var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                    if (fbx == null)
                    {
                        Debug.LogWarning($"[Shoal] Missing FBX: {fbxPath}");
                        continue;
                    }
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(fbx, scene);
                    go.name = a.label;
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = pos;
                    // 保留 UE FBX 根节点的 (270, 0, 0) Z-up -> Y-up 旋转！
                    go.transform.localRotation = fbx.transform.localRotation;
                    go.transform.localScale = fbx.transform.localScale;

                    var renderers = go.GetComponentsInChildren<Renderer>(true);
                    foreach (var r in renderers)
                    {
                        if (a.materials != null && a.materials.Length > 0)
                        {
                            var mats = new Material[r.sharedMaterials.Length];
                            for (int i = 0; i < mats.Length; i++)
                            {
                                string mn = i < a.materials.Length ? a.materials[i] : a.materials[0];
                                mats[i] = matMap.TryGetValue(mn, out var mm) ? mm : matMap["M_Patina"];
                            }
                            r.sharedMaterials = mats;
                        }
                        r.shadowCastingMode = a.cast_shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                        r.receiveShadows = (a.materials != null && a.materials.Length > 0 &&
                                            (a.materials[0] == "M_Patina" || a.materials[0] == "M_MooredHull" || a.materials[0] == "M_FloatingBuoy"));
                    }
                    meshCount++;
                }
                else if (a.@class == "CameraActor")
                {
                    var go = new GameObject(a.label);
                    go.tag = "MainCamera";
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = pos;
                    Vector3 fwd = UeDirToUnity(a.rotation_deg[1], a.rotation_deg[2]);
                    go.transform.localRotation = Quaternion.LookRotation(fwd, Vector3.up);

                    mainCam = go.AddComponent<Camera>();
                    float aspect = a.aspect > 0.1f ? a.aspect : 16f / 9f;
                    mainCam.fieldOfView = HorizontalToVerticalFov(a.fov > 1f ? a.fov : 59.4898f, aspect);
                    mainCam.nearClipPlane = 0.2f;
                    mainCam.farClipPlane = 4000f;
                    mainCam.clearFlags = CameraClearFlags.Skybox;
                    mainCam.backgroundColor = new Color(0.440f, 0.477f, 0.508f);
                    mainCam.allowHDR = true;

                    var urpCam = go.AddComponent<UniversalAdditionalCameraData>();
                    urpCam.renderPostProcessing = true;
                    urpCam.requiresDepthOption = CameraOverrideOption.On;
                    urpCam.requiresColorOption = CameraOverrideOption.Off;
                    urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                }
                else if (a.@class == "SceneCapture2D")
                {
                    var go = new GameObject(a.label);
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = pos;
                    Vector3 fwd = UeDirToUnity(a.rotation_deg[1], a.rotation_deg[2]);
                    go.transform.localRotation = Quaternion.LookRotation(fwd, Vector3.up);

                    reflCam = go.AddComponent<Camera>();
                    reflCam.fieldOfView = HorizontalToVerticalFov(a.fov > 1f ? a.fov : 68f, 16f / 9f);
                    reflCam.nearClipPlane = 0.2f;
                    reflCam.farClipPlane = 3000f;
                    reflCam.clearFlags = CameraClearFlags.Skybox;
                    reflCam.backgroundColor = new Color(0.440f, 0.477f, 0.508f);
                    reflCam.allowHDR = true;
                    reflCam.enabled = false;
                    var urpRefl = go.AddComponent<UniversalAdditionalCameraData>();
                    urpRefl.renderPostProcessing = false;
                    urpRefl.requiresDepthOption = CameraOverrideOption.Off;
                }
                else if (a.@class == "DirectionalLight")
                {
                    var go = new GameObject(a.label);
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = pos;
                    Vector3 fwd = UeDirToUnity(a.rotation_deg[1], a.rotation_deg[2]);
                    go.transform.localRotation = Quaternion.LookRotation(fwd, Vector3.up);

                    var l = go.AddComponent<Light>();
                    l.type = LightType.Directional;
                    l.intensity = a.intensity;
                    l.color = new Color(a.color_rgb[0] / 255f, a.color_rgb[1] / 255f, a.color_rgb[2] / 255f, 1f);
                    l.shadows = LightShadows.Soft;
                    l.shadowStrength = 0.9f;
                    lightCount++;
                }
                else if (a.@class == "PointLight")
                {
                    var go = new GameObject(a.label);
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = pos;
                    var l = go.AddComponent<Light>();
                    l.type = LightType.Point;
                    // UE candelas -> Unity URP point light intensity (匹配参考图台阶与站台暖橙钠灯洗墙)
                    l.intensity = Mathf.Max(1.0f, a.intensity * 0.52f);
                    l.range = Mathf.Max(4.0f, a.radius * 0.018f);
                    l.color = new Color(a.color_rgb[0] / 255f, a.color_rgb[1] / 255f, a.color_rgb[2] / 255f, 1f);
                    l.shadows = LightShadows.None;
                    lightCount++;
                }
                else if (a.@class == "PostProcessVolume")
                {
                    var go = new GameObject(a.label);
                    go.transform.SetParent(parent, false);
                    var vol = go.AddComponent<Volume>();
                    vol.isGlobal = true;
                    vol.sharedProfile = profile;
                }
            }

            // Attach ocean & planar reflection controller
            var ctrl = rootGo.AddComponent<ShoalOceanController>();
            ctrl.reflectionCamera = reflCam;
            ctrl.foamAmount = 1.28f;
            ctrl.frozenTime = 2.4f;
            ctrl.PushGlobals();
            ctrl.RenderReflectionNow();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            return $"Built {ScenePath}: meshes={meshCount}, lights={lightCount}, mainCam={(mainCam != null)}, reflCam={(reflCam != null)}";
        }
    }
}
