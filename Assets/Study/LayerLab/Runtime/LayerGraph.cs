using System;
using UnityEngine;

namespace LayerLab
{
    public enum LayerOp { Slab, Mix, Coat, Coverage }
    public enum MaskSource { Constant, Motif, Wear, Value, Glaze }
    public enum Dial { None, Blend, Varnish }
    public enum Tier { Full, Balanced, Low, Auto, FoldOnly }
    public enum Channel { Beauty, Error, Mask, Normal, Roughness, F0 }

    [Serializable]
    public sealed class LayerNode
    {
        public string label = "Surface";
        public LayerOp operation;
        // 下标指向同一张图的节点。Mix 有两个输入，Coat 和 Coverage 只有底层输入。
        public int a = -1, b = -1;
        [Range(0, 10)] public int priority = 5;
        [ColorUsage(false)] public Color color = new Color(.66f, .4f, .19f);
        [Range(0, 1)] public float metallic;
        [Range(.075f, 1)] public float roughness = .4f;
        [Range(0, 2)] public float relief = .65f;
        [Range(0, 1)] public float variation = .35f;
        [Range(-1, 1)] public float anisotropy;
        [Range(0, 1)] public float fuzz;
        [Range(1.01f, 2.4f)] public float ior = 1.5f;
        [Range(0, 4)] public float thickness = .65f;
        public MaskSource mask;
        public bool invert;
        [Range(0, 1)] public float amount = 1;
        public Dial dial = Dial.None;
        public int Inputs => operation == LayerOp.Slab ? 0 : operation == LayerOp.Mix ? 2 : 1;
    }

    [Serializable]
    public struct LabCost
    {
        public int closures;
        public int textureReads;
        public string groups;
    }

    [CreateAssetMenu(menuName = "Layer Lab/Material graph", fileName = "NewSurface")]
    public sealed class LayerGraph : ScriptableObject
    {
        public string title = "新材质";
        public string english = "New surface";
        [Range(1, 8)] public int mediumBudget = 2;
        [Range(0, 1)] public float initialBlend = 1;
        [Range(0, 1)] public float initialVarnish = 1;
        public Texture2D pattern;
        public Texture2D slopes;
        public Cubemap studio;
        public LayerNode[] nodes = { new LayerNode() };
        public int output;
        [HideInInspector] public Material compiled;
        [HideInInspector] public string generatedKey;
        [HideInInspector] public LabCost[] costs = new LabCost[3];
        [HideInInspector] public string[] labels;
        [HideInInspector] public Color[] swatches;

        // 消融对照与低档同为一组响应，保留完整档的材质图与方向性模型。
        public LabCost Cost(Tier tier)
        {
            if (tier != Tier.FoldOnly) return costs[(int)LayerQuality.Resolve(tier)];
            var result=costs[(int)Tier.Low];
            result.textureReads=costs[(int)Tier.Full].textureReads;
            return result;
        }

        public bool Uses(Dial dial)
        {
            foreach (var node in nodes)
                if (node != null && node.operation != LayerOp.Slab && node.dial == dial) return true;
            return false;
        }
    }
}
