using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        static float Ease(float t,float from,float to) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,t));

        // Overlay a short check, a protective curl and a balancing step on
        // the current job. The gun grip still wins while driving the rammer.
        void Recoil(float t,float free)
        {
            var mark=stain.Mark;
            var wound=mark.Centre+mark.Outward*.16f;
            int side=wound.x>=0 ? 1 : -1;
            float snap=Ease(t,0,.075f)-Ease(t,.11f,.34f);
            float guard=Ease(t,.1f,.43f)-Ease(t,.88f,1.56f);
            float step=Ease(t,.07f,.42f)-Ease(t,1.02f,1.51f);
            float weight=.26f+.74f*free;
            float low=Mathf.InverseLerp(1.35f,.55f,wound.y);
            var away=-mark.Outward;
            var offset=away*(.07f*snap+.17f*step)+
                new Vector3(.067f*side*guard,-.163f*guard-.042f*snap,0);
            Vector3 left=shoeL.bone.position,right=shoeR.bone.position;
            hips.position+=Root.TransformVector(offset*free);
            void Plant(Joint leg,Joint knee,Joint shoe,int sign,Vector3 foot)
            {
                if(sign==side)
                    foot+=Root.TransformVector((away*.36f+Vector3.right*(sign*.098f))*step+
                        Vector3.up*(.38f*step*(1-step)));
                Bend(leg.bone,knee.bone,shoe,foot,Root.forward+Root.right*(sign*.27f),
                    Root.rotation,free*(1-walk)*Mathf.Clamp01(snap+guard+step));
            }
            Plant(legL,kneeL,shoeL,1,left);
            Plant(legR,kneeR,shoeR,-1,right);
            chest.bone.rotation=Root.rotation*Quaternion.Euler(
                ((27+12*low)*guard+21*away.z*snap)*weight,side*(17*snap-20*guard)*weight,
                -side*(15*guard-11*snap)*weight)*Quaternion.Inverse(Root.rotation)*chest.bone.rotation;
            neck.Turn(18*guard-12*snap,side*15*guard,-side*9*guard);

            var shoulder=side>0 ? armL : armR;
            var elbow=side>0 ? foreL : foreR;
            var hand=side>0 ? handL : handR;
            var brace=side>0 ? armR : armL;
            var rest=brace.bone.localRotation;
            brace.Turn(-24*guard,0,-side*(18*snap+42*step));
            brace.bone.localRotation=Quaternion.Slerp(rest,brace.bone.localRotation,free*(snap+step));
            var torso=chest.bone.rotation*Quaternion.Inverse(chest.RestInModel);
            var reach=new Vector3(Mathf.Clamp(wound.x,-.18f,.18f)+side*.09f,
                Mathf.Clamp(wound.y,.92f,1.45f)-hipRest.y+.04f,.263f);
            Bend(shoulder.bone,elbow.bone,hand,hips.position+torso*reach*Root.localScale.x,
                Root.right*side-Root.up,torso*Quaternion.Euler(-26,0,-side*59),guard*free);
            Relax(side);
        }

        // Only allocate pose history for sailors who actually fall. Capture
        // the live stride or loading stroke once, never integrate from it.
        Joint[] joints;
        Quaternion[] startPose;
        Quaternion startHeading;
        Vector3 startFeet,startHips;
        float fallYaw;
        bool prone,falling;
        internal SailorAudio.Track Sounds;
        internal Transform Throat => neck.bone;
        internal Transform Seat => hips;
        internal Transform Torso => chest.bone;
        const float KneeAt=.485f, HipAt=.56f, LandAt=.84f;
        internal float FirstContactAt => GunEffects.FlashAt+(prone ? KneeAt : HipAt);
        internal const float ShoulderAt=GunEffects.FlashAt+LandAt;
        internal bool Settled { get; private set; }

        internal void Stand()
        {
            if(!falling) return;
            RecoverWeapon();
            BeginRise();
            if(pirate && gettingUp<=0) pirate.RiseFromDeck(0);
            falling=Settled=placed=false;
            pelvis.Turn(0);
        }

        // Prefer the direction of travel with a little sideways give. Try
        // the open side of a mast, gun or rail before folding into it.
        internal DeckSession HomeDeck;
        static bool RoomToFall(Vector3 feet,Vector3 axis,PatrolRange range,int ship,DeckSession deck) =>
            range!=null && ship>=0 ? range.RoomToFall(ship,feet,axis) :
            deck ? deck.ClearLanding(feet,axis) : DeckLayout.RoomToFall(feet,axis);

        internal static float FallDirection(Vector3 feet,Quaternion heading,Vector3 travel,PatrolRange range,int ship,
            DeckSession deck=null)
        {
            var local=Quaternion.Inverse(heading)*travel;
            float sign=local.z>.05f ? 1 : -1;
            float side=Mathf.Abs(local.x)<.04f ? Mathf.Sign(feet.x) : Mathf.Sign(local.x);
            float yaw=side*sign*Mathf.Lerp(36,73,Mathf.Abs(local.x));
            for(int i=0;i<8;i++)
            {
                float angle=(i%4) switch { 0=>yaw,1=>-yaw,2=>0, _=>side*sign*84 };
                float candidate=angle+(i>=4 ? 180 : 0);
                var dir=heading*Quaternion.Euler(0,candidate,0)*Vector3.forward*sign;
                if(RoomToFall(feet,dir,range,ship,deck))
                    return Mathf.DeltaAngle(0,candidate+(sign>0 ? 0 : 180));
            }
            return Mathf.DeltaAngle(0,yaw+(sign>0 ? 0 : 180));
        }

        internal void Fall(CharacterHealth health,Vector3 feet,float facing,PatrolRange range,int ship,Transform playerFrame=null,FirearmView display=null)
        {
            var heading=Quaternion.Euler(0,facing,0);
            if(!falling)
            {
                falling=true;
                LoseWeapon(health,feet,range,ship,playerFrame,display);
                gettingUp=0;
                ShutEyes(1);
                joints??=new[] { pelvis,chest,neck,legL,legR,kneeL,kneeR,shoeL,shoeR,
                    armL,armR,foreL,foreR,handL,handR };
                startPose??=new Quaternion[joints.Length];
                for(int i=0;i<joints.Length;i++) startPose[i]=joints[i].bone.localRotation;
                startHips=Root.InverseTransformPoint(hips.position);
                startHeading=Root.localRotation;
                startFeet=Root.localPosition;
                // Player rigs sit inside the unscaled weapon frame. Evaluate
                // obstructions and travel in deck space before folding the rig.
                float angle=playerFrame
                    ? FallDirection(playerFrame.position,playerFrame.rotation,health.Travel,null,-1,HomeDeck)
                    : FallDirection(feet,heading,health.Travel,range,ship,HomeDeck);
                prone=Mathf.Abs(angle)<90;
                fallYaw=prone ? angle : Mathf.DeltaAngle(180,angle);
                if(mallet) mallet.gameObject.SetActive(false);
                if(pail) pail.gameObject.SetActive(false);
                if(musket) musket.gameObject.SetActive(false);
                if(pirate && !uniform) { pirate.Gear.DrawingBlade=false; blade=null; }
                else if(blade) blade.gameObject.SetActive(false);
                if(freeHands>=0) SetGrip(freeHands,100);
                Shape(1,0);
                Shape(-1,0);
                if(ServiceGrip) StockFingers(false);
            }
            float t=health.FallenFor-GunEffects.FlashAt;
            // A fallen hire is still parented to the Jackal. Recalculate
            // the pose in the other hull's frame even after coming to rest.
            if(!playerFrame && pirate && pirate.Motion &&
                pirate.Motion.StairBed(feet,heading,fallYaw,prone,out var bed))
            {
                float ease=Settled ? 1 : Ease(t,.242f,.795f);
                feet=Vector3.Lerp(feet,bed.position,ease);
                heading=Quaternion.Slerp(heading,bed.rotation,ease);
                Root.localRotation=heading;
            }
            if(Settled) { Root.localPosition=feet; return; }
            float blend=Ease(t,0,.085f);
            Root.localPosition=Vector3.Lerp(startFeet,feet,blend);
            Root.localRotation=Quaternion.Slerp(startHeading,heading,blend);
            if(pirate && pirate.Motion) pirate.Motion.Fall(health,prone,t,fallYaw);
            Collapse(t);
            if(blend<1)
            {
                hips.position=Vector3.Lerp(Root.TransformPoint(startHips),hips.position,blend);
                for(int i=0;i<joints.Length;i++)
                    joints[i].bone.localRotation=Quaternion.Slerp(startPose[i],joints[i].bone.localRotation,blend);
            }
            FoldDown(t);
            dropped?.Place(Root,t);
            Settled=t>=1.46f;
        }

        // The pelvis falls under gravity. On the back the seat hits first,
        // then the shoulders. Forward falls break at the knees and forearms.
        void Collapse(float t)
        {
            int side=fallYaw>=0 ? 1 : -1;
            float sign=prone ? 1 : -1;
            float give=Ease(t,.035f,.275f);
            float sink=Mathf.InverseLerp(.13f,prone ? KneeAt : HipAt,t);
            float land=Ease(t,.46f,LandAt);
            float seat=Ease(t,HipAt,.63f)-Ease(t,.63f,.75f);
            float bounce=Ease(t,LandAt,.91f)-Ease(t,.91f,1.12f);
            float check=Ease(t,0,.09f)-Ease(t,.1f,.275f);
            bool broad=role==1 || role==2 || role==4;
            bool coat=role==Physician || role==Captain || role==British(PatrolRange.WatchRole.Rifleman);
            float rest=prone ? (broad ? .302f : coat ? .26f : .235f) : (broad || coat ? .255f : .199f);
            // Let the fitted coat settle against the deck, independent
            // of the watch and scabbard hanging over its front.
            if(prone && (role==Captain || role==Physician)) rest-=.022f;
            if(Jackal(role)) rest+=role==Player ? .022f : role==0 ? .012f : 0;
            // Match the front-to-back fit in JackalGunner.fit_build. Only
            // the resting clearance changes. Keep the stride and impact time.
            rest*=.93f;
            float height=hipRest.y-.163f*give-(hipRest.y-.163f-(prone ? .44f : .17f))*sink*sink+
                (prone ? (rest-.44f)*land : .029f*seat+(rest-.17f)*land);
            // The officer's sword and long coat hang well below the waist.
            // Pivot over them as the back makes contact.
            if(coat && !prone)
                height=Mathf.Max(height,.54f-(.54f-rest)*Ease(t,.57f,.866f));
            float slide=.09f*give+.39f*Ease(t,.14f,.65f);
            var yaw=Quaternion.Euler(0,fallYaw*Ease(t,.05f,.72f),0);
            var frame=Root.rotation*yaw;
            if(pirate) pirate.Land(t,prone,frame,rest,uniform,postRole);
            hips.position=Root.TransformPoint(yaw*new Vector3(0,height,slide*sign));
            hips.rotation=frame*Quaternion.Euler(sign*(18*give+65*Ease(t,.27f,.86f)),0,0)*pelvis.RestInModel;
            float pitch=prone ? 23*give+66*Ease(t,.33f,.85f)-4*bounce :
                18*give-109*Ease(t,.29f,.85f)+6*bounce;
            float tilt=prone ? (coat ? -1 : broad ? 5 : 4) : (coat ? 0 : broad ? -1 : 3);
            chest.bone.rotation=frame*Quaternion.Euler(pitch+sign*20*check+tilt*land,
                side*(8*give-11*land+16*check),side*(6*(give-land)+9*check))*chest.RestInModel;
            // Draw the taller crowns clear of the planks as the shoulders land.
            float chin=Jackal(role) ? (prone ? -17 : 22)*land : 0;
            // Roll onto the opposite cheek to keep a tall plume clear.
            float cheek=prone && pirate && pirate.Plumed ? -1 : side;
            neck.Turn(chin+11*give-(prone ? 18 : 8)*Ease(t,.67f,1.08f)+6*bounce,
                cheek*(prone ? 68 : 41)*Ease(t,.55f,1.28f),cheek*5*land);

            void Leg(Joint thigh,Joint shin,Joint shoe,int s)
            {
                bool bent=s==side;
                float roll=Ease(t,bent ? .45f : .34f,bent ? 1.19f : .96f);
                var ankle=new Vector3(s*(bent ? .32f : .20f),prone ? .127f : .131f,
                    -sign*(bent ? .103f : .205f));
                var goal=Vector3.Lerp(new Vector3(s*.149f,.116f,0),yaw*ankle,roll);
                goal.y+=(prone ? .14f : .046f)*4*roll*(1-roll);
                if(prone) goal.y+=.064f*(Ease(t,.32f,.5f)-Ease(t,.58f,.79f));
                if(pirate)
                {
                    float plant=Ease(t,.225f,.46f)-Ease(t,.49f,.74f);
                    goal.y+=prone ? -.02f*land : .055f*plant+.054f*land;
                }
                var pole=yaw*new Vector3(s*(.24f+(bent ? 1.25f : .22f)*land),
                    -sign*Ease(t,.31f,.86f),1-.94f*land);
                thigh.bone.rotation=frame*thigh.RestInModel;
                shin.bone.rotation=frame*shin.RestInModel;
                var boot=Root.rotation*Quaternion.Euler((prone ? 145 : -72)*roll,
                    roll*(fallYaw+s*(bent ? 44 : 18)),0);
                Bend(thigh.bone,shin.bone,shoe,Root.TransformPoint(goal),Root.rotation*pole,boot);
            }

            void Arm(Joint upper,Joint lower,Joint hand,int s)
            {
                bool wide=s==side;
                float swing=Ease(t,.09f,wide ? .5f : .42f);
                float drop=Ease(t,wide ? .54f : .45f,wide ? 1.05f : .87f);
                var shoulder=Quaternion.Inverse(yaw)*Root.InverseTransformPoint(upper.bone.position);
                var reach=new Vector3(s*(.11f+(wide ? .34f : .2f)*swing),-.45f+.23f*swing,.21f);
                var end=new Vector3(s*(wide ? .44f : .21f),.06f-shoulder.y,
                    prone ? (wide ? .21f : -.40f) : (wide ? .19f : .415f));
                var goal=shoulder+Vector3.Lerp(reach,end,drop);
                // Leave room for the fingertips while the palm is still
                // pointing down, then let it roll flat on the planks.
                goal.y=Mathf.Max(.06f+.122f*(1-drop),goal.y);
                var pole=new Vector3(s*.8f,-1+drop,-.82f);
                upper.bone.rotation=frame*upper.RestInModel;
                lower.bone.rotation=frame*lower.RestInModel;
                Bend(upper.bone,lower.bone,hand,Root.TransformPoint(yaw*goal),frame*pole,frame);
                // The near elbow can trail behind the shoulder. Settle the
                // fingers along that forearm, with the palm flat on impact.
                var along=Quaternion.Inverse(frame)*(hand.bone.position-lower.bone.position);
                var fingers=Vector3.ProjectOnPlane(along,Vector3.up).normalized;
                var loose=Quaternion.FromToRotation(Vector3.down,along);
                var normal=prone ? Vector3.down : Vector3.up;
                var flat=Quaternion.LookRotation(s*Vector3.Cross(normal,fingers),-fingers);
                hand.bone.rotation=frame*Quaternion.Slerp(loose,flat,drop)*hand.RestInModel;
                Shape(s,prone ? 29*Ease(drop,.1f,.76f) : 14*swing*(1-drop));
            }

            Leg(legL,kneeL,shoeL,1);
            Leg(legR,kneeR,shoeR,-1);
            Arm(armL,foreL,handL,1);
            Arm(armR,foreR,handR,-1);
        }
    }
}
