using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class VoyageMotion
    {
        int floorClip;
        float floorYaw,floorU;
        Vector3 beforeBed;
        internal float BedFit {get; private set;}
        bool OnDeck=>Id is 35 or 36 or 67 or 70;

        // FallenFor includes the delay between powder flash and impact.
        // The controller selects the open side of a gun, rail or mast.
        internal void Fall(in CharacterHealth state,bool front,float t,float heading)
        {
            Prepare(TaskAtSea.Stunned,Time.time,Time.deltaTime,t,0,state,default,default);
            floorClip=front ? 35 : 36;
            floorU=Mathf.Clamp01(t/1.4f);
            floorYaw=heading*Ramp(.05f,.72f,t);
            BedFit=Ramp(.86f,1.34f,t);
        }

        internal void Roll(float t,float endYaw,float rolled,bool fromFront)
        {
            if(t>=PirateModel.SlapAt)
            {
                Prepare(TaskAtSea.Stunned,Time.time,Time.deltaTime,t,0,default,default,default);
                floorClip=70;
                floorU=.2f*Mathf.InverseLerp(PirateModel.SlapAt,Treatment.Duration,t);
                floorYaw=endYaw;
                // The measured cheek and its recoil own the first beat.
                BedFit=1-.26f*Ramp(.04f,.2f,floorU);
                return;
            }
            if(!fromFront || rolled>=1) return;
            Prepare(TaskAtSea.Stunned,Time.time,Time.deltaTime,t,0,default,default,default);
            floorClip=67;
            floorU=rolled;
            floorYaw=endYaw-180*(1-Ramp(.15f,.83f,floorU));
            BedFit=1-Ramp(0,.10f,floorU)+Ramp(.82f,1,floorU);
        }

        internal void Stand(float t,float heading)
        {
            if(t<0 || t>.84f) return;
            floorClip=70;
            floorU=.2f+.8f*t/.84f;
            floorYaw=heading*(1-Ramp(.21f,.78f,t));
            BedFit=.74f*(1-Ramp(0,.23f,t));
        }

        // The authored fall lands directly on the timber. Blend once into
        // the existing measured landing for this coat, cuff and hat. Only
        // those contact frames use a driver target, never the free gait.
        internal void SaveLanding()
        {
            beforeBed=hips.localPosition;
            for(int i=0;i<joints.Length;i++)
            {
                striding[i]=joints[i].localRotation;
                joints[i].localRotation=bind[i];
            }
        }
        internal void FitLanding()
        {
            hips.localPosition=Vector3.Lerp(beforeBed,hips.localPosition,BedFit);
            for(int i=0;i<joints.Length;i++)
                joints[i].localRotation=Quaternion.Slerp(striding[i],joints[i].localRotation,BedFit);
        }

        void GatherAfterStun()
        {
            if(fresh || footSample!=serial-1 || ladder || nearSpan || airborne || support!=0) return;
            // The right boot caught the stagger behind the hips. Draw it
            // up under the body before adjusting the other foot. Preserve
            // the actual support points on this rolling deck throughout.
            right.departure=right.last;
            left.departure=left.last;
            landingAge=right.start=0;
            right.finish=.274f;
            left.start=.257f;
            left.finish=.419f;
        }

        void SettleCheer()
        {
            // The source exhales into a slightly different shoulder line.
            // Close the loop after the fist has come back down. All other
            // detail and contact corrections still run once, on the result.
            Sample(39,0);
            var centre=hips.localPosition;
            for(int i=0;i<joints.Length;i++) striding[i]=joints[i].localRotation;
            Sample(39,Progress);
            float blend=Ramp(.87f,1,Progress);
            hips.localPosition=Vector3.Lerp(hips.localPosition,centre,blend);
            for(int i=0;i<joints.Length;i++)
                joints[i].localRotation=Quaternion.Slerp(joints[i].localRotation,striding[i],blend);
        }

        int Response(out float u)
        {
            u=0;
            if(floorClip>0) { u=floorU; return floorClip; }
            if(health.Dead) return 0;
            if(action==TaskAtSea.Surrender)
            {
                u=age<=.9f ? .88f*Mathf.Clamp01(age/.9f) : .88f+.12f*Ramp(.9f,1.5f,age);
                return 38;
            }
            if(action==TaskAtSea.Cheer)
            {
                u=Mathf.Repeat(age*(.48f*tempo)+persona*.12f,1);
                return 39;
            }
            if(health.Disabled || action==TaskAtSea.Stunned)
            {
                float t=health.Disabled ? health.ReactionAge : age;
                if(health.Staggered)
                {
                    u=Mathf.Lerp(.02f,.70f,t/.28f);
                    return 34;
                }
                if(t<1.29f)
                {
                    u=Mathf.InverseLerp(0,1.29f,t);
                    return 34;
                }
                u=Mathf.InverseLerp(1.29f,CharacterHealth.StunSeconds,t);
                return 37;
            }
            float heard=noise.Duration-noise.Remaining;
            if(noise.Active && noise.Cause==CrewReaction.Sound.Wounded)
            {
                var mark=health.Bullet;
                var wound=mark.Centre+.16f*mark.Outward;
                u=Mathf.InverseLerp(GunEffects.FlashAt,noise.Duration,heard);
                return WithStep(wound.x<0 ? WoundL : 33);
            }
            if(impact.sqrMagnitude>.00001f || noise.Active && noise.Cause==CrewReaction.Sound.SplinterFlinch)
            {
                bool hit=impact.sqrMagnitude>.00001f;
                float t=hit ? health.ReactionAge : heard;
                u=hit ? Mathf.Clamp01(t/.32f) : heard/noise.Duration;
                float side=hit ? -impact.x : Vector3.Dot(noise.Direction,root.localRotation*Vector3.right);
                return WithStep(side<0 ? FlinchL : 31);
            }
            // An actual wound can break a stroke. A nearby crack of wood
            // gets a glance while the committed hand completes its work.
            if(!DeckSession.Cutting(action) && !DeckSession.Stabbing(action) &&
                noise.Active && noise.Cause is CrewReaction.Sound.Splinters or CrewReaction.Sound.Incoming)
            {
                u=heard/noise.Duration;
                return WithStep(32);
            }
            return 0;
        }

        void Reactions()
        {
            float wear=1-health.HP/(float)CharacterHealth.Maximum;
            // A low wound turns the waist. A shoulder hit carries farther
            // into the clavicle, then eases back into a guarded posture.
            if(health.Bullet.Present)
            {
                var place=health.Bullet.Stagger(1);
                float side=Mathf.Sign(place.x);
                float strength=wear+(Id is 33 or WoundL ? 1-Ramp(.22f,.85f,Progress) : 0);
                float tilt=side*(2.8f+2.4f*place.y)*strength;
                spine.rotation=Quaternion.AngleAxis(-tilt,root.forward)*
                    Quaternion.AngleAxis((1+place.y*4)*strength,root.right)*spine.rotation;
                var collar=map[side<0 ? "LeftShoulder" : "RightShoulder"];
                collar.rotation=Quaternion.AngleAxis(7*side*strength*(1-place.y),root.forward)*collar.rotation;
            }
            else if(wear>.1f)
                chest.rotation=Quaternion.AngleAxis((1.8f+.8f*Mathf.Sin(clock*3.25f))*wear,root.right)*chest.rotation;
            if(impact.sqrMagnitude>.0001f)
            {
                var impulse=Quaternion.AngleAxis(-8.5f*impact.z,root.right)*
                    Quaternion.AngleAxis(-9*impact.x,root.forward);
                chest.rotation=impulse*chest.rotation;
                head.rotation=Quaternion.Slerp(Quaternion.identity,impulse,.45f)*head.rotation;
            }
            if(noise.Active)
            {
                float t=noise.Duration-noise.Remaining;
                float look=Ramp(0,.137f,t)*Ramp(0,.29f,noise.Remaining);
                float angle=Mathf.DeltaAngle(root.localEulerAngles.y,noise.Bearing);
                float glance=Mathf.Clamp(angle,-44,44)*look;
                head.rotation=Quaternion.AngleAxis(glance*.56f,root.up)*head.rotation;
                neck.rotation=Quaternion.AngleAxis(glance*.28f,root.up)*neck.rotation;
                chest.rotation=Quaternion.AngleAxis(glance*.16f,root.up)*chest.rotation;
                if(noise.Cause is CrewReaction.Sound.Cannon or CrewReaction.Sound.SmallArm)
                    neck.rotation=Quaternion.AngleAxis(6*look,root.right)*neck.rotation;
            }
            if(contact.Pressure>0 && Id is 22 or 23 or 29)
            {
                float give=contact.Pressure;
                chest.rotation=Quaternion.AngleAxis(-5*give,root.right)*
                    Quaternion.AngleAxis(7*give,root.up)*chest.rotation;
            }
        }
    }
}
