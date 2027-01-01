using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace LayerLab.Editor
{
    // 有约束的树编辑器。点节点选中，在右栏修改连线或参数。画布按依赖关系自动布局。
    public sealed class LayerGraphWindow : EditorWindow
    {
        [SerializeField] LayerGraph graph;
        [SerializeField] int selected;
        [SerializeField] int tier = 1;
        Vector2 pan, sidebar;
        string message;
        const float Width = 145, Height = 57;
        static readonly Color Mint = new Color(.29f,.78f,.67f);
        static readonly Color Gold = new Color(.94f,.70f,.33f);

        [MenuItem("Tools/Layer Lab/Graph editor")]
        static void OpenDefault()
        {
            Open(Selection.activeObject as LayerGraph ??
                AssetDatabase.LoadAssetAtPath<LayerGraph>(LayerBuild.Root+"Graphs/03_Enamel.asset"));
        }

        [OnOpenAsset]
        static bool AssetOpened(EntityId id, int line)
        {
            var g = EditorUtility.EntityIdToObject(id) as LayerGraph;
            if (!g) return false;
            Open(g);
            return true;
        }

        public static void Open(LayerGraph g)
        {
            var window = GetWindow<LayerGraphWindow>("Layer Lab");
            window.minSize = new Vector2(740,470);
            window.SetGraph(g);
            window.Show();
        }

        void OnEnable() => Undo.undoRedoPerformed += Repaint;
        void OnDisable() => Undo.undoRedoPerformed -= Repaint;

        void SetGraph(LayerGraph g)
        {
            graph = g;
            selected = g ? g.output : 0;
            sidebar = pan = Vector2.zero;
            message = null;
        }

        void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                var g = (LayerGraph)EditorGUILayout.ObjectField(graph,typeof(LayerGraph),false,GUILayout.Width(195));
                if (g != graph) SetGraph(g);
                GUILayout.FlexibleSpace();
                tier = GUILayout.Toolbar(tier, new[]{"完整","中档","低档"},EditorStyles.toolbarButton,GUILayout.Width(193));
                GUILayout.FlexibleSpace();
                using (new EditorGUI.DisabledScope(!graph))
                {
                    if (GUILayout.Button("复制图",EditorStyles.toolbarButton)) Duplicate();
                    if (GUILayout.Button("编译三档",EditorStyles.toolbarButton)) Bake();
                    if (GUILayout.Button("查看代码",EditorStyles.toolbarButton))
                    {
                        var sh = AssetDatabase.LoadAssetAtPath<Shader>(LayerBuild.ShaderPath(graph));
                        if (sh) AssetDatabase.OpenAsset(sh);
                        else message = "请先编译材质图。";
                    }
                }
            }
            if (!graph) { EditorGUILayout.HelpBox("将一张 LayerGraph 拖到左上角。",MessageType.Info); return; }
            LayerCompiler compiler = null;
            string error = null;
            try { compiler = new LayerCompiler(graph); }
            catch (ArgumentException e) { error=e.Message; }
            if (graph.nodes == null || graph.nodes.Length == 0)
            {
                if (GUILayout.Button("创建第一个 Slab")) { Undo.RecordObject(graph,"Create Slab"); graph.nodes = new[]{new LayerNode()}; graph.output=0;EditorUtility.SetDirty(graph); }
                return;
            }
            selected = Mathf.Clamp(selected,0,graph.nodes.Length-1);
            if (error != null) EditorGUILayout.HelpBox(error,MessageType.Warning);
            else if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message,MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true)))
                {
                    if (compiler != null) DrawTree(compiler);
                    else
                    {
                        for (int i=0;i<graph.nodes.Length;i++)
                            if (GUILayout.Button($"{i}    {graph.nodes[i]?.label}")) selected=i;
                    }
                }
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox,GUILayout.Width(276)))
                {
                    sidebar = EditorGUILayout.BeginScrollView(sidebar,GUILayout.Width(270));
                    var w = EditorGUIUtility.labelWidth;
                    EditorGUIUtility.labelWidth=103;
                    DrawSidebar();
                    EditorGUIUtility.labelWidth=w;
                    EditorGUILayout.EndScrollView();
                }
            }
        }

        void DrawTree(LayerCompiler compiler)
        {
            var plan = compiler.Compile((Tier)tier);
            GUILayout.Space(8);
            GUILayout.Label($"  {graph.title}     /     {plan.cost.groups}",EditorStyles.boldLabel);
            GUILayout.Label($"  {plan.cost.closures} 组响应    ·    {plan.cost.textureReads} 次材质图采样    ·    {plan.cost.closures} 次环境采样");
            GUILayout.Space(6);
            var slots = new Dictionary<int, Rect>();
            var lit = new HashSet<int>();
            int row = 0;
            void Mark(int index)
            {
                var n = graph.nodes[index];
                if (n.operation==LayerOp.Coverage) Mark(n.a);
                else if (!plan.expanded.Contains(index)) lit.Add(index);
                else { Mark(n.a); if(n.operation==LayerOp.Mix)Mark(n.b); }
            }
            Mark(graph.output);
            foreach (int i in compiler.Postorder)
            {
                var node = graph.nodes[i];
                float x=16,y=20;
                if (node.Inputs == 0) y += (row++)*93;
                else
                {
                    x = slots[node.a].xMax+42;
                    y = slots[node.a].y;
                    if (node.Inputs == 2)
                    {
                        x = Mathf.Max(x,slots[node.b].xMax+42);
                        y = .5f*(y+slots[node.b].y);
                    }
                }
                slots.Add(i,new Rect(x,y,Width,Height));
            }
            pan = EditorGUILayout.BeginScrollView(pan,true,true,GUILayout.ExpandHeight(true));
            Rect canvas = GUILayoutUtility.GetRect(slots[graph.output].xMax+32, row*93+20,GUILayout.ExpandWidth(true),GUILayout.ExpandHeight(true));
            EditorGUI.DrawRect(canvas,new Color(.08f,.09f,.11f));
            Handles.BeginGUI();
            foreach (int i in compiler.Postorder)
            {
                var n = graph.nodes[i];
                for(int k=0;k<n.Inputs;k++)
                {
                    Rect src=slots[k==0?n.a:n.b],dst=slots[i];
                    var a=new Vector3(src.xMax,src.center.y);
                    var b=new Vector3(dst.x,dst.center.y+(n.Inputs==1?0:k==0?-11:11));
                    float len=(b.x-a.x)*.45f;
                    Handles.DrawBezier(a,b,a+Vector3.right*len,b-Vector3.right*len,plan.expanded.Contains(i)?Gold:Color.gray,null,2);
                }
            }
            Handles.EndGUI();
            foreach (int i in compiler.Postorder)
            {
                Rect rect=slots[i]; var n=graph.nodes[i];
                Color tint=lit.Contains(i)?Mint:plan.expanded.Contains(i)?Gold:new Color(.51f,.57f,.63f);
                EditorGUI.DrawRect(rect,selected==i?Color.white:new Color(.27f,.3f,.34f));
                EditorGUI.DrawRect(new Rect(rect.x+1,rect.y+1,Width-2,Height-2),new Color(.14f,.16f,.19f));
                EditorGUI.DrawRect(new Rect(rect.x+1,rect.y+1,3,Height-2),tint);
                var title=new GUIStyle(EditorStyles.boldLabel); title.normal.textColor=Color.white;
                var detail=new GUIStyle(EditorStyles.miniLabel); detail.normal.textColor=tint;
                GUI.Label(new Rect(rect.x+10,rect.y+6,Width-14,20),$"{i}   {n.label}",title);
                string mark=lit.Contains(i)?"求值":plan.expanded.Contains(i)?"保留":"合并";
                if (n.operation==LayerOp.Coverage) mark="覆盖";
                GUI.Label(new Rect(rect.x+10,rect.y+29,Width-14,18),$"{n.operation}  {compiler.Group(i)}  {mark}",detail);
                if (GUI.Button(rect,GUIContent.none,GUIStyle.none)) {selected=i;sidebar=Vector2.zero;}
            }
            EditorGUILayout.EndScrollView();
            GUILayout.Label("  绿色为独立求值组，金色为保留的分层操作。Coat 还包含一个独立界面。",EditorStyles.wordWrappedMiniLabel);
        }

        void DrawSidebar()
        {
            var so = new SerializedObject(graph);
            so.Update();
            var node = so.FindProperty("nodes").GetArrayElementAtIndex(selected);
            var n = graph.nodes[selected];
            void Field(string key,string label,bool global=false)
            {
                var p=global?so.FindProperty(key):node.FindPropertyRelative(key);
                EditorGUILayout.PropertyField(p,new GUIContent(label));
            }
            GUILayout.Label("图设置",EditorStyles.boldLabel);
            Field("mediumBudget","中档响应预算",true);
            Field("output","根节点",true);
            Field("pattern","图案",true);
            Field("slopes","表面斜率",true);
            Field("studio","光照环境",true);
            EditorGUILayout.Space();
            GUILayout.Label($"节点 {selected}    /    {n.operation}",EditorStyles.boldLabel);
            Field("label","名称");
            if (n.Inputs>0) Field("a","输入 A");
            if (n.Inputs>1) Field("b","输入 B");
            if (n.operation==LayerOp.Mix || n.operation==LayerOp.Coat) Field("priority","保留优先级");
            if (n.operation == LayerOp.Slab || n.operation == LayerOp.Coat)
            {
                Field("color",n.operation==LayerOp.Slab?"基础色":"单位透过率");
                Field("roughness","感知粗糙度");
                Field("relief","法线强度");
            }
            if (n.operation==LayerOp.Slab)
            {
                Field("metallic","金属度");
                Field("variation","细节变化");
                Field("anisotropy","各向异性");
                Field("fuzz","绒光");
            }
            if (n.operation==LayerOp.Coat)
            {
                Field("ior","折射率");
                Field("thickness","相对厚度");
            }
            if (n.operation!=LayerOp.Slab)
            {
                Field("mask","遮罩来源");
                Field("invert","反相");
                Field("amount","权重");
                Field("dial","联动滑杆");
            }
            if (so.ApplyModifiedProperties()) message="已修改图。点击编译三档以更新材质。";
            EditorGUILayout.Space();
            GUILayout.Label("在选中节点之后插入",EditorStyles.boldLabel);
            if (GUILayout.Button("＋ 混合新表面  /  Mix")) Add(LayerOp.Mix);
            if (GUILayout.Button("＋ 透明涂层  /  Coat")) Add(LayerOp.Coat);
            if (GUILayout.Button("＋ 覆盖权重  /  Coverage")) Add(LayerOp.Coverage);
            using (new EditorGUI.DisabledScope(n.Inputs==0))
                if (GUILayout.Button("移除算子，仅保留 A")) Remove();
        }

        void Add(LayerOp op)
        {
            Undo.RecordObject(graph,"Insert Layer Lab node");
            var list=graph.nodes.ToList();
            int target=list.Count+(op==LayerOp.Mix?1:0);
            foreach(var parent in list)
            {
                if(parent.Inputs>0 && parent.a==selected) parent.a=target;
                if(parent.Inputs>1 && parent.b==selected) parent.b=target;
            }
            if(graph.output==selected)graph.output=target;
            var next=new LayerNode { operation=op,label=op.ToString(),a=selected,
                dial=op==LayerOp.Coat?Dial.Varnish:Dial.Blend };
            if(op==LayerOp.Mix)
            {
                next.b=list.Count;
                list.Add(new LayerNode {relief=0,variation=0,metallic=1});
                next.amount=.5f;
            }
            else if(op==LayerOp.Coat)
            {
                next.relief=0;next.color=Color.white;next.roughness=.16f;
            }
            list.Add(next);graph.nodes=list.ToArray();selected=target;
            Changed();
        }

        void Remove()
        {
            try { _ = new LayerCompiler(graph); }
            catch (ArgumentException e) {message=e.Message;return;}
            Undo.RecordObject(graph,"Remove Layer Lab operator");
            int input=graph.nodes[selected].a;
            var indices=new List<int>();
            void Keep(int i)
            {
                if(i==selected){Keep(input);return;}
                indices.Add(i);
                var n=graph.nodes[i];if(n.Inputs>0)Keep(n.a);if(n.Inputs>1)Keep(n.b);
            }
            Keep(graph.output);
            indices.Sort();
            int Map(int i) => indices.IndexOf(i==selected?input:i);
            var kept=indices.Select(i=>graph.nodes[i]).ToArray();
            foreach(var n in kept){if(n.Inputs>0)n.a=Map(n.a);if(n.Inputs>1)n.b=Map(n.b);}
            graph.output=Map(graph.output);
            graph.nodes=kept;selected=Map(input);
            Changed();
        }

        void Changed()
        {
            EditorUtility.SetDirty(graph);
            message="节点已更新。编译后可在代码中查看各档处理。";
            GUIUtility.ExitGUI();
        }

        void Duplicate()
        {
            var copy=Instantiate(graph);
            copy.compiled=null;copy.generatedKey=null;copy.costs=new LabCost[3];
            string file=AssetDatabase.GenerateUniqueAssetPath(LayerBuild.Root+"Graphs/"+graph.name+"_Study.asset");
            AssetDatabase.CreateAsset(copy,file);
            SetGraph(copy);
            Selection.activeObject=copy;
            message="正在编辑副本。";
        }

        void Bake()
        {
            try { LayerBuild.Compile(graph);message="已同步三个档位。播放中的材质实例需重新进入 Play。"; }
            catch (Exception e) when (!(e is ExitGUIException)) {message=e.Message;}
        }
    }
}
