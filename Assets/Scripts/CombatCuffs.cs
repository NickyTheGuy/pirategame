using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame
{
    internal sealed partial class CombatActor
    {
        // Move only the sleeve on this rehearsal instance. The body, hand
        // and shared wardrobe keep the original skeleton.
        sealed class Cuffs
        {
            readonly Transform right,left,rightHem,leftHem;

            internal Cuffs(CombatActor actor)
            {
                Transform Insert(Transform fore,string part=" Cuff")
                {
                    var cuff=new GameObject(fore.name+part).transform;
                    cuff.SetParent(fore,false);
                    return cuff;
                }
                actor.Rig.Clothes.AllowGatheredSleeves();
                right=Insert(actor.Elbow);
                left=Insert(actor.OffElbow);
                rightHem=Insert(actor.Elbow.Find("RightHand")," Hem");
                leftHem=Insert(actor.OffElbow.Find("LeftHand")," Hem");
                foreach(var cloth in actor.Rig.Clothes.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if(cloth.name=="Emerald-Signet")
                    {
                        var settings=cloth.bones;
                        for(int i=0;i<settings.Length;i++) if(settings[i].name=="RightIndexProximal")
                        {
                            // Seat the stone on the outer side of the index knuckle.
                            var stone=Insert(settings[i]," Signet");
                            stone.localRotation=Quaternion.Euler(0,-38,0);
                            settings[i]=stone;
                        }
                        cloth.bones=settings;
                    }
                    if(cloth.name is not ("FleetUniform" or "Captains-Coat" or "Linen-Full")) continue;
                    var bones=cloth.bones;
                    for(int i=0;i<bones.Length;i++)
                    {
                        if(bones[i]==actor.Elbow) bones[i]=right;
                        if(bones[i]==actor.OffElbow) bones[i]=left;
                        if(bones[i]==rightHem.parent) bones[i]=rightHem;
                        if(bones[i]==leftHem.parent) bones[i]=leftHem;
                    }
                    cloth.bones=bones;
                }
            }

            internal void Set(CombatActor actor,bool main,bool longGun)
            {
                var bone=main ? right : left;
                // A loose coat folds at the elbow without twisting through a
                // half-turn when a fencer rolls the hand. Keep the sleeve seam
                // aligned with the upper arm, including the last linen ring.
                // The palm and its grip keep the full turn.
                var bind=main ? actor.lowerRest : actor.offLowerRest;
                var upper=Quaternion.Inverse(bone.parent.localRotation)*bind;
                bone.localRotation=Quaternion.FromToRotation(upper*Vector3.up,Vector3.up)*upper;
                var hem=main ? rightHem : leftHem;
                hem.rotation=Quaternion.FromToRotation(bone.up,hem.parent.up)*bone.rotation;
                var fore=actor.Rig.PalmAt(main)-bone.parent.position;
                float angle=Vector3.Angle(actor.Rig.PalmAxis(main),fore);
                float bend=SmoothStep(0,1,InverseLerp(12,60,angle));
                float gather=.052f+.245f*bend+(longGun ? .172f : 0);
                // The fleet lining has a tighter inner fold at the wrist.
                // Tuck it beneath the rolled edge as the forearm turns.
                float width=longGun ? .73f : actor.Suit>=10 ? .80f-.06f*bend : .93f-.11f*bend;
                bone.localScale=new Vector3(width,1-gather,width);
                bone.localPosition=Vector3.zero;
                if(longGun)
                {
                    // A sleeve lying alongside the butt needs extra room at
                    // the inside seam, especially under a high thrust.
                    float overlap=Vector3.Dot(fore.normalized,actor.Grip.forward);
                    float press=SmoothStep(0,1,InverseLerp(.89f,.98f,overlap));
                    bone.position+=actor.Grip.right*(.018f+.032f*press)+actor.Grip.up*.014f;
                }
            }
        }

        readonly Cuffs[] cuffs=new Cuffs[2];

        void DressCuffs(bool longGun)
        {
            var pair=cuffs[Suit>=10 ? 1 : 0]??=new Cuffs(this);
            pair.Set(this,true,longGun);
            pair.Set(this,false,false);
        }
    }
}
