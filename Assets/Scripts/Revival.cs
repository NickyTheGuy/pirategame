using PirateGame.Shipwright;
using Unity.Netcode;
using UnityEngine;

namespace PirateGame
{
    // Only the voyage authority writes a treatment. The target is a player ID
    // or a CrewWatch berth. British sailors never enter the candidate list.
    internal struct Treatment : INetworkSerializeByMemcpy
    {
        internal const float Duration=5;
        internal ulong Target;
        internal float Seconds;
    }

    public sealed partial class DeckSession
    {
        const byte ReviveButton=32;
        const float Reach=1.58f;
        internal bool FramingRevive => treatmentView>.05f || Reviving;
        internal bool Reviving => Playing && crew.TryGetValue(LocalId,out var player) && player.Aid.Seconds>0;
        internal bool FocusedRevive => Playing && !StationLocked && !Carrying && !InMenu &&
            InHand==Item.RumBottle && !waitingMove && Patient(LocalId,LocalFeet,command.Yaw,pitch)!=0;

        // Use the same landing on clients, on the physician's approach and
        // for a dropped weapon. A boarder still has home-space coordinates
        // after crossing onto a pitching prize or climbing its quarterdeck.
        internal bool ClearLanding(Vector3 feet,Vector3 direction)
        {
            bool away=crossing.Away(feet);
            if(!away && deckWalk==null)
                return DeckLayout.RoomToFall(feet,direction,fight,Battery.EmptyMask,Range.JackalHull.BrokenStores);
            for(int i=1;i<=3;i++)
            {
                var p=feet+direction*(i*.44f);
                if(away)
                {
                    if(!crossing.Floor(p,out float y) || Mathf.Abs(feet.y-y)>.21f ||
                        fight.Stores.Blocks(crossing.There(feet),crossing.There(p),fight.BrokenStores)) return false;
                }
                else if(!deckWalk.ClearOnLevel(p.x,p.z,feet.y,feet) ||
                    Mathf.Abs(deckWalk.Surface(p)-feet.y)>.12f) return false;
            }
            return true;
        }

        readonly struct Casualty
        {
            internal readonly ulong Id;
            internal readonly Vector3 Feet,Head;

            internal Casualty(DeckSession deck,ulong id,Vector3 feet,float yaw,CharacterHealth health)
            {
                Id=id;
                Feet=feet;
                var heading=Quaternion.Euler(0,yaw,0);
                float fall=PirateModel.FallDirection(feet,heading,health.Travel,null,-1,deck);
                Head=feet+heading*Quaternion.Euler(0,fall,0)*Vector3.forward*1.15f;
            }

            internal bool Nearby(Vector3 feet,float reach) =>
                Mathf.Abs(feet.y-Feet.y)<.63f && (Head-feet).sqrMagnitude<=reach*reach;

            // Aim at the fallen body along the deck, not the standing capsule.
            internal float Miss(Vector3 eye,Vector3 look)
            {
                float nearest=float.PositiveInfinity;
                for(int i=0;i<=4;i++)
                {
                    var d=Vector3.Lerp(Feet,Head,i*.25f)+Vector3.up*.24f-eye;
                    float depth=Vector3.Dot(d,look);
                    if(depth>0) nearest=Mathf.Min(nearest,(d-depth*look).sqrMagnitude);
                }
                return nearest;
            }
        }

        bool TreatedByOther(ulong target,ulong helper)
        {
            foreach(var p in crew)
                if(p.Key!=helper && p.Value.Aid.Target==target && p.Value.Aid.Seconds>0) return true;
            for(int i=0;i<Watch.Poses.Length;i++)
                if(CrewWatch.Id(i)!=helper && Watch.Poses[i].Aid.Target==target && Watch.Poses[i].Aid.Seconds>0)
                    return true;
            return false;
        }

        Casualty FindPatient(ulong helper,Vector3 from,Vector3 look,ulong current=0)
        {
            if(fight.Routed) return default;
            bool doctor=look==Vector3.zero;
            var eye=crew.TryGetValue(helper,out var player) ? player.Pose.Eye : from+Vector3.up*EyeHeight;
            float best=doctor ? float.PositiveInfinity : .40f*.40f;
            Casualty result=default;
            void Consider(ulong id,Vector3 feet,float yaw,CharacterHealth health)
            {
                if(!OnJackal && doctor && crossing.Away(feet)) return;
                if(!health.Dead || helper==id || health.FallenFor<1.5f || TreatedByOther(id,helper)) return;
                var down=new Casualty(this,id,feet,yaw,health);
                if(!doctor && !down.Nearby(from,Reach)) return;
                float score=doctor ? (down.Head-from).sqrMagnitude :
                    down.Miss(eye,look);
                // In solo the captain takes precedence over a hire already being treated.
                if(doctor && id==current && down.Nearby(from,1.05f)) score=-1;
                if(doctor && solo && id==LocalId) score=-2;
                if(score>=best) return;
                result=down;
                best=score;
            }
            foreach(var pair in crew)
            {
                var p=pair.Value;
                Consider(pair.Key,p.Pose.Feet,p.Pose.Yaw,p.Health);
            }
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                ref var p=ref Watch.Poses[i];
                if(p.Recruit!=0) Consider(CrewWatch.Id(i),p.Feet,p.Facing,p.Health);
            }
            return result;
        }

        ulong Patient(ulong id,Vector3 from,float yaw,float tilt) =>
            FindPatient(id,from,Quaternion.Euler(tilt,yaw,0)*Vector3.forward).Id;

        void Treat(ref Treatment aid,ulong target,Inventory source,int slot,float dt)
        {
            if(target!=aid.Target) aid=new Treatment {Target=target};
            if(target==0) return;
            aid.Seconds+=dt*(Outfit?.Has(Shipwright.Part.Infirmary)==true ? 1.25f : 1);
            if(aid.Seconds+.0001f<Treatment.Duration) return;
            aid=default;
            // Recheck both ends before a single atomic spend and recovery.
            if(crew.TryGetValue(target,out var player))
            {
                if(player.Health.Dead && source.SpendRum(slot))
                {
                    player.Health.Revive();
                    player.Input=default;
                }
                return;
            }
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                ref var p=ref Watch.Poses[i];
                if(target!=CrewWatch.Id(i) || p.Recruit==0 || !p.Health.Dead || !source.SpendRum(slot)) continue;
                p.Health.Revive();
                Watch.Rejoin(i);
                Watch.Rising(i,.84f);
                return;
            }
        }

        void StepRevives(float dt)
        {
            foreach(var pair in crew)
            {
                ulong id=pair.Key;
                var p=pair.Value;
                var input=p.Input;
                if((input.Buttons & ~DeckLayout.Crouch)!=ReviveButton || input.Move.sqrMagnitude>.001f || p.Health.Disabled ||
                    p.Key<0 || p.Bag[p.Key].Kind!=Item.RumBottle || p.Weapon.Kind!=Item.RumBottle ||
                    sailing.Ship.Pilot==id || Battery.Held(id)>=0 || cargo.Load(id)!=null || WorkingCaptain(id))
                {
                    p.Aid=default;
                    continue;
                }
                var target=Patient(id,p.Pose.Feet,input.Yaw,input.Pitch);
                Treat(ref p.Aid,target,p.Bag,p.Key,dt);
                if(p.Bag[p.Key].Empty)
                {
                    SelectFirearm(p,-1);
                    if(solo) Equipped=-1;
                }
            }
        }

        // Fleet physicians join the rush. A fallen captain takes priority
        // over combat and looting. Use the normal five-second treatment and
        // spend a real bottle only when it completes.
        internal bool RescueCaptain(int i,float dt)
        {
            if(!solo || !fight.Bridged || fight.Recalling) return false;
            ref var p=ref Watch.Poses[i];
            var captain=crew[LocalId];
            int bottle=Chest.RumInHold();
            if(!captain.Health.Dead || bottle<0 || cargo.Load(CrewWatch.Id(i))!=null ||
                TreatedByOther(LocalId,CrewWatch.Id(i)))
            {
                if(p.Aid.Target==LocalId) p.Aid=default;
                return false;
            }
            var patient=new Casualty(this,LocalId,captain.Pose.Feet,captain.Pose.Yaw,captain.Health);
            bool abroad=crossing.Away(patient.Feet);
            if(abroad && advance[i]<1 && !patient.Nearby(p.Feet,1.05f))
            {
                Cross(i,dt,true);
                return true;
            }
            if(p.Aid.Target!=LocalId)
            {
                passage?.EndRescue(i);
                p.Aid=new Treatment { Target=LocalId };
                cuts[i]=default;
                swords[i]=default;
                Watch.LeaveStation(i);
            }
            // Start well inside reach. The patient's head and the deck
            // can move slightly relative to one another in the swell.
            if(patient.Nearby(p.Feet,p.Aid.Seconds>0 ? 1.05f : .78f))
            {
                p.Facing=Bearing(patient.Head-p.Feet);
                if(captain.Health.FallenFor>=1.5f)
                {
                    Treat(ref p.Aid,LocalId,Chest,bottle,dt);
                    if(p.Aid.Target==0) Watch.Rising(i,.37f);
                }
                return true;
            }
            p.Aid.Seconds=0;
            var shoulder=Vector3.Lerp(patient.Feet,patient.Head,.64f);
            if(!abroad)
            {
                if(advance[i]>=1 && (p.Feet-Landing(i)).sqrMagnitude>.15f)
                {
                    if(passage!=null) FollowPrize(i,crossing.There(p.Feet),crossing.There(Landing(i)),dt);
                    else WalkTo(i,Landing(i),dt,true);
                }
                else if(advance[i]>0) Cross(i,-dt,true);
                else Watch.Travel(i,shoulder,dt);
            }
            else if(passage!=null && (p.Feet-patient.Feet).sqrMagnitude>1.6f)
            {
                var step=passage.RescueStep(i,crossing.There(p.Feet),crossing.There(patient.Feet),dt*3.35f);
                var destination=crossing.Here(step);
                p.Facing=Bearing(destination-p.Feet);
                p.Feet=destination;
                p.Action=TaskAtSea.Walk;
            }
            else WalkTo(i,shoulder,dt,true);
            return true;
        }

        internal bool TendCrew(int i,float dt)
        {
            ref var p=ref Watch.Poses[i];
            ulong id=CrewWatch.Id(i);
            int bottle=Chest.RumInHold();
            bool free=bottle>=0 && cargo.Load(id)==null &&
                (!fight.Active || fight.Bridged && !fight.Recalling);
            var down=free ? FindPatient(id,p.Feet,default,p.Aid.Target) : default;
            if(down.Id!=p.Aid.Target)
            {
                if(p.Aid.Target!=0) Watch.Rejoin(i);
                p.Aid=new Treatment {Target=down.Id};
                if(down.Id!=0)
                {
                    Watch.LeaveStation(i);
                    if(OnJackal)
                    {
                        cuts[i]=default;
                        trips[i].Pickup=0;
                    }
                }
            }
            if(down.Id==0) return false;

            // Kneel within reach of the cheek, allowing some relative deck
            // motion once the bottle is out. The treatment clock is unchanged.
            if(down.Nearby(p.Feet,p.Aid.Seconds>0 ? 1.05f : .78f))
            {
                p.Facing=Bearing(down.Head-p.Feet);
                Treat(ref p.Aid,down.Id,Chest,bottle,dt);
                if(p.Aid.Target==0) { Watch.Rising(i,.37f); Watch.Rejoin(i); }
                return true;
            }
            p.Aid.Seconds=0;
            var shoulder=Vector3.Lerp(down.Feet,down.Head,.55f);
            if(!OnJackal)
            {
                Watch.Travel(i,shoulder,dt);
                return true;
            }
            bool across=crossing.Away(down.Feet);
            if(across && advance[i]<1)
            {
                if(p.Feet.y<0 && advance[i]==0 && Watch.WalkLane(i,CrossingPoint(i,0,0),dt)) return true;
                Cross(i,dt,true);
            }
            else if(!across && advance[i]>0) HomeForRepair(i,dt);
            else if(across)
            {
                var local=crossing.There(shoulder);
                if(!fight.OpenDeck(local)) local=crossing.There(down.Feet);
                var goal=OnDeck(crossing.There(p.Feet),local);
                WalkTo(i,crossing.Here(goal),dt,true);
            }
            else
            {
                // The existing lane tree owns deck changes and the two hatch routes.
                if(((p.Feet-down.Feet).sqrMagnitude>2.2f*2.2f || Mathf.Abs(p.Feet.y-down.Feet.y)>.63f)
                    && Watch.WalkLane(i,down.Feet,dt)) return true;
                WalkTo(i,shoulder,dt,true);
            }
            return true;
        }
    }
}
