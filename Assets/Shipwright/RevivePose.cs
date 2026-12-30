using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        internal RumTarget PatientTarget(Vector3 helper) => new(torso[4],helper,clothes.Character.female);
    }

    // Work from the unflinching head so the camera stays on the face and
    // the striking hand can follow the cheek without chasing the recoil.
    internal readonly struct RumTarget
    {
        internal readonly Vector3 Face,Mouth,Cheek,Normal;

        // The dressed 02U head is below the driver's neck when lying down.
        // Work in metres from its actual head joint, sampled after fitting.
        internal RumTarget(Transform head,Vector3 helper,bool female)
        {
            var turn=head.rotation;
            Face=head.position+turn*new Vector3(0,.079f,female ? .101f : .109f);
            Mouth=head.position+turn*(female ? new Vector3(0,.0467f,.1007f) : new Vector3(0,.0449f,.1084f));
            float side=Mathf.Sign(Vector3.Dot(head.right,Vector3.Cross(Vector3.up,Face-helper)));
            var cheek=female ? new Vector3(side*.0384f,.0608f,.078f) : new Vector3(side*.0434f,.0601f,.0802f);
            var normal=female ? new Vector3(side*.814f,-.306f,.493f) : new Vector3(side*.821f,-.148f,.551f);
            Cheek=head.position+turn*cheek;
            Normal=turn*normal.normalized;
        }

        internal RumTarget(Vector3 face,Quaternion head,Vector3 helper)
        {
            Face=face;
            Mouth=face+head*new Vector3(0,-.034f,-.006f);
            var right=Vector3.Cross(Vector3.up,face-helper);
            float side=Mathf.Sign(Vector3.Dot(head*Vector3.right,right));
            Cheek=face+head*new Vector3(side*.07f,-.036f,-.032f);
            Normal=head*new Vector3(side*.85f,0,.526f).normalized;
        }
    }

    internal sealed partial class PirateModel
    {
        RumBottle bottle;
        MaterialPropertyBlock eyelids;
        float rollOver,gettingUp;
        Vector3 recoverySeat,bootL,bootR;
        Quaternion recoveryRotation;
        bool tended,turnedFromFront;
        RumTarget restingFace;
        bool faceReady;
        static readonly int Lids=Shader.PropertyToID("_Lids");
        Quaternion FaceFrame => neck.bone.rotation*Quaternion.Inverse(neck.RestInModel);
        Vector3 Face => neck.bone.position+FaceFrame*new Vector3(0,.126f,.122f);

        internal RumTarget AimRum(Vector3 helper) => pirate ?
            pirate.PatientTarget(helper) : new RumTarget(Face,FaceFrame,helper);

        void ShutEyes(float amount)
        {
            if(!Jackal(role)) return;
            eyelids??=new MaterialPropertyBlock();
            eyelids.SetFloat(Lids,amount);
            if(body) body.SetPropertyBlock(eyelids,role==JackalGunner ? 2 : 4);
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
        // Keep the face visible during the pour, then turn away from the slap.
        internal RumTarget TurnForRum(float t,Vector3 helper)
        {
            if(!falling || !Settled) return AimRum(helper);
            if(!tended)
            {
                RememberPose();
                faceReady=false;
                turnedFromFront=prone;
                if(prone)
                {
                    fallYaw=Mathf.DeltaAngle(180,fallYaw);
                    prone=false;
                }
                tended=true;
            }
            rollOver=Mathf.Max(rollOver,Ease(t,.06f,1.24f));
            if(pirate && pirate.Motion) pirate.Motion.Roll(t,fallYaw,rollOver,turnedFromFront);
            Collapse(1.6f);
            var frame=Root.rotation*Quaternion.Euler(0,fallYaw,0);
            var toHelper=Quaternion.Inverse(frame)*(helper-neck.bone.position);
            neck.Turn(22,Mathf.Clamp(toHelper.x*24,-30,30));
            BlendPose(rollOver);
            hips.position+=Vector3.up*(.31f*rollOver*(1-rollOver));

            // Keep the camera and swing aimed at the pre-impact mark. The
            // head snaps away first and the near shoulder gives a beat later.
            float age=t-SlapAt;
            // The dressed rig fits after the treatment pass. Keep the last
            // settled mark through the response so neither hand chases it.
            if(age<0 || !faceReady)
            {
                restingFace=AimRum(helper);
                faceReady=true;
            }
            var mark=restingFace;
            if(age>0)
            {
                float snap=Ease(age,.006f,.056f)-1.08f*Ease(age,.072f,.217f)+.25f*Ease(age,.217f,.32f);
                float give=Ease(age,.012f,.078f)-.86f*Ease(age,.09f,.28f);
                var axis=Vector3.Cross(mark.Normal,FaceFrame*Vector3.forward).normalized;
                neck.bone.rotation=Quaternion.AngleAxis(41*snap,axis)*neck.bone.rotation;
                chest.bone.rotation=Quaternion.AngleAxis(5*give,axis)*chest.bone.rotation;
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
            if(pirate && pirate.Motion) pirate.Motion.Stand(t,fallYaw);
            ShutEyes(1-Ease(t,0,.078f));
            float sit=Ease(t,.11f,.41f)-Ease(t,.48f,.81f);
            var target=hips.position;
            var rotation=hips.rotation;
            var left=shoeL.bone.position;
            var right=shoeR.bone.position;
            float up=Ease(t,.38f,.84f);
            if(pirate) pirate.RiseFromDeck(1-up);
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
            if(pirate && pirate.Motion && pirate.Motion.PocketBottle(bottle)) return;
            nearRum=default;
            bottle.Hide();
            SetGrip(bottleGrip,0);
            SetGrip(slapGrip,0);
        }

        // Rig forward runs toward the thumb, down runs out to the fingertips.
        // Use the open palm pad for contact instead of the centre of a closed grip.
        static readonly Vector3 PalmPad=new Vector3(-.024f,-.079f,.013f)*HandSize;
        internal Vector3 SlapPalm => handL.bone.position+HandFrame(1)*PalmPad*Root.localScale.x;
        internal const float SlapAt=4.655f;
        static Quaternion SlapHand(Vector3 fingers,Vector3 back) =>
            Quaternion.LookRotation(Vector3.Cross(fingers,back),-fingers);

        static readonly Quaternion Loose=SlapHand(new(-.54f,.64f,.55f),new(.04f,.66f,-.73f));
        static readonly Quaternion Raised=SlapHand(new(-.47f,.85f,.21f),new(-.07f,.21f,-.96f));
        static readonly Quaternion Peel=SlapHand(new(-.27f,.62f,.74f),new(.61f,.63f,-.48f));

        void Slap(float age,RumTarget target,Quaternion frame,Transform camera,float lean)
        {
            float lift=Ease(age,-1.16f,-.56f);
            float wind=Ease(age,-.56f,-.21f);
            // The full body crosses a longer arc than the camera hands. Give
            // the elbow space to turn before the same cheek contact.
            float drive=camera ? Mathf.InverseLerp(-.083f,0,age) : Ease(age,-.110f,0);
            var rest=camera ? new Vector3(.28f,-.37f,-.06f) : new Vector3(.26f,-.13f,-.21f);
            var ready=Vector3.Lerp(new Vector3(.239f,-.046f,-.12f),new Vector3(.348f,.072f,-.178f),wind);
            if(!camera) ready+=new Vector3(0,.035f,-.21f)*wind;
            var pad=target.Face+frame*Vector3.Lerp(rest,ready,lift);
            pad=Vector3.Lerp(pad,target.Cheek,camera ? drive*drive : drive);
            pad+=frame*new Vector3(0,.012f,-.023f)*(4*drive*(1-drive));

            // The palm gives with the cheek for a few centimetres. Kick back
            // off that same side and drop the elbow, keeping the eyes clear.
            float follow=Ease(age,0,.052f);
            float bounce=Ease(age,.048f,.16f);
            float release=Ease(age,.118f,.338f);
            pad+=frame*new Vector3(-.026f,-.01f,-.056f)*follow;
            pad+=frame*new Vector3(.137f,-.046f,-.115f)*bounce;
            pad=Vector3.Lerp(pad,target.Face+frame*rest,release);

            var turn=frame*Quaternion.Slerp(Loose,Raised,.65f*lift+.35f*wind);
            // Turn the heel out as the head spins. The fingertips clear the
            // ear and the thumb peels away from the eye.
            var back=Vector3.Slerp(target.Normal,frame*Vector3.back,.46f*follow);
            var fingers=frame*new Vector3(-.14f,.82f,.56f);
            Vector3.OrthoNormalize(ref back,ref fingers);
            var hit=SlapHand(fingers,back);
            turn=Quaternion.Slerp(turn,hit,Ease(age,-.116f,-.006f));
            turn=Quaternion.Slerp(turn,frame*Peel,Ease(age,.022f,.145f));
            turn=Quaternion.Slerp(turn,frame*Loose,release);
            Shape(1,0);
            float open=35+22*lift+15*wind+28*Ease(age,-.11f,-.008f)-41*Ease(age,.038f,.153f)-24*release;
            SetGrip(slapGrip,open);

            var wrist=pad-turn*PalmPad*Root.localScale.x;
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
                if(pirate && pirate.Motion)
                {
                    var heel=turn*Vector3.right;
                    var digits=turn*Vector3.down;
                    pirate.OpenPalm(true,pad,-heel,digits,lean*Ease(age,-1.16f,-.6f)*(1-release),
                        Mathf.Clamp01(open*.01f));
                }
            }
        }

        internal void OfferRum(float t,RumTarget target,Transform camera,bool stowing=false)
        {
            var face=target.Face;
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
                float wind=Ease(age,-.6f,-.21f)-Ease(age,-.102f,.008f);
                float strike=Ease(age,-.102f,.038f)-Ease(age,.062f,.308f);
                chest.bone.rotation=axis*Quaternion.Euler(49*lean-5*wind+4*strike,
                    17*wind-16*strike,-6*pour+5*strike)*chest.RestInModel;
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
            if(freeHands>=0) SetGrip(freeHands,100);
            // Close around the twine and squeeze as the bottle tips.
            Shape(-1,100,.78f+.06f*pour);
            SetGrip(bottleGrip,100);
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
            // In close view roll the cuff below the glass, about the
            // neck axis so the spout stays over the same point.
            var hand=angle*Quaternion.AngleAxis((camera ? -108 : -68)*pour,Vector3.up)*mount;
            if(camera)
            {
                nearRum.Hold(camera,t,stowing,ref grip,ref hand);
                if(stowing && nearRum.Draw<=0) { HideRum(); return; }
                handR.bone.rotation=hand*handR.RestInModel;
                handR.bone.position=grip-hand*Palm(-1)*Root.localScale.x;
            }
            else
            {
                var pole=-Root.right-Root.up*.74f-Root.forward*.48f;
                hand=FitGrip(armR,foreR,handR,-1,grip,hand,ref pole);
                Bend(armR.bone,foreR.bone,handR,grip-hand*Palm(-1)*Root.localScale.x,pole,hand);
            }
            if(!camera && pirate && pirate.Motion && pirate.Motion.Treat(t,face,yaw,lean))
            {
                var neckTurn=angle*Quaternion.AngleAxis(-68*pour,Vector3.up);
                if(pirate.Motion.TakeBottle(t,ref grip,ref neckTurn))
                    bottle.Show(grip,neckTurn,target,yaw,t);
                else bottle.Hide();
            }
            else bottle.Show(ThrowHand,HandFrame(-1)*Quaternion.Inverse(mount),target,yaw,t);
            if(t>0) Slap(age,target,camera ? view : yaw*Quaternion.Euler(56,0,0),camera,lean);
            else
            {
                SetGrip(slapGrip,0);
                if(camera) handL.bone.position=camera.TransformPoint(.36f,-.38f,.24f);
            }
            if(camera)
            {
                nearRum.ReleasePalm(this,camera,t);
                FitWorkSleeves(camera);
            }
            else Sleeves();
        }
    }
}
