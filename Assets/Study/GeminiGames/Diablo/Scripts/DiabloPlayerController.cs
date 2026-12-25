using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GeminiGames.Diablo
{
    [RequireComponent(typeof(CharacterController))]
    public class DiabloPlayerController : MonoBehaviour, IDamageable
    {
        [Header("Stats")]
        public float maxHP = 220f;
        public float maxFury = 100f;
        public float moveSpeed = 7.4f;
        public float arenaRadius = 20.8f;

        [Header("Normal Attack: Warhammer 3-Hit Combo (LMB)")]
        public float attackRange = 3.5f;
        public float attackArcHalfAngle = 76f;
        public float attackDamage = 34f;
        public float attackCooldown = 0.42f;

        [Header("Skill: Hammer of the Ancients / 先祖之锤 (RMB / Q)")]
        public float hotaForwardOffset = 2.3f;
        public float hotaRadius = 4.3f;
        public float hotaDamage = 115f;
        public float hotaWindup = 0.19f;
        public float skillCooldown = 2.4f;
        public float skillFuryCost = 30f;

        [Header("Dash & Potion")]
        public float dashDistance = 5.4f;
        public float dashDuration = 0.19f;
        public float dashCooldown = 2.0f;
        public int maxPotions = 3;

        [Header("Diablo 4 Isometric Camera")]
        public Transform cameraRig;
        public Vector3 cameraOffset = new Vector3(-7.2f, 12.2f, -15.4f);
        public Vector3 cameraLookOffset = new Vector3(0f, 1.05f, 0f);

        [Header("Refs")]
        public DiabloCharacterRig rig;
        public DiabloAnimatorBridge animBridge;
        public Transform hammerGlowAnchor;

        public Faction Faction => Faction.Player;
        public bool IsDead => isDead;
        public float CurrentHP => currentHP;
        public float MaxHP => maxHP;
        public Transform Transform => transform;

        public float CurrentFury => currentFury;
        public int PotionsLeft => potionsLeft;
        public float SkillCooldownRemaining => Mathf.Max(0f, skillCooldownTimer);
        public float DashCooldownRemaining => Mathf.Max(0f, dashCooldownTimer);
        public int ComboStep => comboIndex;
        public bool IsPerformingSkill => isUsingSkill;

        private CharacterController cc;
        private float currentHP;
        private float currentFury = 65f;
        private int potionsLeft;
        private bool isDead;

        private float attackCooldownTimer;
        private float comboResetTimer;
        private int comboIndex;
        private float skillCooldownTimer;
        private float dashCooldownTimer;
        private float invulnTimer;
        private float actionLockTimer;
        private bool isUsingSkill;
        private bool isDashing;
        private Vector3 knockbackVel;
        private Vector3 camVelocity;
        private Vector3 camLookPos;

        private Plane groundPlane = new Plane(Vector3.up, Vector3.zero);

        private void Awake()
        {
            cc = GetComponent<CharacterController>();
            if (rig == null) rig = GetComponentInChildren<DiabloCharacterRig>();
            if (animBridge == null) animBridge = GetComponentInChildren<DiabloAnimatorBridge>();
            currentHP = maxHP;
            potionsLeft = maxPotions;
        }

        private void Start()
        {
            if (cameraRig == null && Camera.main != null)
            {
                cameraRig = Camera.main.transform;
            }
            camLookPos = transform.position + cameraLookOffset;
            if (cameraRig != null)
            {
                cameraRig.position = transform.position + cameraOffset;
                cameraRig.LookAt(camLookPos);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (kb != null && kb.rKey.wasPressedThisFrame)
            {
                DiabloGameManager.Instance?.RestartGame();
                return;
            }

            if (isDead)
            {
                rig?.Animate(0f, dt);
                animBridge?.Tick(0f, dt);
                UpdateCamera(dt);
                return;
            }

            bool inCinematic = DiabloGameManager.Instance != null && DiabloGameManager.Instance.IsEntrancePlaying;
            if (inCinematic)
            {
                animBridge?.Tick(0f, dt);
                UpdateCamera(dt);
                return;
            }

            if (attackCooldownTimer > 0f) attackCooldownTimer -= dt;
            if (skillCooldownTimer > 0f) skillCooldownTimer -= dt;
            if (dashCooldownTimer > 0f) dashCooldownTimer -= dt;
            if (invulnTimer > 0f) invulnTimer -= dt;
            if (actionLockTimer > 0f) actionLockTimer -= dt;
            if (comboResetTimer > 0f)
            {
                comboResetTimer -= dt;
                if (comboResetTimer <= 0f) comboIndex = 0;
            }

            currentFury = Mathf.Min(maxFury, currentFury + 6.5f * dt);

            Vector3 moveInput = ReadCameraRelativeMoveInput(kb);
            Vector3 moveDir = moveInput.sqrMagnitude > 0.01f ? moveInput.normalized : Vector3.zero;

            // Potion (H or 1)
            if (kb != null && (kb.hKey.wasPressedThisFrame || kb.digit1Key.wasPressedThisFrame))
            {
                TryUsePotion();
            }

            // Dash (Shift or Space)
            if (!isDashing && !isUsingSkill && dashCooldownTimer <= 0f && kb != null &&
                (kb.leftShiftKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
            {
                Vector3 dashDir = moveDir.sqrMagnitude > 0.01f ? moveDir : GetMouseFlatDirection(mouse);
                StartCoroutine(DoDash(dashDir));
            }

            // Skill: Hammer of the Ancients / 先祖之锤 (RMB or Q)
            if (!isDashing && !isUsingSkill && skillCooldownTimer <= 0f && currentFury >= skillFuryCost)
            {
                bool triggerSkill = (mouse != null && mouse.rightButton.wasPressedThisFrame) ||
                                    (kb != null && kb.qKey.wasPressedThisFrame);
                if (triggerSkill)
                {
                    StartCoroutine(DoHammerOfTheAncients(GetMouseFlatDirection(mouse)));
                }
            }

            // Normal attack (LMB)
            if (!isDashing && !isUsingSkill && attackCooldownTimer <= 0f && mouse != null && mouse.leftButton.isPressed)
            {
                PerformNormalAttack(GetMouseFlatDirection(mouse));
            }

            // Movement
            if (!isDashing)
            {
                float speedMul = isUsingSkill ? 0.0f : (actionLockTimer > 0f ? 0.25f : 1.0f);
                Vector3 totalMove = moveDir * (moveSpeed * speedMul) + knockbackVel;
                totalMove.y = -4.0f;
                cc.Move(totalMove * dt);
                ClampToArena();

                if (moveDir.sqrMagnitude > 0.01f && actionLockTimer <= 0f && !isUsingSkill)
                {
                    Quaternion targetRot = Quaternion.LookRotation(moveDir);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 16f);
                }
            }

            knockbackVel = Vector3.Lerp(knockbackVel, Vector3.zero, dt * 12f);

            float speedRatio = isDashing ? 1f : (moveDir.magnitude * (actionLockTimer > 0f || isUsingSkill ? 0.1f : 1f));
            rig?.Animate(speedRatio, dt);
            animBridge?.Tick(speedRatio, dt);
            UpdateCamera(dt);
        }

        private Vector3 ReadCameraRelativeMoveInput(Keyboard kb)
        {
            if (kb == null) return Vector3.zero;
            float h = 0f;
            float v = 0f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
            if (Mathf.Abs(h) < 0.01f && Mathf.Abs(v) < 0.01f) return Vector3.zero;

            if (cameraRig != null)
            {
                Vector3 camFwd = DiabloMath.Flat(cameraRig.forward);
                if (camFwd.sqrMagnitude > 0.001f) camFwd.Normalize();
                Vector3 camRight = DiabloMath.Flat(cameraRig.right);
                if (camRight.sqrMagnitude > 0.001f) camRight.Normalize();
                return camFwd * v + camRight * h;
            }
            return new Vector3(h, 0f, v);
        }

        private Vector3 GetMouseFlatDirection(Mouse mouse)
        {
            if (mouse == null || Camera.main == null) return transform.forward;
            Ray ray = Camera.main.ScreenPointToRay(mouse.position.ReadValue());
            if (groundPlane.Raycast(ray, out float dist))
            {
                Vector3 hit = ray.GetPoint(dist);
                Vector3 dir = DiabloMath.FlatDir(transform.position, hit);
                if (dir.sqrMagnitude > 0.001f) return dir;
            }
            return transform.forward;
        }

        private void PerformNormalAttack(Vector3 aimDir)
        {
            transform.rotation = Quaternion.LookRotation(aimDir);
            int step = comboIndex;
            comboIndex = (comboIndex + 1) % 3;
            comboResetTimer = 1.35f;

            bool isFinisher = step == 2;
            attackCooldownTimer = isFinisher ? attackCooldown * 1.28f : attackCooldown;
            actionLockTimer = isFinisher ? 0.28f : 0.16f;

            cc.Move(aimDir * (isFinisher ? 0.72f : 0.38f));
            ClampToArena();

            float dmg = attackDamage * (isFinisher ? 1.65f : (step == 1 ? 1.15f : 1.0f));
            float range = isFinisher ? attackRange * 1.16f : attackRange;
            float halfAngle = isFinisher ? 82f : attackArcHalfAngle;

            rig?.TriggerAttack(step, isFinisher ? 0.34f : 0.24f);
            string animState = step == 0 ? "AttackSlice" : (step == 1 ? "AttackStab" : "AttackChop");
            animBridge?.PlayAction(animState, isFinisher ? 0.44f : 0.32f, 0.06f, isFinisher ? 1.15f : 1.25f);
            DiabloAudioManager.Instance?.PlaySwing();

            Color slashCol = isFinisher
                ? new Color(1.0f, 0.56f, 0.14f, 1f)
                : new Color(0.95f, 0.78f, 0.44f, 1f);
            float tilt = step == 0 ? -18f : (step == 1 ? 18f : 0f);
            DiabloFeedback.Instance?.SpawnSlashArc(transform.position, aimDir, range, halfAngle * 2f, slashCol, isFinisher ? 0.26f : 0.18f, 0.44f, tilt);

            int hits = DealArcDamage(
                transform.position,
                aimDir,
                range,
                halfAngle,
                dmg,
                isFinisher ? 8.0f : 4.2f,
                isFinisher ? DamageKind.Heavy : DamageKind.Normal,
                isFinisher ? 0.28f : 0.16f);

            if (hits > 0)
            {
                currentFury = Mathf.Min(maxFury, currentFury + hits * (isFinisher ? 18f : 12f));
                DiabloAudioManager.Instance?.PlayHit(isFinisher);
                DiabloFeedback.Instance?.AddShake(isFinisher ? 0.26f : 0.11f, isFinisher ? 0.16f : 0.09f);
                DiabloFeedback.Instance?.Hitstop(isFinisher ? 0.055f : 0.025f);
            }
        }

        private IEnumerator DoHammerOfTheAncients(Vector3 aimDir)
        {
            isUsingSkill = true;
            currentFury -= skillFuryCost;
            skillCooldownTimer = skillCooldown;
            transform.rotation = Quaternion.LookRotation(aimDir);

            Vector3 impactPos = transform.position + aimDir * hotaForwardOffset;
            impactPos.y = 0f;
            Vector2 flatI = new Vector2(impactPos.x, impactPos.z);
            if (flatI.magnitude > arenaRadius - 0.5f)
            {
                flatI = flatI.normalized * (arenaRadius - 0.5f);
                impactPos = new Vector3(flatI.x, 0f, flatI.y);
            }

            // Wind-up: golden ancestral energy around Barbarian + ground target ring
            animBridge?.PlayAction("AttackChop", 0.58f, 0.05f, 1.0f);
            rig?.TriggerAttack(2, 0.40f);
            DiabloAudioManager.Instance?.PlaySwing();
            DiabloFeedback.Instance?.SpawnStatusText(transform.position + Vector3.up * 0.6f, "先祖之锤!", new Color(1.0f, 0.78f, 0.24f), 1.25f);
            DiabloFeedback.Instance?.CreateTelegraphCircle(impactPos, hotaRadius, new Color(1.0f, 0.66f, 0.14f), hotaWindup);
            if (hammerGlowAnchor != null)
            {
                DiabloFeedback.Instance?.SpawnBurst(hammerGlowAnchor.position, new Color(1.0f, 0.76f, 0.24f), 10, 4.2f, 0.16f, hotaWindup + 0.1f);
            }

            yield return new WaitForSeconds(hotaWindup);

            // CRUSHING ANCESTRAL SLAM!
            DiabloAudioManager.Instance?.PlayHotASlam();
            DiabloFeedback.Instance?.SpawnCracksDecal(impactPos, hotaRadius * 1.15f, new Color(1.0f, 0.68f, 0.16f), 3.4f);
            DiabloFeedback.Instance?.SpawnShockwaveRing(impactPos, 0.45f, hotaRadius * 1.32f, new Color(1.0f, 0.74f, 0.18f), 0.48f, 0.36f);
            DiabloFeedback.Instance?.SpawnShockwaveRing(impactPos, 0.35f, hotaRadius * 0.92f, new Color(1.0f, 0.32f, 0.08f), 0.38f, 0.45f);
            DiabloFeedback.Instance?.SpawnFirePillar(impactPos, hotaRadius * 0.22f, 5.2f, new Color(1.0f, 0.68f, 0.18f), 0.36f);
            DiabloFeedback.Instance?.SpawnBurst(impactPos + Vector3.up * 0.35f, new Color(1.0f, 0.70f, 0.18f), 28, 9.2f, 0.22f, 0.56f);
            DiabloFeedback.Instance?.SpawnBurst(impactPos + Vector3.up * 0.25f, new Color(0.45f, 0.40f, 0.36f), 14, 6.2f, 0.20f, 0.68f);

            int hits = DealCircleDamage(impactPos, hotaRadius, hotaDamage, 10.5f, DamageKind.Skill, 0.42f);
            DiabloFeedback.Instance?.AddShake(hits > 0 ? 0.46f : 0.34f, 0.28f);
            DiabloFeedback.Instance?.Hitstop(hits > 0 ? 0.075f : 0.04f, 0.06f);

            yield return new WaitForSeconds(0.28f);
            isUsingSkill = false;
        }

        private IEnumerator DoDash(Vector3 dir)
        {
            isDashing = true;
            dashCooldownTimer = dashCooldown;
            invulnTimer = dashDuration + 0.12f;
            transform.rotation = Quaternion.LookRotation(dir);

            animBridge?.PlayAction("Dash", dashDuration + 0.1f, 0.05f, 1.35f);
            DiabloAudioManager.Instance?.PlayDash();
            DiabloFeedback.Instance?.SpawnBurst(transform.position + Vector3.up * 0.5f, new Color(0.85f, 0.72f, 0.52f), 8, 3.8f, 0.15f, 0.28f);

            float t = 0f;
            float speed = dashDistance / dashDuration;
            while (t < dashDuration)
            {
                float dt = Time.deltaTime;
                t += dt;
                cc.Move(dir * (speed * dt));
                ClampToArena();
                yield return null;
            }
            isDashing = false;
        }

        private void TryUsePotion()
        {
            if (potionsLeft <= 0 || currentHP >= maxHP) return;
            potionsLeft--;
            float heal = maxHP * 0.45f;
            currentHP = Mathf.Min(maxHP, currentHP + heal);
            DiabloAudioManager.Instance?.PlayPotion();
            DiabloFeedback.Instance?.SpawnBurst(transform.position + Vector3.up * 1.1f, new Color(0.95f, 0.16f, 0.22f), 14, 4.2f, 0.16f, 0.5f);
            DiabloFeedback.Instance?.SpawnStatusText(transform.position, $"+{Mathf.RoundToInt(heal)}", new Color(0.35f, 1.0f, 0.48f), 1.3f);
        }

        private int DealArcDamage(Vector3 origin, Vector3 forward, float radius, float halfAngleDeg, float baseDamage, float kbForce, DamageKind kind, float critChance)
        {
            var targets = new List<IDamageable>();
            var all = DiabloGameManager.Instance != null ? DiabloGameManager.Instance.ActiveEnemies : null;
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    var d = all[i];
                    if (d == null || d.IsDead) continue;
                    if (DiabloMath.InArc(origin, forward, d.Transform.position, radius, halfAngleDeg))
                    {
                        targets.Add(d);
                    }
                }
            }
            ApplyDamageToList(origin, targets, baseDamage, kbForce, kind, critChance);
            return targets.Count;
        }

        private int DealCircleDamage(Vector3 center, float radius, float baseDamage, float kbForce, DamageKind kind, float critChance)
        {
            var targets = new List<IDamageable>();
            var all = DiabloGameManager.Instance != null ? DiabloGameManager.Instance.ActiveEnemies : null;
            if (all != null)
            {
                for (int i = 0; i < all.Count; i++)
                {
                    var d = all[i];
                    if (d == null || d.IsDead) continue;
                    if (DiabloMath.Flat(d.Transform.position - center).magnitude <= radius)
                    {
                        targets.Add(d);
                    }
                }
            }
            ApplyDamageToList(center, targets, baseDamage, kbForce, kind, critChance);
            return targets.Count;
        }

        private void ApplyDamageToList(Vector3 origin, List<IDamageable> targets, float baseDamage, float kbForce, DamageKind kind, float critChance)
        {
            foreach (var t in targets)
            {
                bool isCrit = Random.value < critChance;
                float dmg = baseDamage * Random.Range(0.92f, 1.12f) * (isCrit ? 1.85f : 1f);
                Vector3 kbDir = DiabloMath.FlatDir(origin, t.Transform.position);
                t.TakeDamage(new DamageInfo(dmg, t.Transform.position + Vector3.up * 1.2f, kbDir, kbForce, Faction.Player, gameObject, kind, isCrit));
            }
        }

        public void TakeDamage(DamageInfo info)
        {
            if (isDead || invulnTimer > 0f) return;
            currentHP = Mathf.Max(0f, currentHP - info.amount);
            knockbackVel += info.knockbackDir * Mathf.Min(info.knockbackForce * 0.55f, 4.5f);
            if (knockbackVel.magnitude > 5.5f) knockbackVel = knockbackVel.normalized * 5.5f;

            Color flash = new Color(1.0f, 0.22f, 0.18f);
            rig?.TriggerHitFlash(flash, 0.12f);
            animBridge?.TriggerHitFlash(flash, 0.12f);
            DiabloFeedback.Instance?.SpawnDamageText(transform.position, info.amount, new Color(1.0f, 0.26f, 0.24f), info.isCrit);
            DiabloFeedback.Instance?.SpawnBurst(info.hitPoint, new Color(0.85f, 0.08f, 0.12f), 10, 4.5f, 0.15f, 0.35f);
            DiabloFeedback.Instance?.AddShake(info.kind == DamageKind.BossAttack ? 0.36f : 0.16f, 0.18f);

            if (currentHP <= 0f)
            {
                isDead = true;
                rig?.TriggerDeath();
                animBridge?.PlayDeath("Death");
                DiabloGameManager.Instance?.NotifyPlayerDied();
            }
        }

        private void ClampToArena()
        {
            Vector3 p = transform.position;
            Vector2 flat = new Vector2(p.x, p.z);
            bool changed = false;
            if (flat.magnitude > arenaRadius)
            {
                flat = flat.normalized * arenaRadius;
                p.x = flat.x;
                p.z = flat.y;
                changed = true;
            }
            if (p.y > 0.25f || p.y < -0.1f)
            {
                p.y = 0f;
                changed = true;
            }
            if (changed)
            {
                cc.enabled = false;
                transform.position = p;
                cc.enabled = true;
            }
        }

        private void UpdateCamera(float dt)
        {
            if (cameraRig == null) return;
            var gm = DiabloGameManager.Instance;
            Vector3 targetFocus;
            Vector3 desiredCamPos;

            if (gm != null && gm.IsEntrancePlaying)
            {
                // Dramatic cinematic angle framing the altar during Boss meteor entrance
                targetFocus = gm.EntranceCameraFocus;
                desiredCamPos = targetFocus + new Vector3(-5.8f, 9.2f, -13.2f);
            }
            else
            {
                targetFocus = transform.position + cameraLookOffset;
                desiredCamPos = transform.position + cameraOffset;
            }

            if (DiabloFeedback.Instance != null)
            {
                desiredCamPos += DiabloFeedback.Instance.GetCameraShakeOffset();
            }

            cameraRig.position = Vector3.SmoothDamp(cameraRig.position, desiredCamPos, ref camVelocity, 0.14f, 60f, dt);
            camLookPos = Vector3.Lerp(camLookPos, targetFocus, dt * 8f);
            cameraRig.LookAt(camLookPos);
        }
    }
}
