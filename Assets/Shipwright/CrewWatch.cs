using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal enum TaskAtSea : byte { Ready, Walk, Repair, Bail, Gun, Stunned, Aim,
        Cast, Haul, Plank, Charge, Slash, Thrust, Cheer, Kneel, Rise, Rush, Guard, Recoil,
        Fence, Circle, Dodge, Backcut, Chop, LowThrust, LoadMusket, Block, GuardStep, ButtStrike, Surrender }
    internal struct WatchPose : Unity.Netcode.INetworkSerializeByMemcpy
    {
        internal Vector3 Feet;
        internal float Facing, Lowered;
        internal TaskAtSea Action;
        internal byte Take; // in the padding before Recruit
        internal ushort Bucket; // remaining two bytes, normalized authoritative stroke
        internal int Recruit;
        internal CharacterHealth Health;
        internal CrewReaction Reaction;
        internal float ActionStart;
        internal Treatment Aid;
    }

    // A tree of safe walking lanes, including both ends of the real stair slope.
    // A changed order finishes the current short edge before choosing another.
    internal sealed partial class CrewWatch
    {
        const float Hold=DeckLayout.Hold, WalkSpeed=2.8f;
        internal const float SprintSpeed=WalkSpeed*DeckLayout.SprintFactor;
        static readonly Vector3[] Stops = {
            new(0,0,-3.26f), new(-1.56f,0,-2.89f),new(1.56f,0,-2.89f),
            new(-.47f,0,-4.65f),new(.47f,0,-4.65f),
            new(1.15f,0,1.15f),new(1.1f,0,3.16f),new(0,0,3.16f),
            new(-.35f,0,4.1f),new(.35f,0,4.1f),new(0,Hold,1.21f),
            new(-1.1f,Hold,1.21f),new(1.1f,Hold,1.21f),
            new(-1.42f,Hold,.08f),new(1.42f,Hold,.08f),
            new(-1.29f,Hold,2.24f),new(1.29f,Hold,2.24f),
            new(-.28f,Hold,-1.24f),new(-.28f,Hold,-4.72f),
            new(-1.21f,Hold,-4.86f),new(1.21f,Hold,-5.07f),
            new(-1.15f,0,1.15f),new(-1.1f,0,3.16f) // Port recovery lane beside the hatch.
        };
        static readonly int[] Parent = {-1,0,0,0,0,2,5,6,7,7,7,10,10,11,12,11,12,13,17,18,18,1,21};
        static readonly int[] Guns = {3,8,4,9};
        static readonly int[] Repairs = {19,13,15,20,14,16};
        static int Next(int here,int dest)
        {
            if (here==dest) return here;
            for (int n=dest;n>=0;n=Parent[n]) if (Parent[n]==here) return n;
            return Parent[here];
        }

        sealed class Worker
        {
            internal DeckLayout.Motion walk;
            internal int step, gun=-1, section=-1, home, alternative=-1;
            internal float think, check, settle, gap;
            internal int lookout;
            internal float pause, blocked;
            internal bool tracking;
            internal CrewAim.Solution aim;
            internal Duty order;
            internal readonly GunCycle forecast=new();
            internal readonly System.Collections.Generic.List<Vector3> waypoints=new();
            internal Vector3 destination;
            internal bool routed;
            internal float rising,unbrace;
            internal ulong Id => CrewWatch.Id(home-1);
        }
        internal static ulong Id(int berth) => ulong.MaxValue-(ulong)(berth+1);
        internal static int Berth(ulong id) => (int)(Id(0)-id);
        readonly Worker[] team;
        readonly uint[] lastShot;
        internal readonly WatchPose[] Poses;
        readonly DeckSession deck;
        internal CrewWatch(DeckSession deck=null,int capacity=Crew.Capacity)
        {
            this.deck=deck;
            Poses=new WatchPose[capacity];
            team=new Worker[capacity];
            for(int i=0;i<team.Length;i++) team[i]=new Worker{home=i+1};
            lastShot=new uint[deck ? deck.Battery.Guns.Length : GunBattery.Count];
        }

        // Keep the navigation post available for orders, but test the actual
        // body beside the barrel for shots and passing sailors.
        internal Vector3 BodyAt(int i)
        {
            ref var pose=ref Poses[i];
            if(pose.Action!=TaskAtSea.Gun || !deck) return pose.Feet;
            int gun=deck.Battery.Held(Id(i));
            return gun>=0 && deck.Battery.Guns[gun].Remaining>0
                ? GunLoading.Jackal(deck.Battery,gun).Feet(pose.Feet) : pose.Feet;
        }

        internal void Hear(Vector3 from,Vector3 to,CrewReaction.Sound cause,ulong operatorId=0)
        {
            for(int i=0;i<Poses.Length;i++)
            {
                ref var p=ref Poses[i];
                if(p.Recruit!=0 && !p.Health.Disabled && Id(i)!=operatorId)
                    p.Reaction.Hear(BodyAt(i),from,to,cause, friendly:operatorId!=0);
            }
        }

        internal void Hit(ulong id,Vector3 travel,GunBattery battery,HullDamage hull)
        {
            for(int i=0;i<team.Length;i++)
            {
                if (id!=team[i].Id || Poses[i].Recruit==0) continue;
                var feet=BodyAt(i);
                Release(team[i],battery,hull);
                Poses[i].Health.CannonHit(travel);
                if(Poses[i].Health.Dead) Poses[i].Feet=feet;
                Poses[i].Reaction=default;
                Poses[i].Action=TaskAtSea.Stunned;
            }
        }

        internal Vector3 Home(int i)
        {
            if(deck && !deck.OnJackal) return FleetHome(i);
            var post=Stops[team[i].home];
            return deck ? deck.FreeSpawn(Id(i),post) : post;
        }

        void Spawn(int i,Hand hand)
        {
            var w=team[i];
            w.walk=default;
            w.unbrace=0;
            // A detour past another sailor must not walk off the side of the
            // hatch. Descent is intentional only on the edge to the hold.
            if(deck) w.walk.Blocked=(from,to)=>deck.Blocked(w.Id,from,to) ||
                from.y>=0 && Stops[w.step].y>=0 && DeckLayout.Opening(to.x,to.z);
            w.order=hand.Order;
            w.lookout=w.home;
            w.pause=1.1f+i*.87f;
            w.blocked=0;
            w.routed=false;
            if(deck) deck.RejoinBoarding(i);
            var feet=Home(i);
            w.step=NearestStop(feet);
            Poses[i]=new WatchPose { Recruit=hand.Id, Feet=feet, Facing=i==0 ? 155 : -155, Health=hand.TransferHealth };
        }

        // A thrown hand can land on the other side of the mast or down the hatch.
        // Rejoin the walking lanes from this deck, not the abandoned station.
        static int NearestStop(Vector3 feet)
        {
            if (feet.y<0 && feet.y>Hold) return feet.z>2.2f ? 7 : 10;
            int closest=feet.y<0 ? 10 : 0;
            for (int i=closest+1;i<Stops.Length;i++)
                if ((Stops[i].y<0)==(feet.y<0) && (feet-Stops[i]).sqrMagnitude < (feet-Stops[closest]).sqrMagnitude) closest=i;
            return closest;
        }

        public void Stop(GunBattery battery, HullDamage hull, bool keepRepairs=false)
        {
            foreach(var w in team)
            {
                if(keepRepairs && w.order==Duty.Shipwright && (hull.NeedsBailing || w.section>=0)) continue;
                Release(w,battery,hull);
            }
        }

        internal bool AssignedToRepairs(int i) => team[i].order==Duty.Shipwright;

        // An awake hire can be wounded immediately. Only the resumption
        // of their route waits for the supporting knee to clear the deck.
        internal void Rising(int i,float seconds) => team[i].rising=seconds;
        static bool Gathering(Worker worker,float dt)
        {
            if(worker.rising<=0) return false;
            worker.rising=Mathf.Max(0,worker.rising-dt);
            return true;
        }

        internal bool FinishingPatch(int i,HullDamage hull)
        {
            int section=team[i].section;
            return section>=0 && hull.Sections[section].CanPatch;
        }

        static void Release(Worker w, GunBattery battery, HullDamage hull)
        {
            battery.Release(w.Id);
            hull.Release(w.Id);
            w.routed=false;
            w.section=w.gun=-1;
            w.unbrace=0;
            ResetAim(w);
        }

        // Keep the surviving hand in place when the other berth is emptied.
        internal void Sync(Crew crew,GunBattery battery,HullDamage hull)
        {
            for(int i=0;i<team.Length;i++)
            {
                ref var pose=ref Poses[i];
                var w=team[i];
                var h=crew.Find(pose.Recruit);
                if(h!=null && h.Order==w.order) continue;
                Release(w,battery,hull);
                if(h==null) { pose=default; w.rising=0; }
                else
                {
                    w.order=h.Order;
                    w.lookout=w.home;
                    w.pause=1.2f;
                    w.blocked=0;
                    pose.Action=TaskAtSea.Ready;
                }
            }
            foreach(var hand in crew.Roster)
            {
                if(Find(hand.Id)>=0) continue;
                int i=System.Array.FindIndex(Poses,p=>p.Recruit==0);
                if(i<0) throw new System.InvalidOperationException("Roster exceeds berths");
                Spawn(i,hand);
            }
        }

        internal int Find(int recruit)
        {
            for(int i=0;i<Poses.Length;i++) if(Poses[i].Recruit==recruit) return i;
            return -1;
        }

        static bool Arrived(Vector3 a,Vector3 b) => (a-b).sqrMagnitude<.0025f;
        bool Walk(Worker w,ref WatchPose pose,int dest,int empty,float dt,float speed=WalkSpeed)
        {
            // A second hand leaving the bilge can sidestep off the bottom
            // tread. Re-enter at the foot instead of walking under the stairs.
            if(w.step==7 && pose.Feet.y==Hold && !DeckLayout.Opening(pose.Feet.x,pose.Feet.z))
                w.step=10;
            if(Arrived(pose.Feet,Stops[w.step]))
            {
                if (w.step==dest) return false;
                w.step=Next(w.step,dest);
            }
            var dir=Stops[w.step]-pose.Feet;
            dir.y=0;
            // Stay on the slope between the two stair landings. On level
            // deck, use the same early avoidance as the boarding party.
            if(deck && pose.Feet.y==Stops[w.step].y && w.step!=7 && w.step!=10 &&
                (w.step==dest || dir.sqrMagnitude>.68f*.68f))
            {
                var next=deck.StepPast(w.Id,pose.Feet,Stops[w.step],speed*dt);
                dir=next-pose.Feet;
            }
            else if (w.walk.Blocked?.Invoke(pose.Feet,pose.Feet+dir.normalized*.11f)==true)
            {
                // Pass another sailor on the right. Skip a crowded intermediate
                // waypoint only on level ground, never a stair landing or a job.
                if (w.step!=dest && w.step!=7 && w.step!=10 && dir.sqrMagnitude<.68f*.68f)
                    w.step=Next(w.step,dest);
                // Use the outboard side when the inside is the open hatch.
                dir=Vector3.Cross(Vector3.up,dir.normalized);
                if(pose.Feet.y>=0 && pose.Feet.z>.8f && pose.Feet.z<3.1f &&
                    dir.x*pose.Feet.x<0 && Mathf.Abs(pose.Feet.x)<1.96f) dir=-dir;
            }
            pose.Facing=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
            var before=pose.Feet;
            w.walk.Step(ref pose.Feet,Vector3.ClampMagnitude(dir/dt,speed)/DeckLayout.Speed,0,dt,empty);
            pose.Action=pose.Feet==before ? TaskAtSea.Ready : TaskAtSea.Walk;
            return true;
        }

        // Keep a free hand on their own side of the hatch. This walk never
        // reserves a workstation. A new job takes over on the next tick.
        void Lookout(Worker w,ref WatchPose pose,int empty,float dt)
        {
            // Free hands stay low on the way to their safer lookout. The next
            // job can interrupt cover without delaying a repair or a broadside.
            var alert=pose.Reaction;
            bool cover=pose.Feet.y==0 && alert.Active && (alert.Timber || alert.Cause==CrewReaction.Sound.Incoming);
            if(cover)
            {
                float edge=Mathf.Min(alert.Remaining,alert.Duration-alert.Remaining);
                pose.Lowered=DeckLayout.CrouchDrop*Mathf.Clamp01(edge/DeckLayout.CrouchSeconds);
            }
            if(deck && pose.Feet.y==0 && deck.GiveWay(w.home-1,ref pose,dt))
            {
                w.step=NearestStop(pose.Feet);
                return;
            }
            int bow=w.home==1 ? 22 : 6;
            int side=w.home==1 ? -1 : 1;
            if(alert.Active && alert.Cause==CrewReaction.Sound.SmallArm && pose.Feet.y==0)
            {
                pose.Facing=alert.Bearing;
                return;
            }
            if(alert.Active && alert.Cause==CrewReaction.Sound.SplinterFlinch && pose.Feet.y==0)
            {
                pose.Facing=alert.Bearing+180;
                return;
            }
            if(alert.Active && alert.Cause!=CrewReaction.Sound.SmallArm)
            {
                int safe=alert.Direction.z>0 ? w.home : bow;
                if(w.lookout!=safe)
                {
                    w.lookout=safe;
                    if(pose.Feet.y==0)
                    {
                        // Turn back along this lane immediately instead of
                        // walking toward the shot to finish the current edge.
                        if(pose.Feet.x*side>.96f && pose.Feet.z>=Stops[w.home].z && pose.Feet.z<=3.16f)
                        {
                            int middle=w.home==1 ? 21 : 5;
                            bool ahead=safe==bow ? pose.Feet.z<Stops[middle].z : pose.Feet.z>Stops[middle].z;
                            w.step=ahead ? middle : safe;
                        }
                        else w.step=NearestStop(pose.Feet);
                    }
                    w.pause=1.5f;
                }
            }
            var before=pose.Feet;
            float speed=cover ? WalkSpeed*DeckLayout.CrouchFactor : alert.Active || pose.Feet.y<0 ? WalkSpeed : 1.55f;
            if(Walk(w,ref pose,w.lookout,empty,dt,speed))
            {
                // Give up a crowded lookout instead of circling a player.
                bool progressing=(Stops[w.step]-before).sqrMagnitude>(Stops[w.step]-pose.Feet).sqrMagnitude;
                w.blocked=progressing ? 0 : w.blocked+dt;
                if(w.blocked>.55f && pose.Feet.y==0)
                {
                    w.step=NearestStop(pose.Feet);
                    w.lookout=w.lookout==bow ? w.home : bow;
                    w.blocked=0;
                }
                return;
            }
            pose.Facing=alert.Active ? (alert.Timber ? alert.Bearing+180 : alert.Bearing) :
                side*(w.lookout==bow ? 51 : 116);
            if(!alert.Active && (w.pause-=dt)<=0)
            {
                w.lookout=w.lookout==bow ? w.home : bow;
                w.pause=1.6f+.37f*w.home+(w.lookout==bow ? .65f : 0);
            }
        }

        internal void Step(Crew crew, HullDamage hull, Inventory stores, GunBattery battery, PatrolRange range, Ocean.Frame frame,float dt)
        {
            for(int gun=0;gun<lastShot.Length;gun++)
            {
                ref var state=ref battery.Guns[gun];
                if(lastShot[gun]==state.Shot) continue;
                lastShot[gun]=state.Shot;
                if(state.Remaining<battery.ReloadTime-2*dt) continue;
                var pivot=battery.Centre(gun);
                Hear(pivot,pivot,CrewReaction.Sound.Cannon,state.Owner);
            }
            if(deck && !deck.OnJackal)
            {
                FleetStep(crew,hull,stores,battery,range,frame,dt);
                return;
            }
            for(int i=0;i<team.Length;i++)
            {
                ref var pose=ref Poses[i];
                if(pose.Recruit==0) continue;
                var hand=crew.Find(pose.Recruit);
                var w=team[i];
                w.walk.BrokenStores=range?.JackalHull.BrokenStores ?? 0;
                var other=team[1-i];
                pose.Reaction.Step(dt);
                pose.Lowered=0;
                pose.Action=TaskAtSea.Ready;
                if (pose.Health.Disabled)
                {
                    pose.Aid=default;
                    bool stagger=pose.Health.Staggered;
                    var delta=pose.Health.Step(dt);
                    if (pose.Health.Dead) continue;
                    pose.Action=TaskAtSea.Stunned;
                    if(stagger && deck && deck.BoardingActive && deck.ShoveHire(i,delta)) continue;
                    if(!deck || !deck.BoardingActive || pose.Feet.y<0 && Mathf.Abs(pose.Feet.x)<2)
                        w.walk.Step(ref pose.Feet,delta/(DeckLayout.Speed*dt),0,dt,battery.EmptyMask);
                    if (!pose.Health.Disabled) w.step=NearestStop(pose.Feet);
                    continue;
                }
                if(Gathering(w,dt)) continue;
                if(deck && hand.Specialty==Duty.Surgeon && deck.TendCrew(i,dt)) continue;
                if(deck && deck.FetchDeckLoad(i,dt)) continue;
                if(deck && deck.BoardingActive)
                {
                    if(deck.OnRepairs(i))
                    {
                        if(deck.HomeForRepair(i,dt)) Control(hand,w,other,ref pose,hull,stores,battery.EmptyMask,dt);
                    }
                    else
                    {
                        if(w.section>=0) Release(w,battery,hull);
                        hull.Release(w.Id);
                        if(!deck.OnCargoRoute(i) && pose.Feet.y<0 && Mathf.Abs(pose.Feet.x)<2)
                            Walk(w,ref pose,6,battery.EmptyMask,dt,deck.AwaitingResult ? SprintSpeed : WalkSpeed);
                        else deck.BoardingDuty(i,dt);
                    }
                }
                else if(deck && deck.FinishDelivery(i,dt)) continue;
                else if(w.order==Duty.Shipwright) Control(hand,w,other,ref pose,hull,stores,battery.EmptyMask,dt);
                else if(w.order==Duty.Gunner) Shoot(hand,w,other,ref pose,battery,range,frame,dt);
                else Lookout(w,ref pose,battery.EmptyMask,dt);
            }
        }

        internal void Rejoin(int i)
        {
            team[i].routed=false;
            team[i].step=NearestStop(Poses[i].Feet);
        }

        internal void LeaveStation(int i)
        {
            Release(team[i],deck.Battery,deck.Hull);
            Rejoin(i);
        }

        internal bool WalkLane(int i,Vector3 target,float dt) =>
            Walk(team[i],ref Poses[i],NearestStop(target),deck.Battery.EmptyMask,dt);

        // Both bucket stops are also turns on the way to the planks. Keep
        // the repairer's aisle open, including the port route to both aft holes.
        // The plank is paid for and sealed on the original last nail.
        // Let the hired hand step back off that knee before sprinting
        // away. Orders, injury and an interrupted patch bypass this.
        static bool ClearBrace(Worker worker,ref WatchPose pose,float dt)
        {
            if(worker.unbrace<=0) return false;
            if(pose.Action is not (TaskAtSea.Repair or TaskAtSea.Ready))
            {
                worker.unbrace=0;
                return false;
            }
            worker.unbrace=Mathf.Max(0,worker.unbrace-dt);
            pose.Action=TaskAtSea.Ready;
            pose.Bucket=0;
            return true;
        }

        static int BailPost(Worker w,Worker other)
        {
            const int foot=10,port=11,starboard=12;
            int busy=other.section>=0 ? Next(foot,Repairs[other.section]) : other.step;
            if(busy==port) return starboard;
            if(busy==starboard) return port;
            if(w.step==port || w.step==starboard) return w.step;
            return foot+w.home;
        }

        void Control(Hand hand,Worker w,Worker other,ref WatchPose pose,HullDamage hull,Inventory stores,int empty,float dt)
        {
            if(ClearBrace(w,ref pose,dt)) return;
            // Reserve a job en route without locking a human out of the actual patch.
            int dest= w.home;
            float worst=0;
            int target=-1;
            int sections=stores.SupplyCount(Item.Planks)>0 ? HullDamage.Count : 0;
            for(int i=0;i<sections;i++)
            {
                ref var s=ref hull.Sections[i];
                if(!s.CanPatch || (s.Worker!=0 && s.Worker!=w.Id) || i==other.section) continue;
                float priority=100-s.Health+(s.Leaking ? 101 : 0)+(i==w.section ? 202 : 0);
                if(priority>worst) { target=i;worst=priority; }
            }
            // In a nearly full hold take one bucket first, unless already patching.
            if(hull.Water>85 && (target<0 || hull.Sections[target].Worker==0)) target=-1;
            w.section=target;
            if(target>=0) dest=Repairs[target];
            else if(hull.Water>0) dest=BailPost(w,other);
            byte input=0;
            if(dest==w.home) Lookout(w,ref pose,empty,dt);
            else if(!Walk(w,ref pose,dest,empty,dt,SprintSpeed))
            {
                pose.Facing=pose.Feet.x<0 ? -90 : 90;
                if(target>=0) { input=HullDamage.Repair;pose.Action=TaskAtSea.Repair; }
                else if(hull.Water>0) { input=HullDamage.Bail;pose.Action=TaskAtSea.Bail; }
            }
            var p=pose.Feet;
            hull.Work(stores,w.Id,p.x,p.y,p.z,input,dt*(float)hand.Rate(Duty.Shipwright));
            if(input==HullDamage.Repair && !hull.Sections[target].CanPatch) w.unbrace=.196f;
            pose.Bucket=(ushort)Mathf.RoundToInt(hull.Stroke(w.Id)*65535);
            if(input!=0) Earn(hand,Duty.Shipwright,dt);
        }

        static void Earn(Hand h,Duty role,float seconds)
        {
            h.RecordWork(role,seconds);
            h.RecordService(seconds);
        }

        const float PlanSeconds = .28f, AimSeconds = .08f, SwitchSeconds = 1.12f;
        const float SettleSeconds = .75f, SwitchAdvantage = .9f, CanvasPenalty = 3.5f;

        static void ResetAim(Worker w)
        {
            w.think = w.check = w.settle = w.gap = 0;
            w.tracking = false;
            w.alternative = -1;
        }

        static float TravelSeconds(Worker w, Vector3 feet, int gun)
        {
            int stop = w.step;
            float metres = Vector3.Distance(feet, Stops[stop]);
            while (stop != Guns[gun])
            {
                int next = Next(stop, Guns[gun]);
                metres += Vector3.Distance(Stops[stop], Stops[next]);
                stop = next;
            }
            return metres / SprintSpeed;
        }

        static int Choose(Worker w, Worker other, Vector3 feet, GunBattery battery, PatrolRange range,
            Ocean.Frame sea, bool manned)
        {
            // Reloading can overlap the walk. Keep the current post on a tie,
            // even when a second gun is already loaded.
            int best = -1;
            float score = float.MaxValue;
            bool busy=manned && !battery.Guns[w.gun].Ready;
            if(busy && w.tracking) return w.gun;
            if (manned && w.tracking)
            {
                best = w.gun;
                score = w.aim.Cost + (w.aim.Canvas ? CanvasPenalty : 0) - SwitchAdvantage;
            }
            for (int i = 0; i < GunBattery.Count; i++)
            {
                ref var state = ref battery.Guns[i];
                if (!battery.Installed(i) || i == other.gun || state.Owner != 0) continue;
                if(busy && battery.Facing(i)==battery.Facing(w.gun)) continue;
                float walk = TravelSeconds(w, feet, i);
                float delay = Mathf.Min(2.5f, Mathf.Max(walk, state.Remaining));
                bool bears = CrewAim.Find(battery, range, sea, i, delay, out var aim);
                // If it's a fleeting shot, prefer a station that will still bear on arrival.
                if (!bears && (busy || !CrewAim.Find(battery, range, sea, i, 0, out aim))) continue;
                if (busy && (walk+SettleSeconds>=battery.Guns[w.gun].Remaining ||
                    state.Remaining+SwitchAdvantage>=battery.Guns[w.gun].Remaining)) continue;
                float cost = Mathf.Max(walk + SettleSeconds, state.Remaining) + aim.Cost;
                if (!bears) cost += 2;
                if (aim.Canvas) cost += CanvasPenalty;
                if (i == w.gun) cost -= SwitchAdvantage;
                if (cost < score) { best = i; score = cost; }
            }
            return best;
        }

        void Shoot(Hand h, Worker w, Worker other, ref WatchPose pose,
            GunBattery battery, PatrolRange range, Ocean.Frame sea, float dt)
        {
            // Intent on the way to a station never locks a player out.
            if (w.gun >= 0 && (!battery.Installed(w.gun) ||
                (battery.Guns[w.gun].Owner != 0 && battery.Guns[w.gun].Owner != w.Id)))
            {
                battery.Release(w.Id);
                w.gun = -1;
                ResetAim(w);
            }
            bool manned = w.gun >= 0 && battery.Guns[w.gun].Owner == w.Id;
            bool reloading = manned && !battery.Guns[w.gun].Ready;
            w.think -= dt;
            w.check -= dt;
            if (w.alternative != w.gun) w.gap += dt;

            // Stay through reload unless a sustained turn has actually
            // opened a better shot across the deck. Never race a sister gun.
            if (w.think <= 0)
            {
                w.think = PlanSeconds;
                int best = Choose(w, other, pose.Feet, battery, range, sea, manned);
                if (best != w.alternative || best == w.gun) w.gap = 0;
                w.alternative = best;
                bool cross=reloading && best>=0 && best!=w.gun && !w.tracking &&
                    GunLoading.CanCross(battery.Guns[w.gun].Remaining,battery.ReloadTime) &&
                    !CrewAim.Find(battery,range,sea,w.gun,1,out _) &&
                    CrewAim.Find(battery,range,sea,best,0,out _);
                if ((!reloading || cross) && best != w.gun && (w.gun < 0 || w.gap >= SwitchSeconds))
                {
                    if(cross) battery.CrossDeck(w.gun);
                    battery.Release(w.Id);
                    w.gun = best;
                    ResetAim(w);
                    w.think = PlanSeconds;
                }
            }

            int gun = w.gun;
            if (gun < 0) { Lookout(w,ref pose,battery.EmptyMask,dt); return; }
            if (Walk(w, ref pose, Guns[gun], battery.EmptyMask, dt, SprintSpeed)) return;
            WorkGun(h,w,ref pose,battery,range,sea,gun,dt);
        }

        static void WorkGun(Hand h,Worker w,ref WatchPose pose,GunBattery battery,PatrolRange range,Ocean.Frame sea,int gun,float dt,
            PatrolRange.Preview trial=null)
        {
            ref var state = ref battery.Guns[gun];
            if (state.Owner == 0)
            {
                if (!battery.Apply(w.Id, pose.Feet, new GunBattery.Request {
                    Index = gun, Turn = state.Turn, Kind = GunBattery.Action.Take }, sea)) return;
                ResetAim(w);
            }
            pose.Action = TaskAtSea.Gun;
            pose.Facing = battery.Facing(gun) * 90 + state.Traverse;
            float rate = (float)h.Rate(Duty.Gunner);
            w.settle += dt * rate;
            bool update = w.check <= 0;
            if (update)
            {
                w.check = AimSeconds;
                w.tracking = CrewAim.Find(battery, range, sea, gun, 0, out w.aim,
                    state.Ready || state.Remaining < .45f ? w.forecast : null,trial);
            }
            if (!w.tracking) return;

            // Turn the real barrel over multiple ticks. A reasonable alignment
            // within the spread is enough. Fire from these angles, never snap.
            var goal = w.aim.Angles;
            var bore = new Vector2(
                Mathf.MoveTowards(state.Traverse, goal.x, GunCycle.TraverseRate * dt * rate),
                Mathf.MoveTowards(state.Elevation, goal.y, GunCycle.ElevationRate * dt * rate));
            bool fire = update && state.Ready && w.settle >= SettleSeconds &&
                (goal - bore).sqrMagnitude <= GunCycle.SpreadDegrees * GunCycle.SpreadDegrees;
            if (battery.Apply(w.Id, pose.Feet, new GunBattery.Request {
                Index = gun, Turn = state.Turn, Traverse = bore.x, Elevation = bore.y,
                Kind = fire ? GunBattery.Action.Fire : GunBattery.Action.Aim }, sea) && fire)
            {
                Earn(h, Duty.Gunner, battery.ReloadTime);
                w.settle = w.gap = 0;
                w.alternative = gun;
            }
            pose.Facing = battery.Facing(gun) * 90 + state.Traverse;
        }
    }
}
