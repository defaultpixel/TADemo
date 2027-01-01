using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LayerLab.Editor
{
    // 不依赖 NUnit，菜单也可在命令行 -executeMethod 中调用。
    public static class LayerValidation
    {
        [MenuItem("Tools/Layer Lab/Validate graphs")]
        public static void Validate()
        {
            ValidatePlanner();
            string[] ids=AssetDatabase.FindAssets("t:LayerGraph",new[]{LayerBuild.Root+"Graphs"});
            foreach(string id in ids)
            {
                var g=AssetDatabase.LoadAssetAtPath<LayerGraph>(AssetDatabase.GUIDToAssetPath(id));
                var compiler=new LayerCompiler(g);
                Require(g.compiled && g.compiled.shader && !ShaderUtil.ShaderHasError(g.compiled.shader),g.name+" 材质缺失或编译失败");
                var expected=compiler.Source(g.generatedKey,id).Replace("\r\n","\n");
                Require(File.ReadAllText(LayerBuild.ShaderPath(g)).Replace("\r\n","\n")==expected,g.name+" 的程序已过期");
                Require(!LayerGraphInspector.Outdated(g,compiler),g.name+" 图例或材质绑定需要同步");
                var fold=compiler.Compile(Tier.FoldOnly).cost;
                Require(fold.closures==1 && fold.textureReads==g.costs[0].textureReads,g.name+" 消融对照参数错误");
                for(int i=0;i<3;i++)
                {
                    var c=compiler.Compile((Tier)i).cost;
                    Require(g.costs.Length==3 && g.costs[i].groups==c.groups &&
                        g.costs[i].closures==c.closures && g.costs[i].textureReads==c.textureReads,g.name+" 统计不一致");
                }
            }
            Require(LayerQuality.ResolveProfile("Mobile",false)==Tier.Low,"Mobile 映射");
            Require(LayerQuality.ResolveProfile("Medium",false)==Tier.Balanced,"Medium 映射");
            Require(LayerQuality.ResolveProfile("PC",false)==Tier.Full,"PC 映射");
            Debug.Log($"Layer Lab 通过预算、优先级、非法图、画质策略与 {ids.Length} 张资产的同步检查。");
        }

        static void Require(bool ok,string detail)
        {
            if(!ok)throw new InvalidOperationException("Layer Lab 检查失败。"+detail);
        }

        static void ValidatePlanner()
        {
            var g=ScriptableObject.CreateInstance<LayerGraph>();
            g.hideFlags=HideFlags.HideAndDontSave;
            try
            {
                LayerNode Mix(int a,int b,int p) => new LayerNode{operation=LayerOp.Mix,a=a,b=b,priority=p};
                g.nodes=new[]{new LayerNode(),new LayerNode(),Mix(0,1,8),new LayerNode(),new LayerNode(),
                             Mix(3,4,2),Mix(2,5,1),new LayerNode{operation=LayerOp.Coverage,a=6}};
                g.output=7;
                for(int budget=1;budget<=4;budget++)
                {
                    g.mediumBudget=budget;
                    var plan=new LayerCompiler(g).Compile(Tier.Balanced);
                    Require(plan.cost.closures==budget && plan.expanded.Count+1==budget,"展开数必须等于预算减一");
                    if(budget==3)Require(plan.cost.groups=="A / B / CD","优先展开左子树");
                }
                g.mediumBudget=3;
                g.nodes[5].priority=10;
                Require(new LayerCompiler(g).Compile(Tier.Balanced).cost.groups=="AB / C / D","优先展开右子树");
                g.nodes[7]=new LayerNode{operation=LayerOp.Coat,a=6};
                var c=new LayerCompiler(g);
                Require(c.ClosureCount==5 && c.Compile(Tier.Low).cost.closures==1,"清漆界面和单层近似");
                void Reject(string reason)
                {
                    try { _=new LayerCompiler(g); }
                    catch (ArgumentException) { return; }
                    throw new InvalidOperationException("未能拒绝"+reason);
                }
                g.nodes[2].a=7; Reject("环");
                g.nodes[2].a=1; Reject("共享输入");
                g.nodes[2].a=-1; Reject("悬空输入");
                g.nodes[2].a=0;g.output=6; Reject("孤立节点");
                g.nodes=Enumerable.Range(0,9).Select(i=>new LayerNode{operation=i==0?LayerOp.Slab:LayerOp.Coat,a=i-1}).ToArray();
                g.output=8;Reject("超过预算上限");
            }
            finally { UnityEngine.Object.DestroyImmediate(g); }
        }
    }
}
