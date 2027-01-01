using UnityEngine;

namespace LayerLab
{
    // 用在其它场景的单材质物体上。只改自己的实例，退出时归还原材质。
    [RequireComponent(typeof(Renderer)), DisallowMultipleComponent]
    public sealed class LayerMaterial : MonoBehaviour
    {
        public LayerGraph graph;
        public Tier tier = Tier.Auto;
        Renderer target;
        Material previous, instance, source;
        Tier applied;
        int quality = -1;

        void OnEnable()
        {
            target = GetComponent<Renderer>();
            previous = target.sharedMaterial;
            Update();
        }

        void Update()
        {
            Material template = graph ? graph.compiled : null;
            if (source != template)
            {
                Release();
                if (!template) return;
                source = template;
                instance = new Material(source) { hideFlags = HideFlags.DontSave };
                target.sharedMaterial = instance;
                quality = -1;
            }
            if (!instance || (quality == QualitySettings.GetQualityLevel() && applied == tier)) return;
            quality = QualitySettings.GetQualityLevel();
            applied = tier;
            LayerQuality.Configure(instance, tier);
        }

        void Release()
        {
            if (target && instance && target.sharedMaterial == instance) target.sharedMaterial = previous;
            if (instance) Destroy(instance);
            instance = source = null;
        }

        void OnDisable() => Release();
    }
}
