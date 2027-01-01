using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;

namespace LayerLab.Editor
{
    // 分时运行，不锁住编辑器。测的是离屏摄像机完整 GPU 区间，含光栅、URP 基础开销和着色。
    // Recorder 的 GPU 读数有延迟，切换档位后的前 24 tick 一律丢弃。
    // active 的生命周期由 Dispose、退出与程序集重载显式管理。
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class LayerGpuStudy : IDisposable
    {
        const int Size=1536, Warmup=24, Samples=30, Rounds=4, Modes=4;
        static Tier Mode(int index) => index%Modes==3?Tier.FoldOnly:(Tier)(index%Modes);
        const string Menu="Tools/Layer Lab/Benchmark single camera";
        static LayerGpuStudy active;
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        readonly List<double>[] readings;
        readonly Scene preview;
        readonly LayerGraph[] graphs;
        readonly LayerMeasurements.Probe probe;
        readonly CustomSampler sampler;
        readonly Recorder recorder;
        readonly Action<bool> completed;
        readonly StringBuilder data=new StringBuilder("graph,tier,round,sample,gpu_ms\n");
        int segment,frame,accepted,renderIndex;
        bool disposed;

        [MenuItem(Menu)]
        static void StartMenu() => StartStudy(null);
        [MenuItem(Menu,true)]
        static bool Available() => active==null && !EditorApplication.isPlayingOrWillChangePlaymode;
        [MenuItem("Tools/Layer Lab/Stop benchmark")]
        public static void Stop() => active?.Finish(false);
        [MenuItem("Tools/Layer Lab/Stop benchmark",true)]
        static bool Running() => active!=null;

        public static void StartStudy(Action<bool> done)
        {
            if (!Available())throw new InvalidOperationException("请在编辑模式一次运行一组测试。");
            active=new LayerGpuStudy(done);
        }

        LayerGpuStudy(Action<bool> done)
        {
            completed=done;
            preview=EditorSceneManager.OpenPreviewScene(LayerBuild.Scene);
            try
            {
                var lab=preview.GetRootGameObjects().Select(g=>g.GetComponent<LayerBench>()).First(b=>b);
                graphs=lab.examples;
                probe=new LayerMeasurements.Probe(lab,preview,Size);
                sampler=CustomSampler.Create("LayerLab.SingleCamera",true);
                recorder=sampler.GetRecorder();
                if(!recorder.isValid)throw new NotSupportedException("当前环境没有可用的 GPU 计时器。");
                recorder.enabled=true;
                readings=Enumerable.Range(0,graphs.Length*Modes).Select(_=>new List<double>(Rounds*Samples)).ToArray();
                AssemblyReloadEvents.beforeAssemblyReload+=Dispose;
                EditorApplication.quitting+=Dispose;
                EditorApplication.update+=Tick;
            }
            catch {Dispose();throw;}
        }

        void Tick()
        {
            try
            {
                if(EditorApplication.isPlayingOrWillChangePlaymode || !preview.IsValid()) { Finish(false);return; }
                int round=segment/readings.Length;
                if(frame==0)
                {
                    // 轮换起始档位，降低冷启动、频率和执行顺序造成的偏差。
                    int slot=segment%readings.Length;
                    int graphIndex=slot/Modes;
                    int tier=(slot%Modes+round)%Modes;
                    renderIndex=graphIndex*Modes+tier;
                    probe.Prepare(graphs[graphIndex],Mode(tier),graphs[graphIndex].initialBlend);
                    if (!Application.isBatchMode && EditorUtility.DisplayCancelableProgressBar(
                        "Layer Lab",graphs[graphIndex].title+"  /  "+Mode(tier)+"     "+(round+1)+" / "+Rounds,
                        segment/(float)(readings.Length*Rounds))) { Finish(false);return; }
                }
                if(frame>=Warmup && recorder.gpuSampleBlockCount==1 && recorder.gpuElapsedNanoseconds>0)
                {
                    double ms=recorder.gpuElapsedNanoseconds*1e-6;
                    readings[renderIndex].Add(ms);
                    data.AppendLine(string.Join(",",graphs[renderIndex/Modes].generatedKey,Mode(renderIndex),
                        round+1,accepted+1,ms.ToString("F6",Inv)));
                    accepted++;
                }
                if(accepted==Samples)
                {
                    segment++;frame=accepted=0;
                    if(segment==readings.Length*Rounds){Save();Finish(true);return;}
                }
                else
                {
                    if(frame>Warmup+Samples+90)
                    {
                        Debug.LogWarning("GPU 时间戳不可用或帧采样不稳定。未写出误导性的零耗时报告。");
                        Finish(false);return;
                    }
                    sampler.Begin();
                    try {probe.Draw();}
                    finally {sampler.End();}
                    frame++;
                }
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch(Exception e){ Debug.LogException(e);Finish(false); }
        }

        void Save()
        {
            string folder=Path.GetFullPath("Library/LayerLabReports/gpu-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff",Inv));
            Directory.CreateDirectory(folder);
            var summary=new StringBuilder("graph,tier,samples,p10_ms,median_ms,p90_ms\n");
            for(int i=0;i<readings.Length;i++)
            {
                var list=readings[i];
                list.Sort();
                string Quantile(double p)
                {
                    double at=p*(list.Count-1);int lo=(int)at,hi=(int)Math.Ceiling(at);
                    return (list[lo]+(list[hi]-list[lo])*(at-lo)).ToString("F6",Inv);
                }
                summary.AppendLine(string.Join(",",graphs[i/Modes].generatedKey,Mode(i),list.Count,
                    Quantile(.1),Quantile(.5),Quantile(.9)));
            }
            string device=string.Join(Environment.NewLine,SystemInfo.graphicsDeviceName,SystemInfo.graphicsDeviceVersion,
                "Unity "+Application.unityVersion,"Quality "+QualitySettings.names[QualitySettings.GetQualityLevel()],
                "Preview camera, linear ARGBHalf "+Size+"x"+Size+", 1 sample, no post, no UI, single sphere",
                $"Camera.Render, {Warmup} warmup ticks + {Samples} valid samples x {Rounds} rounds per tier.");
            File.WriteAllText(Path.Combine(folder,"gpu.csv"),summary.ToString());
            File.WriteAllText(Path.Combine(folder,"frames.csv"),data.ToString());
            File.WriteAllText(Path.Combine(folder,"device.txt"),device);
            Debug.Log("Layer Lab GPU 计时完成。输出目录 "+folder);
        }

        void Finish(bool ok)
        {
            if(disposed)return;
            Dispose();
            completed?.Invoke(ok);
        }

        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            EditorApplication.update-=Tick;
            EditorApplication.quitting-=Dispose;
            AssemblyReloadEvents.beforeAssemblyReload-=Dispose;
            if(!Application.isBatchMode)EditorUtility.ClearProgressBar();
            if(recorder!=null)recorder.enabled=false;
            probe?.Dispose();
            if(preview.IsValid())EditorSceneManager.ClosePreviewScene(preview);
            if(active==this)active=null;
        }
    }
}
