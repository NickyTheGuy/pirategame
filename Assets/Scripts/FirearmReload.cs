using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame
{
    // Fractions of the authoritative reload, shared by the visible action and its sounds.
    internal static class ReloadBeat
    {
        internal const float Prime=.243f, Primed=.267f, Charge=.397f, Charged=.441f;
        internal const float Draw=.51f, Clear=.592f, Lip=.653f, Ram=.661f, Tamp=.751f;
        internal const float Lift=.758f, Lifted=.813f, Return=.861f, Stowed=.916f;
    }

    internal sealed partial class FirearmView
    {
        Transform handPivot, support, paper;
        MeshRenderer loadingHand,triggerHand;
        readonly MaterialPropertyBlock bend=new();
        readonly MaterialPropertyBlock finger=new();
        Mesh paperMesh;
        bool usingRight;
        float reloadPose, poseTime;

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

        Vector3 Shoulder(float side)=>firstPerson ? new(.228f*side,-.197f,-.057f) : new(.265f*side,1.263f,0);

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
            float cant=side*(34-6*Mathf.Sin(roll*Mathf.PI));
            return Quaternion.LookRotation(facing,axis)*Quaternion.AngleAxis(cant,Vector3.up)*Upright(right);
        }

        static Vector4 Rotation(Quaternion q)=>new(q.x,q.y,q.z,q.w);

        Vector3 Sleeve(MaterialPropertyBlock block,Transform joint,bool right,float amount,float closed=0,float lift=0,
            bool fixedGrip=false)
        {
            var wrist=joint.TransformPoint(WristPoint(right));
            var axis=joint.TransformDirection((right ? new Vector3(.66f,-.91f,-.8f) :
                new Vector3(-.14f,-1.09f,-.75f)).normalized);
            float side=right ? 1 : -1;
            var target=ElbowAt(root.parent.InverseTransformPoint(wrist),side,lift);
            var delta=root.parent.TransformPoint(target)-wrist;
            block.SetVector("_Wrist",new Vector4(wrist.x,wrist.y,wrist.z,amount));
            block.SetVector("_Forearm",axis);
            var skinAxis=axis;
            if(!fixedGrip && joint==handPivot)
            {
                var toolAxis=Vector3.Lerp(new(side*.38f,-.46f,-.8f),new(side*.5f,-.13f,-.85f),closed);
                var local=Quaternion.Inverse(Upright(right))*toolAxis.normalized;
                skinAxis=Vector3.Lerp(axis,joint.TransformDirection(local),amount).normalized;
            }
            // Keep the hand near neutral. Let the elbow take excess rotation
            // instead of folding the wrist back on itself at full extension.
            var free=!fixedGrip && joint==handPivot;
            float limit=free ? Mathf.Lerp(36,29,closed) : 79;
            var line=Vector3.RotateTowards(skinAxis,delta.normalized,Mathf.Deg2Rad*limit*amount,0);
            var bendWrist=Quaternion.FromToRotation(skinAxis,line);
            block.SetVector("_SkinAxis",skinAxis);
            block.SetVector("_SkinRotation",Rotation(bendWrist));
            block.SetVector("_CuffRotation",Rotation(bendWrist*Quaternion.FromToRotation(axis,skinAxis)));
            var elbow=wrist+line*Mathf.Clamp(delta.magnitude,.265f,.355f);
            var upper=root.parent.TransformPoint(Shoulder(side))-elbow;
            block.SetVector("_Elbow",new Vector4(elbow.x,elbow.y,elbow.z,firstPerson ? .305f : .248f));
            block.SetVector("_UpperRotation",Rotation(Quaternion.FromToRotation(line,upper)));
            return elbow;
        }

        void Grip(float pinch,float wrap,float reach,bool longArm,float closed,float slide,float lift)
        {
            bend.Clear();
            bend.SetVector("_Pose",new Vector3(1-pinch-wrap,pinch,wrap)*reach);
            if(closed>0)
            {
                var centre=handPivot.TransformPoint(RodCentre(longArm));
                var shaft=handPivot.TransformDirection(Quaternion.Inverse(Upright(longArm))*Vector3.up);
                bend.SetVector("_RodCentre",new Vector4(centre.x,centre.y,centre.z,closed));
                bend.SetVector("_RodAxis",new Vector4(shaft.x,shaft.y,shaft.z,slide));
            }
            // The musket also uses a partial curl to work the lock. Match
            // the wrist plane to that shape so the skin stays in the cuff.
            elbow=Sleeve(bend,handPivot,longArm,reach,longArm ? wrap : closed,lift);
            loadingHand.SetPropertyBlock(bend);
            if(support)
            {
                brace.Clear();
                supportElbow=Sleeve(brace,support,false,reach);
                supportingHand.SetPropertyBlock(brace);
            }
        }

        static Vector3 Arc(Vector3 from,Vector3 to,float t,Vector3 bow)
            => Vector3.Lerp(from,to,t)+bow*(4*t*(1-t));

        // Ramp into a nearly constant speed in the middle of the turnover.
        // Keep the hand, gun tilt and rod on the same angular clock.
        static float TurnFraction(float t)
        {
            const float ramp=.21f;
            float Spin(float start,float end)
            {
                float x=Mathf.InverseLerp(start,end,t);
                float a=Mathf.Min(x,1-x);
                float s=(a<ramp ? a*a/(2*ramp) : a-ramp*.5f)/(1-ramp);
                return x<.5f ? s : 1-s;
            }
            return Spin(ReloadBeat.Clear,ReloadBeat.Lip)-Spin(ReloadBeat.Lifted,ReloadBeat.Return);
        }

        static float LoadingWeight(float t)=>Ease(t,0,.074f)*(1-Ease(t,.947f,1));

        // Interpolate the point held in the hand, then solve the gun origin.
        // Sliding the supporting palm along the fore-end leaves its wrist free
        // to follow the barrel without copying the stock's twist.
        void Present(float t, bool longArm, Vector3 offset, float settle)
        {
            float show=LoadingWeight(t);
            float up=Ease(t,.291f,ReloadBeat.Charge)*(1-(longArm ? Ease(t,.894f,.955f) : Ease(t,.875f,.963f)));
            float seat=Ease(t,.69f,.727f)-Ease(t,.73f,.741f)+Ease(t,.742f,.751f)-Ease(t,.752f,.774f);
            // Keep the butt beside the firing shoulder. Across the opposite
            // shoulder the toe and trigger guard would enter the left sleeve.
            var lockPos=longArm ? new Vector3(-.036f,-.141f,.328f) : new Vector3(.16f,-.151f,.323f);
            var low=longArm ? Quaternion.Euler(-8,-16,34) : Quaternion.Euler(-6,-33,55);
            var high=longArm ? Quaternion.Euler(-89,9,137) : Quaternion.Euler(-79,-14,-12);
            var mouth=longArm ? new Vector3(-.079f,-.048f,.433f) : new Vector3(.07f,-.069f,.405f);
            float dip=Ease(t,.495f,.535f)-Ease(t,.703f,.734f)+Ease(t,.75f,.785f)-Ease(t,.893f,.932f);
            float inverted=TurnFraction(t);
            high=Quaternion.AngleAxis(inverted*(longArm ? -8 : -12),Vector3.right)*high;
            mouth+=dip*(longArm ? new Vector3(-.004f,-.22f,.015f) : new Vector3(.014f,-.052f,.018f));
            mouth.y-=longArm ? .06f*(Ease(t,.55f,.592f)-Ease(t,.657f,.692f)
                +Ease(t,.797f,.813f)-Ease(t,.861f,.887f)) : 0;
            var tilt=Quaternion.FromToRotation(low*Vector3.forward,high*Vector3.forward);
            var lean=Quaternion.Slerp(Quaternion.identity,tilt,up)*low;
            var barrel=lean*Vector3.forward;
            float roll=Vector3.SignedAngle(tilt*low*Vector3.up,high*Vector3.up,high*Vector3.forward);
            var rot=Quaternion.AngleAxis(roll*up,barrel)*lean;
            var arc=longArm ? new Vector3(-.048f,.146f,.018f) : new Vector3(.044f,.078f,.027f);
            var tip=Arc(lockPos+low*muzzle,mouth,up,arc);
            var origin=tip-rot*muzzle+offset+new Vector3(.004f*Mathf.Sin(26*t),
                settle-.012f*seat,.006f*Mathf.Sin(17*t));
            root.localPosition=Vector3.Lerp(root.localPosition,origin,show);
            root.localRotation=Quaternion.Slerp(root.localRotation,rot,show);
            if(support)
            {
                var palm=new Vector3(0,.026f,.393f);
                // Leave room between the supporting thumb and the rod cap.
                float slide=(muzzle.z-.655f)*up*show;
                // Bring the support wrist to the sailor's left as the stock
                // goes vertical. The palm can rotate about the fore-end
                // without pushing the elbow across the chest.
                var palmUp=Vector3.ProjectOnPlane(new Vector3(1,0,.05f),high*Vector3.forward);
                float handRoll=Vector3.SignedAngle(tilt*low*Vector3.up,palmUp,high*Vector3.forward);
                float cradle=Mathf.Lerp(-34,handRoll,up);
                var turn=Quaternion.AngleAxis((cradle-roll*up)*show,Vector3.forward);
                support.SetPositionAndRotation(root.TransformPoint(palm+Vector3.forward*slide-turn*palm),
                    root.rotation*turn);
            }
        }

        // Work in the holder's frame so the same shaft and grip travel
        // through the player's hands and the full-body watch animation.
        internal static (Vector3 head,Quaternion turn,Vector3 hold,float roll,float slide) RodMotion(
            float t,bool longArm,Vector3 outward,Vector3 forward,Vector3 bore,Vector3 mouth,Vector3 track,float tipZ,
            float scale=1)
        {
            // Two pulls on the long rod. Relax the outer fingers only
            // while the shaft rests in its pipes or the bore.
            float Stroke(float a,float b)
                => longArm ? .49f*Ease(t,a,Mathf.Lerp(a,b,.372f))+.51f*Ease(t,Mathf.Lerp(a,b,.628f),b)
                           : Ease(t,a,b);
            float Slip(float a,float b)=>Ease(t,Mathf.Lerp(a,b,.372f),Mathf.Lerp(a,b,.628f));
            float draw=Stroke(ReloadBeat.Draw,ReloadBeat.Clear)-Stroke(ReloadBeat.Return,ReloadBeat.Stowed);
            float roll=TurnFraction(t);
            float seat=Stroke(ReloadBeat.Ram,.727f)-Stroke(ReloadBeat.Lift,ReloadBeat.Lifted);
            float tamp=Ease(t,.729f,.74f)-Ease(t,.741f,ReloadBeat.Tamp);
            float length=scale*(tipZ-(longArm ? .194f : .183f));
            float half=.5f*length;
            var across=Vector3.ProjectOnPlane(outward+forward*.48f,bore).normalized;
            var turn=Quaternion.AngleAxis(roll*180,Vector3.Cross(bore,across));
            var axis=turn*bore;
            var drawn=track+bore*(draw*(Vector3.Dot(mouth-track,bore)+length+.035f)-half);
            // Sweep clear of the bayonet before bringing the cap to the lip.
            var centre=Arc(drawn,mouth+bore*(half+.002f),roll,across*.135f-forward*.045f);
            var head=centre+axis*half-bore*((length-.088f)*seat-.038f*tamp);
            float regrip=Slip(ReloadBeat.Draw,ReloadBeat.Clear)-Slip(ReloadBeat.Return,ReloadBeat.Stowed);
            float drive=Slip(ReloadBeat.Ram,.727f)-Slip(ReloadBeat.Lift,ReloadBeat.Lifted);
            if(!longArm)
            {
                // Walk the shorter rod through the grip either side of
                // the turn so the hand stays at its balance point in air.
                regrip=Ease(t,.568f,ReloadBeat.Clear)-Ease(t,ReloadBeat.Return,.884f);
                drive=Ease(t,.644f,.668f)-Ease(t,.792f,ReloadBeat.Lifted);
            }
            float along=Mathf.Lerp(.042f,half,regrip)+(half-.044f)*drive;
            var hold=head-axis*along;
            return (head,turn,hold,roll,Mathf.Sin(Mathf.PI*regrip)+Mathf.Sin(Mathf.PI*drive));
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
                if(firstPerson && loadingHand.HasPropertyBlock()) loadingHand.SetPropertyBlock(null);
                if(support)
                {
                    if(firstPerson && supportingHand.HasPropertyBlock()) supportingHand.SetPropertyBlock(null);
                    support.SetPositionAndRotation(root.position,root.rotation);
                }
                handPivot.SetPositionAndRotation(root.position,root.rotation);
                rammer.SetPositionAndRotation(root.TransformPoint(rodTip),root.rotation);
                return;
            }

            var offset=firstPerson ? Vector3.zero : new Vector3(0,1.49f-sailor.Lowered,.015f);
            Present(t,longArm,offset,settle);
            Vector3 At(Vector3 p)=>root.localPosition+root.localRotation*p;
            float side=longArm ? 1 : -1;
            var outward=side*Vector3.right;
            var bore=root.localRotation*Vector3.forward;
            var mouth=At(muzzle);
            var atPan=At(pan);
            var pocket=offset+new Vector3(.31f*side,-.44f,.249f);
            var palm=longArm ? Vector3.zero : new Vector3(0,.026f,.393f);
            var rest=longArm ? At(palm) : pocket;
            var working=longArm ? Quaternion.Euler(-70.73f,-13,0) : Quaternion.Euler(-90,13,-46.4f);
            var home=longArm ? root.localRotation : working;
            float reach=Ease(t,.009f,.059f)*(1-Ease(t,.963f,1));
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
            var tool=longArm ? new Vector3(.004f,-.0697f,-.0189f) : new Vector3(.02343f,-.033f,.367f);
            palm=Vector3.Lerp(palm,tool,reach);
            var lockPose=Quaternion.Euler(18,side*8,side*10)*working;
            var hand=Arc(rest,cockPoint,reach,outward*.045f+Vector3.up*.033f);
            var pose=Quaternion.Slerp(home,lockPose,reach);
            float pinch=Ease(t,.031f,.063f)*(1-Ease(t,.092f,.12f))+Ease(t,.12f,.146f)*(1-Ease(t,.467f,.49f))
                +Ease(t,.93f,.952f)*(1-Ease(t,.963f,.987f));
            float wrap=.52f*pinch*(1-Ease(t,.093f,.119f)+Ease(t,.924f,.939f));
            pinch-=wrap;
            if(t<.5f)
            {
                float take=Ease(t,.095f,.141f);
                hand=Arc(hand,pocket,take,outward*.068f);
                pose=Quaternion.Slerp(pose,working,take);
            }
            // The cartridge travels from the pocket to the mouth, to the pan,
            // then in a separate arc to the muzzle. Keep the fingers on it.
            if(t>=.141f && t<.51f)
            {
                float bite=Ease(t,.143f,.187f);
                float rip=Ease(t,.188f,.204f);
                float lower=Ease(t,.208f,ReloadBeat.Prime);
                float shut=Ease(t,ReloadBeat.Primed,.284f);
                float lift=Ease(t,.298f,ReloadBeat.Charge);
                float stuff=Ease(t,ReloadBeat.Charged,.486f);
                var nearFace=offset+new Vector3(side*.069f,firstPerson ? -.098f : -.028f,firstPerson ? .144f : .245f);
                var tip=Arc(pocket+Vector3.up*.057f,nearFace,bite,outward*.049f);
                tip+=(outward*.039f-Vector3.up*.017f)*rip;
                float turnPaper=Ease(t,.191f,.218f);
                // Roll the torn cartridge over the thumb and index pads.
                // The long end sweeps away from the camera.
                var axis=Quaternion.AngleAxis(-side*20*turnPaper,Vector3.forward)*
                    Quaternion.AngleAxis(180*(turnPaper-1),Vector3.right)*Vector3.up;
                tip=Arc(tip,atPan+Vector3.up*.047f,lower,outward*.044f);
                var lid=Hardware(.033f,longArm ? .070f : .111f,.154f-.033f*Ease(t,.277f,.305f));
                tip=Vector3.Lerp(tip,lid+outward*.037f,shut);
                var pourAxis=(Vector3.up+outward*.136f-Vector3.forward*.12f).normalized;
                axis=Vector3.Slerp(axis,pourAxis,lift);
                axis=Vector3.Slerp(axis,bore,Ease(t,.428f,.455f));
                var charge=mouth+Vector3.Lerp(Vector3.up*.067f,-bore*.084f,stuff);
                tip=Arc(tip,charge,lift,outward*.09f+Vector3.up*.07f);
                if(longArm) tip+=new Vector3(.073f,.032f,-.032f)*(4*lift*(1-lift));
                var pinchPoint=tip+axis*Mathf.Lerp(.051f,.119f,stuff);
                var toward=RodPose(pinchPoint,axis,longArm,0);
                pose=Quaternion.Slerp(working,toward,Ease(t,.202f,.237f));
                var pinchGrip=pinchPoint-pose*(Quaternion.Inverse(Upright(longArm))*Vector3.up*.021f);
                hand=Vector3.Lerp(pocket,pinchGrip,Ease(t,.141f,.151f));
                if(carrying)
                {
                    paper.SetPositionAndRotation(root.parent.TransformPoint(tip),
                        root.parent.rotation*Quaternion.FromToRotation(Vector3.up,axis));
                    paper.localScale=new Vector3(1,1.12f-.12f*rip,1);
                    bool prime=t>=ReloadBeat.Prime && t<=ReloadBeat.Primed;
                    if(prime || t>=ReloadBeat.Charge && t<=ReloadBeat.Charged)
                    {
                        float start=prime ? ReloadBeat.Prime : ReloadBeat.Charge;
                        float stop=prime ? ReloadBeat.Primed : ReloadBeat.Charged;
                        float duration=DeckSession.ReloadTime(shown);
                        effects.Pour(eyes.transform,paper.position,root.parent.TransformPoint(prime ? atPan : mouth),
                            prime,(t-start)*duration,(stop-start)*duration);
                    }
                }
            }

            float closed=0,slide=0,elbowLift=0;
            if(t>=.476f && t<=.948f)
            {
                var (head,turn,hold,roll,sliding)=RodMotion(t,longArm,outward,Vector3.forward,bore,mouth,At(rodTip),
                    (rodTip.z-model.localPosition.z)/model.localScale.x,model.localScale.x);
                var axis=turn*bore;
                rammer.SetPositionAndRotation(root.parent.TransformPoint(head),root.parent.rotation*turn*root.localRotation);
                float grab=Ease(t,.476f,ReloadBeat.Draw)*(1-Ease(t,ReloadBeat.Stowed,.948f));
                elbowLift=roll;
                var wrist=RodPose(hold,axis,longArm,roll);
                if(longArm && t>ReloadBeat.Stowed)
                {
                    // Release to the right of the barrel before sweeping
                    // back to the lock. The support hand stays on the wood.
                    var ready=offset+new Vector3(.092f,-.083f,.364f);
                    var target=Vector3.Lerp(ready,hand,Ease(t,.931f,.948f));
                    hand=Arc(target,hold,grab,new Vector3(.136f,.04f,-.10f));
                }
                else hand=Arc(hand,hold,grab,outward*.053f+Vector3.up*.037f);
                pose=Quaternion.Slerp(pose,wrist,grab);
                closed=Ease(t,.491f,ReloadBeat.Draw)*(1-Ease(t,ReloadBeat.Stowed,.932f));
                slide=sliding;
                palm=Vector3.Lerp(palm,RodCentre(longArm),closed);
                wrap=Mathf.Lerp(wrap,1,closed);
                pinch*=1-closed;
            }
            else rammer.SetPositionAndRotation(root.TransformPoint(rodTip),root.rotation);
            handPivot.SetPositionAndRotation(root.parent.TransformPoint(hand-pose*palm),root.parent.rotation*pose);
            if(firstPerson) Grip(pinch,wrap,reach,longArm,closed,slide,elbowLift);
            else
            {
                toolCentre=palm;
                reachTool=reach;
                releaseTool=.52f*(1-pinch-wrap)+.14f*pinch+.18f*slide;
            }
        }

        // Sample the rendered hand and rod independently in the gameplay drill.
        internal bool CheckGrip(out float offset,out float angle,out Quaternion orientation)
        {
            orientation=handPivot.rotation;
            offset=angle=0;
            float phase=reloadPose/DeckSession.ReloadTime(shown);
            if(phase<ReloadBeat.Draw || phase>ReloadBeat.Stowed) return false;
            var centre=handPivot.TransformPoint(RodCentre(usingRight));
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
