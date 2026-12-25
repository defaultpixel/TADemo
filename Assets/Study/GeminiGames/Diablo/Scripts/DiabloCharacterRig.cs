using UnityEngine;

namespace GeminiGames.Diablo
{
    public class DiabloCharacterRig : MonoBehaviour
    {
        public Transform bodyPivot;
        public Transform head;
        public Transform rightArmPivot;
        public Transform leftArmPivot;
        public Transform weaponPivot;
        public Transform rightLegPivot;
        public Transform leftLegPivot;
        public Transform cloakPivot;
        public Renderer[] flashRenderers;

        public float walkCycleSpeed = 10f;
        public float baseBodyY = 0f;

        private float walkPhase;
        private float flashTimer;
        private float attackAnimTimer;
        private float attackAnimDuration = 0.28f;
        private int attackVariant;
        private bool isSpinning;
        private float spinTimer;
        private float spinDuration;
        private bool isDead;
        private float deathProgress;

        private Vector3 initialRightArmRot;
        private Vector3 initialLeftArmRot;
        private Vector3 initialBodyRot;
        private Vector3 initialBodyPos;

        private void Awake()
        {
            if (bodyPivot != null)
            {
                initialBodyRot = bodyPivot.localEulerAngles;
                initialBodyPos = bodyPivot.localPosition;
                baseBodyY = initialBodyPos.y;
            }
            if (rightArmPivot != null) initialRightArmRot = rightArmPivot.localEulerAngles;
            if (leftArmPivot != null) initialLeftArmRot = leftArmPivot.localEulerAngles;
            if (flashRenderers == null || flashRenderers.Length == 0)
            {
                flashRenderers = GetComponentsInChildren<Renderer>();
            }
        }

        public void TriggerHitFlash(Color color, float duration = 0.1f)
        {
            flashTimer = duration;
            DiabloMath.SetRenderersColor(flashRenderers, color, "_BaseColor");
        }

        public void TriggerAttack(int variant, float duration)
        {
            attackVariant = variant;
            attackAnimDuration = Mathf.Max(0.12f, duration);
            attackAnimTimer = attackAnimDuration;
        }

        public void TriggerSpin(float duration)
        {
            isSpinning = true;
            spinDuration = Mathf.Max(0.2f, duration);
            spinTimer = 0f;
        }

        public void TriggerDeath()
        {
            isDead = true;
            deathProgress = 0f;
        }

        public void Animate(float speedRatio, float dt)
        {
            if (flashTimer > 0f)
            {
                flashTimer -= dt;
                if (flashTimer <= 0f)
                {
                    DiabloMath.ClearRenderersBlock(flashRenderers);
                }
            }

            if (isDead)
            {
                deathProgress = Mathf.Clamp01(deathProgress + dt * 2.2f);
                if (bodyPivot != null)
                {
                    bodyPivot.localRotation = Quaternion.Euler(Mathf.Lerp(0f, 88f, deathProgress), 0f, Mathf.Lerp(0f, 18f, deathProgress));
                    bodyPivot.localPosition = new Vector3(initialBodyPos.x, Mathf.Lerp(baseBodyY, 0.25f, deathProgress), initialBodyPos.z);
                }
                return;
            }

            walkPhase += dt * (2.2f + speedRatio * walkCycleSpeed);

            if (isSpinning)
            {
                spinTimer += dt;
                float u = Mathf.Clamp01(spinTimer / spinDuration);
                if (bodyPivot != null)
                {
                    bodyPivot.localRotation = Quaternion.Euler(8f, u * 720f, 0f);
                    bodyPivot.localPosition = new Vector3(initialBodyPos.x, baseBodyY + Mathf.Sin(u * Mathf.PI) * 0.14f, initialBodyPos.z);
                }
                if (rightArmPivot != null) rightArmPivot.localRotation = Quaternion.Euler(78f, -35f, 0f);
                if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.Euler(-25f, 20f, -25f);
                if (spinTimer >= spinDuration)
                {
                    isSpinning = false;
                    if (bodyPivot != null) bodyPivot.localRotation = Quaternion.Euler(initialBodyRot);
                }
                return;
            }

            // Idle / Walk bobbing and limbs
            float legSwing = Mathf.Sin(walkPhase) * 32f * speedRatio;
            float bob = Mathf.Abs(Mathf.Cos(walkPhase)) * 0.08f * speedRatio + Mathf.Sin(walkPhase * 0.5f) * 0.03f * (1f - speedRatio);
            if (rightLegPivot != null) rightLegPivot.localRotation = Quaternion.Euler(legSwing, 0f, 0f);
            if (leftLegPivot != null) leftLegPivot.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
            if (bodyPivot != null)
            {
                bodyPivot.localPosition = new Vector3(initialBodyPos.x, baseBodyY + bob, initialBodyPos.z);
                bodyPivot.localRotation = Quaternion.Euler(speedRatio * 7f, 0f, Mathf.Sin(walkPhase) * 2.5f * speedRatio);
            }
            if (cloakPivot != null)
            {
                cloakPivot.localRotation = Quaternion.Euler(14f + speedRatio * 28f + Mathf.Sin(walkPhase * 1.4f) * 6f, 0f, 0f);
            }

            // Attack swing override
            if (attackAnimTimer > 0f)
            {
                attackAnimTimer -= dt;
                float u = 1f - Mathf.Clamp01(attackAnimTimer / attackAnimDuration);
                float swing = Mathf.SmoothStep(0f, 1f, u);
                if (rightArmPivot != null)
                {
                    if (attackVariant == 0)
                        rightArmPivot.localRotation = Quaternion.Euler(Mathf.Lerp(-35f, 88f, swing), Mathf.Lerp(-65f, 75f, swing), -20f);
                    else if (attackVariant == 1)
                        rightArmPivot.localRotation = Quaternion.Euler(Mathf.Lerp(-20f, 92f, swing), Mathf.Lerp(80f, -75f, swing), 25f);
                    else
                        rightArmPivot.localRotation = Quaternion.Euler(Mathf.Lerp(-135f, 85f, swing * swing), 0f, 0f);
                }
                if (bodyPivot != null)
                {
                    float twist = attackVariant == 0 ? Mathf.Lerp(-28f, 34f, swing) :
                                  attackVariant == 1 ? Mathf.Lerp(32f, -30f, swing) : 0f;
                    float pitch = attackVariant == 2 ? Mathf.Lerp(-14f, 22f, swing) : 10f;
                    bodyPivot.localRotation = Quaternion.Euler(pitch, twist, 0f);
                }
            }
            else
            {
                float armSwing = Mathf.Sin(walkPhase) * 18f * speedRatio;
                if (rightArmPivot != null) rightArmPivot.localRotation = Quaternion.Euler(initialRightArmRot.x - armSwing, initialRightArmRot.y, initialRightArmRot.z);
                if (leftArmPivot != null) leftArmPivot.localRotation = Quaternion.Euler(initialLeftArmRot.x + armSwing, initialLeftArmRot.y, initialLeftArmRot.z);
            }
        }
    }
}
