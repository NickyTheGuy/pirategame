using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        // Roll the palm around the spoke as it descends. Both the peg and
        // its radius stay fixed while the forearm comes under the fist.
        internal void SteerGrip(bool right,ref HandHold grip,float limit=57)
        {
            var shape=grip.shape ?? HandShape.Load;
            var attach=shape.turn;
            var offset=shape.wrist;
            if(!right) { offset.x=-offset.x; attach.y=-attach.y; attach.z=-attach.z; }
            var frame=grip.turn*Quaternion.Inverse(attach);
            var axis=frame*Vector3.up;
            var radius=frame*offset;
            var arm=sleeves[right ? 0 : 1];
            var hand=Vector3.ProjectOnPlane(grip.turn*Vector3.up,axis);
            var fore=Vector3.ProjectOnPlane(grip.wrist-radius-arm.upper.position,axis);
            if(fore.sqrMagnitude<.007f) return;
            float angle=Vector3.SignedAngle(hand,fore,axis);
            var roll=Quaternion.AngleAxis(Mathf.Clamp(.86f*angle,-limit,limit),axis);
            grip.wrist+=roll*radius-radius;
            grip.turn=roll*grip.turn;
        }
    }

    internal sealed partial class VoyageMotion
    {
        bool atWheel,steering;
        int wheelChange=-1;
        const float LetGo=.38f;
        float routeAge,routeLength,routeYaw,atRim,lastWheel,transferAge;
        float shoulderIn,shoulderOut,helmPose,helmVelocity;
        Vector3 approach,corner,helmReach;
        int lifting;
        float[] spokes=new float[2];
        float departed;
        // The observed pilot walks around the solid wheel. The authoritative
        // station, navigation, colliders and local chase camera stay put.
        internal void PilotRoute(bool pilot,ref Vector3 feet,ref float yaw,Vector3 stance)
        {
            if(!clips[58] || !root || !root.parent) return;
            if(pilot!=atWheel)
            {
                routeAge=0;
                approach=root.parent.position;
                routeYaw=root.parent.eulerAngles.y;
                atWheel=pilot;
                var outer=pilot ? approach : feet;
                var delta=outer-stance;
                bool around=delta.z>.49f && Mathf.Abs(delta.x)<1.78f;
                var side=Mathf.Sign(delta.x);
                corner=around ? stance+new Vector3(side*.924f,0,.127f) :
                    Vector3.Lerp(approach,feet,.5f);
                // Follow the same side of the wheel through the corner.
                // Re-selecting the shorter angle on each leg can flip both
                // shoulders almost half a turn while a boot is still down.
                float Heading(Vector3 v)=>Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;
                shoulderOut=Mathf.DeltaAngle(routeYaw,Heading(feet-corner));
                shoulderIn=shoulderOut+Mathf.DeltaAngle(routeYaw+shoulderOut,Heading(corner-approach));
                shoulderIn=Mathf.Clamp(shoulderIn,-143,143);
                shoulderOut=Mathf.Clamp(shoulderOut,-135,135);
                routeLength=Mathf.Min(.74f,((corner-approach).magnitude+(feet-corner).magnitude)/3.94f);
                if(Mathf.Abs(delta.y)>.32f || delta.sqrMagnitude>7) routeLength=0;
            }
            if(pilot) yaw=0;
            if(routeLength<=0) return;
            routeAge+=Time.deltaTime;
            float t=(routeAge-(pilot ? 0 : LetGo-.035f))/routeLength;
            if(t>=1) { routeLength=0; return; }
            t=Mathf.Clamp01(t);
            float f=(corner-approach).magnitude;
            float k=Mathf.Clamp(f/(f+(feet-corner).magnitude+.0001f),.18f,.82f);
            var walk=t<k ? Vector3.Lerp(approach,corner,t/k) :
                Vector3.Lerp(corner,feet,(t-k)/(1-k));
            float turn=Mathf.Lerp(shoulderIn,shoulderOut,Ramp(k-.21f,k+.15f,t));
            float swing=routeYaw+turn*Ramp(0,.476f,t);
            yaw=Mathf.LerpAngle(swing,yaw,Ramp(.494f,.992f,t));
            feet=walk;
        }

        internal bool Steering(bool pilot,Vector3 hub,float wheel,bool blocked)
        {
            if(blocked)
            {
                ResetInstruments();
                return false;
            }
            if(!clips[58] || !pilot && atRim<=0) return false;
            if(!pilot || routeLength<=0 || routeAge>=routeLength-.065f) Steer(pilot,hub,wheel*270);
            return true;
        }

        void ResetInstruments()
        {
            atRim=0;
            steering=false;
            lifting=0;
        }

        internal void Sight(float u)
        {
            if(clips[59]) Work(59,u);
        }

        // Spokes in RedJackal.fbx are 36 degrees apart. Keep a physical
        // spoke until its mate has closed, then peel back over the next one.
        const float HandAngle=37;
        static float Peg(float side,float angle)=>
            Mathf.Round((side*HandAngle-angle-18)/36)*36+18;
        void Steer(bool pilot,Vector3 hub,float angle)
        {
            if(atRim<=0)
            {
                lastWheel=angle;
                helmReach=Vector3.zero;
                spokes[0]=Peg(-1,angle);
                spokes[1]=Peg(1,angle);
                lifting=0;
            }
            float speed=Mathf.Clamp((angle-lastWheel)/Mathf.Max(.001f,dt),-176,176);
            lastWheel=angle;
            // Blend out of the actual steering pose, even mid-transfer.
            // The left palm loosens before the right clears its peg.
            if(pilot!=steering) wheelChange=serial;
            steering=pilot;
            atRim=Mathf.MoveTowards(atRim,pilot ? 1 : 0,dt/(pilot ? .378f : LetGo));
            float take=Ramp(.16f,.93f,atRim);
            if(lifting!=0)
            {
                transferAge+=dt;
                if(transferAge>=.173f) lifting=0;
            }
            if(pilot && lifting==0 && atRim>.65f)
            {
                int worst=Mathf.Abs(spokes[0]+angle+HandAngle)>Mathf.Abs(spokes[1]+angle-HandAngle) ? 0 : 1;
                int side=2*worst-1;
                if(Mathf.Abs(spokes[worst]+angle-side*HandAngle)>22)
                {
                    lifting=side;
                    transferAge=0;
                    departed=spokes[worst];
                    spokes[worst]=Peg(side,angle+.16f*speed);
                }
            }
            // Palms follow the spokes directly. The torso needs time to
            // shift its weight, even if the wheel skips several source
            // poses on a single helm update.
            float cycle=.5f+.5f*Mathf.Sin((angle+.01f)*Mathf.Deg2Rad*5);
            if(atRim<.85f) { helmPose=.22f; helmVelocity=0; }
            else if(pilot && dt>0)
                helmPose=Mathf.SmoothDamp(helmPose,.22f+.59f*cycle,ref helmVelocity,.186f,.32f,dt);
            // The keyed release already eases both hands. A second
            // smoothstep compresses most of that travel into four frames.
            float release=1-atRim;
            Work(58,pilot ? Mathf.Lerp(.22f*atRim,helmPose,Ramp(.85f,1,atRim)) :
                .81f+.19f*release*(1+.25f*atRim));
            for(int i=0;i<2;i++)
            {
                int side=2*i-1;
                float u=lifting==side ? Ramp(.006f,.17f,transferAge) : 1;
                float peg=Mathf.Lerp(departed,spokes[i],u);
                float lift=4*u*(1-u);
                var radial=Quaternion.AngleAxis(-angle-peg,Vector3.forward)*Vector3.up;
                var contact=hub+radial*.565f-Vector3.forward*(.117f*lift);
                float close=pilot ? (side<0 ? take : Ramp(.22f,1,atRim)) :
                    side<0 ? Ramp(.063f,1,atRim) : Ramp(0,.94f,atRim);
                Wrap(side>0,contact,radial,Vector3.forward,close,lift,HandShape.Spoke);
            }
        }
    }

    internal sealed partial class JackalRig
    {
        HeldToolView handTool;
        int toolFrame=-1;
        Item requestedTool;
        Vector3 east;
        internal Transform CompassNeedle=>handTool?.Needle;
        internal Item HeldTool=>handTool?.Kind ?? Item.Empty;
        internal bool LanternLit=>handTool?.Lit==true;

        internal void CarryTool(Item kind,Quaternion deckToWorld)
        {
            requestedTool=kind;
            toolFrame=kind is Item.Hammer or Item.Lantern or Item.Compass ? Time.frameCount : -1;
            if(kind==Item.Compass) east=Quaternion.Inverse(deckToWorld)*Vector3.right;
        }

        void PoseTool(float crouch)
        {
            var root=transform.parent;
            handTool??=new HeldToolView(root,HandToolMesh.Finish);
            if(requestedTool==Item.Compass)
            {
                var centre=root.position+root.rotation*new Vector3(.215f,1.24f-crouch*DeckLayout.CrouchDrop,.39f);
                var dial=root.rotation*Quaternion.Euler(-24,8,0);
                handTool.Carry(requestedTool,centre,dial,east);
                var handle=centre+dial*HeldToolView.CompassGrip;
                var wrap=dial*Quaternion.LookRotation(Vector3.left,Vector3.forward);
                JoinWeapon(true,HandHold.Wrapped(handle,wrap,true));
                return;
            }
            bool lamp=requestedTool==Item.Lantern;
            // Keep the hanging lantern outside the belt and the hammer head clear of the chest.
            var rest=lamp ? new Vector3(.345f,1.17f,.405f) : new Vector3(.27f,1.105f,.335f);
            rest.y-=crouch*DeckLayout.CrouchDrop;
            var point=root.position+root.rotation*rest;
            var turn=root.rotation*(lamp ? Quaternion.Euler(0,16,0) : Quaternion.Euler(15,-28,0));
            handTool.Carry(requestedTool,point,turn,default);
            var palm=lamp ? Quaternion.LookRotation(Vector3.forward,Vector3.left) : Quaternion.identity;
            JoinWeapon(true,HandHold.Wrapped(point,turn*palm,true));
        }

        float glassLift,glassPitch,scan;
        Transform glass;
        static Mesh instrument;
        static Material brass;
        int glassFrame=-1;
        internal bool GlassVisible=>glass && glass.gameObject.activeInHierarchy;
        internal float GlassLift=>glassLift;
        void MakeGlass()
        {
            if(!instrument) instrument=SpyglassModel.Build();
            if(!brass) brass=FirearmView.HandMaterial(Face,false);
            var root=transform.parent;
            glass=new GameObject("Lookout • brass and hide").transform;
            glass.SetParent(root,false);
            glass.localScale=Vector3.one/root.lossyScale.x;
            glass.gameObject.AddComponent<MeshFilter>().sharedMesh=instrument;
            glass.gameObject.AddComponent<MeshRenderer>().sharedMaterials=new[] { brass,brass };
        }

        // The same physical grip works with the ordinary deck gait and the
        // optional lookout take. Only the raise and scan need that take.
        internal void Spyglass(bool equipped,bool raised,float tilt)
        {
            if(!equipped)
            {
                glassFrame=-1;
                glassLift=scan=0;
                if(glass) glass.gameObject.SetActive(false);
                return;
            }
            glassFrame=Time.frameCount;
            float dt=Mathf.Min(.16f,Time.deltaTime);
            glassLift=Mathf.MoveTowards(glassLift,raised ? 1 : 0,
                dt/(raised ? SpyglassView.RaiseSeconds : SpyglassView.LowerSeconds));
            if(glassLift<=0) { scan=0; return; }
            if(raised)
            {
                if(glassLift<.1f) glassPitch=tilt;
                glassPitch=Mathf.Lerp(glassPitch,Mathf.Clamp(tilt,-52,52),1-Mathf.Exp(-18*dt));
            }
            if(glassLift>=1) scan+=dt;
            if(Motion) Motion.Sight(raised ? .33f*glassLift+.37f*(.5f-.5f*Mathf.Cos(scan*1.43f)) :
                1-.30f*glassLift);
        }

        // Locate the eyecup from the dressed head once the gaze and turning
        // step have been evaluated. Both hands follow the same rigid tube.
        bool Lookout(float crouch)
        {
            static float Ramp(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            var root=transform.parent;
            var spine=torso[0];
            var neck=torso[3];
            var head=torso[4];
            if(!glass) MakeGlass();
            glass.gameObject.SetActive(true);
            float lift=Ramp(.112f,.763f,glassLift);
            var sight=root.rotation*Quaternion.Euler(glassPitch,0,0);
            var need=sight*Quaternion.Inverse(head.rotation*faceBasis);
            var share=Quaternion.Slerp(Quaternion.identity,need,lift);
            spine.rotation=Quaternion.Slerp(Quaternion.identity,share,.26f)*spine.rotation;
            neck.rotation=Quaternion.Slerp(Quaternion.identity,share,.34f)*neck.rotation;
            head.rotation=Quaternion.Slerp(Quaternion.identity,share,.4f)*head.rotation;
            // Right pupil measured on the 02U face before crew scaling.
            var eye=head.position+sight*(new Vector3(.032f,.107f,.09128f)*root.lossyScale.y);
            var rest=root.position+root.rotation*new Vector3(.21f,1.224f-crouch*DeckLayout.CrouchDrop,.365f);
            // Leave room for the bridge of the nose at the inner rim.
            var point=Vector3.Lerp(rest,eye+sight*new Vector3(.002f,0,SpyglassModel.EyeOffset+.023f),lift);
            point+=root.rotation*new Vector3(.046f,.03f,.087f)*(4*lift*(1-lift));
            var tube=Quaternion.Slerp(root.rotation*Quaternion.Euler(-14,-46,0),sight,lift);
            glass.SetPositionAndRotation(point,tube);
            var aim=tube*Vector3.forward;
            // Cradle the tube just above the belt, thumb toward the eyepiece.
            // Keep the wrist under the glass while the left hand joins it.
            var back=Quaternion.AngleAxis(-14*(1-lift),aim)*tube;
            JoinWeapon(true,HandHold.Wrapped(point,Quaternion.LookRotation(back*Vector3.up,-aim),
                true,HandShape.Eyepiece));

            // The supporting hand reaches outside the objective so the
            // elbow can lift without folding across the sailor's chest.
            const float StartReach=.14f,Seated=.717f;
            float take=Ramp(StartReach,Seated,glassLift);
            if(take<=0) return false;
            var front=Quaternion.AngleAxis(-12,aim)*tube;
            var support=HandHold.Wrapped(point+aim*.113f,
                Quaternion.LookRotation(front*Vector3.up,-aim),false,HandShape.Objective);
            if(take<1)
            {
                var wrist=sleeves[1].hand;
                var outside=support.wrist-tube*new Vector3(.245f,0,.024f);
                var approach=Vector3.Lerp(wrist.position,outside,take);
                var seat=Vector3.Lerp(outside,support.wrist,take);
                support.wrist=Vector3.Lerp(approach,seat,take);

                // Guide the thumb up before closing. A direct rotation can
                // reverse halfway when the two poses are half a turn apart.
                var reach=root.rotation*Quaternion.LookRotation(Vector3.up,new Vector3(.32f,0,1));
                float turn=Ramp(StartReach,.647f,glassLift);
                var from=Quaternion.Slerp(wrist.rotation,reach,turn);
                var to=Quaternion.Slerp(reach,support.turn,turn);
                support.turn=Quaternion.Slerp(from,to,turn);
                support.open=1-Ramp(.542f,Seated,glassLift);
            }
            JoinWeapon(false,support);
            return true;
        }
    }
}
