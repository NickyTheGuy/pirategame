using System;
using System.Collections;
using System.IO;
using PirateGame.Shipwright;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static System.FormattableString;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // -dockTest -storesTest -cabinBench. Render the live voyage into
        // the same size target even on a hidden or smaller Windows desktop.
        // Keep readback, PNG encoding, sorting and logging out of samples.
        struct CabinFrame
        {
            internal double wall, cameras, cpu, gpu;
            internal long draws, triangles;
        }

        IEnumerator CabinBenchmark()
        {
            if(PirateTier!=9)
            {
                Shipyard.Toggle();
                if(!Shipyard.Menu.ManagingShips) Shipyard.Menu.Click(305,42);
                yield return null;
                Verify(BoardPirate(9),"benchmark flagship");
            }
            yield return null;
            var grip=eyes.transform.Find("Firearm grip");
            bool visible=grip && grip.gameObject.activeSelf;
            var oldTarget=eyes.targetTexture;
            float field=eyes.fieldOfView;
            int sync=QualitySettings.vSyncCount,limit=Application.targetFrameRate;
            int interval=OnDemandRendering.renderFrameInterval;
            var pipeline=(UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            float scale=pipeline.renderScale;
            var target=RenderTexture.GetTemporary(1920,1080,24);
            try
            {
                QualitySettings.vSyncCount=0;
                Application.targetFrameRate=-1;
                OnDemandRendering.renderFrameInterval=1;
                pipeline.renderScale=1;
                eyes.targetTexture=target;
                if(visible) grip.gameObject.SetActive(false);

                Directory.CreateDirectory("Builds");
                using var summary=new StreamWriter("Builds/PG-Test-CabinBench.csv");
                using var frames=new StreamWriter("Builds/PG-Test-CabinFrames.csv");
                summary.WriteLine("view,width,height,samples,seconds,fps,wallMedianMs,wallP95Ms,wallP99Ms,processCpuMsPerFrame,cameraMedianMs,nativeCpuMedianMs,nativeGpuMedianMs,drawCallsMedian,trianglesMedian,nativeCpuSamples,nativeGpuSamples,displayShips,manualFrames,collections");
                frames.WriteLine("view,sample,wallMs,cameraMs,nativeCpuMs,nativeGpuMs,drawCalls,triangles");
                bool timing=FrameTimingManager.IsFeatureEnabled();
                Debug.Log($"PG-Test benchmark {Application.version} {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType}, {SystemInfo.processorType}, native timings={timing}. Blank counters unavailable. Camera duration is elapsed CPU-side time including waits. Process CPU sums all threads.");
                using var draws=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Draw Calls Count");
                using var triangles=ProfilerRecorder.StartNew(ProfilerCategory.Render,"Triangles Count");
                using var process=System.Diagnostics.Process.GetCurrentProcess();
                using var probe=new FrameProbe(eyes);
                var native=new FrameTiming[1];
                var end=new WaitForEndOfFrame();
                var samples=new CabinFrame[16384];
                var values=new double[samples.Length];
                // Positions are fixed between builds. The fleet camera is
                // in sea coordinates, the rest ride with the player's ship.
                yield return Measure("Fleet",new(-398,32,122),new(-530,20,201),48,true);
                yield return Measure("Hull",new(37,1.64f,-23.58f),new(3,.85f,-6.03f),48);
                yield return Measure("Door",new(.56f,1.59f,-5.6f),new(-.6f,1.65f,-13),65);
                yield return Measure("LookingIn",new(1.85f,1.61f,-29.35f),new(.81f,1.35f,-25.28f),52);
                yield return Measure("LookingOut",new(.28f,1.55f,-23.92f),new(.81f,1.32f,-26.25f),62);

                yield return Measure("Below",new(-.56f,-.91f,5.1f),new(-1.92f,-1.1f,-1.3f),62);

                IEnumerator Measure(string label,Vector3 from,Vector3 at,float fov,bool sea=false)
                {
                    const double warmSeconds=2, sampleSeconds=7;
                    double warm=Time.realtimeSinceStartupAsDouble,previous=warm;
                    int count=0,manual=0,invalid=0,collections=0,ships=0;
                    double start=0,processStart=0;
                    ulong lastStamp=0;
                    var look=Quaternion.LookRotation(at-from);
                    do
                    {
                        eyes.fieldOfView=fov;
                        eyes.transform.SetPositionAndRotation(sea ? Sea.ToDeck(from) : from,
                            sea ? Quaternion.Inverse(Sea.Rotation)*look : look);
                        view.BenchmarkSky();
                        probe.Cameras=probe.EyeFrames=0;
                        if(timing) FrameTimingManager.CaptureFrameTimings();
                        yield return end;
                        bool hidden=probe.EyeFrames==0;
                        if(hidden) eyes.Render();
                        if(start==0 && ships==0) ships=view.BenchmarkShips();
                        yield return null;
                        double now=Time.realtimeSinceStartupAsDouble;
                        if(start==0)
                        {
                            if(now-warm<warmSeconds) continue;
                            Verify(!sea || ships>=2,"multiple display ships in fleet view");
                            Verify(eyes.pixelWidth==1920 && eyes.pixelHeight==1080 && pipeline.renderScale==1 &&
                                QualitySettings.vSyncCount==0 && Application.targetFrameRate==-1,"1080p uncapped benchmark");
                            collections=GC.CollectionCount(0);
                            processStart=process.TotalProcessorTime.TotalMilliseconds;
                            previous=start=Time.realtimeSinceStartupAsDouble;
                            continue;
                        }
                        if(hidden) manual++;
                        if(probe.EyeFrames!=1 || InMenu || Shipyard.IsOpen) invalid++;
                        var s=new CabinFrame { wall=(now-previous)*1000,cameras=(probe.End-probe.Begin)*1000 };
                        if(draws.Valid && draws.Count>0) s.draws=draws.LastValue;
                        if(triangles.Valid && triangles.Count>0) s.triangles=triangles.LastValue;
                        if(timing && FrameTimingManager.GetLatestTimings(1,native)>0 &&
                            native[0].frameStartTimestamp!=lastStamp)
                        {
                            lastStamp=native[0].frameStartTimestamp;
                            s.cpu=native[0].cpuFrameTime;
                            s.gpu=native[0].gpuFrameTime;
                        }
                        samples[count++]=s;
                        previous=now;
                    } while(start==0 || previous-start<sampleSeconds && count<samples.Length);

                    double elapsed=previous-start;
                    double cpu=(process.TotalProcessorTime.TotalMilliseconds-processStart)/count;
                    int gc=GC.CollectionCount(0)-collections;
                    Verify(invalid==0 && count>=30,label+" benchmark missing camera frames, menus or too few samples");
                    string Metric(Func<CabinFrame,double> select,int percentile,out int n)
                    {
                        n=0;
                        for(int i=0;i<count;i++)
                        {
                            double value=select(samples[i]);
                            if(value>0 && double.IsFinite(value)) values[n++]=value;
                        }
                        if(n==0) return "";
                        Array.Sort(values,0,n);
                        return Number(values[(n*percentile-1)/100]);
                    }
                    string median=Metric(s=>s.wall,50,out _),p95=Metric(s=>s.wall,95,out _),p99=Metric(s=>s.wall,99,out _);
                    string camera=Metric(s=>s.cameras,50,out _);
                    string nativeCpu=Metric(s=>s.cpu,50,out int nCpu),nativeGpu=Metric(s=>s.gpu,50,out int nGpu);
                    string calls=Metric(s=>s.draws,50,out _),tris=Metric(s=>s.triangles,50,out _);
                    summary.WriteLine(Invariant($"{label},1920,1080,{count},{elapsed:F4},{count/elapsed:F3},{median},{p95},{p99},{cpu:F4},{camera},{nativeCpu},{nativeGpu},{calls},{tris},{nCpu},{nGpu},{ships},{manual},{gc}"));
                    for(int i=0;i<count;i++)
                    {
                        var s=samples[i];
                        frames.WriteLine(Invariant($"{label},{i},{s.wall:F4},{s.cameras:F4},{Number(s.cpu)},{Number(s.gpu)},{Number(s.draws)},{Number(s.triangles)}"));
                    }
                    summary.Flush();
                    frames.Flush();
                    Debug.Log($"PG-Test {label} 1920x1080 {count} frames {count/elapsed:F1} fps median={median}ms p95={p95}ms process CPU={cpu:F2}ms native GPU samples={nGpu} manual={manual}");
                }
            }
            finally
            {
                if(visible) grip.gameObject.SetActive(true);
                eyes.targetTexture=oldTarget;
                eyes.fieldOfView=field;
                RenderTexture.ReleaseTemporary(target);
                QualitySettings.vSyncCount=sync;
                Application.targetFrameRate=limit;
                OnDemandRendering.renderFrameInterval=interval;
                pipeline.renderScale=scale;
            }
            Debug.Log("PG-Test cabin benchmark passed");
            static string Number(double value)=>value>0 ? Invariant($"{value:F4}") : "";
        }
    }

    public sealed partial class DeckView
    {
        internal void BenchmarkSky()=>skyBox.position=viewer.position;
        internal int BenchmarkShips()
        {
            int count=0;
            var planes=GeometryUtility.CalculateFrustumPlanes(viewCamera);
            foreach(var display in exhibits)
                if(display.ship.Root.gameObject.activeInHierarchy &&
                    GeometryUtility.TestPlanesAABB(planes,display.ship.Root.GetComponent<MeshRenderer>().bounds)) count++;
            return count;
        }
    }
}
