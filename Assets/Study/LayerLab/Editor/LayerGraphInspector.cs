using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LayerLab.Editor
{
    [CustomEditor(typeof(LayerGraph))]
    public sealed class LayerGraphInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var graph = (LayerGraph)target;
            EditorGUILayout.Space();
            if (GUILayout.Button("编辑分层图    /    Open Layer Graph",GUILayout.Height(29))) LayerGraphWindow.Open(graph);
            EditorGUILayout.Space();
            try
            {
                var generator = new LayerCompiler(graph);
                for (int i=0;i<3;i++)
                {
                    LabCost cost = generator.Compile((Tier)i).cost;
                    EditorGUILayout.LabelField($"{(Tier)i}    {cost.groups}", $"{cost.closures} 组光照    {cost.textureReads} 张材质图");
                }
                if (Outdated(graph,generator))
                    EditorGUILayout.HelpBox("图与生成结果不一致。点击编译以同步。",MessageType.Warning);
                if (GUILayout.Button("编译三档着色器")) LayerBuild.Compile(graph);
            }
            catch (Exception e) when (!(e is ExitGUIException))
            {
                EditorGUILayout.HelpBox(e.Message,MessageType.Error);
            }
            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.ObjectField("生成材质",graph.compiled,typeof(Material),false);
            EditorGUILayout.Space();
            DrawDefaultInspector();
        }

        internal static bool Outdated(LayerGraph g, LayerCompiler gen)
        {
            if (!g.compiled || !File.Exists(LayerBuild.ShaderPath(g))) return true;
            if (g.labels == null || g.swatches == null || g.labels.Length != gen.ClosureCount || g.swatches.Length != gen.ClosureCount) return true;
            int k=0;
            foreach(int i in gen.Postorder)
            {
                var n=g.nodes[i];
                if(n.operation!=LayerOp.Slab && n.operation!=LayerOp.Coat)continue;
                if(g.labels[k]!=n.label || g.swatches[k]!=n.color)return true;
                k++;
            }
            if (g.compiled.GetTexture("_Pattern") != g.pattern || g.compiled.GetTexture("_Slopes") != g.slopes ||
                g.compiled.GetTexture("_Studio") != g.studio || g.compiled.GetFloat("_Blend") != g.initialBlend ||
                g.compiled.GetFloat("_Varnish") != g.initialVarnish) return true;
            string id = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(g));
            return File.ReadAllText(LayerBuild.ShaderPath(g)).Replace("\r\n","\n") !=
                   gen.Source(g.generatedKey,id).Replace("\r\n","\n");
        }
    }
}
