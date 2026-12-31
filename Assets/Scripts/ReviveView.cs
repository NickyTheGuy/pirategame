using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        float treatmentView;
        int drinkSlot=-1;
        Vector3 nearEyes;
        Quaternion nearLook;

        void ResetRumView()
        {
            treatmentView=0;
            drinkSlot=-1;
            firstPerson?.HideRum();
        }

        // Keep the last grip on a manually put-away bottle. A consumed
        // bottle, changed item or incoming task clears the hands at once.
        bool LoweringRum => InHand==Item.Empty && firstPerson?.CarryingRum==true &&
            Bag!=null && (uint)drinkSlot<Bag.KeyCount && Bag[drinkSlot].Kind==Item.RumBottle;

        RumTarget Attend(Treatment aid,Vector3 helper)
        {
            PirateModel patient=null;
            if(crew.TryGetValue(aid.Target,out var player))
            {
                patient=player.Figure?.Rig;
                if(patient==null)
                {
                    var face=new Casualty(this,aid.Target,player.Pose.Feet,player.Pose.Yaw,player.Health).Head+Vector3.up*.4f;
                    return new RumTarget(face,Quaternion.Euler(-90,player.Pose.Yaw,0),helper);
                }
            }
            else for(int i=0;i<Watch.Poses.Length;i++)
                if(aid.Target==CrewWatch.Id(i)) patient=displayHands.Body(i);
            if(patient==null) return new RumTarget(helper,Quaternion.identity,helper);
            return patient.TurnForRum(aid.Seconds,helper);
        }

        // Frame the actual posed face. The authority continues to check the
        // player's ordinary aim so leaning in cannot move their interaction ray.
        void LeanOver(Sailor player,Vector3 face,float time)
        {
            var cam=eyes.transform;
            if(time>0)
            {
                treatmentView=Mathf.SmoothStep(0,1,time/1.32f);
                var along=Vector3.ProjectOnPlane(face-player.Pose.Feet,Vector3.up).normalized;
                if(along.sqrMagnitude<.1f) along=Quaternion.Euler(0,command.Yaw,0)*Vector3.forward;
                var target=face+Vector3.up*.478f-along*.326f;
                var rotation=Quaternion.LookRotation(face-target,Vector3.up);
                float blend=treatmentView<.06f ? 1 : 1-Mathf.Exp(-13*Time.deltaTime);
                nearEyes=Vector3.Lerp(nearEyes,target,blend);
                nearLook=Quaternion.Slerp(nearLook,rotation,blend);
            }
            else treatmentView=Mathf.MoveTowards(treatmentView,0,Time.deltaTime*1.32f);
            if(treatmentView>0)
                cam.SetPositionAndRotation(Vector3.Lerp(cam.position,nearEyes,treatmentView),
                    Quaternion.Slerp(cam.rotation,nearLook,treatmentView));
        }

        // A stopped treatment can mean an interruption. Only speak if the
        // patient actually got back up. Physicians address players alone.
        SailorAudio.Cue RecoveryLine(Treatment before,Treatment now,bool physician)
        {
            if(before.Seconds<PirateModel.SlapAt || before.Target==now.Target) return SailorAudio.Cue.None;
            if(crew.TryGetValue(before.Target,out var player) && !player.Health.Dead)
                return physician ? SailorAudio.Cue.GotYouCap : SailorAudio.Cue.UpFool;
            if(!physician)
                for(int i=0;i<Watch.Poses.Length;i++)
                    if(before.Target==CrewWatch.Id(i) && Watch.Poses[i].Recruit!=0 && !Watch.Poses[i].Health.Dead)
                        return SailorAudio.Cue.UpFool;
            return SailorAudio.Cue.None;
        }

        void ShowRevives()
        {
            foreach(var pair in crew)
            {
                var player=pair.Value;
                bool local=pair.Key==LocalId;
                bool stowing=local && LoweringRum;
                bool visible=(stowing || (local ? InHand : player.Weapon.Kind)==Item.RumBottle) && !Hull.Lost &&
                    !player.Health.Disabled && !WorkingCaptain(pair.Key) && cargo.Load(pair.Key)==null &&
                    sailing.Ship.Pilot!=pair.Key && Battery.Held(pair.Key)<0 &&
                    (!local || !StationLocked && !InventoryOpen && !Shipyard.IsOpen && !UsingWorkHands);
                var model=local ? firstPerson : player.Figure?.Rig;
                var line=RecoveryLine(player.Sounds.lastAid,player.Aid,physician:false);
                Reactions.Revive(ref player.Sounds,player.Aid,model?.Throat,line,local);
                float time=visible && !stowing ? player.Aid.Seconds : 0;
                var feet=player.Pose.Feet;
                var target=time>0 ? Attend(player.Aid,feet) : default;
                if(local && (time>0 || treatmentView>0)) LeanOver(player,target.Face,time);
                if(!visible)
                {
                    model?.HideRum();
                    if(local && model!=null && !WorkingCaptain(pair.Key)) model.Root.gameObject.SetActive(false);
                    continue;
                }
                if(local)
                {
                    if(!stowing) drinkSlot=Equipped;
                    model=CaptainArms();
                    model.Root.gameObject.SetActive(true);
                    model.Root.SetPositionAndRotation(feet,Quaternion.Euler(0,command.Yaw,0));
                    model.Pose(TaskAtSea.Ready,Sea.Time,Time.deltaTime);
                }
                model?.OfferRum(time,target,local ? eyes.transform : null,stowing);
                if(stowing && !model.CarryingRum) model.Root.gameObject.SetActive(false);
            }
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                var model=displayHands.Body(i);
                if(model==null) continue;
                var p=Watch.Poses[i];
                var line=RecoveryLine(model.Sounds.lastAid,p.Aid,physician:true);
                Reactions.Revive(ref model.Sounds,p.Aid,model.Throat,line);
                if(!Hull.Lost && !p.Health.Disabled && p.Aid.Seconds>0)
                    model.OfferRum(p.Aid.Seconds,Attend(p.Aid,p.Feet),null);
                else model.HideRum();
            }
        }
    }
}
