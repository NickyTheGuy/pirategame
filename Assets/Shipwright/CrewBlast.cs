using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class PlayerHand
    {
        // Keep the last joints soft. Bring the fingertips together before the
        // palm reaches the ear, then return to the current sampled pose.
        internal void CupEar(float amount)
        {
            for(int i=0;i<bones.Length;i++)
            {
                var pose=Quaternion.Slerp(relaxed[i],open[i],i>=12 ? .46f : .68f);
                if(i%3==0)
                {
                    var together=Quaternion.FromToRotation(open[i]*Vector3.up,open[3]*Vector3.up);
                    pose=Quaternion.Slerp(Quaternion.identity,together,i==12 ? .16f : .45f)*pose;
                }
                bones[i].localRotation=Quaternion.Slerp(bones[i].localRotation,pose,amount);
            }
            AfterSample();
        }
    }

    internal sealed partial class JackalRig
    {
        struct ArmLift
        {
            internal Vector3 upper,lower;
            internal Quaternion hand;
        }
        struct Flinch
        {
            internal int frame,side;
            internal float elapsed;
            internal ArmLift right,left;
            internal float time,signal,dip,kick,tuck,cover,other;
            internal bool gunner,both;
            internal bool Active=>side!=0 && frame==Time.frameCount;
        }
        Flinch blast;
        internal bool AbsorbingBlast=>blast.Active;
        Quaternion faceBasis;

        // CrewWatch intentionally skips the gun owner. Use the same clock
        // as the rolling trucks at a station. For a witness use the sound
        // already sent with their pose, including its bearing and age.
        internal bool HearCannon(int recruit,TaskAtSea action,in GunLoading gunPose,
            in CrewReaction sound,float dt,bool available)
        {
            var previous=blast;
            blast=default;
            bool stationed=action==TaskAtSea.Gun && gunPose.Side!=0;
            bool own=stationed && gunPose.Time<.89f;
            bool free=action is TaskAtSea.Ready or TaskAtSea.Walk ||
                stationed && gunPose.Time>=GunCycle.Reload;
            bool heard=free && sound.Active && sound.Cause==CrewReaction.Sound.Cannon;
            if(!available || !(own || heard)) return false;
            // A close impact already owns the upper body.
            if(sound.Timber || sound.Active && sound.Cause is CrewReaction.Sound.Incoming or CrewReaction.Sound.Wounded)
                return false;

            int variant=recruit&3;
            float signal=own ? gunPose.Time : sound.Duration-sound.Remaining;
            float t=signal;
            bool live=previous.frame==Time.frameCount-1 && previous.side!=0 && dt<.09f;
            // A witness can receive the same deck tick more than once.
            // Interpolate only the visual reaction. A new report wins.
            if(!own && live && !previous.gunner && signal>=previous.signal && signal<previous.signal+.09f)
                t=Mathf.Clamp(previous.time+dt,signal,signal+.047f);
            int side=gunPose.Side;
            if(!stationed)
            {
                // Keep the same ear covered through a second shot or a turn.
                float bearing=Mathf.DeltaAngle(transform.parent.localEulerAngles.y,sound.Bearing);
                side=live && (previous.cover>.002f || signal>=previous.signal)
                    ? previous.side : bearing<0 ? -1 : 1;
            }
            float age=t-(own ? 0 : .027f+.012f*variant);
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,age));
            float kick=Ease(.019f,.131f)-Ease(.149f,.423f);
            float tuck=Ease(.037f,.202f)-Ease(.35f,.779f);
            float dip=Ease(.045f,.23f)-Ease(.275f,.724f);
            float cover=own ? Ease(.045f,.335f)-Ease(.412f,.733f) :
                Ease(.041f,.356f)-Ease(.455f,.813f);
            bool both=!stationed && (variant&1)==0;
            float other=both ? Ease(.079f,.391f)-Ease(.483f,.832f) :
                Ease(.039f,.236f)-Ease(.289f,.637f);
            bool carry=live && previous.side==side;
            if(carry)
            {
                // Keep raised arms up between reports. The head can still
                // jolt to the new shot while the hands finish their reach.
                if(age<.131f) kick=Mathf.Max(kick,previous.kick);
                if(age<.202f) tuck=Mathf.Max(tuck,previous.tuck);
                if(age<.23f) dip=Mathf.Max(dip,previous.dip);
                if(age<(own ? .335f : .356f)) cover=Mathf.Max(cover,previous.cover);
                if(age<(both ? .391f : .236f)) other=Mathf.Max(other,previous.other);
            }
            blast=new Flinch {frame=Time.frameCount,side=side,time=t,signal=signal,gunner=own,both=both,
                elapsed=carry ? dt : 0,right=carry ? previous.right : default,left=carry ? previous.left : default,
                dip=dip,kick=kick,tuck=tuck,cover=cover,other=other};
            return true;
        }

        void BraceForRecoil()
        {
            if(!blast.Active || !blast.gunner) return;
            // Drop behind the gun before the planted-leg solve.
            // The stance still owns the two deck contacts.
            hips.position-=workDeck.rotation*(loading.PushForward*(.053f*blast.kick)
                +Vector3.up*(.087f*blast.dip));
        }

        void CannonStartle()
        {
            // The fallback skeleton only drives the spine and neck directly.
            // Reset the extra chest, head and collar rotations on its next pose.
            reachingHigh=true;
            var root=transform.parent;
            float side=blast.side;
            var up=root.up;
            var forward=root.forward;
            var right=root.right;
            void Bend(Transform joint,float nod,float yaw,float tilt)
            {
                joint.rotation=Quaternion.AngleAxis(-side*yaw,up)*Quaternion.AngleAxis(nod,right)*
                    Quaternion.AngleAxis(side*tilt,forward)*joint.rotation;
            }
            // The shoulders rise a beat behind the head. Recover the gaze
            // before the near arm drops to pick up the shot.
            float jolt=blast.kick;
            float tuck=blast.tuck;
            Bend(torso[0],-9*jolt+6*blast.dip,5*tuck,3*jolt);
            Bend(torso[2],7*tuck,5*tuck,3*tuck);
            var face=torso[4].rotation*faceBasis;
            var pose=root.rotation*Quaternion.Euler(15*tuck+13*jolt,-side*(17*tuck+9*jolt),-side*3*jolt);
            var move=Quaternion.Slerp(Quaternion.identity,pose*Quaternion.Inverse(face),
                Mathf.Max(tuck,Mathf.Max(blast.cover,jolt)));
            var nod=Quaternion.Slerp(Quaternion.identity,move,.52f);
            torso[3].rotation=nod*torso[3].rotation;
            torso[4].rotation=move*Quaternion.Inverse(nod)*torso[4].rotation;
            for(int i=0;i<2;i++)
            {
                var arm=sleeves[i];
                if(arm.active || arm.joinedFrame==Time.frameCount) continue;
                bool near=arm.side==side;
                bool guard=near || blast.both;
                var amount=near ? blast.cover : blast.other;
                var shoulder=torso[5+i];
                var lift=4*jolt+(guard ? 9 : 3)*amount;
                shoulder.rotation=Quaternion.AngleAxis(arm.side*lift,forward)*shoulder.rotation;
                ref var prior=ref (i==0 ? ref blast.right : ref blast.left);
                if(amount>0) ShieldEar(arm,amount,guard,ref prior);
                float finish=blast.gunner ? .765f : .921f;
                if(blast.elapsed>0 && Quaternion.Dot(prior.hand,prior.hand)>.5f && blast.time<finish)
                {
                    float follow=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(finish-.049f,finish,blast.time));
                    var hand=arm.hand;
                    var limited=Quaternion.RotateTowards(root.rotation*prior.hand,hand.rotation,blast.elapsed*1160);
                    var turn=Quaternion.Slerp(hand.rotation,limited,follow);
                    hand.rotation=LimitBlastWrist(turn,hand.position-arm.fore.position);
                }
                prior.hand=Quaternion.Inverse(root.rotation)*arm.hand.rotation;
            }
        }

        static Quaternion LimitBlastWrist(Quaternion turn,Vector3 lower)
        {
            const float bendLimit=21;
            var align=Quaternion.FromToRotation(turn*Vector3.up,lower);
            float extra=Mathf.Max(0,Quaternion.Angle(Quaternion.identity,align)-bendLimit);
            return Quaternion.RotateTowards(Quaternion.identity,align,extra)*turn;
        }

        static Vector3 ReachBehindEar(Sleeve arm,Vector3 start,Vector3 target,Vector3 fingers,
            float a,float b,float close)
        {
            // Let the clavicle follow the elbow. Aim the palm behind the
            // ear under a brim instead of angling the fingers through it.
            var collar=arm.upper.parent;
            var outboard=start-collar.position;
            var line=target-collar.position;
            float span=Mathf.Max(line.magnitude,.001f);
            line/=span;
            float radius=outboard.magnitude;
            float reachArm=Mathf.Clamp(Vector3.Distance(target,start),.171f,.22f);
            float pivot=Mathf.Clamp((span*span+radius*radius-reachArm*reachArm)/(2*span),-radius,radius);
            float arcRadius=Mathf.Sqrt(Mathf.Max(0,radius*radius-pivot*pivot));
            var poleHint=Vector3.ProjectOnPlane(outboard,line).normalized;
            var plane=Vector3.ProjectOnPlane(fingers,line);
            float cosine=(reachArm*reachArm+b*b-a*a)/(2*reachArm*b);
            float flex=Mathf.Acos(Mathf.Clamp(cosine,-1,1));
            const float margin=15*Mathf.Deg2Rad;
            float low=reachArm*Mathf.Cos(flex+margin),high=reachArm*Mathf.Cos(flex-margin);
            float along=(span-pivot)*Vector3.Dot(line,fingers);
            float present=along-arcRadius*Vector3.Dot(poleHint,fingers);
            if((present<low || present>high) && arcRadius*plane.magnitude>.001f)
            {
                float desired=(along-Mathf.Clamp(present,low,high))/(arcRadius*plane.magnitude);
                float angle=Mathf.Acos(Mathf.Clamp(desired,-1,1))*Mathf.Rad2Deg;
                float current=Vector3.SignedAngle(plane,poleHint,line);
                poleHint=Quaternion.AngleAxis(Mathf.Sign(current)*angle,line)*plane.normalized;
            }
            var lead=Quaternion.FromToRotation(outboard,line*pivot+arcRadius*poleHint);
            collar.rotation=Quaternion.Slerp(Quaternion.identity,lead,close)*collar.rotation;
            return collar.position+lead*outboard;
        }

        void ShieldEar(Sleeve arm,float amount,bool guard,ref ArmLift prior)
        {
            var head=torso[4];
            var face=head.rotation*faceBasis;
            var root=transform.parent;
            var side=arm.side;
            var start=arm.upper.position;
            var elbow=arm.fore.position;
            var hand=arm.hand;
            var from=hand.position;
            var rest=hand.rotation;
            float a=(elbow-start).magnitude,b=(from-elbow).magnitude;
            clothes.Worn.TryGetValue("Hat",out var hat);
            clothes.Worn.TryGetValue("Hair",out var hair);
            bool brim=arm.patrol || hat is "Cocked-Felt" or "Round-Felt" or "Monmouth-Cap" or "Surgeons-Tricorn" or "Rook";
            bool knot=side<0 && !arm.patrol && hat is "Green-Headcloth" or "Yellow-Headcloth";
            var inward=face*Vector3.left*side;
            bool lowRim=hat=="Round-Felt" && side<0;
            var fingers=face*(knot ? new Vector3(-.26f,.743f,-.669f) :
                new Vector3(.136f*side,lowRim ? -.192f : brim ? -.074f : .364f,-1)).normalized;
            var aim=Quaternion.LookRotation(Vector3.ProjectOnPlane(inward,fingers),fingers)*
                Quaternion.Inverse(arm.palmFrame);
            float gap=hair=="Raven-Waves" ? .119f : hair=="Wheat-Sweep" ? .103f :
                brim && hair!="Pewter-Queue" ? .103f : .093f;
            if(clothes.Worn.ContainsKey(side>0 ? "EarRight" : "EarLeft")) gap=Mathf.Max(gap,.102f);
            var offset=knot ? new Vector3(-.116f,.079f,.029f) :
                new Vector3(gap*side,lowRim ? .076f : brim ? .082f : .079f,brim ? -.027f : -.009f);
            if(lowRim)
            {
                // Clear the low rim from outside before bringing the palm in.
                float space=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,.842f,amount));
                offset+=new Vector3(-.052f,-.053f,.083f)*space;
            }
            var ear=head.position+face*offset*root.lossyScale.y;
            var target=guard ? ear-aim*arm.pad : start+root.TransformDirection(.091f*side,-.104f,.218f);
            if(a<.001f || b<.001f) return;
            var previousUpper=(elbow-start).normalized;
            var previousFore=(from-elbow).normalized;
            if(!blast.gunner)
            {
                // Smooth the underlying arm swing when an idle witness starts
                // walking during the lift. Let go before the gait resumes.
                if(blast.elapsed>0 && prior.upper.sqrMagnitude>.5f)
                {
                    float ease=Mathf.Exp(-blast.elapsed*13)*
                        Mathf.SmoothStep(0,1,Mathf.InverseLerp(.69f,.39f,blast.time));
                    previousUpper=Vector3.Slerp(previousUpper,root.rotation*prior.upper,ease);
                    previousFore=Vector3.Slerp(previousFore,root.rotation*prior.lower,ease);
                }
                prior.upper=Quaternion.Inverse(root.rotation)*previousUpper;
                prior.lower=Quaternion.Inverse(root.rotation)*previousFore;
            }
            var lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.75f,amount));
            var close=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.86f,amount));
            if(guard)
                start=ReachBehindEar(arm,start,target,fingers,a,b,close);
            var reach=target-start;
            float d=Mathf.Clamp(reach.magnitude,.168f,a+b-.001f);
            var axis=reach.normalized;
            float x=Mathf.Clamp((a*a+d*d-b*b)/(2*d),-a,a);
            var bias=root.TransformDirection(.94f*side,-1,-.33f);
            var pole=Vector3.ProjectOnPlane(guard ? -fingers : bias,axis).normalized;
            var next=axis*x+pole*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
            var lower=(axis*d-next).normalized;
            var raise=root.TransformDirection((brim ? 1.08f : .86f)*side,brim ? -1.17f : -.91f,.93f).normalized;
            var through=root.TransformDirection(.30f*side,.65f,.94f).normalized;
            var upper=Vector3.Slerp(previousUpper,next.normalized,amount);
            if(guard)
            {
                // Fold first and lift second. Slip the open fingers under
                // the brim while they are still clear of the hair.
                float sweep=amount*(1-amount);
                // The left side of the round hat sits lower. Bring the
                // forearm level while the elbow is still clear of the brim.
                float elbowTime=amount-(lowRim ? .18f : brim ? .60f : .41f)*sweep;
                float palmTime=amount+(lowRim ? .88f : brim ? .62f : .37f)*sweep;
                upper=Vector3.Slerp(Vector3.Slerp(previousUpper,raise,elbowTime),
                    Vector3.Slerp(raise,next.normalized,elbowTime),elbowTime);
                lower=Vector3.Slerp(Vector3.Slerp(previousFore,through,palmTime),
                    Vector3.Slerp(through,lower,palmTime),palmTime);
            }
            else lower=Vector3.Slerp(previousFore,lower,amount);
            lower=Vector3.RotateTowards(upper,lower,135*Mathf.Deg2Rad,0);
            arm.upper.rotation=Quaternion.FromToRotation(arm.fore.position-arm.upper.position,upper)*arm.upper.rotation;
            arm.fore.rotation=Quaternion.FromToRotation(hand.position-arm.fore.position,lower)*arm.fore.rotation;

            // Transport the hand with the forearm before rolling the palm
            // inwards. Directly interpolating the two opposite poses can
            // choose a different half-turn during the lift and the release.
            var normal=guard ? inward : root.TransformDirection(-side,-.55f,.02f);
            var dir=lower.normalized;
            if(guard) dir=Vector3.RotateTowards(dir,fingers.normalized,19*close*Mathf.Deg2Rad,0);
            var carry=Quaternion.FromToRotation(rest*Vector3.up,dir)*rest;
            var open=Quaternion.LookRotation(Vector3.ProjectOnPlane(normal,dir),dir)*Quaternion.Inverse(arm.palmFrame);
            var posed=Quaternion.Slerp(carry,open,lift);
            var turn=Quaternion.Slerp(rest,posed,Mathf.SmoothStep(0,1,amount*2.6f));
            hand.rotation=LimitBlastWrist(turn,lower);
            arm.fingers.CupEar(Mathf.SmoothStep(0,1,amount*1.2f)*(guard ? 1 : .45f));
        }
    }
}
