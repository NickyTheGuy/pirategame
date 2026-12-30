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
        Transform movingRod;
        Quaternion rodBasis;
        internal bool ShowingPaper => paper && paper.gameObject.activeInHierarchy;
        internal float RodDistance => Vector3.Distance(movingRod.localPosition,rodTip);
        internal float ToolGap => Vector3.ProjectOnPlane(handPivot.TransformPoint(toolCentre)-movingRod.position,
            movingRod.rotation*Quaternion.Inverse(rodBasis)*Vector3.forward).magnitude;

        internal static Item Issued(EnemyWeapon gun,bool rifle) =>
            Gunnery.PatrolRange.Firearm(rifle,gun.combatGrade=="Officer" ? 3 : gun.combatGrade=="Fine" ? 2 : 1);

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
                work.LoadAt(handPivot.TransformPoint(toolCentre),handPivot.rotation*Quaternion.Inverse(Upright(usingRight)),
                    usingRight,reachTool,releaseTool);
                work.pinch=pinchTool;
            }
            if(usingRight) left.wrist+=root.forward*(shorten*(1-LoadingWeight(phase)));
            var rig=sailor.Wardrobe;
            rig.JoinWeapon(true,right);
            if(usingRight || phase>0) rig.JoinWeapon(false,left);
            else rig.FreeArm(false);
            rig.Sight(root,usingRight,shoulder*(1-LoadingWeight(phase)));
            if(phase>0) FitTool(usingRight,phase);
        }
    }
}
