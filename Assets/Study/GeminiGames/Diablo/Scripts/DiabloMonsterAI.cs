using System.Collections;
using UnityEngine;

namespace GeminiGames.Diablo
{
    public class DiabloMonsterAI : MonoBehaviour, IDamageable
    {
        public string displayName = "灰烬骷髅战士";
        public float maxHP = 105f;
        public float moveSpeed = 3.55f;
        public float aggroRange = 6.8f;
        public float attackRange = 2.35f;
        public float stopDistance = 1.65f;
        public float attackDamage = 14f;
        public float telegraphTime = 0.62f;
        public float attackCooldown = 1.55f;
        public float arenaRadius = 21.0f;
        public bool countsAsInitialMinion = true;

        public DiabloCharacterRig rig;
        public DiabloAnimatorBridge animBridge;

        public Faction Faction => Faction.Enemy;
        public bool IsDead => isDead;
        public float CurrentHP => currentHP;
        public float MaxHP => maxHP;
        public Transform Transform => transform;

        private enum State { Idle, Chase, Telegraph, Recover, Dead }
        private State state = State.Idle;
        private float currentHP;
        private bool isDead;
        private float stateTimer;
        private float cdTimer;
        private Vector3 attackDir;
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
            DiabloGameManager.Instance?.RegisterEnemy(this, isMinion: countsAsInitialMinion, isRanged: false);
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

        private void Update()
        {
            float dt = Time.deltaTime;
            if (isDead)
            {
                rig?.Animate(0f, dt);
                animBridge?.Tick(0f, dt);
                return;
            }

            if (player == null && DiabloGameManager.Instance?.Player != null)
            {
                player = DiabloGameManager.Instance.Player.transform;
            }
            if (player == null) return;

            if (cdTimer > 0f) cdTimer -= dt;

            if (knockbackVel.sqrMagnitude > 0.01f)
            {
                transform.position += knockbackVel * dt;
                knockbackVel = Vector3.Lerp(knockbackVel, Vector3.zero, dt * 10f);
                ClampToArena();
            }

            float dist = DiabloMath.Flat(player.position - transform.position).magnitude;
            float speedRatio = 0f;

            switch (state)
            {
                case State.Idle:
                    if (dist <= aggroRange) state = State.Chase;
                    break;

                case State.Chase:
                    if (dist <= attackRange && cdTimer <= 0f)
                    {
                        attackDir = DiabloMath.FlatDir(transform.position, player.position);
                        transform.rotation = Quaternion.LookRotation(attackDir);
                        state = State.Telegraph;
                        stateTimer = telegraphTime;
                        DiabloFeedback.Instance?.CreateTelegraphSector(transform.position, attackDir, attackRange + 0.45f, 95f, new Color(0.95f, 0.22f, 0.14f), telegraphTime);
                    }
                    else
                    {
                        Vector3 dir = DiabloMath.FlatDir(transform.position, player.position);
                        if (dist > stopDistance)
                        {
                            transform.position += dir * (moveSpeed * dt);
                            speedRatio = 1f;
                        }
                        ApplySeparation(dt);
                        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 10f);
                        ClampToArena();
                    }
                    break;

                case State.Telegraph:
                    stateTimer -= dt;
                    if (stateTimer <= 0f)
                    {
                        PerformSlash();
                        state = State.Recover;
                        stateTimer = 0.48f;
                        cdTimer = attackCooldown;
                    }
                    break;

                case State.Recover:
                    stateTimer -= dt;
                    if (stateTimer <= 0f) state = State.Chase;
                    break;
            }

            rig?.Animate(speedRatio, dt);
            animBridge?.Tick(speedRatio, dt);
        }

        private void PerformSlash()
        {
            rig?.TriggerAttack(0, 0.24f);
            animBridge?.PlayAction("Attack", 0.45f, 0.06f, 1.15f);
            DiabloFeedback.Instance?.SpawnSlashArc(transform.position, attackDir, attackRange + 0.35f, 95f, new Color(0.95f, 0.2f, 0.12f), 0.18f, 0.48f, -12f);

            var playerCtrl = DiabloGameManager.Instance?.Player;
            if (playerCtrl != null && !playerCtrl.IsDead)
            {
                if (DiabloMath.InArc(transform.position, attackDir, playerCtrl.transform.position, attackRange + 0.55f, 52f))
                {
                    Vector3 kbDir = DiabloMath.FlatDir(transform.position, playerCtrl.transform.position);
                    playerCtrl.TakeDamage(new DamageInfo(attackDamage, playerCtrl.transform.position + Vector3.up * 1.1f, kbDir, 3.5f, Faction.Enemy, gameObject, DamageKind.Normal));
                }
            }
        }

        public void TakeDamage(DamageInfo info)
        {
            if (isDead) return;
            currentHP = Mathf.Max(0f, currentHP - info.amount);
            knockbackVel += info.knockbackDir * info.knockbackForce;

            if (state == State.Idle) state = State.Chase;

            Color flash = info.isCrit ? new Color(1f, 0.85f, 0.28f) : new Color(1f, 0.36f, 0.22f);
            rig?.TriggerHitFlash(flash, 0.1f);
            animBridge?.TriggerHitFlash(flash, 0.1f);
            if (state != State.Telegraph) animBridge?.PlayAction("Hit", 0.24f, 0.05f, 1.25f);

            Color dmgCol = info.isCrit ? new Color(1.0f, 0.84f, 0.20f) :
                           info.kind == DamageKind.Skill ? new Color(1.0f, 0.62f, 0.16f) :
                           new Color(0.96f, 0.94f, 0.9f);
            DiabloFeedback.Instance?.SpawnDamageText(transform.position, info.amount, dmgCol, info.isCrit);
            DiabloFeedback.Instance?.SpawnBurst(info.hitPoint, new Color(0.86f, 0.16f, 0.12f), 10, 5.2f, 0.14f, 0.36f);

            if (currentHP <= 0f) Die();
        }

        private void Die()
        {
            isDead = true;
            state = State.Dead;
            rig?.TriggerDeath();
            animBridge?.PlayDeath("Death");
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
            DiabloFeedback.Instance?.SpawnBurst(transform.position + Vector3.up * 0.9f, new Color(1.0f, 0.38f, 0.12f), 20, 6.4f, 0.18f, 0.65f);
            DiabloGameManager.Instance?.NotifyEnemyKilled(this);
            StartCoroutine(SinkAndDestroy());
        }

        private IEnumerator SinkAndDestroy()
        {
            yield return new WaitForSeconds(1.2f);
            float t = 0f;
            Vector3 startPos = transform.position;
            while (t < 1.2f)
            {
                t += Time.deltaTime;
                transform.position = startPos + Vector3.down * (t * 0.9f);
                yield return null;
            }
            Destroy(gameObject);
        }

        private void ApplySeparation(float dt)
        {
            Vector3 push = Vector3.zero;
            if (player != null)
            {
                Vector3 diff = DiabloMath.Flat(transform.position - player.position);
                float d = diff.magnitude;
                if (d < 1.35f && d > 0.001f) push += diff.normalized * ((1.35f - d) * 4.5f);
            }
            var enemies = DiabloGameManager.Instance != null ? DiabloGameManager.Instance.ActiveEnemies : null;
            if (enemies != null)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    var e = enemies[i];
                    if (e == null || e.IsDead || e.Transform == transform) continue;
                    Vector3 diff = DiabloMath.Flat(transform.position - e.Transform.position);
                    float d = diff.magnitude;
                    float minD = e is DiabloBossAI ? 2.4f : 1.4f;
                    if (d < minD && d > 0.001f) push += diff.normalized * ((minD - d) * 3.8f);
                }
            }
            if (push.sqrMagnitude > 0.0001f)
            {
                transform.position += Vector3.ClampMagnitude(push, 5.5f) * dt;
            }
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
