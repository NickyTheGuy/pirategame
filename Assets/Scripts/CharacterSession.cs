using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        internal CharacterHealth LocalHealth =>
            Playing && crew.TryGetValue(LocalId,out var me) ? me.Health : default;

        // The pilot's authoritative position is the stance shown at the wheel.
        // Hires keep their existing station IDs even if the other hire leaves.
        void CheckCrew(ref CharacterSweep shot)
        {
            if (Hull.Lost) return;
            foreach (var pair in crew)
                if (!pair.Value.Health.Dead) shot.Test(pair.Key,pair.Value.Pose.Feet);
            for (int i=0; i<Watch.Poses.Length; i++)
            {
                ref var hand = ref Watch.Poses[i];
                if (hand.Recruit != 0 && !hand.Health.Dead) shot.Test(CrewWatch.Id(i),Watch.BodyAt(i));
            }
        }

        internal void HitSailor(PatrolRange.Contact hit)
        {
            if ((!solo && !network.IsServer) || Hull.Lost || hit.Kind != GunCycle.Impact.Character) return;
            ulong id = hit.Sailor;
            if (!crew.TryGetValue(id,out var sailor))
            {
                Watch.Hit(id,hit.Travel,Battery,Hull);
                return;
            }
            sailor.Health.CannonHit(hit.Travel);
            ReleaseSailor(id,sailor);
        }

        void ReleaseSailor(ulong id,Sailor sailor)
        {
            sailor.Input = default;
            sailing.Release(id);
            Battery.Release(id);
            Hull.Release(id);
        }

        internal bool Blocked(ulong id, Vector3 from, Vector3 to)
        {
            if(fight.Bridged)
            {
                foreach(var guard in Range.Watch[fight.Ship])
                    if(!guard.Health.Dead && CharacterBody.Blocks(from,to,crossing.Here(guard.Feet))) return true;
            }
            return CrewBlocks(id,from,to);
        }

        bool CrewBlocks(ulong id,Vector3 from,Vector3 to)
        {
            if (Range.Practice!=null && !Range.Practice[0].Health.Dead &&
                CharacterBody.Blocks(from,to,Range.Practice[0].Feet)) return true;
            foreach (var pair in crew)
                if (pair.Key != id && !pair.Value.Health.Dead &&
                    CharacterBody.Blocks(from,to,pair.Value.Pose.Feet)) return true;
            for (int i=0; i<Watch.Poses.Length; i++)
            {
                ref var hand = ref Watch.Poses[i];
                if (hand.Recruit != 0 && !hand.Health.Dead && CrewWatch.Id(i) != id &&
                    CharacterBody.Blocks(from,to,Watch.BodyAt(i))) return true;
            }
            return false;
        }

        // Scripted deck work doesn't go through DeckLayout.Motion. Try the
        // forward step, then progressively wider steps to either side. Two
        // sailors approaching head-on both favour their own right.
        Vector3 StepPast(ulong id,Vector3 from,Vector3 goal,float distance,int guard=-1)
        {
            bool Occupied(Vector3 p)
            {
                if(guard<0) return Blocked(id,from,p);
                var line=Range.Watch[fight.Ship];
                for(int j=0;j<line.Length;j++)
                    if(j!=guard && !line[j].Health.Dead && CharacterBody.Blocks(from,p,line[j].Feet))
                        return true;
                return fight.Bridged && CrewBlocks(0,crossing.Here(from),crossing.Here(p));
            }
            var next=Vector3.MoveTowards(from,goal,distance);
            if(!Occupied(next)) return next;
            var forward=next-from;
            forward.y=0;
            if(forward.sqrMagnitude<1e-9f) return from;
            var right=Vector3.Cross(Vector3.up,forward);
            for(int turn=1;turn<=4;turn++)
            {
                float angle=turn*Mathf.PI/8;
                var along=forward*Mathf.Cos(angle);
                var across=right*Mathf.Sin(angle);
                for(int sign=1;sign>=-1;sign-=2)
                {
                    var step=from+along+across*sign;
                    if(guard>=0)
                    {
                        float x=Mathf.Abs(step.x);
                        if(x>fight.Beam-.5f || x<(fight.Tier==0 ? .86f : 1.12f) &&
                            Mathf.Abs(step.z-fight.Gate)>.55f) continue;
                    }
                    else if(crossing.Away(from))
                    {
                        if(!crossing.Floor(step,out step.y) || Mathf.Abs(step.y-from.y)>.24f) continue;
                    }
                    else if(DeckLayout.Opening(step.x,step.z)) continue;
                    else if(!DeckLayout.Clear(step.x,step.z,from.y<0,Battery.EmptyMask)) continue;
                    if(!Occupied(step)) return step;
                }
            }
            return from;
        }

        internal Vector3 FreeSpawn(ulong id, Vector3 preferred)
        {
            if (!Blocked(id,preferred,preferred)) return preferred;
            for (ulong i=1; i<=6; i++)
            {
                var slot = DeckLayout.Spawn(i);
                if (!Blocked(id,slot,slot)) return slot;
            }
            // Room for late arrivals even if all six starting positions are occupied.
            for (float z=-6.9f; z<-.9f; z+=.65f)
            for (float x=-1.3f; x<=1.31f; x+=.65f)
            {
                var slot = new Vector3(x,0,z);
                if (Mathf.Abs(x) <= DeckLayout.WidthAt(z)-.49f &&
                    DeckLayout.StationClear(x,z,false,Battery.EmptyMask) && !Blocked(id,slot,slot)) return slot;
            }
            return preferred;
        }

        Sailor JoinDeck(ulong id)
        {
            var sailor = new Sailor();
            Respawn(id,sailor);
            return sailor;
        }

        void Respawn(ulong id, Sailor sailor)
        {
            sailor.Pose = new Pose { Feet = FreeSpawn(id,DeckLayout.Spawn(id)) };
            sailor.Motion = new DeckLayout.Motion { Blocked = (from,to) => Blocked(id,from,to) };
            sailor.Health = default;
            sailor.Input = default;
        }

        void Recover(ulong id, Sailor sailor, float dt)
        {
            var delta = sailor.Health.Step(dt);
            sailor.Input = default;
            if (sailor.Health.Dead)
            {
                if (sailor.Health.Remaining <= 0 && !AwaitingResult) Respawn(id,sailor);
                return;
            }
            sailor.Motion.Step(ref sailor.Pose.Feet,delta/(DeckLayout.Speed*dt),0,dt,Battery.EmptyMask);
        }
    }
}
