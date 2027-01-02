using PG.Enemy1710;
using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        internal readonly MerchantCrew.Person Civilian;
        EnemyOutfit uniform;
        Transform stock;
        FirearmView firearm;
        bool edge;
        float drawAmount;
        PatrolRange.WatchRole postRole;
        static readonly string[] northern={"Ralph","Edmund","Jonas","Kit"};
        static readonly string[] western={"Kit","Jonas","Ralph","Edmund"};
        internal EnemyOutfit Kit => uniform;
        internal Transform DeckGun => uniform ? stock : musket;
        internal bool BladeDrawn => blade && blade.gameObject.activeInHierarchy;
        internal bool GunDrawn => DeckGun && DeckGun.gameObject.activeInHierarchy;
        internal float WatchGap => Mathf.Max(pirate.ContactError(true),pirate.ContactError(false));
        // Both issued weapons use fitted grips. The prefab's older markers
        // differ by 5.8 mm for a musket and 7.3 mm for a pistol.
        internal float TriggerGap => Vector3.Distance(pirate.PalmAt(true),
            stock.TransformPoint((musket ? HandShape.Musket : HandShape.Pistol).wrist));

        void FitWatch(PatrolRange.WatchRole duty,int shipTier,string fleet)
        {
            uniform=pirate.GetComponent<EnemyOutfit>();
            postRole=duty;
            var basis=new GameObject("Watch weapon frame").transform;
            basis.SetParent(Root,false);
            basis.localScale=Vector3.one/Root.localScale.x;
            Transform Pivot(string label)
            {
                var pivot=new GameObject(label).transform;
                pivot.SetParent(basis,false);
                pivot.gameObject.SetActive(false);
                return pivot;
            }
            stock=Pivot("Watch firearm");
            if(duty==PatrolRange.WatchRole.Rifleman) musket=stock;
            else blade=Pivot("Watch blade");
            Issue(fleet,shipTier);
        }

        internal void Issue(string fleet,int shipTier)
        {
            StandDown();
            firearm?.DetachWatch();
            firearm=null;
            int portrait=(Recruit+Recruit/16)%4;
            string face=(fleet=="British" ? northern : western)[portrait];
            if(!uniform.Assign(fleet,postRole.ToString(),shipTier,face))
                throw new System.ArgumentException("Missing watch outfit "+fleet+" "+postRole+" "+shipTier);
        }

        void StandDown()
        {
            uniform.Stow();
            if(stock.gameObject.activeSelf) stock.gameObject.SetActive(false);
            if(blade && blade.gameObject.activeSelf) blade.gameObject.SetActive(false);
            pirate.FreeArm(false);
            pirate.FreeArm(true);
            drawAmount=0;
            edge=false;
        }

        void BeginWatchPose(Item item)
        {
            if(item==Item.Empty) { StandDown(); return; }
            if(musket && !stock.gameObject.activeSelf) stock.gameObject.SetActive(true);
        }

        void WatchPose(Item item,TaskAtSea task,float age,float since,float elevation,float kneel,in PowderKick kick,float dt)
        {
            if(item==Item.Empty) return;
            bool wantBlade=blade && Stack.IsCutlass(item);
            bool changing=uniform.Held && edge!=wantBlade;
            // Bring the occupied hand to the belt before exchanging the models.
            // An interrupted draw reverses along the same arc.
            if(changing)
            {
                drawAmount=Mathf.MoveTowards(drawAmount,0,dt*8);
                if(drawAmount<=0) changing=false;
            }
            bool swap=!changing && uniform.Held && edge!=wantBlade;
            if(!changing)
            {
                edge=wantBlade;
                if(!swap) drawAmount=Mathf.MoveTowards(drawAmount,1,dt*6);
            }
            var holder=edge ? blade : stock;
            if(!uniform.Held || uniform.Held.transform.parent!=holder)
            {
                stock.gameObject.SetActive(!edge);
                if(blade) blade.gameObject.SetActive(edge);
                var prop=uniform.ShowWeapon(holder,edge);
                if(!edge && firearm==null) firearm=new FirearmView(this,stock,prop,musket);
            }
            float raise=Mathf.SmoothStep(0,1,drawAmount);
            var belt=new Vector3(.332f,.924f,.215f);
            var low=Quaternion.Euler(48,4,12);
            if(edge)
            {
                ReloadPhase=0;
                bool cut=DeckSession.Cutting(task);
                float hit=DeckSession.ContactTime(task);
                float clock=Impact.PoseAge(age,hit);
                float lift=blockWeight;
                float wind=cut ? Ease(clock,0,.15f)*(1-Ease(clock,hit+.045f,hit+.29f)) : 0;
                bool axe=uniform.Held.family=="Axe";
                var point=new Vector3(.274f-.064f*lift,1.14f+.18f*lift,.39f+.017f*lift);
                var angle=Quaternion.Euler(-54+13*lift-(axe ? 7*(1-lift) : 0),-9-46*lift,18+90*lift);
                var turn=new Vector3(5,-13,0);
                if(task is TaskAtSea.Ready or TaskAtSea.Walk || idlePose.Inspect>0)
                {
                    point+=new Vector3(-.092f,.17f,-.04f)*idlePose.Inspect;
                    angle*=Quaternion.Euler(-17*idlePose.Inspect,-12*idlePose.Inspect,30*idlePose.Roll);
                    turn+=new Vector3(idlePose.Lean,idlePose.Turn,-3*idlePose.Weight);
                }
                if(cut)
                {
                    var pose=SwingPose(task,clock);
                    bladeRoll=wind*pose.Cant;
                    highCut*=wind;
                    point=Vector3.Lerp(point,pose.Steel.Grip,wind);
                    angle=Quaternion.Slerp(angle,pose.Steel.Turn,wind);
                    turn=Vector3.Lerp(turn,pose.Turn,wind);
                }
                if(lift>0)
                {
                    float give=Contact.Pressure;
                    turn+=new Vector3(6-15*give,-11+18*give,6+5*give)*lift;
                    point+=new Vector3(.055f,.081f,-.064f)*give;
                    angle=Quaternion.Euler(-12*give,16*give,-13*give)*angle;
                }
                if(task==TaskAtSea.Recoil)
                {
                    float check=1-Ease(age,.17f,.73f);
                    float beatBack=Beat(age,.03f,.126f,.17f,.42f);
                    point+=new Vector3(.074f,.055f,-.06f)*beatBack;
                    angle=Quaternion.Euler(-14*beatBack,11*beatBack,19*beatBack)*angle;
                    point+=new Vector3(.10f,.23f,-.07f)*check;
                    angle=Quaternion.Euler(-24*check,31*check,0)*angle;
                    turn+=new Vector3(-14,18,0)*check;
                }
                chest.Turn(turn.x,turn.y,turn.z);
                neck.Turn(-4+idlePose.Nod-idlePose.Lean,idlePose.Look-turn.y*.85f);
                // Start the hilt at the same anatomical wrist as the returned pistol.
                if(raise>=1) blade.SetLocalPositionAndRotation(point,angle);
                else
                {
                    var down=low*HandShape.Pistol.turn*Quaternion.Inverse(HandShape.Load.turn);
                    var meet=belt+low*HandShape.Pistol.wrist-down*HandShape.Load.wrist;
                    blade.SetLocalPositionAndRotation(Vector3.Lerp(meet,point,raise),
                        Quaternion.Slerp(down*Quaternion.Euler(-90,0,0),angle,raise));
                }
                pirate.FreeArm(false);
                return;
            }
            if(!musket)
            {
                float aim=shoulder;
                float drop=kneel*Boarding.KneeDrop;
                var angle=Quaternion.Euler(Mathf.Lerp(46,-elevation,aim)-kick.rise*18,Mathf.Lerp(-9,0,aim)+kick.roll*3,kick.roll*7);
                var point=Vector3.Lerp(new Vector3(.295f,.932f,.236f),
                    new Vector3(.218f,1.34f,0)+angle*Vector3.forward*(.579f-.066f*kick.slide-.046f*kick.rise),aim)-Vector3.up*drop;
                if(idlePose.Inspect>0)
                {
                    float inspect=(1-aim)*idlePose.Inspect;
                    point+=new Vector3(-.136f,.32f,.13f)*inspect;
                    angle=Quaternion.Euler(-54*inspect,-34*inspect,0)*angle*
                        Quaternion.Euler(0,0,28*idlePose.Roll*(1-aim));
                }
                stock.SetLocalPositionAndRotation(Vector3.Lerp(belt-Vector3.up*drop,point,raise),
                    Quaternion.Slerp(low,angle,raise));
                if(changing) ReloadPhase=0;
                else ReloadPhase*=raise;
            }
            firearm.PresentWatch(ReloadPhase,since);
        }

        // Sample the final frame after body recoil. Keep fingers and sleeves on
        // the same rig for swords, axes and guns, including the handover frame.
        void SeatWatchHands(float elevation,float kick)
        {
            if(!uniform.Held) return;
            if(!edge)
            {
                float shorten=shortGrip*.095f;
                if(!pirate.Motion)
                    shorten-=.04f*port+(.11f+.083f*Mathf.Clamp01(Mathf.Abs(elevation)/32))*shoulder;
                firearm.HoldWatch(ReloadPhase,shorten,shoulder*(1-.38f*kick));
                return;
            }
            var form=uniform.Held.family switch {
                "Axe"=>Grasp.Haft, "Sabre" or "CupHilt"=>Grasp.Point, _=>Grasp.Edge };
            if(!pirate.Motion)
            {
                pirate.JoinBlade(blade,true,form,gripForce,Contact,bladeRoll,highCut);
                return;
            }
            var hold=pirate.BladeHold(blade,true,form,gripForce);
            if(form==Grasp.Haft && pirate.Motion)
                hold.action.form=Grasp.ServiceAxe;
            pirate.JoinWeapon(true,hold);
        }
    }
}
