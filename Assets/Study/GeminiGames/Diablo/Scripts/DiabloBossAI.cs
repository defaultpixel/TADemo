using System.Collections;
using UnityEngine;

namespace GeminiGames.Diablo
{
    public class DiabloBossAI : MonoBehaviour, IDamageable
    {
        public string bossName = "灰烬铁王 · 玛拉科尔";
        public string bossTitle = "MALAKOR, LORD OF ASHEN IRON";
        public float maxHP = 1350f;
        public float moveSpeed = 3.25f;
        public float arenaRadius = 20.0f;
        public Vector3 altarSpawnPos = new Vector3(0f, 0.16f, 6.2f);

        public DiabloCharacterRig rig;
        public DiabloAnimatorBridge animBridge;
        public Light coreLight;

        public Faction Faction => Faction.Enemy;
        public bool IsDead => isDead;
        public float CurrentHP => currentHP;
        public float MaxHP => maxHP;
        public Transform Transform => transform;

        public bool IsEngaged => engaged;
        public bool IsEntering => isEntering;
        public int CurrentPhase => phase;

        private float currentHP;
        private bool isDead;
        private bool engaged;
        private bool isEntering;
        private bool isPerformingAttack;
        private int phase = 1;
        private float attackCooldown = 1.6f;
        private int attackCounter;
        private float summonCooldown = 9.0f;
        private Vector3 knockbackVel;
        private Transform player;

        private void Awake()
        {
            if (rig == null) rig = GetComponentInChildren<DiabloCharacterRig>();
            if (animBridge == null) animBridge = GetComponentInChildren<DiabloAnimatorBridge>();
            currentHP = maxHP;
        }

        private void Start()
        {
            DiabloGameManager.Instance?.RegisterBoss(this);
            if (DiabloGameManager.Instance?.Player != null)
            {
                player = DiabloGameManager.Instance.Player.transform;
                var myCol = GetComponent<Collider>();
                var pCol = DiabloGameManager.Instance.Player.GetComponent<Collider>();
                if (myCol != null && pCol != null) Physics.IgnoreCollision(myCol, pCol, true);
            }
        }

        private void OnDestroy()
        {
            DiabloGameManager.Instance?.UnregisterEnemy(this);
        }

        public void BeginGrandEntrance()
        {
            if (engaged || isEntering) return;
            gameObject.SetActive(true);
            transform.position = altarSpawnPos + Vector3.up * 26f;
            transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            isEntering = true;
            DiabloGameManager.Instance?.RegisterEnemy(this, isMinion: false, isRanged: false);
            StartCoroutine(GrandEntranceRoutine());
        }

        private IEnumerator GrandEntranceRoutine()
        {
            DiabloGameManager.Instance?.SetEntranceState(true, altarSpawnPos + Vector3.up * 2.2f);
            DiabloAudioManager.Instance?.PlayBossEntrance();

            // 1. Altar ignition & towering crimson-gold fire pillar (1.5s)
            DiabloFeedback.Instance?.SpawnFirePillar(altarSpawnPos, 2.8f, 22f, new Color(1.0f, 0.30f, 0.06f), 2.1f);
            DiabloFeedback.Instance?.SpawnShockwaveRing(altarSpawnPos, 0.8f, 9.5f, new Color(1.0f, 0.42f, 0.10f), 1.35f, 0.30f);
            DiabloFeedback.Instance?.CreateTelegraphCircle(altarSpawnPos, 5.8f, new Color(1.0f, 0.22f, 0.06f), 1.50f);
            DiabloFeedback.Instance?.AddShake(0.24f, 1.45f);

            float t = 0f;
            float preDelay = 1.15f;
            while (t < preDelay)
            {
                t += Time.deltaTime;
                if (coreLight != null) coreLight.intensity = Mathf.Lerp(1f, 10f, t / preDelay);
                yield return null;
            }

            // 2. Blazing meteor descent from the sky (0.38s)
            float fallDur = 0.38f;
            Vector3 startAir = altarSpawnPos + Vector3.up * 26f;
            t = 0f;
            while (t < fallDur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / fallDur);
                transform.position = Vector3.Lerp(startAir, altarSpawnPos, u * u);
                if (Random.value < 0.7f)
                {
                    DiabloFeedback.Instance?.SpawnBurst(transform.position + Vector3.up * 1.5f, new Color(1.0f, 0.42f, 0.10f), 4, 4.5f, 0.25f, 0.35f);
                }
                yield return null;
            }

            // 3. Cataclysmic impact on altar!
            transform.position = altarSpawnPos;
            DiabloFeedback.Instance?.SpawnCracksDecal(altarSpawnPos, 6.2f, new Color(1.0f, 0.38f, 0.08f), 4.8f);
            DiabloFeedback.Instance?.SpawnShockwaveRing(altarSpawnPos, 0.6f, 13.5f, new Color(1.0f, 0.32f, 0.08f), 0.75f, 0.28f);
            DiabloFeedback.Instance?.SpawnShockwaveRing(altarSpawnPos, 0.4f, 9.2f, new Color(1.0f, 0.72f, 0.24f), 0.55f, 0.35f);
            DiabloFeedback.Instance?.SpawnBurst(altarSpawnPos + Vector3.up * 0.8f, new Color(1.0f, 0.40f, 0.10f), 38, 10.5f, 0.28f, 0.85f);
            DiabloFeedback.Instance?.AddShake(0.65f, 0.55f);
            DiabloFeedback.Instance?.Hitstop(0.085f, 0.08f);
            DiabloAudioManager.Instance?.PlayBossRoar();

            // Damage player if standing right on top of the altar during impact
            var p = DiabloGameManager.Instance?.Player;
            if (p != null && !p.IsDead)
            {
                float d = DiabloMath.Flat(p.transform.position - altarSpawnPos).magnitude;
                if (d <= 5.6f)
                {
                    Vector3 kb = DiabloMath.FlatDir(altarSpawnPos, p.transform.position);
                    p.TakeDamage(new DamageInfo(22f, p.transform.position + Vector3.up * 1.1f, kb, 7.5f, Faction.Enemy, gameObject, DamageKind.BossAttack));
                }
            }

            // 4. Taunt roar beat before battle resumes
            animBridge?.PlayAction("Taunt", 1.15f, 0.06f, 1.0f);
            DiabloFeedback.Instance?.SpawnStatusText(altarSpawnPos + Vector3.up * 4.5f, "灰烬铁王 · 玛拉科尔 降临!", new Color(1.0f, 0.48f, 0.14f), 1.65f);
            yield return new WaitForSeconds(1.15f);

            isEntering = false;
            engaged = true;
            attackCooldown = 1.15f;
            DiabloGameManager.Instance?.SetEntranceState(false, Vector3.zero);
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (isDead)
            {
                rig?.Animate(0f, dt);
                animBridge?.Tick(0f, dt);
                return;
            }

            if (isEntering)
            {
                animBridge?.Tick(0f, dt);
                return;
            }

            if (!engaged) return;

            if (player == null && DiabloGameManager.Instance?.Player != null)
            {
                player = DiabloGameManager.Instance.Player.transform;
            }
            if (player == null) return;

            if (coreLight != null)
            {
                float baseI = phase == 2 ? 8.5f : 4.2f;
                coreLight.intensity = baseI + Mathf.Sin(Time.time * (phase == 2 ? 7.5f : 3.2f)) * 1.6f;
            }

            if (knockbackVel.sqrMagnitude > 0.01f)
            {
                transform.position += knockbackVel * dt;
                knockbackVel = Vector3.Lerp(knockbackVel, Vector3.zero, dt * 12f);
                ClampToArena();
            }

            if (isPerformingAttack)
            {
                rig?.Animate(0.15f, dt);
                animBridge?.Tick(0.1f, dt);
                return;
            }

            attackCooldown -= dt;
            if (phase == 2) summonCooldown -= dt;

            float dist = DiabloMath.Flat(player.position - transform.position).magnitude;
            Vector3 dir = DiabloMath.FlatDir(transform.position, player.position);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 6.5f);

            float speedRatio = 0f;
            if (dist > 5.0f)
            {
                float spd = moveSpeed * (phase == 2 ? 1.28f : 1.0f);
                transform.position += dir * (spd * dt);
                ClampToArena();
                speedRatio = 1f;
            }

            if (attackCooldown <= 0f)
            {
                ChooseNextAttack(dist);
            }

            rig?.Animate(speedRatio, dt);
            animBridge?.Tick(speedRatio, dt);
        }

        private void ChooseNextAttack(float dist)
        {
            attackCounter++;
            if (phase == 2 && summonCooldown <= 0f && (DiabloGameManager.Instance?.ActiveMinionEnemiesCount ?? 0) < 3)
            {
                StartCoroutine(DoSummonGhouls());
                summonCooldown = 14f;
                return;
            }

            if (phase == 2 && attackCounter % 3 == 0) StartCoroutine(DoAshenNova());
            else if (dist > 6.4f || attackCounter % 2 == 0) StartCoroutine(DoLeapSlam());
            else StartCoroutine(DoSweepingCleave());
        }

        private IEnumerator DoSweepingCleave()
        {
            isPerformingAttack = true;
            Vector3 aimDir = DiabloMath.FlatDir(transform.position, player.position);
            transform.rotation = Quaternion.LookRotation(aimDir);

            float telegraph = phase == 2 ? 0.78f : 1.02f;
            float radius = 6.8f;
            float arcDeg = 140f;

            DiabloFeedback.Instance?.CreateTelegraphSector(transform.position, aimDir, radius, arcDeg, new Color(0.96f, 0.18f, 0.12f), telegraph);
            yield return new WaitForSeconds(telegraph);
            if (isDead) { isPerformingAttack = false; yield break; }

            rig?.TriggerAttack(0, 0.36f);
            animBridge?.PlayAction("AttackSlice", 0.58f, 0.06f, 1.0f);
            DiabloAudioManager.Instance?.PlaySwing();
            DiabloFeedback.Instance?.SpawnSlashArc(transform.position, aimDir, radius, arcDeg, new Color(1.0f, 0.32f, 0.08f), 0.30f, 0.35f, -10f);
            DiabloFeedback.Instance?.AddShake(0.32f, 0.22f);

            var p = DiabloGameManager.Instance?.Player;
            if (p != null && !p.IsDead && DiabloMath.InArc(transform.position, aimDir, p.transform.position, radius, arcDeg * 0.5f))
            {
                p.TakeDamage(new DamageInfo(34f * (phase == 2 ? 1.2f : 1f), p.transform.position + Vector3.up * 1.1f, aimDir, 6.5f, Faction.Enemy, gameObject, DamageKind.BossAttack));
            }

            yield return new WaitForSeconds(0.55f);
            attackCooldown = phase == 2 ? 1.25f : 1.75f;
            isPerformingAttack = false;
        }

        private IEnumerator DoLeapSlam()
        {
            isPerformingAttack = true;
            Vector3 startPos = transform.position;
            Vector3 targetPos = new Vector3(player.position.x, 0f, player.position.z);
            Vector2 flatT = new Vector2(targetPos.x, targetPos.z);
            if (flatT.magnitude > arenaRadius - 1.5f)
            {
                flatT = flatT.normalized * (arenaRadius - 1.5f);
                targetPos = new Vector3(flatT.x, 0f, flatT.y);
            }

            float telegraph = phase == 2 ? 0.95f : 1.2f;
            float slamRadius = 4.6f;

            DiabloFeedback.Instance?.CreateTelegraphCircle(targetPos, slamRadius, new Color(1.0f, 0.24f, 0.08f), telegraph);

            float t = 0f;
            while (t < telegraph)
            {
                if (isDead) { isPerformingAttack = false; yield break; }
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / telegraph);
                if (u > 0.38f)
                {
                    float airU = (u - 0.38f) / 0.62f;
                    Vector3 pos = Vector3.Lerp(startPos, targetPos, airU);
                    pos.y = Mathf.Sin(airU * Mathf.PI) * 5.2f;
                    transform.position = pos;
                }
                yield return null;
            }

            transform.position = new Vector3(targetPos.x, 0f, targetPos.z);
            rig?.TriggerAttack(2, 0.34f);
            animBridge?.PlayAction("AttackChop", 0.52f, 0.05f, 1.15f);
            DiabloAudioManager.Instance?.PlayHotASlam();
            DiabloFeedback.Instance?.SpawnCracksDecal(targetPos, slamRadius, new Color(1.0f, 0.32f, 0.06f), 2.8f);
            DiabloFeedback.Instance?.SpawnShockwaveRing(targetPos, 0.6f, slamRadius * 1.15f, new Color(1.0f, 0.38f, 0.10f), 0.48f, 0.45f);
            DiabloFeedback.Instance?.SpawnBurst(targetPos + Vector3.up * 0.4f, new Color(1.0f, 0.42f, 0.1f), 26, 8.8f, 0.24f, 0.55f);
            DiabloFeedback.Instance?.AddShake(0.48f, 0.32f);

            var playerCtrl = DiabloGameManager.Instance?.Player;
            if (playerCtrl != null && !playerCtrl.IsDead)
            {
                float d = DiabloMath.Flat(playerCtrl.transform.position - targetPos).magnitude;
                if (d <= slamRadius)
                {
                    Vector3 kbDir = DiabloMath.FlatDir(targetPos, playerCtrl.transform.position);
                    playerCtrl.TakeDamage(new DamageInfo(40f, playerCtrl.transform.position + Vector3.up * 1.1f, kbDir, 8.5f, Faction.Enemy, gameObject, DamageKind.BossAttack));
                }
            }

            yield return new WaitForSeconds(0.55f);
            attackCooldown = phase == 2 ? 1.4f : 1.9f;
            isPerformingAttack = false;
        }

        private IEnumerator DoAshenNova()
        {
            isPerformingAttack = true;
            animBridge?.PlayAction("Cast", 1.05f, 0.08f, 0.9f);
            DiabloFeedback.Instance?.SpawnStatusText(transform.position + Vector3.up * 3.5f, "燃尽新星!", new Color(1.0f, 0.3f, 0.1f), 1.4f);
            DiabloFeedback.Instance?.CreateTelegraphCircle(transform.position, 8.2f, new Color(1.0f, 0.36f, 0.08f), 1.05f);
            yield return new WaitForSeconds(1.05f);
            if (isDead) { isPerformingAttack = false; yield break; }

            DiabloAudioManager.Instance?.PlayBossRoar();
            for (int r = 0; r < 3; r++)
            {
                DiabloFeedback.Instance?.SpawnShockwaveRing(transform.position, 0.8f + r * 0.6f, 8.8f + r * 1.0f, new Color(1.0f, 0.38f - r * 0.08f, 0.08f), 0.52f + r * 0.08f, 0.32f);
            }
            DiabloFeedback.Instance?.SpawnBurst(transform.position + Vector3.up * 1.5f, new Color(1.0f, 0.42f, 0.12f), 32, 9.5f, 0.22f, 0.65f);
            DiabloFeedback.Instance?.AddShake(0.52f, 0.35f);

            var p = DiabloGameManager.Instance?.Player;
            if (p != null && !p.IsDead && DiabloMath.Flat(p.transform.position - transform.position).magnitude <= 8.5f)
            {
                Vector3 kbDir = DiabloMath.FlatDir(transform.position, p.transform.position);
                p.TakeDamage(new DamageInfo(38f, p.transform.position + Vector3.up * 1.1f, kbDir, 9.5f, Faction.Enemy, gameObject, DamageKind.BossAttack));
            }

            yield return new WaitForSeconds(0.65f);
            attackCooldown = 1.6f;
            isPerformingAttack = false;
        }

        private IEnumerator DoSummonGhouls()
        {
            isPerformingAttack = true;
            animBridge?.PlayAction("Summon", 0.9f, 0.08f, 1.0f);
            DiabloFeedback.Instance?.SpawnStatusText(transform.position + Vector3.up * 3.5f, "召唤灰烬仆从!", new Color(1.0f, 0.52f, 0.18f), 1.35f);
            DiabloFeedback.Instance?.SpawnShockwaveRing(transform.position, 1.0f, 7.5f, new Color(0.95f, 0.28f, 0.55f), 0.55f, 0.3f);
            yield return new WaitForSeconds(0.65f);
            if (!isDead)
            {
                DiabloGameManager.Instance?.SpawnGhoulSummons(transform.position, 2);
            }
            yield return new WaitForSeconds(0.45f);
            attackCooldown = 1.4f;
            isPerformingAttack = false;
        }

        public void TakeDamage(DamageInfo info)
        {
            if (isDead || isEntering || !engaged) return;

            currentHP = Mathf.Max(0f, currentHP - info.amount);
            knockbackVel += info.knockbackDir * (info.knockbackForce * 0.16f);

            Color flash = info.isCrit ? new Color(1f, 0.85f, 0.28f) : new Color(1f, 0.42f, 0.22f);
            rig?.TriggerHitFlash(flash, 0.09f);
            animBridge?.TriggerHitFlash(flash, 0.09f);

            Color dmgCol = info.isCrit ? new Color(1.0f, 0.84f, 0.22f) :
                           info.kind == DamageKind.Skill ? new Color(1.0f, 0.62f, 0.16f) :
                           new Color(0.98f, 0.94f, 0.88f);
            DiabloFeedback.Instance?.SpawnDamageText(transform.position + Vector3.up * 2.2f, info.amount, dmgCol, info.isCrit);
            DiabloFeedback.Instance?.SpawnBurst(info.hitPoint, new Color(1.0f, 0.42f, 0.12f), 12, 5.5f, 0.16f, 0.35f);

            if (phase == 1 && currentHP > 0f && currentHP <= maxHP * 0.5f)
            {
                phase = 2;
                summonCooldown = 2.0f;
                DiabloAudioManager.Instance?.PlayBossRoar();
                DiabloFeedback.Instance?.SpawnStatusText(transform.position + Vector3.up * 4.0f, "第二阶段 · 燃尽狂暴!", new Color(1.0f, 0.24f, 0.1f), 1.65f);
                DiabloFeedback.Instance?.SpawnShockwaveRing(transform.position, 1.0f, 11.5f, new Color(1.0f, 0.22f, 0.08f), 0.65f, 0.35f);
                DiabloFeedback.Instance?.AddShake(0.55f, 0.42f);
                DiabloFeedback.Instance?.Hitstop(0.08f);
            }

            if (currentHP <= 0f) Die();
        }

        private void Die()
        {
            isDead = true;
            isPerformingAttack = false;
            rig?.TriggerDeath();
            animBridge?.PlayDeath("Death");
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
            if (coreLight != null) coreLight.intensity = 0f;
            DiabloFeedback.Instance?.SpawnShockwaveRing(transform.position, 1.0f, 14.5f, new Color(1.0f, 0.5f, 0.15f), 0.95f, 0.35f);
            DiabloFeedback.Instance?.SpawnBurst(transform.position + Vector3.up * 2.2f, new Color(1.0f, 0.45f, 0.12f), 42, 10f, 0.28f, 1.1f);
            DiabloFeedback.Instance?.AddShake(0.65f, 0.55f);
            DiabloFeedback.Instance?.Hitstop(0.11f, 0.06f);
            DiabloAudioManager.Instance?.PlayVictory();
            DiabloGameManager.Instance?.NotifyBossDied();
        }

        private void ClampToArena()
        {
            Vector3 p = transform.position;
            p.y = 0f;
            Vector2 flat = new Vector2(p.x, p.z);
            if (flat.magnitude > arenaRadius)
            {
                flat = flat.normalized * arenaRadius;
                transform.position = new Vector3(flat.x, 0f, flat.y);
            }
            else
            {
                transform.position = p;
            }
        }
    }
}
