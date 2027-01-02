using UnityEngine;
using System.Collections;
namespace PirateGame
{
    internal sealed partial class WindwardMap
    {
        bool bench;
        IEnumerator MeasureWalk()
        {
            // Repeat the approach at the actual walk speed. Sample frame
            // times without screenshots, logging or allocations in the loop.
            var times=new double[6000];
            double elapsed=0;
            int frames=0;
            for(int k=-120;k<times.Length&&elapsed<12;k++)
            {
                var pos=new Vector3(13464,0,19445)+new Vector3(-.342f,0,.93969f)*(float)(elapsed*2.45);
                pos.y=Bed(pos.x,pos.z)+WalkEye;
                InspectAt(pos,-20,10);
                double start=Time.realtimeSinceStartupAsDouble;
                yield return null;
                if(k<0)continue;
                double dt=Time.realtimeSinceStartupAsDouble-start;
                times[frames++]=dt*1000;
                elapsed+=dt;
            }
            System.Array.Sort(times,0,frames);
            Debug.Log($"Walk test {frames/elapsed:F1} FPS, p95 {times[(int)(frames*.95)]:F2} ms, p99 {times[(int)(frames*.99)]:F2} ms, peak {times[frames-1]:F2} ms");
        }
        IEnumerator BenchmarkForest()
        {
            bench=true;
            Application.runInBackground=true;
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=-1;
            hideHelp=true;
            var samples=new double[240];
            Debug.Log($"Forest test {Screen.width}x{Screen.height} {SystemInfo.graphicsDeviceName}");
            yield return MeasureWalk();
            // Repeat the turn to distinguish the first trip through the sector from a warm cache.
            for(int pass=0;pass<4;pass++)
            {
                int peak=0;
                int[] gc=new int[240];
                double[] streaming=new double[240];
                int[] active=new int[240];
                double total=0,models=0;
                for(int k=-60;k<samples.Length;k++)
                {
                    float t=Mathf.Max(0,k)/239f;
                    Vector3 p=new Vector3(13464,0,19445)+new Vector3(-.342f,0,.93969f)*(pass==0?t*51:43);
                    p.y=Bed(p.x,p.z)+1.66f;
                    InspectAt(p,pass==0?-20+12*Mathf.Sin(t*6):360*t,4);
                    int cycles=System.GC.CollectionCount(0);
                    double start=Time.realtimeSinceStartupAsDouble;
                    yield return null;
                    if(k<0)continue;
                    samples[k]=Time.realtimeSinceStartupAsDouble-start;
                    streaming[k]=streamMS;
                    gc[k]=System.GC.CollectionCount(0)-cycles;
                    active[k]=live.Count;
                    total+=samples[k];
                    peak=Mathf.Max(peak,live.Count);
                    models+=live.Count;
                }
                for(int j=0;j<samples.Length;j++)if(samples[j]>.009)
                    Debug.Log($"Hitch {pass}/{j} {1000*samples[j]:F2} ms streaming {streaming[j]:F2} ms GC {gc[j]} live {active[j]} blocks {farBlocks.Count}");
                System.Array.Sort(samples);
                Debug.Log($"Forest test pass {pass}: {samples.Length/total:F1} FPS, p95 {1000*samples[227]:F2} ms, peak {1000*samples[239]:F2} ms, mean live {models/samples.Length:F0}, max {peak}");
                if(pass<2)scene.Capture("Smooth"+pass,1600);
                for(int j=0;j<5;j++)yield return null;
            }
            yield return MeasureWalk();
            // Coastal approach with distant crowns silhouetted against the sky.
            for(int k=0;k<90;k++)
            {
                InspectAt(new Vector3(13495,22,19360),-20,6);
                yield return null;
            }
            scene.Capture("CanopyCoast",1920);
            for(int k=0;k<120;k++)
            {
                InspectAt(new Vector3(13464,Bed(13464,19445)+1.66f,19445),85,19);
                yield return null;
            }
            scene.Capture("TideBeach",2560);
            Application.Quit();
        }
    }
}
