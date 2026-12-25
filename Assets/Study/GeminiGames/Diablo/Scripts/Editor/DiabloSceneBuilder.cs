using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GeminiGames.Diablo.Editor
{
    public static class DiabloSceneBuilder
    {
        private const string BasePath = "Assets/Study/GeminiGames/Diablo";
        private const string ScenePath = BasePath + "/Scenes/DiabloArena.unity";
        private const string MatDir = BasePath + "/Materials";
        private const string TexDir = BasePath + "/Textures";
        private const string PbrDir = BasePath + "/Textures/PBR";
        private const string ModelsDir = BasePath + "/ExternalModels";
        private const string AudioDir = BasePath + "/Audio";
        private const string AnimDir = BasePath + "/AnimControllers";
        private const string VolumePath = BasePath + "/DiabloVolumeProfile.asset";

        [MenuItem("GeminiGames/Diablo/Build Arena Scene (D4 Upgrade)")]
        public static void BuildScene()
        {
            EnsureDir(BasePath + "/Scenes");
            EnsureDir(MatDir);
            EnsureDir(TexDir);
            EnsureDir(AnimDir);

            // 1. Configure PBR textures (Normal + Roughness->Smoothness)
            var pbrAlbedo = LoadAndConfigTexture(PbrDir + "/cobblestone_floor_01_albedo.jpg", isRepeat: true, isNormal: false, sRGB: true);
            var pbrNormal = LoadAndConfigTexture(PbrDir + "/cobblestone_floor_01_normal.jpg", isRepeat: true, isNormal: true, sRGB: false);
            var pbrAO = LoadAndConfigTexture(PbrDir + "/cobblestone_floor_01_ao.jpg", isRepeat: true, isNormal: false, sRGB: false);
            var pbrSmooth = CreateSmoothnessFromRoughness(PbrDir + "/cobblestone_floor_01_rough.jpg", PbrDir + "/cobblestone_floor_01_smooth.png");

            // Configure procedural VFX & UI textures
            var runeTex = SaveTextureAsset(DiabloProceduralAssets.CreateRuneCircleTexture(512), TexDir + "/T_Diablo_AltarRune.png", false);
            var glowTex = SaveTextureAsset(DiabloProceduralAssets.CreateRadialGlowTexture(128), TexDir + "/T_Diablo_Glow.png", false);
            var cracksTex = SaveTextureAsset(DiabloProceduralAssets.CreateCracksTexture(512), TexDir + "/T_Diablo_Cracks.png", false);
            var globeMaskTex = SaveTextureAsset(DiabloProceduralAssets.CreateGlobeMaskTexture(256), TexDir + "/T_Diablo_GlobeMask.png", false);
            var globeRingTex = SaveTextureAsset(DiabloProceduralAssets.CreateGlobeRingTexture(256), TexDir + "/T_Diablo_GlobeRing.png", false);
            var hotaIconTex = SaveTextureAsset(DiabloProceduralAssets.CreateHotAIconTexture(128), TexDir + "/T_Icon_HotA.png", false);

            // External model atlas textures
            var barbTex = LoadAndConfigTexture(ModelsDir + "/barbarian_texture.png", false, false, true);
            var skelTex = LoadAndConfigTexture(ModelsDir + "/skeleton_texture.png", false, false, true);
            var dunTex = LoadAndConfigTexture(ModelsDir + "/dungeon_texture.png", false, false, true);

            // Ensure looping clip flags on KayKit FBX importers
            ConfigureCharacterFbxLoops(ModelsDir + "/Barbarian.fbx");
            ConfigureCharacterFbxLoops(ModelsDir + "/Skeleton_Warrior.fbx");
            ConfigureCharacterFbxLoops(ModelsDir + "/Skeleton_Mage.fbx");

            // 2. Materials (dark gritty Diablo 4 gothic palette!)
            var mFloor = CreatePbrFloorMat("M_Diablo_Floor_PBR", new Color(0.56f, 0.56f, 0.62f), pbrAlbedo, pbrNormal, pbrSmooth, pbrAO, new Vector2(9f, 9f), 1.45f, 0.92f);
            var mAltarStone = CreatePbrFloorMat("M_Diablo_AltarStone", new Color(0.42f, 0.36f, 0.38f), pbrAlbedo, pbrNormal, pbrSmooth, pbrAO, new Vector2(3f, 3f), 1.6f, 0.95f);
            var mStone = CreateOrReplaceLitMat("M_Diablo_Stone", new Color(0.24f, 0.25f, 0.30f), 0.10f, 0.30f);
            var mStoneDark = CreateOrReplaceLitMat("M_Diablo_StoneDark", new Color(0.14f, 0.15f, 0.19f), 0.14f, 0.28f);
            var mBrazierIron = CreateOrReplaceLitMat("M_Diablo_BrazierIron", new Color(0.16f, 0.14f, 0.13f), 0.86f, 0.44f);
            var mFlame = CreateOrReplaceUnlitMat("M_Diablo_Flame", new Color(4.6f, 0.72f, 0.08f, 1f), false, null);
            var mRune = CreateOrReplaceUnlitMat("M_Diablo_AltarRune", new Color(3.2f, 0.74f, 0.16f, 0.94f), true, runeTex);
            var mParticleEmber = CreateOrReplaceUnlitMat("M_Diablo_ParticleEmber", new Color(2.8f, 0.95f, 0.28f, 1f), true, glowTex);
            var mParticleSmoke = CreateOrReplaceUnlitMat("M_Diablo_ParticleSmoke", new Color(0.18f, 0.16f, 0.18f, 0.35f), false, glowTex, alphaBlend: true);

            // Model tinted URP/Lit materials (darkened/grittier than raw stylized KayKit)
            var mBarbarian = CreateOrReplaceLitMat("M_Kay_Barbarian", new Color(0.86f, 0.80f, 0.76f), 0.18f, 0.38f, null, barbTex);
            var mSkelMelee = CreateOrReplaceLitMat("M_Kay_SkelMelee", new Color(0.72f, 0.68f, 0.66f), 0.22f, 0.34f, null, skelTex);
            var mSkelMage = CreateOrReplaceLitMat("M_Kay_SkelMage", new Color(0.74f, 0.56f, 0.58f), 0.16f, 0.36f, new Color(0.18f, 0.04f, 0.02f), skelTex);
            var mDungeon = CreateOrReplaceLitMat("M_Kay_Dungeon", new Color(0.56f, 0.54f, 0.60f), 0.14f, 0.30f, null, dunTex);
            var mBossArmor = CreateOrReplaceLitMat("M_Boss_Malakor_Plate", new Color(0.48f, 0.42f, 0.44f), 0.72f, 0.50f, new Color(0.32f, 0.08f, 0.02f), skelTex);

            // Hammer & Boss accents
            var mHammerIron = CreateOrReplaceLitMat("M_Hammer_Iron", new Color(0.24f, 0.24f, 0.28f), 0.88f, 0.52f);
            var mHammerGold = CreateOrReplaceLitMat("M_Hammer_Gold", new Color(0.84f, 0.62f, 0.22f), 0.90f, 0.64f);
            var mHammerRune = CreateOrReplaceLitMat("M_Hammer_Rune", new Color(1.0f, 0.72f, 0.18f), 0f, 0.5f, new Color(3.6f, 1.9f, 0.35f));
            var mWoodHandle = CreateOrReplaceLitMat("M_Hammer_Wood", new Color(0.22f, 0.13f, 0.08f), 0.05f, 0.22f);
            var mBossCore = CreateOrReplaceLitMat("M_Boss_Core", new Color(1.0f, 0.30f, 0.05f), 0f, 0.5f, new Color(5.2f, 1.15f, 0.14f));
            var mBossBlade = CreateOrReplaceLitMat("M_Boss_Blade", new Color(0.18f, 0.15f, 0.16f), 0.88f, 0.52f, new Color(0.85f, 0.18f, 0.04f));
            var mBossBladeGlow = CreateOrReplaceLitMat("M_Boss_BladeGlow", new Color(1.0f, 0.36f, 0.06f), 0f, 0.4f, new Color(4.6f, 1.2f, 0.12f));

            // 3. Build AnimatorControllers using real embedded KayKit animation clips!
            var acBarb = BuildAnimatorController(AnimDir + "/AC_Barbarian.controller", ModelsDir + "/Barbarian.fbx", new[]
            {
                ("Idle", "2H_Melee_Idle"),
                ("Run", "Running_A"),
                ("AttackSlice", "2H_Melee_Attack_Slice"),
                ("AttackStab", "2H_Melee_Attack_Stab"),
                ("AttackChop", "2H_Melee_Attack_Chop"),
                ("Dash", "Dodge_Forward"),
                ("Hit", "Hit_A"),
                ("Death", "Death_A"),
            });

            var acSkelMelee = BuildAnimatorController(AnimDir + "/AC_SkeletonWarrior.controller", ModelsDir + "/Skeleton_Warrior.fbx", new[]
            {
                ("Idle", "Idle_Combat"),
                ("Run", "Running_A"),
                ("Attack", "1H_Melee_Attack_Slice_Horizontal"),
                ("Hit", "Hit_A"),
                ("Death", "Death_A"),
            });

            var acSkelMage = BuildAnimatorController(AnimDir + "/AC_SkeletonMage.controller", ModelsDir + "/Skeleton_Mage.fbx", new[]
            {
                ("Idle", "Idle_Combat"),
                ("Run", "Running_A"),
                ("Cast", "Spellcast_Shoot"),
                ("Hit", "Hit_A"),
                ("Death", "Death_A"),
            });

            var acBoss = BuildAnimatorController(AnimDir + "/AC_BossMalakor.controller", ModelsDir + "/Skeleton_Warrior.fbx", new[]
            {
                ("Idle", "2H_Melee_Idle"),
                ("Run", "Running_A"),
                ("AttackSlice", "2H_Melee_Attack_Slice"),
                ("AttackChop", "2H_Melee_Attack_Chop"),
                ("Cast", "Spellcast_Raise"),
                ("Summon", "Spellcast_Summon"),
                ("Taunt", "Taunt_Longer"),
                ("Hit", "Hit_A"),
                ("Death", "Death_A"),
            });

            AssetDatabase.SaveAssets();

            // 4. Create new scene
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Dark moody Diablo 4 lighting & fog
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.25f, 0.34f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.056f, 0.058f, 0.088f);
            RenderSettings.fogDensity = 0.012f;

            var moonGo = new GameObject("Moonlight_Directional");
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.62f, 0.76f, 0.98f);
            moon.intensity = 1.95f;
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.80f;
            moonGo.transform.rotation = Quaternion.Euler(42f, -38f, 0f);

            var fillGo = new GameObject("AltarRim_Directional");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(1.0f, 0.42f, 0.18f);
            fill.intensity = 0.55f;
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(26f, 155f, 0f);

            CreatePostProcessingVolume();

            // 5. Environment with PBR floor & KayKit gothic dungeon props
            var envRoot = new GameObject("Environment").transform;
            var floor = CreatePart(PrimitiveType.Cylinder, "CourtyardFloor", envRoot, new Vector3(0f, -0.25f, 0f), new Vector3(47f, 0.25f, 47f), mFloor, false);
            var floorBox = floor.gameObject.AddComponent<BoxCollider>();
            floorBox.center = Vector3.zero;
            floorBox.size = new Vector3(1f, 2f, 1f);
            floor.GetComponent<MeshRenderer>().receiveShadows = true;

            // Stone parapet ring
            int wallSegments = 24;
            float wallRadius = 22.8f;
            for (int i = 0; i < wallSegments; i++)
            {
                float ang = i * (360f / wallSegments) * Mathf.Deg2Rad;
                Vector3 pos = new Vector3(Mathf.Sin(ang) * wallRadius, 0.55f, Mathf.Cos(ang) * wallRadius);
                var seg = CreatePart(PrimitiveType.Cube, $"Parapet_{i}", envRoot, pos, new Vector3(6.2f, 1.15f, 1.15f), mStoneDark, true);
                seg.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(ang), 0f, -Mathf.Cos(ang)));
            }

            // Gothic dungeon walls, pillars, banners & rubble from KayKit Dungeon Remastered
            var wallArchedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/wall_arched.fbx");
            var wallWindowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/wall_archedwindow_gated.fbx");
            var pillarPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/pillar_decorated.fbx");
            var bannerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/banner_triple_red.fbx");
            var rubblePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/rubble_large.fbx");
            var brokenSwordPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/sword_shield_broken.fbx");

            for (int i = 0; i < 12; i++)
            {
                float ang = (i * 30f + 15f) * Mathf.Deg2Rad;
                float r = 21.6f;
                Vector3 pos = new Vector3(Mathf.Sin(ang) * r, 0f, Mathf.Cos(ang) * r);
                Quaternion rot = Quaternion.LookRotation(new Vector3(-Mathf.Sin(ang), 0f, -Mathf.Cos(ang)));

                // Skip pillars in southern camera foreground arc so the D4 isometric view is 100% unobstructed
                if (pillarPrefab != null && Mathf.Cos(ang) > -0.42f)
                {
                    var pInst = (GameObject)PrefabUtility.InstantiatePrefab(pillarPrefab);
                    pInst.name = $"GothicPillar_{i}";
                    pInst.transform.SetParent(envRoot, false);
                    pInst.transform.position = pos;
                    pInst.transform.rotation = rot;
                    pInst.transform.localScale = Vector3.one * 1.95f;
                    ApplyMaterialAll(pInst, mDungeon);
                }

                // Northern gothic cathedral backdrop walls (behind altar, facing camera!)
                if (Mathf.Cos(ang) > 0.25f && wallWindowPrefab != null && wallArchedPrefab != null)
                {
                    var wPrefab = (i % 2 == 0) ? wallWindowPrefab : wallArchedPrefab;
                    var wInst = (GameObject)PrefabUtility.InstantiatePrefab(wPrefab);
                    wInst.name = $"GothicWall_{i}";
                    wInst.transform.SetParent(envRoot, false);
                    wInst.transform.position = new Vector3(Mathf.Sin(ang) * 23.0f, 0f, Mathf.Cos(ang) * 23.0f);
                    wInst.transform.rotation = rot;
                    wInst.transform.localScale = Vector3.one * 2.15f;
                    ApplyMaterialAll(wInst, mDungeon);

                    if (bannerPrefab != null)
                    {
                        var bInst = (GameObject)PrefabUtility.InstantiatePrefab(bannerPrefab);
                        bInst.name = $"CrimsonBanner_{i}";
                        bInst.transform.SetParent(envRoot, false);
                        bInst.transform.position = new Vector3(Mathf.Sin(ang) * 21.2f, 3.6f, Mathf.Cos(ang) * 21.2f);
                        bInst.transform.rotation = rot;
                        bInst.transform.localScale = Vector3.one * 1.45f;
                        ApplyMaterialAll(bInst, mDungeon);
                    }
                }
            }

            // Scattered gothic rubble & broken battlefield weapons near edges (kept out of camera foreground!)
            Vector3[] rubbleSpots =
            {
                new Vector3(-13.8f, 0f, 9.2f), new Vector3(13.2f, 0f, 9.8f),
                new Vector3(-15.5f, 0f, -2.5f), new Vector3(15.2f, 0f, -1.8f),
                new Vector3( 12.8f, 0f, -11.5f),
            };
            for (int i = 0; i < rubbleSpots.Length; i++)
            {
                if (rubblePrefab != null)
                {
                    var rInst = (GameObject)PrefabUtility.InstantiatePrefab(rubblePrefab);
                    rInst.name = $"Rubble_{i}";
                    rInst.transform.SetParent(envRoot, false);
                    rInst.transform.position = rubbleSpots[i];
                    rInst.transform.rotation = Quaternion.Euler(0f, i * 67f, 0f);
                    rInst.transform.localScale = Vector3.one * 0.65f;
                    ApplyMaterialAll(rInst, mDungeon);
                }
                if (brokenSwordPrefab != null && i % 2 == 0)
                {
                    var swInst = (GameObject)PrefabUtility.InstantiatePrefab(brokenSwordPrefab);
                    swInst.name = $"BrokenGear_{i}";
                    swInst.transform.SetParent(envRoot, false);
                    swInst.transform.position = rubbleSpots[i] + new Vector3(1.2f, 0f, -0.9f);
                    swInst.transform.rotation = Quaternion.Euler(0f, i * 41f, 0f);
                    swInst.transform.localScale = Vector3.one * 1.15f;
                    ApplyMaterialAll(swInst, mDungeon);
                }
            }

            // Boss Altar Platform (north center)
            var altarRoot = new GameObject("BossAltar").transform;
            altarRoot.SetParent(envRoot, false);
            altarRoot.position = new Vector3(0f, 0f, 6.2f);
            CreatePart(PrimitiveType.Cylinder, "AltarStep1", altarRoot, new Vector3(0f, 0.08f, 0f), new Vector3(13.2f, 0.08f, 13.2f), mAltarStone, false);
            CreatePart(PrimitiveType.Cylinder, "AltarRim", altarRoot, new Vector3(0f, 0.04f, 0f), new Vector3(13.9f, 0.04f, 13.9f), mStoneDark, false);

            var runeQuad = CreatePart(PrimitiveType.Quad, "AltarRuneDecal", altarRoot, new Vector3(0f, 0.19f, 0f), new Vector3(11.6f, 11.6f, 1f), mRune, false);
            runeQuad.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var runeMr = runeQuad.GetComponent<MeshRenderer>();
            runeMr.shadowCastingMode = ShadowCastingMode.Off;
            runeMr.receiveShadows = false;

            // Braziers with flickering warm amber point lights + live fire/smoke ParticleSystems!
            Vector3[] brazierPositions =
            {
                new Vector3(-7.6f, 0f, -8.5f), new Vector3( 7.6f, 0f, -8.5f),
                new Vector3(-9.6f, 0f, -0.8f), new Vector3( 9.6f, 0f, -0.8f),
                new Vector3(-6.8f, 0f,  5.8f), new Vector3( 6.8f, 0f,  5.8f),
                new Vector3(-5.2f, 0f, 12.2f), new Vector3( 5.2f, 0f, 12.2f),
            };
            var flickeringLights = new List<Light>();
            for (int i = 0; i < brazierPositions.Length; i++)
            {
                flickeringLights.Add(BuildBrazier(envRoot, brazierPositions[i], i, mBrazierIron, mFlame, mStoneDark, mParticleEmber, mParticleSmoke));
            }

            // Drifting ambient ash/embers across courtyard
            CreateArenaEmbersParticleSystem(envRoot, mParticleEmber);

            // 6. Diablo 4 Isometric Camera (FOV 37, ~25 deg yaw, ~36 deg pitch down!)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.025f, 0.026f, 0.042f);
            cam.fieldOfView = 37f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 130f;
            camGo.AddComponent<AudioListener>();
            var uacd = camGo.AddComponent<UniversalAdditionalCameraData>();
            uacd.renderPostProcessing = true;

            Vector3 heroPos = new Vector3(0f, 0f, -8.5f);
            Vector3 camOffset = new Vector3(-7.2f, 12.2f, -15.4f);
            camGo.transform.position = heroPos + camOffset;
            camGo.transform.LookAt(heroPos + new Vector3(0f, 1.05f, 0f));

            // 7. Protagonist: KayKit Barbarian + Ornate Two-Handed Warhammer!
            var playerCtrl = BuildBarbarianPlayer(
                heroPos, camGo.transform, camOffset,
                acBarb, mBarbarian, mHammerIron, mHammerGold, mHammerRune, mWoodHandle);

            // 8. Enemies: 4 Melee Skeleton Warriors + 2 Ranged Skeleton Mages!
            var enemiesRoot = new GameObject("Enemies").transform;
            Vector3[] meleePositions =
            {
                new Vector3(-3.8f, 0f, -1.6f),
                new Vector3(-1.4f, 0f,  0.4f),
                new Vector3( 1.6f, 0f,  0.2f),
                new Vector3( 4.0f, 0f, -1.8f),
            };
            for (int i = 0; i < meleePositions.Length; i++)
            {
                var m = BuildSkeletonWarrior(enemiesRoot, meleePositions[i], i, acSkelMelee, mSkelMelee, mHammerIron);
                m.transform.LookAt(heroPos);
            }

            Vector3[] rangedPositions =
            {
                new Vector3(-6.0f, 0f, 3.6f),
                new Vector3( 6.0f, 0f, 3.4f),
            };
            for (int i = 0; i < rangedPositions.Length; i++)
            {
                var r = BuildSkeletonMage(enemiesRoot, rangedPositions[i], i, acSkelMage, mSkelMage, mBossCore);
                r.transform.LookAt(heroPos);
            }

            // 9. Boss Malakor (STARTS HIDDEN — makes grand meteor entrance after all minions die!)
            var bossCtrl = BuildBossMalakor(
                new Vector3(0f, 0.16f, 6.2f),
                acBoss, mBossArmor, mHammerGold, mBossCore, mBossBlade, mBossBladeGlow);
            bossCtrl.gameObject.SetActive(false);
            flickeringLights.Add(bossCtrl.coreLight);

            // 10. Game Systems & Audio Manager
            var sysGo = new GameObject("_DiabloSystems");
            var gm = sysGo.AddComponent<DiabloGameManager>();
            gm.Player = playerCtrl;
            gm.Boss = bossCtrl;
            gm.flickeringLights = flickeringLights.ToArray();

            var fb = sysGo.AddComponent<DiabloFeedback>();
            fb.cracksTexture = cracksTex;
            fb.glowTexture = glowTex;

            var hud = sysGo.AddComponent<DiabloHUD>();
            hud.globeMaskTex = globeMaskTex;
            hud.globeRingTex = globeRingTex;
            hud.hotaIconTex = hotaIconTex;

            var audio = sysGo.AddComponent<DiabloAudioManager>();
            audio.hammerSwing = LoadAudio("sfx_hammer_swing.wav");
            audio.hammerHit = LoadAudio("sfx_hammer_hit.wav");
            audio.hotaSlam = LoadAudio("sfx_hota_slam.wav");
            audio.dash = LoadAudio("sfx_dash.wav");
            audio.fireballCast = LoadAudio("sfx_fireball_cast.wav");
            audio.fireballHit = LoadAudio("sfx_fireball_hit.wav");
            audio.potion = LoadAudio("sfx_potion.wav");
            audio.bossEntrance = LoadAudio("sfx_boss_entrance.wav");
            audio.bossRoar = LoadAudio("sfx_boss_roar.wav");
            audio.victoryBell = LoadAudio("sfx_victory_bell.wav");
            audio.ambientCathedral = LoadAudio("amb_gothic_cathedral.wav");

            // 11. Save Scene & add to Build Settings
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.Refresh();
            Debug.Log($"[DiabloSceneBuilder] Built D4-upgraded scene: {ScenePath}");
        }

        private static DiabloPlayerController BuildBarbarianPlayer(
            Vector3 pos, Transform camTransform, Vector3 camOffset,
            RuntimeAnimatorController ac, Material mBarb,
            Material mIron, Material mGold, Material mRune, Material mWood)
        {
            var root = new GameObject("Player_Barbarian");
            root.transform.position = pos;

            var cc = root.AddComponent<CharacterController>();
            cc.height = 2.0f;
            cc.radius = 0.48f;
            cc.center = new Vector3(0f, 1.0f, 0f);
            cc.stepOffset = 0.35f;

            var fbxPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/Barbarian.fbx");
            Transform visualRoot;
            Transform hammerAnchor = null;

            if (fbxPrefab != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
                model.name = "BarbarianModel";
                model.transform.SetParent(root.transform, false);
                model.transform.localScale = Vector3.one * 1.15f;
                ApplyMaterialAll(model, mBarb);
                // Hide built-in KayKit axes/shield/mug so Barbarian wields ONLY our Ancestral Warhammer!
                string[] hideNames = { "1H_Axe_Offhand", "Barbarian_Round_Shield", "1H_Axe", "2H_Axe", "Mug" };
                foreach (var hideName in hideNames)
                {
                    var extra = FindChildRecursive(model.transform, hideName);
                    if (extra != null) extra.gameObject.SetActive(false);
                }
                var anim = model.GetComponent<Animator>();
                if (anim == null) anim = model.AddComponent<Animator>();
                anim.runtimeAnimatorController = ac;
                anim.applyRootMotion = false;
                visualRoot = model.transform;

                // Attach colossal ornate two-handed Warhammer to right hand slot!
                var handSlot = FindChildRecursive(visualRoot, "handslot.r");
                var hammer = BuildWarhammer(handSlot != null ? handSlot : visualRoot, mIron, mGold, mRune, mWood);
                if (handSlot != null)
                {
                    hammer.localPosition = new Vector3(0f, 0.05f, 0f);
                    hammer.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    hammer.localScale = Vector3.one * 1.15f;
                }
                else
                {
                    hammer.localPosition = new Vector3(0.45f, 1.1f, 0.3f);
                }
                hammerAnchor = hammer.Find("HammerHeadGlow");
            }
            else
            {
                var fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Object.DestroyImmediate(fallback.GetComponent<Collider>());
                fallback.transform.SetParent(root.transform, false);
                fallback.transform.localPosition = new Vector3(0f, 1f, 0f);
                visualRoot = fallback.transform;
            }

            // Hero subtle warm key light so Barbarian always reads cleanly
            var hlGo = new GameObject("HeroRimLight");
            hlGo.transform.SetParent(root.transform, false);
            hlGo.transform.localPosition = new Vector3(0f, 3.0f, -1.2f);
            var hl = hlGo.AddComponent<Light>();
            hl.type = LightType.Point;
            hl.color = new Color(1.0f, 0.86f, 0.65f);
            hl.intensity = 2.6f;
            hl.range = 7.2f;
            hl.shadows = LightShadows.None;

            var bridge = root.AddComponent<DiabloAnimatorBridge>();
            bridge.animator = visualRoot.GetComponent<Animator>();
            bridge.flashRenderers = root.GetComponentsInChildren<Renderer>(true);

            var ctrl = root.AddComponent<DiabloPlayerController>();
            ctrl.animBridge = bridge;
            ctrl.hammerGlowAnchor = hammerAnchor;
            ctrl.cameraRig = camTransform;
            ctrl.cameraOffset = camOffset;
            return ctrl;
        }

        private static Transform BuildWarhammer(Transform parent, Material mIron, Material mGold, Material mRune, Material mWood)
        {
            var root = new GameObject("Warhammer_Ancestral").transform;
            root.SetParent(parent, false);

            // Long wrapped hardwood shaft
            CreatePart(PrimitiveType.Cylinder, "Shaft", root, new Vector3(0f, 0.55f, 0f), new Vector3(0.085f, 0.92f, 0.085f), mWood, false);
            CreatePart(PrimitiveType.Cylinder, "Pommel", root, new Vector3(0f, -0.35f, 0f), new Vector3(0.16f, 0.10f, 0.16f), mGold, false);
            CreatePart(PrimitiveType.Cylinder, "Collar", root, new Vector3(0f, 1.15f, 0f), new Vector3(0.15f, 0.12f, 0.15f), mGold, false);

            // Massive double-faced iron hammer head
            CreatePart(PrimitiveType.Cube, "HeadCore", root, new Vector3(0f, 1.48f, 0f), new Vector3(0.88f, 0.44f, 0.42f), mIron, false);
            CreatePart(PrimitiveType.Cube, "FaceL", root, new Vector3(-0.46f, 1.48f, 0f), new Vector3(0.12f, 0.52f, 0.48f), mGold, false);
            CreatePart(PrimitiveType.Cube, "FaceR", root, new Vector3( 0.46f, 1.48f, 0f), new Vector3(0.12f, 0.52f, 0.48f), mGold, false);
            CreatePart(PrimitiveType.Cube, "TopSpike", root, new Vector3(0f, 1.84f, 0f), new Vector3(0.14f, 0.34f, 0.14f), mGold, false);

            // Glowing ancestral rune inlays on head faces & sides
            CreatePart(PrimitiveType.Cube, "RuneFront", root, new Vector3(0f, 1.48f, 0.22f), new Vector3(0.56f, 0.14f, 0.04f), mRune, false);
            CreatePart(PrimitiveType.Cube, "RuneBack", root, new Vector3(0f, 1.48f, -0.22f), new Vector3(0.56f, 0.14f, 0.04f), mRune, false);
            var glowAnchor = new GameObject("HammerHeadGlow").transform;
            glowAnchor.SetParent(root, false);
            glowAnchor.localPosition = new Vector3(0f, 1.48f, 0f);
            var hLight = glowAnchor.gameObject.AddComponent<Light>();
            hLight.type = LightType.Point;
            hLight.color = new Color(1.0f, 0.72f, 0.20f);
            hLight.intensity = 1.6f;
            hLight.range = 3.8f;
            hLight.shadows = LightShadows.None;

            return root;
        }

        private static DiabloMonsterAI BuildSkeletonWarrior(Transform parent, Vector3 pos, int index, RuntimeAnimatorController ac, Material mSkel, Material mIron)
        {
            var root = new GameObject($"SkeletonWarrior_{index}");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.95f, 0f);
            col.height = 1.9f;
            col.radius = 0.46f;

            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/Skeleton_Warrior.fbx");
            if (fbx != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                model.name = "Model";
                model.transform.SetParent(root.transform, false);
                model.transform.localScale = Vector3.one * 1.08f;
                ApplyMaterialAll(model, mSkel);
                var anim = model.GetComponent<Animator>();
                if (anim == null) anim = model.AddComponent<Animator>();
                anim.runtimeAnimatorController = ac;
                anim.applyRootMotion = false;

                var handR = FindChildRecursive(model.transform, "handslot.r");
                var bladeFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/Skeleton_Blade.fbx");
                if (handR != null && bladeFbx != null)
                {
                    var w = (GameObject)PrefabUtility.InstantiatePrefab(bladeFbx);
                    w.transform.SetParent(handR, false);
                    ApplyMaterialAll(w, mSkel);
                }

                var handL = FindChildRecursive(model.transform, "handslot.l");
                var shieldFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/Skeleton_Shield_Large_A.fbx");
                if (handL != null && shieldFbx != null)
                {
                    var sh = (GameObject)PrefabUtility.InstantiatePrefab(shieldFbx);
                    sh.transform.SetParent(handL, false);
                    ApplyMaterialAll(sh, mSkel);
                }
            }

            var bridge = root.AddComponent<DiabloAnimatorBridge>();
            bridge.animator = root.GetComponentInChildren<Animator>();
            bridge.flashRenderers = root.GetComponentsInChildren<Renderer>(true);

            var ai = root.AddComponent<DiabloMonsterAI>();
            ai.animBridge = bridge;
            ai.countsAsInitialMinion = true;
            return ai;
        }

        private static DiabloRangedMonsterAI BuildSkeletonMage(Transform parent, Vector3 pos, int index, RuntimeAnimatorController ac, Material mMage, Material mOrb)
        {
            var root = new GameObject($"SkeletonMage_{index}");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 0.95f, 0f);
            col.height = 1.9f;
            col.radius = 0.45f;

            Transform castOrigin = null;
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/Skeleton_Mage.fbx");
            if (fbx != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                model.name = "Model";
                model.transform.SetParent(root.transform, false);
                model.transform.localScale = Vector3.one * 1.12f;
                ApplyMaterialAll(model, mMage);
                var anim = model.GetComponent<Animator>();
                if (anim == null) anim = model.AddComponent<Animator>();
                anim.runtimeAnimatorController = ac;
                anim.applyRootMotion = false;

                var handR = FindChildRecursive(model.transform, "handslot.r");
                var staffFbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/Skeleton_Staff.fbx");
                if (handR != null && staffFbx != null)
                {
                    var st = (GameObject)PrefabUtility.InstantiatePrefab(staffFbx);
                    st.transform.SetParent(handR, false);
                    ApplyMaterialAll(st, mMage);

                    var orb = CreatePart(PrimitiveType.Sphere, "StaffOrb", st.transform, new Vector3(0f, 1.38f, 0f), Vector3.one * 0.28f, mOrb, false);
                    var ol = orb.gameObject.AddComponent<Light>();
                    ol.type = LightType.Point;
                    ol.color = new Color(1.0f, 0.38f, 0.08f);
                    ol.intensity = 2.4f;
                    ol.range = 4.5f;
                    ol.shadows = LightShadows.None;
                    castOrigin = orb;
                }
            }

            var bridge = root.AddComponent<DiabloAnimatorBridge>();
            bridge.animator = root.GetComponentInChildren<Animator>();
            bridge.flashRenderers = root.GetComponentsInChildren<Renderer>(true);

            var ai = root.AddComponent<DiabloRangedMonsterAI>();
            ai.animBridge = bridge;
            ai.castOrigin = castOrigin;
            return ai;
        }

        private static DiabloBossAI BuildBossMalakor(
            Vector3 pos, RuntimeAnimatorController ac,
            Material mPlate, Material mGold, Material mCore, Material mBlade, Material mBladeGlow)
        {
            var root = new GameObject("Boss_Malakor");
            root.transform.position = pos;

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 2.5f, 0f);
            col.height = 5.0f;
            col.radius = 1.35f;

            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ModelsDir + "/Skeleton_Warrior.fbx");
            Light coreLight = null;
            if (fbx != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                model.name = "MalakorModel";
                model.transform.SetParent(root.transform, false);
                model.transform.localScale = Vector3.one * 2.55f;
                ApplyMaterialAll(model, mPlate);
                var anim = model.GetComponent<Animator>();
                if (anim == null) anim = model.AddComponent<Animator>();
                anim.runtimeAnimatorController = ac;
                anim.applyRootMotion = false;

                // Furnace core on chest bone
                var chest = FindChildRecursive(model.transform, "chest");
                if (chest != null)
                {
                    var core = CreatePart(PrimitiveType.Sphere, "FurnaceCore", chest, new Vector3(0f, 0.16f, 0.34f), new Vector3(0.36f, 0.36f, 0.24f), mCore, false);
                    var lGo = new GameObject("BossCoreLight");
                    lGo.transform.SetParent(core, false);
                    coreLight = lGo.AddComponent<Light>();
                    coreLight.type = LightType.Point;
                    coreLight.color = new Color(1.0f, 0.40f, 0.10f);
                    coreLight.intensity = 9.0f;
                    coreLight.range = 18f;
                    coreLight.shadows = LightShadows.None;
                }

                // Horned crown & glowing eyes on head bone
                var head = FindChildRecursive(model.transform, "head");
                if (head != null)
                {
                    CreatePart(PrimitiveType.Cube, "HornL", head, new Vector3(-0.28f, 0.36f, 0f), new Vector3(0.09f, 0.46f, 0.09f), mGold, false).localRotation = Quaternion.Euler(0f, 0f, 28f);
                    CreatePart(PrimitiveType.Cube, "HornR", head, new Vector3( 0.28f, 0.36f, 0f), new Vector3(0.09f, 0.46f, 0.09f), mGold, false).localRotation = Quaternion.Euler(0f, 0f, -28f);
                    CreatePart(PrimitiveType.Sphere, "EyeL", head, new Vector3(-0.12f, 0.16f, 0.32f), Vector3.one * 0.13f, mCore, false);
                    CreatePart(PrimitiveType.Sphere, "EyeR", head, new Vector3( 0.12f, 0.16f, 0.32f), Vector3.one * 0.13f, mCore, false);
                }

                // Colossal molten greatsword in handslot.r
                var handR = FindChildRecursive(model.transform, "handslot.r");
                if (handR != null)
                {
                    var sw = new GameObject("BossMoltenBlade").transform;
                    sw.SetParent(handR, false);
                    CreatePart(PrimitiveType.Cylinder, "Hilt", sw, new Vector3(0f, -0.05f, 0f), new Vector3(0.07f, 0.22f, 0.07f), mGold, false);
                    CreatePart(PrimitiveType.Cube, "Guard", sw, new Vector3(0f, 0.18f, 0f), new Vector3(0.54f, 0.09f, 0.13f), mGold, false);
                    CreatePart(PrimitiveType.Cube, "Blade", sw, new Vector3(0f, 1.05f, 0f), new Vector3(0.20f, 1.72f, 0.07f), mBlade, false);
                    CreatePart(PrimitiveType.Cube, "BladeEdge", sw, new Vector3(0f, 1.05f, 0f), new Vector3(0.06f, 1.58f, 0.10f), mBladeGlow, false);
                }
            }

            if (coreLight == null)
            {
                var lGo = new GameObject("BossCoreLight");
                lGo.transform.SetParent(root.transform, false);
                lGo.transform.localPosition = new Vector3(0f, 2.8f, 1.0f);
                coreLight = lGo.AddComponent<Light>();
                coreLight.type = LightType.Point;
                coreLight.color = new Color(1.0f, 0.36f, 0.08f);
                coreLight.intensity = 6.5f;
                coreLight.range = 16f;
                coreLight.shadows = LightShadows.None;
            }

            var bridge = root.AddComponent<DiabloAnimatorBridge>();
            bridge.animator = root.GetComponentInChildren<Animator>();
            bridge.flashRenderers = root.GetComponentsInChildren<Renderer>(true);
            bridge.baseAnimSpeed = 0.85f;

            var boss = root.AddComponent<DiabloBossAI>();
            boss.animBridge = bridge;
            boss.coreLight = coreLight;
            boss.altarSpawnPos = pos;
            return boss;
        }

        private static Light BuildBrazier(Transform parent, Vector3 pos, int index, Material mIron, Material mFlame, Material mStone, Material mEmber, Material mSmoke)
        {
            var root = new GameObject($"Brazier_{index}").transform;
            root.SetParent(parent, false);
            root.position = pos;

            CreatePart(PrimitiveType.Cylinder, "Pedestal", root, new Vector3(0f, 0.55f, 0f), new Vector3(0.85f, 0.55f, 0.85f), mStone, true);
            CreatePart(PrimitiveType.Cylinder, "Bowl", root, new Vector3(0f, 1.25f, 0f), new Vector3(1.18f, 0.24f, 1.18f), mIron, false);
            CreatePart(PrimitiveType.Cube, "EmberCore", root, new Vector3(0f, 1.50f, 0f), new Vector3(0.42f, 0.42f, 0.42f), mFlame, false).localRotation = Quaternion.Euler(22f, 38f, 16f);

            // Live fire ParticleSystem
            var psGo = new GameObject("PS_BrazierFlame");
            psGo.transform.SetParent(root, false);
            psGo.transform.localPosition = new Vector3(0f, 1.48f, 0f);
            var ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.62f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.56f, 0.14f, 0.9f), new Color(1.0f, 0.22f, 0.04f, 0.85f));
            main.maxParticles = 40;
            var em = ps.emission;
            em.rateOverTime = 24f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.radius = 0.28f;
            sh.angle = 12f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.8f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.25f, 0.04f), 0.55f), new GradientColorKey(new Color(0.2f, 0.04f, 0.02f), 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = grad;
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = mEmber;

            // Subtle dark smoke plume
            var smGo = new GameObject("PS_BrazierSmoke");
            smGo.transform.SetParent(root, false);
            smGo.transform.localPosition = new Vector3(0f, 2.0f, 0f);
            var sm = smGo.AddComponent<ParticleSystem>();
            var smMain = sm.main;
            smMain.startLifetime = 2.2f;
            smMain.startSpeed = 1.1f;
            smMain.startSize = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
            smMain.startColor = new Color(0.14f, 0.13f, 0.16f, 0.28f);
            smMain.maxParticles = 18;
            var smEm = sm.emission;
            smEm.rateOverTime = 5f;
            var smSh = sm.shape;
            smSh.shapeType = ParticleSystemShapeType.Cone;
            smSh.radius = 0.3f;
            smSh.angle = 16f;
            smSh.rotation = new Vector3(-90f, 0f, 0f);
            sm.GetComponent<ParticleSystemRenderer>().sharedMaterial = mSmoke;

            var lightGo = new GameObject("BrazierLight");
            lightGo.transform.SetParent(root, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.35f, 0f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.48f, 0.14f);
            l.intensity = 8.5f;
            l.range = 13.5f;
            l.shadows = LightShadows.None;
            return l;
        }

        private static void CreateArenaEmbersParticleSystem(Transform parent, Material mEmber)
        {
            var go = new GameObject("PS_ArenaEmbers");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(0f, 0.6f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.0f, 7.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 1.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.20f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.64f, 0.22f, 0.85f), new Color(1.0f, 0.32f, 0.10f, 0.70f));
            main.gravityModifier = -0.06f;
            main.maxParticles = 120;
            var em = ps.emission;
            em.rateOverTime = 18f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(36f, 1.0f, 36f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.8f;
            noise.frequency = 0.35f;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mEmber;
        }

        private static RuntimeAnimatorController BuildAnimatorController(string acPath, string fbxPath, (string stateName, string clipName)[] mappings)
        {
            if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(acPath) != null)
            {
                AssetDatabase.DeleteAsset(acPath);
            }
            var ac = AnimatorController.CreateAnimatorControllerAtPath(acPath);
            var sm = ac.layers[0].stateMachine;

            var allClips = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .ToDictionary(c => c.name, c => c);

            AnimatorState first = null;
            foreach (var (stateName, clipName) in mappings)
            {
                var st = sm.AddState(stateName);
                if (allClips.TryGetValue(clipName, out var clip))
                {
                    st.motion = clip;
                }
                else
                {
                    Debug.LogWarning($"[DiabloSceneBuilder] Missing clip '{clipName}' in {fbxPath}");
                }
                if (first == null) first = st;
            }
            if (first != null) sm.defaultState = first;
            EditorUtility.SetDirty(ac);
            return ac;
        }

        private static void ConfigureCharacterFbxLoops(string fbxPath)
        {
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;
            var defaults = importer.defaultClipAnimations;
            if (defaults == null || defaults.Length == 0) return;

            bool changed = false;
            var updated = new ModelImporterClipAnimation[defaults.Length];
            for (int i = 0; i < defaults.Length; i++)
            {
                var c = defaults[i];
                bool shouldLoop = c.name.Contains("Idle") || c.name.Contains("Running") || c.name.Contains("Walking");
                if (shouldLoop && !c.loopTime)
                {
                    c.loopTime = true;
                    changed = true;
                }
                updated[i] = c;
            }
            if (changed || importer.clipAnimations.Length == 0)
            {
                importer.clipAnimations = updated;
                importer.SaveAndReimport();
            }
        }

        private static void CreatePostProcessingVolume()
        {
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath) != null)
            {
                AssetDatabase.DeleteAsset(VolumePath);
            }
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, VolumePath);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.92f);
            bloom.intensity.Override(0.72f);
            bloom.scatter.Override(0.68f);

            var vignette = profile.Add<Vignette>(true);
            vignette.color.Override(new Color(0.04f, 0.01f, 0.02f));
            vignette.intensity.Override(0.40f);
            vignette.smoothness.Override(0.46f);

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.28f);
            ca.contrast.Override(16f);
            ca.saturation.Override(-6f); // Slightly desaturated dark gothic Diablo 4 mood!

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var volGo = new GameObject("GlobalVolume_Diablo");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;
        }

        private static Material CreatePbrFloorMat(string name, Color tint, Texture2D albedo, Texture2D normal, Texture2D smooth, Texture2D ao, Vector2 tiling, float bumpScale, float smoothness)
        {
            string path = $"{MatDir}/{name}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) AssetDatabase.DeleteAsset(path);
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            var mat = new Material(s) { name = name };
            mat.SetColor("_BaseColor", tint);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", smoothness);
            if (albedo != null) { mat.SetTexture("_BaseMap", albedo); mat.SetTextureScale("_BaseMap", tiling); }
            if (normal != null) { mat.EnableKeyword("_NORMALMAP"); mat.SetTexture("_BumpMap", normal); mat.SetTextureScale("_BumpMap", tiling); mat.SetFloat("_BumpScale", bumpScale); }
            if (smooth != null) { mat.EnableKeyword("_METALLICSPECGLOSSMAP"); mat.SetTexture("_MetallicGlossMap", smooth); mat.SetTextureScale("_MetallicGlossMap", tiling); }
            if (ao != null) { mat.EnableKeyword("_OCCLUSIONMAP"); mat.SetTexture("_OcclusionMap", ao); mat.SetTextureScale("_OcclusionMap", tiling); mat.SetFloat("_OcclusionStrength", 0.85f); }
            AssetDatabase.CreateAsset(mat, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        private static Texture2D CreateSmoothnessFromRoughness(string roughPath, string outPath)
        {
            var imp = AssetImporter.GetAtPath(roughPath) as TextureImporter;
            if (imp != null) { imp.isReadable = true; imp.sRGBTexture = false; imp.SaveAndReimport(); }
            var roughTex = AssetDatabase.LoadAssetAtPath<Texture2D>(roughPath);
            if (roughTex == null) return null;

            int w = roughTex.width, h = roughTex.height;
            var pixels = roughTex.GetPixels32();
            var outPixels = new Color32[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte smooth = (byte)Mathf.Clamp(255 - pixels[i].r, 20, 210);
                outPixels[i] = new Color32(0, 0, 0, smooth);
            }
            var outTex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            outTex.SetPixels32(outPixels);
            outTex.Apply(true);
            File.WriteAllBytes(outPath, outTex.EncodeToPNG());
            Object.DestroyImmediate(outTex);
            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
            return LoadAndConfigTexture(outPath, isRepeat: true, isNormal: false, sRGB: false);
        }

        private static Texture2D LoadAndConfigTexture(string path, bool isRepeat, bool isNormal, bool sRGB)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                imp.sRGBTexture = sRGB && !isNormal;
                imp.wrapMode = isRepeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D SaveTextureAsset(Texture2D tex, string path, bool isRepeat)
        {
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = isRepeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                importer.alphaIsTransparency = !isRepeat;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Material CreateOrReplaceLitMat(string name, Color color, float metallic, float smoothness, Color? emission = null, Texture2D baseMap = null, Vector2? tiling = null)
        {
            string path = $"{MatDir}/{name}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) AssetDatabase.DeleteAsset(path);
            var mat = DiabloProceduralAssets.CreateLitMaterial(name, color, metallic, smoothness, emission, baseMap, tiling);
            AssetDatabase.CreateAsset(mat, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        private static Material CreateOrReplaceUnlitMat(string name, Color color, bool additiveTransparent, Texture2D baseMap, bool alphaBlend = false)
        {
            string path = $"{MatDir}/{name}.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) AssetDatabase.DeleteAsset(path);
            Shader s = Shader.Find("Universal Render Pipeline/Unlit");
            if (s == null) s = Shader.Find("Unlit/Color");
            var mat = new Material(s) { name = name };
            mat.SetColor("_BaseColor", color);
            if (baseMap != null) mat.SetTexture("_BaseMap", baseMap);
            if (additiveTransparent) DiabloFeedback.SetupTransparentMaterial(mat, true);
            else if (alphaBlend) DiabloFeedback.SetupTransparentMaterial(mat, false);
            AssetDatabase.CreateAsset(mat, path);
            return AssetDatabase.LoadAssetAtPath<Material>(path);
        }

        private static AudioClip LoadAudio(string filename)
        {
            return AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioDir}/{filename}");
        }

        private static void ApplyMaterialAll(GameObject go, Material mat)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var arr = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < arr.Length; i++) arr[i] = mat;
                r.sharedMaterials = arr;
            }
        }

        private static Transform FindChildRecursive(Transform root, string targetName)
        {
            if (root.name == targetName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildRecursive(root.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        private static Transform CreatePart(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localScale, Material mat, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!keepCollider)
            {
                var c = go.GetComponent<Collider>();
                if (c != null) Object.DestroyImmediate(c);
            }
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        private static void EnsureDir(string assetDir)
        {
            if (!Directory.Exists(assetDir)) Directory.CreateDirectory(assetDir);
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path.Contains("Assets/GeminiGames/Diablo/"));
            foreach (var s in list)
            {
                if (s.path == scenePath)
                {
                    s.enabled = true;
                    EditorBuildSettings.scenes = list.ToArray();
                    return;
                }
            }
            list.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
