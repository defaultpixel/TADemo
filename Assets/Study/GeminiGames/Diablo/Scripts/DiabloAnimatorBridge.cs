using UnityEngine;

namespace GeminiGames.Diablo
{
    public class DiabloAnimatorBridge : MonoBehaviour
    {
        public Animator animator;
        public Renderer[] flashRenderers;

        public string idleState = "Idle";
        public string runState = "Run";
        public float baseAnimSpeed = 1f;

        private string currentLocomotion = "";
        private float actionLockTimer;
        private float flashTimer;
        private bool isDead;
        private Color[] originalBaseColors;

        private void Awake()
        {
            if (animator == null) animator = GetComponentInChildren<Animator>();
            RefreshRenderers();
        }

        public void RefreshRenderers()
        {
            if (flashRenderers == null || flashRenderers.Length == 0)
            {
                flashRenderers = GetComponentsInChildren<Renderer>(true);
            }
        }

        public void TriggerHitFlash(Color color, float duration = 0.1f)
        {
            RefreshRenderers();
            flashTimer = duration;
            var block = new MaterialPropertyBlock();
            for (int i = 0; i < flashRenderers.Length; i++)
            {
                var r = flashRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", color);
                block.SetColor("_EmissionColor", color * 0.65f);
                r.SetPropertyBlock(block);
            }
        }

        public void PlayAction(string stateName, float lockDuration, float crossFade = 0.08f, float speed = 1f)
        {
            if (isDead || animator == null) return;
            actionLockTimer = Mathf.Max(0.08f, lockDuration);
            currentLocomotion = "";
            animator.speed = speed * baseAnimSpeed;
            animator.CrossFadeInFixedTime(stateName, crossFade, 0, 0f);
        }

        public void PlayDeath(string stateName = "Death")
        {
            if (isDead) return;
            isDead = true;
            actionLockTimer = 99f;
            if (animator != null)
            {
                animator.speed = 1f;
                animator.CrossFadeInFixedTime(stateName, 0.1f, 0, 0f);
            }
        }

        public void Tick(float moveSpeedRatio, float dt)
        {
            if (flashTimer > 0f)
            {
                flashTimer -= dt;
                if (flashTimer <= 0f)
                {
                    DiabloMath.ClearRenderersBlock(flashRenderers);
                }
            }

            if (isDead || animator == null) return;

            if (actionLockTimer > 0f)
            {
                actionLockTimer -= dt;
                return;
            }

            animator.speed = baseAnimSpeed;
            string desired = moveSpeedRatio > 0.15f ? runState : idleState;
            if (desired != currentLocomotion)
            {
                currentLocomotion = desired;
                animator.CrossFadeInFixedTime(desired, 0.12f, 0);
            }
        }
    }
}
