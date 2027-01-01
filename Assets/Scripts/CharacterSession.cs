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
                if (!pair.Value.Health.Dead) shot.Test(pair.Key,pair.Value.Pose.Feet,pair.Value.Pose.Lowered);
            for (int i=0; i<Watch.Poses.Length; i++)
            {
                ref var hand = ref Watch.Poses[i];
                if (hand.Recruit != 0 && !hand.Health.Dead) shot.Test(CrewWatch.Id(i),Watch.BodyAt(i),hand.Lowered);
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
            sailor.Buffered=null;
            sailor.Input = default;
            sailor.Pose.Lowered = 0;
            sailing.Release(id);
            Battery.Release(id);
            Hull.Release(id);
        }

        // During Watch.Step only hires move. Transform defenders into the
        // player's deck once, before a crowd tries dozens of detours each.
        // A successful cut can still remove a blocker midway through a step.
        sealed class GuardPositions
        {
            readonly int[] first=new int[64];
            int[] next;
            Vector3[] feet;

            // Two-metre strips. Collect positions outside the usual deck
            // length in the end strips so long sweeps remain conservative.
            static int Strip(float z)=>Mathf.Clamp(Mathf.FloorToInt(z*.5f)+32,0,63);

            internal void Place(PatrolRange.Watchman[] line,in BoardingDeck crossing)
            {
                if(feet==null || feet.Length<line.Length)
                {
                    feet=new Vector3[line.Length];
                    next=new int[line.Length];
                }
                System.Array.Fill(first,-1);
                for(int i=0;i<line.Length;i++)
                {
                    var p=feet[i]=crossing.Here(line[i].Feet);
                    int strip=Strip(p.z);
                    next[i]=first[strip];
                    first[strip]=i;
                }
            }

            internal bool Blocks(PatrolRange.Watchman[] line,Vector3 from,Vector3 to)
            {
                const float pad=CharacterBody.Spacing+.02f;
                int end=Strip(Mathf.Max(from.z,to.z)+pad);
                for(int z=Strip(Mathf.Min(from.z,to.z)-pad);z<=end;z++)
                    for(int i=first[z];i>=0;i=next[i])
                        if(line[i].Combatant && CharacterBody.Blocks(from,to,feet[i]))return true;
                return false;
            }
        }

        readonly GuardPositions guardPositions=new();
        bool steppingBoarders;

        internal bool ClearLandingStep(ulong id,Vector3 from,Vector3 to)
        {
            if(deckWalk==null || Mathf.Abs(from.y-to.y)>.01f || (to-from).sqrMagnitude>.55f*.55f ||
                Blocked(id,from,to)) return false;
            for(int i=1;i<=4;i++)
            {
                var p=Vector3.Lerp(from,to,i*.25f);
                if(!deckWalk.ClearOnLevel(p.x,p.z,from.y,from)) return false;
            }
            return true;
        }

        internal bool Blocked(ulong id, Vector3 from, Vector3 to)
        {
            if(fight.Bridged)
            {
                var line=Range.Watch[fight.Ship];
                if(steppingBoarders)
                    return guardPositions.Blocks(line,from,to) || CrewBlocks(id,from,to);
                for(int i=0;i<line.Length;i++)
                {
                    ref var guard=ref line[i];
                    if(guard.Combatant && CharacterBody.Blocks(from,to,crossing.Here(guard.Feet))) return true;
                }
            }
            return CrewBlocks(id,from,to);
        }

        bool CrewBlocks(ulong id,Vector3 from,Vector3 to)
        {
            // Two planted feet on the rolling far deck draw closer in the
            // Jackal's horizontal plane as the hulls pitch independently.
            float clearance=CharacterBody.Spacing+(fight.Bridged && crossing.Away(to) ? .02f : 0);
            if (Range.Practice!=null && !Range.Practice[0].Health.Dead &&
                CharacterBody.Blocks(from,to,Range.Practice[0].Feet)) return true;
            bool Occupied(Vector3 feet)=>OnJackal ? CharacterBody.BlocksHatch(from,to,feet,clearance)
                : CharacterBody.Blocks(from,to,feet,clearance);
            foreach (var pair in crew)
                if (pair.Key != id && !pair.Value.Health.Dead &&
                    Occupied(pair.Value.Pose.Feet)) return true;
            for (int i=0; i<Watch.Poses.Length; i++)
            {
                ref var hand = ref Watch.Poses[i];
                if (hand.Recruit != 0 && !hand.Health.Dead && CrewWatch.Id(i) != id &&
                    (Occupied(Watch.BodyAt(i)) ||
                     id>=CrewWatch.Id(trips.Length-1) && SlideBlocked(i,from,to))) return true;
            }
            return false;
        }

        CrewPath[] hirePaths=new CrewPath[Crew.Capacity];
        CrewPath captainPath;
        CrewPath[] guardPaths;

        readonly struct Passage : IDeckPassage
        {
            readonly DeckSession session;
            readonly ulong id;
            readonly int guard;
            internal Passage(DeckSession session,ulong id,int guard)
            {
                this.session=session;
                this.id=id;
                this.guard=guard;
            }

            public bool Clear(Vector3 from,Vector3 to,bool detour)
            {
                var fight=session.fight;
                ref readonly var crossing=ref session.crossing;
                if(guard>=0)
                {
                    if(session.ClosesLanding(from,to,true) || session.ClosesSwing(guard,true,from,to)) return false;
                    if(fight.Stores.Blocks(from,to,fight.BrokenStores)) return false;
                    // Probe the direct route as well as detours. Otherwise
                    // the navigator repeatedly walks into the same mast.
                    if(fight.Plan!=null)
                    {
                        if(!fight.Plan.Floor(to,out float floor,broken:fight.BrokenStores) || Mathf.Abs(floor-from.y)>.32f) return false;
                        // The rail is still solid during pursuit, after
                        // morale breaks and as the guard returns to post.
                        if(fight.Plan.CrossesCompanionway(from,to)) return false;
                    }
                    else if(detour && !fight.OpenDeck(to)) return false;
                    var line=session.Range.Watch[fight.Ship];
                    for(int j=0;j<line.Length;j++)
                        if(j!=guard && !line[j].Health.Dead && CharacterBody.Blocks(from,to,line[j].Feet))
                            return false;
                    return !fight.Bridged || !session.CrewBlocks(0,crossing.Here(from),crossing.Here(to));
                }
                // Even a straight approach probes the full stride. Detours also
                // test deck edges and stairs, which authored routes already handle.
                bool away=crossing.Away(from);
                if(away)
                {
                    if(id!=fight.Captain && (session.ClosesLanding(crossing.There(from),crossing.There(to),false) ||
                        session.ClosesSwing(CrewWatch.Berth(id),false,crossing.There(from),crossing.There(to)))) return false;
                    var here=crossing.There(from);
                    var next=crossing.There(to);
                    if(fight.Stores.Blocks(here,next,fight.BrokenStores)) return false;
                    // On the prize, an empty-handed sailor can find wood
                    // on another file's ramp and cut off the sailor leaving
                    // that way. Keep their turn in the aisle. Porters need
                    // the full approach to their own assigned loading lane.
                    if(detour && fight.Stage==Boarding.Phase.Victory && session.gangways!=null &&
                        id!=fight.Captain && session.advance[CrewWatch.Berth(id)]>=1 &&
                        session.cargo.Load(id)==null &&
                        Mathf.Abs(here.y)<.12f && fight.Bank*(next.x-here.x)>0 &&
                        fight.Bank*(next.x-session.gangways.Aisle(fight).x)>CharacterBody.Spacing*.5f)
                        return false;
                    // A flank around another fighter is a same-deck step.
                    // Do not divert it down an open hatch into the hold.
                    // A deliberate change of deck uses the stair navigator.
                    if(fight.Plan!=null && fight.Stage is (Boarding.Phase.Storm or Boarding.Phase.Retreat) &&
                        id!=fight.Captain && session.advance[CrewWatch.Berth(id)]>=1)
                    {
                        // Test straight pursuits too. A detour can end on
                        // a tread and the next direct stride leave its side.
                        if(!fight.Plan.Floor(next,out float floor,broken:fight.BrokenStores) ||
                            Mathf.Abs(floor-here.y)>.32f ||
                            fight.Plan.CrossesCompanionway(here,next)) return false;
                    }
                }
                else if(session.Range.JackalHull.Stores.Blocks(from,to,session.Range.JackalHull.BrokenStores)) return false;
                if(detour)
                {
                    if(away)
                    {
                        if(!crossing.Floor(to,out to.y) || Mathf.Abs(to.y-from.y)>.24f) return false;
                    }
                    else if(!session.OnJackal)
                    {
                        if(!session.deckWalk.ClearOnLevel(to.x,to.z,from.y)) return false;
                    }
                    else if(DeckLayout.Opening(to.x,to.z) ||
                        !DeckLayout.Clear(to.x,to.z,from.y<0,session.Battery.EmptyMask,broken:session.Range.JackalHull.BrokenStores)) return false;
                }
                return !session.Blocked(id,from,to);
            }
        }

        internal Vector3 StepPast(ulong id,Vector3 from,Vector3 goal,float distance,int guard=-1)
        {
            var passage=new Passage(this,id,guard);
            if(guard>=0) return guardPaths[guard].Step(passage,from,goal,distance);
            if(id==fight.Captain) return captainPath.Step(passage,from,goal,distance);
            int slot=CrewWatch.Berth(id);
            return hirePaths[slot].Step(passage,from,goal,distance);
        }

        // A walking player has right of way. An idle hand can give ground
        // before the player's movement is stopped by the collision sweep.
        internal bool GiveWay(int slot,ref WatchPose hand,float dt)
        {
            foreach(var pair in crew)
            {
                var sailor=pair.Value;
                if(sailor.Health.Disabled || sailor.Input.Move.sqrMagnitude<.05f) continue;
                var offset=hand.Feet-sailor.Pose.Feet;
                if(Mathf.Abs(offset.y)>.45f || offset.sqrMagnitude>1.45f*1.45f) continue;
                var move=sailor.Input.Move;
                var heading=Quaternion.Euler(0,sailor.Input.Yaw,0)*new Vector3(move.x,0,move.y).normalized;
                var right=Vector3.Cross(Vector3.up,heading);
                float across=Vector3.Dot(right,offset);
                if(Vector3.Dot(heading,offset)<0 || Mathf.Abs(across)>.74f) continue;
                if(across<0) right=-right;
                var passage=new Passage(this,CrewWatch.Id(slot),-1);
                // Beside a gun the lane may only fit one sailor. Once
                // off-centre, lead the player through the gap instead of
                // stepping back into their path on alternate frames.
                bool file=fight.Stage==Boarding.Phase.Storm && crossing.Away(hand.Feet) && Mathf.Abs(across)>.12f;
                for(int n=0;n<3;n++)
                {
                    if(file && n==1) continue;
                    var dir=n==0 ? right : n==1 ? -right : heading;
                    var next=hand.Feet+dir*(dt*2.8f);
                    if(!passage.Clear(hand.Feet,next,true)) continue;
                    hand.Feet=next;
                    hand.Facing=Bearing(dir);
                    hand.Action=TaskAtSea.Walk;
                    return true;
                }
            }
            return false;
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
                    DeckLayout.Clear(x,z,false,Battery.EmptyMask,broken:Range.JackalHull.BrokenStores) && !Blocked(id,slot,slot)) return slot;
            }
            return preferred;
        }

        Sailor JoinDeck(ulong id)
        {
            var sailor = new Sailor();
            sailor.Bag.Issue(1);
            Respawn(id,sailor);
            return sailor;
        }

        Vector3 FleetSpawn(ulong id,PirateWalk walk)
        {
            var start=Vessel.spawn;
            if(!Blocked(id,start,start)) return start;
            for(int radius=1;radius<=8;radius++)
            for(int z=-radius;z<=radius;z++)
            for(int x=-radius;x<=radius;x++)
            {
                if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=radius) continue;
                var slot=start+new Vector3(x,0,z)*.85f;
                if(walk.Clear(slot.x,slot.z,slot.y) && !Blocked(id,slot,slot)) return slot;
            }
            return start;
        }

        // The local controller is also used by ship selection. A second
        // sailor in the same simulation still needs a separate floor, fall
        // speed and jump latch, just like a second connected player.
        PirateWalk WalkFor(ulong id,Sailor sailor) => solo && id==LocalId ? deckWalk : sailor.Walk;

        void Respawn(ulong id, Sailor sailor)
        {
            if(!OnJackal)
            {
                sailor.Walk=new PirateWalk(sailing.Hull,null,Outfit);
                if(solo && id==LocalId) deckWalk=sailor.Walk;
            }
            sailor.Pose=new Pose { Feet=OnJackal ? FreeSpawn(id,DeckLayout.Spawn(id)) : FleetSpawn(id,sailor.Walk) };
            sailor.Motion = new DeckLayout.Motion { Blocked = (from,to) => Blocked(id,from,to) };
            sailor.Health = default;
            sailor.Kick = default;
            sailor.Input = default;
        }

        void Recover(ulong id, Sailor sailor, float dt)
        {
            var delta = sailor.Health.Step(dt);
            sailor.Input = new() { Yaw=sailor.Pose.Yaw };
            if (sailor.Health.Dead) return;
            if(!OnJackal)
            {
                var walk=WalkFor(id,sailor);
                walk.Crossing=crossing;
                walk.Step(ref sailor.Pose.Feet,Vector3.zero,0,dt,delta);
                return;
            }
            sailor.Motion.Step(ref sailor.Pose.Feet,delta/(DeckLayout.Speed*dt),0,dt,Battery.EmptyMask);
        }
    }
}
