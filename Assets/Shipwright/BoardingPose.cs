using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        Transform blade;
        static Material bladeSteel;
        internal Vector3 ThrowHand => GripPoint(handR,-1);
        internal Vector3 CastingHand => GripPoint(handL,1)+(pirate ? pirate.HookInset : Vector3.zero);
        internal Quaternion CastingAngle => HandFrame(1);
        internal const float HookGrip=.046f;
        internal Vector3 CastingSleeve => pirate && pirate.Motion && pirate.Motion.Id==40 ?
            pirate.CastingSleeve : Vector3.Lerp(lowerL ? lowerL.position : foreL.bone.position,
                handL.bone.position,lowerL ? .73f : .56f);
        internal Vector3? FleetRack;
        Transform upperL,lowerL,upperR,lowerR;

        // Keep the player's actual sleeves, wrist skinning and finger shapes.
        // Exclude the face and torso even when looking straight down to lift.
        internal Mesh FirstPersonArms()
        {
            var mesh=Object.Instantiate(body.sharedMesh);
            mesh.name="Captain's boarding arms";
            var weights=mesh.boneWeights;
            var bones=body.bones;
            var arm=System.Array.ConvertAll(bones,b=>b.name is "ArmL" or "ArmR" or
                "ForeL" or "ForeR" or "RollL" or "RollR" or "HandL" or "HandR");
            Transform SleeveBone(Joint joint)
            {
                int i=System.Array.IndexOf(bones,joint.bone);
                var proxy=new GameObject(joint.bone.name+" sleeve").transform;
                proxy.SetParent(Root,false);
                bones[i]=proxy;
                return proxy;
            }
            upperL=SleeveBone(armL);
            lowerL=SleeveBone(foreL);
            upperR=SleeveBone(armR);
            lowerR=SleeveBone(foreR);
            bool Sleeve(int v) => arm[weights[v].boneIndex0];
            // Drop the seam's residual chest influence on the cropped mesh.
            for(int i=0;i<weights.Length;i++)
                if(Sleeve(i) && weights[i].weight1>0 && !arm[weights[i].boneIndex1])
                    weights[i]=new BoneWeight { boneIndex0=weights[i].boneIndex0,weight0=1 };
            var kept=new System.Collections.Generic.List<int>();
            // Player.fbx places the sleeve on tile (2,1) of the hide
            // material. Put that fabric with the cuff on this copy only,
            // leaving its edging, buttons and the hand skin on their maps.
            var uv=mesh.uv;
            var cloth=new System.Collections.Generic.List<int>();
            var cuff=new bool[uv.Length];
            for(int i=0;i<mesh.subMeshCount;i++)
            {
                kept.Clear();
                var triangles=mesh.GetTriangles(i);
                for(int j=0;j<triangles.Length;j+=3)
                {
                    if(!Sleeve(triangles[j]) || !Sleeve(triangles[j+1]) || !Sleeve(triangles[j+2])) continue;
                    var tile=uv[triangles[j]];
                    bool linen=i==0 && tile.x>=.5f && tile.x<.75f && tile.y>=.25f && tile.y<.5f;
                    var dst=linen ? cloth : kept;
                    dst.Add(triangles[j]);
                    dst.Add(triangles[j+1]);
                    dst.Add(triangles[j+2]);
                }
                if(i==2)
                {
                    foreach(int v in kept) cuff[v]=true;
                    kept.AddRange(cloth);
                }
                mesh.SetTriangles(kept,i,false);
            }
            // The turnback is a strip on 24 spokes. Fold each successive
            // quarter onto the same panel so the two ends also meet.
            for(int v=0;v<uv.Length;v++)
                if(cuff[v] && Mathf.Repeat(uv[v].x,1)>.75f)
                {
                    int spoke=Mathf.RoundToInt((Mathf.Repeat(uv[v].x,1)-.759f)*24/.232f);
                    uv[v].x=.759f+.232f*Mathf.PingPong(spoke/6f,1);
                }
            foreach(int v in cloth) if(uv[v].x>=.5f) uv[v]-=new Vector2(.5f,.25f);
            mesh.uv=uv;
            // Finish filtering with the original arm indices before introducing
            // the camera-only wrist transforms.
            BindCameraWrists(mesh,bones,weights);
            mesh.UploadMeshData(true);
            body.sharedMesh=mesh;
            return mesh;
        }

        // The stabilized eye doesn't roll or fold with the character's spine.
        // Fit the upper sleeve to the bottom of that view without moving
        // the fingers off their contact points.
        internal void FrameSleeves(Transform eye,float spread=0,float haul=0,float brace=0,float lean=0)
        {
            void Fit(int side,Transform upper,Transform lower,Joint arm,Joint fore,Joint hand)
            {
                // During a heave the eye sits behind the braced torso. Carry
                // the shoulder forward with the sailor, leaving it offscreen.
                // A broad case tucked against the belt needs both shoulders
                // drawn slightly up and back to clear the upper corners.
                var shoulder=eye.TransformPoint(lean+side*(.235f+.036f*brace),
                    -.27f+.021f*brace,-.065f+.214f*haul-.056f*brace);
                var wrist=hand.bone.position;
                var toWrist=wrist-shoulder;
                // A loaded crate must clear both elbows around its corners.
                var elbowBias=eye.TransformDirection(side*(.62f+spread*.38f),-1+spread*1.14f+1.24f*haul,0);
                var bend=Vector3.ProjectOnPlane(elbowBias,toWrist).normalized;
                // A camera-space rum grip places the wrist directly.
                // Use the original sleeve length even when the wrist moves.
                var forearm=fore.bone.TransformVector(side>0 ? restHandL : restHandR);
                float amount=Mathf.Lerp(.76f,.26f,Mathf.InverseLerp(.25f,.57f,toWrist.magnitude))+spread*.16f;
                // The elbow can swing around a fixed grip. Keep the wrist
                // in the hand's plane before aiming the cuff at that elbow.
                // Roll() then distributes twist without moving the fingers.
                var palm=HandFrame(side)*Vector3.down;
                var toward=(toWrist.normalized-bend*amount).normalized;
                var line=Vector3.RotateTowards(palm,toward,24*Mathf.Deg2Rad,0);
                var elbow=wrist-line*forearm.magnitude;
                var sleeve=fore.bone.position-arm.bone.position;
                upper.SetPositionAndRotation(shoulder,Quaternion.FromToRotation(sleeve,elbow-shoulder)*arm.bone.rotation);
                float scale=arm.bone.lossyScale.x/Root.lossyScale.x;
                upper.localScale=new Vector3(1,(elbow-shoulder).magnitude/sleeve.magnitude,1)*scale;
                lower.localScale=Vector3.one*scale;
                lower.SetPositionAndRotation(elbow,Quaternion.FromToRotation(forearm,wrist-elbow)*fore.bone.rotation);
                var roll=side>0 ? rollL : rollR;
                roll.bone.position=wrist;
                Roll(roll,hand,elbow);
            }
            Fit(1,upperL,lowerL,armL,foreL,handL);
            Fit(-1,upperR,lowerR,armR,foreR,handR);
            PoseCameraWrists();
        }

        // Rest the shank over the nearest turn of the chain so the outer
        // fluke clears the cap rail even at the narrow aft stations.
        internal static readonly Vector3 HookSeat=new(0,.39f,-.10f);
        internal static Vector3 SeatedHook(int side) => new(side*HookSeat.z,HookSeat.y,0);

        // The ferrule turns with the hand from pickup through release.
        internal static Quaternion HookAngle(float age)
        {
            float tuck=Ease(age,Boarding.Pickup,.86f);
            float snap=Ease(age,.86f,Boarding.Windup);
            return Quaternion.Euler(-48-12*tuck+39*snap,-24-7*(tuck-snap)+16*snap,38*(tuck-snap));
        }

        // Targets use deck metres. The same grip fits the different coats,
        // and the fingers close on the iron only after the reach.
        void Hold(int side,Vector3 target,Quaternion palm,float curl,float weight=1,float tight=0,
            bool rail=false,bool chain=false,float rackGrip=0,bool overRack=false)
        {
            var arm=side>0 ? armL : armR;
            var fore=side>0 ? foreL : foreR;
            var hand=side>0 ? handL : handR;
            var grip=Root.position+Root.rotation*target;
            var turn=Root.rotation*palm;
            var pole=Root.right*side-Root.up*.74f-Root.forward*.48f;
            if(rail || rackGrip>0)
            {
                // A racked hook is a fixed handle too. Solve the wrist around
                // its shaft, then blend back to the free throw as it comes off.
                var fitted=LiftGrip(arm,fore,hand,side,grip,turn*Vector3.forward,out var hinge);
                turn=rail ? fitted : Quaternion.Slerp(turn,fitted,rackGrip);
                pole=rail ? hinge : Vector3.Lerp(pole,hinge,rackGrip);
            }
            else if(chain) turn=FitGrip(arm,fore,hand,side,grip,turn,ref pole);
            var wrist=grip-turn*Palm(side)*Root.localScale.x;
            bool castReach=cameraL!=null && side>0 && overRack;
            float transit=castReach ? Ease(weight,0,.22f)*(1-Ease(weight,.74f,1)) : 0;
            if((castReach || pirate && pirate.Motion && (overRack || chain)) && weight>0 && weight<1)
            {
                // Blending the joint rotations alone sweeps a half-open
                // hand through the rack. Lift the wrist over the iron first
                // and then reach forward. Reverse the arc after release.
                var via=chain ? new Vector3(.333f*side,1.35f,-.018f) : side>0 ?
                    new Vector3(.126f,1.426f,-.074f) : new Vector3(-.374f,1.21f,-.052f);
                // The eye sits forward of the shoulders. Approach the hook
                // from below with the forearm still in front of the chest.
                if(castReach) via=new Vector3(.34f,1.184f,.258f);
                via.y-=Root.position.y;
                var middle=Root.position+Root.rotation*via;
                var start=hand.bone.position;
                var arc=middle-(start+wrist)*.5f;
                wrist=Vector3.Lerp(start,wrist,weight)+arc*(.84f*4*weight*(1-weight));
                var elbow=fore.bone.position-arm.bone.position;
                pole=Vector3.Slerp(elbow.normalized,pole.normalized,weight);
                turn=Quaternion.Slerp(HandFrame(side),turn,weight);
                weight=1;
            }
            Bend(arm.bone,fore.bone,hand,wrist,pole,turn,weight);
            Relax(side,rail || chain ? 55 : 42+13*rackGrip);
            // In the middle of the reach the camera elbow has a separate
            // pole. Follow the grip turn, then settle back onto the shaft.
            if(transit>0) hand.bone.rotation=Quaternion.Slerp(hand.bone.rotation,turn*hand.RestInModel,transit);
            Shape(side,100*curl,tight);
        }

        // Solve to the cleat with the wrist straight. The elbow can move
        // around a circle about the shoulder-to-grip line. Choose the low
        // point where the forearm is square to the bar, including its tilt.
        Quaternion LiftGrip(Joint arm,Joint fore,Joint hand,int side,Vector3 grip,Vector3 axis,out Vector3 pole)
        {
            var pad=Palm(side)*Root.localScale.x;
            var line=grip-arm.bone.position-axis*pad.z;
            var along=line.normalized;
            var lateral=Vector3.ProjectOnPlane(axis,along);
            float a=Vector3.Distance(fore.bone.position,arm.bone.position);
            float b=Vector3.Distance(hand.bone.position,fore.bone.position)-pad.y;
            float c=Mathf.Sqrt(b*b+pad.x*pad.x);
            float d=Mathf.Clamp(line.magnitude,Mathf.Abs(a-c)+.001f,a+c-.001f);
            float mid=(a*a-c*c+d*d)/(2*d);
            float radius=Mathf.Sqrt(Mathf.Max(0,a*a-mid*mid));
            float across=Mathf.Clamp(Vector3.Dot(axis,along)*(d-mid)/
                Mathf.Max(.001f,radius*lateral.magnitude),-.91f,.91f);
            var below=Vector3.Cross(along,axis*side).normalized;
            pole=below*Mathf.Sqrt(1-across*across)+lateral.normalized*across;
            var lower=along*(d-mid)-pole*radius;
            return Quaternion.LookRotation(axis,-lower)*Quaternion.AngleAxis(
                Mathf.Atan2(-pad.x,b)*Mathf.Rad2Deg,Vector3.forward);
        }

        void CastHook(float age)
        {
            float grab=Ease(age,.04f,Boarding.Pickup);
            float draw=Ease(age,Boarding.Pickup,.89f);
            float drive=Ease(age,.84f,Boarding.Windup);
            float follow=Ease(age,Boarding.Windup,1.45f);
            float recover=Ease(age,1.42f,Boarding.CastSeconds);
            float weight=grab-recover;
            chest.Turn(27*grab-42*draw+36*drive-18*recover,19*grab+16*draw-61*drive+26*recover);
            neck.Turn(12*grab-2*draw-30*drive+20*recover,-30*(draw-drive)+18*(drive-recover));
            var hand=new Vector3(0,.92f-Root.position.y,.64f)+HookSeat;
            if(FleetRack is Vector3 rack)
            {
                // The tighter batteries require a reach to the side of the body.
                hand=Quaternion.Inverse(Root.rotation)*(rack-Root.position)+HookSeat;
            }
            hand-=HookAngle(0)*Vector3.forward*HookGrip;
            hand=Vector3.Lerp(hand,new Vector3(.499f,1.58f,-.22f),draw);
            hand.x+=.215f*4*draw*(1-draw);
            hand.z+=.16f*4*draw*(1-draw);
            // Release just above the shoulder, keeping the wrist within
            // reach of the clothed arm as the chest turns into the cast.
            hand=Vector3.Lerp(hand,new Vector3(.235f,1.584f,.646f),drive);
            hand.y+=.29f*4*drive*(1-drive);
            // Let the open hand come back over the links and past the inner
            // edge of the rack before it falls away.
            hand+=new Vector3(-.18f,-.224f,-.317f)*follow;
            var palm=HookAngle(age)*Quaternion.Euler(0,0,-45+52*draw-18*drive);
            float close=.3f*Ease(age,.05f,.25f)+.7f*Ease(age,.26f,.42f);
            float open=.7f*Ease(age,Boarding.Windup-.052f,Boarding.Windup+.035f)+.3f*recover;
            float racked=FleetRack.HasValue ? 1-Ease(age,Boarding.Pickup+.04f,.54f) : 0;
            Hold(1,hand,palm,close-open,weight,rackGrip:racked,overRack:true);
            // Feed the top turn off the rack. The knuckles need to clear the
            // coiled iron before the throwing arm comes through.
            var feed=new Vector3(-.14f-.11f*draw,1.337f-.012f*draw-.19f*drive-Root.position.y,
                .399f+.034f*draw-.29f*drive);
            Hold(-1,feed,Quaternion.Euler(-63,0,32),.92f*(grab-drive),weight,.88f,overRack:true);
            if(pirate && pirate.Motion)
            {
                pirate.Motion.Wrap(true,CastingHand,CastingAngle*Vector3.forward,Root.up,
                    weight*(1-Ease(age,Boarding.Windup,Boarding.Windup+.124f)),1-close+open);
                pirate.Motion.Wrap(false,ThrowHand,ThrowHand-CastingHand,-Root.up,grab-drive,.13f);
            }
        }

        void HeaveChain(float age)
        {
            float enter=Ease(age,0,.26f), pull=Boarding.Heave(age);
            chest.Turn(enter*(30-44*pull),-11+21*pull);
            neck.Turn(enter*(-12+35*pull));
            // Take the strain above the rack, then row the link towards the
            // lower ribs. The return passes over the spare links as well.
            float high=1.354f-.056f*pull-Root.position.y;
            float reach=.56f-.304f*pull;
            // The wrists come around the sides of the same link. Close on
            // the return, then ease the trailing fingers between pulls.
            var link=Quaternion.LookRotation(new Vector3(-.094f,0,.19f));
            float relax=4*pull*(1-pull);
            Hold(1,new Vector3(.047f,high,reach-.16f),link*Quaternion.Euler(0,0,-48),
                Ease(age,0,.23f),enter,1-.34f*relax,chain:true);
            Hold(-1,new Vector3(-.047f,high,reach+.03f),link*Quaternion.Euler(0,0,48),
                Ease(age,.046f,.28f),enter,1-.24f*relax,chain:true);
            if(pirate && pirate.Motion)
            {
                var along=ThrowHand-CastingHand;
                float cycle=Mathf.Sin(2.8f*Mathf.Max(0,age-.28f));
                pirate.Motion.Wrap(true,CastingHand,along,Root.up,enter,.48f*relax*Mathf.Max(0,cycle));
                pirate.Motion.Wrap(false,ThrowHand,along,Root.up,enter,.48f*relax*Mathf.Max(0,-cycle));
            }
        }

        void CarryPlank(float age)
        {
            var lift=new Boarding.Lift(age);
            float reach=Ease(age,.03f,.56f)-lift.LetGo;
            // Face one another across the timber. The outboard stroke goes
            // to one carrier's left and the other carrier's right.
            float outward=Mathf.Sign(Root.position.x*Root.forward.z);
            float drive=outward*(lift.Push-lift.LetGo);
            chest.Turn(6+72*lift.Grip+9*lift.Dip,17*drive,-9*drive+outward*lift.Tilt*.16f);
            neck.Turn(-27*lift.Grip+10*lift.Dip,24*outward*lift.Carry);
            for(int side=-1;side<=1;side+=2)
            {
                var target=lift.Palm(side,outward);
                target.y+=.91f*(1-reach)-1.4f*lift.LetGo;
                var palm=Quaternion.AngleAxis(outward*lift.Tilt,Vector3.forward)*
                    Quaternion.Euler(-78+38*lift.Grip,0,0)*Quaternion.Euler(0,-90*side,0);
                float offer=Ease(age,.08f,.4f)*(1-lift.LetGo);
                Hold(side,target,palm,Mathf.Lerp(.3f*offer,1,lift.Hold),reach,rail:true);
                if(pirate && pirate.Motion)
                {
                    var bar=Root.rotation*(Quaternion.AngleAxis(outward*lift.Tilt,Vector3.forward)*Vector3.right);
                    pirate.Motion.Wrap(side>0,Root.position+Root.rotation*target,bar*side,
                        Root.forward-Root.up*.67f,reach,1-lift.Hold,HandShape.Rail);
                }
            }
        }

        float kneel,initialKneel,kneeFold;
        bool surrendering;
        // The visible knee centres rest 9 cm above the planks in the
        // two-knee stance. The firing stance leaves room for the front boot.
        float KneeDepth => Boarding.KneeDrop*kneel+.083f*kneeFold;

        // Keep the firing knee on the planks. A standing guard first sinks
        // onto that knee, then draws the leading boot back under the coat.
        void KneelWeight(TaskAtSea task,float age)
        {
            bool yielding=task==TaskAtSea.Surrender;
            if(yielding && !surrendering) initialKneel=kneel;
            surrendering=yielding;
            kneel=yielding ? Mathf.Lerp(initialKneel,1,Boarding.Crouch(task,age-.08f)) : Boarding.Crouch(task,age);
            kneeFold=yielding ? Ease(age,.32f,.9f) : 0;
        }

        void KneelingStance(float weight,float fold)
        {
            void Turn(Joint joint,float angle,float roll=0)
            {
                var before=joint.bone.localRotation;
                joint.Turn(angle,0,roll);
                joint.bone.localRotation=Quaternion.Slerp(before,joint.bone.localRotation,weight);
            }
            // Flex the knee through the middle of the sweep to clear the deck.
            float tuck=4*fold*(1-fold);
            Turn(legL,-86+87*fold,9+10*tuck);
            Turn(kneeL,84+6*fold+34*tuck);
            Turn(shoeL,2-28*fold-28*tuck,-9);
            Turn(legR,1,-10);
            Turn(kneeR,90);
            Turn(shoeR,-26,10);
        }

        static bool Walking(TaskAtSea task) => task is TaskAtSea.Walk or TaskAtSea.Charge or TaskAtSea.Rush
            or TaskAtSea.Circle or TaskAtSea.Dodge or TaskAtSea.GuardStep;

        static bool Fighting(TaskAtSea task) => DeckSession.Blocking(task) || DeckSession.Cutting(task) || DeckSession.Stabbing(task) ||
            task is TaskAtSea.Fence or TaskAtSea.Circle or TaskAtSea.Dodge or TaskAtSea.Guard
            or TaskAtSea.Charge or TaskAtSea.Rush or TaskAtSea.Recoil;

        static float Drive(TaskAtSea task,float age)
        {
            if(!DeckSession.Cutting(task) && !DeckSession.Stabbing(task)) return 0;
            float hit=DeckSession.ContactTime(task);
            return Ease(age,hit-.21f,hit)-Ease(age,hit+.04f,hit+.29f);
        }

        // The remote player's existing stride supplies the legs. Add the
        // rehearsed shoulder turn before the wardrobe solves both arms.
        internal void Swing(Vector3 turn)
        {
            var frame=Root.rotation;
            chest.bone.rotation=frame*Quaternion.Euler(turn)*Quaternion.Inverse(frame)*chest.bone.rotation;
            neck.bone.rotation=frame*Quaternion.Euler(-.74f*turn)*Quaternion.Inverse(frame)*neck.bone.rotation;
        }

        internal MeleeImpact Impact;
        internal BladeContact Contact;
        Transform edgeSource,edgeTip,edgeBase,stockEnd;
        int boardingTake;
        float gripForce,bladeRoll,highCut;
        TaskAtSea lastSwing;

        // Uniform weapons include axes and short hangers. Use each mounted
        // prop's authored endpoints, including the butt of the service gun.
        void FindEdge()
        {
            var source=uniform ? (uniform.Held ? uniform.Held.transform : null) : blade;
            if(edgeSource==source) return;
            edgeSource=source;
            edgeTip=source ? source.Find("EdgeTip") : null;
            edgeBase=source ? source.Find("EdgeBase") : null;
            stockEnd=source ? source.Find("Shoulder") : null;
        }

        UnityEngine.Pose deliveredStock;
        float deliveredTime=-10;
        Transform bindingGrip;
        Vector3 boundAt;
        UnityEngine.Pose binding;
        internal bool StockDeflected => lastSwing==TaskAtSea.ButtStrike && Time.time-deliveredTime<.35f;
        void MeetBlade(TaskAtSea action)
        {
            // A parry replaces the strike in the very same server tick.
            // Retain the actual close-grip presentation from the approach,
            // including its angle across the ribs and the ship's local up.
            if(DeckSession.Stabbing(action) && uniform && stock && stock.gameObject.activeInHierarchy)
            {
                deliveredStock=new UnityEngine.Pose(Root.InverseTransformPoint(stock.position),
                    Quaternion.Inverse(Root.rotation)*stock.rotation);
                deliveredTime=Time.time;
            }
            if(Contact.Weight==0) { bindingGrip=null; return; }
            FindEdge();
            if(!edgeTip || !edgeBase) return;
            var grip=uniform && !edge ? stock : blade;
            if(!grip || !grip.gameObject.activeInHierarchy) return;
            // On a parry the authority switches to recoil immediately.
            // Carry the last committed swing into that pose through the bind.
            if(action==TaskAtSea.Recoil && !Contact.Defending)
            {
                var pose=DeckSession.Cutting(lastSwing)
                    ? SwingPose(lastSwing,DeckSession.ContactTime(lastSwing))
                    : CombatMotion.BoardingGun(.5f,.5f,.31f,lastSwing==TaskAtSea.ButtStrike,
                        lastSwing==TaskAtSea.LowThrust,boardingTake);
                bool rifle=DeckSession.Stabbing(lastSwing) && Time.time-deliveredTime<.35f;
                var point=rifle ? deliveredStock.position : pose.Steel.Grip;
                var angle=rifle ? deliveredStock.rotation : pose.Steel.Turn;
                grip.SetPositionAndRotation(Vector3.Lerp(grip.position,Root.TransformPoint(point),Contact.Weight),
                    Quaternion.Slerp(grip.rotation,Root.rotation*angle,Contact.Weight));
                action=lastSwing;
            }
            // Apply force on the contact frame. A blade that has started
            // to peel away must never swivel back after a moving target.
            if(!Contact.Fresh && bindingGrip==grip && boundAt==Contact.First)
            {
                grip.localPosition+=binding.position*Contact.Weight;
                grip.localRotation=Quaternion.Slerp(Quaternion.identity,binding.rotation,Contact.Weight)*grip.localRotation;
                return;
            }
            var unbound=new UnityEngine.Pose(grip.localPosition,grip.localRotation);
            // The naval weapon can sit inside an additional scaled grip.
            // Sample its actual endpoints in this mount's space.
            if(action==TaskAtSea.ButtStrike && stockEnd)
            {
                var butt=grip.InverseTransformPoint(stockEnd.position);
                Contact.Fit(grip,butt,butt);
            }
            else
            {
                var tip=grip.InverseTransformPoint(edgeTip.position);
                var heel=Contact.Defending && musket==grip ? Vector3.zero : grip.InverseTransformPoint(edgeBase.position);
                Contact.Fit(grip,tip,heel);
            }
            if(Contact.Fresh)
            {
                bindingGrip=grip;
                boundAt=Contact.First;
                binding=new UnityEngine.Pose(grip.localPosition-unbound.position,
                    grip.localRotation*Quaternion.Inverse(unbound.rotation));
            }
        }

        CombatMotion.Pose SwingPose(TaskAtSea task,float age)
        {
            float hit=DeckSession.ContactTime(task);
            gripForce=.27f+.73f*Drive(task,age);
            return CombatMotion.DeckCut(age,hit,.29f,task==TaskAtSea.Backcut,
                task==TaskAtSea.Chop,false,boardingTake,out highCut);
        }
        bool sweeping;

        internal void TraceEdge(Gunnery.GunEffects steel)
        {
            if(!sweeping) return;
            FindEdge();
            if(blade && blade.gameObject.activeInHierarchy) steel.Trace(blade,Item.Cutlass,edgeTip);
            else if(MusketDrawn) steel.Trace(musket,Item.Musket,edgeTip);
        }

        // Rotate the posed upper body about the chest joint. The rig's weapons
        // are siblings of the skeleton, so take them with the closed fingers.
        void Reel(in Blow blow,Vector3 stagger,bool blocking)
        {
            var pivot=chest.bone.position;
            var frame=Root.rotation;
            var line=blow.direction;
            float snap=blow.snap,give=blow.catchWeight,returning=blow.counter;
            // A thrust folds the torso around the wound. Cuts turn a
            // shoulder out of line. The head trails the initial impulse.
            float side=stagger.x,low=stagger.y;
            float shear=side*1.07f+line.x*.54f;
            float jab=struckStroke==PatrolRange.Stroke.Jab ? 1 : 0;
            float chop=struckStroke==PatrolRange.Stroke.Chop ? 1 : 0;
            float angle=blocking ? .48f : 1;
            Vector3 bend,tuck;
            if(blow.cannon || blow.stock)
            {
                float strength=blow.cannon ? 1 : .64f;
                float swing=(blow.cannon ? 48 : 33)*snap;
                bend=new Vector3((swing-9*returning)*line.z+21*give-17*snap,
                    (21*snap+14*give-9*returning)*line.x,(-swing+13*returning)*line.x)*strength;
                tuck=new Vector3(16*give-8*snap,-14*line.x*give,12*line.x*snap)*strength;
            }
            else
            {
                float fold=10*give+19*low+8*chop*give+11*jab*give;
                bend=angle*new Vector3((16*snap-6*returning)*line.z+fold,
                    (21-10*jab)*side+12*line.x*snap-9*shear*give,
                    -19*shear+6*returning*line.x);
                tuck=angle*new Vector3(10*give-9*line.z*snap+7*low,
                    -11*shear*snap+5*side,11*shear*snap-5*side);
            }
            var turn=frame*Quaternion.Euler(bend)*Quaternion.Inverse(frame);
            chest.bone.rotation=turn*chest.bone.rotation;
            neck.bone.rotation=frame*Quaternion.Euler(tuck)*
                Quaternion.Inverse(frame)*neck.bone.rotation;
            void Carry(Transform prop)
            {
                if(prop && prop.gameObject.activeSelf)
                    prop.SetPositionAndRotation(pivot+turn*(prop.position-pivot),turn*prop.rotation);
            }
            Carry(musket);
            if(stock!=musket) Carry(stock);
            Carry(blade);
            if(blow.cannon)
            {
                // The hands fly apart before the forearms fold in to brace.
                float reach=Mathf.Clamp01(snap+blow.air*.62f+give*.68f);
                for(int armSide=-1;armSide<=1;armSide+=2)
                {
                    float height=1.12f+.18f*armSide-.66f*give;
                    var at=new Vector3(armSide*(.64f-.19f*give),height,.21f+.33f*give);
                    Hold(armSide,at,Quaternion.Euler(-61+38*give,armSide*21,armSide*32),.17f,reach);
                }
            }
        }

        static float ThrustRoom(float gap) => gap>0 ? Ease(gap,1.28f,1.52f) : 1;

        float blockWeight, shortGrip;
        internal void DuelGrip(Duel.Blade blade)
        {
            if(!musket) return;
            musket.SetPositionAndRotation(blade.Grip,blade.Turn);
            Reach((ServiceGrip ? armL : armR).bone,(ServiceGrip ? foreL : foreR).bone,
                TriggerWrist,TriggerSide,blade.Grip,blade.Turn*SmallRotation,1);
            BraceStock(musket.TransformPoint(SupportGrip),blade.Turn*SupportRotation);
        }

        void BoardingPose(TaskAtSea task,float age,float t,bool armed,float bladeSpace,float dt)
        {
            bool covering=DeckSession.Blocking(task) || !armed && task==TaskAtSea.Guard;
            blockWeight=Mathf.MoveTowards(blockWeight,covering ? 1 : 0,dt*(armed ? 8 : 6.5f));
            sweeping=false;
            bladeRoll=highCut=0;
            gripForce=.27f+.62f*blockWeight;
            if(DeckSession.Cutting(task) || DeckSession.Stabbing(task))
            {
                lastSwing=task;
                float hit=DeckSession.ContactTime(task);
                age=Impact.PoseAge(age,hit);
                sweeping=task!=TaskAtSea.ButtStrike && (armed ? age>=hit-.21f && age<=hit : Mathf.Abs(age-hit)<.15f);
            }
            bool fencing=Fighting(task) && !armed;
            float breath=Mathf.Sin(t*4.7f);
            float bob=.025f*breath-.042f*walk*Mathf.Cos(cycle*4*Mathf.PI);
            float lean=task==TaskAtSea.Dodge ? -18*stepDirection.x : -5*walk*stepDirection.x;
            if(uniform)
            {
                if(!armed && fencing) return; // right-handed fleet grip in WatchPose
            }
            else if(pirate)
            {
                pirate.Gear.DrawingBlade=fencing && pirate.Gear.Blade;
                blade=pirate.Gear.DrawingBlade ? pirate.Gear.Blade : null;
            }
            else if(blade && !fencing) blade.gameObject.SetActive(false);
            if(task<TaskAtSea.Cast) return;
            void Hands(Vector3 left,Vector3 right)
            {
                Reach(armL.bone,foreL.bone,handL,1,Root.TransformPoint(left),Root.rotation*Quaternion.Euler(-45,0,70),1);
                Reach(armR.bone,foreR.bone,handR,-1,Root.TransformPoint(right),Root.rotation*Quaternion.Euler(-45,0,-70),1);
            }
            if(task==TaskAtSea.Surrender)
            {
                float bow=Ease(age,.15f,.77f);
                float down=KneeDepth;
                chest.Turn(9*bow+breath);
                neck.Turn(16*bow,3*breath);
                for(int side=-1;side<=1;side+=2)
                    Hold(side,new(.43f*side,1.77f-down+.013f*breath,.18f),
                        Quaternion.Euler(-172,side*74,side*6),0);
            }
            else if(task==TaskAtSea.Cheer)
            {
                float pump=.5f+.5f*Mathf.Sin(t*9);
                chest.Turn(-12+7*pump,8*Mathf.Sin(t*6));
                neck.Turn(-15,13*Mathf.Cos(t*3));
                Hold(1,new(.415f,1.57f+.26f*pump,.16f),Quaternion.Euler(-160,8,14),1,1,1);
                Hold(-1,new(-.34f,1.87f-.32f*pump,.19f),Quaternion.Euler(-153,-8,-8),.23f+.06f*pump);
            }
            else if(task==TaskAtSea.Haul) HeaveChain(age);
            else if(task==TaskAtSea.Plank) CarryPlank(age);
            else if(task==TaskAtSea.Cast) CastHook(age);
            else if(Fighting(task) && armed && musket)
            {
                shortGrip=0;
                float recoil=task==TaskAtSea.Recoil ? 1-Ease(age,.28f,.8f) : 0;
                if(!DeckSession.Stabbing(task)) age=-1;
                float contact=DeckSession.ContactTime(task);
                float roomToThrust=ThrustRoom(bladeSpace);
                bool stock=task==TaskAtSea.ButtStrike;
                float turn=stock ? Ease(age,0,contact-.12f)-Ease(age,contact+.08f,contact+.31f) : 0;
                float drive=stock ? Drive(task,age) : 0;
                if(stock) roomToThrust=0;
                float push=Drive(task,age)*roomToThrust;
                float wind=(Ease(age,0,contact-.21f)-Ease(age,contact-.21f,contact))*roomToThrust;
                float low=task==TaskAtSea.LowThrust ? push+wind : 0;
                float extended=bladeSpace>0 ? Ease(bladeSpace,1.35f,1.87f) : 1;
                float twist=(27+20*wind-15*push*extended+(uniform ? 7 : 27)*recoil)*TriggerSide;
                twist+=11*turn-47*drive;
                chest.Turn(9+6*walk+14*push*extended-12*wind-(uniform ? 20 : 32)*recoil+8*low*extended+13*drive,twist,lean);
                neck.Turn(-4-10*push,-.78f*twist,-lean*.42f);
                // Middle guard. Right fist near the waist, support hand ahead
                // of it. Withdraw the whole stock when the target closes.
                float pitch=Mathf.Lerp(3*breath-7,-16,blockWeight);
                pitch=Mathf.Lerp(pitch,-4,push)-25*recoil-5*low;
                bool guided=pirate && pirate.Motion;
                float yaw=(guided ? 16 : uniform ? -10 : 30)*recoil+(6*wind-5.6f)*TriggerSide;
                float z=.08f+.33f*push-.15f*wind;
                if(bladeSpace>0)
                {
                    const float length=1.591f;
                    float room=bladeSpace-Mathf.Lerp(.29f,.065f,push);
                    // Inside the point, turn the stock across the chest
                    // and slide the supporting palm farther up the wood.
                    shortGrip=1-Ease(bladeSpace,1.03f,1.64f);
                    float across=1-Ease(bladeSpace,1.13f,1.87f);
                    yaw=Mathf.Lerp(yaw,-85,Mathf.Lerp(across,shortGrip,push));
                    if(uniform)
                    {
                        // Point the bayonet past a closing opponent before
                        // the lock would have to pass behind the elbow.
                        float roomAtHip=room-.084f;
                        float level=length*Mathf.Cos(pitch*Mathf.Deg2Rad);
                        yaw=Mathf.Min(yaw,-Mathf.Acos(Mathf.Clamp01(roomAtHip/level))*Mathf.Rad2Deg);
                    }
                    float reach=length*Mathf.Cos(pitch*Mathf.Deg2Rad)*Mathf.Cos(yaw*Mathf.Deg2Rad);
                    z=Mathf.Clamp((room-reach)/Root.localScale.x,-.155f,z-.08f*shortGrip*push);
                    // As the gun turns broadside, carry it clear of the ribs
                    // so the forward wrist can stay straight under the wood.
                    z=Mathf.Lerp(z,.234f+.066f*push,1-Ease(bladeSpace,1.29f,1.47f));
                }
                // Wind across the ribs, then unwind the right shoulder to
                // drive the butt forward while the left hand draws back.
                shortGrip=Mathf.Lerp(shortGrip,1,turn);
                yaw=Mathf.Lerp(yaw,-87-27*drive,turn);
                pitch=Mathf.Lerp(pitch,5+9*drive,turn);
                z=Mathf.Lerp(z,.275f+.285f*drive,turn);
                var point=Root.TransformPoint(.16f*TriggerSide-.205f*drive,
                    1.15f+bob-.16f*low-.04f*blockWeight+.13f*drive,z);
                // Let the forward hand slide back down the wood on a
                // deflection. Avoid pulling that elbow through the coat.
                if(guided) shortGrip=Mathf.Max(shortGrip,.73f*recoil);
                if(!guided && uniform) point+=Root.rotation*new Vector3(.061f*push,-.049f*push,0);
                    point+=Root.rotation*(guided ? new Vector3(.083f,.125f,-.012f) :
                    uniform ? new Vector3(.041f,.122f,-.047f) : new Vector3(.17f,.16f,0))*recoil;
                var rotation=Root.rotation*Quaternion.Euler(pitch,yaw,lean*.4f+21*blockWeight);
                if(age>=0)
                {
                    // Preserve the service gun's measured clearance when the
                    // opponent steps inside the point. Keep both hands on it.
                    var pose=CombatMotion.BoardingGun(age,contact,.31f,stock,low>0,boardingTake);
                    float gather=Ease(age,0,contact*.34f)*(1-Ease(age,contact*.61f,contact));
                    float release=Ease(age,contact+.04f,contact+.17f)*(1-Ease(age,contact+.17f,contact+.31f));
                    float mix=(stock ? .6f : .67f*extended)*(gather+release);
                    point=Vector3.Lerp(point,Root.TransformPoint(pose.Steel.Grip),mix);
                    rotation=Quaternion.Slerp(rotation,Root.rotation*pose.Steel.Turn,mix);
                    Swing((pose.Turn-new Vector3(6,22,0))*(.52f*mix));
                }
                musket.SetPositionAndRotation(point,rotation);
                if(ServiceGrip)
                {
                    var elbow=Root.rotation*new Vector3(1.30f,1.4f,1.45f)*Mathf.Max(1-extended,turn);
                    Reach(armL.bone,foreL.bone,handL,1,point,musket.rotation*SmallRotation,1,0,elbow);
                    BraceStock(musket.TransformPoint(SupportGrip),musket.rotation*SupportRotation);
                }
                else Hands(Root.InverseTransformPoint(musket.TransformPoint(SupportGrip)),Root.InverseTransformPoint(point));
            }
            else if(fencing)
            {
                if(!blade && !pirate)
                {
                    if(!bladeSteel)
                    {
                        bladeSteel=new Material(Resources.Load<Shader>("Pistols/Flintlock")) {
                            name="Boarding steel",hideFlags=HideFlags.HideAndDontSave };
                        bladeSteel.SetTexture("_Grain",Resources.Load<Texture>("Cutlasses/Issue"));
                        bladeSteel.SetFloat("_Blade",1);
                    }
                    blade=new GameObject("Boarding cutlass").transform;
                    blade.SetParent(Root,false);
                    blade.localScale=Vector3.one/Root.localScale.x;
                    FirearmView.Mount("Cutlasses/IssueFar",blade,bladeSteel);
                }
                if(blade) blade.gameObject.SetActive(true);
                bool cut=DeckSession.Cutting(task);
                float drive=Drive(task,age);
                float chamber=task==TaskAtSea.Backcut ? .218f : .15f;
                float draw=cut ? Ease(age,0,chamber)*(1-Ease(age,DeckSession.ContactTime(task)+.045f,
                    DeckSession.ContactTime(task)+.29f)) : 0;
                var point=new Vector3(-.274f,1.14f+bob,.39f);
                var angle=Quaternion.Euler(-54+4*breath,9,-18);
                float turn=14+5*breath;
                float bend=8+4*walk;
                if(cut)
                {
                    var pose=SwingPose(task,age);
                    bladeRoll=-draw*pose.Cant;
                    highCut*=draw;
                    var hand=pose.Steel.Grip;
                    var rotation=pose.Steel.Turn;
                    point=Vector3.Lerp(point,new Vector3(-hand.x,hand.y,hand.z),draw);
                    angle=Quaternion.Slerp(angle,new Quaternion(rotation.x,-rotation.y,-rotation.z,rotation.w),draw);
                    turn=Mathf.Lerp(turn,-pose.Turn.y,draw);
                    bend=Mathf.Lerp(bend,pose.Turn.x,draw);
                    lean-=draw*pose.Turn.z;
                }
                bool right=pirate && pirate.RightBlade;
                if(right) { turn=-turn; lean=-lean; }
                chest.Turn(bend,turn,lean);
                neck.Turn(-3-7*drive,-.82f*turn,-.4f*lean);
                // Mirror first guard for the hire's sword hand. Bend the
                // elbow slightly and keep the balancing hand off the edge.
                bool guided=pirate && pirate.Motion;
                point=Vector3.Lerp(point,guided ? new Vector3(-.225f,1.355f+bob*.5f,.425f) : new Vector3(-.21f,1.32f+bob*.5f,.407f),blockWeight);
                angle=Quaternion.Slerp(angle,guided ? Quaternion.Euler(-16,46,33) : Quaternion.Euler(-41,55,-108),blockWeight);
                // Stay on the same hand through a block, backcut or recoil.
                if(right)
                {
                    point.x=-point.x;
                    angle=new Quaternion(angle.x,-angle.y,-angle.z,angle.w);
                }
                int freeSide=right ? -1 : 1;
                Hold(-freeSide,point*Root.localScale.x,angle,1,1,.86f+.14f*drive);
                Hold(freeSide,new(freeSide*(.34f+.08f*drive),1.19f+bob+.05f*draw-.12f*blockWeight,.374f-.13f*drive-.24f*blockWeight),
                    Quaternion.Euler(-94,-22*freeSide,4*freeSide),.16f+.12f*draw);
                if(!guided) Relax(freeSide,14);
                if(pirate && blade)
                {
                    // The visible hand solves back to this grip. The driver
                    // wrist's free-hand relaxation must not turn the edge.
                    blade.SetPositionAndRotation(Root.TransformPoint(point),Root.rotation*angle);
                }
                else if(blade) blade.SetPositionAndRotation(ThrowHand,HandFrame(-1));
            }
        }
    }
}
