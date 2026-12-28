using PirateGame.Shipwright;
using Unity.Netcode;
using UnityEngine;

namespace PirateGame.Gunnery
{
    internal sealed partial class PatrolRange
    {
        internal enum WatchRole : byte { Captain, Shipwright, Gunner, Rifleman }

        // Four bytes per cut. Angles are measured across the surface facing
        // the attacker. A blocked hit flinches without opening a new cut.
        internal enum Stroke : sbyte { None, Block, Cut=-30, Return=28, Chop=-64, Level=6, Jab=90 }

        internal struct BladeMark
        {
            internal BulletMark Line;
            internal Stroke Stroke;
        }

        // At 35+ damage per clean hit a watchman can take at most three.
        // Keep all three in the watch snapshot, including the finishing blow.
        internal struct BladeWounds
        {
            internal BladeMark First,Second,Third;
            internal BulletMark Latest=>Third.Stroke!=Stroke.None ? Third.Line :
                Second.Stroke!=Stroke.None ? Second.Line : First.Line;

            internal void Add(BladeMark mark)
            {
                if(!First.Line.Present) First=mark;
                else if(!Second.Line.Present) Second=mark;
                else Third=mark;
            }
        }

        // Between gun ports, mirrored to the threatened broadside. Metres in each hull.
        static readonly Vector3[][] RiflePosts = {
            new Vector3[] { new(1.94f,0,.75f) },
            new Vector3[] { new(2.52f,0,2.1f), new(2.52f,0,-2.1f), new(2.23f,0,-7.12f) },
            new Vector3[] { new(2.86f,0,.37f), new(2.64f,0,-5.64f), new(2.83f,0,-2.72f),
                new(2.8f,0,3.5f), new(2.47f,0,6.08f), new(2.23f,0,7.2f), new(2.56f,0,-7.02f) }
        };

        internal struct Watchman : INetworkSerializeByMemcpy
        {
            internal Vector3 Feet;
            internal CharacterHealth Health;
            internal BladeWounds Wounds;
            internal CrewReaction Reaction;
            internal short Facing;
            internal TaskAtSea Action;
            internal sbyte Gun;
            // Four roles use the low two bits. Keep the attack take in
            // the same byte, independent of lost or skipped snapshots.
            byte post;
            internal WatchRole Role { get=>(WatchRole)(post&3); set=>post=(byte)((post&~3)|(int)value); }
            internal int Take { get=>(post>>2)&3; set=>post=(byte)((post&~12)|((value&3)<<2)); }
            internal Item Weapon;
            internal sbyte Elevation;
            // Space to withdraw the stock in close quarters, in centimetres.
            internal byte BladeSpace;
            internal float FiredAt, ActionStart;
            internal float Crouch(float now) => Boarding.Crouch(Action,now-ActionStart);
            internal bool Rifle => Role==WatchRole.Rifleman;
            internal float ReloadSeconds => Rifle ? DeckSession.MusketReload : DeckSession.ReloadSeconds;
            // The packet already carries the role, held firearm and action. The
            // one-handed cut token selects the role's actual edge on the client.
            internal Item InHand(bool boarded)
            {
                if(Rifle) return Weapon;
                if(!boarded) return Item.Empty;
                return Action is TaskAtSea.Fence or TaskAtSea.Block or TaskAtSea.Guard or TaskAtSea.GuardStep
                    or TaskAtSea.Slash or TaskAtSea.Backcut or TaskAtSea.Chop or TaskAtSea.Rush or TaskAtSea.Dodge
                    or TaskAtSea.Recoil or TaskAtSea.Circle or TaskAtSea.Charge ?
                    Weapon==Item.OfficerFlintlock ? Item.OfficerCutlass :
                    Weapon==Item.FineFlintlock ? Item.FineCutlass : Item.Cutlass : Weapon;
            }

            internal void TakeBlade(int damage,Vector3 travel,float across,Stroke stroke,BulletMark line)
            {
                if(Health.Dead) return;
                if(Health.HP==CharacterHealth.Maximum) Wounds=default;
                Wounds.Add(new BladeMark { Stroke=stroke, Line=stroke==Stroke.Block ? default : line });
                Health.MeleeHit(damage,travel,across);
            }
        }
        internal readonly Watchman[][] Watch = new Watchman[PatrolBrig.Count][];
        internal readonly RifleLine[] Lines = new RifleLine[PatrolBrig.Count];
        PatrolBattery watchBattery;
        readonly CrewPath[][] patrolPaths=new CrewPath[PatrolBrig.Count][];

        readonly struct WatchPassage : IDeckPassage
        {
            readonly PatrolRange range;
            readonly int ship,slot;
            internal WatchPassage(PatrolRange range,int ship,int slot)
            {
                this.range=range;
                this.ship=ship;
                this.slot=slot;
            }
            public bool Clear(Vector3 from,Vector3 to,bool detour)
            {
                var line=range.Watch[ship];
                for(int i=0;i<line.Length;i++)
                    if(i!=slot && !line[i].Health.Dead && CharacterBody.Blocks(from,to,range.BodyAt(line[i])))
                        return false;
                // Move performs the final sweep against the real fittings.
                return !detour || range.Fits(ship,slot,from,to,false);
            }
        }

        internal Vector3 BodyAt(in Watchman sailor)
        {
            int gun=sailor.Gun;
            return sailor.Action==TaskAtSea.Gun && gun>=0 && watchBattery!=null &&
                watchBattery.Guns[gun].Remaining>0
                ? GunLoading.British(watchBattery,gun).Feet(sailor.Feet) : sailor.Feet;
        }

        Quaternion FacingAt(in Watchman sailor)
        {
            var facing=Quaternion.Euler(0,sailor.Facing,0);
            if(sailor.Action!=TaskAtSea.Gun || sailor.Gun<0 || watchBattery==null) return facing;
            var load=GunLoading.British(watchBattery,sailor.Gun);
            return Quaternion.Slerp(facing,load.Facing,load.Step);
        }

        void LeaveStation(ref Watchman sailor)
        {
            sailor.Feet=BodyAt(sailor);
            sailor.Facing=(short)Mathf.RoundToInt(FacingAt(sailor).eulerAngles.y);
            sailor.Gun=-1;
            sailor.Action=TaskAtSea.Ready;
            sailor.Reaction=default;
        }

        internal void PassShot(Vector3 from,Vector3 to,float time,CrewReaction.Sound cause)
        {
            for(int i=0;i<Brigs.Length;i++)
            {
                ref var brig=ref Brigs[i];
                if(!brig.Afloat(time)) continue;
                if(cause==CrewReaction.Sound.Incoming && (brig.Centre(time)-to).sqrMagnitude>25*25) continue;
                var pose=brig.At(time);
                Hear(i,Local(pose,from),Local(pose,to),cause);
            }
        }

        internal void Blast(int gun)
        {
            int tier=PatrolBattery.Tier(gun);
            var pivot=PatrolBattery.Pivot(gun);
            Hear(2*tier+1,pivot,pivot,CrewReaction.Sound.Cannon,Gunner(gun));
        }

        void Hear(int ship,Vector3 from,Vector3 to,CrewReaction.Sound cause,int skip=-1)
        {
            var crew=Watch[ship];
            for(int i=0;i<crew.Length;i++)
                if(i!=skip && !crew[i].Health.Disabled)
                    crew[i].Reaction.Hear(BodyAt(crew[i]),from,to,cause);
        }

        // Tier I shares one gunner. Larger ships have one per opposing pair.
        static int FirstRifleman(int tier) => 1 + Gunner(PatrolBattery.Start(tier+1)-1);

        static Vector3 Post(int tier, int slot)
        {
            if (slot == 0) return tier switch {
                0 => new Vector3(0,.45f,-9.545f),
                1 => new Vector3(0,.9f,-11.469f),
                _ => new Vector3(0,1.1f,-13.169f)
            };
            if (slot == 1) return new Vector3(-1.06f,0,tier == 0 ? 6.28f : tier == 1 ? 7.81f : 10.67f);
            int sentry=slot-FirstRifleman(tier);
            if (sentry>=0) return RiflePosts[tier][sentry];
            var pivot = PatrolBattery.Pivot(PatrolBattery.Start(tier) + slot - 2);
            float x = tier == 0 ? 1.154f : tier == 1 ? 1.4f : -pivot.x - 1.62f;
            return new Vector3(x,0,pivot.z + (tier == 0 ? -.887f : .135f));
        }

        // Normal patrol movement keeps the captain on the stern and gunners
        // in their own lanes. Return survivors without replacing the watch.
        internal void StandDownBoarders(int index)
        {
            for(int i=0;i<Watch[index].Length;i++)
            {
                ref var sailor=ref Watch[index][i];
                if(sailor.Health.Dead) continue;
                sailor.Feet=Brigs[index].Plan?.posts[i].at ?? Post(index/2,i);
                sailor.Action=TaskAtSea.Ready;
                sailor.Elevation=0;
            }
        }

        internal void Muster(int index)
        {
            int tier = index/2;
            Bind(index);
            Stores[index]=Inventory.Ship(Brigs[index].ShipTier);
            if(Brigs[index].Plan is WarshipPlan plan){MusterShip(index,plan);return;}
            int first=FirstRifleman(tier);
            var watch = Watch[index] = new Watchman[first+RiflePosts[tier].Length];
            patrolPaths[index]=new CrewPath[watch.Length];
            Lines[index]=new RifleLine(first,watch.Length);
            for (int i=0; i<watch.Length; i++)
            {
                var feet=Post(tier,i);
                var role=i==0 ? WatchRole.Captain : i==1 ? WatchRole.Shipwright :
                    i<first ? WatchRole.Gunner : WatchRole.Rifleman;
                watch[i]=new Watchman { Feet=feet, Facing=(short)(i==0 ? 0 : feet.x<0 ? -81 : 84),
                    Role=role, Weapon=role==WatchRole.Rifleman ? Item.Musket : Item.Flintlock, Gun=-1 };
            }
        }

        internal static int Gunner(int gun) => PatrolBattery.Tier(gun)==0 ? 2 : 2+PatrolBattery.Slot(gun);

        internal bool Manned(int gun)
        {
            int tier = PatrolBattery.Tier(gun);
            if(Brigs[2*tier+1].Plan!=null) return NavalPort(gun,out _);
            return !Watch[2*tier+1][Gunner(gun)].Health.Disabled;
        }

        internal bool AtGun(int gun)
        {
            if(Brigs[2*PatrolBattery.Tier(gun)+1].Plan!=null) return Manned(gun);
            ref var sailor=ref Watch[2*PatrolBattery.Tier(gun)+1][Gunner(gun)];
            return sailor.Gun==gun && sailor.Action==TaskAtSea.Gun && !sailor.Health.Disabled;
        }

        // The smallest watch serves a whole side. Work one carriage through
        // its reload, then cross to the other on the next rolling pair.
        static int WorkingGun(int tier,int slot,int side,int current,PatrolBattery battery)
        {
            int first=PatrolBattery.Start(tier);
            int count=(PatrolBattery.Start(tier+1)-first)/2;
            int aft=first+(side>0 ? count : 0);
            if(current>=0 && battery.Guns[current].Remaining>0) return current;
            if(tier!=0) return aft+slot-2;
            return aft+((battery.Guns[aft+1].Shot & 1)==0 ? 1 : 0);
        }

        // Walk a short watch on the working deck. Give the gun crews separate
        // lanes and stagger their pauses without consuming the combat RNG.
        static Vector3 Lookout(int tier,int slot,float clock,Vector3 home,out float facing)
        {
            float turn=Mathf.Repeat(clock/(3.1f+.16f*slot),2);
            float sign=turn<1 ? -1 : 1;
            facing=sign*(slot==0 ? 54 : slot==1 ? 78 : 108);
            if(slot==0) return home+Vector3.right*(.74f*sign);
            if(slot==1) return home+Vector3.forward*(sign*.64f-.27f);
            float length=tier==0 ? 1.2f : .75f;
            return home+Vector3.forward*(sign*length);
        }

        // The open stairwells aren't shot colliders. Cross on planking at the
        // entry gate or abaft the mainmast, using separate lanes for a pair.
        internal static float Gate(int tier) => tier==0 ? .75f : tier==1 ? 2.1f : .37f;
        static Vector3 RifleApproach(int tier,Vector3 feet,Vector3 goal)
        {
            // Two positions straddle the hatch. Pass one another at the gate,
            // then walk inside the gun crews before turning out to the rail.
            if(tier!=2 || Mathf.Abs(goal.z-Gate(tier))<1 || Mathf.Abs(goal.z-Gate(tier))>4)
                return goal;
            float x=Mathf.Sign(goal.x)*1.25f;
            float cross=Gate(tier)+Mathf.Sign(goal.z)*.37f;
            if(feet.x*goal.x>0 && Mathf.Abs(feet.z-goal.z)<.04f) return goal;
            if(Mathf.Abs(feet.x-x)<.04f) return new Vector3(x,0,goal.z);
            if(Mathf.Abs(feet.z-cross)<.04f) return new Vector3(x,0,cross);
            if(Mathf.Abs(feet.x+x)>.04f) return new Vector3(-x,0,goal.z);
            return new Vector3(-x,0,cross);
        }

        static Vector3 Approach(int tier,int slot,Vector3 feet,Vector3 goal)
        {
            float side=Mathf.Sign(goal.x);
            float lane=tier==0 ? .96f : tier==1 ? 1.29f : 1.4f;
            if(tier==0) goal.x=side*Mathf.Max(lane,Mathf.Abs(goal.x));
            lane=Mathf.Min(lane,Mathf.Abs(goal.x));
            if(feet.x*side>=lane-.06f) return goal;

            float cross=goal.z;
            if(tier==0) cross=Gate(tier);
            if(tier==1 && slot>=3) cross=Gate(tier)+(slot==3 ? -.37f : .37f);
            if(tier==2 && slot==3) cross=-6.32f;
            if(tier==2 && (slot==4 || slot==5)) cross=Gate(tier)+(slot==4 ? -.37f : .37f);
            float x=Mathf.Abs(feet.z-cross)>.06f ? feet.x : side*lane;
            return new Vector3(x,0,cross);
        }

        internal void StepWatch(int index,in Sailing.State ship,float dt,PatrolBattery battery)
        {
            watchBattery=battery;
            var watch=Watch[index];
            int tier=index/2;
            ref var brig=ref Brigs[index];
            var delta=ship.Position-brig.Position;
            var bow=PatrolBrig.Forward(brig.Heading);
            float across=bow.y*delta.x-bow.x*delta.y;
            if(brig.Plan!=null){SailWatch(index,brig.Plan,delta,across,ship.Seconds,dt);return;}
            bool afloat=brig.Afloat(ship.Seconds);
            bool fighting=index%2==1 && Engaged && !mooredDrill && battery!=null;
            var line=Lines[index];
            if(fighting && Mathf.Abs(across)>=3) line.Side=across>0 ? 1 : -1;
            for(int i=0;i<watch.Length;i++)
            {
                ref var sailor=ref watch[i];
                if(sailor.Health.Dead)
                {
                    // Keep the final pose until Muster replaces this ship's watch.
                    if(sailor.Health.Remaining>0) sailor.Health.Step(dt);
                    continue;
                }
                if(!afloat) continue;
                var feet=sailor.Feet;
                sailor.Reaction.Step(dt);
                var home=Post(tier,i);
                int prior=sailor.Gun;
                sailor.Gun=-1;
                if(sailor.Health.Disabled)
                {
                    sailor.Reaction=default;
                    sailor.Action=TaskAtSea.Stunned;
                    // The boarding passage also checks pirates on this deck.
                    if(brig.Boarded && sailor.Health.Staggered) continue;
                    Move(index,i,feet+sailor.Health.Step(dt));
                    continue;
                }

                if(brig.Boarded) continue; // Boarding combat owns movement and aim.
                // A cast-off can happen while the last reaction is still fading.
                sailor.Health.StepMelee(dt,false);
                bool gunner=sailor.Role==WatchRole.Gunner;
                bool rifle=sailor.Role==WatchRole.Rifleman;
                if(gunner) home.x=Mathf.Sign(feet.x)*Mathf.Abs(home.x);
                var goal=Lookout(tier,i,ship.Seconds+index*.83f+i*1.34f,home,out float facing);
                var alert=sailor.Reaction;
                int gun=-1;
                bool loading=prior>=0 && battery!=null && battery.Guns[prior].Remaining>0;
                if(gunner && !brig.Boarded && (fighting || loading))
                {
                    // Hold a side while the target passes across the bow.
                    int side=Mathf.Abs(across)<3 ? (feet.x>=0 ? 1 : -1) : across>0 ? 1 : -1;
                    gun=WorkingGun(tier,i,side,prior,battery);
                    sailor.Gun=(sbyte)gun;
                    var pivot=PatrolBattery.Pivot(gun);
                    side=PatrolBattery.Side(gun);
                    goal=new Vector3(pivot.x-side*1.48f,0,pivot.z);
                    facing=side*90+battery.Guns[gun].Traverse;
                    goal=Approach(tier,i,feet,goal);
                }
                else if(rifle)
                {
                    home.x*=line.Side;
                    goal=RifleApproach(tier,feet,home);
                    facing=line.Side*90;
                    if(fighting)
                        facing+=Mathf.Clamp(Mathf.DeltaAngle(facing,
                            Mathf.Atan2(across,Vector2.Dot(bow,delta)-home.z)*Mathf.Rad2Deg),-68,68);
                }
                else if(alert.Active)
                {
                    facing=alert.Timber ? alert.Bearing+180 : alert.Bearing;
                    // Step away from danger. Keep the face turned away from
                    // flying wood even after the first step has finished.
                    goal=feet;
                    if(alert.Cause!=CrewReaction.Sound.SmallArm && alert.Cause!=CrewReaction.Sound.Wounded &&
                        alert.Cause!=CrewReaction.Sound.SplinterFlinch &&
                        alert.Duration-alert.Remaining<.36f)
                        goal-=alert.Direction;
                }
                else if(fighting && i==0)
                    facing=Mathf.Atan2(across,Vector2.Dot(bow,delta))*Mathf.Rad2Deg;

                float speed=gun>=0 || rifle || alert.Active ? 2.8f : 1.35f;
                if(fighting && (gun>=0 || rifle)) speed=CrewWatch.SprintSpeed;
                bool ducking=gun<0 && alert.Active && (alert.Timber || alert.Cause==CrewReaction.Sound.Incoming);
                var step=patrolPaths[index][i].Step(new WatchPassage(this,index,i),feet,goal,speed*dt);
                bool moved=Move(index,i,step,ducking);
                var travel=sailor.Feet-feet;
                sailor.Action=moved ? TaskAtSea.Walk : TaskAtSea.Ready;
                if(moved) facing=Mathf.Atan2(travel.x,travel.z)*Mathf.Rad2Deg;
                else if(rifle && !alert.Active && !brig.Boarded && (feet-home).sqrMagnitude<.01f)
                {
                    sailor.Action=TaskAtSea.Aim;
                    if(sailor.FiredAt>0 && ship.Seconds-sailor.FiredAt<.4f) continue;
                    sailor.Elevation=0;
                }
                else if(gun>=0)
                {
                    var offset=PatrolBattery.Pivot(gun)-feet;
                    if(offset.sqrMagnitude<2.2f*2.2f) sailor.Action=TaskAtSea.Gun;
                }
                sailor.Facing=(short)Mathf.RoundToInt(facing);
            }
        }

        internal bool RoomToFall(int ship,Vector3 feet,Vector3 direction)
        {
            int tier=ship/2;
            return !geometry.SphereCast(feet+Vector3.up*.31f,.23f,direction,out _,1.32f,
                TargetLayers(ship),QueryTriggerInteraction.Ignore);
        }

        bool Move(int index,int slot,Vector3 dest,bool ducking=false)
        {
            var watch=Watch[index];
            var feet=watch[slot].Feet;
            if(feet==dest) return false;
            for(int j=0;j<watch.Length;j++)
                if(slot!=j && !watch[j].Health.Dead && CharacterBody.Blocks(feet,dest,BodyAt(watch[j])))
                    return false;
            if(!Fits(index,slot,feet,dest,ducking)) return false;
            watch[slot].Feet=dest;
            return true;
        }

        bool Fits(int index,int slot,Vector3 feet,Vector3 dest,bool ducking)
        {
            if(Brigs[index].Plan is WarshipPlan p)
                return p.Floor(dest,out float y) && Mathf.Abs(dest.y-y)<.42f;
            int tier=index/2;
            // Keep the captain on the raised stern. Test the actual gun,
            // rail and spar geometry for both walking and knockback.
            if(slot==0 ? (dest-Post(tier,0)).sqrMagnitude>1 :
                Mathf.Abs(dest.x)>(tier==0 ? 2.48f : tier==1 ? 3.15f : 3.55f)) return false;
            float gap=Mathf.Abs(dest.z-Gate(tier));
            // Leave room for bent knees and forearms at the hatch rope.
            // A sailor already alongside it can still move parallel or away.
            float clearance=tier==0 ? .83f : 1.05f;
            if(ducking && Mathf.Abs(dest.x)<Mathf.Abs(feet.x)) clearance+=.32f;
            if(Mathf.Abs(dest.x)<clearance && gap>.58f &&
                gap<(tier==0 ? 3.6f : 4.08f)) return false;
            return !geometry.CapsuleCast(feet+Vector3.up*.4f,feet+Vector3.up*1.5f,
                CharacterBody.Radius,(dest-feet).normalized,out _,(dest-feet).magnitude,
                (1 << SparLayer(tier)) | (1 << ShipLayer(index)),QueryTriggerInteraction.Ignore);
        }
    }
}
