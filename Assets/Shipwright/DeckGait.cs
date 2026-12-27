using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // The clothed 02U legs have longer shins than the pose driver. Work in the
    // actual model's metres, after retargeting and before the bend helpers.
    internal sealed class DeckGait
    {
        readonly struct Bone
        {
            internal readonly Transform joint;
            readonly Quaternion bind;
            internal Bone(Transform root,Transform joint)
            {
                this.joint=joint;
                bind=Quaternion.Inverse(root.rotation)*joint.rotation;
            }
            internal void Set(Quaternion frame) => joint.rotation=frame*bind;
        }

        sealed class Side
        {
            internal readonly int sign;
            internal readonly Bone thigh,shin,boot,arm,elbow,wrist;
            internal readonly Vector3 upper,lower;
            readonly List<(Transform bone,Quaternion rest,Quaternion flex)> fingers=new();

            internal Side(int sign,Transform root,Dictionary<string,Transform> bones)
            {
                this.sign=sign;
                string side=sign>0 ? "Right" : "Left";
                Bone Part(string name) => new(root,bones[side+name]);
                thigh=Part("UpperLeg"); shin=Part("LowerLeg"); boot=Part("Foot");
                arm=Part("UpperArm"); elbow=Part("LowerArm"); wrist=Part("Hand");
                Vector3 Local(Bone b) => root.InverseTransformPoint(b.joint.position);
                upper=Local(shin)-Local(thigh);
                lower=Local(boot)-Local(shin);
                // Soften the open bind pose. The outside fingers close a little more.
                int i=0;
                foreach(string digit in new[]{"Index","Middle","Ring","Little"})
                {
                    foreach(string link in new[]{"Proximal","Intermediate","Distal"})
                    {
                        var finger=bones[side+digit+link];
                        float angle=(link=="Intermediate" ? 55 : 30)+i*4;
                        var axis=finger.parent.InverseTransformDirection(-sign*root.forward);
                        fingers.Add((finger,finger.localRotation,Quaternion.AngleAxis(angle,axis)*finger.localRotation));
                    }
                    ++i;
                }
            }

            internal void Curl(float amount)
            {
                foreach(var f in fingers) f.bone.localRotation=Quaternion.Slerp(f.rest,f.flex,amount);
            }
        }

        readonly Transform root,driverLeft,driverRight;
        readonly Side right,left;
        readonly Bone pelvis,spine,neck;
        readonly Vector3 rest;
        Quaternion armsL,armsR;
        Vector3 travel=Vector3.forward;
        float phase,stride,run,move,low,contact;
        bool sampled,curled,wide;

        internal DeckGait(Transform root,Dictionary<string,Transform> bones,Dictionary<string,Transform> driver)
        {
            this.root=root;
            pelvis=new Bone(root,bones["Hips"]);
            spine=new Bone(root,bones["Spine"]);
            neck=new Bone(root,bones["Neck"]);
            rest=root.InverseTransformPoint(pelvis.joint.position);
            right=new Side(1,root,bones);
            left=new Side(-1,root,bones);
            driverLeft=driver["ArmL"];
            driverRight=driver["ArmR"];
        }

        static float Ramp(float a,float b,float x) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));

        internal void Sample(Vector3 delta,float dt,float speed,float walk,float lowered,ushort strap)
        {
            delta.y=0;
            float distance=delta.magnitude;
            if(distance>.0001f)
                travel=Vector3.Lerp(travel,delta/distance,1-Mathf.Exp(-24*dt));
            move=walk;
            low=Ramp(0,DeckLayout.CrouchDrop,lowered);
            wide=(strap&7)==4;
            run=Ramp(1.85f,4.6f,speed)*(1-low);
            // Distance per complete left/right cycle, independent of frame rate.
            float length=Mathf.Clamp(.89f+.44f*speed,1.14f,3.68f);
            stride=Mathf.Lerp(length,1.25f,low)/root.localScale.x;
            contact=Mathf.Min(.565f,Mathf.Lerp(.94f,.855f,run)/stride);
            phase=Mathf.Repeat(phase+distance/(stride*root.localScale.x),1);
            armsL=driverLeft.localRotation;
            armsR=driverRight.localRotation;
            sampled=true;
        }

        internal void Apply(bool free)
        {
            // Later cargo, weapon, revive and work poses own their own grips.
            bool active=sampled && free && driverLeft.localRotation==armsL && driverRight.localRotation==armsR;
            sampled=false;
            if(!active)
            {
                if(curled) { left.Curl(0); right.Curl(0); curled=false; }
                return;
            }
            curled=true;
            const float tau=2*Mathf.PI;
            float beat=phase*tau;
            float weight=Mathf.Cos(beat-tau*contact*.5f)*move;
            float forward=Mathf.Cos(beat+.15f)*move*travel.z;
            float impact=(.5f+.5f*Mathf.Cos(2*beat-tau*Mathf.Lerp(.095f,contact,run)))*move;
            float load=Mathf.Lerp(.048f,.093f,run)*impact;
            // At full crouch the forward fold accounts for part of the eye drop.
            float drop=Mathf.Lerp(.027f+load,DeckLayout.CrouchDrop/root.localScale.x-.086f+.024f*impact,low);
            float shift=weight*Mathf.Lerp(.044f,.019f,run)*(1+.48f*low);
            float back=.016f+.164f*low+.027f*run*move;
            var frame=root.rotation;
            pelvis.joint.position=root.TransformPoint(rest+new Vector3(shift,-drop,-back));
            pelvis.Set(frame*Quaternion.Euler(3*low,-(7-4*low)*forward,-3*weight));
            Leg(right,phase);
            Leg(left,Mathf.Repeat(phase+.5f,1));

            // Hips lead, the ribs turn against them. Keep the gaze steadier than
            // the shoulders. Hands trail the elbows across the change of direction.
            float lift=Mathf.Sin(Time.time*2.1f)*(1-move);
            float lean=3+move*(3+10*run)*travel.z+low*29+impact*(1.7f+2*run)+lift;
            float twist=(7+6*run-3*low)*Mathf.Cos(beat-.12f)*move*travel.z;
            spine.Set(frame*Quaternion.Euler(lean,twist,-1.7f*weight));
            neck.Set(frame*Quaternion.Euler(2+low*4+move*run*3+impact,twist*.18f,-weight*.6f));
            float swing=Mathf.Cos(beat-.27f)*move*travel.z;
            Arm(right,swing,lean,twist);
            Arm(left,-swing,lean,twist);
        }

        void Arm(Side side,float swing,float lean,float twist)
        {
            int s=side.sign;
            float pump=run*move;
            float shoulder=7+lean*.48f+(21+16*pump-12*low)*swing-18*low;
            float bend=19+9*move+42*pump+50*low-(7+8*pump)*swing;
            float follow=5*move*s*Mathf.Sin(phase*2*Mathf.PI-.4f);
            var yaw=root.rotation*Quaternion.Euler(0,twist*.65f,0);
            var down=Quaternion.AngleAxis(-s*90,Vector3.forward);
            side.arm.Set(yaw*Quaternion.Euler(shoulder,0,s*(15+5*pump+12*low))*down);
            var fore=yaw*Quaternion.Euler(shoulder-bend,-s*(4+7*pump+4*low),s*(4-6*pump));
            side.elbow.Set(fore*down);
            side.wrist.Set(fore*Quaternion.Euler(-3+follow,s*4,0)*down);
            side.Curl(.44f+.4f*pump+.05f*swing);
        }

        void Leg(Side side,float p)
        {
            int s=side.sign;
            float u=Mathf.InverseLerp(contact,1,p);
            float arc=16*u*u*(1-u)*(1-u);
            float reach=stride*contact;
            // During support the sole travels backwards exactly one metre per
            // metre of travel. Roll about the heel on arrival and the toe on exit.
            float start=reach*Mathf.Lerp(.41f,.32f,run);
            // Recover behind the hip before bringing the knee through. A single
            // symmetric swing makes the shin lock straight just after push-off.
            float swing=u-.064f*arc*run*Ramp(.28f,.58f,u);
            float along=start-stride*p+stride*swing*swing*(3-2*swing);
            along+=.10f*run*Ramp(0,.15f,u)*(1-Ramp(.15f,.4f,u));
            float pitchIn=Mathf.Lerp(-13,-4,run)*(1-low);
            float pitchOut=Mathf.Lerp(39,55,run)*(1-.69f*low);
            float pitch=p<=contact
                ? pitchIn*(1-Ramp(0,.17f,p/contact))+pitchOut*Ramp(.56f,1,p/contact)
                : Mathf.Lerp(pitchOut,pitchIn,Ramp(.16f,.88f,u))+12*arc*(1-low);
            pitch*=move*travel.z;
            var turn=Quaternion.Euler(0,s*(2+low*16),0);
            var roll=Quaternion.AngleAxis(pitch,Vector3.right);
            var pivot=new Vector3(0,-.124f,pitch>0 ? .209f : -.067f);
            var offset=turn*(pivot-roll*pivot);
            // The curved forefoot is slightly shallower than the heel.
            offset.y-=.006f*Ramp(0,6,pitch)*(1-Ramp(16,46,pitch));
            float lift=arc*Mathf.Lerp(.078f+.216f*run,.056f,low)*(1.32f-.78f*u)*(1-run*Ramp(.23f,.83f,u)*.47f);
            float width=Mathf.Lerp(.137f,.088f,move)+low*(wide ? .105f : .064f);
            var ankle=new Vector3(s*width,.124f,-.03f*low)+travel*(along*move)+offset+Vector3.up*(lift*move);
            ankle.x=s*Mathf.Max(.064f,s*ankle.x);
            var hip=root.InverseTransformPoint(side.thigh.joint.position);
            Vector3 line=ankle-hip;
            float a=side.upper.magnitude,b=side.lower.magnitude;
            float d=Mathf.Clamp(line.magnitude,Mathf.Abs(a-b)+.001f,a+b-.0003f);
            var axis=line.normalized;
            float x=(a*a-b*b+d*d)/(2*d);
            float spread=6+low*(wide ? 44 : 24);
            var outwards=Quaternion.AngleAxis(s*spread,Vector3.up);
            var pole=Vector3.ProjectOnPlane(outwards*Vector3.forward,axis).normalized;
            var knee=axis*x+pole*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
            side.thigh.Set(root.rotation*Quaternion.FromToRotation(outwards*side.upper,knee)*outwards);
            side.shin.Set(root.rotation*Quaternion.FromToRotation(outwards*side.lower,axis*d-knee)*outwards);
            side.boot.Set(root.rotation*turn*roll);
        }
    }
}
