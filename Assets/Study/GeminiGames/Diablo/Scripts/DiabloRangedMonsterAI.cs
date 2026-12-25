using System.Collections;
using UnityEngine;

namespace GeminiGames.Diablo
{
    public class DiabloRangedMonsterAI : MonoBehaviour, IDamageable
    {
        public string displayName = "余烬侍僧";
        public float maxHP = 72f;
        public float moveSpeed = 3.2f;
        public float preferredMinRange = 6.2f;
        public float preferredMaxRange = 11.5f;
        public float aggroRange = 10.5f;
        public float castDamage = 15f;
        public float castTelegraph = 0.72f;
        public float castCooldown = 2.6f;
        public float projectileSpeed = 10.2f;
        public float arenaRadius = 20.5f;

        public DiabloAnimatorBridge animBridge;
        public Transform castOrigin;

        public Faction Faction => Faction.Enemy;
        public bool IsDead => isDead;
        public float CurrentHP => currentHP;
        public float MaxHP => maxHP;
        public Transform Transform => transform;

        private enum State { Idle, Position, Casting, Recover, Dead }
        private State state = State.Idle;
        private float currentHP;
        private bool isDead;
        private float stateTimer;
        private float cdTimer;
        private Vector3 aimDir;
        private Vector3 knockbackVel;
        private Transform player;

        private void Awake()
        {
            if (animBridge == null) animBridge = GetComponentInChildren<DiabloAnimatorBridge>();
            currentHP = maxHP;
        }

        private void Start()
        {
            DiabloGameManager.Instance?.RegisterEnemy(this, isMinion: true, isRanged: true);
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
            Vector3 toPlayer = DiabloMath.FlatDir(transform.position, player.position);
            float speedRatio = 0f;

            switch (state)
            {
                case State.Idle:
                    if (dist <= aggroRange) state = State.Position;
                    break;

                case State.Position:
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer), dt * 9f);
                    if (dist < preferredMinRange)
                    {
                        // Kite backwards away from Barbarian
                        transform.position -= toPlayer * (moveSpeed * dt);
                        speedRatio = 1f;
                    }
                    else if (dist > preferredMaxRange)
                    {
                        transform.position += toPlayer * (moveSpeed * dt);
                        speedRatio = 1f;
                    }
                    else if (cdTimer <= 0f)
                    {
                        aimDir = toPlayer;
                        transform.rotation = Quaternion.LookRotation(aimDir);
                        state = State.Casting;
                        stateTimer = castTelegraph;
                        animBridge?.PlayAction("Cast", castTelegraph + 0.25f, 0.08f, 1.0f);
                        Vector3 orbPos = castOrigin != null ? castOrigin.position : transform.position + Vector3.up * 1.45f + aimDir * 0.6f;
                        DiabloFeedback.Instance?.SpawnBurst(orbPos, new Color(1.0f, 0.42f, 0.12f), 8, 2.2f, 0.12f, castTelegraph * 0.85f);
                        DiabloFeedback.Instance?.CreateTelegraphLine(transform.position, aimDir, 12.5f, 0.55f, new Color(1.0f, 0.34f, 0.08f), castTelegraph);
                    }
                    ApplySeparation(dt);
                    ClampToArena();
                    break;

                case State.Casting:
                    stateTimer -= dt;
                    aimDir = DiabloMath.FlatDir(transform.position, player.position);
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(aimDir), dt * 5f);
                    if (stateTimer <= 0f)
                    {
                        FireHellbolt();
                        state = State.Recover;
                        stateTimer = 0.55f;
                        cdTimer = castCooldown;
                    }
                    break;

                case State.Recover:
                    stateTimer -= dt;
                    if (stateTimer <= 0f) state = State.Position;
                    break;
            }

            animBridge?.Tick(speedRatio, dt);
        }

        private void FireHellbolt()
        {
            DiabloAudioManager.Instance?.PlayFireballCast();
            Vector3 spawnPos = castOrigin != null ? castOrigin.position : transform.position + Vector3.up * 1.35f + aimDir * 0.65f;
            spawnPos.y = 1.15f;

            var bolt = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bolt.name = "FX_HellfireBolt";
            Destroy(bolt.GetComponent<Collider>());
            bolt.transform.position = spawnPos;
            bolt.transform.localScale = Vector3.one * 0.44f;

            var mr = bolt.GetComponent<MeshRenderer>();
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) unlit = Shader.Find("Unlit/Color");
            var mat = new Material(unlit);
            mat.SetColor("_BaseColor", new Color(4.8f, 1.05f, 0.16f, 1f));
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var light = bolt.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1.0f, 0.42f, 0.10f);
            light.intensity = 4.5f;
            light.range = 6.5f;
            light.shadows = LightShadows.None;

            var proj = bolt.AddComponent<DiabloProjectile>();
            proj.direction = aimDir;
            proj.speed = projectileSpeed;
            proj.damage = castDamage;
            proj.owner = gameObject;
        }

        public void TakeDamage(DamageInfo info)
        {
            if (isDead) return;
            currentHP = Mathf.Max(0f, currentHP - info.amount);
            knockbackVel += info.knockbackDir * info.knockbackForce;
            if (state == State.Idle) state = State.Position;

            animBridge?.TriggerHitFlash(info.isCrit ? new Color(1f, 0.85f, 0.25f) : new Color(1f, 0.42f, 0.22f), 0.11f);
            if (state != State.Casting) animBridge?.PlayAction("Hit", 0.26f, 0.05f, 1.25f);

            Color dmgCol = info.isCrit ? new Color(1.0f, 0.84f, 0.20f) :
                           info.kind == DamageKind.Skill ? new Color(1.0f, 0.62f, 0.16f) :
                           new Color(0.96f, 0.94f, 0.90f);
            DiabloFeedback.Instance?.SpawnDamageText(transform.position, info.amount, dmgCol, info.isCrit);
            DiabloFeedback.Instance?.SpawnBurst(info.hitPoint, new Color(1.0f, 0.36f, 0.12f), 10, 5.2f, 0.14f, 0.36f);

            if (currentHP <= 0f) Die();
        }

        private void Die()
        {
            isDead = true;
            state = State.Dead;
            animBridge?.PlayDeath("Death");
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = false;
            DiabloFeedback.Instance?.SpawnBurst(transform.position + Vector3.up * 1.0f, new Color(1.0f, 0.42f, 0.12f), 20, 6.2f, 0.18f, 0.65f);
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
            var enemies = DiabloGameManager.Instance != null ? DiabloGameManager.Instance.ActiveEnemies : null;
            if (enemies != null)
            {
                for (int i = 0; i < enemies.Count; i++)
                {
                    var e = enemies[i];
                    if (e == null || e.IsDead || e.Transform == transform) continue;
                    Vector3 diff = DiabloMath.Flat(transform.position - e.Transform.position);
                    float d = diff.magnitude;
                    if (d < 1.6f && d > 0.001f) push += diff.normalized * ((1.6f - d) * 3.8f);
                }
            }
            if (push.sqrMagnitude > 0.0001f)
            {
                transform.position += Vector3.ClampMagnitude(push, 4.5f) * dt;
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
