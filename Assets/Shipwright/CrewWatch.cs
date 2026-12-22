using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal enum TaskAtSea : byte { Ready, Walk, Repair, Bail, Gun }
    internal struct WatchPose : Unity.Netcode.INetworkSerializeByMemcpy
    {
        internal Vector3 Feet;
        internal float Facing;
        internal TaskAtSea Action;
        internal int Recruit;
    }

    // A tree of safe walking lanes, including both ends of the real stair slope.
    // A changed order finishes the current short edge before choosing another.
    internal sealed class CrewWatch
    {
        const float Hold=DeckLayout.Hold, WalkSpeed=2.8f;
        static readonly Vector3[] Stops = {
            new(0,0,-3.26f), new(-1.43f,0,-2.1f),new(1.43f,0,-2.1f),
            new(-.72f,0,-4.65f),new(.72f,0,-4.65f),
            new(1.15f,0,1.15f),new(1.1f,0,3.16f),new(0,0,3.16f),
            new(-.48f,0,4.1f),new(.48f,0,4.1f),new(0,Hold,1.21f),
            new(-1.1f,Hold,1.21f),new(1.1f,Hold,1.21f),
            new(-1.42f,Hold,.08f),new(1.42f,Hold,.08f),
            new(-1.29f,Hold,2.24f),new(1.29f,Hold,2.24f),
            new(-.28f,Hold,-1.24f),new(-.28f,Hold,-4.72f),
            new(-1.21f,Hold,-4.86f),new(1.21f,Hold,-5.07f)
        };
        static readonly int[] Parent = {-1,0,0,0,0,2,5,6,7,7,7,10,10,11,12,11,12,13,17,18,14};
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
            internal int step, gun=-1, section=-1, home;
            internal float think, check, settle;
            internal Duty order;
            internal readonly GunCycle forecast=new();
            internal ulong Id => ulong.MaxValue-(ulong)home;
        }
        readonly Worker[] team={new(){home=1},new(){home=2}};
        internal readonly WatchPose[] Poses=new WatchPose[Crew.Capacity];

        public void Stop(GunBattery battery, HullDamage hull)
        {
            foreach(var w in team) Release(w,battery,hull);
        }

        static void Release(Worker w, GunBattery battery, HullDamage hull)
        {
            battery.Release(w.Id);
            hull.Release(w.Id);
            w.section=w.gun=-1;
            w.think=w.check=w.settle=0;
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
                if(h==null) pose=default;
                else { w.order=h.Order;pose.Action=TaskAtSea.Ready; }
            }
            foreach(var hand in crew.Roster)
            {
                if(Find(hand.Id)>=0) continue;
                int i=Poses[0].Recruit==0 ? 0 : 1;
                var w=team[i];
                w.walk=default;
                w.step=w.home;
                w.order=hand.Order;
                Poses[i]=new WatchPose { Recruit=hand.Id, Feet=Stops[w.step], Facing=i==0 ? 155 : -155 };
            }
        }

        internal int Find(int recruit)
        {
            for(int i=0;i<Poses.Length;i++) if(Poses[i].Recruit==recruit) return i;
            return -1;
        }

        static bool Arrived(Vector3 a,Vector3 b) => (a-b).sqrMagnitude<.0025f;
        static bool Walk(Worker w,ref WatchPose pose,int dest,int empty,float dt)
        {
            if(Arrived(pose.Feet,Stops[w.step]))
            {
                if (w.step==dest) return false;
                w.step=Next(w.step,dest);
            }
            var dir=Stops[w.step]-pose.Feet;
            dir.y=0;
            pose.Facing=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
            pose.Action=TaskAtSea.Walk;
            w.walk.Step(ref pose.Feet,Vector3.ClampMagnitude(dir/dt,WalkSpeed)/DeckLayout.Speed,0,dt,empty);
            return true;
        }

        internal void Step(Crew crew, HullDamage hull, GunBattery battery, PatrolRange range, Ocean.Frame frame,float dt)
        {
            for(int i=0;i<team.Length;i++)
            {
                ref var pose=ref Poses[i];
                if(pose.Recruit==0) continue;
                var hand=crew.Find(pose.Recruit);
                var w=team[i];
                var other=team[1-i];
                pose.Action=TaskAtSea.Ready;
                if(w.order==Duty.Shipwright) Control(hand,w,other,ref pose,hull,battery.EmptyMask,dt);
                else if(w.order==Duty.Gunner) Shoot(hand,w,other,ref pose,battery,range,frame,dt);
                else if(!Walk(w,ref pose,w.home,battery.EmptyMask,dt)) pose.Facing=i==0 ? 155 : -155;
            }
        }

        static void Control(Hand hand,Worker w,Worker other,ref WatchPose pose,HullDamage hull,int empty,float dt)
        {
            // Reserve a job en route without locking a human out of the actual patch.
            int dest= w.home;
            float worst=0;
            int target=-1;
            for(int i=0;i<HullDamage.Count;i++)
            {
                ref var s=ref hull.Sections[i];
                if(s.Health==HullDamage.MaxHealth || (s.Worker!=0 && s.Worker!=w.Id) || i==other.section) continue;
                float priority=100-s.Health+(i==w.section ? 101 : 0);
                if(priority>worst) { target=i;worst=priority; }
            }
            // In a nearly full hold take one bucket first, unless already patching.
            if(hull.Water>85 && (target<0 || hull.Sections[target].Worker==0)) target=-1;
            w.section=target;
            if(target>=0) dest=Repairs[target];
            else if(hull.Water>0) dest=10+w.home;
            byte input=0;
            if(!Walk(w,ref pose,dest,empty,dt))
            {
                pose.Facing=dest==w.home ? (w.home==1 ? 155 : -155) : pose.Feet.x<0 ? -90 : 90;
                if(target>=0) { input=HullDamage.Repair;pose.Action=TaskAtSea.Repair; }
                else if(hull.Water>0) { input=HullDamage.Bail;pose.Action=TaskAtSea.Bail; }
            }
            var p=pose.Feet;
            hull.Work(w.Id,p.x,p.y,p.z,input,dt*(float)hand.Rate(Duty.Shipwright));
            if(input!=0) Earn(hand,Duty.Shipwright,dt);
        }

        static void Earn(Hand h,Duty role,float seconds)
        {
            h.RecordWork(role,seconds);
            h.RecordService(seconds);
        }

        static void Shoot(Hand h, Worker w, Worker other,ref WatchPose pose,
            GunBattery battery,PatrolRange range,Ocean.Frame sea,float dt)
        {
            if (w.gun>=0 && (!battery.Installed(w.gun) ||
                (battery.Guns[w.gun].Owner!=0 && battery.Guns[w.gun].Owner!=w.Id)))
            {
                battery.Release(w.Id);
                w.gun=-1;
                w.think=0;
            }
            w.think-=dt;
            if(w.think<=0)
            {
                w.think=.32f;
                int best=-1;
                float score=float.MaxValue;
                for(int j=0;j<GunBattery.Count;j++)
                {
                    if(!battery.Installed(j) || j==other.gun ||
                        (battery.Guns[j].Owner!=0 && battery.Guns[j].Owner!=w.Id)) continue;
                    if(!CrewAim.Try(battery,range,sea,j,out _)) continue;
                    float distance=(pose.Feet-Stops[Guns[j]]).sqrMagnitude-(j==w.gun ? 64 : 0);
                    if(distance<score) { best=j;score=distance; }
                }
                if(best!=w.gun)
                {
                    battery.Release(w.Id);
                    w.settle=w.check=0;
                    w.gun=best;
                }
            }
            int gun=w.gun;
            if(Walk(w,ref pose,gun<0 ? w.home : Guns[gun],battery.EmptyMask,dt)) return;
            if(gun<0) { pose.Facing=w.home==1 ? 155 : -155; return; }
            ref var state=ref battery.Guns[gun];
            if (state.Owner==0 && !battery.Apply(w.Id,pose.Feet,new GunBattery.Request {
                Index=gun,Turn=state.Turn,Kind=GunBattery.Action.Take },sea)) return;
            if (state.Owner!=w.Id) return;
            pose.Facing=GunBattery.Side(gun)*90+state.Traverse;
            pose.Action=TaskAtSea.Gun;
            w.settle+=dt*(float)h.Rate(Duty.Gunner);
            w.check-=dt;
            if(w.check>0) return;
            w.check=.15f;
            bool ready=state.Ready && w.settle>=.75f;
            if(!CrewAim.Try(battery,range,sea,gun,out var angles,ready ? w.forecast : null)) return;
            if (battery.Apply(w.Id,pose.Feet,new GunBattery.Request {
                Index=gun,Turn=state.Turn,Traverse=angles.x,Elevation=angles.y,
                Kind=ready ? GunBattery.Action.Fire : GunBattery.Action.Aim },sea) && ready)
            {
                Earn(h,Duty.Gunner,battery.ReloadTime);
                w.settle=0;
            }
        }
    }
}
