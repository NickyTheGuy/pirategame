using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // The rammer, carriage, hands and planted boots must sample the
        // same point between two ship ticks. Never write this display
        // time to the battery, shot, sound or authority's collision pose.
        struct StrokeSample
        {
            internal int frame;
            internal uint shot,turn;
            internal float raw,shown;
        }
        StrokeSample[] ownGun,otherGun;

        internal GunBattery.State DisplayGun(int station,bool naval)
        {
            var guns=naval ? Enemy.Guns : Battery.Guns;
            var view=guns[station];
            if(view.Remaining<=0 || gunCrewStudy || GunnerBaseline || !Shipwright.VoyageMotion.Available)
                return view;
            ref var samples=ref (naval ? ref otherGun : ref ownGun);
            if(samples==null || samples.Length!=guns.Length) samples=new StrokeSample[guns.Length];
            ref var prior=ref samples[station];
            float raw=view.Remaining;
            if(prior.frame!=Time.frameCount || prior.shot!=view.Shot ||
                prior.turn!=view.Turn || prior.raw!=raw)
            {
                float shown=raw;
                // A delayed packet, reassignment or new shot wins immediately.
                // In continuous motion keep within one half-tick, including
                // when the faster powder room is fitted.
                if(prior.frame==Time.frameCount-1 && prior.shot==view.Shot &&
                    prior.turn==view.Turn && raw<=prior.raw &&
                    !(solo && (InMenu || Shipyard && Shipyard.IsOpen || Surveying)))
                {
                    float next=prior.shown-Time.deltaTime;
                    float half=Mathf.Min(.0115f,Time.fixedDeltaTime*.53f);
                    if(Mathf.Abs(next-raw)<.074f)
                        shown=Mathf.Clamp(next,Mathf.Max(.00001f,raw-half),raw+half);
                }
                prior=new StrokeSample { frame=Time.frameCount,shot=view.Shot,turn=view.Turn,raw=raw,shown=shown };
            }
            view.Remaining=prior.shown;
            return view;
        }
    }
}

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        internal Vector3 GunStation=>post;
    }

    internal sealed partial class VoyageMotion
    {
        // Touchdown and lift-off times are in the same coordinates as
        // GunLoading. At full grip the post changes with the moving gun.
        // Give each boot a fixed deck point while the carriage passes it.
        readonly struct StepMark
        {
            internal readonly float lift,land,at;
            internal StepMark(float lift,float land,float at)
            {
                this.lift=lift; this.land=land; this.at=at;
            }
        }
        static readonly StepMark[] outside={
            new(0,.155f,.204f),new(.257f,.452f,.505f),new(.777f,.998f,1.114f),
            new(1.157f,1.337f,1.41f),
            new(1.519f,1.695f,3.79f),
            new(5.774f,5.972f,6.071f),new(6.128f,6.321f,6.398f),
            new(6.488f,6.67f,6.858f),
            new(7.021f,7.224f,7.351f),
            new(7.435f,7.612f,7.773f),new(7.847f,8,8)
        };
        static readonly StepMark[] inside={
            new(.13f,.256f,.39f),new(.451f,.736f,.812f),
            new(1.007f,1.169f,1.273f),new(1.35f,1.508f,1.573f),
            new(1.696f,1.931f,3.79f),
            new(5.957f,6.125f,6.219f),new(6.292f,6.489f,6.565f),
            new(6.696f,6.932f,7.136f),
            new(7.235f,7.427f,7.521f),
            // Keep the inside toe up through the last push. Its resting
            // place is behind the hip until the hands unload the cheeks.
            new(7.641f,7.85f,8)
        };

        void BatteryFoot(Foot leg,Vector3 up,float scale,ref Vector3 target,ref Quaternion turn,ref bool down)
        {
            float t=cannon.Time;
            float sign=leg.side*cannon.Side;
            var marks=sign>0 ? outside : inside;
            float a=0,b=0,u=0;
            down=true;
            foreach(var mark in marks)
            {
                if(t<mark.lift) break;
                if(t<mark.land)
                {
                    b=mark.at;
                    u=Mathf.InverseLerp(mark.lift,mark.land,t);
                    down=false;
                    break;
                }
                a=b=mark.at;
            }
            var post=model.GunStation;
            Pose At(float when)
            {
                var stance=cannon.Footing(post,when);
                float hold=Ramp(1.12f,1.85f,when)-Ramp(5.81f,6.22f,when);
                float heave=Ramp(6.37f,6.85f,when)-Ramp(7.6f,8,when);
                float passing=Ramp(5.775f,6.059f,when)-Ramp(6.58f,6.89f,when);
                float spread=.144f+.05f*hold+.046f*heave-(sign<0 ? .048f : 0)*passing;
                var centre=stance.position+stance.rotation*new Vector3(leg.side*spread,0,
                    -.051f-sign*(.049f*hold+.14f*heave));
                // Free the shaft before following it aft. The shoulder and
                // hips still lean over the lip as the first boot lands.
                // Stagger the soles across the aisle through the crossover.
                float aft=Ramp(5.806f,6.051f,when)-Ramp(6.219f,6.398f,when);
                centre+=cannon.PushForward*(aft*(sign>0 ? .236f : .165f));
                centre-=cannon.PushAxis*(cannon.Side*aft*(sign>0 ? .045f : .15f));
                // Heel down, toes splayed slightly to resist the heave.
                var foot=stance.rotation*Quaternion.Euler(0,leg.side*(8+7*heave)+cannon.Side*22*aft,0);
                return new Pose(deck.position+deck.rotation*centre,
                    StandOn(up,deck.rotation*foot*Vector3.forward));
            }
            var heel=At(a);
            var toe=down ? heel : At(b);
            float x=Ramp(0,1,u);
            float roll=4*x*(1-x);
            float gap=Vector3.Distance(heel.position,toe.position);
            float lift=roll*Mathf.Min(.107f,.026f+.114f*gap);
            var point=Vector3.Lerp(heel.position,toe.position,x);
            if(sign<0 && roll>0)
            {
                // The outside boot takes the weight. Sweep the free toe
                // behind the turning truck as it kicks back, then bring
                // the bent knee round the same axle before the heave.
                float aft=t<.256f ? .111f :
                    t>=6.696f && t<6.932f ? .086f : 0;
                var bore=deck.rotation*cannon.PushForward;
                point-=bore*(aft*roll);
                if(t>6.69f && t<6.94f)
                {
                    // Even when the sole clears, the knee can still catch
                    // the wood. Change the bend plane around the same ankle
                    // target before the leg solve. Keep both bone lengths.
                    var axis=(point-leg.thigh.position).normalized;
                    var radial=leg.knee.position-leg.thigh.position;
                    var tangent=Vector3.Cross(axis,radial);
                    float away=Mathf.Clamp(-Vector3.Dot(tangent,bore)*8,-1,1);
                    leg.thigh.rotation=Quaternion.AngleAxis(13*away*roll,axis)*leg.thigh.rotation;
                }
            }
            var rotation=Quaternion.Slerp(heel.rotation,toe.rotation,x);
            var forward=Vector3.ProjectOnPlane(rotation*Vector3.up,up).normalized;
            rotation=Quaternion.AngleAxis(-roll*(17-26*x),Vector3.Cross(up,forward))*rotation;
            var floor=root.position;
            point+=up*(lift+.0015f-Clearance(leg,point-floor,rotation,scale,up));
            float amount=Ramp(0,.88f,mix);
            turn=Quaternion.Slerp(turn,rotation,amount);
            target=Vector3.Lerp(target,point,amount);
            if(amount<.999f) down=false;
        }
    }
}
