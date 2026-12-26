using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        RumBottle bottle;
        MaterialPropertyBlock eyelids;
        float rollOver,gettingUp;
        Vector3 recoverySeat,bootL,bootR;
        Quaternion recoveryRotation;
        bool tended;
        static readonly int Lids=Shader.PropertyToID("_Lids");
        Quaternion FaceFrame => neck.bone.rotation*Quaternion.Inverse(neck.RestInModel);
        Vector3 Face => neck.bone.position+FaceFrame*new Vector3(0,.126f,.122f);

        void ShutEyes(float amount)
        {
            if(!Jackal(role)) return;
            eyelids??=new MaterialPropertyBlock();
            eyelids.SetFloat(Lids,amount);
            body.SetPropertyBlock(eyelids,role==JackalGunner ? 2 : 4);
        }

        void RememberPose()
        {
            startHips=hips.localPosition;
            for(int i=0;i<joints.Length;i++) startPose[i]=joints[i].bone.localRotation;
        }

        void BlendPose(float fraction)
        {
            hips.localPosition=Vector3.Lerp(startHips,hips.localPosition,fraction);
            for(int i=0;i<joints.Length;i++)
                joints[i].bone.localRotation=Quaternion.Slerp(startPose[i],joints[i].bone.localRotation,fraction);
        }

        // Turn a face-down sailor onto their back along the same line of deck.
        // Keep the face visible during the pour, then follow the palm across.
        internal Vector3 TurnForRum(float t,Vector3 helper)
        {
            if(!falling || !Settled) return Face;
            if(!tended)
            {
                RememberPose();
                if(prone)
                {
                    fallYaw=Mathf.DeltaAngle(180,fallYaw);
                    prone=false;
                }
                tended=true;
            }
            rollOver=Mathf.Max(rollOver,Ease(t,.06f,1.24f));
            Collapse(1.6f);
            var frame=Root.rotation*Quaternion.Euler(0,fallYaw,0);
            var toHelper=Quaternion.Inverse(frame)*(helper-neck.bone.position);
            neck.Turn(22,Mathf.Clamp(toHelper.x*24,-30,30));
            BlendPose(rollOver);
            hips.position+=Vector3.up*(.31f*rollOver*(1-rollOver));

            // Keep the camera and swing aimed at the pre-impact mark. The
            // head snaps away first and the near shoulder gives a beat later.
            var mark=Face;
            float age=t-SlapAt;
            if(age>0)
            {
                var left=Vector3.Cross(mark-helper,Vector3.up).normalized;
                float snap=Ease(age,0,.078f)-.64f*Ease(age,.087f,.29f);
                float give=Ease(age,.026f,.126f)-.8f*Ease(age,.13f,.33f);
                var axis=Vector3.Cross(FaceFrame*Vector3.forward,left).normalized;
                neck.bone.rotation=Quaternion.AngleAxis(29*snap,axis)*neck.bone.rotation;
                chest.bone.rotation=Quaternion.AngleAxis(3.4f*give,axis)*chest.bone.rotation;
            }
            return mark;
        }

        void BeginRise()
        {
            if(tended)
            {
                RememberPose();
                recoverySeat=hips.position;
                recoveryRotation=hips.rotation;
                bootL=shoeL.bone.position;
                bootR=shoeR.bone.position;
                gettingUp=.84f;
            }
            else ShutEyes(0);
            tended=false;
            rollOver=0;
        }

        void Rise(float dt)
        {
            if(gettingUp<=0) return;
            gettingUp=Mathf.Max(0,gettingUp-dt);
            float t=.84f-gettingUp;
            ShutEyes(1-Ease(t,0,.078f));
            float sit=Ease(t,.11f,.41f)-Ease(t,.48f,.81f);
            var target=hips.position;
            var rotation=hips.rotation;
            var left=shoeL.bone.position;
            var right=shoeR.bone.position;
            float up=Ease(t,.38f,.84f);
            BlendPose(Ease(t,.21f,.81f));
            hips.SetPositionAndRotation(Vector3.Lerp(recoverySeat,target,up),
                Quaternion.Slerp(recoveryRotation,rotation,Ease(t,.2f,.62f)));
            chest.bone.rotation=Quaternion.AngleAxis(39*sit,Root.right)*chest.bone.rotation;
            neck.bone.rotation=Quaternion.AngleAxis(12*sit,Root.right)*neck.bone.rotation;
            // Draw the knees under the body before pushing up off the deck.
            void Plant(Joint thigh,Joint calf,Joint boot,Vector3 from,Vector3 to,float side)
            {
                var point=Vector3.Lerp(from,to,Ease(t,.22f,.62f));
                Bend(thigh.bone,calf.bone,boot,point,Root.forward+Root.right*(side*.56f),
                    Root.rotation,Ease(t,.16f,.42f)-Ease(t,.66f,.84f));
            }
            Plant(legL,kneeL,shoeL,bootL,left,1);
            Plant(legR,kneeR,shoeR,bootR,right,-1);
        }

        internal void HideRum()
        {
            if(bottle==null || !bottle.Visible) return;
            bottle.Hide();
            body.SetBlendShapeWeight(bottleGrip,0);
            body.SetBlendShapeWeight(slapGrip,0);
        }

        // Rig forward runs toward the thumb, down runs out to the fingertips.
        // Use the open palm pad for contact instead of the centre of a closed grip.
        static readonly Vector3 PalmPad=new Vector3(-.024f,-.079f,.013f)*HandSize;
        internal const float SlapAt=4.64f;
        static Quaternion SlapHand(Vector3 fingers,Vector3 back) =>
            Quaternion.LookRotation(Vector3.Cross(fingers,back),-fingers);

        static readonly Quaternion Loose=SlapHand(new(-.54f,.64f,.55f),new(.04f,.66f,-.73f));
        static readonly Quaternion Raised=SlapHand(new(-.47f,.85f,.21f),new(-.07f,.21f,-.96f));
        static readonly Quaternion Hit=SlapHand(new(-.9f,.29f,.32f),new(-.16f,.48f,-.86f));
        static readonly Quaternion Finish=SlapHand(new(-.91f,-.09f,.41f),new(-.41f,.29f,-.87f));

        void Slap(float age,Vector3 face,Quaternion frame,Transform camera,float lean)
        {
            float lift=Ease(age,-1.16f,-.56f);
            float wind=Ease(age,-.56f,-.19f);
            float drive=Mathf.InverseLerp(-.18f,0,age);
            float through=Mathf.InverseLerp(0,.12f,age);
            float coast=1-(1-through)*(1-through)*(1-through);
            float release=Ease(age,.12f,.35f);

            // A curved, accelerating swing. The wrist leads, the fingers catch up
            // at contact, and the palm peels away over the turning cheek.
            var rest=camera ? new Vector3(.28f,-.37f,-.06f) : new Vector3(.26f,-.13f,-.21f);
            var ready=Vector3.Lerp(new Vector3(.239f,-.046f,-.12f),new Vector3(.317f,.041f,-.178f),wind);
            if(!camera) ready+=new Vector3(0,.035f,-.21f)*wind;
            var pad=Vector3.Lerp(rest,ready,lift);
            pad=Vector3.Lerp(pad,new Vector3(.068f,-.027f,-.012f),drive*drive);
            pad+=new Vector3(0,.035f,-.04f)*(4*drive*(1-drive));
            pad+=new Vector3(-.119f*coast,-.028f*through,-.103f*coast*coast);
            pad=Vector3.Lerp(pad,rest,release)+new Vector3(0,-.11f,-.092f)*(4*release*(1-release));

            var turn=Quaternion.Slerp(Loose,Raised,.65f*lift+.35f*wind);
            turn=Quaternion.Slerp(turn,Hit,Ease(age,-.112f,.016f));
            turn=Quaternion.Slerp(turn,Finish,Ease(age,0,.115f));
            turn=frame*Quaternion.Slerp(turn,Loose,release);
            Shape(1,0);
            float open=35+22*lift+15*wind+28*Ease(age,-.14f,0)-41*Ease(age,.035f,.175f)-24*release;
            body.SetBlendShapeWeight(slapGrip,open);

            var wrist=face+frame*pad-turn*PalmPad*Root.localScale.x;
            if(camera)
            {
                handL.bone.position=Vector3.Lerp(camera.TransformPoint(.36f,-.38f,.24f),wrist,lean);
                handL.bone.rotation=turn*handL.RestInModel;
            }
            else
            {
                var pole=frame*new Vector3(1,-.75f+.56f*wind,-.6f);
                Bend(armL.bone,foreL.bone,handL,wrist,pole,turn,lean);
                Relax(1,60);
            }
        }

        internal void OfferRum(float t,Vector3 face,Transform camera)
        {
            bottle??=new RumBottle(Root);
            float lean=Ease(t,.08f,1.1f);
            float pour=Ease(t,1.36f,2.1f)-Ease(t,2.86f,3.66f);
            float age=t-SlapAt;
            var yaw=Root.rotation;
            if(lean>0)
            {
                var feet=Root.position;
                var delta=Vector3.ProjectOnPlane(face-feet,Vector3.up);
                if(delta.sqrMagnitude>.001f) yaw=Quaternion.LookRotation(delta);
                var axis=Quaternion.Slerp(Root.rotation,yaw,lean);
                hips.position+=lean*(axis*Vector3.forward*Mathf.Clamp(delta.magnitude-.82f,0,.48f)-Vector3.up*.44f);
                hips.rotation=axis*Quaternion.Euler(9*lean,0,0)*pelvis.RestInModel;
                float wind=Ease(age,-.6f,-.2f)-Ease(age,-.2f,.012f);
                float strike=Ease(age,-.19f,.058f)-Ease(age,.09f,.36f);
                chest.bone.rotation=axis*Quaternion.Euler(49*lean-5*wind+4*strike,
                    14*wind-13*strike,-6*pour+5*strike)*chest.RestInModel;
                neck.Turn(17*lean);
                void Kneel(Joint thigh,Joint calf,Joint shoe,int s)
                {
                    var goal=feet+axis*new Vector3(.19f*s,.12f,s>0 ? .28f : -.29f);
                    Bend(thigh.bone,calf.bone,shoe,goal,axis*new Vector3(.45f*s,0,1),
                        axis*Quaternion.Euler(s>0 ? 0 : 64,0,0),lean);
                }
                Kneel(legL,kneeL,shoeL,1);
                Kneel(legR,kneeR,shoeR,-1);
            }

            FreeArm(true);
            FreeArm(false);
            if(freeHands>=0) body.SetBlendShapeWeight(freeHands,100);
            // Close around the twine and squeeze as the bottle tips.
            Shape(-1,100,.78f+.06f*pour);
            body.SetBlendShapeWeight(bottleGrip,100);
            var view=camera ? camera.rotation : yaw;
            var idle=camera ? camera.TransformPoint(-.216f,-.09f,.434f) :
                Root.position+yaw*new Vector3(-.26f,1.18f,.34f);
            // The camera looks down. Other sailors pose in the level deck frame,
            // so keep the bottle base and the waiting palm above the patient.
            var low=camera ? new Vector3(-.26f,-.092f,-.136f) : new Vector3(-.26f,.115f,-.15f);
            var high=camera ? new Vector3(-.186f,.132f,-.11f) : new Vector3(-.186f,.302f,-.11f);
            var grip=Vector3.Lerp(idle,face+view*Vector3.Lerp(low,high,pour),lean);
            var angle=view*Quaternion.Euler(-3+8*pour,0,-9-105*pour);
            // The handle runs along the thumb. Turn the wrist with the forearm
            // on the pour, then carry the glass with the final fitted palm.
            var mount=Quaternion.Euler(-90,40,0);
            var hand=angle*Quaternion.AngleAxis(-68*pour,Vector3.up)*mount;
            if(camera)
            {
                handR.bone.rotation=hand*handR.RestInModel;
                handR.bone.position=grip-hand*Palm(-1)*Root.localScale.x;
            }
            else
            {
                var pole=-Root.right-Root.up*.74f-Root.forward*.48f;
                hand=FitGrip(armR,foreR,handR,-1,grip,hand,ref pole);
                Bend(armR.bone,foreR.bone,handR,grip-hand*Palm(-1)*Root.localScale.x,pole,hand);
            }
            bottle.Show(ThrowHand,HandFrame(-1)*Quaternion.Inverse(mount),face,yaw,t);
            if(t>0) Slap(age,face,camera ? view : yaw*Quaternion.Euler(56,0,0),camera,lean);
            else
            {
                body.SetBlendShapeWeight(slapGrip,0);
                if(camera) handL.bone.position=camera.TransformPoint(.36f,-.38f,.24f);
            }
            Sleeves();
            if(camera) FrameSleeves(camera);
        }
    }
}
