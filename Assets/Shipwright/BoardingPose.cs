using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        Transform blade;
        static Material bladeSteel;
        internal Vector3 ThrowHand => GripPoint(handR,-1);

        // Front foot planted, the trailing knee and boot resting on the planks.
        void KneelingStance(float weight)
        {
            void Turn(Joint joint,float angle,float roll=0)
            {
                var before=joint.bone.localRotation;
                joint.Turn(angle,0,roll);
                joint.bone.localRotation=Quaternion.Slerp(before,joint.bone.localRotation,weight);
            }
            Turn(legL,-86,9);
            Turn(kneeL,84);
            Turn(shoeL,2,-9);
            Turn(legR,1,-10);
            Turn(kneeR,90);
            Turn(shoeR,-26,10);
        }

        void BoardingPose(TaskAtSea task,float age,float t)
        {
            bool fencing=task==TaskAtSea.Charge || task==TaskAtSea.Slash;
            if(blade && !fencing) blade.gameObject.SetActive(false);
            if(task<TaskAtSea.Cast) return;
            void Hands(Vector3 left,Vector3 right)
            {
                Reach(armL.bone,foreL.bone,handL,1,Root.TransformPoint(left),Root.rotation*Quaternion.Euler(-45,0,70),1);
                Reach(armR.bone,foreR.bone,handR,-1,Root.TransformPoint(right),Root.rotation*Quaternion.Euler(-45,0,-70),1);
            }
            if(task==TaskAtSea.Cheer)
            {
                float pump=.5f+.5f*Mathf.Sin(t*9);
                chest.Turn(-12+7*pump,8*Mathf.Sin(t*6));
                neck.Turn(-15,13*Mathf.Cos(t*3));
                Hands(new Vector3(.46f,1.76f+.27f*pump,.14f),new Vector3(-.35f,2.09f-.34f*pump,.18f));
            }
            else if(task==TaskAtSea.Haul)
            {
                float stroke=.5f+.5f*Mathf.Cos(age*7);
                chest.Turn(35-56*stroke,8*Mathf.Sin(age*7));
                neck.Turn(-13+22*stroke);
                Hands(new Vector3(.06f,1.09f,.76f-.48f*stroke),new Vector3(-.07f,1.11f,.59f-.43f*stroke));
            }
            else if(task==TaskAtSea.Plank)
            {
                var lift=new Boarding.Lift(age);
                chest.Turn(6+63*lift.Grip-12*lift.Turn+30*lift.Throw-23*lift.LetGo);
                neck.Turn(-32*lift.Grip);
                float up=1.02f-.86f*lift.Grip+.22f*lift.Raise+.25f*lift.Carry+
                    .16f*lift.Turn-.68f*lift.LetGo;
                float reach=.33f+.17f*lift.Grip+.1f*lift.Turn+.34f*lift.Throw-.55f*lift.LetGo;
                Hands(new Vector3(.19f,up,reach),new Vector3(-.19f,up,reach));
            }
            else if(task==TaskAtSea.Cast)
            {
                float toss=Ease(age,.19f,.52f);
                float lower=Ease(age,.57f,1.13f);
                chest.Turn(-19+40*toss-19*lower,36*(1-2*toss+lower));
                var hand=new Vector3(-.23f,1.95f-.49f*toss-.52f*lower,-.28f+1.03f*toss-.52f*lower);
                Hands(new Vector3(.3f,1.26f,.54f-.38f*toss),hand);
            }
            else if((task==TaskAtSea.Thrust || task==TaskAtSea.Rush) && musket)
            {
                if(task==TaskAtSea.Rush) age=-1;
                float contact=DeckSession.BayonetWindup;
                float push=Ease(age,contact-.21f,contact)-Ease(age,contact+.12f,contact+.46f);
                float wind=Ease(age,0,.51f)-Ease(age,contact-.21f,contact);
                chest.Turn(10+14*push-18*wind,(32+19*wind)*TriggerSide);
                var point=Root.TransformPoint(.16f*TriggerSide,1.16f,.05f+.36f*push-.16f*wind);
                musket.SetPositionAndRotation(point,Root.rotation);
                if(ServiceGrip)
                {
                    Reach(armL.bone,foreL.bone,handL,1,point,Root.rotation*SmallRotation,1);
                    BraceStock(musket.TransformPoint(SupportGrip),Root.rotation*SupportRotation);
                }
                else Hands(Root.InverseTransformPoint(musket.TransformPoint(SupportGrip)),Root.InverseTransformPoint(point));
            }
            else if(fencing)
            {
                if(!blade)
                {
                    if(!bladeSteel)
                    {
                        bladeSteel=new Material(Resources.Load<Shader>("Pistols/Flintlock")) {
                            name="Boarding steel",hideFlags=HideFlags.HideAndDontSave };
                        bladeSteel.SetTexture("_Grain",Resources.Load<Texture>("Cutlasses/Issue"));
                    }
                    blade=new GameObject("Boarding cutlass").transform;
                    blade.SetParent(Root,false);
                    blade.localScale=Vector3.one/Root.localScale.x;
                    FirearmView.Mount("Cutlasses/IssueFar",blade,bladeSteel);
                }
                blade.gameObject.SetActive(true);
                float swing=task==TaskAtSea.Slash ? Ease(age,0,.34f)-Ease(age,.4f,.83f) : 0;
                if(task==TaskAtSea.Slash) chest.Turn(12,32-65*swing);
                Hands(new Vector3(.31f,1.27f,.32f),new Vector3(-.37f+.62f*swing,1.35f-.24f*swing,.48f));
                blade.SetPositionAndRotation(ThrowHand,Root.rotation*Quaternion.Euler(-42+57*swing,-41+99*swing,32));
            }
        }
    }
}
