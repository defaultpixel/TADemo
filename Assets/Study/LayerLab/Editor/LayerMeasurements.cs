using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LayerLab.Editor
{
    // 固定像素位置的离线对比。并排球会有亚像素偏移，所以不要直接从 UI 截图裁三块做减法。
    public static class LayerMeasurements
    {
        const int Size = 512;
        const float HalfHeight = .555f;
        static CultureInfo Invariant => CultureInfo.InvariantCulture;
        static string F(double value) => value.ToString("0.0000000",Invariant);

        [MenuItem("Tools/Layer Lab/Measure fixed views")]
        public static void Measure()
        {
            string folder=Path.GetFullPath("Library/LayerLabReports/"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff",Invariant));
            Run(folder);
            if (!Application.isBatchMode) EditorUtility.RevealInFinder(Path.Combine(folder,"errors.csv"));
        }

        public static void Run(string folder)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("停止播放后再运行固定机位实验。");
            Directory.CreateDirectory(folder);
            var scene=EditorSceneManager.OpenPreviewScene(LayerBuild.Scene);
            try
            {
                var bench=scene.GetRootGameObjects().Select(g=>g.GetComponent<LayerBench>()).First(b=>b);
                using var probe=new Probe(bench,scene);
                var csv=new StringBuilder("graph,tier,variant_groups,material_samples,environment_samples,mean_abs_rgb,rmse_rgb,peak_abs_channel,compared_pixels\n");
                foreach(var g in bench.examples)
                {
                    Color[] reference=null;
                    foreach(var tier in new[]{Tier.Full,Tier.Balanced,Tier.Low,Tier.FoldOnly})
                    {
                        var actual=probe.Render(g,tier,g.initialBlend);
                        if (tier==Tier.Full) reference=actual;
                        var metrics=Score(reference,actual);
                        var cost=g.Cost(tier);
                        csv.AppendLine(string.Join(",",g.generatedKey,tier,cost.groups,cost.textureReads,cost.closures,
                            F(metrics.mae),F(metrics.rmse),F(metrics.peak),metrics.count));
                        Save(folder,g.generatedKey+"_"+tier,actual);
                        if(tier!=Tier.Full)Save(folder,g.generatedKey+"_"+tier+"_Error4",actual,reference);
                    }
                }
                File.WriteAllText(Path.Combine(folder,"errors.csv"),csv.ToString(),new UTF8Encoding(false));

                // 两端使用同一种表面，三条代码路径必须趋同。单独显式测试 0、1。
                var polish=bench.examples.FirstOrDefault(g=>g.generatedKey=="02_Polish");
                if (polish)
                {
                    var sweep=new StringBuilder("polished_fraction,mean_abs_rgb,rmse_rgb,peak_abs_channel\n");
                    for(int i=0;i<=10;i++)
                    {
                        float w=i/10f;
                        var m=Score(probe.Render(polish,Tier.Full,w),probe.Render(polish,Tier.Low,w));
                        if ((i==0 || i==10) && m.mae>0.0001)
                            throw new InvalidOperationException($"混合端点 {w} 不匹配，平均绝对误差 {m.mae}");
                        sweep.AppendLine(string.Join(",",w.ToString("0.0",Invariant),F(m.mae),F(m.rmse),F(m.peak)));
                    }
                    File.WriteAllText(Path.Combine(folder,"polish.csv"),sweep.ToString(),new UTF8Encoding(false));
                }
                Debug.Log("Layer Lab 已完成固定机位对比。输出目录 "+folder);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        static (double mae,double rmse,double peak,int count) Score(Color[] a,Color[] b)
        {
            double abs=0,squared=0,peak=0;
            int n=0;
            float safeRadius=Size*.25f/HalfHeight-3;
            for(int y=0;y<Size;y++)
            for(int x=0;x<Size;x++)
            {
                float dx=x+.5f-Size*.5f,dy=y+.5f-Size*.5f;
                if(dx*dx+dy*dy>safeRadius*safeRadius)continue;
                int j=y*Size+x;
                for(int c=0;c<3;c++)
                {
                    double e=Math.Abs(a[j][c]-b[j][c]);
                    if(double.IsNaN(e)||double.IsInfinity(e))throw new ArithmeticException("渲染含非有限值。");
                    abs+=e;squared+=e*e;peak=Math.Max(peak,e);
                }
                n++;
            }
            return (abs/(3*n),Math.Sqrt(squared/(3*n)),peak,n);
        }

        static void Save(string path,string name,Color[] rgb,Color[] reference=null)
        {
            var dst=new Color32[rgb.Length];
            for(int i=0;i<dst.Length;i++)
            {
                Color c=rgb[i];
                if(reference!=null)
                {
                    c-=reference[i];
                    c=new Color(Mathf.Abs(c.r)*4,Mathf.Abs(c.g)*4,Mathf.Abs(c.b)*4,1);
                }
                c.a=1;
                dst[i]=c.gamma;
            }
            var t=new Texture2D(Size,Size,TextureFormat.RGB24,false);
            try { t.SetPixels32(dst); t.Apply(); File.WriteAllBytes(Path.Combine(path,name+".png"),t.EncodeToPNG()); }
            finally { Object.DestroyImmediate(t); }
        }

        internal sealed class Probe : IDisposable
        {
            readonly Camera camera;
            readonly Renderer ball;
            readonly RenderTexture target;
            readonly Texture2D readback;
            readonly RenderTexture previous;
            Material instance;
            LayerGraph source;
            public Probe(LayerBench bench, Scene preview, int resolution = Size)
            {
                camera=bench.lens;
                camera.scene=preview;
                // 预览相机忽略 URP 资产上的动态渲染比例，固定像素网格便于复测。
                camera.cameraType=CameraType.Preview;
                camera.orthographicSize=HalfHeight;
                camera.aspect=1;
                camera.backgroundColor=Color.black;
                camera.clearFlags=CameraClearFlags.SolidColor;
                camera.allowMSAA=false;
                bench.backdrop.enabled=false;
                foreach(var subject in bench.subjects)subject.enabled=false;
                ball=bench.subjects[0];ball.enabled=true;
                ball.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
                ball.transform.localScale=Vector3.one;
                previous=RenderTexture.active;
                target=RenderTexture.GetTemporary(resolution,resolution,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
                camera.targetTexture=target;
                if(resolution==Size)readback=new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true);
            }

            public void Prepare(LayerGraph g,Tier tier,float blend)
            {
                if(source!=g)
                {
                    if(instance)Object.DestroyImmediate(instance);
                    source=g;
                    ball.sharedMaterial=instance=new Material(g.compiled){hideFlags=HideFlags.HideAndDontSave};
                    instance.SetFloat("_Presentation",1);
                }
                instance.SetFloat("_Blend",blend);
                LayerQuality.Configure(instance,tier);
            }

            public void Draw() => camera.Render();

            public Color[] Render(LayerGraph g,Tier tier,float blend)
            {
                Prepare(g,tier,blend);
                Draw();
                RenderTexture.active=target;
                readback.ReadPixels(new Rect(0,0,Size,Size),0,0,false);
                RenderTexture.active=previous;
                var rgb=readback.GetPixels();
                int center=Size*Size/2+Size/2;
                if(rgb[center].maxColorComponent<=0 || (rgb[center].r>.99f && rgb[center].g<.005f && rgb[center].b>.99f))
                    throw new InvalidOperationException("没有得到有效着色结果，请检查相机或 Shader。");
                return rgb;
            }

            public void Dispose()
            {
                camera.targetTexture=null;
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                if(readback)Object.DestroyImmediate(readback);
                if(instance)Object.DestroyImmediate(instance);
            }
        }
    }
}
