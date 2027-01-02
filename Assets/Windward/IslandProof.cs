#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using System.Collections;
using System.IO;
using System.Text;

namespace PirateGame
{
    internal sealed partial class WindwardMap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartIslandProof()
        {
            if(!SessionState.GetBool("IslandProof",false))return;
            SessionState.EraseBool("IslandProof");
            FindAnyObjectByType<VoyageConnection>().StartCoroutine(CheckIslands());
        }
        static IEnumerator CheckIslands()
        {
            for(int i=0;i<300;i++)
            {
                yield return null;
                var map=FindAnyObjectByType<WindwardMap>();
                if(!map||!map.Flying)continue;
                yield return map.SurveyFlora();
                SessionState.SetBool("IslandProofDone",true);
                EditorApplication.ExitPlaymode();
                yield break;
            }
            EditorApplication.Exit(2);
        }
        IEnumerator SurveyFlora()
        {
            const string folder="Art/IslandFlora/";
            Directory.CreateDirectory(folder);
            var counts=new int[Stops.Length,2];
            var coastPoint=new Vector3[Stops.Length];
            var best=new float[Stops.Length];
            int invalid=0;
            uint signature=1;
            foreach(var cell in forest.Values)foreach(var t in cell)
            {
                float x=t.point.x,z=t.point.z;
                float y=Surface(x,z,out var normal);
                if(y<flora.highWater || y<t.point.y || normal.y<Mathf.Cos(flora.maximumSlope*Mathf.Deg2Rad)||Protected(x,z,t.radius)||Nearest(x,z,(int)x/Cell,(int)z/Cell,out _,true)+.0001f<t.radius)invalid++;
                signature=unchecked(31*signature+(uint)(100*x)+(uint)(100*z)*17+(uint)t.type);
                int id=0;float dist=float.MaxValue;
                for(int j=0;j<Stops.Length;j++)
                {
                    var s=Stops[j];
                    float d=(x-s.east)*(x-s.east)+(z-s.north)*(z-s.north);
                    if(d<dist){dist=d;id=j;}
                }
                counts[id,t.type<10?0:1]++;
                float score=normal.y-Mathf.Abs(y-3.6f)*.1f;
                if(t.type>=10 && score>best[id]){coastPoint[id]=t.point;best[id]=score;}
            }
            int populated=0;
            var output=new StringBuilder("Nearest survey stop,Hardwoods,Palms\n");
            for(int i=0;i<Stops.Length;i++)
            {
                if(counts[i,0]+counts[i,1]>0)populated++;
                output.AppendLine($"{Stops[i].name},{counts[i,0]},{counts[i,1]}");
            }
            File.WriteAllText(folder+"IslandCounts.csv",output.ToString());
            Debug.Log($"Flora audit: {populated} survey regions, {invalid} invalid, signature {signature}");
            if(populated!=Stops.Length||invalid!=0){EditorApplication.Exit(4);yield break;}
            IEnumerator Shot(string label,Vector3 from,Vector3 aim)
            {
                var angles=Quaternion.LookRotation(aim-from).eulerAngles;
                InspectAt(from,angles.y,angles.x);
                for(int i=0;i<8;i++)yield return null;
                scene.Capture(label,1600);
                File.Copy("Builds/"+label+".png",folder+label+".png",true);
                Debug.Log($"Flora view {label} at {from} with {live.Count} nearby models");
            }
            // Check sampled lower layers on every coast, including deterministic regeneration.
            int lowCount=0;
            for(int id=0;id<Stops.Length;id++)
            {
                var cp=coastPoint[id];
                if(best[id]==0)continue;
                for(int k=-2;k<=2;k++)
                {
                    int x=(int)cp.x/Cell+k,z=(int)cp.z/Cell;
                    var first=Ground(x,z);
                    var again=Ground(x,z);
                    if(first.Count!=again.Count){EditorApplication.Exit(5);yield break;}
                    for(int n=0;n<first.Count;n++)
                    {
                        var p=first[n];
                        if(p.point!=again[n].point || p.type!=again[n].type ||
                           Surface(p.point.x,p.point.z,out _) <flora.highWater || Protected(p.point.x,p.point.z,p.radius))
                        {EditorApplication.Exit(6);yield break;}
                        lowCount++;
                    }
                }
            }
            Debug.Log("Repeatable coastal samples "+lowCount);
            // Exercise the Inspector rebuild without persisting a test clearing.
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-floraRebuild")>=0)
            {
                var original=flora.clearings;
                var at=coastPoint[1];
                try
                {
                    var zones=new System.Collections.Generic.List<Vector3>(original);
                    zones.Add(new Vector3(at.x,at.z,35));
                    flora.clearings=zones.ToArray();
                    flora.replant.Invoke();
                    foreach(var group in forest.Values)foreach(var tree in group)
                        if(Protected(tree.point.x,tree.point.z,tree.radius))throw new System.Exception("Clearing conflict");
                }
                finally {flora.clearings=original;flora.replant.Invoke();}
                uint check=1;
                foreach(var group in forest.Values)foreach(var tree in group)
                    check=unchecked(31*check+(uint)(100*tree.point.x)+(uint)(100*tree.point.z)*17+(uint)tree.type);
                if(check!=signature){EditorApplication.Exit(7);yield break;}
                Debug.Log("Clearing and regeneration verified "+check);
            }
            var target=new Vector3(13472,3,19456);
            yield return Shot("Telmo",target+new Vector3(12,10,-45),target+Vector3.up*2);
            yield return Shot("Beach",target+new Vector3(0,.6f,-9),target+new Vector3(-10,2,12));
            yield return Shot("Forest",target+new Vector3(-16,6.5f,35),target+new Vector3(-13,8,51));
            foreach(int i in new[]{1,16,8,5})
            {
                var s=Stops[i];var c=new Vector3(s.east,0,s.north);
                yield return Shot("Island"+i,c+new Vector3(0,s.radius*.95f,-s.radius*1.66f),c);
                var p=coastPoint[i];
                if(best[i]>0)
                {
                    var offshore=(p-c);offshore.y=0;
                    var view=p+offshore.normalized*43;
                    view.y=Mathf.Max(p.y+7,Floor(new Vector2(view.x,view.z))+6);
                    yield return Shot("Shore"+i,view,p+Vector3.up*3);
                }
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-floraFilm")<0)yield break;
            const int w=1600,h=900,fps=30;
            var track=new VideoTrackAttributes{width=w,height=h,frameRate=new MediaRational(fps),includeAlpha=false,bitRateMode=VideoBitrateMode.High};
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            var frame=new Texture2D(w,h,TextureFormat.RGBA32,false);
            Time.captureFramerate=fps;
            bool walk=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-floraWalk")>=0;
            Vector3 start=default,dir=default;
            if(walk)
            {
                // Score continuous beach approaches against actual generated trunks and shrubs.
                var obstacles=new System.Collections.Generic.List<Plant>();
                for(int j=1214;j<=1221;j++)
                for(int i=838;i<=845;i++)
                {
                    if(forest.TryGetValue(Square(i,j),out var trees))obstacles.AddRange(trees);
                    foreach(var plant in Ground(i,j))if(plant.type<28)obstacles.Add(plant);
                }
                float highest=float.NegativeInfinity;
                for(int x=13447;x<=13491;x++)
                for(int a=-36;a<=24;a+=2)
                {
                    var origin=new Vector3(x,0,19445);
                    var forward=Quaternion.Euler(0,a,0)*Vector3.forward;

                    float score=-5*Mathf.Abs(Surface(x,19445,out _)-1.7f);
                    foreach(var plant in obstacles)
                    {
                        var delta=plant.point-origin;delta.y=0;
                        float along=Vector3.Dot(delta,forward);
                        if(along<0||along>60)continue;
                        float gap=(delta-forward*along).magnitude;
                        if(gap<(plant.type<20?1.25f:1f)&&along<52)score-=100;
                        if(plant.type<20&&gap<9)score+=along>29?3:1;
                    }
                    if(score>highest){highest=score;start=origin;dir=forward;}
                }
                Debug.Log($"Walking from {start} along {dir} score {highest}");
            }
            bool orbit=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-rootOrbit")>=0;
            if(orbit && rootFocus==Vector3.zero)throw new System.Exception("Missing hardwood");
            float initialNear=eye.nearClipPlane;
            if(orbit)eye.nearClipPlane=.035f;
            int frames=walk?900:120;
            using(var encoder=new MediaEncoder(folder+(orbit?"BarkOrbit.mp4":walk?"WildShore.mp4":"IslandSurvey.mp4"),track))
            {
                for(int section=0;section<(orbit?3:walk?3:4);section++)
                {
                    if(orbit)frames=240;
                    else if(walk && section>0){frames=165;eye.nearClipPlane=.032f;}
                    for(int k=-6;k<frames;k++)
                    {
                        float t=Mathf.Max(0,k)/(frames-1f);
                        Vector3 from,aim;
                        if(orbit)
                        {
                            float s=t*t*(3-2*t);
                            float az=section==0?249+68*s:section==1?167-47*s:35+34*s;
                            var d=Quaternion.Euler(0,az,0)*Vector3.forward;
                            float range=section==0?2.82f-.91f*s:1.86f+.96f*s;
                            if(section==2)range=1.38f+.47f*s;
                            from=rootFocus+d*range;
                            from.y=Bed(from.x,from.z)+(section==0?1.14f-.57f*s:.56f+.78f*s);
                            aim=rootFocus+d*(section==0?.51f+.18f*s:.62f);
                            aim.y=Bed(aim.x,aim.z)+(section==0?.34f-.14f*s:.18f+.27f*s);
                            if(section==2)
                            {
                                from.y=rootFocus.y+1.92f-.59f*s;
                                aim=rootFocus+Vector3.up*(1.61f-1.16f*s)+d*.33f;
                            }
                        }
                        else if(walk && section>0)
                        {
                            bool shell=section==1;
                            var d=Quaternion.Euler(0,(shell?-34:252)+t*(shell?96:62),0)*Vector3.forward;
                            aim=shell?shellFocus+Vector3.up*.012f:rootFocus+d*.78f;
                            if(!shell)aim.y=Bed(aim.x,aim.z)+.19f;
                            from=aim+d*(shell?.179f+.045f*(1-t):1.48f-.41f*t)+Vector3.up*(shell?.135f:.59f-.2f*t);
                        }
                        else if(walk)
                        {
                            float beat=t*30*1.84f*Mathf.PI;
                            from=start+dir*(51*t)+Vector3.Cross(Vector3.up,dir)*(.032f*Mathf.Sin(beat));
                            from.y=Surface(from.x,from.z,out _)+1.66f+.022f*Mathf.Sin(2*beat);
                            float turn=-30*(1-Ramp(0,.16f,t))+8*Mathf.Sin(10*t)-13*Ramp(.84f,1,t);
                            aim=from+Quaternion.Euler(0,turn,0)*dir*10+Vector3.up*(-.36f+.55f*Mathf.Sin(8*t));
                        }
                        else if(section==0)
                        {
                            var c=Stops[16];
                            aim=new Vector3(c.east,2,c.north);
                            from=aim+new Vector3(Mathf.Lerp(-191,92,t),125,-279);
                        }
                        else if(section==1 || section==3)
                        {
                            int id=section==1?1:8;
                            var p=coastPoint[id];
                            var c=Stops[id];
                            var d=new Vector3(p.x-c.east,0,p.z-c.north).normalized;
                            from=p+d*(33-t*13)+Vector3.Cross(Vector3.up,d)*Mathf.Lerp(-14,10,t);
                            from.y=Mathf.Max(p.y+4,Floor(new Vector2(from.x,from.z))+4);
                            aim=p+Vector3.up*3-d*6;
                        }
                        else
                        {
                            from=target+new Vector3(-16+t*5,0,34+9*t);
                            from.y=Floor(new Vector2(from.x,from.z))+1.75f;
                            aim=from+new Vector3(-6+9*t,1.2f,13);
                        }
                        var angles=Quaternion.LookRotation(aim-from).eulerAngles;
                        InspectAt(from,angles.y,angles.x);
                        yield return null;
                        if(k<0)continue;
                        var prev=RenderTexture.active;
                        eye.targetTexture=rt;
                        eye.Render();
                        eye.targetTexture=null;
                        RenderTexture.active=rt;
                        frame.ReadPixels(new Rect(0,0,w,h),0,0);
                        RenderTexture.active=prev;
                        frame.Apply(false);
                        if(!encoder.AddFrame(frame)){EditorApplication.Exit(8);yield break;}
                        if(orbit)
                        {
                            if(k%60==0)File.WriteAllBytes(folder+"Bark"+(section*4+k/60)+".png",frame.EncodeToPNG());
                            continue;
                        }
                        if(walk && section>0 && k==80)File.WriteAllBytes(folder+"Macro"+section+".png",frame.EncodeToPNG());
                        if(walk && section==0 && k%150==0)File.WriteAllBytes(folder+"Wild"+(k/150)+".png",frame.EncodeToPNG());
                        if(!walk && k==60)File.WriteAllBytes(folder+"Film"+section+".png",frame.EncodeToPNG());
                    }
                    Debug.Log("Vegetation shot complete "+section);
                }
            }
            Time.captureFramerate=0;
            eye.nearClipPlane=initialNear;
            if(walk && shellFocus!=Vector3.zero && rootFocus!=Vector3.zero)
            {
                float oldNear=eye.nearClipPlane;
                eye.nearClipPlane=.04f;
                for(int r=0;r<8;r++)
                {
                    var d=Quaternion.Euler(0,r*45,0)*Vector3.forward;
                    yield return Shot("Valve"+r,shellFocus+d*.32f+Vector3.up*.28f,shellFocus);
                }
                for(int r=0;r<8;r++)
                {
                    var d=Quaternion.Euler(0,r*45,0)*Vector3.forward;
                    var aim=rootFocus+d*.93f;
                    aim.y=Bed(aim.x,aim.z);
                    yield return Shot("Root"+r,aim+d*1.23f+Vector3.up*.61f,aim);
                }
                eye.nearClipPlane=oldNear;
            }
            RenderTexture.ReleaseTemporary(rt);
            Destroy(frame);
        }
    }
}
#endif
