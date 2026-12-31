using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // The clothed 02U legs have longer shins than the pose driver. Work in the
    // actual model's metres, after retargeting and before the bend helpers.
    internal sealed partial class DeckGait
    {
        readonly struct Bone
        {
            internal readonly Transform joint;
            readonly Quaternion bind,local;
            internal Bone(Transform root,Transform joint)
            {
                this.joint=joint;
                bind=Quaternion.Inverse(root.rotation)*joint.rotation;
                local=joint.localRotation;
            }
            internal void Set(Quaternion frame) => joint.rotation=frame*bind;
            internal void Restore() => joint.localRotation=local;
        }

        sealed class Side
        {
            internal readonly int sign;
            internal readonly Bone thigh,shin,boot,collar,arm,elbow,wrist;
            internal readonly Vector3 upper,lower;
            internal Quaternion upperSwing,lowerSwing,handSwing;
            readonly Transform[] fingers=new Transform[15];
            readonly Quaternion[] open=new Quaternion[15];

            internal Side(int sign,Transform root,Dictionary<string,Transform> bones)
            {
                this.sign=sign;
                string side=sign>0 ? "Right" : "Left";
                Bone Part(string name) => new(root,bones[side+name]);
                thigh=Part("UpperLeg"); shin=Part("LowerLeg"); boot=Part("Foot");
                collar=Part("Shoulder"); arm=Part("UpperArm"); elbow=Part("LowerArm"); wrist=Part("Hand");
                Vector3 Local(Bone b) => root.InverseTransformPoint(b.joint.position);
                upper=Local(shin)-Local(thigh);
                lower=Local(boot)-Local(shin);
                int i=0;
                foreach(string digit in new[]{"Index","Middle","Ring","Little","Thumb"})
                foreach(string link in new[]{"Proximal","Intermediate","Distal"})
                {
                    fingers[i]=bones[side+digit+link];
                    open[i]=fingers[i].localRotation;
                    ++i;
                }
            }

            internal void Release()
            {
                for(int i=0;i<fingers.Length;i++) fingers[i].localRotation=open[i];
            }

            internal void Curl(float grip,float trail,float motion,float breath)
            {
                // Each finger starts unfolding a little after its neighbour.
                // Keep the index loose and bring the thumb across as the fist closes.
                for(int i=0;i<4;i++)
                {
                    float close=Mathf.Clamp01(grip+.094f*(i-1.5f)+motion*Mathf.Sin(trail-.23f*i)+breath);
                    float fan=sign*(1.5f-i)*3.5f*close;
                    Pose(i*3,10+43*close,fan);
                    Pose(i*3+1,13+56*close);
                    Pose(i*3+2,6+30*close);
                }
                // Swing the base of the thumb in the palm's frame. It has a
                // different hinge axis from the four knuckles.
                float thumb=Mathf.Clamp01(grip+.6f*motion*Mathf.Sin(trail-.64f)+breath);
                fingers[12].localRotation=Quaternion.Euler(-12-23*thumb,0,sign*(18+13*thumb))*open[12];
                Pose(13,5+9*thumb,sign*(4+11*thumb));
                Pose(14,4+11*thumb,sign*(6+15*thumb));
            }

            void Pose(int i,float bend,float spread=0) =>
                fingers[i].localRotation=open[i]*Quaternion.Euler(-bend,0,spread);
        }

        readonly Transform root,driverLeft,driverRight;
        readonly Side right,left;
        readonly Bone pelvis,spine,chest,ribs,neck,head;
        readonly Vector3 rest;
        Quaternion armsL,armsR;
        Vector3 travel=Vector3.forward;
        float phase,stride,run,move,low,contact,seconds;
        bool sampled,posed,wide;
        float airborne,reach,settling;

        internal DeckGait(Transform root,Dictionary<string,Transform> bones,Dictionary<string,Transform> driver)
        {
            this.root=root;
            pelvis=new Bone(root,bones["Hips"]);
            spine=new Bone(root,bones["Spine"]);
            chest=new Bone(root,bones["Chest"]);
            ribs=new Bone(root,bones["UpperChest"]);
            neck=new Bone(root,bones["Neck"]);
            head=new Bone(root,bones["Head"]);
            rest=root.InverseTransformPoint(pelvis.joint.position);
            right=new Side(1,root,bones);
            left=new Side(-1,root,bones);
            driverLeft=driver["ArmL"];
            driverRight=driver["ArmR"];
        }

        static float Ramp(float a,float b,float x) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));

        static float LookAcrossDeck(float time) =>
            21*Ramp(.39f,.94f,Mathf.Sin(.94f*time))-16*Ramp(.49f,.96f,Mathf.Sin(.71f*time-2.3f));

        internal WatchIdle Idle { get; private set; }
        internal void Sample(Vector3 delta,float dt,float speed,float walk,float lowered,ushort strap,
            in WatchIdle attention,bool jumping=false)
        {
            Idle=attention;
            // The remote sailor's feet already follow the authority. Fold
            // the trailing leg and absorb the landing around that trajectory.
            if(jumping || airborne>0 || settling>0)
            {
                if(jumping) settling=0;
                else if(airborne>0 && settling==0) settling=1;
                airborne=Mathf.MoveTowards(airborne,jumping ? 1 : 0,dt*(jumping ? 7 : 10));
                reach=Mathf.Lerp(reach,jumping && delta.y>dt ? 1 : 0,1-Mathf.Exp(-14*dt));
                settling=Mathf.MoveTowards(settling,0,dt*3.9f);
            }
            delta.y=0;
            float distance=delta.magnitude;
            if(distance>.0001f)
                travel=Vector3.Lerp(travel,delta/distance,1-Mathf.Exp(-24*dt));
            move=walk*(1-airborne);
            seconds=dt;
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

        // These extra joints aren't written by the old pose skeleton. Reset
        // them before its child rotations are copied, including on interruptions.
        internal void RestoreTorso(bool beltTurn=false)
        {
            if(!posed && !beltTurn) return;
            chest.Restore();
            ribs.Restore();
            head.Restore();
            right.collar.Restore();
            left.collar.Restore();
        }

        internal bool Active => posed;
        internal float Crouch => low;
        internal void Apply(bool free,int face)
        {
            // Later cargo, weapon, revive and work poses own their own grips.
            bool active=sampled && (!free || driverLeft.localRotation==armsL && driverRight.localRotation==armsR);
            sampled=false;
            if(!active)
            {
                Idle=default;
                if(posed) { left.Release(); right.Release(); posed=false; }
                return;
            }
            const float tau=2*Mathf.PI;
            float beat=phase*tau;
            float time=Time.time+face*2.37f;
            float breath=Mathf.Sin(time*1.86f);
            float easy=(1-.77f*run)*(1-.74f*low);
            float idle=1-move;
            // Settle onto the right hip at rest. On the walk the pelvis gets
            // over the planted boot first and stays there through push-off.
            float settle=idle*(.24f+Idle.Weight+.27f*Mathf.Sin(time*1.19f));
            float support=Mathf.Cos(beat-tau*contact*.5f+.26f*easy);
            float weight=move*support*(1+.24f*easy*(1-support*support));
            float forward=Mathf.Cos(beat+.15f)*move*travel.z;
            float landing=2*beat-tau*Mathf.Lerp(.095f,contact,run)-.29f*easy;
            float impact=(.5f+.5f*Mathf.Cos(landing))*move;
            float load=(Mathf.Lerp(.048f,.093f,run)+easy*(.007f+.005f*Mathf.Cos(beat-.45f)))*impact;
            // At full crouch the forward fold accounts for part of the eye drop.
            float drop=Mathf.Lerp(.027f+load,DeckLayout.CrouchDrop/root.localScale.x-.086f+.024f*impact,low);
            float compress=4*settling*(1-settling);
            drop+=.09f*compress+.04f*airborne;
            float shift=weight*(.069f-.048f*run+.016f*low)+(.044f-.022f*low)*settle;
            float back=.016f+.164f*low+.027f*run*move;
            var frame=root.rotation;
            var aim=spine.joint.rotation;
            var look=neck.joint.rotation;
            pelvis.joint.position=root.TransformPoint(rest+new Vector3(shift,-drop,-back));
            float hike=(8*easy-4)*weight+3*settle;
            pelvis.Set(frame*Quaternion.Euler(3*low,-(10+3*easy-6*low)*forward+5*settle,hike));
            Leg(right,phase);
            Leg(left,Mathf.Repeat(phase+.5f,1));

            // The eyes lead a turn. The chest follows a fraction later,
            // independently of which foot happens to be taking the load.
            float scan=easy*(move*LookAcrossDeck(time)+Idle.Look);
            float follow=easy*move*LookAcrossDeck(time-.18f);
            float roll=move*Mathf.Sin(beat-.54f-.09f*easy*breath);
            float lean=2+move*(2+13*run)*travel.z+low*29+impact*(2+2*run)+breath*easy*1.4f;
            lean+=airborne*(7+11*reach)+10*compress+Idle.Lean;
            float twist=(15+5*run-5*low)*Mathf.Cos(beat-.42f)*move*travel.z+easy*(6-5*settle)+.21f*follow+Idle.Turn;
            float bank=-(3.5f*easy+roll*(5+easy*(3.2f+breath))+2.8f*settle)+.07f*follow;
            float lift=easy*(4.5f+1.7f*move*Mathf.Sin(landing-.8f));
            if(!free)
            {
                // Keep the planted step and lateral weight transfer under the
                // aimed torso. Never steer the sight line with a passing boot.
                spine.joint.rotation=frame*Quaternion.Euler(.31f*lean,.22f*twist,.4f*bank)*
                    Quaternion.Inverse(frame)*aim;
                neck.joint.rotation=look;
                if(posed) { left.Release(); right.Release(); posed=false; }
                return;
            }
            spine.Set(frame*Quaternion.Euler(lean*.63f,.12f*twist,2.5f*weight+3*settle));
            chest.Set(frame*Quaternion.Euler(lean*.93f-.55f*lift,.66f*twist,bank*.52f));
            ribs.Set(frame*Quaternion.Euler(lean-lift,twist,bank));

            // Brief looks across the deck carry through the walk. The chin
            // stays up between steps and the gaze settles ahead at speed.
            float nod=move*Mathf.Sin(2*beat-1.1f);
            float pitch=low*7+move*run*5+1.8f*nod-3.5f*easy+Idle.Nod;
            neck.Set(frame*Quaternion.Euler(pitch+.2f*lean,.55f*scan+.34f*twist,bank*.47f));
            head.Set(frame*Quaternion.Euler(pitch,scan+.12f*twist,-2.4f*easy-1.4f*roll+.11f*scan));

            Arm(right,beat,lean,twist,bank,easy,time);
            Arm(left,beat+Mathf.PI,lean,twist,bank,easy,time);
            posed=true;
        }

        void Arm(Side side,float beat,float lean,float twist,float bank,float easy,float time)
        {
            int s=side.sign;
            float pump=run*move;
            float sway=Mathf.Sin(beat-.21f)*move;
            float swing=Mathf.Cos(beat-.14f*easy+.16f*s*easy)*move*travel.z;
            float lazy=easy*Mathf.Sin(1.62f*time+s);
            var collar=Quaternion.Euler(lean-4.5f*easy,twist+5*s*swing,
                bank+s*(1.5f*sway+1.3f*Mathf.Sin(time*1.86f)));
            side.collar.Set(root.rotation*collar);

            // One easy, longer swing and one tucked elbow. Both arms drive
            // harder when running and separate for balance when crouched.
            float tuck=s<0 ? easy*(1+.23f*Mathf.Sin(time*1.19f)) : 0;
            float arc=27+11*pump-14*low+5*s*easy-10*tuck;
            float shoulder=9+lean*.42f+arc*swing-17*low+3*lazy-5*s*low+6*tuck;
            float bend=22+6*move+42*pump+48*low-7*s*easy+21*tuck-(10+6*pump)*swing+
                6*sway+3*lazy+7*s*low;
            float away=15+4*pump+12*low+3.8f*sway+lazy+5*tuck+easy*(2+4*swing);
            if(airborne>0)
            {
                shoulder=Mathf.Lerp(shoulder,-5-34*reach+s*18,airborne);
                bend=Mathf.Lerp(bend,33+26*reach-s*10,airborne);
                away=Mathf.Lerp(away,43-18*reach,airborne);
            }
            var yaw=Quaternion.Euler(0,twist*.64f,0);
            var upper=yaw*Quaternion.Euler(shoulder,0,s*away);
            var fore=yaw*Quaternion.Euler(shoulder-bend,-s*(5+7*pump+4*low-5*sway),s*(4-6*pump+4*sway));
            var hand=Quaternion.Euler(-3+13*sway+5*lazy+8*tuck,s*(8+19*swing-8*sway-16*tuck),s*(7*swing-4*lazy));
            // One forearm comes up for a quick look at the cuff. Between
            // glances let the trailing elbow fold as the weight changes.
            float cuff=Mathf.Max(0,s*Idle.Cuff);
            float rest=Mathf.Max(0,-s*Idle.Survey);
            if(cuff+rest>0)
            {
                upper=Quaternion.Slerp(upper,Quaternion.Euler(-28,-s*7,s*23),cuff);
                fore=Quaternion.Slerp(fore,Quaternion.Euler(-121,-s*42,s*2),cuff);
                hand=Quaternion.Slerp(hand,Quaternion.Euler(-3,-s*14,s*5),cuff);
                upper=Quaternion.Slerp(upper,Quaternion.Euler(16,0,s*34),rest);
                fore=Quaternion.Slerp(fore,Quaternion.Euler(-72,-s*21,0),rest);
            }
            // Follow through in body coordinates, so a turn never leaves a
            // wrist behind in world space. Reset cleanly after an action.
            Quaternion Follow(Quaternion last,Quaternion goal,float rate) =>
                posed ? Quaternion.Slerp(last,goal,1-Mathf.Exp(-rate*seconds)) : goal;
            side.upperSwing=Follow(side.upperSwing,upper,39);
            side.lowerSwing=Follow(side.lowerSwing,fore,22-4*easy);
            side.handSwing=Follow(side.handSwing,hand,15-3*easy);
            var down=Quaternion.AngleAxis(-s*90,Vector3.forward);
            side.arm.Set(root.rotation*side.upperSwing*down);
            side.elbow.Set(root.rotation*side.lowerSwing*down);
            ClearBelt(side,cuff);
            side.wrist.Set(root.rotation*side.lowerSwing*side.handSwing*down);
            side.Curl(.55f+.28f*pump-.055f*s*easy-.05f*low,beat-.5f,
                move*(.21f-.1f*pump),lazy*.065f);
        }

        // Sweep around the moving hip and holsters. Turn the whole arm at
        // the shoulder to preserve the elbow bend and ease out past the belt.
        void ClearBelt(Side side,float cuff)
        {
            Vector3 wrist=root.InverseTransformPoint(side.wrist.joint.position);
            Vector3 offset=wrist-root.InverseTransformPoint(pelvis.joint.position);
            float near=1-Ramp(.14f,.43f,Mathf.Abs(offset.z));
            float gap=.204f+(.148f+.024f*low)*near-side.sign*offset.x;
            float outwards=.5f*(gap+Mathf.Sqrt(gap*gap+.0004f))*(1-cuff*Ramp(.09f,.29f,offset.y));
            var line=wrist-root.InverseTransformPoint(side.arm.joint.position);
            float limit=.78f*line.magnitude;
            float x=Mathf.Clamp(line.x+side.sign*outwards,-limit,limit);
            var aim=new Vector3(0,line.y,line.z).normalized*Mathf.Sqrt(line.sqrMagnitude-x*x);
            aim.x=x;
            var turn=root.rotation*Quaternion.FromToRotation(line,aim)*Quaternion.Inverse(root.rotation);
            side.arm.joint.rotation=turn*side.arm.joint.rotation;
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
            // A slight toe-out and a wider recovery arc at walking pace.
            // Keep the stance width and yaw fixed throughout contact.
            float walk=(1-run)*(1-low);
            var turn=Quaternion.Euler(0,s*(2+low*16+6*walk),0);
            var roll=Quaternion.AngleAxis(pitch,Vector3.right);
            var pivot=new Vector3(0,-.124f,pitch>0 ? .209f : -.067f);
            var offset=turn*(pivot-roll*pivot);
            // The curved forefoot is slightly shallower than the heel.
            offset.y-=.006f*Ramp(0,6,pitch)*(1-Ramp(16,46,pitch));
            float lift=arc*Mathf.Lerp(.078f+.216f*run,.056f,low)*(1.32f-.78f*u)*(1-run*Ramp(.23f,.83f,u)*.47f);
            float width=Mathf.Lerp(.145f,.088f,move)+low*(wide ? .105f : .064f)
                +walk*move*(.017f+.023f*arc);
            var ankle=new Vector3(s*width,.124f,-.03f*low)+travel*(along*move)+offset+Vector3.up*(lift*move);
            ankle.x=s*Mathf.Max(.064f,s*ankle.x);
            if(airborne>0)
            {
                var tuck=s>0 ? new Vector3(.14f,.32f+.17f*reach,.18f) :
                    new Vector3(-.14f,.21f+.13f*reach,-.25f);
                ankle=Vector3.Lerp(ankle,tuck,airborne);
                roll=Quaternion.Slerp(roll,Quaternion.Euler(s>0 ? 17 : 46,0,0),airborne);
            }
            PlaceFoot(side,ankle,turn*roll,6+low*(wide ? 44 : 24)+walk*6);
        }

        // Use the visible rig's leg lengths while bearing down. At the
        // muzzle one foot leads the weight transfer. At the breech trade
        // the supporting leg as the wheels cover ground.
        internal void Serve(in Gunnery.GunLoading load)
        {
            float t=load.Time;
            float over=Ramp(1.4f,1.91f,t)-Ramp(Gunnery.GunLoading.SetDown,6.68f,t);
            float push=load.Push;
            float set=over+push;
            if(set<=0) return;
            int lane=load.Side;
            float drive=load.Drive;
            float travel=load.Recoil;
            float clear=Ramp(Gunnery.GunLoading.Lift,4.015f,t)-Ramp(5.98f,Gunnery.GunLoading.SetDown,t);
            void Plant(Side side)
            {
                int s=side.sign;
                int lead=s*lane;
                float stride=lead>0 ? .08f : -.08f;
                float inStep=Ramp(2.34f+stride,2.99f+stride,t);
                float outStep=Ramp(Gunnery.GunLoading.Lift-stride,4.015f-stride,t);
                float away=Ramp(5.98f+stride,Gunnery.GunLoading.SetDown+stride,t);
                float step=4*(inStep*(1-inStep)+outStep*(1-outStep)+away*(1-away));
                float drift=Ramp(2.34f,2.99f,t)-inStep+outStep-away-clear;
                var ankle=new Vector3(s*.186f+lane*(.94f*drift+.12f*drive),.124f+.082f*step,.004f);
                float spread=lead>0 ? 21 : 38;
                if(push>0)
                {
                    step=Mathf.Repeat(.94f*travel+(lead>0 ? .5f : 0),1);
                    float u=Mathf.Clamp01((.5f-step)*2);
                    float swing=4*u*(1-u);
                    float reach=step-.75f+u*u*(3-2*u);
                    var run=Quaternion.Euler(0,24*lane,0)*Vector3.forward;
                    ankle=new Vector3(s*.19f,.124f+.074f*swing,lead>0 ? .12f : .015f)+run*(.84f*reach);
                    spread=lead>0 ? 35 : 48;
                }
                var foot=side.boot.joint;
                var thigh=side.thigh.joint.localRotation;
                var shin=side.shin.joint.localRotation;
                var shoe=foot.localRotation;
                PlaceFoot(side,ankle,Quaternion.Euler(0,s*spread*.52f,0),spread);
                if(set>=1) return;
                side.thigh.joint.localRotation=Quaternion.Slerp(thigh,side.thigh.joint.localRotation,set);
                side.shin.joint.localRotation=Quaternion.Slerp(shin,side.shin.joint.localRotation,set);
                foot.localRotation=Quaternion.Slerp(shoe,foot.localRotation,set);
            }
            Plant(right);
            Plant(left);
        }

        void PlaceFoot(Side side,Vector3 ankle,Quaternion orientation,float spread)
        {
            var hip=root.InverseTransformPoint(side.thigh.joint.position);
            Vector3 line=ankle-hip;
            float a=side.upper.magnitude,b=side.lower.magnitude;
            float d=Mathf.Clamp(line.magnitude,Mathf.Abs(a-b)+.001f,a+b-.0003f);
            var axis=line.normalized;
            float x=(a*a-b*b+d*d)/(2*d);
            var outwards=Quaternion.AngleAxis(side.sign*spread,Vector3.up);
            var pole=Vector3.ProjectOnPlane(outwards*Vector3.forward,axis).normalized;
            var knee=axis*x+pole*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
            side.thigh.Set(root.rotation*Quaternion.FromToRotation(outwards*side.upper,knee)*outwards);
            side.shin.Set(root.rotation*Quaternion.FromToRotation(outwards*side.lower,axis*d-knee)*outwards);
            side.boot.Set(root.rotation*orientation);
        }
    }
}
