using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame
{
    // Fractions of the authoritative reload, shared by the visible action and its sounds.
    internal static class ReloadBeat
    {
        internal const float Prime=.243f, Primed=.267f, Charge=.397f, Charged=.441f;
        internal const float Grip=.507f, Draw=.524f, Clear=.596f, Lip=.653f, Ram=.661f, Tamp=.751f;
        internal const float Lift=.758f, Lifted=.813f, Return=.861f, Stowed=.916f;

        // Pressure through the shoulder, then a much shorter confirmation tap.
        internal static float Press(float t)
        {
            float Ramp(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            return Ramp(.688f,.727f)-.72f*Ramp(.729f,.74f)+.72f*Ramp(.74f,Tamp)-Ramp(Tamp,.781f);
        }
    }

    internal sealed partial class FirearmView
    {
        Transform handPivot, support, paper;
        MeshRenderer loadingHand,triggerHand;
        readonly MaterialPropertyBlock bend=new();
        readonly MaterialPropertyBlock finger=new();
        Mesh paperMesh;
        bool usingRight;
        float reloadPose, poseTime,pinchTool;

        // Fixed steps and crew snapshots can span several rendered frames.
        // Advance both the hands and their cues between samples. Never carry
        // a predicted pose past an interruption or let it complete a reload.
        float ReloadProgress(float remaining)
        {
            if(remaining<=0) return reloadPose=0;
            float duration=DeckSession.ReloadTime(shown);
            float sample=duration-remaining;
            float dt=Time.time-poseTime;
            poseTime=Time.time;
            if(reloadPose<=0 || Mathf.Abs(sample-reloadPose)>.16f) reloadPose=sample;
            else
            {
                float smooth=Mathf.Lerp(reloadPose+dt,sample,1-Mathf.Exp(-12*dt));
                reloadPose=Mathf.Clamp(smooth,reloadPose,sample+.06f);
            }
            return Mathf.Clamp01(reloadPose/duration);
        }

        void FitHands(bool longArm)
        {
            if(handPivot && usingRight==longArm) return;
            usingRight=longArm;
            Transform Target(string name)
            {
                var target=new GameObject(name).transform;
                target.SetParent(grip,false);
                target.SetPositionAndRotation(root.position,root.rotation);
                return target;
            }
            // The deck player only needs the targets. The close camera also
            // carries the sculpted grip and sleeve surfaces on those targets.
            handPivot=Target("Loading hand");
            support=longArm ? Target("Fore-end grip") : null;
            if(!firstPerson) return;
            triggerHand=grip.Find("Body").GetComponent<MeshRenderer>();
            // The right hand leaves the wrist of the musket. On the pistol,
            // keep that grip and bring the crew's left hand in from below.
            var hands=longArm ? grip : Mount("Muskets/Grip");
            if(!longArm)
            {
                hands.SetParent(grip,true);
                hands.Find("Body").gameObject.SetActive(false);
            }
            var hand=hands.Find(longArm ? "Body" : "Support");
            loadingHand=hand.GetComponent<MeshRenderer>();
            hand.SetParent(handPivot,true);
            if(support)
            {
                var other=grip.Find("Support");
                other.SetParent(support,true);
                supportingHand=other.GetComponent<MeshRenderer>();
            }
        }

        readonly MaterialPropertyBlock brace=new();
        MeshRenderer supportingHand;
        Vector3 elbow, supportElbow;

        // All dimensions in metres, in the camera or sailor's local space.
        // Orient the authored cylinder vertically before fitting it to a tool.
        static Quaternion Upright(bool right)=>Quaternion.Inverse(right
            ? Quaternion.LookRotation(new(0,-.944f,.33f),new(0,.33f,.944f))
            : Quaternion.LookRotation(new(.724f,-.69f,0),Vector3.forward));

        static Vector3 WristPoint(bool right)=>right ? new(.058f,-.024f,-.073f) : new(-.058f,-.03f,.331f);

        static Vector3 RodCentre(bool right)=>WristPoint(right)+Quaternion.Inverse(Upright(right))*
            new Vector3(right ? -.052f : .052f,.008f,.069f);

        // Only the finial is accessible beside the barrel. Take it between
        // thumb and forefinger before rolling the free shaft into the palm.
        // These are the two cylinder centres of the sculpted hand keys.
        static Vector3 CartridgeCentre(bool right)=>right ? new(.004f,-.0697f,-.0189f) : new(.02343f,-.033f,.367f);
        static float OnCap(bool right,float t)=>right
            ? 1-Ease(t,.533f,.55f)+Ease(t,.896f,.911f)
            : 1-Ease(t,.552f,.573f)+Ease(t,.878f,.896f);

        static Vector3 LoaderCentre(bool right,float cap,out float pinch,out float wrap)
        {
            // Follow a curved path around the shaft as the outer fingers
            // open. A straight blend sweeps the nails through the steel.
            float sweep=4*cap*(1-cap);
            float open=sweep*(right ? Mathf.Lerp(.252f,.695f,cap) : Mathf.Lerp(.214f,.676f,cap));
            pinch=(right ? .545f : .713f)*cap*(1-open);
            wrap=1-open-pinch;
            var seat=right ? new Vector3(.01549f,0,.00841f) : new Vector3(-.0071f,0,.00682f);
            var arc=right ? new Vector3(Mathf.Lerp(-.0207f,.0103f,cap),0,-.0071f)
                : new Vector3(Mathf.Lerp(.0202f,-.0135f,cap),0,Mathf.Lerp(-.0025f,-.0065f,cap));
            return Vector3.Lerp(CartridgeCentre(right),RodCentre(right),wrap)
                -Quaternion.Inverse(Upright(right))*(seat*cap+arc*sweep);
        }

        // Carry the pads on the moving cock, including the last few degrees
        // of travel at half and full cock. The two jaw sets differ in size.
        void WorkLock(float t,bool right,out Vector3 point,out Quaternion turn)
        {
            float fall=Mathf.Lerp(1,.48f,Ease(t,.056f,.093f))*(1-Ease(t,.924f,.966f));
            var hinge=Quaternion.Euler(Mathf.Lerp(-12,23,fall),0,0);
            float nearScrew=shown==Item.OfficerMusket ? .0265f : .02475f;
            var seat=right ? new Vector3(nearScrew,.0528f,.0077f) : new Vector3(-.00646f,.059f,.00826f);
            // Clear the raised brass at the ring finger on the officer's lock.
            if(shown==Item.OfficerFlintlock) seat+=new Vector3(-.00165f,.00125f,0)*Ease(fall,.48f,1);
            var face=right
                ? Quaternion.LookRotation(new(.0122f,-.4326f,.9015f),new(.1935f,.8856f,.4223f))
                : Quaternion.LookRotation(new(.0528f,-.11f,.9925f),new(.7906f,.6118f,.0257f));
            point=root.parent.InverseTransformPoint(cock.position)+root.localRotation*hinge*seat;
            turn=root.localRotation*hinge*face*Upright(right);
        }

        internal static Vector3 CameraShoulder(float side)=>new(.228f*side,-.197f,-.057f);
        Vector3 Shoulder(float side)=>firstPerson ? CameraShoulder(side) : new(.265f*side,1.263f,0);

        // Solve the triangle at the elbow. Bias the bend outboard and let
        // the elbow rise with the hand, even on the return stroke.
        Vector3 ElbowAt(Vector3 wrist,float side,float lift)
        {
            const float upper=.342f, lower=.298f;
            var shoulder=Shoulder(side);
            var span=wrist-shoulder;
            float distance=Mathf.Max(span.magnitude,.001f);
            var line=span/distance;
            var pole=Vector3.ProjectOnPlane(new Vector3(side,-.8f+lift*.94f,-.15f),line).normalized;
            float d=Mathf.Clamp(distance,.1f,upper+lower-.002f);
            float along=(d*d+upper*upper-lower*lower)/(2*d);
            float height=Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            return shoulder+line*(along+.5f*(distance-d))+pole*height;
        }

        // The palm and shaft share a centreline. Set the remaining rotation
        // about that line from the elbow, so the whole forearm turns over.
        Quaternion RodPose(Vector3 hold,Vector3 axis,bool right,float roll)
        {
            float side=right ? 1 : -1;
            var away=hold-ElbowAt(hold,side,roll);
            var facing=Vector3.ProjectOnPlane(away,axis);
            if(facing.sqrMagnitude<.0001f) facing=Vector3.ProjectOnPlane(Vector3.forward,axis);
            float cant=side*(34-11*Mathf.Sin(roll*Mathf.PI));
            return Quaternion.LookRotation(facing,axis)*Quaternion.AngleAxis(cant,Vector3.up)*Upright(right);
        }

        static Vector4 Rotation(Quaternion q)=>new(q.x,q.y,q.z,q.w);

        // Capture the released hand in eye space. Following the entire
        // length of the rotating barrel can sweep a hand through the view.
        // The supporting hand stays on the wood throughout the transition.
        Pose lastLoader,lastSupport;
        Vector4 loaderShape,supportShape;
        Pose InStock(Transform pivot)=>new(root.InverseTransformPoint(pivot.position),
            Quaternion.Inverse(root.rotation)*pivot.rotation);
        static readonly Vector3 cradlePivot=new(0,.026f,.393f);

        void RememberReload()
        {
            lastLoader=InStock(handPivot);
            lastSupport=InStock(support);
            loaderShape=bend.GetVector("_Pose");
            supportShape=brace.GetVector("_Pose");
        }

        void CatchStock(float t,Pose strike,bool stock)
        {
            float slide=Ease(t,0,.9f);
            var end=InStock(support);
            var aim=Quaternion.Slerp(lastAngle*lastSupport.rotation,strike.rotation*end.rotation,slide);
            var local=Quaternion.Inverse(root.localRotation)*aim;
            var turn=Quaternion.FromToRotation(local*Vector3.forward,Vector3.forward)*local;
            var center=Vector3.Lerp(lastSupport.position+lastSupport.rotation*cradlePivot,
                end.position+end.rotation*cradlePivot,slide);
            support.SetPositionAndRotation(root.TransformPoint(center-turn*cradlePivot),root.rotation*turn);
            brace.SetVector("_Pose",Vector4.Lerp(supportShape,brace.GetVector("_Pose"),slide));

            var target=InStock(handPivot);
            var axis=WristPoint(true);
            var start=lastHold+lastAngle*(lastLoader.position+lastLoader.rotation*axis);
            var finish=strike.position+strike.rotation*(target.position+target.rotation*axis);
            // The heel swings across from the opposite side on a stock
            // strike. Leave the hand above it until it has gone past.
            var bow=stock ? new Vector3(.102f,.115f,-.064f) : new Vector3(.079f,-.022f,-.047f);
            var wrist=Arc(start,finish,slide,bow);
            float clear=Ease(t,.34f,.73f)-Ease(t,.73f,.92f);
            wrist+=root.localRotation*Vector3.right*((stock ? -.026f : .07f)*clear);
            var shape=Vector4.Lerp(loaderShape,new Vector4(0,0,0,1),Ease(t,0,.58f));
            shape=Vector4.Lerp(shape,finger.GetVector("_Pose"),Ease(t,.9f,1));
            // Match the palm line across the authored hand shapes. The
            // tool key points almost at right angles to the trigger key.
            var open=PalmLine(true,default,out _);
            var release=Quaternion.FromToRotation(open,PalmLine(true,loaderShape,out _));
            var grip=Quaternion.FromToRotation(open,PalmLine(true,shape,out _));
            var rotation=Quaternion.Slerp(lastAngle*lastLoader.rotation*release,
                strike.rotation*target.rotation,slide)*Quaternion.Inverse(grip);
            handPivot.SetPositionAndRotation(root.parent.TransformPoint(wrist-rotation*axis),root.parent.rotation*rotation);
            finger.SetVector("_Pose",shape);
        }

        // All close weapons use the same elbow and wrist deformation.
        // The long meshes end 555 and 634 mm behind their wrist rings.
        void FitArm(MaterialPropertyBlock block,Vector3 wrist,Vector3 axis,Vector3 skin,
            Vector3 elbowPoint,float side,float amount,bool sword=false,bool pistol=false,float onStock=0)
        {
            var shoulder=root.parent.TransformPoint(Shoulder(side));
            if(onStock>0)
            {
                // The eye-space shoulder can cross the heel when aiming.
                float across=Vector3.Dot(shoulder-root.position,root.right);
                shoulder+=root.right*(Mathf.Max(0,.09f-across)*onStock);
            }
            PoseArm(block,wrist,axis,skin,elbowPoint,shoulder,amount,sword,pistol);
        }

        internal static void PoseArm(MaterialPropertyBlock block,Vector3 wrist,Vector3 axis,Vector3 skin,
            Vector3 elbowPoint,Vector3 shoulder,float amount,bool sword=false,bool pistol=false)
        {
            const float lower=.305f;
            var line=(elbowPoint-wrist).normalized;
            var upper=shoulder-elbowPoint;
            var bendWrist=Quaternion.FromToRotation(skin,line);
            float length=upper.magnitude/((sword ? .634f : .555f)-lower);
            block.SetVector("_Wrist",new Vector4(wrist.x,wrist.y,wrist.z,amount));
            block.SetVector("_Forearm",new Vector4(axis.x,axis.y,axis.z,length));
            block.SetVector("_SkinAxis",new Vector4(skin.x,skin.y,skin.z,pistol ? 1 : 0));
            block.SetVector("_SkinRotation",Rotation(bendWrist));
            block.SetVector("_CuffRotation",Rotation(bendWrist*Quaternion.FromToRotation(axis,skin)));
            block.SetVector("_Elbow",new Vector4(elbowPoint.x,elbowPoint.y,elbowPoint.z,lower));
            block.SetVector("_UpperRotation",Rotation(Quaternion.FromToRotation(line,upper)));
        }

        void PistolArm(MaterialPropertyBlock block)
        {
            // This hand has a short brass cuff and continuous skin all the
            // way up the arm. Its crease is just forward of the cuff.
            var wrist=root.TransformPoint(.030f,.001f,-.075f);
            var axis=root.TransformDirection(new Vector3(.06f,-.10f,-1).normalized);
            var target=ElbowAt(root.parent.InverseTransformPoint(wrist),1,0);
            var delta=root.parent.TransformPoint(target)-wrist;
            var line=Vector3.RotateTowards(axis,delta.normalized,Mathf.Deg2Rad*16,0);
            FitArm(block,wrist,axis,axis,wrist+.305f*line,1,1,pistol:true);
        }

        // Let the pads roll around the rammer as the fore-end rises.
        float CradleEase=.55f;
        float CradleRoll=>Mathf.Lerp(-48,-22,raised);

        void Cradle(float roll,float slide)
        {
            CradleEase=Mathf.Lerp(.55f,.59f,Ease(roll,-35,-27)*(1-Ease(roll,-18,-8)));
            var palm=cradlePivot;
            var turn=Quaternion.AngleAxis(roll,Vector3.forward);
            support.SetPositionAndRotation(root.TransformPoint(palm+Vector3.forward*slide-turn*palm),root.rotation*turn);
        }

        // The heel and last wrist rings have different directions in
        // the stock, paper and rod shapes. Work in the same local frame.
        static Vector3 StockAxis(bool right) =>
            (right ? new Vector3(.66f,-.91f,-.8f) : new Vector3(-.14f,-1.09f,-.75f)).normalized;

        static Vector3 PalmLine(bool right,Vector4 shape,out Vector3 skin)
        {
            float side=right ? 1 : -1;
            var palm=(right ? new Vector3(.24f,-.74f,-.63f) : new Vector3(-.04f,-.61f,-.79f)).normalized;
            skin=StockAxis(right);
            float work=Mathf.Clamp01(shape.x+shape.y+shape.z);
            if(work<=0) return palm;
            var toolAxis=Vector3.Lerp(new(side*.38f,-.46f,-.8f),new(side*.5f,-.13f,-.85f),shape.z/work);
            var tool=Quaternion.Inverse(Upright(right))*toolAxis.normalized;
            skin=Vector3.Lerp(skin,tool,work).normalized;
            return Vector3.Lerp(palm,tool,work).normalized;
        }

        Vector3 Sleeve(MaterialPropertyBlock block,Transform joint,bool right,float amount,float closed=0,float lift=0,
            float transfer=0)
        {
            var wrist=joint.TransformPoint(WristPoint(right));
            var palm=PalmLine(right,block.GetVector("_Pose"),out var skin);
            var neutral=joint.TransformDirection(palm);
            var skinAxis=joint.TransformDirection(skin);
            float side=right ? 1 : -1;
            var target=ElbowAt(root.parent.InverseTransformPoint(wrist),side,lift);
            var delta=root.parent.TransformPoint(target)-wrist;
            float limit=Mathf.Lerp(joint==support ? 21 : Mathf.Lerp(22,17,closed),24,transfer);
            var toward=Vector3.RotateTowards(neutral,delta.normalized,Mathf.Deg2Rad*limit,0);
            var line=Vector3.Slerp(skinAxis,toward,amount);
            float onStock=0;
            if(firstPerson && right && usingRight)
            {
                // Tuck the butt inside the firing arm. Only bias the elbow
                // near the stock, leaving the wrist and finger targets alone.
                var p=root.InverseTransformPoint(wrist);
                // For a heel strike the hand deliberately passes under
                // the timber and the elbow continues on the other side.
                onStock=Ease(p.z,.09f,-.045f)*Ease(p.y,-.19f,-.11f)*Ease(p.x,0,.058f);
                float across=Vector3.Dot(line,root.right);
                if(onStock>0 && across<.23f)
                {
                    var along=Vector3.ProjectOnPlane(line,root.right).normalized;
                    var clear=.23f*root.right+Mathf.Sqrt(1-.23f*.23f)*along;
                    line=Vector3.Lerp(line,clear,onStock).normalized;
                }
            }
            var elbow=wrist+line*Mathf.Clamp(delta.magnitude,.297f,.322f);
            var rest=StockAxis(right);
            FitArm(block,wrist,joint.TransformDirection(rest),skinAxis,elbow,side,amount,onStock:onStock);
            return elbow;
        }

        void Grip(Vector4 shape,float reach,bool longArm,float closed,float slide,float lift,Vector3 palm,float t)
        {
            bend.Clear();
            bend.SetVector("_Pose",shape);
            if(closed>0)
            {
                var centre=handPivot.TransformPoint(palm);
                var shaft=handPivot.TransformDirection(Quaternion.Inverse(Upright(longArm))*Vector3.up);
                bend.SetVector("_RodCentre",new Vector4(centre.x,centre.y,centre.z,closed));
                bend.SetVector("_RodAxis",new Vector4(shaft.x,shaft.y,shaft.z,slide));
            }
            // The musket also uses a partial curl to work the lock. Match
            // the wrist plane to that shape so the skin stays in the cuff.
            elbow=Sleeve(bend,handPivot,longArm,longArm ? 1 : reach,longArm ? shape.z : closed,lift);
            loadingHand.SetPropertyBlock(bend);
            if(support)
            {
                brace.Clear();
                // Keep the fore-end seated while the trigger hand is free.
                // Open the supporting fingers as the jaws take the load.
                float turn=Ease(t,.056f,.093f)*(1-Ease(t,.986f,1));
                brace.SetVector("_Pose",new Vector4(0,0,0,Mathf.Lerp(CradleEase,1,turn)));
                supportElbow=Sleeve(brace,support,false,1);
                supportingHand.SetPropertyBlock(brace);
            }
        }

        static Vector3 Arc(Vector3 from,Vector3 to,float t,Vector3 bow)
            => Vector3.Lerp(from,to,t)+bow*(4*t*(1-t));

        // Ramp into a nearly constant speed in the middle of the turnover.
        // Keep the hand, gun tilt and rod on the same angular clock.
        static float TurnFraction(float t)
        {
            const float ramp=.32f;
            float Spin(float start,float end)
            {
                float x=Mathf.InverseLerp(start,end,t);
                float a=Mathf.Min(x,1-x);
                float s=(a<ramp ? a*a/(2*ramp) : a-ramp*.5f)/(1-ramp);
                return x<.5f ? s : 1-s;
            }
            return Spin(ReloadBeat.Clear,ReloadBeat.Lip)-Spin(ReloadBeat.Lifted,ReloadBeat.Return);
        }

        static float LoadingWeight(float t)=>Ease(t,0,.07f)*(1-Ease(t,.951f,1));

        // Lead with the wrist, then let the barrel catch up. Work about the
        // lock for the small movements and about the lip for both rod turns.
        void Present(float t,bool longArm,Vector3 offset,float settle)
        {
            float Beat(float a,float b)=>Ease(t,a,b);
            float show=LoadingWeight(t);
            float turn=Beat(longArm ? .303f : .291f,.392f);
            float returnAt=longArm ? (firstPerson ? .899f : .914f) : .909f;
            float up=turn-Beat(returnAt,.958f);
            float reach=Beat(.075f,.139f)-Beat(.16f,.236f);
            float inspect=Beat(.165f,.235f)-Beat(.272f,.318f);
            float shut=Beat(.273f,.297f)-Beat(.297f,.329f);
            float set=Beat(.443f,.481f)-Beat(.49f,ReloadBeat.Draw);
            // The hand takes the weight before pulling. Let the shorter
            // barrel dip, hang against the grip and follow the first pull.
            float resistance=longArm ? 0 : Beat(.486f,ReloadBeat.Grip)-Beat(.531f,.572f);
            float brake=longArm ? 0 : Beat(.705f,.727f)-Beat(.727f,.748f);
            float inverted=TurnFraction(t);
            float drive=ReloadBeat.Press(t);
            float open=Beat(longArm ? .484f : .505f,longArm ? .552f : .566f)-Beat(.68f,.729f)
                +Beat(.75f,.793f)-Beat(.87f,.915f);
            float swing=4*inverted*(1-inverted);
            float breathe=Mathf.Sin(t*(longArm ? 18 : 23));
            // The short pistol rolls inward across the palm. Keep the long
            // stock on the shoulder side while the elbow goes to the pouch.
            var lockPos=longArm
                ? new Vector3(-.032f+.038f*reach,-.14f-.043f*reach+.018f*inspect,.33f-.025f*inspect)
                : new Vector3(.132f+.074f*reach,-.138f-.056f*reach+.014f*inspect,.301f-.02f*inspect);
            var low=longArm ? Quaternion.Euler(-8-6*reach+2*shut,-16+7*reach,34+6*inspect-13*reach)
                : Quaternion.Euler(-13+11*inspect-7*reach,-40+15*reach-7*inspect,46+22*inspect-19*reach);
            var high=longArm ? Quaternion.Euler(-88,9,137+6*set-5*open)
                : Quaternion.Euler(-71-9*open+5*resistance,-27+11*set,-21+9*set+7*open-4*brake);
            var mouth=longArm
                ? new Vector3(-.076f+.024f*open,-.038f-.208f*open,.418f-.025f*open)
                : new Vector3(.046f+.053f*open,-.053f-.071f*open,.35f+.037f*open);
            // Lower the long gun under the returning hand. The wrist and the
            // rod need room to cross without hitting the socket bayonet.
            float second=Beat(.55f,ReloadBeat.Clear)-Beat(.657f,.692f)+Beat(.797f,.813f)-Beat(.861f,.887f);
            high=Quaternion.AngleAxis(inverted*(longArm ? -8 : -13),Vector3.right)*high;
            mouth+=new Vector3((longArm ? -.017f : .025f)*swing,
                -(longArm ? .056f : .012f)*second-.021f*set-.023f*drive-.024f*resistance-.016f*brake,
                -.021f*set+.027f*drive+.023f*swing);
            if(firstPerson && !longArm)
            {
                // Show more of the stock below the working hand. Cant it
                // across the frame instead of letting it drop out of view.
                mouth+=new Vector3(-.026f,.041f,.049f);
                high=Quaternion.AngleAxis(11,Vector3.forward)*high;
            }
            if(!firstPerson && longArm && sailor.Wardrobe.Motion)
            {
                mouth+=new Vector3(-.019f,.043f,-.083f);
                lockPos.y-=.075f;
            }
            else if(!firstPerson && longArm)
            {
                // Rest the heel to the left of the boots. Incline the gun
                // across the body to bring the lip under the working elbow.
                lockPos=new Vector3(.061f+.027f*reach,-.264f-.03f*reach,.203f-.025f*inspect);
                low=Quaternion.Euler(-9-4*reach,-39+6*reach,23+6*inspect-7*reach);
                float work=Beat(.493f,.55f)-Beat(.878f,.923f);
                high=Quaternion.Euler(-65+10*work+2*second+2*drive+49*sailor.Lowered,80-3*inverted,67+6*set-5*open);
                var heel=high*(muzzle+new Vector3(0,.098f,.374f));
                mouth=new Vector3(-.096f-.031f*work+.043f*swing,
                    heel.y+.032f-offset.y,.29f-.039f*work-.025f*set+.036f*drive);
            }
            else if(!firstPerson && sailor.Wardrobe.Motion)
            {
                lockPos.y-=.075f;
                high=Quaternion.Euler(19+18*open,-1.65f+2.45f*open,6.5f-6.8f*open)*high;
                mouth+=new Vector3(.016f,-.015f+.027f*open,-.011f+.013f*open);
            }
            else if(!firstPerson)
            {
                // Present the lock at chest height. Turn the muzzle towards
                // the off hand without dropping the wrist below the belt.
                lockPos+=new Vector3(.015f,-.067f,-.012f);
                low=Quaternion.Euler(-17+11*inspect-6*reach,-49+12*reach-5*inspect,32+16*inspect-16*reach);
                high=Quaternion.Euler(-29+5*open+3*resistance,-69+6*set,-5+9*set+6*open-4*brake);
                mouth=high*muzzle+new Vector3(.128f+.017f*open-.012f*swing,
                    -.289f-.019f*drive-.012f*resistance-.006f*brake,.213f+.012f*open-.019f*set);
                // The longer officer's barrel and rod need the lock drawn
                // back by the difference while the left arm is extended.
                mouth-=high*Vector3.forward*(Mathf.Max(0,muzzle.z-.373f)*(.56f*inverted+.44f*open));
            }
            var tilt=Quaternion.FromToRotation(low*Vector3.forward,high*Vector3.forward);
            var lean=Quaternion.Slerp(Quaternion.identity,tilt,up)*low;
            var barrel=lean*Vector3.forward;
            float roll=Vector3.SignedAngle(tilt*low*Vector3.up,high*Vector3.up,high*Vector3.forward);
            float twist=Beat(longArm ? .315f : .302f,.394f)-Beat(!firstPerson && longArm ? .914f : .9f,.956f);
            var rot=Quaternion.AngleAxis(roll*twist,barrel)*lean;
            var arc=longArm ? new Vector3(-.055f,.142f,.028f) : new Vector3(-.057f,.065f,.058f);
            if(longArm && !firstPerson) arc.x=.074f;
            var tip=Arc(lockPos+low*muzzle,mouth,up,arc);
            var origin=tip-rot*muzzle+offset+new Vector3(.005f*breathe,
                settle-.009f*shut+.003f*Mathf.Sin(29*t),.004f*Mathf.Sin(17*t));
            if(firstPerson)
            {
                // Share the weight with the support arm. Apply before the
                // lock, paper and ramrod are solved so their contact stays
                // fixed through a step, the hard push and the second tap.
                float pressure=ReloadBeat.Press(t);
                origin+=gait.Offset*(.4f-.18f*up)+new Vector3(0,longArm ? -.012f : -.008f,-.005f)*pressure;
            }
            root.localPosition=Vector3.Lerp(root.localPosition,origin,show);
            root.localRotation=Quaternion.Slerp(root.localRotation,rot,show);
            // Pass the heel around the collar when the lock turns inward.
            if(!firstPerson && longArm && sailor.Wardrobe.Motion)
            {
                float Band(float a,float b,float c,float d)=>Beat(a,b)*(1-Beat(c,d));
                float drawHeel=Band(0,.024f,.978f,1);
                float under=(1-Beat(.347f,.37f)+Beat(.913f,.932f))*drawHeel;
                float loose=Band(0,.003f,.997f,1)*(1-drawHeel);
                float collar=Band(.001f,.014f,.025f,.049f)+Band(.956f,.981f,.987f,.999f);
                float prime=Band(.145f,.209f,.293f,.323f);
                float pass=Band(.307f,.336f,.345f,.368f)+Band(.909f,.93f,.939f,.954f);
                float clear=Band(.314f,.333f,.347f,.367f)+Band(.911f,.927f,.935f,.951f);
                float liftHeel=-16*under-4*prime+2*pass-10*collar-7*loose;
                float across=-18*under-4*prime-9*pass-7*loose;
                root.localPosition+=new Vector3(.020f*under+.016f*prime+.004f*loose,0,
                    -.006f*under+.016f*prime+.120f*clear);
                root.localPosition+=new Vector3(.023f,-.039f,.046f)*Band(.653f,.689f,.788f,.82f);
                root.localRotation=Quaternion.Euler(liftHeel,across,0)*root.localRotation;
            }
            if(!firstPerson && !longArm)
                root.localPosition+=new Vector3(-.007f,-.020f,.074f)*
                    (Beat(.014f,.047f)-Beat(.101f,.126f)+Beat(.916f,.93f)-Beat(.969f,.993f));
            if(!support) return;
            // Slide while the stock turns, then brace just below the pipes.
            float slide=(muzzle.z-.656f)*(Beat(.317f,.394f)-Beat(.902f,.956f))
                +.047f*open+.024f*set;
            var palmUp=Vector3.ProjectOnPlane(new Vector3(1,0,.05f),high*Vector3.forward);
            float handRoll=Vector3.SignedAngle(tilt*low*Vector3.up,palmUp,high*Vector3.forward);
            float cradle=Mathf.Lerp(-34,handRoll,up);
            if(!firstPerson)
            {
                slide=Mathf.Lerp(-.126f,muzzle.z-.64f+.115f*(Beat(.498f,.55f)-Beat(.865f,.919f)),up)*show;
                cradle=Mathf.Lerp(-5,handRoll-9,up);
            }
            Cradle(Mathf.Lerp(firstPerson ? CradleRoll : 0,cradle-roll*twist,show),slide);
        }

        // Work in the holder's frame so the same shaft and grip travel
        // through the player's hands and the full-body watch animation.
        internal static (Vector3 head,Quaternion turn,Vector3 hold,float roll,float slide) RodMotion(
            float t,bool longArm,Vector3 outward,Vector3 forward,Vector3 bore,Vector3 mouth,Vector3 track,float tipZ,
            float scale=1,bool visibleArms=false)
        {
            // Two pulls on the long rod. Relax the outer fingers only
            // while the shaft rests in its pipes or the bore.
            float start=visibleArms ? .302f : .364f;
            float end=visibleArms ? .698f : .63f;
            float Stroke(float a,float b)
                => longArm ? .53f*Ease(t,a,Mathf.Lerp(a,b,start))+.47f*Ease(t,Mathf.Lerp(a,b,end),b)
                           : Ease(t,a,b);
            float Slip(float a,float b)=>Ease(t,Mathf.Lerp(a,b,start),Mathf.Lerp(a,b,end));
            float draw=Stroke(ReloadBeat.Draw,ReloadBeat.Clear)-Stroke(ReloadBeat.Return,ReloadBeat.Stowed);
            float roll=TurnFraction(t);
            float seat=Stroke(ReloadBeat.Ram,.727f)-Stroke(ReloadBeat.Lift,ReloadBeat.Lifted);
            float tamp=Ease(t,.729f,.74f)-Ease(t,.741f,ReloadBeat.Tamp);
            float length=scale*(tipZ-(longArm ? .194f : .183f));
            float half=.5f*length;
            var across=Vector3.ProjectOnPlane(outward+forward*(longArm ? .39f : .62f),bore).normalized;
            var turn=Quaternion.AngleAxis(roll*180,Vector3.Cross(bore,across));
            var axis=turn*bore;
            var drawn=track+bore*(draw*(Vector3.Dot(mouth-track,bore)+length+.035f)-half);
            // Sweep clear of the bayonet before bringing the cap to the lip.
            var centre=Arc(drawn,mouth+bore*(half+.002f),roll,across*(longArm ? .152f : .078f)-forward*.048f+bore*.026f);
            var head=centre+axis*half-bore*((length-(longArm ? .085f : .053f))*seat-(longArm ? .051f : .024f)*tamp);
            float regrip=Slip(ReloadBeat.Draw,ReloadBeat.Clear)-Slip(ReloadBeat.Return,ReloadBeat.Stowed);
            float drive=Slip(ReloadBeat.Ram,.727f)-Slip(ReloadBeat.Lift,ReloadBeat.Lifted);
            if(!longArm)
            {
                // Walk the shorter rod through the grip either side of
                // the turn so the hand stays at its balance point in air.
                regrip=Ease(t,.568f,ReloadBeat.Clear)-Ease(t,ReloadBeat.Return,.884f);
                drive=Ease(t,.644f,.668f)-Ease(t,.792f,ReloadBeat.Lifted);
            }
            float along=Mathf.Lerp(.042f,half,regrip)+(half-.041f)*drive;
            var hold=head-axis*along;
            return (head,turn,hold,roll,Mathf.Sin(Mathf.PI*regrip)+Mathf.Sin(Mathf.PI*drive));
        }

        // Keep the stock of the full-length deck musket on the same plank
        // through both taps. Swing the heel clear of the forward boot on
        // entry and return. The upper guide keeps both hands in reach.
        Pose SeatOnDeck(float t)
        {
            float weight=Ease(t,.348f,.396f)-Ease(t,.896f,.917f);
            float slide=Ease(t,.50f,.584f)-Ease(t,.862f,.917f);
            float catchRod=Ease(t,.475f,.506f)-Ease(t,.524f,.548f);
            float stow=Ease(t,.898f,.905f)-Ease(t,.911f,.916f);
            float lift=Ease(t,.894f,.907f)-Ease(t,.912f,.922f);
            var heel=root.parent.InverseTransformPoint(butt.position);
            // Lift the heel as the fingers gather the rod cap. Let it
            // settle on the boards before the long pull and two taps.
            var seat=new Vector3(Mathf.Lerp(-.40f,-.79f,slide)+.09f*catchRod,
                .037f+.054f*lift+.064f*catchRod,.44f);
            var placed=Arc(heel,seat,weight,Vector3.forward*.11f);
            var guide=new Vector3(.036f,1.56f-sailor.Lowered,.25f);
            var cant=Quaternion.FromToRotation(guide-heel,guide-placed);
            if(stow>0) cant=Quaternion.Euler(2.5f*stow,0,-stow)*cant;
            return new Pose(placed-cant*heel,cant);
        }

        void Reload(float t,bool longArm,float settle)
        {
            bool active=t>0;
            handPivot.gameObject.SetActive(longArm || active);
            bool carrying=t>=.14f && t<.486f;
            if(carrying && !paper)
            {
                paperMesh=CartridgeMesh();
                paper=MakeCartridge(root,paperMesh,finish);
            }
            if(paper) paper.gameObject.SetActive(carrying);
            if(!active)
            {
                if(support && !firstPerson) support.SetPositionAndRotation(root.position,root.rotation);
                handPivot.SetPositionAndRotation(root.position,root.rotation);
                rammer.SetPositionAndRotation(root.TransformPoint(rodTip),root.rotation);
                return;
            }

            var offset=firstPerson ? Vector3.zero : new Vector3(0,1.49f-sailor.Lowered,.015f);
            if(Stowing)
            {
                // A cancellation stops the clock and sounds immediately.
                // Carry the unfinished grip and its hardware down together
                // instead of jumping to the ready pose for one frame.
                offset=new Vector3(.127f,longArm ? -1.24f : -.87f,-.067f)*Ease(1-draw,0,.96f);
            }
            Present(t,longArm,offset,settle);
            bool seating=!firstPerson && sailor.Wardrobe.Motion && longArm && butt && t>.348f && t<.917f;
            var deck=seating ? SeatOnDeck(t) : Pose.identity;
            Vector3 OnDeck(Vector3 p)=>deck.position+deck.rotation*p;
            Vector3 At(Vector3 p)=>root.localPosition+root.localRotation*p;
            float side=longArm ? 1 : -1;
            var outward=side*Vector3.right;
            var bore=root.localRotation*Vector3.forward;
            var mouth=At(muzzle);
            var atPan=At(pan);
            var pocket=offset+new Vector3(.275f*side,-.492f,.182f);
            var palm=longArm ? Vector3.zero : new Vector3(0,.026f,.393f);
            var rest=longArm ? At(palm) : pocket;
            var working=longArm ? Quaternion.Euler(-70.73f,-13,0) : Quaternion.Euler(-90,13,-46.4f);
            var home=longArm ? root.localRotation : working;
            // Keep the musket hand on the jaws through the click, then
            // open the fingers on the way back under the trigger guard.
            float releaseLock=firstPerson && longArm ? .965f : .963f;
            float reach=Ease(t,.009f,.059f)*(1-Ease(t,releaseLock,1));
            float back=Ease(t,.054f,.093f)+Ease(t,.922f,.966f);
            Vector3 Hardware(float x,float y,float z)=>At(model.localPosition+model.localScale.x*new Vector3(x,y,z));
            var cockPoint=Hardware(.033f,.114f,.084f-.021f*back)+outward*.009f-Vector3.up*.01f;
            if(longArm)
            {
                var hinge=new Vector3(.03f,.015f,.071f);
                float fall=Mathf.Lerp(1,.48f,Mathf.Min(1,back))*(1-Mathf.Clamp01(back-1));
                var jaws=Quaternion.AngleAxis(Mathf.Lerp(-12,23,fall),Vector3.right)*new Vector3(-.002f,.059f,.006f);
                cockPoint=At(hinge+jaws)+new Vector3(.011f,.003f,.004f);
            }
            // The Blender pose origin is the centre of the held cylinder.
            var tool=CartridgeCentre(longArm);
            palm=Vector3.Lerp(palm,tool,reach);
            var lockPose=Quaternion.Euler(18,side*8,side*10)*working;
            if(firstPerson) WorkLock(t,longArm,out cockPoint,out lockPose);
            var hand=Arc(rest,cockPoint,reach,outward*.065f+Vector3.up*.046f);
            var pose=Quaternion.Slerp(home,lockPose,reach);
            // Seat the fingers on the moving jaws before the .941 cock cue.
            float takeLock=firstPerson ? Ease(t,.925f,.94f) : Ease(t,.93f,.952f);
            float pinch=Ease(t,.031f,.063f)*(1-Ease(t,.092f,.12f))+Ease(t,.12f,.146f)*(1-Ease(t,.467f,.49f))
                +takeLock*(1-Ease(t,releaseLock,.987f));
            float lockCurl=firstPerson ? (longArm ? .7f : .5f) : .52f;
            float wrap=lockCurl*pinch*(1-Ease(t,.093f,.119f)+Ease(t,.924f,.939f));
            pinch-=wrap;
            if(firstPerson && t>=.12f && t<.489f)
            {
                // Catch the wider paper cylinder between the finger pads.
                float paperGrip=Ease(t,.12f,.14f)*(1-Ease(t,.465f,.489f));
                pinch*=1-.28f*paperGrip;
                palm+=Quaternion.Inverse(Upright(longArm))*new Vector3(-.001f*side,0,.0058f)*paperGrip;
            }
            if(t<ReloadBeat.Grip)
            {
                float take=Ease(t,.092f,.14f);
                var taking=RodPose(pocket,Vector3.down,longArm,0);
                var pouch=firstPerson ? pocket+Vector3.up*.021f : pocket;
                hand=Arc(hand,pouch,take,outward*.083f+Vector3.forward*.055f);
                if(firstPerson && longArm && take>0 && take<1)
                {
                    // The live lock-to-pouch turn passes through 180 degrees
                    // as the barrel dips. Keep the thumb on one continuous arc
                    // via the halfway pose, without moving the grasp centre.
                    var via=Quaternion.Euler(-6,-100,117);
                    var startTurn=Quaternion.Slerp(pose,via,take);
                    var finishTurn=Quaternion.Slerp(via,taking,take);
                    pose=Quaternion.Slerp(startTurn,finishTurn,take);
                }
                else pose=Quaternion.Slerp(pose,taking,take);
            }
            // Carry the packet by its middle. The tear is a quick pull away
            // from the face. Pivot about the pinch through the turn, keeping
            // the end over the pan until the fingers sweep the cover shut.
            if(t>=.14f && t<ReloadBeat.Grip)
            {
                float bite=Ease(t,.141f,.181f);
                float rip=Ease(t,.184f,.202f);
                float lower=Ease(t,.205f,ReloadBeat.Prime);
                float shut=Ease(t,ReloadBeat.Primed,.288f);
                float lift=Ease(t,.301f,ReloadBeat.Charge);
                float stuff=Ease(t,ReloadBeat.Charged,.484f);
                float twist=Ease(t,.196f,.227f);
                var nearFace=offset+new Vector3(side*(firstPerson ? .064f : .023f),
                    firstPerson ? -.079f : -.043f,firstPerson ? .17f : .199f);
                var pull=nearFace+(outward*.056f-Vector3.up*.039f+Vector3.forward*.036f)*rip;
                var centre=Arc(pocket,pull-Vector3.up*.05f,bite,outward*.043f+Vector3.forward*.065f);
                var axis=Quaternion.AngleAxis(-side*23*twist,Vector3.forward)*
                    Quaternion.AngleAxis(180*(twist-1),Vector3.right)*Vector3.up;
                float overPan=firstPerson && !longArm ? .051f : .043f;
                var tip=Arc(centre-axis*.05f,atPan+Vector3.up*overPan,lower,outward*.034f);
                // Rock the torn end back up before the cast. The elbow leads,
                // leaving the barrel in view between the arms.
                float tipBack=Ease(t,.264f,.305f)-Ease(t,.328f,.389f);
                axis=Quaternion.AngleAxis(-side*(longArm ? 6 : 36)*tipBack,Vector3.forward)*axis;
                var lid=Hardware(.033f,longArm ? .070f : .111f,.154f-.033f*Ease(t,.277f,.305f));
                tip=Vector3.Lerp(tip,lid+outward*(longArm ? .049f : .029f)+Vector3.up*.012f,shut);
                var pour=(Vector3.up+outward*.19f-Vector3.forward*.13f).normalized;
                axis=Vector3.Slerp(axis,pour,lift);
                axis=Vector3.Slerp(axis,bore,Ease(t,.43f,.455f));
                var charge=mouth+Vector3.Lerp(Vector3.up*.061f,-bore*.087f,stuff);
                var sweep=outward*(longArm ? .163f : .086f)+Vector3.up*.091f-Vector3.forward*.031f;
                tip=Arc(tip,charge,lift,sweep);
                // Let the last fold slide through the pads as it disappears.
                var pinchPoint=tip+axis*Mathf.Lerp(.05f,.118f,stuff);
                var toward=RodPose(pinchPoint,axis,longArm,0);
                if(twist>=1) pose=toward;
                else
                {
                    // Turn the torn end through the closed pads. Swivelling
                    // the wrist independently sweeps the paper through the
                    // thumb. Both endpoints below have the same live axis.
                    Quaternion Turn(float u)=>Quaternion.AngleAxis(-side*23*u,Vector3.forward)*
                        Quaternion.AngleAxis(180*u,Vector3.right);
                    var swing=Turn(twist);
                    var over=Turn(1);
                    var take=swing*RodPose(pinchPoint,Vector3.down,longArm,0);
                    var give=swing*Quaternion.Inverse(over)*RodPose(pinchPoint,over*Vector3.down,longArm,0);
                    pose=Quaternion.Slerp(take,give,twist);
                }
                // Present the lip to the teeth and keep the knuckles below
                // the nose as the torn paper comes down to the pan.
                if(!firstPerson && t<.241f)
                {
                    float Pulse(float a,float b,float c,float d)=>Ease(t,a,b)*(1-Ease(t,c,d));
                    float w=Pulse(.143f,.179f,.19f,.218f);
                    float advance=Pulse(.141f,.180f,.206f,.233f);
                    var toLip=longArm ? new Vector3(.016f,-.032f,.073f) : new Vector3(-.021f,-.030f,.0635f);
                    var tilt=Quaternion.AngleAxis((longArm ? 35 : -31)*w,Vector3.forward)*
                        Quaternion.AngleAxis((longArm ? -82 : -76)*w,Vector3.right);
                    var swivel=Quaternion.AngleAxis((longArm ? -46 : 35)*w,axis);
                    pose=tilt*swivel*pose;
                    tip+=toLip*advance;
                    if(longArm) tip+=new Vector3(.022f,-.007f,.011f)*Pulse(.203f,.223f,.231f,.241f);
                    axis=tilt*axis;
                    float take=.018f*Pulse(.144f,.17f,.19f,.221f)+.014f*Pulse(.212f,.223f,.228f,.239f);
                    pinchPoint=tip+axis*(.05f+take);
                }
                var grasp=pinchPoint-pose*(Quaternion.Inverse(Upright(longArm))*Vector3.up*.021f);
                hand=firstPerson ? grasp+bore*(.055f*Ease(t,.455f,.484f))
                    : Vector3.Lerp(pocket,grasp,Ease(t,.14f,.15f));
                if(carrying)
                {
                    paper.SetPositionAndRotation(root.parent.TransformPoint(tip),
                        root.parent.rotation*Quaternion.FromToRotation(Vector3.up,axis));
                    paper.localScale=new Vector3(1,1.12f-.12f*rip,1);
                    bool prime=t>=ReloadBeat.Prime && t<=ReloadBeat.Primed;
                    if(effects && (prime || t>=ReloadBeat.Charge && t<=ReloadBeat.Charged))
                    {
                        float start=prime ? ReloadBeat.Prime : ReloadBeat.Charge;
                        float stop=prime ? ReloadBeat.Primed : ReloadBeat.Charged;
                        float duration=DeckSession.ReloadTime(shown);
                        var source=seating ? root.parent.TransformPoint(OnDeck(tip)) : paper.position;
                        var destination=root.parent.TransformPoint(OnDeck(prime ? atPan : mouth));
                        effects.Pour(eyes.transform,source,destination,prime,(t-start)*duration,(stop-start)*duration);
                    }
                }
            }

            float closed=0,slide=0,elbowLift=0;
            float rodArc=1,rodOpen=0,rodPinch=0;
            if(t>=.476f && t<=.948f)
            {
                var (head,turn,hold,roll,sliding)=RodMotion(t,longArm,outward,Vector3.forward,bore,mouth,At(rodTip),
                    (rodTip.z-model.localPosition.z)/model.localScale.x,model.localScale.x,!firstPerson);
                var axis=turn*bore;
                rammer.SetPositionAndRotation(root.parent.TransformPoint(head),root.parent.rotation*turn*root.localRotation);
                float atLock=firstPerson ? .94f : .948f;
                float grab=Ease(t,.476f,ReloadBeat.Grip)*(1-Ease(t,ReloadBeat.Stowed,atLock));
                elbowLift=roll;
                float cap=firstPerson ? OnCap(longArm,t) : 0;
                if(firstPerson)
                {
                    // Walk the hand down the shank as it clears the first
                    // pipe. Leave enough space for the knuckles at the lip
                    // of the short pistol during both pressure strokes.
                    float along=Vector3.Dot(head-hold,axis);
                    along+=(longArm ? .026f : .019f)*(1-Ease(along,.042f,.119f));
                    if(!longArm) along+=.033f*(Ease(t,.678f,.722f)-Ease(t,.758f,.795f));
                    else
                    {
                        float second=Ease(t,.55f,.568f)-Ease(t,.571f,.59f)
                            +Ease(t,.863f,.88f)-Ease(t,.882f,.896f);
                        along-=.119f*second;
                        if(t>=ReloadBeat.Ram && t<=ReloadBeat.Lifted)
                        {
                            // Start slipping the shaft through the hand just
                            // before the index would reach the muzzle.
                            float lip=Vector3.Dot(head-mouth,bore)+along;
                            float room=Mathf.Max(0,.095f-lip);
                            along+=room*room/.15f;
                        }
                    }
                    hold=head-axis*Mathf.Lerp(along,longArm ? .017f : .0158f,cap);
                }
                var wrist=RodPose(hold,axis,longArm,roll);
                if(!firstPerson && sailor.Wardrobe.Motion)
                {
                    DeckRod(t,longArm,bore,mouth,head,ref hold,ref wrist,ref rodArc,ref rodOpen,ref rodPinch);
                    // The knuckles can arc around the cap as the palm rotates.
                    // The grasp centre itself slides only along the moving rod.
                    hold=head+axis*Mathf.Min(0,Vector3.Dot(hold-head,axis));
                }
                if(cap>0)
                {
                    var orient=Quaternion.AngleAxis(longArm ? -111 : 74,Vector3.forward)
                        *Quaternion.LookRotation(Vector3.down,Vector3.forward);
                    wrist=Quaternion.Slerp(wrist,root.localRotation*orient*Upright(longArm),cap);
                }
                if(firstPerson && longArm && t>ReloadBeat.Stowed)
                {
                    // A single sweep from the newly seated rod to the lock.
                    // Both endpoints remain on their original moving sockets.
                    hand=Arc(hand,hold,grab,new Vector3(.12f,.15f,-.15f));
                }
                else if(longArm && t>ReloadBeat.Stowed)
                {
                    var ready=offset+new Vector3(.19f,-.118f,.31f);
                    var target=Vector3.Lerp(ready,hand,Ease(t,.931f,atLock));
                    hand=Arc(target,hold,grab,new Vector3(.136f,.04f,-.10f));
                }
                else if(firstPerson && t>ReloadBeat.Stowed)
                {
                    // Pull off to the left of the barrel first, then cross
                    // above the lock as the pistol rolls back into the palm.
                    var away=Vector3.Lerp(new(-.145f,.15f,-.02f),new(-.138f,-.102f,.093f),grab);
                    hand=Arc(hand,hold,grab,root.localRotation*away);
                }
                else hand=Arc(hand,hold,grab,outward*.053f+Vector3.up*.037f);
                pose=Quaternion.Slerp(pose,wrist,grab);
                closed=Ease(t,.489f,ReloadBeat.Grip)*(1-Ease(t,ReloadBeat.Stowed,firstPerson ? .928f : .932f));
                slide=sliding;
                palm=Vector3.Lerp(palm,LoaderCentre(longArm,cap,out float pinched,out float curled),closed);
                wrap=Mathf.Lerp(wrap,curled,closed);
                pinch=Mathf.Lerp(pinch,pinched,closed);
            }
            else rammer.SetPositionAndRotation(root.TransformPoint(rodTip),root.rotation);
            var shape=new Vector4(1-pinch-wrap,pinch,wrap,0)*reach;
            if(firstPerson && longArm && reach<1)
            {
                // Unfold under the stock and withdraw the trigger finger
                // before lifting. Reverse the same path to take the weight.
                float phase=Mathf.Min(t/.059f,(1-t)/(1-releaseLock));
                float across=Ease(phase,.29f,.62f);
                float outboard=Ease(phase,.53f,.79f);
                hand=Vector3.Lerp(At(Vector3.right*(.094f*across)),hand,outboard);
                pose=Quaternion.Slerp(root.localRotation,pose,outboard);
                palm*=outboard;
                shape*=outboard;
                shape.w=Ease(phase,0,.33f)*(1-outboard);
                // Switch to the relaxed open hand once the index clears
                // the guard. Rotate about the wrist as that key rolls the
                // palm over. The elbow should not turn with the knuckles.
                float open=Ease(phase,.333f,.573f)*(1-Ease(phase,.573f,.93f));
                var wrist=WristPoint(true)-palm;
                var swivel=Quaternion.AngleAxis(-57*open,Vector3.right);
                hand+=pose*(wrist-swivel*wrist);
                pose*=swivel;
                shape=Vector4.Lerp(shape,new Vector4(1,0,0,0),open);
            }
            // Slip the torn end through the fingers at the bore. Roll
            // around the paper, clear of the socket and pan cover.
            if(!firstPerson && t>.2f && t<ReloadBeat.Grip)
            {
                float Pulse(float a,float b,float c,float d)=>Ease(t,a,b)*(1-Ease(t,c,d));
                var mount=Upright(longArm);
                var grip=pose*Quaternion.Inverse(mount);
                float spin;
                if(longArm)
                {
                    spin=46*Pulse(.318f,.377f,.48f,.495f)+6*Pulse(.355f,.374f,.378f,.392f)
                        -12*Pulse(.213f,.237f,.269f,.292f);
                    hand+=bore*(.060f*Pulse(.458f,.475f,.483f,.497f));
                }
                else
                {
                    spin=-8*Pulse(.211f,.235f,.28f,.311f)-28*Pulse(.476f,.494f,.502f,.507f);
                    hand+=grip*Vector3.up*(.012f*Pulse(.20f,.231f,.285f,.304f));
                    hand+=bore*(.051f*Pulse(.456f,.472f,.482f,.494f));
                    hand+=root.localRotation*new Vector3(-.012f,-.017f,0)*Pulse(.481f,.496f,.499f,.507f);
                }
                pose=grip*Quaternion.AngleAxis(spin,Vector3.up)*mount;
            }
            handPivot.SetPositionAndRotation(root.parent.TransformPoint(hand-pose*palm),root.parent.rotation*pose);
            // The paper, rammer, fore-end and working hand share this root.
            if(seating) root.SetLocalPositionAndRotation(OnDeck(root.localPosition),deck.rotation*root.localRotation);
            if(firstPerson) Grip(shape,reach,longArm,closed,slide,elbowLift,palm,t);
            else
            {
                toolCentre=palm;
                reachTool=reach;
                releaseTool=.74f*(1-pinch-wrap)+.12f*pinch+.085f*slide;
                releaseTool=Mathf.Lerp(releaseTool,releaseTool*rodArc+rodOpen,closed);
                pinchTool=Mathf.Lerp(pinch,pinch*rodArc+rodPinch,closed);
            }
        }

        // Let the thumb and forefinger take the cap beside the socket
        // before wrapping the fingers onto the free shaft. Keep the rod
        // itself on the shared pressure, transfer and return clock.
        void DeckRod(float t,bool longArm,Vector3 bore,Vector3 mouth,Vector3 head,
            ref Vector3 hold,ref Quaternion wrist,ref float rodArc,ref float rodOpen,ref float rodPinch)
        {
            if(t>=ReloadBeat.Ram && t<=ReloadBeat.Lifted)
            {
                // Feed the shaft through the fist on the return, leaving
                // room for the working elbow to clear the cheek.
                if(longArm) hold-=bore*(.12f*(Ease(t,.68f,.697f)-Ease(t,.781f,.801f)));
                float gap=Vector3.Dot(hold-mouth,bore);
                hold+=bore*Mathf.Max(0,.057f-gap);
            }
            if(t<=ReloadBeat.Clear || t>=ReloadBeat.Return)
            {
                var stock=root.localRotation;
                var track=root.localPosition+stock*rodTip;
                float advance=Vector3.Dot(head-track,bore);
                float w=longArm ? Ease(advance,.008f,.451f) : Ease(advance,.065f,.118f);
                var s=longArm ? 1f : -1f;
                var steep=Quaternion.AngleAxis(-176,Vector3.forward);
                var upright=Upright(longArm);
                var straight=Quaternion.AngleAxis(90,Vector3.right);
                if(w<1)
                {
                    // The shorter watch rod crosses this blend during
                    // its second slide. Let the same clearance die away
                    // before closing onto the cap beside the socket.
                    if(longArm && issue)
                    {
                        float gap=Vector3.Dot(hold-track,bore);
                        hold+=bore*(Mathf.Max(0,.167f-gap)*Ease(advance,.370f,.483f));
                    }
                    var across=longArm ? steep : Quaternion.Inverse(stock)*wrist
                        *Quaternion.Inverse(upright)*Quaternion.Inverse(straight);
                    var spin=Quaternion.Slerp(Quaternion.AngleAxis(-68*s,Vector3.forward),across,w);
                    var grip=Quaternion.AngleAxis(35,Vector3.right)*Quaternion.AngleAxis(-2*s,Vector3.up);
                    float arch=4*w*(1-w), blend=2*w-1;
                    float axial=Vector3.Dot(hold-head,bore);
                    var local=new Vector3(
                        s*(.03484f*(1-w)+arch*(-.0035f-.001f*blend)),
                        -.02055f*(1-w)+arch*(-.005f+.0055f*blend),
                        Mathf.Lerp(-.0105f,axial,w)+arch*(.005f-.0095f*blend));
                    hold=head+stock*(spin*local);
                    wrist=stock*spin*Quaternion.Slerp(grip,straight,w)*upright;
                    rodArc=w;
                    rodOpen=Mathf.Clamp01(.13f*(1-w)+arch*(.135f-.06f*blend));
                    rodPinch=Mathf.Clamp01(.72f*(1-w)-arch*.0075f*blend);
                }
                else if(longArm)
                {
                    float gap=Vector3.Dot(hold-track,bore);
                    hold+=bore*(Mathf.Max(0,.167f-gap)*Ease(advance,.370f,.483f));
                    var secondary=Quaternion.AngleAxis(189,Vector3.forward);
                    wrist=Quaternion.Slerp(wrist,stock*secondary*straight*upright,1-Ease(gap,.212f,.342f));
                    wrist=Quaternion.Slerp(wrist,stock*steep*straight*upright,1-Ease(advance,.451f,.518f));
                }
            }
        }

        // Sample the rendered hand and rod independently in the gameplay drill.
        internal bool CheckGrip(out float offset,out float angle,out Quaternion orientation)
        {
            orientation=handPivot.rotation;
            offset=angle=0;
            float phase=reloadPose/DeckSession.ReloadTime(shown);
            if(phase<ReloadBeat.Grip || phase>ReloadBeat.Stowed) return false;
            var centre=handPivot.TransformPoint(LoaderCentre(usingRight,firstPerson ? OnCap(usingRight,phase) : 0,out _,out _));
            var up=handPivot.TransformDirection(Quaternion.Inverse(Upright(usingRight))*Vector3.up);
            var axis=rammer.forward;
            offset=Vector3.ProjectOnPlane(centre-rammer.position,axis).magnitude;
            angle=Vector3.Angle(axis,up);
            return true;
        }

        // Rolled rag paper, a tied waist around the ball and a dark torn lip.
        internal static Mesh CartridgeMesh()
        {
            const int sides=24;
            float[] y={.005f,.004f,0,0,.006f,.014f,.058f,.065f,.067f,.068f,.069f,.071f,.079f,.085f,.086f};
            float[] r={0,.007f,.0083f,.0095f,.0096f,.0096f,.0097f,.0097f,.0071f,.008f,.0073f,.0091f,.0093f,.005f,0};
            var points=new Vector3[y.Length*sides];
            var colors=new Color[points.Length];
            var tris=new int[(y.Length-1)*sides*6];
            int k=0;
            for(int j=0;j<y.Length;j++)
                for(int i=0;i<sides;i++)
                {
                    int n=j*sides+i;
                    float a=2*Mathf.PI*i/sides;
                    float edge=j==2 || j==3 ? Mathf.Sin(i*18.37f)*.0019f+.0013f*Mathf.Sin(i*2.3f) : 0;
                    float seam=i==0 && j>=3 && j<=7 ? .00068f : 0;
                    var radius=r[j]+seam;
                    points[n]=new Vector3(radius*Mathf.Cos(a),y[j]+edge,radius*Mathf.Sin(a));
                    float tint=(seam>0 ? .63f : .97f)+.03f*Mathf.Sin(i*2.41f);
                    colors[n]=j<2 ? new Color(.046f,.031f,.018f,.04f) :
                        j>=8 && j<=10 ? new Color(.3f,.143f,.05f,.04f) :
                        new Color(tint*.91f,tint*.77f,tint*.51f,.04f);
                    if(j==0) continue;
                    int next=j*sides+(i+1)%sides;
                    tris[k++]=n-sides; tris[k++]=n; tris[k++]=next;
                    tris[k++]=n-sides; tris[k++]=next; tris[k++]=next-sides;
                }
            var mesh=new Mesh { name="Cartridge",vertices=points,colors=colors,triangles=tris };
            mesh.RecalculateNormals();
            return mesh;
        }

        internal static Transform MakeCartridge(Transform root,Mesh paperMesh,Material finish)
        {
            var paper=new GameObject("Paper cartridge").transform;
            paper.SetParent(root,false);
            paper.gameObject.AddComponent<MeshFilter>().sharedMesh=paperMesh;
            var renderer=paper.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=finish;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            return paper;
        }
    }
}
