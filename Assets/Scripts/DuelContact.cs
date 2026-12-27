using UnityEngine;
using PirateGame.Gunnery;

namespace PirateGame
{
    internal sealed partial class Duel
    {
        // The renderer mounts both meshes at this exact grip. Positions are deck-local.
        internal struct Blade
        {
            internal Vector3 Grip;
            internal Quaternion Turn;
            internal Blade(Vector3 grip,Quaternion turn) { Grip=grip; Turn=turn; }
            internal Vector3 Point(Vector3 offset) => Grip+Turn*offset;
            internal static Blade Blend(Blade a,Blade b,float t) =>
                new(Vector3.Lerp(a.Grip,b.Grip,t),Quaternion.Slerp(a.Turn,b.Turn,t));
        }

        internal static Blade Pose(in Fighter f,bool hitstop=true)
        {
            bool regular=f.British;
            var facing=f.Facing;
            var origin=f.Torso;
            var rest=regular ? new Blade(new(.17f,1.12f,.20f),Quaternion.Euler(-18,-19,0)) :
                new Blade(new(.28f,1.45f,.42f),Quaternion.Euler(-50,-6,-35));
            Blade World(Blade b) => new(origin+facing*b.Grip,facing*b.Turn);
            if(f.Phase==Action.Recover)
            {
                float pause=hitstop ? f.Pause : 0;
                float t=Mathf.SmoothStep(0,1,(f.Age-pause)/Mathf.Max(.1f,f.Duration-pause));
                var start=f.Stop;
                if(f.Rebound>0)
                    start.Turn=Quaternion.Euler(0,Mathf.SmoothStep(0,36,(f.Age-pause)/.11f),0)*start.Turn;
                // Stop is relative to the fighter, so walking during recovery carries the weapon.
                return World(Blade.Blend(start,rest,t));
            }
            if(f.Phase is Action.Flinch or Action.Broken)
            {
                float bend=f.Phase==Action.Broken ? 1 : .45f;
                rest.Turn=Quaternion.Euler(36*bend,48*bend,13)*rest.Turn;
                rest.Grip.y-=.26f*bend;
            }
            if(f.Phase==Action.Guard)
            {
                if(regular) return World(new Blade(new(.34f,f.GuardHeight,.26f),Quaternion.Euler(-6,-85,0)));
                // Meet the incoming shaft across the body, leaving the sides exposed.
                var guard=new Blade(new(.29f,f.GuardHeight-.065f,.49f),Quaternion.Euler(-11,-83,-60));
                if(f.Rebound>0)
                    guard.Turn=Quaternion.Slerp(guard.Turn,Quaternion.Euler(-22,-48,-42),
                        Mathf.SmoothStep(0,1,(.145f-f.Rebound)/.075f));
                return World(guard);
            }
            if(f.Phase!=Action.Strike && f.Phase!=Action.Prepare) return World(rest);
            float u=Mathf.InverseLerp(f.Active,f.End,f.Age);
            bool prep=f.Phase==Action.Prepare;
            if(prep) u=0;
            var turn=prep ? facing : Quaternion.Euler(0,f.Line,0);
            Blade motion;
            if(regular)
            {
                bool stock=f.Technique==Move.Stock;
                float wind=Mathf.SmoothStep(0,1,f.Age/f.Active);
                float y=(f.Technique==Move.Low ? .96f : 1.33f)-f.Aim;
                float reach=f.ShortGrip ? Mathf.Lerp(-.61f,.09f,u) : Mathf.Lerp(-.065f,.48f,u);
                var jab=new Blade(new(.12f,y,reach),Quaternion.Euler(0,-6,0));
                var butt=new Blade(new(.13f,1.27f-f.Aim,.23f+.40f*u),Quaternion.Euler(9,-95-42*u,0));
                motion=Blade.Blend(rest,stock ? butt : jab,wind);
            }
            else
            {
                float side=f.Technique==Move.Return ? -1 : 1;
                float arc=side*(1-2*u);
                float drive=4*u*(1-u);
                float high=prep ? Mathf.InverseLerp(Charge,Full,f.Age) : f.Heavy ? 1 : 0;
                float pitch=Mathf.Clamp((prep ? f.Pitch : f.Aim)-11,-45,45);
                var slash=new Blade(new(.075f+.28f*arc,1.37f+(.095f+.10f*high)*(1-2*u),.38f+.21f*drive),
                    Quaternion.Euler(-1+22*(2*u-1),-6+62*arc,side>0 ? -74 : 105));
                if(f.Technique==Move.Stab)
                    slash=new Blade(new(.11f,1.32f,.24f+.48f*u),Quaternion.Euler(-1,-9,-47));
                if(f.Technique==Move.Chop)
                    slash=new Blade(new(.08f,1.78f-.65f*u,.33f+.245f*drive),Quaternion.Euler(-66+125*u,-6,-10));
                var aim=Quaternion.Euler(pitch,0,0);
                var shoulder=new Vector3(0,1.39f,0);
                slash.Grip=shoulder+aim*(slash.Grip-shoulder);
                slash.Turn=aim*slash.Turn;
                float draw=prep ? .7f*Mathf.SmoothStep(0,1,f.Age/.13f) :
                    Mathf.SmoothStep(.45f,1,f.Age/f.Active);
                motion=Blade.Blend(rest,slash,draw);
            }
            return new Blade(origin+turn*motion.Grip,turn*motion.Turn);
        }

        internal static void Recoil(ref Fighter f,Blade stopped,float seconds,float pause=0)
        {
            var local=Quaternion.Inverse(f.Facing);
            f.Stop=new Blade(local*(stopped.Grip-f.Torso),local*stopped.Turn);
            f.Begin(Action.Recover,seconds);
            f.Pause=pause;
        }

        readonly struct Edge
        {
            internal readonly Vector3 A,B;
            internal Edge(Blade blade,bool regular,bool stock,bool guard=false,bool brace=false)
            {
                if(stock)
                {
                    A=blade.Point(new Vector3(0,0,-.19f));
                    B=blade.Point(new Vector3(0,0,-.36f));
                }
                else
                {
                    A=blade.Point(regular ? new Vector3(.04f,.02f,brace ? -.19f : guard ? .37f : 1.13f) : new Vector3(0,0,.08f));
                    B=blade.Point(GunEffects.Tip(regular ? Item.Musket : Item.Cutlass));
                }
            }
        }

        // Closest point on AB to a finite capsule axis CD, including either end cap.
        static float Nearest(Edge e,Vector3 c,Vector3 d,out float distance)
        {
            var u=e.B-e.A;
            var v=d-c;
            var w=e.A-c;
            float a=Vector3.Dot(u,u), b=Vector3.Dot(u,v), h=Vector3.Dot(v,v);
            float j=Vector3.Dot(u,w), k=Vector3.Dot(v,w), det=a*h-b*b;
            float t=det>1e-8f ? Mathf.Clamp01((b*k-h*j)/det) : 0;
            float s=h>1e-8f ? Mathf.Clamp01((b*t+k)/h) : 0;
            t=Mathf.Clamp01((b*s-j)/Mathf.Max(a,.000001f));
            distance=(w+u*t-v*s).sqrMagnitude;
            return t;
        }

        struct Hit
        {
            internal Result Kind;
            internal Region Region;
            internal Vector3 Point;
            internal float Along;
            internal void Test(Edge e,Vector3 c,Vector3 d,float radius,Result kind,Region region=Region.None)
            {
                float t=Nearest(e,c,d,out float dist);
                if(dist>radius*radius) return;
                if(Kind!=Result.None && (kind>Kind || kind==Kind && t>=Along)) return;
                Kind=kind;
                Region=region;
                Along=t;
                Point=Vector3.Lerp(e.A,e.B,t);
            }
        }

        Hit Probe(in Fighter f,in Fighter target,Blade blade,Blade other,Vector3 torso,bool intersect,float margin)
        {
            bool stock=f.Technique==Move.Stock;
            var edge=new Edge(blade,f.British,stock);
            Hit hit=default;
            float r=(stock ? .085f : .033f)+margin;
            hit.Test(edge,Vector3.zero,Vector3.up*3,.235f+r,Result.Wood);
            for(int i=0;i<4;i+=2)
            {
                var pivot=GunBattery.Pivot(i);
                var axis=Vector3.right*GunBattery.Side(i);
                if((EmptyGuns&(1<<i))==0)
                {
                    hit.Test(edge,pivot-axis*.54f,pivot+axis*1.2f,.19f+r,Result.Wood);
                    var box=pivot-Vector3.up*.43f;
                    hit.Test(edge,box-axis*.41f,box+axis*.41f,.40f+r,Result.Wood);
                }
                float z=Mathf.Clamp(edge.B.z,-7.5f,1);
                var rail=axis*(DeckLayout.WidthAt(z)-.08f)+Vector3.up*.87f;
                hit.Test(edge,rail+Vector3.forward*(z-1),rail+Vector3.forward*(z+1),.09f+r,Result.Wood);
            }
            var diff=f.Feet-target.Feet;
            bool front=Vector3.Dot(target.Facing*Vector3.forward,diff.normalized)>.42f;
            bool guard=target.Phase==Action.Guard && front;
            if(guard || intersect)
            {
                var enemy=new Edge(other,target.British,!guard && target.Technique==Move.Stock,true,guard);
                // Include the shaft when testing interception, only the point can wound.
                var steel=new Edge(blade,f.British,stock,true);
                hit.Test(steel,enemy.A,enemy.B,r+.048f,guard ? Result.Block : Result.Clash);
            }
            var up=Vector3.up;
            var arm=target.Facing*new Vector3(.23f,1.33f,.02f)+torso;
            hit.Test(edge,torso+up*1.61f,torso+up*1.69f,.134f+r,Result.Wound,Region.Head);
            hit.Test(edge,torso+up*.92f,torso+up*1.36f,.214f+r,Result.Wound,Region.Chest);
            hit.Test(edge,arm,Vector3.Lerp(arm,other.Grip,.77f),.074f+r,Result.Wound,Region.Arm);
            hit.Test(edge,target.Feet+up*.16f,torso+up*.81f,.16f+r,Result.Wound,Region.Leg);
            return hit;
        }

        // Clip both active intervals inside this tick. Test both fighters at each
        // shared substep before mutating either one. A blocked strike is consumed.
        void Resolve(Fighter oldA,Fighter oldB,float dt)
        {
            ref var a=ref State.Player;
            ref var b=ref State.Regular;
            bool liveA=a.Phase==Action.Strike && a.Age>=a.Active;
            bool liveB=b.Phase==Action.Strike && b.Age>=b.Active;
            if(!liveA && !liveB) return;
            var first=Pose(oldA);
            var second=Pose(oldB);
            var last=Pose(a);
            var end=Pose(b);
            float Travel(Blade x,Blade y,float length) => Vector3.Distance(x.Grip,y.Grip)+
                length*Mathf.Deg2Rad*Quaternion.Angle(x.Turn,y.Turn);
            float travel=Travel(first,last,.70f)+Travel(second,end,1.61f)+
                Vector3.Distance(oldA.Torso,a.Torso)+Vector3.Distance(oldB.Torso,b.Torso);
            int count=Mathf.Clamp(Mathf.CeilToInt(travel/.022f),1,256);
            float pad=Mathf.Max(0,travel/count-.022f);
            if(pad>0) Debug.LogWarning("Duel sweep reached subdivision limit");
            for(int i=0;i<=count;i++)
            {
                float t=(float)i/count;
                bool cut=liveA && a.Phase==Action.Strike && a.Age-dt*(1-t)>=a.Active-.00001f;
                bool stab=liveB && b.Phase==Action.Strike && b.Age-dt*(1-t)>=b.Active-.00001f;
                if(!cut && !stab) continue;
                var x=Blade.Blend(first,last,t);
                var y=Blade.Blend(second,end,t);
                var one=cut ? Probe(a,b,x,y,Vector3.Lerp(oldB.Torso,b.Torso,t),stab,pad) : default;
                var two=stab ? Probe(b,a,y,x,Vector3.Lerp(oldA.Torso,a.Torso,t),cut,pad) : default;
                if(one.Kind==Result.Clash || two.Kind==Result.Clash)
                {
                    if(one.Kind==Result.Wood || two.Kind==Result.Wood)
                    {
                        if(one.Kind==Result.Clash) one=default;
                        if(two.Kind==Result.Clash) two=default;
                    }
                    else
                    {
                        Emit(false,Result.Clash,one.Kind==Result.Clash ? one.Point : two.Point);
                        Recoil(ref b,y,.52f,.055f);
                        if(!a.Heavy) Recoil(ref a,x,.31f,.055f);
                        continue;
                    }
                }
                bool trade=one.Kind==Result.Wound && two.Kind==Result.Wound;
                if(one.Kind!=Result.None) Apply(ref a,ref b,one,x,trade);
                if(two.Kind!=Result.None) Apply(ref b,ref a,two,y,trade);
                if(a.Phase!=Action.Strike && b.Phase!=Action.Strike) break;
            }
            Miss(ref a,last);
            Miss(ref b,end);
        }

        void Miss(ref Fighter f,Blade end)
        {
            if(f.Phase!=Action.Strike || f.Age<f.End) return;
            Emit(f.British,Result.Miss,end.Grip);
            Recoil(ref f,end,f.British ? .60f : f.Heavy ? .63f : .34f);
        }

        void Apply(ref Fighter from,ref Fighter to,Hit hit,Blade blade,bool trade)
        {
            var travel=(to.Feet-from.Feet).normalized;
            var result=hit.Kind;
            int damage=0;
            if(result==Result.Wood) Recoil(ref from,blade,.46f,.055f);
            else if(result==Result.Block)
            {
                bool perfect=!to.Used && to.GuardWindow>0 && to.Age<=to.GuardWindow;
                bool weak=to.Energy<7;
                if(!to.EmergencyGuard) to.Spend(perfect ? 3 : 7);
                to.Used=true;
                if(perfect)
                {
                    to.Counter=CounterTime;
                    to.Failures=0;
                    result=Result.Parried;
                    to.Rebound=.20f;
                    from.Rebound=.55f;
                    Recoil(ref from,blade,.72f,.055f);
                    Pressure(ref from,42);
                }
                else
                {
                    damage=weak ? 13 : from.Heavy ? 8 : 3;
                    if(!from.British) from.Rebound=.24f;
                    Recoil(ref from,blade,from.British ? .36f : .72f,.055f);
                    // A successful brace can lead into a reply before the next buffered cut.
                    if(to.British) to.Duration=Mathf.Min(to.Duration,to.Age+.16f);
                    Pressure(ref to,weak ? 62 : from.Heavy ? 54 : 37);
                }
            }
            else
            {
                bool stock=from.Technique==Move.Stock;
                bool exposed=to.Phase==Action.Broken;
                damage=from.British ? 25 : from.Charged ? 43 : from.Heavy ? 32 : from.Quick ? 26 : 20;
                if(hit.Region==Region.Head) damage+=10;
                if(hit.Region==Region.Leg || hit.Region==Region.Arm) damage=Mathf.RoundToInt(damage*.7f);
                if(exposed) damage+=9;
                if(stock)
                {
                    damage=Mathf.Min(15,to.Health.HP-1);
                    result=Result.Butt;
                }
                else
                {
                    var local=Quaternion.Inverse(to.Facing);
                    to.Wounds.Add(new PatrolRange.BladeMark {
                        Line=new BulletMark(local*(hit.Point-to.Torso),local*travel),
                        Stroke=from.British || from.Technique==Move.Stab ? PatrolRange.Stroke.Jab :
                            from.Technique==Move.Return ? PatrolRange.Stroke.Return : PatrolRange.Stroke.Cut });
                }
                if(Knockback) to.Push=travel*(stock ? 4.3f : 1.9f);
                if(to.British && to.BraceCooldown==0 && to.Energy>=7 && !exposed)
                {
                    to.Retreat=true;
                    to.GuardHeight=hit.Region==Region.Head ? 1.57f : 1.28f-from.Lowered;
                    to.BraceCooldown=2.3f;
                }
                if(exposed) to.Posture=55;
                bool interrupt=stock || from.Heavy || hit.Region==Region.Arm || exposed ||
                    (to.Grace<=0 && (to.Phase==Action.Prepare || to.Phase==Action.Strike && !to.Live));
                if(!trade && interrupt) to.Interrupt(stock ? .43f : .22f);
                Recoil(ref from,blade,from.British ? .50f : from.Quick ? .42f : from.Heavy ? .62f : .56f,.075f);
            }
            if(damage>0) to.Health.MeleeHit(damage,travel);
            if(to.Phase==Action.Flinch || to.Phase==Action.Broken || to.Health.Dead)
                if(!to.British) queued=default;
            Emit(from.British,result,hit.Point,hit.Region,damage);
        }

        static void Pressure(ref Fighter f,float loss)
        {
            f.Pressure=0;
            f.Posture=Mathf.Max(0,f.Posture-loss);
            if(f.Posture==0) f.Interrupt(BreakTime,true);
        }

        void Emit(bool british,Result kind,Vector3 point,Region part=Region.None,int damage=0)
        {
            Report?.Invoke(new Contact { Round=State.Round, Serial=++serial, Tick=State.Tick,
                British=british, Outcome=kind, Point=point, Part=part, Damage=damage });
        }
    }
}
