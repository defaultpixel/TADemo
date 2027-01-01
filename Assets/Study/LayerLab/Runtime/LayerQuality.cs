using UnityEngine;

namespace LayerLab
{
    // 分档只决定选取哪段已编译代码。设备切换不能把任意材质自动变成分层材质。
    public static class LayerQuality
    {
        public static Tier Resolve(Tier tier)
        {
            if (tier != Tier.Auto) return tier;
            var level = QualitySettings.GetQualityLevel();
            return ResolveProfile(QualitySettings.names[level], Application.isMobilePlatform);
        }

        public static Tier ResolveProfile(string profile, bool mobile)
        {
            string p = (profile ?? string.Empty).ToLowerInvariant();
            if (p.Contains("low") || p.Contains("mobile")) return Tier.Low;
            if (p.Contains("medium") || p.Contains("balanced")) return Tier.Balanced;
            if (p == "pc" || p.Contains("high") || p.Contains("ultra")) return Tier.Full;
            return mobile ? Tier.Low : Tier.Balanced;
        }

        public static void Configure(Material instance, Tier tier, Channel channel = Channel.Beauty)
        {
            var resolved = Resolve(tier);
            Keyword(instance, "LL_MID", resolved == Tier.Balanced);
            Keyword(instance, "LL_LOW", resolved == Tier.Low);
            Keyword(instance, "LL_FOLD", resolved == Tier.FoldOnly);
            Keyword(instance, "LL_INSPECT", channel != Channel.Beauty);
            instance.SetFloat("_View", (float)channel);
        }

        static void Keyword(Material m, string key, bool enabled)
        {
            if (enabled) m.EnableKeyword(key);
            else m.DisableKeyword(key);
        }
    }
}
