using UnityEngine;

namespace GeminiGames.Diablo
{
    public class DiabloHUD : MonoBehaviour
    {
        public Texture2D globeMaskTex;
        public Texture2D globeRingTex;
        public Texture2D hotaIconTex;

        private Texture2D whiteTex;
        private GUIStyle labelStyle;
        private GUIStyle titleStyle;
        private GUIStyle dmgStyle;
        private GUIStyle keyStyle;
        private GUIStyle smallStyle;
        private GUIStyle buttonStyle;
        private GUIStyle objStyle;
        private float bossGhostRatio = 1f;

        private void Awake()
        {
            whiteTex = new Texture2D(1, 1);
            whiteTex.SetPixel(0, 0, Color.white);
            whiteTex.Apply();

            if (globeMaskTex == null) globeMaskTex = DiabloProceduralAssets.CreateGlobeMaskTexture(256);
            if (globeRingTex == null) globeRingTex = DiabloProceduralAssets.CreateGlobeRingTexture(256);
            if (hotaIconTex == null) hotaIconTex = DiabloProceduralAssets.CreateHotAIconTexture(128);
        }

        private void EnsureStyles()
        {
            if (labelStyle != null) return;
            Font font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Arial" }, 16);
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            labelStyle = new GUIStyle(GUI.skin.label)
            {
                font = font,
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.95f, 0.90f, 0.80f) }
            };

            titleStyle = new GUIStyle(labelStyle)
            {
                fontSize = 22,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.96f, 0.78f, 0.44f) }
            };

            objStyle = new GUIStyle(labelStyle)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.96f, 0.84f, 0.60f) }
            };

            dmgStyle = new GUIStyle(labelStyle)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };

            keyStyle = new GUIStyle(labelStyle)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.95f, 0.88f, 0.72f) }
            };

            smallStyle = new GUIStyle(labelStyle)
            {
                fontSize = 12,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = new Color(0.80f, 0.74f, 0.64f) }
            };

            buttonStyle = new GUIStyle(GUI.skin.button)
            {
                font = font,
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
        }

        private void OnGUI()
        {
            EnsureStyles();
            var gm = DiabloGameManager.Instance;
            if (gm == null) return;

            var player = gm.Player;
            var boss = gm.Boss;

            DrawWorldSpaceBarsAndTexts(gm);

            if (gm.IsEntrancePlaying)
            {
                DrawBossEntranceBanner(boss);
            }
            else if (boss != null && !boss.IsDead && boss.IsEngaged)
            {
                DrawBossBar(boss);
            }
            else if (gm.RemainingMinions > 0)
            {
                DrawObjectiveBanner(gm);
            }

            if (player != null && !gm.IsEntrancePlaying)
            {
                DrawBottomBar(player, gm);
            }

            if (gm.IsVictory)
            {
                DrawEndOverlay("VICTORY  ·  灰烬铁王已陨落", new Color(1.0f, 0.78f, 0.28f), gm);
            }
            else if (gm.IsDefeat)
            {
                DrawEndOverlay("YOU DIED  ·  圣火熄灭", new Color(0.92f, 0.16f, 0.14f), gm);
            }
        }

        private void DrawObjectiveBanner(DiabloGameManager gm)
        {
            float w = 360f;
            float h = 40f;
            float x = (Screen.width - w) * 0.5f;
            float y = 20f;
            DrawRect(new Rect(x - 2, y - 2, w + 4, h + 4), new Color(0.42f, 0.30f, 0.16f, 0.92f));
            DrawRect(new Rect(x, y, w, h), new Color(0.06f, 0.05f, 0.06f, 0.88f));
            GUI.Label(new Rect(x, y, w, h), $"肃清守卫召唤铁王  |  近战 {gm.MeleeRemaining}  ·  远程 {gm.RangedRemaining}", objStyle);
        }

        private void DrawBossEntranceBanner(DiabloBossAI boss)
        {
            float h = 84f;
            float y = Screen.height * 0.12f;
            DrawRect(new Rect(0, y, Screen.width, h), new Color(0.04f, 0.02f, 0.02f, 0.72f));
            DrawRect(new Rect(0, y, Screen.width, 2f), new Color(0.86f, 0.52f, 0.18f, 0.9f));
            DrawRect(new Rect(0, y + h - 2f, Screen.width, 2f), new Color(0.86f, 0.52f, 0.18f, 0.9f));
            titleStyle.fontSize = 30;
            GUI.Label(new Rect(0, y + 6f, Screen.width, 42f), boss != null ? boss.bossName : "灰烬铁王 · 玛拉科尔", titleStyle);
            titleStyle.fontSize = 22;
            GUI.Label(new Rect(0, y + 48f, Screen.width, 28f), "MALAKOR, LORD OF ASHEN IRON", smallStyle);
        }

        private void DrawBossBar(DiabloBossAI boss)
        {
            float w = Mathf.Min(660f, Screen.width * 0.58f);
            float h = 24f;
            float x = (Screen.width - w) * 0.5f;
            float y = 38f;

            float hpRatio = Mathf.Clamp01(boss.CurrentHP / boss.MaxHP);
            bossGhostRatio = Mathf.MoveTowards(bossGhostRatio, hpRatio, Time.unscaledDeltaTime * 0.35f);

            GUI.Label(new Rect(x, y - 30f, w, 28f), boss.CurrentPhase == 2 ? $"{boss.bossName}  [燃尽狂暴]" : boss.bossName, titleStyle);
            DrawRect(new Rect(x - 4, y - 4, w + 8, h + 8), new Color(0.38f, 0.28f, 0.14f, 0.98f));
            DrawRect(new Rect(x - 1, y - 1, w + 2, h + 2), new Color(0.05f, 0.03f, 0.03f, 0.98f));
            DrawRect(new Rect(x, y, w * bossGhostRatio, h), new Color(0.95f, 0.72f, 0.24f, 0.85f));
            Color barCol = boss.CurrentPhase == 2 ? new Color(0.96f, 0.22f, 0.08f) : new Color(0.70f, 0.08f, 0.09f);
            DrawRect(new Rect(x, y, w * hpRatio, h), barCol);
            DrawRect(new Rect(x, y, w * hpRatio, 5f), new Color(1f, 0.65f, 0.45f, 0.32f));

            GUI.Label(new Rect(x, y, w, h), $"{Mathf.CeilToInt(boss.CurrentHP)} / {Mathf.CeilToInt(boss.MaxHP)}", keyStyle);
        }

        private void DrawBottomBar(DiabloPlayerController player, DiabloGameManager gm)
        {
            float barW = 520f;
            float barH = 88f;
            float x = (Screen.width - barW) * 0.5f;
            float y = Screen.height - barH - 18f;

            // Center gothic iron & bronze frame
            DrawRect(new Rect(x + 42, y + 6, barW - 84, barH - 6), new Color(0.34f, 0.25f, 0.14f, 0.95f));
            DrawRect(new Rect(x + 46, y + 10, barW - 92, barH - 14), new Color(0.06f, 0.05f, 0.06f, 0.94f));

            // Circular Health Globe (Left)
            float globeSize = 114f;
            Rect hpBox = new Rect(x - 42f, y - 16f, globeSize, globeSize);
            DrawGlobe(hpBox, player.CurrentHP / player.MaxHP, new Color(0.78f, 0.07f, 0.10f), new Color(0.16f, 0.04f, 0.05f), $"生命\n{Mathf.CeilToInt(player.CurrentHP)}");

            // Circular Fury Globe (Right)
            Rect fuBox = new Rect(x + barW - 72f, y - 16f, globeSize, globeSize);
            DrawGlobe(fuBox, player.CurrentFury / player.maxFury, new Color(0.95f, 0.48f, 0.08f), new Color(0.16f, 0.08f, 0.03f), $"怒气\n{Mathf.FloorToInt(player.CurrentFury)}");

            // Ability Slots
            float slotSize = 60f;
            float gap = 16f;
            float startX = x + 116f;
            float slotY = y + 18f;

            DrawAbilitySlot(new Rect(startX, slotY, slotSize, slotSize), "LMB", "重锤", new Color(0.84f, 0.68f, 0.42f), 0f, 1f, null);
            DrawAbilitySlot(new Rect(startX + (slotSize + gap), slotY, slotSize, slotSize), "RMB/Q", "先祖锤",
                player.CurrentFury >= player.skillFuryCost ? new Color(1.0f, 0.68f, 0.18f) : new Color(0.35f, 0.25f, 0.2f),
                player.SkillCooldownRemaining, player.skillCooldown, hotaIconTex);
            DrawAbilitySlot(new Rect(startX + (slotSize + gap) * 2, slotY, slotSize, slotSize), "SHIFT", "闪避", new Color(0.45f, 0.72f, 0.95f),
                player.DashCooldownRemaining, player.dashCooldown, null);
            DrawAbilitySlot(new Rect(startX + (slotSize + gap) * 3, slotY, slotSize, slotSize), "H/1", $"药 x{player.PotionsLeft}", new Color(0.88f, 0.18f, 0.24f),
                0f, 1f, null);

            // Controls hint + kills pill
            Rect hintRect = new Rect(x - 108f, y - 34f, barW + 216f, 24f);
            DrawRect(hintRect, new Color(0.04f, 0.035f, 0.04f, 0.78f));
            GUI.Label(hintRect, $"WASD 移动   |   LMB 重锤三连   |   RMB/Q 先祖之锤(30怒气)   |   Shift 闪避   |   H 药水   |   击杀: {gm.Kills}", smallStyle);
        }

        private void DrawGlobe(Rect r, float fillRatio, Color liquidCol, Color emptyCol, string text)
        {
            fillRatio = Mathf.Clamp01(fillRatio);
            // Dark empty interior circle
            Color prev = GUI.color;
            GUI.color = emptyCol;
            GUI.DrawTexture(r, globeMaskTex);

            // Clipped liquid fill from bottom
            float fillH = r.height * fillRatio;
            Rect clipRect = new Rect(r.x, r.yMax - fillH, r.width, fillH);
            GUI.BeginGroup(clipRect);
            GUI.color = liquidCol;
            GUI.DrawTexture(new Rect(0f, -(r.height - fillH), r.width, r.height), globeMaskTex);
            GUI.EndGroup();

            // Subtle top highlight band
            if (fillRatio > 0.08f && fillRatio < 0.97f)
            {
                float surfaceY = r.yMax - fillH;
                GUI.color = new Color(1f, 0.88f, 0.72f, 0.35f);
                GUI.DrawTexture(new Rect(r.x + 18f, surfaceY, r.width - 36f, 3f), whiteTex);
            }

            // Bronze bezel + glass specular highlight
            GUI.color = Color.white;
            GUI.DrawTexture(r, globeRingTex);
            GUI.color = prev;

            GUI.Label(r, text, labelStyle);
        }

        private void DrawAbilitySlot(Rect r, string key, string label, Color accent, float cd, float maxCd, Texture2D icon)
        {
            DrawRect(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), new Color(0.46f, 0.36f, 0.20f));
            DrawRect(r, new Color(0.10f, 0.08f, 0.09f, 0.98f));

            if (icon != null)
            {
                GUI.DrawTexture(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), icon);
            }
            else
            {
                DrawRect(new Rect(r.x + 3, r.y + 3, r.width - 6, 5f), accent);
            }

            if (cd > 0.01f && maxCd > 0.01f)
            {
                float ratio = Mathf.Clamp01(cd / maxCd);
                DrawRect(new Rect(r.x, r.yMax - r.height * ratio, r.width, r.height * ratio), new Color(0f, 0f, 0f, 0.76f));
                GUI.Label(r, $"{cd:F1}s", labelStyle);
            }
            else if (icon == null)
            {
                GUI.Label(new Rect(r.x, r.y + 8, r.width, 26f), label, keyStyle);
            }
            else
            {
                DrawRect(new Rect(r.x + 2, r.yMax - 20, r.width - 4, 18), new Color(0f, 0f, 0f, 0.65f));
            }
            GUI.Label(new Rect(r.x, r.yMax - 20f, r.width, 18f), key, smallStyle);
        }

        private void DrawWorldSpaceBarsAndTexts(DiabloGameManager gm)
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            for (int i = 0; i < gm.ActiveEnemies.Count; i++)
            {
                var e = gm.ActiveEnemies[i];
                if (e == null || e.IsDead || e is DiabloBossAI) continue;
                Vector3 wp = e.Transform.position + Vector3.up * 2.55f;
                Vector3 sp = cam.WorldToScreenPoint(wp);
                if (sp.z <= 0f) continue;

                float bw = 54f;
                float bh = 7f;
                float sx = sp.x - bw * 0.5f;
                float sy = Screen.height - sp.y;
                float ratio = Mathf.Clamp01(e.CurrentHP / e.MaxHP);
                bool isRanged = e is DiabloRangedMonsterAI;
                DrawRect(new Rect(sx - 1, sy - 1, bw + 2, bh + 2), new Color(0.05f, 0.04f, 0.04f, 0.88f));
                DrawRect(new Rect(sx, sy, bw * ratio, bh), isRanged ? new Color(0.95f, 0.42f, 0.12f) : new Color(0.84f, 0.14f, 0.12f));
            }

            if (DiabloFeedback.Instance != null)
            {
                var list = DiabloFeedback.Instance.FloatingTexts;
                for (int i = 0; i < list.Count; i++)
                {
                    var ft = list[i];
                    Vector3 sp = cam.WorldToScreenPoint(ft.worldPos);
                    if (sp.z <= 0f) continue;
                    float alpha = Mathf.Clamp01(1f - ft.age / ft.duration);
                    dmgStyle.fontSize = Mathf.RoundToInt(22f * ft.scale);
                    Color shadow = new Color(0f, 0f, 0f, alpha * 0.92f);
                    Color fg = new Color(ft.color.r, ft.color.g, ft.color.b, alpha);
                    Rect rect = new Rect(sp.x - 110f, Screen.height - sp.y - 18f, 220f, 38f);
                    dmgStyle.normal.textColor = shadow;
                    GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), ft.text, dmgStyle);
                    dmgStyle.normal.textColor = fg;
                    GUI.Label(rect, ft.text, dmgStyle);
                }
            }
        }

        private void DrawEndOverlay(string headline, Color color, DiabloGameManager gm)
        {
            DrawRect(new Rect(0, 0, Screen.width, Screen.height), new Color(0.02f, 0.01f, 0.02f, 0.62f));
            float bw = 460f;
            float bh = 160f;
            Rect box = new Rect((Screen.width - bw) * 0.5f, (Screen.height - bh) * 0.5f, bw, bh);
            DrawRect(new Rect(box.x - 3, box.y - 3, box.width + 6, box.height + 6), new Color(0.46f, 0.34f, 0.16f));
            DrawRect(box, new Color(0.08f, 0.06f, 0.07f, 0.96f));
            titleStyle.normal.textColor = color;
            GUI.Label(new Rect(box.x, box.y + 22f, box.width, 40f), headline, titleStyle);
            titleStyle.normal.textColor = new Color(0.96f, 0.80f, 0.50f);
            GUI.Label(new Rect(box.x, box.y + 68f, box.width, 28f), $"击杀数：{gm.Kills}    |    按 [R] 键重新开始", labelStyle);
            if (GUI.Button(new Rect(box.x + 150f, box.y + 106f, 160f, 36f), "重新挑战 (R)", buttonStyle))
            {
                gm.RestartGame();
            }
        }

        private void DrawRect(Rect r, Color c)
        {
            Color prev = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, whiteTex);
            GUI.color = prev;
        }
    }
}
