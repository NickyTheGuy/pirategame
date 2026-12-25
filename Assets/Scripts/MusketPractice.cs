using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Optional solo sparring partner. The regular voyage has no boarding yet.
        PirateModel practiceModel;
        void PracticeOnDeck(bool rifleman)
        {
            var role=rifleman ? PatrolRange.WatchRole.Rifleman : PatrolRange.WatchRole.Gunner;
            Range.Practice=new[] { new PatrolRange.Watchman {
                Feet=new Vector3(-.86f,0,-2.65f),Role=role,Weapon=Item.Musket,Gun=-1 } };
            if(!view) return;
            practiceModel=new PirateModel(PirateModel.British(role),transform);
            practiceModel.Root.localPosition=Range.Practice[0].Feet;
            practiceModel.Root.localRotation=Quaternion.Euler(0,180,0);
        }

        void StepPractice(float dt)
        {
            ref var target=ref Range.Practice[0];
            if(target.Health.Dead)
            {
                target.Health.Step(dt);
                if(target.Health.Remaining<=0 && !Blocked(0,target.Feet,target.Feet)) target.Health=default;
            }
            if(practiceModel==null) return;
            var root=practiceModel.Root;
            if(root.gameObject.activeSelf==target.Health.Dead) root.gameObject.SetActive(!target.Health.Dead);
            if(!target.Health.Dead)
            {
                var gaze=LocalFeet-target.Feet;
                gaze.y=0;
                if(gaze.sqrMagnitude>.01f) root.localRotation=Quaternion.LookRotation(gaze);
                practiceModel.Pose(TaskAtSea.Ready,Sea.Time,weapon:target.InHand(false));
            }
        }

        void EndPractice()
        {
            Range.Practice=null;
            if(practiceModel!=null) Destroy(practiceModel.Root.gameObject);
            practiceModel=null;
        }
    }
}
