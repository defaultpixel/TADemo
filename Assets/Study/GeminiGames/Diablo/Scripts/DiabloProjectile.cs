using UnityEngine;

namespace GeminiGames.Diablo
{
    public class DiabloProjectile : MonoBehaviour
    {
        public Vector3 direction = Vector3.forward;
        public float speed = 10.5f;
        public float damage = 14f;
        public float lifetime = 3.2f;
        public float hitRadius = 0.85f;
        public GameObject owner;

        private float age;
        private float trailTimer;
        private bool destroyed;

        private void Update()
        {
            if (destroyed) return;
            float dt = Time.deltaTime;
            age += dt;
            transform.position += direction * (speed * dt);

            trailTimer -= dt;
            if (trailTimer <= 0f)
            {
                trailTimer = 0.06f;
                DiabloFeedback.Instance?.SpawnBurst(transform.position, new Color(1.0f, 0.42f, 0.10f), 2, 1.4f, 0.11f, 0.24f);
            }

            // Check hit against player
            var player = DiabloGameManager.Instance?.Player;
            if (player != null && !player.IsDead)
            {
                float d = DiabloMath.Flat(player.transform.position - transform.position).magnitude;
                if (d <= hitRadius)
                {
                    Explode(true);
                    Vector3 kbDir = DiabloMath.Flat(direction).normalized;
                    player.TakeDamage(new DamageInfo(
                        damage,
                        player.transform.position + Vector3.up * 1.1f,
                        kbDir,
                        2.5f,
                        Faction.Enemy,
                        owner,
                        DamageKind.Normal));
                    return;
                }
            }

            Vector2 flat = new Vector2(transform.position.x, transform.position.z);
            if (age >= lifetime || flat.magnitude > 22.8f)
            {
                Explode(false);
            }
        }

        private void Explode(bool hitPlayer)
        {
            if (destroyed) return;
            destroyed = true;
            DiabloAudioManager.Instance?.PlayFireballHit();
            DiabloFeedback.Instance?.SpawnBurst(
                transform.position,
                hitPlayer ? new Color(1.0f, 0.26f, 0.08f) : new Color(1.0f, 0.46f, 0.14f),
                hitPlayer ? 14 : 8,
                hitPlayer ? 5.2f : 3.4f,
                0.14f,
                0.35f);
            DiabloFeedback.Instance?.SpawnShockwaveRing(transform.position, 0.2f, 1.6f, new Color(1.0f, 0.36f, 0.08f), 0.28f, 0.45f);
            Destroy(gameObject);
        }
    }
}
