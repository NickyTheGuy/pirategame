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
        internal Vector3 Face => neck.bone.position+FaceFrame*new Vector3(0,.126f,.122f);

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
        internal void TurnForRum(float t,Vector3 helper)
        {
            if(!falling || !Settled) return;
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
            float slap=Ease(t,4.81f,4.96f);
            var frame=Root.rotation*Quaternion.Euler(0,fallYaw,0);
            var toHelper=Quaternion.Inverse(frame)*(helper-neck.bone.position);
            neck.Turn(22+6*slap,Mathf.Clamp(toHelper.x*24,-30,30)+22*slap,5*slap);
            BlendPose(rollOver);
            hips.position+=Vector3.up*(.31f*rollOver*(1-rollOver));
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
        }

        internal void OfferRum(float t,Vector3 face,Transform camera)
        {
            bottle??=new RumBottle(Root);
            float lean=Ease(t,.08f,1.1f);
            float pour=Ease(t,1.36f,2.1f)-Ease(t,2.86f,3.66f);
            float slap=Ease(t,4.54f,4.84f)-Ease(t,4.89f,5.04f);
            float lift=Ease(t,3.42f,4.46f);
            var yaw=Root.rotation;
            if(lean>0)
            {
                var feet=Root.position;
                var delta=Vector3.ProjectOnPlane(face-feet,Vector3.up);
                if(delta.sqrMagnitude>.001f) yaw=Quaternion.LookRotation(delta);
                var axis=Quaternion.Slerp(Root.rotation,yaw,lean);
                hips.position+=lean*(axis*Vector3.forward*Mathf.Clamp(delta.magnitude-.82f,0,.48f)-Vector3.up*.44f);
                hips.rotation=axis*Quaternion.Euler(9*lean,0,0)*pelvis.RestInModel;
                chest.bone.rotation=axis*Quaternion.Euler(49*lean,0,-6*pour)*chest.RestInModel;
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
            Shape(1,30);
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
            bottle.Show(ThrowHand,HandFrame(-1)*Quaternion.Inverse(mount),face,t);
            if(t>0)
            {
                var back=new Vector3(.78f,0,-.62f);
                var wrist=new Vector3(.44f,-.73f,.58f);
                var palm=view*Quaternion.LookRotation(Vector3.Cross(back,wrist),wrist);
                var rest=camera ? new Vector3(.26f,-.34f,-.052f) : new Vector3(.26f,.097f,-.23f);
                var raised=new Vector3(.29f,camera ? .01f : .21f,-.13f);
                var cheek=new Vector3(.059f,camera ? -.032f : .026f,-.018f);
                var swing=face+view*Vector3.Lerp(Vector3.Lerp(rest,raised,lift),cheek,slap);
                Reach(armL.bone,foreL.bone,handL,1,swing,palm,lean);
                if(camera)
                {
                    handL.bone.position=Vector3.Lerp(camera.TransformPoint(.36f,-.38f,.24f),
                        swing-palm*Palm(1)*Root.localScale.x,lean);
                    handL.bone.rotation=palm*handL.RestInModel;
                }
            }
            else if(camera) handL.bone.position=camera.TransformPoint(.36f,-.38f,.24f);
            Sleeves();
            if(camera) FrameSleeves(camera);
        }
    }
}
