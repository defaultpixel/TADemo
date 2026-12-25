using UnityEngine;

namespace GeminiGames.Diablo
{
    public enum Faction
    {
        Player,
        Enemy
    }

    public enum DamageKind
    {
        Normal,
        Skill,
        Heavy,
        BossAttack
    }

    public struct DamageInfo
    {
        public float amount;
        public Vector3 hitPoint;
        public Vector3 knockbackDir;
        public float knockbackForce;
        public bool isCrit;
        public DamageKind kind;
        public Faction sourceFaction;
        public GameObject instigator;

        public DamageInfo(
            float amount,
            Vector3 hitPoint,
            Vector3 knockbackDir,
            float knockbackForce,
            Faction sourceFaction,
            GameObject instigator,
            DamageKind kind = DamageKind.Normal,
            bool isCrit = false)
        {
            this.amount = amount;
            this.hitPoint = hitPoint;
            this.knockbackDir = knockbackDir;
            this.knockbackForce = knockbackForce;
            this.sourceFaction = sourceFaction;
            this.instigator = instigator;
            this.kind = kind;
            this.isCrit = isCrit;
        }
    }

    public interface IDamageable
    {
        Faction Faction { get; }
        bool IsDead { get; }
        float CurrentHP { get; }
        float MaxHP { get; }
        Transform Transform { get; }
        void TakeDamage(DamageInfo info);
    }

    public static class DiabloMath
    {
        public static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        public static Vector3 FlatDir(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            d.y = 0f;
            float m = d.magnitude;
            return m > 0.0001f ? d / m : Vector3.forward;
        }

        public static bool InArc(Vector3 origin, Vector3 forward, Vector3 target, float radius, float halfAngleDeg)
        {
            Vector3 delta = Flat(target - origin);
            float dist = delta.magnitude;
            if (dist > radius) return false;
            if (dist < 0.05f) return true;
            Vector3 fwd = Flat(forward).normalized;
            float angle = Vector3.Angle(fwd, delta / dist);
            return angle <= halfAngleDeg;
        }

        public static void SetRenderersColor(Renderer[] renderers, Color color, string prop = "_BaseColor")
        {
            if (renderers == null) return;
            var block = new MaterialPropertyBlock();
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(prop, color);
                r.SetPropertyBlock(block);
            }
        }

        public static void ClearRenderersBlock(Renderer[] renderers)
        {
            if (renderers == null) return;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null) renderers[i].SetPropertyBlock(null);
            }
        }
    }
}
