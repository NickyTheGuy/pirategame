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
            if(view.Remaining<=0 || gunCrewStudy || GunnerBaseline)
                return view;
            ref var samples=ref (naval ? ref otherGun : ref ownGun);
            if(samples==null || samples.Length!=guns.Length) samples=new StrokeSample[guns.Length];
            ref var prior=ref samples[station];
            float raw=view.Remaining;
            if(prior.frame!=Time.frameCount || prior.shot!=view.Shot ||
                prior.turn!=view.Turn || prior.raw!=raw)
            {
                float shown=raw;
                // Reassignment, a new shot or a large packet correction wins.
                // Solo receives 50 Hz physics ticks. Remote crews only get
                // the newest state at 25 Hz. A half physics tick there held
                // the rammer still, then jumped the hands to the next packet.
                if(prior.frame==Time.frameCount-1 && prior.shot==view.Shot &&
                    prior.turn==view.Turn && raw<=prior.raw &&
                    !(solo && (InMenu || Shipyard && Shipyard.IsOpen || Surveying)))
                {
                    float next=prior.shown-Time.deltaTime;
                    const float remoteWindow=.030f; // Less than one 40 ms snapshot.
                    float window=!solo && network && !network.IsServer
                        ? remoteWindow : Mathf.Min(.0115f,Time.fixedDeltaTime*.53f);
                    if(Mathf.Abs(next-raw)<.074f)
                        shown=Mathf.Clamp(next,Mathf.Max(.00001f,raw-window),raw+window);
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
            internal readonly float lift,land,at,reach,lane;
            internal StepMark(float lift,float land,float at,float reach=0,float lane=0)
            {
                this.lift=lift; this.land=land; this.at=at;
                this.reach=reach; this.lane=lane;
            }
        }
        // The feet trade the load on the rack approach and again on the
        // longer crossing to the muzzle. Hold both points through both tamps.
        // As the rod clears, take a short inside step first so the longer
        // return strides share the remaining time back to the breech.
        static readonly StepMark[] outside={
            new(0,.125f,.204f,-.025f,.057f),new(.283f,.473f,.522f),new(.761f,.963f,1.077f,.058f),
            new(1.151f,1.324f,1.399f),new(1.522f,1.738f,2.05f),
            new(2.505f,2.702f,2.77f,.094f),new(2.93f,3.112f,3.2f),
            new(3.246f,3.503f,3.661f,-.016f,.019f),new(3.649f,3.79f,3.856f,.028f,-.026f),new(3.97f,4.195f,4.31f),
            new(6.025f,6.186f,6.283f,.039f,.069f),new(6.348f,6.504f,6.62f,-.114f,.006f),new(6.67f,6.849f,6.824f,-.011f,.099f),
            new(6.998f,7.181f,7.253f,-.189f,.025f),
            new(7.398f,7.592f,7.679f,-.156f,.045f),new(7.831f,7.999f,8)
        };
        static readonly StepMark[] inside={
            new(.13f,.277f,.361f,-.208f,-.208f),new(.492f,.72f,.817f),
            new(.979f,1.138f,1.255f,-.066f,-.031f),new(1.338f,1.506f,1.593f),
            new(1.758f,1.988f,2.05f),
            new(2.284f,2.49f,2.623f),new(2.716f,2.917f,3.2f),
            new(3.51f,3.642f,3.756f,-.016f,-.036f),new(3.797f,3.958f,4.57f,-.022f),
            new(5.847f,6.017f,6.121f,.115f,-.15f),new(6.192f,6.342f,6.391f,.112f,-.052f),
            new(6.51f,6.664f,6.729f,.013f,-.133f),new(6.855f,6.99f,7.013f,-.265f,.071f),
            new(7.193f,7.38f,7.459f,-.302f,.091f),new(7.601f,7.824f,8)
        };
        float gunBlend;

        internal readonly struct BatteryStance
        {
            readonly Transform root,hips;
            readonly Pose deck;
            readonly Vector3 post;
            readonly GunLoading cannon;
            readonly float gunBlend;

            internal BatteryStance(Transform root,Pose deck,Transform hips,Vector3 post,
                in GunLoading cannon,float blend)
            {
                this.root=root; this.deck=deck; this.hips=hips;
                this.post=post; this.cannon=cannon; gunBlend=blend;
            }

            Pose At(Foot leg,Vector3 up,StepMark mark)
            {
                float when=mark.at;
                float sign=leg.side*cannon.Side;
                var stance=cannon.Footing(post,when);
                float hold=Ramp(1.2f,1.96f,when)-Ramp(6.45f,6.82f,when);
                float heave=Ramp(6.53f,6.91f,when)-Ramp(7.71f,8,when);
                float ram=Ramp(3.72f,4.19f,when)-Ramp(5.83f,6.26f,when);
                float rack=Ramp(2.43f,2.99f,when)-Ramp(3.83f,4.12f,when)
                    +Ramp(5.845f,6.12f,when)-Ramp(6.5f,6.68f,when);
                float spread=.144f+.054f*hold+.036f*heave;
                float bias=hold*(.175f-.122f*rack-sign*.056f)+heave*(.173f-sign*.095f);
                var centre=stance.position+stance.rotation*new Vector3(
                    leg.side*spread+cannon.Side*.111f*ram,0,-.051f+bias);
                var rail=Quaternion.AngleAxis(-cannon.Traverse,Vector3.up);
                centre+=rail*(cannon.PushForward*mark.reach+cannon.PushAxis*(cannon.Side*mark.lane));
                // Open the feet for the two-handed stroke. Angle the leading
                // knee past the tackle before following the breech inboard.
                var foot=stance.rotation*Quaternion.Euler(0,leg.side*(8+11*hold+8*heave),0);
                return new Pose(deck.position+deck.rotation*centre,
                    StandOn(up,deck.rotation*foot*Vector3.forward));
            }

            internal void Aim(Foot leg,Vector3 up,float scale,ref Vector3 target,ref Quaternion turn,ref bool down)
            {
                float t=cannon.Time;
                float sign=leg.side*cannon.Side;
                var marks=sign>0 ? outside : inside;
                StepMark a=default,b=default;
                float u=0;
                down=true;
                foreach(var mark in marks)
                {
                    if(t<mark.lift) break;
                    if(t<mark.land)
                    {
                        b=mark;
                        u=Mathf.InverseLerp(mark.lift,mark.land,t);
                        down=false;
                        break;
                    }
                    a=b=mark;
                }
                var heel=At(leg,up,a);
                var toe=down ? heel : At(leg,up,b);
                float x=Ramp(0,1,u);
                float roll=4*x*(1-x);
                // Depart vertically off the toe and brake the sole before landing.
                float gap=Vector3.Distance(heel.position,toe.position);
                // Carry a long stride at a steadier speed through mid-swing.
                // Both ends still stop on the original deck contacts.
                float carry=Mathf.Lerp(.21f,.44f,Ramp(.85f,.95f,gap));
                x=Mathf.Lerp(x,u,carry*roll);
                float lift=roll*Mathf.Min(.107f,.026f+.114f*gap);
                var point=Vector3.Lerp(heel.position,toe.position,x);
                if(sign<0 && roll>0)
                {
                    // The outside boot takes the weight. Sweep the free toe
                    // behind the turning truck as it kicks back, then bring
                    // the bent knee round the same axle before the heave.
                    float aft=t<.28f ? .254f :
                        t>=6.835f && t<6.984f ? .060f : 0;
                    var bore=deck.rotation*cannon.PushForward;
                    point-=bore*(aft*roll);
                }
                var rotation=Quaternion.Slerp(heel.rotation,toe.rotation,x);
                var forward=Vector3.ProjectOnPlane(rotation*Vector3.up,up).normalized;
                rotation=Quaternion.AngleAxis(-roll*(17-26*x),Vector3.Cross(up,forward))*rotation;
                var floor=root.position;
                point+=up*(lift+.0015f-Clearance(leg,point-floor,rotation,scale,up));
                float amount=gunBlend;
                turn=Quaternion.Slerp(turn,rotation,amount);
                target=Vector3.Lerp(target,point,amount);
                if(amount<.999f) down=false;
            }

            // The two-handed stroke replaces the sampled pelvis with the working
            // pose. Refit the knees to the original deck points after that change.
            internal Vector3 StepDirection(Foot leg)
            {
                var toe=Vector3.ProjectOnPlane(leg.turn*Vector3.up,root.up).normalized;
                var pole=root.forward+.48f*toe+.56f*leg.side*root.right;
                if(cannon.Pirate && leg.side*cannon.Side<0)
                {
                    float turn=Ramp(6.702f,6.814f,cannon.Time)-Ramp(6.911f,7.015f,cannon.Time);
                    // Keep the inside knee behind the rolling truck while
                    // both legs drive the carriage back out.
                    float drive=Ramp(6.716f,6.861f,cannon.Time)-Ramp(7.68f,7.902f,cannon.Time);
                    pole-=deck.rotation*cannon.PushForward*(1.387f*turn+.31f*drive);
                }
                return pole;
            }

            internal void Balance(Foot left,Foot right,Vector3 up,float mix)
            {
                // The outside foot swings around the rear axle. Transfer the
                // pelvis towards that step before touchdown, especially with
                // the gun traversed. The two deck targets remain unchanged.
                if((cannon.Time<1.10f || cannon.Time is >5.695f and <6.56f) && mix>.01f)
                {
                    var middle=(left.aim+right.aim)*.5f;
                    // Load the planted leg first, then follow the leading
                    // boot. Keep the pelvis out of the short arc around the wheel.
                    if(cannon.Time<.23f)
                    {
                        var planted=left.side*cannon.Side<0 ? left.aim : right.aim;
                        float trail=1-Ramp(.045f,.207f,cannon.Time);
                        middle=Vector3.Lerp(middle,planted,.167f*trail);
                        middle+=deck.rotation*cannon.PushForward*(.050f*trail);
                    }
                    var balance=Vector3.ProjectOnPlane(middle-hips.position,up);
                    var amount=Ramp(0,.049f,cannon.Time)*Ramp(1.10f,.75f,cannon.Time)*Ramp(.02f,.68f,mix);
                    // Coming back along the barrel, step out of the lean
                    // before straightening the leg. Keep the pelvis between
                    // the changing footfalls as the rod clears the muzzle.
                    if(cannon.Time>5.695f)
                        amount=.43f*Ramp(5.695f,5.89f,cannon.Time)*Ramp(6.56f,6.377f,cannon.Time);
                    hips.position+=Vector3.ClampMagnitude(balance,.314f)*amount;
                }
            }

            // The source changes stance between planting the left and right
            // foot. On deck the same change also has to round the rear axle.
            // Support the pelvis through that arc while the hands are free.
            void RoundAxle()
            {
                float t=cannon.Time;
                if(t<=GunLoading.SetDown || t>=6.94f) return;
                float blend=Ramp(6.50f,6.612f,t)*Ramp(6.94f,6.842f,t)*gunBlend;
                var rack=cannon.Footing(post,6.5f);
                var push=cannon.Footing(post,6.94f);
                int side=cannon.Side;
                var a=rack.position+rack.rotation*new Vector3(side*.026f,.699f,.100f);
                var b=push.position+push.rotation*new Vector3(-side*.095f,.499f,cannon.Pirate ? .346f : .238f);
                var u=Mathf.Lerp(Ramp(6.5f,6.94f,t),Mathf.InverseLerp(6.5f,6.94f,t),.35f);
                var around=cannon.PushAxis*(side*.329f)-cannon.PushForward*.094f;
                var p=Vector3.Lerp(a,b,u)+around*(4*u*(1-u));
                p.y=Mathf.Lerp(a.y,b.y,Ramp(6.54f,6.928f,t))+.648f*cannon.HeightOffset;
                hips.position=Vector3.Lerp(hips.position,deck.position+deck.rotation*p,blend);
            }

            internal void Brace()
            {
                RoundAxle();
                if(cannon.Pirate)
                {
                    float press=Ramp(6.596f,6.861f,cannon.Time)-Ramp(7.715f,7.99f,cannon.Time);
                    hips.position+=deck.rotation*(cannon.PushAxis*(cannon.Side*.094f)-
                        cannon.PushForward*.241f-Vector3.up*.071f)*press;
                }
            }
        }

        internal bool ServingGun=>gunBlend>0 && cannon.Side!=0;
        BatteryStance GunStance=>new(root,deck,hips,model.GunStation,cannon,gunBlend);

        internal void PlantBattery()
        {
            var stance=GunStance;
            stance.Brace();
            Drift=Stretch=0;
            var inverse=Quaternion.Inverse(deck.rotation);
            void Fit(Foot leg)
            {
                Vector3 pole=stance.StepDirection(leg);
                var gap=leg.Fit(leg.aim,leg.turn,pole,true);
                leg.last=new Pose(inverse*(leg.ankle.position-deck.position),inverse*leg.ankle.rotation);
                Stretch=Mathf.Max(Stretch,gap);
                if((Plants&(leg.side>0 ? 2 : 1))!=0)
                    Drift=Mathf.Max(Drift,Vector3.Distance(leg.aim,leg.ankle.position));
            }
            Fit(left);
            Fit(right);
        }
    }
}
