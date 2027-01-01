using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace LayerLab.Editor
{
    // 研究问题：给定一棵表达式树，最多调用 K 次 LabShade，该把预算投给哪个分叉？
    // 所有操作在导入前完成。生成的片元程序没有递归、节点数组或逐像素图解释器。
    public sealed class LayerCompiler
    {
        public const int Limit = 8;
        public sealed class Plan
        {
            public readonly HashSet<int> expanded = new HashSet<int>();
            public LabCost cost;
            public string program;
        }

        readonly LayerGraph graph;
        readonly List<int> order = new List<int>();
        readonly Dictionary<int, string> groups = new Dictionary<int, string>();
        readonly HashSet<int> visiting = new HashSet<int>();
        int leaves;
        public bool ReadsPattern { get; private set; }
        public bool ReadsSlopes { get; private set; }
        public int ClosureCount => leaves;
        public IReadOnlyList<int> Postorder => order;
        public string Group(int index) => groups[index];

        public LayerCompiler(LayerGraph graph)
        {
            this.graph = graph;
            if (!graph || graph.nodes == null || graph.nodes.Length < 1 || graph.nodes.Length > 31)
                throw new ArgumentException("图需要 1 到 31 个节点。");
            Walk(graph.output);
            if (order.Count != graph.nodes.Length) throw new ArgumentException("有未连接节点。接到输出或移除后再编译。");
            if (leaves > Limit) throw new ArgumentException("当前实验最多允许 8 个独立反射响应，清漆也占一个。");
        }

        // 后序遍历同时分配 A、B、C… 标签。输入是树，禁止环和多父节点复用。
        string Walk(int index)
        {
            if (index < 0 || index >= graph.nodes.Length || graph.nodes[index] == null)
                throw new ArgumentException("节点输入未连接或下标无效。");
            if (!visiting.Add(index)) throw new ArgumentException($"节点 {index} 存在环。");
            if (groups.ContainsKey(index)) throw new ArgumentException($"节点 {index} 被重复使用。这个实验要求每个节点只有一个父节点。");
            var n = graph.nodes[index];
            if (!Enum.IsDefined(typeof(LayerOp), n.operation) || !Enum.IsDefined(typeof(MaskSource), n.mask) ||
                !Enum.IsDefined(typeof(Dial), n.dial)) throw new ArgumentException("未知算子或遮罩类型。");
            string label = n.Inputs > 0 ? Walk(n.a) : "";
            if (n.operation == LayerOp.Mix) label += Walk(n.b);
            if (n.operation == LayerOp.Slab || n.operation == LayerOp.Coat)
            {
                label += (char)('A' + leaves++);
                ReadsSlopes |= n.relief > 0;
                ReadsPattern |= n.operation == LayerOp.Slab && n.variation > 0;
            }
            if (n.operation != LayerOp.Slab && n.mask != MaskSource.Constant) ReadsPattern = true;
            groups.Add(index, label);
            visiting.Remove(index);
            order.Add(index);
            return label;
        }

        public Plan Compile(Tier tier)
        {
            var p = new Plan();
            int budget = tier == Tier.Full ? leaves : tier == Tier.Balanced ? Mathf.Clamp(graph.mediumBudget, 1, leaves) : 1;
            var candidates = new List<int>();
            void Consider(int i)
            {
                var n = graph.nodes[i];
                if (n.operation == LayerOp.Coverage) Consider(n.a);
                else if (n.operation != LayerOp.Slab) candidates.Add(i);
            }
            Consider(graph.output);
            // 一开始把整棵树视作一个响应。每拆开一个 Mix 或 Coat，光照成本恰好 +1。
            for (int k = 1; k < budget; ++k)
            {
                int i = candidates.OrderByDescending(id => graph.nodes[id].priority).ThenBy(id => id).First();
                candidates.Remove(i);
                p.expanded.Add(i);
                var n = graph.nodes[i];
                Consider(n.a);
                if (n.operation == LayerOp.Mix) Consider(n.b);
            }

            string Describe(int i)
            {
                var n = graph.nodes[i];
                if (n.operation == LayerOp.Coverage) return Describe(n.a);
                if (!p.expanded.Contains(i)) return groups[i];
                string right = n.operation == LayerOp.Mix ? Describe(n.b) : groups[i].Last().ToString();
                return Describe(n.a) + " / " + right;
            }

            p.cost = new LabCost
            {
                closures = budget,
                groups = Describe(graph.output),
                textureReads = (ReadsPattern ? 1 : 0) + (ReadsSlopes && tier != Tier.Low ? 1 : 0)
            };
            p.program = Emit(p, tier);
            return p;
        }

        static string F(float value, float min = 0, float max = 1)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentException("请检查非法数值。");
            return Mathf.Clamp(value, min, max).ToString("0.0#####", CultureInfo.InvariantCulture);
        }

        static string RGB(Color color)
        {
            Color c = color.linear;
            return $"float3({F(c.r)}, {F(c.g)}, {F(c.b)})";
        }

        static string Weight(LayerNode n)
        {
            string mask = n.mask switch {
                MaskSource.Motif => "f.pattern.r", MaskSource.Wear => "f.pattern.g",
                MaskSource.Value => "f.pattern.b", MaskSource.Glaze => "f.pattern.a", _ => "1.0"
            };
            if (n.invert) mask = "(1.0 - " + mask + ")";
            string control = n.dial == Dial.Blend ? " * _Blend" : n.dial == Dial.Varnish ? " * _Varnish" : "";
            return $"saturate({mask} * {F(n.amount)}{control})";
        }

        string Emit(Plan plan, Tier tier)
        {
            var sb = new StringBuilder();
            void Write(string line) => sb.Append("    ").AppendLine(line);
            sb.AppendLine($"// {tier}   {plan.cost.groups}   {plan.cost.closures} lighting evaluations");
            sb.AppendLine($"LabLight LabEval{tier}(LabContext c, LabFields f, out LabSlab summary)");
            sb.AppendLine("{");
            // 第一段构建参数。只在计算最终结果或调试视图需要时才会保留中间值。
            foreach (int i in order)
            {
                var n = graph.nodes[i];
                string surface = $"s{i}";
                Write($"// {groups[i]}   {n.operation}");
                if (n.operation != LayerOp.Slab) Write($"float m{i} = {Weight(n)};");
                switch (n.operation)
                {
                    case LayerOp.Slab:
                        Write($"LabSlab {surface} = LabSurface(c, f, {RGB(n.color)}, {F(n.metallic)}, {F(n.roughness,.075f)}, {F(n.relief,0,2)}, {F(n.variation)}, {F(tier == Tier.Low ? 0 : n.anisotropy,-1)}, {F(tier == Tier.Low ? 0 : n.fuzz)});");
                        break;
                    case LayerOp.Mix:
                        Write($"LabSlab {surface} = LabMerge(s{n.a}, s{n.b}, m{i});");
                        break;
                    case LayerOp.Coat:
                        Write($"LabFilm coat{i} = LabMakeFilm(c, f, {F(n.ior,1.01f,2.4f)}, {F(n.roughness,.075f)}, {F(n.relief,0,2)}, {RGB(n.color)}, {F(n.thickness,0,4)});");
                        Write($"LabSlab {surface} = LabFoldCoat(s{n.a}, coat{i}, m{i});");
                        break;
                    case LayerOp.Coverage:
                        Write($"LabSlab {surface} = LabWeight(s{n.a}, m{i});");
                        break;
                }
            }
            Write($"summary = s{graph.output};");
            Write("// Only the following groups are lit.");
            void Light(int i)
            {
                var n = graph.nodes[i];
                string expression;
                if (n.operation == LayerOp.Coverage)
                {
                    Light(n.a);
                    expression = $"LabWeightLight(l{n.a}, m{i})";
                }
                else if (!plan.expanded.Contains(i)) expression = $"LabShade(s{i}, c)";
                else
                {
                    Light(n.a);
                    if (n.operation == LayerOp.Mix)
                    {
                        Light(n.b);
                        expression = $"LabMixLight(l{n.a}, l{n.b}, m{i})";
                    }
                    else expression = $"LabVertical(l{n.a}, coat{i}, m{i}, c)";
                }
                Write($"LabLight l{i} = {expression};");
            }
            Light(graph.output);
            Write($"return l{graph.output};");
            sb.AppendLine("}");
            return sb.ToString();
        }

        public string Source(string shaderName, string guid)
        {
            var high = Compile(Tier.Full);
            var mid = Compile(Tier.Balanced);
            var low = Compile(Tier.Low);
            var fold = Compile(Tier.FoldOnly);
            return Header.Replace("{{NAME}}",shaderName).Replace("{{GUID}}",guid)
                + (ReadsPattern ? "#define LL_PATTERN 1\n" : "")
                + (ReadsSlopes ? "#define LL_SLOPES 1\n" : "")
                + high.program + mid.program + low.program + fold.program + Footer;
        }

        const string Header = @"// LayerLab generated from {{GUID}}
// Edit the graph, then regenerate this file.
Shader ""LayerLab/{{NAME}}""
{
    Properties
    {
        [NoScaleOffset] _Pattern (""Pattern / wear / value / glaze"", 2D) = ""gray"" {}
        [NoScaleOffset] _Slopes (""Slopes / base RG / film BA"", 2D) = ""gray"" {}
        [NoScaleOffset] _Studio (""GGX studio"", Cube) = ""black"" {}
        _Blend (""Mix coverage"", Range(0,1)) = 1
        _Varnish (""Coat coverage"", Range(0,1)) = 1
        _RoughnessShift (""Roughness offset"", Range(-.4,.4)) = 0
        _NormalScale (""Detail normal scale"", Range(0,2)) = 1
        _Environment (""Studio energy"", Range(0,3)) = 1
        _Exposure (""Exposure gain"", Range(.05,5)) = 1
        [ToggleUI] _Presentation (""Studio tone curve"", Float) = 0
        [HideInInspector] _EnvRotation (""Studio rotation"", Vector) = (1,0,0,0)
        [HideInInspector] _View (""View"", Float) = 0
    }
    SubShader
    {
        Tags { ""RenderPipeline""=""UniversalPipeline"" ""RenderType""=""Opaque"" ""Queue""=""Geometry"" }
        Pass
        {
            Name ""LayerLab""
            Tags { ""LightMode""=""UniversalForwardOnly"" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LabVertex
            #pragma fragment LabFragment
            #pragma multi_compile_local_fragment _ LL_MID LL_LOW LL_FOLD
            #pragma multi_compile_local_fragment _ LL_INSPECT
            #include ""../Shaders/LabPass.hlsl""
";
        const string Footer = @"
            #include ""../Shaders/LabOutput.hlsl""
            ENDHLSL
        }
        Pass
        {
            Name ""DepthOnly""
            Tags { ""LightMode""=""DepthOnly"" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LabDepth
            #pragma fragment LabWriteDepth
            #include ""../Shaders/LabDepth.hlsl""
            ENDHLSL
        }
        Pass
        {
            Name ""ShadowCaster""
            Tags { ""LightMode""=""ShadowCaster"" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LabShadow
            #pragma fragment LabWriteDepth
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include ""../Shaders/LabDepth.hlsl""
            ENDHLSL
        }
    }
}
";
    }
}
