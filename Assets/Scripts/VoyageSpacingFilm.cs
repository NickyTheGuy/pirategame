using System;
using System.Collections.Generic;
using System.IO;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Measurements beside the film. Never change an input, collider or pose.
        // The camera may move for the replay, so sample before that camera moves.
        sealed partial class FilmSpace : IDisposable
        {
            struct Actor
            {
                internal char Team;
                internal int Id;
                internal bool Active;
                internal TaskAtSea Action;
                internal Vector3 At,Home;
                internal float Age,Low;
                internal PirateModel Body;
                internal Sailor Player;
                internal bool Attacking=>Player!=null ? Player.Weapon.Thrust>0 : Cutting(Action) || Stabbing(Action);
                internal string Name=>Team.ToString()+Id;
            }

            struct Pair
            {
                internal int First,Second,Total,Close;
                internal float Squared;
            }

            readonly DeckSession deck;
            readonly GunView guns;
            readonly List<Actor> actors=new(90);
            readonly Pair[] nearest=new Pair[4];
            readonly StreamWriter spacing=new("PG-Test-spacing.csv");
            readonly StreamWriter sweeps=new("PG-Test-sweeps.csv");
            internal FilmSpace(DeckSession session)
            {
                deck=session;
                guns=session.GetComponent<GunView>();
                StartCrowd();
                spacing.WriteLine("frame,stage,group,pairs,below,minimum,first,moveA,ageA,ax,ay,az,second,moveB,ageB,bx,by,bz");
                sweeps.WriteLine("frame,stage,actor,action,age,weapon,mode,contact,impactGap,x,y,z,edgeX,edgeY,edgeZ,tipX,tipY,tipZ,ally,moveB,clearance,bx,by,bz,stroke,trail,relative,markX,markY,markZ,nearestLivingEnemy,markClearance,edgeClearance,enemyX,enemyY,enemyZ,pilotPosing,pilotClip,pilotFrame,recruit,rootX,rootY,rootZ,forwardX,forwardY,forwardZ,motionId,motionProgress");
            }

            internal void Sample(int frame)
            {
                actors.Clear();
                foreach(var member in deck.crew)
                {
                    var p=member.Value;
                    if(p.Health.Dead) continue;
                    var w=p.Weapon;
                    bool cut=Stack.IsCutlass(w.Kind);
                    actors.Add(new Actor{Team='P',Id=(int)member.Key,At=p.Pose.Feet,Low=p.Pose.Lowered,
                        Active=true,Player=p,Action=w.Thrust<=0 ? w.Guarding ? TaskAtSea.Block : TaskAtSea.Walk :
                            cut ? w.Backhand ? TaskAtSea.Backcut : TaskAtSea.Slash : w.Stock ? TaskAtSea.ButtStrike : TaskAtSea.Thrust,
                        Age=w.Thrust<=0 ? 0 : (cut ? CutSeconds : ThrustSeconds)-w.Thrust});
                }
                for(int i=0;i<deck.Watch.Poses.Length;i++)
                {
                    ref var p=ref deck.Watch.Poses[i];
                    if(p.Recruit==0 || p.Health.Dead) continue;
                    actors.Add(new Actor{Team='C',Id=i,Active=true,At=deck.Watch.BodyAt(i),Low=p.Lowered,
                        Body=deck.displayHands?.Body(i),Action=p.Action,Age=deck.sailing.Ship.Seconds-p.ActionStart});
                }
                if(deck.fight.Active)
                {
                    var watch=deck.Range.Watch[deck.fight.Ship];
                    for(int i=0;i<watch.Length;i++)
                    {
                        ref var g=ref watch[i];
                        if(g.Health.Dead) continue;
                        var body=deck.Range.BodyAt(g);
                        actors.Add(new Actor{Team='W',Id=i,Active=g.Combatant,Home=body,At=deck.crossing.Here(body),
                            Low=g.Crouch(deck.sailing.Ship.Seconds),Body=guns ? guns.WatchModel(deck.fight.Ship,i) : null,
                            Action=g.Action,Age=deck.sailing.Ship.Seconds-g.ActionStart});
                    }
                }
                SampleCrowd(frame);
                Array.Clear(nearest,0,nearest.Length);
                for(int i=0;i<actors.Count;i++)
                {
                    var a=actors[i];
                    for(int j=0;j<i;j++)
                    {
                        var b=actors[j];
                        bool watch=a.Team=='W' && b.Team=='W';
                        bool foes=(a.Team=='W')!=(b.Team=='W');
                        if(foes && (!deck.fight.Bridged || !a.Active || !b.Active)) continue;
                        // Compare two guards on their own deck. Compare all
                        // other pairs in the observing crew's frame.
                        var d=watch ? a.Home-b.Home : a.At-b.At;
                        if(Mathf.Abs(d.y)>=CharacterBody.Height) continue;
                        float gap=d.x*d.x+d.z*d.z;
                        int group=foes ? 3 : watch ? 2 : a.Team=='P' || b.Team=='P' ? 1 : 0;
                        ref var p=ref nearest[group];
                        float clearance=CharacterBody.Spacing-.01f;
                        if(gap<clearance*clearance) p.Close++;
                        if(++p.Total==1 || p.Squared>gap)
                        {
                            p.First=i;
                            p.Second=j;
                            p.Squared=gap;
                        }
                    }
                    if(a.Attacking || (a.Player!=null ? a.Player.Contact.Fresh : a.Body!=null && a.Body.Contact.Fresh))
                        Blade(frame,i,a);
                }
                for(int i=0;i<nearest.Length;i++)
                {
                    var p=nearest[i];
                    if(p.Total==0) continue;
                    var a=actors[p.First];
                    var b=actors[p.Second];
                    string group=i switch { 0=>"crew",1=>"player",2=>"watch",_=>"opponents" };
                    spacing.Write(FormattableString.Invariant($"{frame},{deck.fight.Stage},{group},{p.Total},{p.Close},{Mathf.Sqrt(p.Squared):F5}"));
                    spacing.Write(FormattableString.Invariant($",{a.Name},{Move(a)},{a.Age:F4},{a.At.x:F4},{a.At.y:F4},{a.At.z:F4}"));
                    spacing.WriteLine(FormattableString.Invariant($",{b.Name},{Move(b)},{b.Age:F4},{b.At.x:F4},{b.At.y:F4},{b.At.z:F4}"));
                }
            }

            static string Move(Actor a)=>a.Player!=null && !a.Attacking && a.Action!=TaskAtSea.Block ?
                a.Player.Weapon.Kind.ToString() : a.Action.ToString();

            void Blade(int frame,int index,Actor actor)
            {
                bool first=actor.Player!=null && actor.Id==(int)deck.LocalId;
                var contact=actor.Player!=null ? actor.Player.Contact : actor.Body?.Contact ?? default;
                // A parried weapon may already be in Recoil on the contact
                // frame. Measure the weapon point used by MeetBlade.
                var stroke=actor.Action==TaskAtSea.Recoil && actor.Body!=null && !contact.Defending ?
                    actor.Body.FilmLastSwing : actor.Action;
                bool stock=stroke==TaskAtSea.ButtStrike;
                bool trace=actor.Player!=null ? actor.Player.Display?.FilmTrail==true : actor.Body?.FilmTrail==true;
                float expected=actor.Player==null ? ContactTime(stroke) :
                    Stack.IsCutlass(actor.Player.Weapon.Kind) ? CutContact : ContactDelay;
                string relative=actor.Attacking ? (actor.Age-expected).ToString("F5",System.Globalization.CultureInfo.InvariantCulture) : "";
                Vector3 edge=default,tip=default;
                string tool="";
                bool seen=actor.Player!=null ?
                    actor.Player.Display!=null && actor.Player.Display.FilmEdge(stock,out edge,out tip,out tool) :
                    actor.Body!=null && actor.Body.FilmEdge(stock,Stabbing(stroke),out edge,out tip,out tool);
                int nearestAlly=-1;
                float best=float.PositiveInfinity;
                if(seen && !first)
                {
                    for(int j=0;j<actors.Count;j++)
                    {
                        if(j==index) continue;
                        var b=actors[j];
                        if((actor.Team=='W')!=(b.Team=='W') || !b.Active) continue;
                        float distance=Capsule(edge,tip,b.At,b.Low);
                        if(distance<best){best=distance;nearestAlly=j;}
                    }
                }
                string mode=!seen ? "untracked" : first ? "eye" : "world";
                string hit=!contact.Fresh ? "" : contact.Defending ? "guard" : "strike";
                string gap=contact.Fresh && seen ? Mathf.Sqrt(FromPoint(contact.Point,edge,tip)).ToString("F5",System.Globalization.CultureInfo.InvariantCulture) : "";
                var a=actor.At;
                sweeps.Write(FormattableString.Invariant($"{frame},{deck.fight.Stage},{actor.Name},{Move(actor)},{actor.Age:F4},{tool},{mode},{hit},{gap},{a.x:F4},{a.y:F4},{a.z:F4}"));
                sweeps.Write(FormattableString.Invariant($",{edge.x:F4},{edge.y:F4},{edge.z:F4},{tip.x:F4},{tip.y:F4},{tip.z:F4}"));
                if(nearestAlly<0) sweeps.Write(",,,,,,");
                else
                {
                    var ally=actors[nearestAlly];
                    sweeps.Write(FormattableString.Invariant($",{ally.Name},{Move(ally)},{Mathf.Sqrt(best)-CharacterBody.Radius:F5},{ally.At.x:F4},{ally.At.y:F4},{ally.At.z:F4}"));
                }
                sweeps.Write($",{stroke},{trace},{relative}");
                if(!contact.Fresh){sweeps.Write(",,,,,,,,,");EndSweep(actor.Body);return;}
                var mark=contact.Point;
                sweeps.Write(FormattableString.Invariant($",{mark.x:F4},{mark.y:F4},{mark.z:F4}"));
                // Compare the contact marker to the nearest surviving opponent.
                // A fatal hit can remove the intended victim on this frame.
                // Never infer target identity from this proximity measurement.
                float nearestMark=float.PositiveInfinity;
                int foe=-1;
                if(deck.fight.Bridged)
                {
                    for(int j=0;j<actors.Count;j++)
                    {
                        var b=actors[j];
                        if((actor.Team=='W')==(b.Team=='W') || !b.Active) continue;
                        float distance=Capsule(mark,mark,b.At,b.Low);
                        if(distance<nearestMark){nearestMark=distance;foe=j;}
                    }
                }
                if(foe<0){sweeps.Write(",,,,,,");EndSweep(actor.Body);return;}
                var other=actors[foe];
                float edgeDistance=Mathf.Sqrt(Capsule(edge,tip,other.At,other.Low))-CharacterBody.Radius;
                string gapToBody=seen && !first ? edgeDistance.ToString("F5",System.Globalization.CultureInfo.InvariantCulture) : "";
                sweeps.Write(FormattableString.Invariant($",{other.Name},{Mathf.Sqrt(nearestMark)-CharacterBody.Radius:F5},{gapToBody},{other.At.x:F4},{other.At.y:F4},{other.At.z:F4}"));
                EndSweep(actor.Body);
            }

            // Use the displayed root in the observer's frame, exactly as for
            // the blade endpoints. A missing component is distinct from idle.
            void EndSweep(PirateModel body)
            {
                if(body==null || !body.Root){sweeps.WriteLine(",,,,,,,,,,,,");return;}
                var pilot=body.Pilot;
                if(pilot) sweeps.Write(FormattableString.Invariant($",{pilot.Posing},{pilot.Clip},{pilot.Frame:F5}"));
                else sweeps.Write(",,,");
                var p=body.Root.position;
                var f=body.Root.forward;
                sweeps.Write(FormattableString.Invariant($",{body.Recruit},{p.x:F5},{p.y:F5},{p.z:F5},{f.x:F6},{f.y:F6},{f.z:F6}"));
#if !PG_TEST_PRE_VOYAGE
                var motion=body.Wardrobe ? body.Wardrobe.Motion : null;
                if(motion)
                {
                    sweeps.WriteLine(FormattableString.Invariant($",{motion.Id},{motion.Progress:F5}"));
                    return;
                }
#endif
                sweeps.WriteLine(",,");
            }

            static float FromPoint(Vector3 p,Vector3 start,Vector3 end)
            {
                var ray=end-start;
                float along=Vector3.Dot(p-start,ray)/Mathf.Max(.0000001f,ray.sqrMagnitude);
                return (start+Mathf.Clamp01(along)*ray-p).sqrMagnitude;
            }

            // Exact distance to a vertical line segment in the observer's frame.
            // Test the two ends and the segment's closest horizontal approach.
            // This is a diagnostic capsule. It is not the dressed surface.
            static float Capsule(Vector3 hilt,Vector3 tip,Vector3 feet,float lowered)
            {
                var low=feet+Vector3.up*CharacterBody.Radius;
                var high=feet+Vector3.up*(CharacterBody.Height-lowered-CharacterBody.Radius);
                var d=tip-hilt;
                float t=((feet.x-hilt.x)*d.x+(feet.z-hilt.z)*d.z)/Mathf.Max(.0000001f,d.x*d.x+d.z*d.z);
                var p=hilt+Mathf.Clamp01(t)*d;
                return Mathf.Min(FromPoint(p,low,high),Mathf.Min(FromPoint(low,hilt,tip),FromPoint(high,hilt,tip)));
            }

            public void Dispose()
            {
                spacing.Dispose();
                sweeps.Dispose();
                figures?.Dispose();
                drills?.Dispose();
                tide?.Dispose();
                soles?.Dispose();
                held?.Dispose();
#if !PG_TEST_PRE_VOYAGE
                EndRoutes();
#endif
            }
        }
    }

    internal sealed partial class FirearmView
    {
        internal bool FilmTrail=>sweeping;
        internal bool FilmEdge(bool stock,out Vector3 a,out Vector3 b,out string tool)
        {
            var heel=stock ? butt : edgeBase;
            var tip=stock ? butt : edgeTip;
            a=heel ? heel.position : default;
            if(Contact.Defending && Stack.IsMusket(shown) && root) a=root.position;
            b=tip ? tip.position : default;
            tool=shown.ToString();
            return Visible && heel && tip && tip.gameObject.activeInHierarchy;
        }
    }
}

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        internal TaskAtSea FilmLastSwing=>lastSwing;
        internal bool FilmTrail=>sweeping;
        internal bool FilmEdge(bool stock,bool rifle,out Vector3 a,out Vector3 b,out string tool)
        {
            // No changes to FindEdge, held-weapon selection or contact caches.
            var source=uniform ? (uniform.Held ? uniform.Held.transform : null) : rifle ? musket : blade;
            var heel=source ? source.Find(stock ? "Shoulder" : "EdgeBase") : null;
            var tip=source ? source.Find(stock ? "Shoulder" : "EdgeTip") : null;
            a=heel ? heel.position : default;
            if(Contact.Defending && source && source.Find("Shoulder")) a=source.position;
            b=tip ? tip.position : default;
            tool=source ? source.name.Replace(',',' ') : "";
            return heel && tip && tip.gameObject.activeInHierarchy;
        }
    }
}
