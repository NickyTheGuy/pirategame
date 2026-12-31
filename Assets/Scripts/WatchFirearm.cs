using PG.Enemy1710;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    // Reuse the third-person player's loading choreography in a metre-scale frame.
    // GunView owns reports and sound. The simulation alone decides when the gun fires.
    internal sealed partial class FirearmView
    {
        static Mesh watchPaper;
        readonly EnemyWeapon issue;
        readonly Transform issuedCock;
        readonly Quaternion hingeFrame;
        Transform movingRod;
        Quaternion rodBasis;
        internal bool ShowingPaper => paper && paper.gameObject.activeInHierarchy;
        internal float RodDistance => Vector3.Distance(movingRod.localPosition,rodTip);
        internal float ToolGap => Vector3.ProjectOnPlane(handPivot.TransformPoint(toolCentre)-movingRod.position,
            movingRod.rotation*Quaternion.Inverse(rodBasis)*Vector3.forward).magnitude;

        internal static Item Issued(EnemyWeapon gun,bool rifle) =>
            Gunnery.PatrolRange.Firearm(rifle,gun.combatGrade=="Officer" ? 3 : gun.combatGrade=="Fine" ? 2 : 1);

        // The watch can order a reload .4 s after firing. The trigger
        // hand is already on its way to the lock when that new order's
        // clock arrives. Catch up before the jaws first take pressure.
        // A later reload after movement or combat starts on its own clock.
        internal static float WatchLoadAge(float order,float sinceShot)
        {
            const float pressure=.038f*DeckSession.MusketReload;
            float delay=sinceShot-order;
            if(order>=pressure || delay<=0 || delay>=pressure) return order;
            if(order<=0) return sinceShot;
            // Both ends meet the original speed. Keeping the interval
            // longer than the delay makes the hand progress continuously.
            float edge=.5f*(pressure-delay);
            float span=pressure-edge;
            float end=pressure-order;
            float at=order<edge ? .5f*order*order/edge :
                order>span ? span-.5f*end*end/edge : order-.5f*edge;
            return sinceShot-delay*(at/span);
        }

        internal FirearmView(PirateModel owner,Transform stock,EnemyWeapon firearm,bool rifle)
        {
            root=stock;
            sailor=owner;
            grip=new GameObject("Watch hand targets").transform;
            grip.SetParent(root,false);
            shown=Issued(firearm,rifle);
            issue=firearm;
            var asset=model=firearm.transform;
            muzzle=asset.Find("Muzzle").localPosition;
            pan=asset.Find("Pan").localPosition;
            // The issued model samples its own mechanism. Its mesh axes
            // differ from the loading hand's hinge axes. Record that
            // difference at Ready and retain the live jaw's full travel.
            issuedCock=asset.Find("Cock");
            if(issuedCock)
            {
                hingeFrame=Quaternion.Inverse(issuedCock.rotation)*root.rotation*Quaternion.Euler(-12,0,0);
                cock=new GameObject("Watch cock axis").transform;
                cock.SetParent(grip,false);
            }
            movingRod=asset.Find("Rammer");
            rodTip=movingRod.localPosition;
            rodBasis=movingRod.localRotation;
            rammer=new GameObject("Rod axis").transform;
            rammer.SetParent(grip,false);
            finish=asset.Find("Body").GetComponent<MeshRenderer>().sharedMaterial;
            FitHands(rifle);
            if(!watchPaper) watchPaper=CartridgeMesh();
            paper=MakeCartridge(root,watchPaper,finish);
            paper.gameObject.SetActive(false);
        }

        internal void DetachWatch()
        {
            grip.gameObject.SetActive(false);
            paper.gameObject.SetActive(false);
            Object.Destroy(grip.gameObject);
            Object.Destroy(paper.gameObject);
        }

        float watchPull;
        bool atRest;
        internal void PresentWatch(float phase,float age)
        {
            watchPull=Ease(age,0,.023f)*(1-Ease(age,.11f,.245f));
            if(age>=0 && age<.5f) issue.Shot(age*2);
            else if(phase>0) issue.Reload(phase);
            else if(age<DeckSession.ReloadTime(shown)) issue.Shot(1);
            else issue.Ready();
            if(issuedCock)
                cock.SetPositionAndRotation(issuedCock.position,issuedCock.rotation*hingeFrame);
            // Both targets and the rod inherit the stock. Once back at rest
            // they already follow it. Resample during any animation, including
            // the first frame after a shot or a cancelled drill.
            bool idle=phase<=0 && age>=DeckSession.ReloadTime(shown);
            if(idle && atRest) return;
            atRest=idle;
            Reload(phase,usingRight,0);
            // Roll with the actual loading hand even when the body turns mid-stroke.
            movingRod.SetPositionAndRotation(rammer.position,rammer.rotation*rodBasis);
        }

        internal void HoldWatch(float phase,float shorten,float shoulder)
        {
            var right=new HandHold(usingRight ? HandShape.Musket : HandShape.Pistol,usingRight ? handPivot : root,watchPull);
            var left=new HandHold(HandShape.Support,usingRight ? support : handPivot);
            if(phase>0)
            {
                ref var work=ref (usingRight ? ref right : ref left);
                HoldLoadingTool(ref work,usingRight,phase);
                if(sailor.Wardrobe.Motion && usingRight && phase>.865f && phase<.924f)
                {
                    // Feed the shorter issued rod through the palm a
                    // little earlier. Clear the socket with the little
                    // finger, then pinch the raised lip of the cap.
                    float feed=Ease(phase,.865f,.875f)-Ease(phase,.886f,.896f);
                    float cap=Ease(phase,.9058f,.9084f)-Ease(phase,.918f,.924f);
                    work.wrist+=root.rotation*(Vector3.forward*(.044f*feed)
                        +new Vector3(-.002f,-.005f,.001f)*cap);
                }
            }
            var rig=sailor.Wardrobe;
            if(usingRight && (phase<=0 || !rig.Motion))
                left.wrist+=root.forward*(shorten*(1-LoadingWeight(phase)));
            rig.JoinWeapon(true,right);
            if(usingRight || phase>0) rig.JoinWeapon(false,left);
            else rig.FreeArm(false);
            if(rig.Motion) return;
            rig.Sight(root,usingRight,shoulder*(1-LoadingWeight(phase)));
            if(phase>0) FitTool(usingRight,phase);
        }
    }
}
