using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        const float SlashInterval=1.12f, ThrustInterval=2.35f;
        // Ease back to the normal closing pace before reaching blade range.
        const float CloseQuarters=2.4f;
        // Metres. Break a reload before a sprinting cut reaches the loader.
        // Wait for a wider gap before bringing the cartridge out again.
        const float BreakReload=2.65f, StartReload=3.15f, PirateRush=1.48f;
        // Measured from the service musket's stock to its socket point.
        // A full thrust ends about 1.97 m in front of the feet.
        const float InsidePoint=PatrolRange.InsidePoint, BayonetMeasure=1.83f, BayonetStart=1.96f, BayonetReach=2.06f;
        internal static bool Blocking(TaskAtSea action) => action is TaskAtSea.Block or TaskAtSea.GuardStep;
        internal const float BayonetWindup=.78f;
        internal static bool Cutting(TaskAtSea action) => action is TaskAtSea.Slash or TaskAtSea.Backcut or TaskAtSea.Chop;
        internal static bool Stabbing(TaskAtSea action) => action is TaskAtSea.Thrust or TaskAtSea.LowThrust or TaskAtSea.ButtStrike;
        internal static float ContactTime(TaskAtSea action) => action switch {
            TaskAtSea.Slash=>.38f, TaskAtSea.Backcut=>.32f, TaskAtSea.Chop=>.51f,
            TaskAtSea.ButtStrike=>.44f, TaskAtSea.LowThrust=>.62f, _=>BayonetWindup };

        // Only successful contact drives the rear foot back. Keep this
        // separate from stun so the attacker finishes the follow-through.
        struct Backstep
        {
            const float Seconds=.16f, Metres=.19f;
            readonly Vector3 retreat;
            float left;
            internal bool Active=>left>0;
            internal Backstep(Vector3 incoming)
            {
                incoming.y=0;
                retreat=-incoming.normalized*Metres;
                left=Seconds;
            }
            internal Vector3 Step(float dt)
            {
                float before=left;
                left=Mathf.Max(0,left-dt);
                return retreat*((before*before-left*left)/(Seconds*Seconds));
            }
        }

        // Keep decisions on the authority. Peers only need the existing action,
        // start time, facing and actual feet, including when a step is blocked.
        struct Footwork
        {
            internal Vector3 Goal, Pivot;
            internal float Until, DodgeAgain, Recover, StepAgain, BlockUntil, Speed;
            internal bool Evading, Orbit;
            internal int Blows, Steps;
            internal TaskAtSea Blow;
        }
        struct Defender
        {
            internal Footwork Feet;
            internal Backstep Kick;
            internal bool Empty, Withdrawing;
            internal Vector3 Shelter;
            internal float BreakUntil, SeekAgain, Sighted, ScanAgain;
            internal ulong Sight;
            internal ulong Nearest, Front;
            internal float NearestGap, FrontGap;
            internal Vector3 PatrolGoal;
            internal float PatrolUntil;
        }
        Footwork[] swords=new Footwork[Crew.Capacity];
        Defender[] defence;

        // Walk the arc at constant measure, rather than cutting through the
        // opponent's space on the chord. Recheck each tick as sailors move.
        static Vector3 AlongArc(Vector3 from,Vector3 goal,Vector3 pivot,float fraction)
            => pivot+Vector3.Slerp(from-pivot,goal-pivot,fraction);

        bool PlanStep(ref Footwork foot,Vector3 here,Vector3 threat,float now,int slot,bool evade,int guard=-1,bool withdraw=false)
        {
            var away=here-threat;
            away.y=0;
            if(away.sqrMagnitude<.01f) return false;
            float gap=away.magnitude;
            away.Normalize();
            int style=(slot*3+foot.Steps+foot.Blows+(guard<0 ? 1 : 0))%4;
            var side=Vector3.Cross(Vector3.up,away)*(style<2 ? 1 : -1);
            var pivot=here-away*gap;
            bool orbit=!evade && !withdraw;
            var passage=new Passage(this,guard<0 ? CrewWatch.Id(slot) : 0,guard);
            for(int n=0;n<(orbit ? 6 : 12);n++)
            {
                int option=n%6;
                int sign=n%2==0 ? 1 : -1;
                Vector3 goal;
                if(orbit)
                {
                    float radius=Mathf.MoveTowards(gap,guard<0 ? 1.17f : BayonetMeasure,.3f);
                    float angle=(.76f+.1f*style)*(1-.28f*(option/2))/Mathf.Max(1,radius);
                    goal=pivot+(away*Mathf.Cos(angle)+side*(sign*Mathf.Sin(angle)))*radius;
                }
                else
                {
                    // Some fighters slip across the blade, others spring back
                    // diagonally. A narrow gun lane may only allow a backstep.
                    float back=withdraw ? .96f : style switch { 0=>.18f,1=>.58f,2=>.8f,_=>.33f };
                    if(option>=2) back=option==4 ? 1 : back<.5f ? .85f : .32f;
                    var offset=away*back+side*(sign*Mathf.Sqrt(1-back*back));
                    if(option==5) offset=Vector3.forward*Mathf.Sign(away.z);
                    float length=withdraw ? Mathf.Clamp(BayonetMeasure-gap,.32f,.91f) : .81f+.05f*style;
                    goal=here+offset*(n>=6 ? .63f : 1)*length;
                    if(withdraw && (goal-pivot).magnitude<gap+.19f) continue;
                }
                if(Mathf.Abs(goal.x)>fight.Beam-.32f || !fight.OpenDeck(goal)) continue;
                bool open=true;
                var previous=here;
                for(int probe=1;probe<=12 && open;probe++)
                {
                    var at=orbit ? AlongArc(here,goal,pivot,probe/12f) : Vector3.Lerp(here,goal,probe/12f);
                    open=fight.OpenDeck(at) && Mathf.Abs(at.x)<=fight.Beam-.32f;
                    if(orbit && probe%3==0)
                    {
                        open&=passage.Clear(guard<0 ? crossing.Here(previous) : previous,guard<0 ? crossing.Here(at) : at,false);
                        previous=at;
                    }
                }
                if(!open) continue;
                if(guard<0 && InFiringLine(crossing.Here(goal))) continue;
                if(!orbit && !passage.Clear(guard<0 ? crossing.Here(here) : here,guard<0 ? crossing.Here(goal) : goal,false)) continue;
                foot.Goal=goal;
                foot.Pivot=pivot;
                foot.Orbit=orbit;
                foot.Steps++;
                foot.Evading=evade;
                foot.Speed=evade ? 3.95f+style*.23f : withdraw ? 2.95f : 1.84f+.12f*style;
                foot.Until=now+(evade ? .29f : withdraw ? .36f : .59f);
                foot.StepAgain=now+1.16f+.1f*style;
                if(evade) foot.DodgeAgain=now+2.38f+.21f*style;
                return true;
            }
            if(!evade) foot.StepAgain=now+.22f;
            return false;
        }

        // A detour is measured on a horizontal plane. After a sailor
        // reaches the prize, a sideways stride still climbs or falls with
        // that hull. Otherwise each sidestep accumulates another few mm.
        void PrizeFooting(ref Vector3 at)
        {
            if(fight.Plan==null) at.y=fight.QuarterFloor(at.z);
            else if(fight.Plan.Floor(at,out float level,avoid:false) && Mathf.Abs(level-at.y)<.34f) at.y=level;
        }

        bool TakeStep(ref Footwork foot,ref Vector3 feet,ref TaskAtSea action,int slot,float now,float dt,bool british)
        {
            if(now>=foot.Until) return false;
            var here=british ? feet : crossing.There(feet);
            if(fight.Plan==null) here.y=fight.QuarterFloor(here.z);
            float distance=Vector3.Distance(here,foot.Goal);
            var next=distance<=dt*foot.Speed ? foot.Goal : !foot.Orbit
                ? Vector3.MoveTowards(here,foot.Goal,dt*foot.Speed)
                : AlongArc(here,foot.Goal,foot.Pivot,dt*foot.Speed/distance);
            PrizeFooting(ref next);
            var point=british ? next : crossing.Here(next);
            var passage=new Passage(this,british ? 0 : CrewWatch.Id(slot),british ? slot : -1);
            if(!fight.OpenDeck(next) || !passage.Clear(feet,point,false))
            {
                foot.Until=0;
                return false;
            }
            feet=point;
            action=foot.Evading ? TaskAtSea.Dodge : now<foot.BlockUntil ? TaskAtSea.GuardStep : TaskAtSea.Circle;
            if(next==foot.Goal) foot.Until=0;
            return true;
        }

        // March along the outboard planking and cross the centreline only
        // between the two open stairwells. All goals are in British coordinates.
        Vector3 OnDeck(Vector3 feet,Vector3 goal)
        {
            if(fight.Plan!=null)
            {
                // Pick a side before reaching a mast. On the narrowest
                // deck two men pass it in opposite directions at muster.
                if(Mathf.Abs(feet.y)<.1f && Mathf.Abs(feet.x)<.82f)
                foreach(var box in fight.Plan.waist.boxes)
                {
                    if(Mathf.Abs(box.x)>.1f || (feet.z-box.z)*(goal.z-box.z)>=0 ||
                        Mathf.Abs(feet.z-box.z)>2.9f) continue;
                    float x=Mathf.Sign(goal.x)*(box.w*.5f+.36f);
                    float sideZ=Mathf.Sign(feet.z-box.z);
                    if(feet.x*Mathf.Sign(x)>box.w*.5f+.14f) sideZ=-sideZ;
                    var around=new Vector3(x,0,box.z+sideZ*(box.l*.5f+.32f));
                    if(fight.OpenDeck(around)) return around;
                }
                return new Vector3(goal.x,feet.y,goal.z);
            }
            float lane=gangways==null ? (fight.Tier==0 ? 1.06f : 1.43f) : Mathf.Abs(gangways.Aisle(fight).x);
            float side=feet.x<0 ? -1 : 1;
            float foot=fight.QuarterFoot, rim=fight.QuarterRim;
            if(goal.z<foot)
            {
                if(feet.z<=rim) return goal;
                if(feet.z>foot+.63f) goal=new Vector3(side*Mathf.Min(1.44f,lane),0,foot+.42f);
                else if(feet.z>=foot && Mathf.Abs(feet.x)>.18f) return new Vector3(0,0,foot+.38f);
                else return new Vector3(0,fight.QuarterHeight,rim-.32f);
            }
            else if(feet.z<foot+.6f)
            {
                if(feet.z<=rim && Mathf.Abs(feet.x)>.18f) return new Vector3(0,fight.QuarterHeight,rim-.35f);
                if(feet.z<foot) return new Vector3(0,0,foot+.42f);
                if(Mathf.Abs(feet.x)<.85f) return new Vector3(Mathf.Sign(goal.x)*Mathf.Min(1.44f,lane),0,foot+.42f);
            }
            if(Mathf.Abs(feet.z-fight.Gate)>.48f && Mathf.Abs(feet.x)<lane-.08f)
                return new Vector3(lane*side,feet.y,feet.z);
            if(feet.x*goal.x<0 && Mathf.Abs(feet.z-fight.Gate)>.22f)
                return new Vector3(lane*side,0,fight.Gate);
            if(Mathf.Abs(goal.z-fight.Gate)>.48f && feet.x*Mathf.Sign(goal.x)<lane-.08f)
                return new Vector3(lane*Mathf.Sign(goal.x),0,fight.Gate);
            return goal;
        }

        int[] opponent={-1,-1};
        ulong[] attackers;

        // Choose a reachable place to fight rather than walking to the
        // opponent's centre. Test both shoulders before circling behind.
        Vector3 FightingSpot(Vector3 here,Vector3 target,int guard,ulong hire=0,bool flank=false)
        {
            var direction=here-target;
            direction.y=0;
            direction.Normalize();
            float radius=guard<0 || !Range.Watch[fight.Ship][guard].Rifle ? 1.12f : BayonetMeasure;
            int preferred=(guard<0 ? CrewWatch.Berth(hire)%2==0 : guard%2==0) ? 1 : -1;
            if(flank) direction=Quaternion.Euler(0,preferred*72,0)*direction;
            var space=new Passage(this,hire,guard);
            var fallback=here;
            for(int n=0;n<12;n++)
            {
                int sign=n%2==1 ? preferred : -preferred;
                var spot=target+Quaternion.Euler(0,sign*((n+1)/2)*30,0)*direction*radius;
                spot.y=fight.Plan==null ? fight.QuarterFloor(spot.z) : here.y;
                if(!fight.OpenDeck(spot)) continue;
                var check=guard<0 ? crossing.Here(spot) : spot;
                if(!space.Clear(check,check,false)) continue;
                if(guard<0 && InFiringLine(check))
                {
                    // The passage between hatches may be only one lane wide.
                    // Don't stand in a bayonet's reach waiting for a clear flank.
                    if(fallback==here && (here-target).sqrMagnitude<=BayonetReach*BayonetReach) fallback=spot;
                    continue;
                }
                return spot;
            }
            return fallback;
        }

        bool InFiringLine(Vector3 point)
        {
            foreach(var player in crew.Values)
            {
                if(player.Health.Disabled || !Stack.IsFirearm(player.Weapon.Kind) || player.Weapon.Spent) continue;
                var local=Quaternion.Euler(0,-player.Pose.Yaw,0)*(point-player.Pose.Feet);
                if(local.z>0 && local.z<4 && Mathf.Abs(local.y)<1 && Mathf.Abs(local.x)<.53f) return true;
            }
            return false;
        }

        // With the captain still on the Jackal, keep both sides of the
        // entry clear. Any living player on the far deck can lead the push.
        bool HoldEntry(out Vector3 leader,out bool alive)
        {
            leader=fight.Entry;
            alive=false;
            foreach(var pair in crew)
            {
                var p=pair.Value;
                if(p.Health.Dead) continue;
                alive=true;
                if(!crossing.Away(p.Pose.Feet)) continue;
                var at=crossing.There(p.Pose.Feet);
                if(at.x*fight.Bank>=fight.Beam-.24f) continue;
                leader=at;
                return false;
            }
            return alive;
        }

        Vector3 LandingPost(int slot) => (gangways?.Entry(fight,PathFor(slot)) ?? fight.Entry)+Vector3.forward*
            (Mathf.Sign(LaneOffset(slot))*fight.Ahead*1.02f);

        bool FallBack(int slot,Vector3 here,Vector3 danger,out Vector3 safe)
        {
            safe=here;
            ref var hand=ref Watch.Poses[slot];
            if(hand.Health.HP>35) return false;
            float nearest=3.8f;
            var cover=here;
            void Cover(Vector3 p)
            {
                var ally=crossing.There(p);
                if(Mathf.Abs(ally.y-here.y)>.4f) return;
                var dist=Vector3.Distance(ally,here);
                if(dist>=nearest) return;
                var retreat=ally+(ally-danger).normalized*.94f;
                if(!fight.OpenDeck(retreat)) return;
                var point=crossing.Here(retreat);
                if(Blocked(CrewWatch.Id(slot),point,point)) return;
                nearest=dist;
                cover=retreat;
            }
            foreach(var player in crew.Values)
                if(!player.Health.Disabled && crossing.Away(player.Pose.Feet)) Cover(player.Pose.Feet);
            int other=Partner(slot);
            if(advance[other]>=1 && !OnRepairs(other) && Watch.Poses[other].Health.HP>35) Cover(Watch.Poses[other].Feet);
            safe=cover;
            return nearest<3.8f;
        }

        int PickOpponent(int slot,Vector3 here)
        {
            var guards=Range.Watch[fight.Ship];
            int best=-1,other=Partner(slot);
            bool hold=HoldEntry(out var lead,out bool alive);
            bool pressing=Watch.Poses[slot].Health.HP>35;
            float leash=pressing ? 6.5f : 4.5f;
            // When the captain stays home, keep one shoulder of each
            // landed pair at the plank. Let the healthier partner press
            // a nearby defender without chasing them around the ship.
            bool scout=false;
            if(hold && gangways!=null && pressing && other!=slot && advance[other]>=1 &&
                fight.Clock>7.4f+.33f*(slot%5) && !Watch.Poses[other].Health.Disabled)
            {
                int hp=Watch.Poses[slot].Health.HP;
                int cover=Watch.Poses[other].Health.HP;
                scout=hp>cover || hp==cover && slot<other;
            }
            var entry=gangways?.Entry(fight,PathFor(slot)) ?? fight.Entry;
            float cost=float.PositiveInfinity;
            for(int j=0;j<guards.Length;j++)
            {
                ref var guard=ref guards[j];
                if(guard.Health.Dead) continue;
                if(fight.Plan!=null && Mathf.Abs(guard.Feet.y-here.y)>.645f) continue;
                float score=Vector3.Distance(guard.Feet,here);
                // A defender directly above a captain in the hold is
                // still on another deck. Deal with immediate threats but
                // do not pursue a remote guard instead of following down.
                if(fight.Plan!=null && alive && !hold && Mathf.Abs(lead.y-here.y)>1.82f &&
                    score>2.12f && attackers[j]!=CrewWatch.Id(slot)) continue;
                if(hold && score>1.45f)
                {
                    float fromEntry=(guard.Feet-entry).sqrMagnitude;
                    if(fromEntry>2.55f*2.55f && (!scout || score>4.65f || fromEntry>6.2f*6.2f)) continue;
                }
                if(!hold && alive && (guard.Feet-lead).sqrMagnitude>leash*leash && score>1.6f) continue;
                // Pounce on an exposed loader, but do not run past a blade
                // already in reach or abandon the landing before the captain.
                if(score<=PatrolRange.CutReach) score-=2;
                else if(pressing && guard.Action==TaskAtSea.LoadMusket && score<4.5f) score-=1.35f;
                if(attackers[j]!=0 && attackers[j]!=CrewWatch.Id(slot))
                {
                    if(crew.ContainsKey(attackers[j]) && (guard.Feet-lead).sqrMagnitude<5)
                        score-=gangways!=null && score<3.5f ? 3.2f : 1.65f;
                    if(attackers[j]==CrewWatch.Id(other) && Watch.Poses[other].Health.HP<=35) score-=1.5f;
                }
                if(fight.Plan==null && guard.Feet.x*here.x<0) score+=Mathf.Abs(here.z-fight.Gate);
                if(opponent[slot]==j) score-=.62f;
                if(advance[other]>=1 && !Watch.Poses[other].Health.Dead && opponent[other]==j) score+=1.6f;
                if(guard.Health.HP<=PatrolRange.CutDamage(Item.Cutlass)) score-=.85f;
                if(score>=cost) continue;
                best=j;
                cost=score;
            }
            return best;
        }

        static bool Connects(Vector3 aim,Vector3 offset,float reach)
        {
            if(offset.sqrMagnitude>reach*reach) return false;
            offset.y=aim.y=0;
            return Vector3.Dot(aim.normalized,offset.normalized)>.84f;
        }

        // A point travels down one narrow line. A longer reach must not
        // make a thrust sweep a wider arc than a sword cut.
        static bool ThrustConnects(Vector3 aim,Vector3 offset)
        {
            if(offset.sqrMagnitude<InsidePoint*InsidePoint || !Connects(aim,offset,BayonetReach)) return false;
            aim.y=offset.y=0;
            return Mathf.Abs(Vector3.Cross(aim.normalized,offset).y)<.38f;
        }

        static bool GuardConnects(TaskAtSea action,Vector3 aim,Vector3 offset) =>
            Cutting(action) ? Connects(aim,offset,PatrolRange.CutReach+.1f) :
            action==TaskAtSea.ButtStrike ? Connects(aim,offset,PatrolRange.StockReach) : ThrustConnects(aim,offset);

        // Keep the original cone for damage. A sailor can shift weight
        // over the forward boot while a moving opponent crosses that cone.
        // Turn only during the gather. A dodge still beats the fixed line.
        static float FollowShoulder(float bearing,Vector3 line,Vector3 other,float left)
        {
            line.y=other.y=0;
            if(line.sqrMagnitude<.01f || other.sqrMagnitude<.01f || left<.012f || left>.31f) return bearing;
            float axis=Bearing(line);
            float desired=Mathf.Clamp(Mathf.DeltaAngle(axis,Bearing(other)),-13,13);
            float u=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.31f,.084f,left));
            return Mathf.MoveTowardsAngle(bearing,axis+desired*u,Time.fixedDeltaTime*102);
        }

        bool FinishCut(int slot,Vector3 here,float now)
        {
            ref var cut=ref cuts[slot];
            if(cut.Target==0) return false;
            ref var pirate=ref Watch.Poses[slot];
            pirate.Action=swords[slot].Blow;
            ref var guard=ref Range.Watch[fight.Ship][(int)cut.Target-1];
            var offset=guard.Feet-here;
            if(now<cut.Contact)
            {
                if(pirate.Action==TaskAtSea.Slash && !guard.Health.Disabled)
                {
                    var start=crossing.Here(here+cut.Direction)-pirate.Feet;
                    pirate.Facing=FollowShoulder(pirate.Facing,start,crossing.Here(guard.Feet)-pirate.Feet,cut.Contact-now);
                }
                return true;
            }
            if(!guard.Health.Dead && Connects(cut.Direction,offset,PatrolRange.CutReach+.1f) &&
                OpenContact(slot,false,here,guard.Feet,pirate.Action))
            {
                int full=PatrolRange.CutDamage(Item.Cutlass);
                int damage=CharacterHealth.MeleeDamage(full,Blocking(guard.Action),guard.Facing,offset);
                float across=pirate.Action==TaskAtSea.Chop ? 0 : pirate.Action==TaskAtSea.Backcut ? .55f : -.55f;
                // Hires aim their committed cut at the torso. Express the
                // contact in the defender's facing, like the player trace.
                var stroke=damage<full ? PatrolRange.Stroke.Block : pirate.Action==TaskAtSea.Chop ?
                    PatrolRange.Stroke.Chop : pirate.Action==TaskAtSea.Backcut ? PatrolRange.Stroke.Return : PatrolRange.Stroke.Cut;
                var axis=Vector3.ProjectOnPlane(offset,Vector3.up).normalized;
                var entry=ContactPlace(pirate.Action,offset,Boarding.KneeDrop*guard.Crouch(now),cut.Direction);
                if(pirate.Action!=TaskAtSea.Slash) entry+=Vector3.Cross(Vector3.up,axis)*(.16f*across);
                var local=Quaternion.Euler(0,-guard.Facing,0);
                guard.TakeBlade(damage,offset,across,stroke,new BulletMark(local*entry,local*axis));
                var at=guard.Feet+entry;
                if(damage<full) at=guard.Feet+Vector3.up*1.32f-offset.normalized*.38f;
                CombatSound(damage<full ? CombatCue.BlockedCut : CombatCue.Cut,crossing.Here(at),
                    attacker:slot,watchman:(int)cut.Target-1);
                if(guard.Health.Dead) guard.Reaction=default;
                var hand=Hands.Find(pirate.Recruit);
                hand.RecordWork(Duty.Sailor,SlashInterval);
                hand.RecordService(SlashInterval);
            }
            else CombatSound(CombatCue.MissedCut,pirate.Feet+Vector3.up);
            cut=default;
            return true;
        }

        bool GuardHire(int slot,Vector3 here,float now,float dt)
        {
            ref var hand=ref Watch.Poses[slot];
            ref var foot=ref swords[slot];
            for(int j=0;j<stabs.Length;j++)
            {
                ref var thrusting=ref stabs[j];
                var guard=Range.Watch[fight.Ship][j];
                float left=thrusting.Contact-now;
                if(thrusting.Target!=CrewWatch.Id(slot) || left>.34f || guard.Health.Disabled) continue;
                // A second attacker can arrive at the end of a committed
                // follow-through. Turn into the guard rather than crediting
                // an instant block through the back of the defender.
                float threat=Bearing(crossing.Here(guard.Feet)-hand.Feet);
                hand.Facing=Mathf.MoveTowardsAngle(hand.Facing,threat,dt*405);
                if(foot.Evading && TakeStep(ref foot,ref hand.Feet,ref hand.Action,slot,now,dt,false)) return true;
                if(!GuardConnects(guard.Action,thrusting.Direction,hand.Feet-crossing.Here(guard.Feet))) continue;
                if(left>.14f && now>=foot.DodgeAgain && (now<braceAgain[slot] || (foot.Blows+slot+foot.Steps)%3!=0) &&
                    PlanStep(ref foot,here,guard.Feet,now,slot,true))
                {
                    nextCut[slot]=Mathf.Max(nextCut[slot],thrusting.Contact+.08f);
                    return TakeStep(ref foot,ref hand.Feet,ref hand.Action,slot,now,dt,false);
                }
                foot.Until=0;
                if(now<braceAgain[slot] || left>.24f)
                {
                    hand.Action=TaskAtSea.Block;
                    return true;
                }
                hand.ActionStart=thrusting.Contact-.24f;
                hand.Action=TaskAtSea.Guard;
                return true;
            }
            return false;
        }

        // Follow a captain who has gone through a hatch or moved past
        // the gun carriages. Stay on the same flight until its landing.
        void FollowPrize(int slot,Vector3 here,Vector3 lead,float dt)
        {
            ref var sailor=ref Watch.Poses[slot];
            var next=passage.Next(here,lead);
            // On a steep stair give the trailing boot a chance to clear
            // each tread. Restore the normal pace on the flat landing.
            float stride=dt*(Mathf.Abs(next.y-here.y)>.032f ? 1.824f : 3.35f);
            var at=Vector3.MoveTowards(here,next,stride);
            if(!fight.Plan.Floor(at,out float y) || Mathf.Abs(y-here.y)>.35f) return;
            at.y=y;
            var destination=crossing.Here(at);
            if(Blocked(CrewWatch.Id(slot),sailor.Feet,destination))
            {
                // A following file may have to pass a stationary fighter.
                var step=crossing.There(StepPast(CrewWatch.Id(slot),sailor.Feet,crossing.Here(next),stride));
                if(!fight.Plan.Floor(step,out step.y,broken:fight.BrokenStores) || Mathf.Abs(step.y-here.y)>.35f) return;
                destination=crossing.Here(step);
            }
            sailor.Facing=Bearing(destination-sailor.Feet);
            sailor.Feet=destination;
            sailor.Action=TaskAtSea.Walk;
        }

        void Attack(int slot,float dt)
        {
            ref var pirate=ref Watch.Poses[slot];
            var guards=Range.Watch[fight.Ship];
            var here=crossing.There(pirate.Feet);
            PrizeFooting(ref here);
            pirate.Feet=crossing.Here(here);
            float now=AuthorityFrame.Time;
            ref var foot=ref swords[slot];
            if(FinishCut(slot,here,now)) return;
            if(now<foot.Recover)
            {
                pirate.Action=foot.Blow;
                // During the tail of the follow-through, turn towards an
                // incoming stroke that will arrive AFTER recovery. Do not
                // start a parry, dodge or new attack during that recovery.
                if(foot.Recover-now<.169f)
                {
                    float earliest=now+.336f;
                    float face=pirate.Facing;
                    for(int j=0;j<stabs.Length;j++)
                    {
                        ref var incoming=ref stabs[j];
                        if(incoming.Target!=CrewWatch.Id(slot) || incoming.Contact<foot.Recover ||
                            incoming.Contact>earliest || guards[j].Health.Disabled) continue;
                        var line=crossing.Here(guards[j].Feet)-pirate.Feet;
                        if(!GuardConnects(guards[j].Action,incoming.Direction,-line)) continue;
                        earliest=incoming.Contact;
                        face=Bearing(line);
                    }
                    pirate.Facing=Mathf.MoveTowardsAngle(pirate.Facing,face,dt*356);
                }
                return;
            }
            if(ClearLanding(slot,false,here,dt)) return;
            if(GuardHire(slot,here,now,dt)) return;
            int foe=opponent[slot]=PickOpponent(slot,here);
            if(foe<0)
            {
                var post=LandingPost(slot);
                if(!HoldEntry(out var lead,out bool alive) && alive)
                {
                    if(passage!=null && (Mathf.Abs(lead.y-here.y)>.25f || (here-lead).sqrMagnitude>16))
                    {
                        FollowPrize(slot,here,lead,dt);
                        return;
                    }
                    var beside=lead+Vector3.forward*Mathf.Sign(LaneOffset(slot));
                    post=fight.OpenDeck(beside) ? beside : Vector3.MoveTowards(lead,here,1);
                }
                else if(alive && (Mathf.FloorToInt(fight.Clock/2.35f)+slot)%2==0)
                {
                    // Check alternate flanks while waiting for a player.
                    // Never walk up the middle of the captain's firing lane.
                    var edge=post+Vector3.forward*(fight.Ahead*Mathf.Sign(LaneOffset(slot))*1.16f);
                    if(fight.OpenDeck(edge) && !InFiringLine(crossing.Here(edge))) post=edge;
                }
                if((here-post).sqrMagnitude>.1f) WalkTo(slot,crossing.Here(OnDeck(here,post)),dt,sprint:(here-post).sqrMagnitude>CloseQuarters*CloseQuarters);
                else
                {
                    pirate.Facing=Bearing(crossing.Here(new Vector3(0,0,fight.Gate))-pirate.Feet);
                    if(GiveWay(slot,ref pirate,dt)) { pirate.Action=TaskAtSea.GuardStep; return; }
                }
                pirate.Action=pirate.Action==TaskAtSea.Walk ? TaskAtSea.Charge : TaskAtSea.Block;
                return;
            }
            ref var guard=ref guards[foe];
            Vector3 toward=crossing.Here(guard.Feet)-pirate.Feet;
            pirate.Facing=Bearing(toward);
            pirate.Action=now<foot.BlockUntil ? TaskAtSea.Block : TaskAtSea.Fence;
            bool inReach=toward.sqrMagnitude<=PatrolRange.CutReach*PatrolRange.CutReach;
            // Leave the captain a lane even when wounded or waiting on the
            // next cut. Never turn away from a committed exchange to do it.
            if(toward.sqrMagnitude>BayonetReach*BayonetReach && now>=foot.Until && GiveWay(slot,ref pirate,dt))
            {
                pirate.Facing=Bearing(toward);
                pirate.Action=TaskAtSea.GuardStep;
                foot.Until=0;
                return;
            }
            if((!inReach || now<nextCut[slot]-.4f) && FallBack(slot,here,guard.Feet,out var cover))
            {
                if((cover-here).sqrMagnitude>.12f) WalkTo(slot,crossing.Here(OnDeck(here,cover)),dt,sprint:toward.sqrMagnitude>CloseQuarters*CloseQuarters);
                pirate.Action=pirate.Action==TaskAtSea.Walk ? TaskAtSea.Charge : TaskAtSea.Block;
                return;
            }
            // Shift weight off the last cut and open a different line for the next.
            if(foot.Recover>0)
            {
                foot.Recover=0;
                if(toward.sqrMagnitude<2.05f*2.05f && now+.24f<nextCut[slot] && !foot.Evading)
                {
                    if((slot+foot.Blows)%2==0) foot.BlockUntil=nextCut[slot];
                    if(now>=foot.StepAgain && (slot+foot.Blows)%3!=0)
                        PlanStep(ref foot,here,guard.Feet,now,slot,false);
                }
            }
            // A ready cutter drives straight in. Keep a real dodge, but
            // don't finish a leisurely orbit while the blade is ready.
            bool press=pirate.Health.HP>35 && now>=nextCut[slot];
            if(press && !foot.Evading) foot.Until=0;
            if(TakeStep(ref foot,ref pirate.Feet,ref pirate.Action,slot,now,dt,false)) return;
            if(!press && Blocking(guard.Action) && now>=foot.StepAgain && toward.sqrMagnitude<1.72f*1.72f &&
                PlanStep(ref foot,here,guard.Feet,now,slot,false) &&
                TakeStep(ref foot,ref pirate.Feet,ref pirate.Action,slot,now,dt,false)) return;
            if(!inReach)
            {
                var spot=FightingSpot(here,guard.Feet,-1,CrewWatch.Id(slot));
                var goal=crossing.Here(OnDeck(here,spot));
                float slow=press ? PirateRush : CloseQuarters;
                WalkTo(slot,goal,dt,sprint:toward.sqrMagnitude>slow*slow);
                pirate.Action=pirate.Action==TaskAtSea.Walk ? TaskAtSea.Charge : TaskAtSea.Block;
                if(toward.sqrMagnitude<slow*slow && pirate.Action==TaskAtSea.Charge)
                {
                    pirate.Action=now<foot.BlockUntil ? TaskAtSea.GuardStep : TaskAtSea.Circle;
                    pirate.Facing=Bearing(toward);
                }
                return;
            }
            if(now<nextCut[slot]) { pirate.Action=TaskAtSea.Block; return; }
            // Each hire cycles three cuts. Change the take on the next pass.
            pirate.Take=(byte)((foot.Blows/3+slot)%CombatMotion.TakeCount);
            var stroke=((foot.Blows+slot)%3) switch {
                0=>TaskAtSea.Slash, 1=>TaskAtSea.Backcut, _=>TaskAtSea.Chop };
            if(!ChooseStroke(slot,false,here,guard.Feet,pirate.Take,ref stroke))
            {
                pirate.Action=TaskAtSea.Block;
                nextCut[slot]=now+.12f+.037f*(slot%4);
                if(now>=foot.StepAgain && PlanStep(ref foot,here,guard.Feet,now,slot,false))
                {
                    nextCut[slot]=Mathf.Max(nextCut[slot],foot.Until);
                    TakeStep(ref foot,ref pirate.Feet,ref pirate.Action,slot,now,dt,false);
                }
                return;
            }
            pirate.ActionStart=now;
            foot.Evading=false;
            pirate.Action=foot.Blow=stroke;
            foot.Blows++;
            float contact=now+ContactTime(foot.Blow);
            foot.Recover=contact+.29f;
            nextCut[slot]=contact+SlashInterval-.22f;
            cuts[slot]=new Strike { Target=(ulong)(foe+1), Contact=contact, Direction=guard.Feet-here };
        }

        // Count assignments once per tick instead of scanning the entire
        // garrison again for every possible pirate on a crowded gun deck.
        readonly System.Collections.Generic.Dictionary<ulong,int> pressure=new();
        void AssignThreat(int slot,ulong target)
        {
            var prior=attackers[slot];
            if(prior==target) return;
            if(prior!=0 && pressure.TryGetValue(prior,out var old)) pressure[prior]=old-1;
            if(target!=0)
            {
                pressure.TryGetValue(target,out int count);
                pressure[target]=count+1;
            }
            attackers[slot]=target;
        }

        // Make one decision from the whole line before anyone moves. Each
        // pirate draws the closest local defender, even if that sailor is
        // partway through a reload. A second pirate can rush the rear file.
        void FormLine(PatrolRange.Watchman[] guards,bool british)
        {
            for(int i=0;i<guards.Length;i++)
            {
                ref var d=ref defence[i];
                d.Front=d.Nearest=0;
                d.FrontGap=d.NearestGap=float.PositiveInfinity;
            }
            void Approach(ulong id,Vector3 feet)
            {
                if(!crossing.Away(feet)) return;
                var pirate=crossing.There(feet);
                int front=-1;
                float best=float.PositiveInfinity;
                for(int i=0;i<guards.Length;i++)
                {
                    ref var guard=ref guards[i];
                    if(guard.Health.Disabled) continue;
                    bool escort=AtStern(i);
                    if(!british && !escort && !OnQuarterdeck(i)) continue;
                    var offset=pirate-guard.Feet;
                    if(fight.Plan!=null && Mathf.Abs(offset.y)>1.32f) continue;
                    float gap=offset.sqrMagnitude;
                    if(escort)
                    {
                        if((pirate-captainPost).sqrMagnitude>5.5f*5.5f && gap>StartReload*StartReload) continue;
                    }
                    else if(fight.Plan!=null && landingOrder[i]<0 && gap>8*8) continue;
                    ref var d=ref defence[i];
                    if(gap<d.NearestGap) { d.Nearest=id; d.NearestGap=gap; }
                    if(i!=watchCaptain && gap<best) { best=gap; front=i; }
                }
                if(front<0 || best>=defence[front].FrontGap) return;
                defence[front].Front=id;
                defence[front].FrontGap=best;
            }
            foreach(var pair in crew)
                if(!pair.Value.Health.Dead) Approach(pair.Key,pair.Value.Pose.Feet);
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                ref var p=ref Watch.Poses[i];
                if(p.Recruit!=0 && !p.Health.Dead) Approach(CrewWatch.Id(i),p.Feet);
            }
        }

        bool ChooseBoarder(int slot,bool engaged,Vector3 feet,out ulong target,out Vector3 position)
        {
            ref var d=ref defence[slot];
            if(engaged && d.Nearest!=0)
            {
                target=d.Front!=0 && d.NearestGap>BreakReload*BreakReload ? d.Front : d.Nearest;
                if(BoarderPosition(target,out position))
                {
                    attackers[slot]=target;
                    return true;
                }
            }
            ulong found=0;
            float nearest=float.PositiveInfinity;
            Vector3 point=default;
            bool levels=fight.Plan!=null && engaged;
            bool reserve=levels && landingOrder[slot]<0;
            // The larger weather batteries can cover more than the
            // nearest two gun ports once the first file has landed.
            float reach=levels ? Mathf.Max(8,2*fight.Beam) : 8;
            float y=levels ? crossing.There(feet).y : 0;
            void Consider(ulong id,Vector3 p)
            {
                if(fight.Stage==Boarding.Phase.Retreat && !crossing.Away(p)) return;
                if(p.y<0 && !crossing.Away(p)) return;
                if(reserve && (feet-p).sqrMagnitude>reach*reach) return;
                if(levels && Mathf.Abs(crossing.There(p).y-y)>1.32f) return;
                float d=Vector3.Distance(feet,p);
                if(engaged && d<=1.65f)
                {
                    d-=2;
                    // Do not all lunge at the same body when another pirate
                    // is beside it. Committed blows retain their original mark.
                    if(gangways!=null && pressure.TryGetValue(id,out int close))
                        d+=1.25f*(close-(attackers[slot]==id ? 1 : 0));
                }
                else if(engaged)
                {
                    if(!crossing.Away(p)) d+=12;
                    if(attackers[slot]==id) d-=.85f;
                    if(pressure.TryGetValue(id,out int count)) d+=1.35f*(count-(attackers[slot]==id ? 1 : 0));
                    if(gangways!=null && crew.ContainsKey(id) && crossing.Away(p))
                    {
                        // Meet the escort first if it blocks the route to the captain.
                        foreach(var hand in Watch.Poses)
                            if(hand.Recruit!=0 && !hand.Health.Disabled && (hand.Feet-p).sqrMagnitude<4 &&
                                (hand.Feet-feet).sqrMagnitude<(p-feet).sqrMagnitude)
                            { d+=2; break; }
                    }
                }
                if(d>=nearest) return;
                nearest=d;
                found=id;
                point=p;
            }
            foreach(var pair in crew)
                if(!pair.Value.Health.Dead) Consider(pair.Key,pair.Value.Pose.Feet);
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                ref var p=ref Watch.Poses[i];
                if(p.Recruit!=0 && !p.Health.Dead) Consider(CrewWatch.Id(i),p.Feet);
            }
            AssignThreat(slot,engaged ? found : 0);
            target=found;
            position=point;
            return found!=0;
        }

        void WoundBoarder(ulong id,int damage,Vector3 d,bool melee=false)
        {
            if(crew.TryGetValue(id,out var sailor))
            {
                if(melee) sailor.Health.MeleeHit(damage,d);
                else sailor.Health.Damage(damage,d);
                if(sailor.Health.Dead) ReleaseSailor(id,sailor);
                return;
            }
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                if(id!=CrewWatch.Id(i)) continue;
                ref var p=ref Watch.Poses[i];
                if(melee) p.Health.MeleeHit(damage,d);
                else p.Health.Damage(damage,d);
                if(p.Health.Dead) Hull.Release(id);
            }
        }

        bool Guarding(ulong id)
        {
            if(crew.TryGetValue(id,out var player)) return player.Weapon.Guarding;
            for(int i=0;i<Watch.Poses.Length;i++)
                if(id==CrewWatch.Id(i)) return Blocking(Watch.Poses[i].Action);
            return false;
        }

        void StrikeBoarder(ulong target,Vector3 travel)
        {
            if(crew.TryGetValue(target,out var player))
            {
                player.Health.ButtStrike(player.Weapon.Guarding,player.Pose.Yaw,travel);
                player.Weapon.Thrust=player.Weapon.Remaining=0;
                player.Weapon.Guarding=false;
                return;
            }
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                if(target!=CrewWatch.Id(i)) continue;
                ref var hand=ref Watch.Poses[i];
                hand.Health.ButtStrike(Blocking(hand.Action),hand.Facing,travel);
                hand.Action=TaskAtSea.Stunned;
                cuts[i]=default;
                swords[i]=default;
            }
        }

        internal bool ShoveHire(int i,Vector3 delta)
        {
            ref var feet=ref Watch.Poses[i].Feet;
            if(!crossing.Away(feet)) return false;
            var next=feet+delta;
            if(crossing.Floor(next,out next.y) && Mathf.Abs(next.y-feet.y)<.24f &&
                !Blocked(CrewWatch.Id(i),feet,next)) feet=next;
            return true;
        }

        void ShoveGuard(int i,Vector3 delta)
        {
            ref var feet=ref Range.Watch[fight.Ship][i].Feet;
            var next=feet+delta;
            if(new Passage(this,0,i).Clear(feet,next,true)) feet=next;
        }

        int ThrustDamage(ulong target,Vector3 offset)
        {
            if(!Guarding(target)) return PatrolRange.BayonetDamage;
            float yaw=crew.TryGetValue(target,out var player) ? player.Pose.Yaw :
                Watch.Poses[CrewWatch.Berth(target)].Facing;
            return CharacterHealth.MeleeDamage(PatrolRange.BayonetDamage,true,yaw,offset);
        }

        int watchCaptain=-1, portEscort=-1, starboardEscort=-1;
        Vector3 captainPost, portPost, starboardPost;

        bool AtStern(int i) => watchCaptain>=0 && (i==watchCaptain || i==portEscort || i==starboardEscort)
            && !Range.Watch[fight.Ship][watchCaptain].Health.Dead;

        void PostEscort(PatrolRange.Watchman[] guards)
        {
            watchCaptain=System.Array.FindIndex(guards,g=>g.Role==PatrolRange.WatchRole.Captain && !g.Health.Dead);
            portEscort=starboardEscort=-1;
            if(watchCaptain<0) return;
            var plan=fight.Plan;
            captainPost=plan?.posts[watchCaptain].at ?? guards[watchCaptain].Feet;
            int Pick(int side,out Vector3 station)
            {
                int best=-1;
                float cost=float.PositiveInfinity;
                station=captainPost+new Vector3(side*1.04f,0,1.27f);
                for(int i=0;i<guards.Length;i++)
                {
                    ref var g=ref guards[i];
                    if(g.Health.Disabled || i==portEscort || i==watchCaptain) continue;
                    // The four-person watch has one musket and one cutlass.
                    if(!g.Rifle && (guards.Length!=4 || g.Role!=PatrolRange.WatchRole.Gunner)) continue;
                    if(plan!=null && plan.posts[i].deck!=plan.posts[watchCaptain].deck) continue;
                    float score=(g.Feet-station).sqrMagnitude+(g.Rifle ? 0 : 1000);
                    if(score<cost) { best=i; cost=score; }
                }
                if(best>=0 && plan!=null)
                {
                    // Fit beside the wheel, clear of the stair and gun boxes.
                    Vector3? detour=null;
                    for(int n=0;n<12;n++)
                    {
                        float ahead=captainPost.y==0 && guards.Length>4 ? 2.25f : 1.15f;
                        var point=captainPost+new Vector3(side*(.92f+n%3*.46f),0,ahead+n/3*.47f);
                        if(!plan.Floor(point,out float y) || Mathf.Abs(y-point.y)>.1f) continue;
                        var route=new Passage(this,0,best);
                        if(!route.Clear(point,point,false)) continue;
                        // Pick a post reachable on this deck. A clear spot on
                        // the other side of a locker can strand the escort.
                        detour??=point;
                        var from=guards[best].Feet;
                        bool clear=true;
                        while((point-from).sqrMagnitude>.01f)
                        {
                            var to=Vector3.MoveTowards(from,point,.15f);
                            if(!route.Clear(from,to,false)) { clear=false; break; }
                            from=to;
                        }
                        if(!clear) continue;
                        station=point;
                        return best;
                    }
                    // A distant rifleman needs a detour to the stern even
                    // when none of the obvious posts have a straight path.
                    var home=plan.posts[best].at;
                    station=Mathf.Abs(home.z-captainPost.z)>3 || (home.x-captainPost.x)*side<=0
                        ? detour??home : home;
                }
                return best;
            }
            portEscort=Pick(-1,out portPost);
            starboardEscort=Pick(1,out starboardPost);
        }

        // Two flanks along the gun lanes, with a second line looking across
        // the gap between stairwells. Wider ships have room for deeper files.
        BoardingPassage passage;
        int[] landingOrder;
        void AssignLanding(PatrolRange.Watchman[] guards)
        {
            guardRoom=new SwingRoom[guards.Length];
            crewRoom=new SwingRoom[Watch.Poses.Length];
            passage=fight.Plan==null ? null : new BoardingPassage(fight.Plan);
            PostEscort(guards);
            if(fight.Plan==null) return;
            landingOrder=new int[guards.Length];
            System.Array.Fill(landingOrder,-1);
            // A pair covers each extra lane of the broadest batteries.
            // Use the actual weather watch, never create new defenders.
            int pickets=(fight.Commission%10) switch { 9=>12, 8=>10, 6 or 7=>8, _=>6 };
            for(int n=0;n<Mathf.Min(pickets,guards.Length);n++)
            {
                float best=float.PositiveInfinity;
                int chosen=-1;
                var at=LandingGuard(n);
                for(int i=0;i<guards.Length;i++)
                {
                    if(AtStern(i) || landingOrder[i]>=0 || guards[i].Health.Disabled || Mathf.Abs(guards[i].Feet.y)>.3f) continue;
                    float d=(guards[i].Feet-at).sqrMagnitude;
                    if(d<best){best=d;chosen=i;}
                }
                if(chosen>=0) landingOrder[chosen]=n;
            }
        }
        Vector3 LandingGuard(int n)
        {
            float lane=Mathf.Max(.82f,fight.Beam-2.73f);
            float x=n>=4 ? -lane : n>=2 ? lane*.56f : lane;
            var at=new Vector3(x*fight.Bank,0,fight.Gate+(n%2==0 ? -1 : 1)*(n>=2 && n<4 ? 2.65f : 1.45f));
            if(n>=6)
            {
                float wing=n<10 ? lane : -lane;
                at.x=fight.Bank*wing;
                at.z=fight.Gate+(n%2==0 ? -1 : 1)*(n is 8 or 9 ? 7.9f : 5.2f);
                if(!fight.OpenDeck(at)) at.x*=.6f;
            }
            if(!fight.OpenDeck(at)) at.z=fight.Gate+(n%2==0?-1:1)*.85f;
            return at;
        }
        Vector3 Perimeter(int slot)
        {
            if(AtStern(slot)) return slot==watchCaptain ? captainPost : slot==portEscort ? portPost : starboardPost;
            if(fight.Plan!=null) return landingOrder[slot]>=0 ? LandingGuard(landingOrder[slot]) :
                fight.Plan.posts[slot].at;
            int pair=slot/2;
            float lane=fight.Tier==0 ? 1.04f : 1.42f;
            float side=(pair%2==0 ? 1 : -1)*fight.Bank;
            float spread=pair switch {
                0=>2.74f, 1=>1.04f, 2=>1.49f, 3=>2.32f,
                4=>3.68f, 5=>3.46f, 6=>4.64f, _=>4.52f };
            return new Vector3(lane*side,0,fight.Gate+(slot%2==0 ? -spread : spread));
        }

        bool Deflected(ulong target,Vector3 incoming,float now)
        {
            if(crew.TryGetValue(target,out var player)) return Parry(player,incoming);
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                ref var hand=ref Watch.Poses[i];
                if(target!=CrewWatch.Id(i) || hand.Action!=TaskAtSea.Guard || now<braceAgain[i] ||
                    Mathf.Abs(Mathf.DeltaAngle(hand.Facing,Bearing(-incoming)))>60) continue;
                var recruit=Hands.Find(hand.Recruit);
                braceAgain[i]=now+5.4f/(float)recruit.Rate(Duty.Sailor);
                nextCut[i]=now+.12f;
                return true;
            }
            return false;
        }

        bool BoarderPosition(ulong id,out Vector3 feet)
        {
            if(crew.TryGetValue(id,out var p))
            {
                feet=p.Pose.Feet;
                return !p.Health.Dead;
            }
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                ref var hand=ref Watch.Poses[i];
                if(id!=CrewWatch.Id(i) || hand.Recruit==0 || hand.Health.Dead) continue;
                feet=hand.Feet;
                return true;
            }
            feet=default;
            return false;
        }

        // A committed thrust cannot turn with a dodging attacker, switch
        // victims, or hit twice. Losing contact still costs the recovery.
        bool FinishThrust(int i,float now)
        {
            ref var strike=ref stabs[i];
            if(strike.Target==0) return false;
            ref var guard=ref Range.Watch[fight.Ship][i];
            if(!Stabbing(guard.Action) && !Cutting(guard.Action))
                guard.Action=guard.Rifle ? TaskAtSea.Thrust : defence[i].Feet.Blow;
            bool alive=BoarderPosition(strike.Target,out var feet);
            var offset=feet-crossing.Here(guard.Feet);
            if(alive) guard.BladeSpace=Measure(offset.magnitude);
            if(now<strike.Contact)
            {
                // A two-handed stock check follows the lead shoulder as the
                // sailor crosses it. GuardConnects still tests the original
                // lane and distance. A miss never changes victim or damage.
                if(alive && guard.Action is TaskAtSea.Slash or TaskAtSea.ButtStrike)
                    guard.Facing=(short)Mathf.RoundToInt(FollowShoulder(guard.Facing,crossing.Direction(strike.Direction),
                        crossing.Direction(offset),strike.Contact-now));
                return true;
            }
            var cue=guard.Rifle ? CombatCue.MissedThrust : CombatCue.MissedCut;
            var at=crossing.Here(guard.Feet)+Vector3.up;
            if(alive)
            {
                if(GuardConnects(guard.Action,strike.Direction,offset) &&
                    OpenContact(i,true,guard.Feet,crossing.There(feet),guard.Action))
                {
                    float lowering=crew.TryGetValue(strike.Target,out var target)
                        ? target.Pose.Lowered : Watch.Poses[CrewWatch.Berth(strike.Target)].Lowered;
                    at=feet+ContactPlace(guard.Action,offset,lowering,strike.Direction);
                    if(Deflected(strike.Target,offset,now))
                    {
                        cue=CombatCue.Parry;
                        guard.Action=TaskAtSea.Recoil;
                        guard.ActionStart=now;
                        thrust[i]=now+ThrustInterval;
                    }
                    else if(guard.Action==TaskAtSea.ButtStrike)
                    {
                        StrikeBoarder(strike.Target,offset);
                        defence[i].Kick=new Backstep(crossing.Direction(offset));
                        cue=CombatCue.Stock;
                    }
                    else
                    {
                        int damage=ThrustDamage(strike.Target,offset);
                        WoundBoarder(strike.Target,damage,offset,true);
                        bool blocked=damage<PatrolRange.BayonetDamage;
                        cue=guard.Rifle ? (blocked ? CombatCue.BlockedThrust : CombatCue.Stab)
                            : (blocked ? CombatCue.BlockedCut : CombatCue.Cut);
                    }
                }
            }
            if(cue is CombatCue.Parry or CombatCue.BlockedThrust or CombatCue.BlockedCut)
                at=feet+Vector3.up*1.45f-offset.normalized*(guard.Rifle ? .55f : .4f);
            CombatSound(cue,at,attacker:i,defender:strike.Target);
            strike=default;
            return true;
        }


        // Check the whole body in the defender's deck frame. A downward
        // shot can clear a kneeling file and still catch a standing sailor.
        float FriendlyLine(int slot,Vector3 eye,Vector3 dir,float distance)
        {
            var guards=Range.Watch[fight.Ship];
            var line=new CharacterSweep(eye,dir*distance,distance,.006f);
            float now=sailing.Ship.Seconds;
            for(int j=0;j<guards.Length;j++)
            {
                if(j==slot || guards[j].Health.Dead) continue;
                line.Test((ulong)j,guards[j].Feet,Boarding.KneeDrop*guards[j].Crouch(now));
            }
            return line.Found ? line.Fraction*distance : distance;
        }

        bool ClearBarrel(int slot,Vector3 eye,Vector3 ray,float distance)
        {
            var from=crossing.There(eye);
            var dir=crossing.Direction(ray.normalized);
            if(!Range.ClearDeckShot(fight.Ship,from,dir,distance)) return false;
            if(FriendlyLine(slot,from,dir,distance)<distance) return false;
            // A man tearing or seating a cartridge works outside his
            // standing hit capsule. Check the first barrel length before
            // taking aim, including the space his elbows need to reload.
            // This does not change the actual shot sweep or damage.
            var file=Range.Watch[fight.Ship];
            if(file[slot].Rifle)
            for(int j=0;j<file.Length;j++)
            {
                ref var hand=ref file[j];
                if(j==slot || hand.Health.Disabled || hand.Action!=TaskAtSea.LoadMusket) continue;
                var delta=hand.Feet-from;
                float along=delta.x*dir.x+delta.z*dir.z;
                if(along<.093f || along>Mathf.Min(distance,1.55f)) continue;
                float across=Mathf.Abs(delta.x*dir.z-delta.z*dir.x);
                if(across>.459f) continue;
                float height=dir.y*along-delta.y+Boarding.KneeDrop*hand.Crouch(sailing.Ship.Seconds);
                if(height is >.79f and <1.622f) return false;
            }
            return Range.JackalHull.Cover.Trace(fight.Stores,fight.BrokenStores,from,dir,ref distance,out _)==PistolSurface.Air;
        }

        // If the gunwale hides the chest, try a visible shoulder. Commit
        // to the chosen point for the last part of the wind-up.
        bool SightBoarder(int slot,Vector3 eye,ref Vector3 ray,bool across=false)
        {
            bool Clear(Vector3 aim)
            {
                float distance=aim.magnitude;
                if(!ClearBarrel(slot,eye,aim,distance)) return false;
                if(!across) return true;
                var direction=aim/distance;
                var hull=Range.JackalHull;
                return !hull.HullCover(eye,direction,out _,distance) &&
                    hull.Cover.Trace(hull.Stores,hull.BrokenStores,eye,direction,ref distance,out _)==PistolSurface.Air;
            }
            if(Clear(ray)) return true;
            var high=ray+Vector3.up*.28f;
            if(!Clear(high)) return false;
            ray=high;
            return true;
        }

        static byte Measure(float distance) => (byte)Mathf.Clamp(Mathf.RoundToInt(distance*100),1,255);

        bool AvoidBlade(int i,Vector3 feet,float now)
        {
            ref var foot=ref defence[i].Feet;
            var here=Range.Watch[fight.Ship][i].Feet;
            for(int h=0;h<cuts.Length;h++)
            {
                var cut=cuts[h];
                if(cut.Target!=(ulong)(i+1) || cut.Contact-now>.28f || cut.Contact-now<.12f) continue;
                var from=crossing.There(Watch.Poses[h].Feet);
                if(!Connects(cut.Direction,here-from,PatrolRange.CutReach+.1f)) continue;
                if(now>=foot.DodgeAgain && PlanStep(ref foot,here,from,now,i,true,i)) return true;
                if(defence[i].Empty) foot.BlockUntil=cut.Contact+.09f;
            }
            foreach(var p in crew.Values)
            {
                bool sword=Stack.IsCutlass(p.Weapon.Kind);
                float left=p.Weapon.Thrust-(sword ? CutSeconds-CutContact : ThrustSeconds-ContactDelay);
                if(p.Health.Disabled || left<.11f || !Connects(p.ThrustAim,feet-p.Pose.Feet,1.85f)) continue;
                if(now>=foot.DodgeAgain && PlanStep(ref foot,here,crossing.There(p.Pose.Feet),now,i,true,i)) return true;
                if(defence[i].Empty) foot.BlockUntil=now+left+.09f;
            }
            return false;
        }

        // A file can only spare a loader if somebody stays in the fight.
        // Prefer the riflemen and fighters who have already made a pass.
        bool BreakAway(int i,Vector3 danger,float now,bool ashore)
        {
            ref var d=ref defence[i];
            if(!d.Empty || now<d.SeekAgain) return false;
            var guards=Range.Watch[fight.Ship];
            var guard=guards[i];
            if(ashore &&
                (d.Feet.Blows==0 || guard.Role!=PatrolRange.WatchRole.Rifleman && i%2==0)) return false;
            int able=0,loading=0;
            for(int j=0;j<guards.Length;j++)
            {
                if(guards[j].Health.Disabled) continue;
                able++;
                if(defence[j].Withdrawing) loading++;
            }
            if(ashore && (able<2 || loading>=Mathf.Max(1,able/3))) return false;
            d.SeekAgain=now+.55f;
            // Run along the current gun lane, away from the nearest threat.
            float lane=gangways==null ? (fight.Tier==0 ? 1.06f : 1.43f) : Mathf.Abs(gangways.Aisle(fight).x);
            float sign=guard.Feet.z>danger.z ? 1 : -1;
            var space=new Passage(this,0,i);
            for(int n=0;n<4;n++)
            {
                float z=fight.Gate+(n%2==0 ? sign : -sign)*(n<2 ? 3.35f : 2.53f);
                var end=new Vector3(Mathf.Sign(guard.Feet.x)*lane,0,z);
                if((end-danger).sqrMagnitude<2.6f*2.6f || !fight.OpenDeck(end) || !space.Clear(end,end,false)) continue;
                bool reserved=false;
                foreach(var other in defence)
                    if(other.Withdrawing && (other.Shelter-end).sqrMagnitude<1) reserved=true;
                if(reserved) continue;
                if((guard.Feet-danger).sqrMagnitude<4 && Vector3.Dot(end-guard.Feet,guard.Feet-danger)<0) continue;
                d.Shelter=end;
                d.BreakUntil=now+1.55f;
                d.Withdrawing=true;
                d.Feet.Until=0;
                return true;
            }
            return false;
        }

        bool LoadBehindLine(int i,Vector3 feet,float now,float dt,bool contested)
        {
            var watch=Range.Watch[fight.Ship];
            ref var guard=ref watch[i];
            ref var d=ref defence[i];
            // A loader may lose their screen halfway through a cartridge.
            // Let one take the front again even if the pirates are still
            // squeezing through the gap between the stairwells.
            bool covered=!contested;
            for(int j=0;j<watch.Length && !covered;j++)
                covered=j!=i && !watch[j].Health.Disabled && !defence[j].Withdrawing;
            bool moving=(guard.Feet-d.Shelter).sqrMagnitude>.06f && now<d.BreakUntil;
            if(covered && moving)
            {
                MoveGuard(i,d.Shelter,dt,false);
                return true;
            }
            bool pressed=false;
            foreach(var p in crew.Values)
                pressed|=!p.Health.Disabled && (p.Pose.Feet-feet).sqrMagnitude<1.9f*1.9f;
            foreach(var p in Watch.Poses)
                pressed|=p.Recruit!=0 && !p.Health.Disabled && (p.Feet-feet).sqrMagnitude<1.9f*1.9f;
            return WorkCartridge(i,now,covered && !pressed);
        }

        bool WorkCartridge(int i,float now,bool safe)
        {
            ref var guard=ref Range.Watch[fight.Ship][i];
            ref var d=ref defence[i];
            if(safe)
            {
                if(guard.Action!=TaskAtSea.LoadMusket)
                {
                    guard.Action=TaskAtSea.LoadMusket;
                    guard.ActionStart=now;
                }
                if(now-guard.ActionStart<guard.ReloadSeconds) return true;
                d.Empty=false;
            }
            // Pressing a loader makes him abandon the cartridge for melee.
            d.Withdrawing=false;
            d.SeekAgain=d.Empty ? now+ThrustInterval : now;
            guard.Action=TaskAtSea.Fence;
            return false;
        }

        // A safe rear file can load where it stands. British front-line
        // sailors never leave a pirate unopposed to look for a loading spot.
        bool ReloadUnderCover(int i,float now)
        {
            ref var d=ref defence[i];
            if(!d.Empty) return false;
            float radius=d.Withdrawing ? BreakReload : StartReload;
            bool safe=d.Front==0 && d.NearestGap>radius*radius;
            if(!d.Withdrawing)
            {
                if(!safe || now<d.SeekAgain) return false;
                d.Withdrawing=true;
                d.Feet.Until=d.Feet.BlockUntil=0;
                d.Sight=0;
            }
            return WorkCartridge(i,now,safe);
        }

        bool CoverShot(int i,ulong target,Vector3 eye,Vector3 ray,float now,bool clear=false)
        {
            ref var d=ref defence[i];
            ref var guard=ref Range.Watch[fight.Ship][i];
            if(d.Empty || (guard.FiredAt>0 && now-guard.FiredAt<guard.ReloadSeconds) ||
                ray.sqrMagnitude<2.1f*2.1f || !clear && !ClearBarrel(i,eye,ray,ray.magnitude))
            {
                d.Sight=0;
                return false;
            }
            if(d.Sight!=target || guard.Action!=TaskAtSea.Aim)
            {
                d.Sight=target;
                d.Sighted=now;
                volleyAim[i]=Vector3.zero;
            }
            guard.Action=TaskAtSea.Aim;
            if(now-d.Sighted>=.37f && volleyAim[i]==Vector3.zero) volleyAim[i]=ray.normalized;
            var line=crossing.Direction(volleyAim[i]==Vector3.zero ? ray.normalized : volleyAim[i]);
            guard.Facing=(short)Mathf.RoundToInt(Bearing(line));
            guard.Elevation=(sbyte)Mathf.RoundToInt(Mathf.Asin(line.y)*Mathf.Rad2Deg);
            if(now-d.Sighted>=.59f)
            {
                d.Sight=0;
                if(!ClearBarrel(i,eye,volleyAim[i],ray.magnitude)) return false;
                FireAtBoarder(i,eye,volleyAim[i]);
                d.Empty=true;
            }
            return true;
        }

        // Limit interception and pursuit to the defender's own deck.
        // The sight line, unlike a path to a melee target, can cross levels.
        bool OnQuarterdeck(int i)
        {
            if(fight.Plan==null || landingOrder[i]>=0) return false;
            var feet=Range.Watch[fight.Ship][i].Feet;
            return feet.y>1.4f && feet.z<0;
        }

        bool DefendPost(int i,float now)
        {
            if(!fight.Bridged || invasion<=0 || now<invasion+FireDelay+(i%7)*.16f) return false;
            ref var guard=ref Range.Watch[fight.Ship][i];
            ref var d=ref defence[i];
            if(guard.FiredAt>0 && now-guard.FiredAt<.4f) return true;
            if(ReloadUnderCover(i,now)) return true;
            if(d.Empty || guard.FiredAt>0 && now-guard.FiredAt<guard.ReloadSeconds) return false;

            ulong tracked=guard.Action==TaskAtSea.Aim ? d.Sight : 0;
            if(tracked==0 && now<d.ScanAgain) return false;
            var eye=crossing.Here(guard.Feet+Vector3.up*1.43f);
            Vector3 ray=default;
            ulong best=0;
            float score=float.PositiveInfinity;
            void Consider(ulong id,Vector3 feet,float lowered)
            {
                bool away=crossing.Away(feet);
                if(!away && (fight.Routed || feet.y<0)) return;
                var line=feet+Vector3.up*(1.24f-lowered)-eye;
                float range=line.sqrMagnitude;
                if(range<2.1f*2.1f || range>BoardShotRange*BoardShotRange) return;
                // Meet the boarders first. A nearer pirate hidden behind
                // the lip, a mast or a comrade must not pin the sights.
                float cost=range+(away ? 0 : BoardShotRange*BoardShotRange);
                if(cost>=score || !SightBoarder(i,eye,ref line,!away)) return;
                best=id;
                ray=line;
                score=cost;
            }

            // Hold the same mark through the wind-up. Changing to the
            // nearest boarder each frame can prevent a shot indefinitely.
            if(tracked!=0 && BoarderPosition(tracked,out var mark))
            {
                float drop=crew.TryGetValue(tracked,out var sailor) ? sailor.Pose.Lowered :
                    Watch.Poses[CrewWatch.Berth(tracked)].Lowered;
                Consider(tracked,mark,drop);
            }
            if(best==0)
            {
                d.Sight=0;
                if(now<d.ScanAgain) return false;
                d.ScanAgain=now+.16f+(i%5)*.017f;
                foreach(var pair in crew)
                    if(!pair.Value.Health.Disabled) Consider(pair.Key,pair.Value.Pose.Feet,pair.Value.Pose.Lowered);
                for(int j=0;j<Watch.Poses.Length;j++)
                {
                    ref var p=ref Watch.Poses[j];
                    if(p.Recruit!=0 && !p.Health.Disabled) Consider(CrewWatch.Id(j),p.Feet,p.Lowered);
                }
            }
            return best!=0 && CoverShot(i,best,eye,ray,now,true);
        }

        // Check along the gun lane and back to the assigned station. Keep
        // the lower decks manned instead of pulling men through the ceiling.
        void PatrolStation(int i,Vector3 post,float now,float dt)
        {
            ref var guard=ref Range.Watch[fight.Ship][i];
            ref var d=ref defence[i];
            if(now>=d.PatrolUntil)
            {
                d.PatrolUntil=now+2.4f+.18f*(i%5);
                d.PatrolGoal=post;
                if((guard.Feet-post).sqrMagnitude<.36f)
                {
                    float sign=post.z>fight.Gate ? -1 : 1;
                    var passage=new Passage(this,0,i);
                    for(int side=0;side<3;side++)
                    {
                        var dir=side==2 ? Vector3.left*Mathf.Sign(post.x) : Vector3.forward*(side==0 ? sign : -sign);
                        var at=post;
                        for(int n=1;n<=8;n++)
                        {
                            var step=post+dir*(n*.25f);
                            if(!fight.Plan.Floor(step,out float y,broken:fight.BrokenStores) || Mathf.Abs(y-post.y)>.1f ||
                               !passage.Clear(at,step,false)) break;
                            at=step;
                        }
                        if((at-post).sqrMagnitude<.55f) continue;
                        d.PatrolGoal=at;
                        break;
                    }
                }
            }
            if((guard.Feet-d.PatrolGoal).sqrMagnitude>.015f)
            {
                MoveGuard(i,d.PatrolGoal,dt,false);
                if(guard.Action==TaskAtSea.Walk) return;
            }
            guard.Facing=(short)Mathf.RoundToInt(Bearing(fight.Entry-guard.Feet));
            guard.Elevation=0;
            guard.Action=TaskAtSea.Block;
        }

        // The shot, the step up from one knee and the rush share the authority's
        // clock. Delay the charge until a pirate actually reaches the plank.
        float invasion;
        const float FireDelay=.55f, StandDelay=2.26f;
        void Defend(float dt)
        {
            var guards=Range.Watch[fight.Ship];
            bool british=!Range.Brigs[fight.Ship].Spanish;
            float now=AuthorityFrame.Time;
            pressure.Clear();
            for(int j=0;j<guards.Length;j++)
            {
                if(guards[j].Health.Disabled) attackers[j]=0;
                ulong id=attackers[j];
                if(id==0) continue;
                pressure.TryGetValue(id,out int count);
                pressure[id]=count+1;
            }
            if(fight.Bridged && invasion==0)
            {
                foreach(var p in crew.Values)
                    if(!p.Health.Dead && crossing.Away(p.Pose.Feet)) invasion=now;
                for(int i=0;i<Watch.Poses.Length;i++)
                    if(advance[i]>.03f && !Watch.Poses[i].Health.Dead) invasion=now;
            }
            if(invasion>0) FormLine(guards,british);
            for(int i=0;i<guards.Length;i++)
            {
                ref var guard=ref guards[i];
                ref var d=ref defence[i];
                ref var foot=ref d.Feet;
                if(guard.Health.Disabled)
                {
                    d.Kick=default;
                    stabs[i]=default;
                    AssignThreat(i,0);
                    d.Withdrawing=false;
                    d.Sight=0;
                    foot=default;
                    continue;
                }
                if(d.Kick.Active) ShoveGuard(i,d.Kick.Step(dt));
                if(guard.Action==TaskAtSea.Recoil && now-guard.ActionStart<.83f) continue;
                if(FinishThrust(i,now)) continue;
                if((Stabbing(guard.Action) || Cutting(guard.Action)) && now<foot.Recover) continue;
                if(ClearLanding(i,true,guard.Feet,dt)) continue;
                var feet=crossing.Here(guard.Feet);
                var post=Perimeter(i);
                bool escort=AtStern(i);
                // A stern rail or the captain can occupy the last few inches
                // of an escort post. Stand guard within a quarter metre.
                bool inPlace=(post-guard.Feet).sqrMagnitude<(escort ? .25f*.25f : .025f);
                bool engaged=invasion>0 && now-invasion>StandDelay+i%4*.12f;
                if(escort && (!engaged || d.Nearest==0 || i==watchCaptain &&
                    d.NearestGap>PatrolRange.CutReach*PatrolRange.CutReach))
                {
                    AssignThreat(i,0);
                    if(!inPlace) MoveGuard(i,post,dt,false);
                    if(guard.Action==TaskAtSea.Walk && !inPlace) continue;
                    if(i!=watchCaptain && DefendPost(i,now)) continue;
                    var face=d.Nearest!=0 && BoarderPosition(d.Nearest,out var p) ? crossing.There(p) : fight.Entry;
                    guard.Facing=(short)Mathf.RoundToInt(Bearing(face-guard.Feet));
                    guard.Elevation=0;
                    if(engaged && ReloadUnderCover(i,now)) continue;
                    guard.Action=guard.Rifle && !d.Empty ? TaskAtSea.Aim : TaskAtSea.Block;
                    continue;
                }
                if(!escort && fight.Plan!=null && landingOrder[i]<0)
                {
                    if(!engaged || (british ? d.Nearest==0 :
                        !ChooseBoarder(i,true,feet,out _,out var enemy) || (feet-enemy).sqrMagnitude>8*8))
                    {
                        AssignThreat(i,0);
                        if(OnQuarterdeck(i) && DefendPost(i,now)) continue;
                        if(!british || !engaged || !ReloadUnderCover(i,now)) PatrolStation(i,post,now,dt);
                        continue;
                    }
                }
                if(!engaged && !inPlace)
                {
                    MoveGuard(i,post,dt,false);
                    continue;
                }

                var hook=gangways==null ? Boarding.Chain(fight.Side,i%2) : gangways.Paths[(i/2)%gangways.Paths.Length].Chain(fight.Side,i%2);
                var mark=hook;
                ulong target=0;
                bool contact=fight.Bridged && ChooseBoarder(i,engaged,feet,out target,out mark);
                if(fight.Plan!=null && landingOrder[i]<0 && !contact)
                {
                    guard.Action=TaskAtSea.Ready;
                    continue;
                }
                // Cover both sides of the board. The second file tracks the
                // following pirate instead of putting every muzzle on the leader.
                int second=gangways==null ? 1 : berthAt[(i/2%gangways.Paths.Length)*2+1];
                if(!engaged && contact && i%2==1 && second>=0 && advance[second]>0 && !Watch.Poses[second].Health.Dead)
                {
                    target=CrewWatch.Id(second);
                    mark=Watch.Poses[second].Feet;
                }

                if(!engaged)
                {
                    if(guard.Action!=TaskAtSea.Kneel)
                    {
                        guard.ActionStart=now;
                        guard.Action=TaskAtSea.Kneel;
                    }
                }
                else if(guard.Action==TaskAtSea.Kneel)
                {
                    guard.Action=TaskAtSea.Rise;
                    guard.ActionStart=now;
                }
                float lowered=0;
                if(contact) lowered=crew.TryGetValue(target,out var player) ? player.Pose.Lowered :
                    Watch.Poses[CrewWatch.Berth(target)].Lowered;
                var aim=contact ? mark+Vector3.up*(1.24f-lowered) : hook+Vector3.up*.34f;
                float height=1.43f-guard.Crouch(now)*Boarding.KneeDrop;
                var eye=crossing.Here(guard.Feet+Vector3.up*height);
                var ray=aim-eye;
                // Commit to a line of fire just before squeezing the trigger.
                // A pirate who moves through the sights can dodge the volley.
                float trigger=invasion+FireDelay+i%4*.34f;
                if(!engaged && invasion>0 && contact && now>=trigger-.22f)
                {
                    // Do not lock onto the gunwale and keep shooting that
                    // same blocked line as the two decks rise and fall.
                    if(volleyAim[i]==Vector3.zero && !d.Empty)
                    {
                        if(SightBoarder(i,eye,ref ray))
                        {
                            volleyAim[i]=ray;
                            fire[i]=Mathf.Max(fire[i],now+.22f);
                        }
                    }
                    if(volleyAim[i]!=Vector3.zero) ray=volleyAim[i];
                }
                var direction=crossing.Direction(ray.normalized);
                guard.Facing=(short)Mathf.RoundToInt(Bearing(direction));
                guard.Elevation=(sbyte)Mathf.RoundToInt(Mathf.Asin(direction.y)*Mathf.Rad2Deg);
                if(!engaged)
                {
                    if(contact && invasion>0 && !d.Empty && volleyAim[i]!=Vector3.zero && now>=trigger &&
                        now-guard.ActionStart>=Boarding.LowerSeconds+.6f &&
                        now>=fire[i] && (guard.FiredAt==0 || now-guard.FiredAt>=guard.ReloadSeconds))
                    {
                        if(!ClearBarrel(i,eye,ray,ray.magnitude))
                        {
                            volleyAim[i]=Vector3.zero;
                            continue;
                        }
                        FireAtBoarder(i,eye,ray.normalized);
                        d.Empty=true;
                    }
                    continue;
                }
                if(guard.Action==TaskAtSea.Rise && now-guard.ActionStart<Boarding.RiseSeconds) continue;
                if(!contact)
                {
                    if(british && ReloadUnderCover(i,now)) continue;
                    if(fight.Plan!=null) PatrolStation(i,post,now,dt);
                    else guard.Action=TaskAtSea.Block;
                    continue;
                }
                var local=crossing.There(mark);
                float gap=(mark-feet).sqrMagnitude;
                guard.BladeSpace=Measure(Mathf.Sqrt(gap));
                bool ashore=local.x*fight.Bank<fight.Beam-.32f;
                bool coordinated=british || escort;
                bool support=coordinated && d.Front==0 && gap>StartReload*StartReload;
                if(guard.FiredAt>0 && now-guard.FiredAt<.4f) continue;
                if(coordinated)
                {
                    if(ReloadUnderCover(i,now)) continue;
                }
                else if(d.Withdrawing && LoadBehindLine(i,feet,now,dt,ashore)) continue;
                if(!d.Empty) foot.BlockUntil=0;
                if(AvoidBlade(i,feet,now)) thrust[i]=Mathf.Max(thrust[i],now+.45f);
                if(TakeStep(ref foot,ref guard.Feet,ref guard.Action,i,now,dt,true)) continue;
                if(now<foot.BlockUntil && gap<BayonetReach*BayonetReach)
                {
                    guard.Action=TaskAtSea.Block;
                    continue;
                }
                bool pressed=gap<InsidePoint*InsidePoint;
                if(!coordinated && !pressed && guard.Feet.y==0 &&
                    BreakAway(i,local,now,ashore) && LoadBehindLine(i,feet,now,dt,ashore)) continue;
                if((coordinated ? gap>BreakReload*BreakReload : !ashore || gap>CloseQuarters*CloseQuarters) &&
                    CoverShot(i,target,eye,ray,now)) continue;
                // A comrade across the muzzle is a reason to move for a
                // clear shot. If boxed in, close with the blade instead.
                if(support && !d.Empty && now>=foot.StepAgain &&
                    PlanStep(ref foot,guard.Feet,local,now,i,false,i) &&
                    TakeStep(ref foot,ref guard.Feet,ref guard.Action,i,now,dt,true)) continue;
                if(!ashore)
                {
                    if(!inPlace) MoveGuard(i,post,dt,false);
                    else guard.Action=TaskAtSea.Block;
                    continue;
                }
                bool recovering=foot.Recover>0;
                foot.Recover=0;
                bool waiting=thrust[i]>now+.32f;
                // Plant for the counter. If the shove couldn't clear a lane
                // at a rail, recover the point before trying the stock again.
                bool withdraw=guard.Rifle && pressed && waiting && foot.Blow==TaskAtSea.ButtStrike;
                if(gap<=BayonetReach*BayonetReach && now>=foot.StepAgain &&
                    (withdraw || !pressed && (Guarding(target) || recovering && (i+foot.Blows)%2==0)))
                {
                    if(d.Empty && (withdraw || (i+foot.Steps)%2==0)) foot.BlockUntil=now+.46f;
                    if(PlanStep(ref foot,guard.Feet,local,now,i,false,i,withdraw) &&
                       TakeStep(ref foot,ref guard.Feet,ref guard.Action,i,now,dt,true)) continue;
                }
                float reach=guard.Rifle ? BayonetStart : PatrolRange.CutReach;
                if(gap<=reach*reach)
                {
                    if(now>=thrust[i])
                    {
                        bool low=(foot.Blows+i)%2==1;
                        guard.Take=(foot.Blows+i)%CombatMotion.TakeCount;
                        var stroke=guard.Rifle
                            ? (pressed ? TaskAtSea.ButtStrike : low ? TaskAtSea.LowThrust : TaskAtSea.Thrust)
                            : (guard.Role==PatrolRange.WatchRole.Shipwright ? TaskAtSea.Chop : low ? TaskAtSea.Backcut : TaskAtSea.Slash);
                        if(!ChooseStroke(i,true,guard.Feet,local,guard.Take,ref stroke))
                        {
                            guard.Action=TaskAtSea.Block;
                            thrust[i]=now+.14f+.027f*(i%5);
                            if(now>=foot.StepAgain && PlanStep(ref foot,guard.Feet,local,now,i,false,i,guard.Rifle && pressed))
                                TakeStep(ref foot,ref guard.Feet,ref guard.Action,i,now,dt,true);
                            continue;
                        }
                        foot.Blows++;
                        guard.Action=foot.Blow=stroke;
                        guard.ActionStart=now;
                        float hit=now+ContactTime(guard.Action);
                        stabs[i]=new Strike { Target=target, Contact=hit, Direction=mark-feet };
                        foot.Recover=hit+.31f;
                        thrust[i]=now+(pressed ? 1.54f : ThrustInterval+(low ? -.18f : .08f));
                    }
                    else guard.Action=waiting ? TaskAtSea.Block : TaskAtSea.Fence;
                    continue;
                }
                bool flank=coordinated ? support : gap>=2.2f*2.2f && (landingOrder[i]<0 || landingOrder[i]>=2);
                MoveGuard(i,FightingSpot(guard.Feet,local,i,flank:flank),dt,true,gap);
            }
        }

        void MoveGuard(int i,Vector3 goal,float dt,bool charge,float distanceSquared=0)
        {
            ref var guard=ref Range.Watch[fight.Ship][i];
            var next=OnDeck(guard.Feet,goal);
            float speed=charge ? 3.45f : 2.12f;
            if(!charge || distanceSquared>CloseQuarters*CloseQuarters) speed*=DeckLayout.SprintFactor;
            var step=StepPast(0,guard.Feet,next,dt*speed,i);
            if(step==guard.Feet)
            {
                guard.Action=TaskAtSea.Block;
                return;
            }
            if(fight.Plan!=null)
            {
                if(!fight.Plan.Floor(step,out float y,broken:fight.BrokenStores) || Mathf.Abs(y-guard.Feet.y)>.32f)
                {
                    guard.Action=TaskAtSea.Block;
                    return;
                }
                step.y=y;
            }
            else step.y=fight.QuarterFloor(step.z);
            if(!charge || distanceSquared>CloseQuarters*CloseQuarters)
                guard.Facing=(short)Mathf.RoundToInt(Bearing(step-guard.Feet));
            guard.Feet=step;
            guard.Action=charge ? TaskAtSea.Rush : TaskAtSea.Walk;
        }

        const float BoardShotRange=45;
        void FireAtBoarder(int i,Vector3 eye,Vector3 ray)
        {
            var frame=AuthorityFrame;
            Range.Watch[fight.Ship][i].FiredAt=frame.Time;
            var travel=Scatter(ray);
            // A spread-induced miss cannot pass through our own file either.
            float stop=FriendlyLine(i,crossing.There(eye),crossing.Direction(travel),BoardShotRange);
            if(stop<.001f) return;
            var enemy=FirstPirate(frame,eye,travel,stop,true);
            if(enemy!=0) WoundBoarder(enemy,RifleLine.Damage,travel);
        }
    }
}
