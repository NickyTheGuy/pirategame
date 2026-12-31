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
            var here=away ? crossing.There(feet) : feet;
            var along=away ? Vector3.ProjectOnPlane(crossing.Direction(direction),Vector3.up).normalized : direction;
            for(int i=1;i<=3;i++)
            {
                var local=here+along*(i*.44f);
                var p=away ? crossing.Here(local) : local;
                if(away)
                {
                    // Evaluate the slope in the casualty's own deck frame.
                    // Comparing both ends in home space can change the fall
                    // direction mid-treatment as the prize rolls underneath.
                    if(!crossing.Floor(p,out float y) || Mathf.Abs(p.y-y)>.21f ||
                        fight.Stores.Blocks(here,local,fight.BrokenStores)) return false;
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
                var facing=heading*Quaternion.Euler(0,fall,0)*Vector3.forward;
                var floor=deck.crossing;
                if(floor.Away(feet))
                {
                    var axis=Vector3.ProjectOnPlane(floor.Direction(facing),Vector3.up).normalized;
                    Head=floor.Here(floor.There(feet)+axis*1.15f);
                }
                else Head=feet+facing*1.15f;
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

        int attending=-1;
        Vector3 doctorStep,cheek;
        float roomUntil=-1,divertAfter;
        bool roomAbroad;
        void RoomForAid(int slot,bool away,Vector3 approach,Vector3 endpoint)
        {
            attending=slot;
            roomAbroad=away;
            roomUntil=AuthorityFrame.Time+.066f;
            cheek=endpoint;
            doctorStep=approach;
        }

        // After the surrender, leave space for the physician to reach
        // a downed captain. Make a short visible step on the same deck,
        // preserving the two-way collision checks and the porter's load.
        internal bool MakeRoomForAid(int slot,float dt)
        {
            if(!solo || !fight.Bridged || fight.Recalling || roomUntil<AuthorityFrame.Time ||
                slot==attending || !crew[LocalId].Health.Dead || gangways==null) return false;
            // If a loaded porter is already on the same gangway, back
            // up along the boards before stepping aside at the landing.
            bool doctorCrossing=advance[attending]<1 && PathFor(attending)==PathFor(slot) && postOf[slot]>=0;
            if(doctorCrossing && advance[slot]>0 && advance[slot]<1 && advance[slot]>advance[attending])
            {
                Cross(slot,dt,false);
                return true;
            }
            if((roomAbroad ? advance[slot]<1 : advance[slot]>0) ||
                !doctorCrossing && cargo.Load(CrewWatch.Id(slot))!=null) return false;
            ref var p=ref Watch.Poses[slot];
            var here=roomAbroad ? crossing.There(p.Feet) : p.Feet;
            // A clustered pair on successive steps still share shoulder
            // space. Compare the same standing height as the stride sweep.
            if(Mathf.Abs(here.y-doctorStep.y)>(roomAbroad ? CharacterBody.Height : .48f)) return false;
            // Give way perpendicular to the approach. Two opposed pushes
            // would cancel on the very sailor standing between the pair.
            var lane=Vector3.ClampMagnitude(cheek-doctorStep,1.48f);
            var along=Mathf.Clamp01(Vector3.Dot(here-doctorStep,lane)/Mathf.Max(.0001f,lane.sqrMagnitude));
            var gap=here-(doctorStep+lane*along);
            var face=here-cheek;
            var away=face.sqrMagnitude<gap.sqrMagnitude ? face : gap;
            away.y=0;
            if(away.sqrMagnitude>1.44f*1.44f) return false;
            if(away.sqrMagnitude<.001f) away=lane.sqrMagnitude>.02f ? Vector3.Cross(lane,Vector3.up) : Vector3.right;
            var step=away.normalized*(dt*(away.sqrMagnitude>1.08f ? 1.27f : 2.34f));
            for(int n=0;n<=8;n++)
            {
                var at=here+Quaternion.Euler(0,(n%2==0 ? -1 : 1)*((n+1)/2)*21,0)*step;
                var to=at;
                if(roomAbroad)
                {
                    if(!fight.OpenDeck(at) || fight.Plan!=null && fight.Plan.CrossesCompanionway(here,at)) continue;
                    PrizeFooting(ref at);
                    if(Mathf.Abs(at.y-here.y)>.063f) continue;
                    to=crossing.Here(at);
                    if(Blocked(CrewWatch.Id(slot),p.Feet,to)) continue;
                }
                else if(!ClearLandingStep(CrewWatch.Id(slot),here,to) &&
                    (deckWalk==null || Blocked(CrewWatch.Id(slot),here,to) ||
                     !deckWalk.ClearOnLevel(to.x,to.z,here.y,here,leaveGun:true))) continue;
                p.Action=TaskAtSea.Walk;
                p.Facing=Bearing(to-p.Feet);
                p.Feet=to;
                return true;
            }
            p.Action=TaskAtSea.Ready;
            return true;
        }

        // At the rail, the bridge query can report the end of a plank or
        // its steps above the crew. A physician already on the prize needs
        // the walkable floor at the patient's level, in that ship's frame.
        readonly struct Bedside : IDeckPassage
        {
            readonly DeckSession deck;
            readonly ulong id;

            internal Bedside(DeckSession deck,int slot)
            {
                this.deck=deck;
                id=CrewWatch.Id(slot);
            }

            public bool Clear(Vector3 from,Vector3 to,bool detour)
            {
                ref readonly var bridge=ref deck.crossing;
                var a=bridge.There(from);
                var b=bridge.There(to);
                var fight=deck.fight;
                return fight.Plan.Floor(b,out float floor,broken:fight.BrokenStores) &&
                    Mathf.Abs(floor-a.y)<.08f && !fight.Plan.CrossesCompanionway(a,b) &&
                    !fight.Stores.Blocks(a,b,fight.BrokenStores) && !deck.Blocked(id,from,to);
            }
        }

        // Pick a place beside the head instead of walking over the
        // casualty to an occupied point halfway down the body.
        Vector3 KneelingPlace(int slot,Vector3 from,in Casualty patient,bool abroad)
        {
            var head=abroad ? crossing.There(patient.Head) : patient.Head;
            var axis=(head-(abroad ? crossing.There(patient.Feet) : patient.Feet)).normalized;
            var here=abroad ? crossing.There(from) : from;
            var place=head-axis*.36f;
            float best=float.MaxValue;
            for(int n=0;n<12;n++)
            {
                var direction=Quaternion.Euler(0,n*30-90,0)*axis;
                var test=head+direction*.57f;
                if(abroad)
                {
                    if(!fight.OpenDeck(test)) continue;
                    PrizeFooting(ref test);
                    // A sailor can fall on the raised lip of a gangway.
                    // Prefer a level stance below it to climbing on the body.
                    if(Mathf.Abs(test.y-head.y)>.55f) continue;
                }
                else if(!deckWalk.ClearOnLevel(test.x,test.z,head.y,head) ||
                    Mathf.Abs(deckWalk.Surface(test)-head.y)>.12f) continue;
                float beside=Mathf.Abs(Vector3.Dot(direction,axis));
                float cost=(test-here).magnitude+.32f*beside;
                var point=abroad ? crossing.Here(test) : test;
                if(Blocked(CrewWatch.Id(slot),point,point)) cost+=3;
                if(cost>=best) continue;
                best=cost;
                place=test;
            }
            return abroad ? crossing.Here(place) : place;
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
                if(fight.Stage==Boarding.Phase.Victory && gangways!=null)
                {
                    // Clear both ends of the selected bridge before the
                    // doctor steps onto it, including the home queue.
                    if(advance[i]<.35f)
                    {
                        var ramp=gangways.Paths[PathFor(i)].Base(fight.Side)+Vector3.forward*LaneOffset(i);
                        RoomForAid(i,false,p.Feet,ramp);
                    }
                    else
                    {
                        var end=crossing.There(Landing(i));
                        var from=crossing.There(crossing.Far(PathFor(i)));
                        end+=Vector3.ProjectOnPlane(from-end,Vector3.up).normalized*.49f;
                        RoomForAid(i,true,end,crossing.There(patient.Head));
                    }
                }
                Cross(i,dt,true);
                return true;
            }
            if(fight.Stage==Boarding.Phase.Victory && passage!=null &&
                (abroad ? advance[i]>=1 : advance[i]==0))
            {
                RoomForAid(i,abroad,abroad ? crossing.There(p.Feet) : p.Feet,
                    abroad ? crossing.There(patient.Head) : patient.Head);
                if(p.Aid.Seconds<=0) doctorStep=Vector3.MoveTowards(doctorStep,cheek,.42f);
            }
            if(p.Aid.Target!=LocalId)
            {
                passage?.EndRescue(i);
                divertAfter=0;
                p.Aid=new Treatment { Target=LocalId };
                cuts[i]=default;
                swords[i]=default;
                Watch.LeaveStation(i);
            }
            // The keyed kneel places the cheek .82 m from the supporting
            // toe. Use the same .18 m of travel as a kneeler placing the
            // forward knee beside a cheek on the near side of a rail.
            if(patient.Nearby(p.Feet,p.Aid.Seconds>0 ? 1.05f : 1f))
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
                else if(deckWalk!=null && (p.Feet-patient.Head).sqrMagnitude<4.84f &&
                    Mathf.Abs(p.Feet.y-patient.Head.y)<.16f)
                {
                    var next=KneelingPlace(i,p.Feet,patient,false);
                    var proposed=StepPast(CrewWatch.Id(i),p.Feet,next,dt*3.35f);
                    if(proposed!=p.Feet && ClearLandingStep(CrewWatch.Id(i),p.Feet,proposed))
                    {
                        p.Action=TaskAtSea.Walk;
                        p.Facing=Bearing(proposed-p.Feet);
                        p.Feet=proposed;
                    }
                    else Watch.Travel(i,next,dt);
                }
                else Watch.Travel(i,shoulder,dt);
            }
            else if(passage!=null)
            {
                var here=crossing.There(p.Feet);
                var face=crossing.There(patient.Head);
                if((here-face).sqrMagnitude<4.84f && Mathf.Abs(here.y-face.y)<.56f)
                {
                    var goal=KneelingPlace(i,p.Feet,patient,true);
                    if(fight.Stage==Boarding.Phase.Victory && fight.Plan!=null && advance[i]>=1)
                    {
                        var stride=new Bedside(this,i);
                        var next=hirePaths[i].Step(stride,p.Feet,goal,dt*3.35f*DeckLayout.SprintFactor);
                        if(next!=p.Feet && stride.Clear(p.Feet,next,false))
                        {
                            p.Action=TaskAtSea.Walk;
                            p.Facing=Bearing(next-p.Feet);
                            p.Feet=next;
                        }
                        else p.Action=TaskAtSea.Ready;
                    }
                    else WalkTo(i,goal,dt,true);
                    var at=crossing.There(p.Feet);
                    PrizeFooting(ref at);
                    p.Feet=crossing.Here(at);
                    return true;
                }
                var step=passage.RescueStep(i,here,crossing.There(patient.Feet),dt*3.35f);
                var destination=crossing.Here(step);
                if(Blocked(CrewWatch.Id(i),p.Feet,destination))
                {
                    if(fight.Stage==Boarding.Phase.Victory)
                        doctorStep=here+(step-here).normalized*.46f;
                    if(AuthorityFrame.Time>=divertAfter)
                    {
                        divertAfter=AuthorityFrame.Time+.31f;
                        bool Clear(Vector3 a,Vector3 b) => !fight.Stores.Blocks(a,b,fight.BrokenStores) &&
                            !Blocked(CrewWatch.Id(i),crossing.Here(a),crossing.Here(b));
                        passage.DivertRescue(i,here,face,Clear);
                    }
                    return true;
                }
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
