using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // A moored drill uses the same uniform, grips and injury response
        // as the boarding watch when the local motion set is installed.
        PirateModel practiceModel;
        void PracticeOnDeck(bool rifleman)
        {
            var role=rifleman ? PatrolRange.WatchRole.Rifleman : PatrolRange.WatchRole.Gunner;
            Range.Practice=new[] { new PatrolRange.Watchman {
                Feet=new Vector3(-.86f,0,-2.65f),Facing=180,Role=role,Weapon=Item.Musket,Gun=-1 } };
            if(!view) return;
            practiceModel=new PirateModel(PirateModel.British(role),transform,
                duty:VoyageMotion.Available ? role : null) { HomeDeck=this };
            practiceModel.Root.localPosition=Range.Practice[0].Feet;
            practiceModel.Root.localRotation=Quaternion.Euler(0,180,0);
        }

        void StepPractice(float dt)
        {
            ref var target=ref Range.Practice[0];
            if(target.Health.HP==CharacterHealth.Maximum) target.Wounds=default;
            var delta=target.Health.StepMelee(dt,Melee.Knockback);
            if(delta!=Vector3.zero)
            {
                var next=target.Feet+delta;
                if(DeckLayout.Clear(next.x,next.z,false,Battery.EmptyMask,broken:Range.JackalHull.BrokenStores) && !DeckLayout.Opening(next.x,next.z)
                    && !Blocked(0,target.Feet,next)) target.Feet=next;
            }
            target.Reaction.Step(dt);
            if(target.Health.Staggered)
            {
                var push=new DeckLayout.Motion();
                push.Step(ref target.Feet,target.Health.Step(dt)/(DeckLayout.Speed*dt),0,dt,Battery.EmptyMask);
            }
            if(target.Health.Dead)
            {
                target.Health.Step(dt);
                if(target.Health.Remaining<=0 && !Blocked(0,target.Feet,target.Feet))
                {
                    target.Health=default;
                    target.Wounds=default;
                }
                if(target.Health.Dead)
                {
                    if(practiceModel!=null)
                    {
                        practiceModel.ShowWound(target.Health.Bullet);
                        practiceModel.ShowCuts(target.Wounds,Melee.Blood);
                        practiceModel.Fall(target.Health,target.Feet,target.Facing,null,-1);
                    }
                    return;
                }
            }
            var gaze=LocalFeet-target.Feet;
            gaze.y=0;
            if(gaze.sqrMagnitude>.01f) target.Facing=(short)Mathf.RoundToInt(Mathf.Atan2(gaze.x,gaze.z)*Mathf.Rad2Deg);
            if(practiceModel==null) return;
            var root=practiceModel.Root;
            practiceModel.Stand();
            root.localPosition=target.Feet;
            if(gaze.sqrMagnitude>.01f) root.localRotation=Quaternion.LookRotation(gaze);
            practiceModel.ShowWound(target.Health.Bullet);
            practiceModel.ShowCuts(target.Wounds,Melee.Blood);
            var flinch=Melee.Reactions ? Quaternion.Inverse(root.localRotation)*CombatMotion.BoardingFlinch(target.Health) : default;
            practiceModel.Pose(target.Health.Staggered ? TaskAtSea.Stunned : TaskAtSea.Ready,
                Sea.Time,dt,target.Reaction,weapon:target.InHand(false),meleeFlinch:flinch,impact:target.Health);
        }

        void EndPractice()
        {
            Range.Practice=null;
            if(practiceModel!=null) Destroy(practiceModel.Root.gameObject);
            practiceModel=null;
        }
    }
}
