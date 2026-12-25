using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Optional solo sparring partner. The regular voyage has no boarding yet.
        PirateModel practiceModel;
        void PracticeOnDeck()
        {
            Range.Practice=new[] { new PatrolRange.Watchman { Feet=new Vector3(-.86f,0,-2.65f), Facing=180 } };
            if(!view) return;
            practiceModel=new PirateModel(4,transform);
            practiceModel.Root.localPosition=Range.Practice[0].Feet;
            practiceModel.Root.localRotation=Quaternion.Euler(0,180,0);
        }

        void StepPractice(float dt)
        {
            ref var target=ref Range.Practice[0];
            target.Reaction.Step(dt);
            if(target.Health.Dead)
            {
                target.Health.Step(dt);
                if(target.Health.Remaining<=0 && !Blocked(0,target.Feet,target.Feet)) target.Health=default;
                if(target.Health.Dead)
                {
                    if(practiceModel!=null)
                    {
                        practiceModel.ShowWound(target.Health.Bullet);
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
            practiceModel.Pose(TaskAtSea.Ready,Sea.Time,dt,target.Reaction);
        }

        void EndPractice()
        {
            Range.Practice=null;
            if(practiceModel!=null) Destroy(practiceModel.Root.gameObject);
            practiceModel=null;
        }
    }
}
