using System.Collections;
using System.IO;
using System.Linq;
using PG.CrewBases1710;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Automated case inside the existing blade trial. No player option,
        // simulation or input change outside this fixture.
        internal readonly bool gunnerTest=HasFlag("-boardingTest") && HasFlag("-bladeTest") && HasFlag("-gunnerTest");
        internal bool GunnerBaseline=>(gunnerTest || crowdTest) && baseline;
        readonly bool baseline=HasFlag("-gunnerBaseline");
        internal long GunnerTicks;
        int attacks;
        float lastStart;
        static Vector3 Observer(float z)=>new(1.94f,0,z-2.16f);

        void StageGunner()
        {
            if(!crew.TryGetValue(1,out var captain)) return;
            float t=fight.Clock,now=AuthorityFrame.Time,z=fight.Gate;
            var hands=Range.Watch[0];
            ref var g=ref hands[2];
            ref var hire=ref Watch.Poses[0];
            captain.Pose.Feet=crossing.Here(Observer(z));
            if(crew.TryGetValue(2,out var observer))
                observer.Pose.Feet=crossing.Here(new Vector3(-1.45f,0,z-2.41f));
            if(beat==0)
            {
                for(int i=0;i<hands.Length;i++)
                {
                    hands[i].Action=TaskAtSea.Fence;
                    hands[i].Facing=180;
                    hands[i].Feet=new Vector3(-1.86f+.84f*i,0,z+2.25f);
                }
                beat++;
            }
            float Ramp(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float run=.96f*PirateModel.BodyScale;
            var end=new Vector3(.62f,0,z+.30f);
            g.Feet=end-Vector3.forward*(run*(1-Ramp(.6f+8/30f,.6f+50/30f)));
            g.Facing=(short)Mathf.RoundToInt(90*Ramp(.6f+37/30f,.6f+60/30f));
            // The first strike lands. The second loses range. Cancel the third
            // before the edge descends. Two short advances brake on opposite feet.
            float retreat=.45f*(Ramp(4.53f,4.83f)-Ramp(5.24f,5.64f));
            hire.Feet=crossing.Here(end+Vector3.right*(1.22f+retreat)+Vector3.forward*retreat);
            hire.Facing=Bearing(crossing.Here(end)-hire.Feet);
            hire.Action=TaskAtSea.Fence;
            if(attacks==0 && t>=3.17f || attacks==1 && t>=4.48f || attacks==2 && t>=5.79f)
            {
                attacks++;
                g.ActionStart=lastStart=now;
                defence[2].Feet.Blow=TaskAtSea.Slash;
                stabs[2]=new Strike{Target=CrewWatch.Id(0),Contact=now+ContactTime(TaskAtSea.Slash),
                    Direction=hire.Feet-crossing.Here(g.Feet)};
                Debug.Log($"PG-Test attack {attacks} at {t:F4} clock {now:F4}");
            }
            if(attacks==3 && now-lastStart>=.199f) stabs[2]=default;
            bool cutting=attacks!=0 && now-lastStart<(attacks==3 ? .199f : .69f);
            g.Action=cutting ? TaskAtSea.Slash : t<3 ? TaskAtSea.Rush : TaskAtSea.Fence;
            if(t<.6f) g.Action=TaskAtSea.Fence;
            if(t>=6.67f)
            {
                g.Action=t<7.70f || t>=8.1f && t<9.49f ? TaskAtSea.Rush : TaskAtSea.Fence;
                g.Facing=180;
                float rightBrake=Mathf.Min(Mathf.SmoothStep(0,1,23f/42),Ramp(6.67f+8/30f,6.67f+50/30f));
                float leftBrake=Mathf.Min(Mathf.SmoothStep(0,1,33f/42),Ramp(8.1f+8/30f,8.1f+50/30f));
                g.Feet=end-Vector3.forward*run*(rightBrake+leftBrake);
                if(t>=10.05f){g.Action=TaskAtSea.Walk; g.Feet-=Vector3.forward*Ramp(10.05f,10.7f);}
            }
            g.BladeSpace=Measure(Vector3.Distance(crossing.Here(g.Feet),hire.Feet));
            if(stabs[2].Target==0) return;
            FinishThrust(2,now);
            if(stabs[2].Target==0)
                Debug.Log($"PG-Test resolved {attacks} elapsed {now-lastStart:F5} hp {hire.Health.HP}");
        }

        IEnumerator GunnerTrial()
        {
            if(solo)
            {
                Time.captureFramerate=60;
                Hands=new Crew(1710); // Same opponent and outfit in both recordings.
            }
            bool record=solo && HasFlag("-boardingClip");
            float limit=Time.realtimeSinceStartup+300;
            var endFrame=new WaitForEndOfFrame();
            var guns=GetComponent<GunView>();
            bool ordered=false;
            var revision=System.Environment.GetEnvironmentVariable("PG_TEST_REVISION") ?? Application.buildGUID;
            Debug.Log($"PG-Test {revision} {Application.buildGUID} old={baseline} solo={solo}");
            using var csv=new StreamWriter("PG-Test-motion.csv");
            csv.WriteLine("revision,frame,seconds,age,action,clip,key,plants,leftX,leftY,leftZ,rightX,rightY,rightZ,gripMM,adjustMM,edgeX,tipHeight,hp,contact,gap,helpers,crew,poseUS,frameMS,rootX,rootZ,yaw");
            using var movie=record ? new GunnerFrames() : null;
            int f=0,passes=-1;
            Transform left=null,right=null;
            MasterBendDriver bend=null;
            GarmentFlex cloth=null;
            double last=Time.realtimeSinceStartupAsDouble;
            while(Time.realtimeSinceStartup<limit)
            {
                yield return endFrame;
                if(!CrewReady || !WatchReady(0) || Watch.Poses[1].Recruit==0) continue;
                if(!ordered && sailing.Ship.Seconds>1 && Range.Brigs[0].Position.x>0)
                {
                    ordered=true;
                    if(LocalId==1) { Equip(0); OrderGrapple(); }
                }
                if(!fight.Bridged) continue;
                float t=fight.Clock,z=fight.Gate;
                var deck=new BoardingDeck(fight,Sea,Range.Brigs[0]);
                var eye=LocalId==1 ? Observer(z) : new Vector3(-1.45f,0,z-2.41f);
                command.Yaw=Bearing(deck.Here(new Vector3(1.06f,0,z+.06f))-deck.Here(eye));
                pitch=14;
                var actor=guns.WatchModel(0,2);
                if(actor==null) continue;
                if(!left)
                {
                    var joints=actor.Wardrobe.Clothes.Surface.bones;
                    left=joints.Single(b=>b.name=="LeftFoot");
                    right=joints.Single(b=>b.name=="RightFoot");
                    bend=actor.Wardrobe.GetComponent<MasterBendDriver>();
                    cloth=actor.Wardrobe.GetComponent<GarmentFlex>();
                    Debug.Log($"PG-Test {actor.Kit.Current.id}, {actor.Wardrobe.Clothes.Character.id}, {actor.Kit.Current.melee}");
                }
                var g=Range.Watch[0][2];
                var h=Watch.Poses[0];
                var p=actor.Pilot;
                bool active=p && p.Posing;
                var root=actor.Root;
                Vector3 l=root.parent.InverseTransformPoint(left.position),r=root.parent.InverseTransformPoint(right.position);
                var weapon=actor.Kit.Held;
                var tip=weapon ? weapon.transform.Find("EdgeTip") : null;
                var heel=weapon ? weapon.transform.Find("EdgeBase") : null;
                var edge=tip && heel ? root.InverseTransformPoint((tip.position+heel.position)*.5f) : Vector3.zero;
                bool fresh=actor.Contact.Fresh;
                bool helpers=bend.LastFrame==Time.frameCount && cloth.LastFrame==Time.frameCount &&
                    (passes<0 || bend.Passes==passes+1);
                passes=bend.Passes;
                double now=Time.realtimeSinceStartupAsDouble;
                double cost=GunnerTicks*1e6/System.Diagnostics.Stopwatch.Frequency;
                GunnerTicks=0;
                csv.WriteLine(System.FormattableString.Invariant($"{revision},{f},{t:F5},{sailing.Ship.Seconds-g.ActionStart:F5},{g.Action},{(active?p.Clip:-1)},{(active?p.Frame:-1):F4},{(active?p.Plants:0)},{l.x:F6},{l.y:F6},{l.z:F6},{r.x:F6},{r.y:F6},{r.z:F6},{(active?p.GripGap*1000:-1):F6},{(active?p.Adjustment*1000:0):F5},{edge.x:F6},{(tip?root.InverseTransformPoint(tip.position).y:0):F5},{h.Health.HP},{(fresh?1:0)},{(fresh?actor.EdgeGap:-1):F5},{(helpers?1:0)},{view.WatchModels.Count},{cost:F3},{(now-last)*1000:F3},{root.localPosition.x:F5},{root.localPosition.z:F5},{root.localEulerAngles.y:F3}"));
                last=now;
                if(record && t>=.48f && t<6.65f) movie.Write();
                if(!record && solo && (f==75 || f==215 || f==222 || f==371))
                    view.Capture("PG-Test-"+f,1920);
                f++;
                if(t<10.8f) continue;
                csv.Flush();
                Verify(h.Health.HP==65,"one damaging cut, miss and interrupt");
                Verify(baseline || p!=null,"pilot loaded");
                Verify(!active && g.Action==TaskAtSea.Walk,"returned to patrol");
                Debug.Log($"PG-Test gunner trial passed {revision} {f} frames");
                Application.Quit();
                yield break;
            }
            Verify(false,"gunner trial timeout");
        }

        // Stream the existing gameplay camera to a local encoder for the automated run.
        sealed class GunnerFrames : System.IDisposable
        {
            readonly System.Diagnostics.Process ffmpeg;
            readonly RenderTexture rt=new(1920,1080,24);
            readonly Texture2D frame=new(1920,1080,TextureFormat.RGB24,false);
            internal GunnerFrames()
            {
                string encoder=System.Environment.GetEnvironmentVariable("PG_TEST_FFMPEG");
                if(!File.Exists(encoder)) throw new FileNotFoundException("Local PG-Test encoder");
                rt.Create();
                ffmpeg=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(encoder,
                    "-loglevel error -f rawvideo -pix_fmt rgb24 -s 1920x1080 -r 60 -i pipe:0 -an -vf vflip,scale=out_range=tv:out_color_matrix=bt709,format=yuv420p -colorspace bt709 -color_trc bt709 -color_primaries bt709 -c:v libx264 -crf 15 -threads 5 -preset veryfast -movflags +faststart PG-Test.mp4")
                    {UseShellExecute=false,RedirectStandardInput=true,CreateNoWindow=true});
            }
            internal void Write()
            {
                var cam=Camera.main;
                var old=cam.targetTexture;
                var previous=RenderTexture.active;
                try
                {
                    cam.targetTexture=rt;
                    cam.Render();
                    RenderTexture.active=rt;
                    frame.ReadPixels(new Rect(0,0,1920,1080),0,0,false);
                }
                finally {cam.targetTexture=old; RenderTexture.active=previous;}
                ffmpeg.StandardInput.BaseStream.Write(frame.GetRawTextureData(),0,1920*1080*3);
            }
            public void Dispose()
            {
                ffmpeg.StandardInput.Close();
                ffmpeg.WaitForExit();
                Debug.Log($"PG-Test encoder exit {ffmpeg.ExitCode}");
                ffmpeg.Dispose();
                rt.Release(); Destroy(frame); Destroy(rt);
            }
        }
    }
}
