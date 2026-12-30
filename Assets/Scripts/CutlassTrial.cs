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
        // A local recording on the matched T6 boarding drill. The normal
        // server and two clients use the existing blade and gunner trials.
        internal readonly bool crowdTest=HasFlag("-solo") && HasFlag("-boardingTest") &&
            HasFlag("-bladeTest") && HasFlag("-crewCutTest") && HasFlag("-matchBoard") &&
            PatrolBoard && PatrolChoice%10==6;
        const int Pairs=8;
        int[] duelists;
        readonly int[] rounds=new int[Pairs];
        int landed,missed,stopped;
        static float Fade(float a,float b,float t)=>Mathf.SmoothStep(0,1,(t-a)/(b-a));
        static Vector3 Lookout(float t)=>new(.24f-.47f*Fade(2.05f,4.6f,t),0,-.26f);

        // Alternate the attacker across two files. The partners close, trade
        // a real hit apiece, then either slip out of measure or check the lift.
        // The only hand-authored inputs here are movement and attack orders.
        void StageCutlassCrew()
        {
            var guards=Range.Watch[fight.Ship];
            float t=fight.Clock,now=AuthorityFrame.Time;
            if(duelists==null)
            {
                duelists=Enumerable.Range(0,guards.Length).Where(i=>guards[i].Role==PatrolRange.WatchRole.Gunner).ToArray();
                Debug.Log($"PG-Test deck {fight.Ship}, {guards.Length} watch, {duelists.Length} gunners, {Hands.Roster.Count} hires");
                Verify(duelists.Length>=Pairs && Hands.Roster.Count>=Pairs,"two full files");
                // Keep other stations occupied without leaving the defenders
                // who came to meet the plank inside the staged sword lanes.
                int waiting=0;
                for(int j=0;j<guards.Length;j++)
                {
                    ref var g=ref guards[j];
                    g.Action=g.Rifle ? TaskAtSea.Ready : TaskAtSea.Fence;
                    g.Gun=-1;
                    if(System.Array.IndexOf(duelists,j,0,Pairs)>=0) continue;
                    if(g.Feet.y>-.5f && g.Feet.y<1 && g.Feet.z>-1 && g.Feet.z<9 && Mathf.Abs(g.Feet.x)<2.99f)
                    {
                        int k=waiting++;
                        g.Feet=new Vector3((k%2==0 ? 1:-1)*(1.04f+(k/2%2)*1.12f),0,-3.2f-k/4*1.12f);
                    }
                }
            }
            var observer=crew[LocalId];
            observer.Pose.Feet=crossing.Here(Lookout(t));
            for(int i=0;i<Pairs;i++)
            {
                int index=duelists[i],rank=i/2,side=i%2==0 ? -1 : 1;
                ref var g=ref guards[index];
                ref var h=ref Watch.Poses[i];
                bool left=(i+rank)%2==0;
                float first=.97f+(i*5%8)*.159f;
                float reply=first+1.39f+.09f*(i%3);
                float last=reply+1.34f+.23f*((i+1)%3);
                bool cancel=i%3==1;
                float retreat=cancel ? 0 : .56f*(Fade(last+.03f,last+.32f,t)-Fade(last+.68f,last+1.13f,t));
                float gather=.37f*(1-Fade(.08f,first-.12f,t));
                float angle=(left ? 90 : -90)+(i%3-1)*13;
                var direction=Quaternion.Euler(0,angle,0)*Vector3.forward;
                var middle=new Vector3(side*1.25f,0,2.03f+rank*1.86f+(side==1 ? .22f : 0));
                bool gunnerFirst=i%3!=1;
                var from=middle-direction*(.61f+gather+(gunnerFirst ? 0 : retreat));
                var to=middle+direction*(.61f+gather+(gunnerFirst ? retreat : 0));
                g.Feet=from;
                g.Facing=(short)angle;
                h.Feet=crossing.Here(to);
                h.Facing=Bearing(crossing.Here(from)-h.Feet);
                g.BladeSpace=Measure((to-from).magnitude);
                g.Action=h.Action=TaskAtSea.Fence;
                if(gather>.001f) { g.Action=TaskAtSea.Circle; h.Action=TaskAtSea.Charge; }
                if(retreat>.001f)
                {
                    if(gunnerFirst) h.Action=TaskAtSea.Dodge;
                    else g.Action=TaskAtSea.Dodge;
                }
                int round=t<first ? 0 : t<reply ? 1 : t<last ? 2 : 3;
                bool naval=round==2 ? !gunnerFirst : gunnerFirst;
                if(round!=rounds[i])
                {
                    rounds[i]=round;
                    float contact=now+ContactTime(TaskAtSea.Slash);
                    if(naval)
                    {
                        g.ActionStart=now;
                        defence[index].Feet.Blow=TaskAtSea.Slash;
                        stabs[index]=new Strike{Target=CrewWatch.Id(i),Direction=h.Feet-crossing.Here(from),Contact=contact};
                    }
                    else
                    {
                        h.ActionStart=now;
                        swords[i].Blow=TaskAtSea.Slash;
                        cuts[i]=new Strike{Target=(ulong)(index+1),Direction=from-to,Contact=contact};
                    }
                }
                if(round==0) continue;
                float age=now-(naval ? g.ActionStart : h.ActionStart);
                if(cancel && round==3 && age>=.199f)
                {
                    if(stabs[index].Target!=0 || cuts[i].Target!=0) stopped++;
                    stabs[index]=cuts[i]=default;
                    continue;
                }
                if(age<(naval ? .69f : .67f))
                {
                    if(naval) g.Action=TaskAtSea.Slash;
                    else h.Action=TaskAtSea.Slash;
                }
                if(stabs[index].Target==0 && cuts[i].Target==0) continue;
                int before=g.Health.HP+h.Health.HP;
                if(naval) FinishThrust(index,now);
                else FinishCut(i,to,now);
                if(stabs[index].Target!=0 || cuts[i].Target!=0) continue;
                int loss=before-g.Health.HP-h.Health.HP;
                if(loss>0) landed++; else missed++;
                Debug.Log($"PG-Test pair {i} naval {naval} age {age:F5} damage {loss}");
                Verify(Mathf.Abs(age-.38f)<.001f && (round==3 ? loss==0 : loss>0),"cutlass contact and range");
            }
        }

        sealed class CutProbe
        {
            readonly MasterBendDriver bend;
            readonly GarmentFlex cloth;
            readonly Transform l,r;
            internal readonly PirateModel Actor;
            int oldPlants,passes=-1;
            Vector3 anchorL,anchorR;
            internal int launches,contacts;
            internal float drift,grip,gap;
            bool swinging,contact;
            internal CutProbe(PirateModel actor)
            {
                Actor=actor;
                var w=actor.Wardrobe;
                bend=w.GetComponent<MasterBendDriver>();
                cloth=w.GetComponent<GarmentFlex>();
                var bones=w.Clothes.Surface.bones;
                l=bones.Single(b=>b.name=="LeftFoot");
                r=bones.Single(b=>b.name=="RightFoot");
            }
            internal bool Sample(BoardingDeck deck,bool hire,TaskAtSea action,bool baseline)
            {
                bool strike=action==TaskAtSea.Slash;
                var p=Actor.Pilot;
                bool active=p && p.Posing;
                if(strike && !swinging) launches++;
                swinging=strike;
                bool fresh=Actor.Contact.Fresh && !Actor.Contact.Defending;
                if(fresh && !contact) { contacts++; gap=Mathf.Max(gap,Actor.EdgeGap); }
                contact=fresh;
                bool ok=bend.LastFrame==Time.frameCount && cloth.LastFrame==Time.frameCount &&
                    (passes<0 || bend.Passes==passes+1);
                passes=bend.Passes;
                if(!active) { oldPlants=0; return ok && (!strike || baseline); }
                grip=Mathf.Max(grip,p.GripGap);
                void Probe(int bit,Transform foot,ref Vector3 anchor)
                {
                    if((p.Plants&bit)==0)return;
                    var at=Actor.Root.parent.InverseTransformPoint(foot.position);
                    if(hire) at=deck.There(at);
                    if((oldPlants&bit)==0) anchor=at;
                    drift=Mathf.Max(drift,Vector3.Distance(at,anchor));
                }
                Probe(1,l,ref anchorL);
                Probe(2,r,ref anchorR);
                oldPlants=p.Plants;
                return ok && !baseline && (!strike || p.Clip==1);
            }
        }

        IEnumerator CutlassTrial()
        {
            Time.captureFramerate=60;
            var end=new WaitForEndOfFrame();
            float until=Time.realtimeSinceStartup+360;
            bool ordered=false;
            var guns=GetComponent<GunView>();
            var probes=new CutProbe[2*Pairs];
            string revision=System.Environment.GetEnvironmentVariable("PG_TEST_REVISION") ?? Application.buildGUID;
            Debug.Log($"PG-Test {revision} {Application.buildGUID} crew, old={baseline}");
            using var csv=new StreamWriter("PG-Test-crew.csv");
            csv.WriteLine("revision,frame,seconds,watch,hires,active,slashes,poseUS,frameMS,errors");
            using var film=HasFlag("-boardingClip") ? new GunnerFrames() : null;
            int frame=0,errors=0;
            double previous=0;
            while(Time.realtimeSinceStartup<until)
            {
                yield return end;
                if(!ordered && CrewReady && !OnJackal && Hands.Roster.Count>=Pairs && sailing.Ship.Seconds>1)
                {
                    ordered=true;
                    Equip(0);
                    Verify(ApplyGrapple(LocalId,false),"matched crew grapple");
                }
                if(!fight.Bridged || duelists==null) continue;
                float t=fight.Clock;
                var deck=new BoardingDeck(fight,Sea,Range.Brigs[fight.Ship],gangways);
                var target=new Vector3(-.14f+.4f*Fade(1,3.4f,t),0,2.5f);
                command.Yaw=Bearing(deck.Here(target)-deck.Here(Lookout(t)));
                pitch=12;
                int active=0,slashes=0;
                var watch=Range.Watch[fight.Ship];
                for(int i=0;i<watch.Length;i++)
                    if(guns.WatchModel(fight.Ship,i)?.Pilot is {Posing:true}) active++;
                for(int i=0;i<Watch.Poses.Length;i++)
                    if(displayHands.Body(i)?.Pilot is {Posing:true}) active++;
                for(int i=0;i<probes.Length;i++)
                {
                    int lane=i/2,j=duelists[lane];
                    bool hire=i%2==1;
                    var actor=hire ? displayHands.Body(lane) : guns.WatchModel(fight.Ship,j);
                    if(actor==null) {errors++; continue;}
                    if(probes[i]==null)
                    {
                        probes[i]=new CutProbe(actor);
                        Debug.Log($"PG-Test slot {i} {actor.Kit?.Current.id} {actor.Wardrobe.Clothes.Character.id} {(hire ? actor.Wardrobe.Gear.Kit.Cutlass.ToString() : actor.Kit.Current.melee)}");
                    }
                    var action=hire ? Watch.Poses[lane].Action : watch[j].Action;
                    if(action==TaskAtSea.Slash) slashes++;
                    if(t>.3f && !probes[i].Sample(deck,hire,action,baseline)) errors++;
                }
                double now=Time.realtimeSinceStartupAsDouble;
                double cost=GunnerTicks*1e6/System.Diagnostics.Stopwatch.Frequency;
                GunnerTicks=0;
                csv.WriteLine(System.FormattableString.Invariant($"{revision},{frame},{t:F5},{watch.Length},{Hands.Roster.Count},{active},{slashes},{cost:F2},{(now-previous)*1000:F3},{errors}"));
                previous=now;
                if(t>=.48f && t<6.88f) film?.Write();
                frame++;
                if(t<7.12f) continue;
                csv.Flush();
                foreach(var p in probes)
                {
                    if(p==null) {errors++; continue;}
                    Debug.Log($"PG-Test blade launches {p.launches}, hits {p.contacts}, drift {1000*p.drift:F3}mm grip {1000*p.grip:F5}mm edge {1000*p.gap:F2}mm");
                    if(p.launches==0 || p.contacts!=1 || p.drift>.020f || p.grip>.010f || p.gap>.065f) errors++;
                }
                Debug.Log($"PG-Test crowd {frame} frames, hit {landed} miss {missed} interrupted {stopped}, errors {errors}");
                if(landed!=16 || stopped!=3 || missed!=5 || errors>0) {Verify(false,"crew playback");yield break;}
                Debug.Log($"PG-Test crew trial passed {revision}");
                Application.Quit();
                yield break;
            }
            Verify(false,"crew trial timeout");
        }
    }
}
