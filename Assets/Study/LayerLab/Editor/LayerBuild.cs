using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace LayerLab.Editor
{
    public static class LayerBuild
    {
        public const string Root = "Assets/Study/LayerLab/";
        public const string Scene = Root + "Scenes/LayerLab.unity";
        const string Generated = Root + "Generated/";
        const string Materials = Root + "Materials/";


        // 复制图时，不让副本覆盖原图的材质和程序。首行记录源文件 GUID。
        static string GetKey(LayerGraph graph, string id)
        {
            string key = graph.generatedKey;
            bool Owns(string file) => File.Exists(file) && File.ReadLines(file).FirstOrDefault() == "// LayerLab generated from " + id;
            if (!string.IsNullOrWhiteSpace(key) && key == Path.GetFileName(key) && Owns(Generated+key+".shader")) return key;
            key = new string(graph.name.Select(c => c <= 127 && char.IsLetterOrDigit(c) ? c : '_').ToArray()).Trim('_');
            if (key.Length == 0) key = "Graph";
            if (Owns(Generated+key+".shader")) return key;
            if (File.Exists(Generated+key+".shader") || File.Exists(Materials+key+".mat")) key += "_" + id.Substring(0,10);
            string path = Generated + key + ".shader";
            if (!Owns(path) && (File.Exists(path) || File.Exists(Materials+key+".mat")))
                throw new IOException("已有同名文件，编译中止以保护现有素材。");
            return key;
        }

        public static string ShaderPath(LayerGraph graph) => Generated + graph.generatedKey + ".shader";
        public static void Compile(LayerGraph graph)
        {
            var compiler = new LayerCompiler(graph);
            if (!graph.studio || compiler.ReadsPattern && !graph.pattern || compiler.ReadsSlopes && !graph.slopes)
                throw new ArgumentException("请补全图需要的棚拍环境、图案或斜率纹理。");
            var id = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(graph));
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("请先保存图资产。");
            Directory.CreateDirectory(Generated);
            Directory.CreateDirectory(Materials);
            string key = GetKey(graph, id);
            string path = Generated + key + ".shader";
            string source = compiler.Source(key,id).Replace("\r\n","\n");
            if (!File.Exists(path) || File.ReadAllText(path).Replace("\r\n","\n") != source)
                File.WriteAllText(path,source,new UTF8Encoding(false));
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
            if (!shader || ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("着色器编译失败，请在 Console 检查 " + path);

            string materialPath = Materials + key + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                material = new Material(shader) { name = key };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            if (material.shader != shader) material.shader = shader;
            material.SetTexture("_Pattern",graph.pattern);
            material.SetTexture("_Slopes",graph.slopes);
            material.SetTexture("_Studio",graph.studio);
            material.SetFloat("_Blend",graph.initialBlend);
            material.SetFloat("_Varnish",graph.initialVarnish);
            LayerQuality.Configure(material,Tier.Full);
            graph.generatedKey = key;
            graph.compiled = material;
            var surfaces = compiler.Postorder.Select(i=>graph.nodes[i])
                .Where(n=>n.operation==LayerOp.Slab || n.operation==LayerOp.Coat).ToArray();
            graph.labels = surfaces.Select(n=>n.label).ToArray();
            graph.swatches = surfaces.Select(n=>n.color).ToArray();
            graph.costs = new LabCost[3];
            for (int i = 0; i < 3; i++) graph.costs[i] = compiler.Compile((Tier)i).cost;
            EditorUtility.SetDirty(graph);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            AssetDatabase.SaveAssetIfDirty(graph);
        }

        [MenuItem("Tools/Layer Lab/Compile all graphs")]
        public static void CompileAll()
        {
            string[] guids = AssetDatabase.FindAssets("t:LayerGraph",new[]{Root.TrimEnd('/')});
            foreach (var id in guids) Compile(AssetDatabase.LoadAssetAtPath<LayerGraph>(AssetDatabase.GUIDToAssetPath(id)));
            Debug.Log("Layer Lab 编译完成，共 " + guids.Length + " 张材质图。");
        }
    }
}
