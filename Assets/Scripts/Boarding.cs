using PirateGame.Gunnery;
using PirateGame.Shipwright;
using Unity.Netcode;
using UnityEngine;

namespace PirateGame
{
    // Metres and seconds. Only the voyage authority changes the phase. A client
    // joining mid-haul can reconstruct both hooks from this and the hull poses.
    internal struct Boarding : INetworkSerializeByMemcpy
    {
        internal enum Phase : byte { Free, Muster, Cast, Haul, Lay, Storm, Victory, Defeat, Retreat }
        internal Phase Stage;
        internal byte PirateMorale, EnemyMorale;
        internal int Ship, Side, Ahead;
        // The captain's chosen rack is fixed for the whole order, including
        // when the pair leave their chains to pick up the plank.
        internal int CaptainPost;
        internal bool Paired => Active && CaptainPost>=0;
        internal int HirePost(int berth) => Paired ? 1-CaptainPost : berth;
        internal bool Caught => Stage is Phase.Haul or Phase.Lay || Bridged;
        internal ulong Captain;
        internal float Clock, Duration;
        internal bool Active => Stage!=Phase.Free;
        internal bool Finished => Stage==Phase.Victory || Stage==Phase.Defeat;
        internal bool Routed => Stage==Phase.Retreat || Stage==Phase.Defeat && Bridged && PirateMorale==0;
        internal bool Bridged, Recalling;
        internal int Tier => Ship/2;
        internal byte Commission;
        internal uint BrokenStores;
        internal WarshipPlan Plan=>WarshipPlan.Get(Commission);
        internal StorePlan Stores=>StorePlan.Navy(Commission==0 ? Tier+1 : Commission);
        internal PrizeHold Hold=>new(Tier,Plan);
        internal int Bank => -Side*Ahead;
        internal float Gate => Plan?.gate ?? PatrolRange.Gate(Tier);
        // Wheel steps on the three original brigs. The commissioned hulls
        // already include their quarterdecks in the walkable deck plan.
        internal float QuarterRim => Tier==0 ? -7.121f : Tier==1 ? -8.818f : -10.43f;
        internal float QuarterFoot => QuarterRim+(Tier==0 ? .584f : Tier==1 ? 1.106f : 1.352f);
        internal float QuarterHeight => Tier==0 ? .45f : Tier==1 ? .9f : 1.1f;
        internal float QuarterFloor(float z) => QuarterHeight*Mathf.InverseLerp(QuarterFoot,QuarterRim,z);
        internal float Beam => Plan?.Rail ?? (Tier==0 ? 3.06f : Tier==1 ? 3.84f : 4.29f);
        internal bool OpenDeck(Vector3 local)
        {
            if(Plan!=null) return Plan.Floor(local,out _,broken:BrokenStores);
            if(Stores.Blocks(local,local,BrokenStores)) return false;
            int tier=Tier;
            float across=Mathf.Abs(local.x);
            float gap=Mathf.Abs(local.z-Gate);
            if(local.z<=QuarterRim)
                return across<1.68f && local.z>=QuarterRim-(tier==0 ? 2.79f : 3.1f);
            if(local.z<QuarterFoot) return across<.54f;
            if(local.z<QuarterFoot+.83f && across<1.62f) return true;
            if(gap<=.55f && across<=Beam+.05f) return true;
            // Keep feet off both open stairwells and out of the gun carriages.
            if(across<(tier==0 ? .86f : 1.12f) || across>Beam-.52f ||
                local.z<-(tier==0 ? 6.65f : tier==1 ? 8.3f : 9.6f) ||
                local.z>(tier==0 ? 5.4f : tier==1 ? 6.8f : 8.2f)) return false;
            for(int g=PatrolBattery.Start(tier);g<PatrolBattery.Start(tier+1);g++)
            {
                var gun=PatrolBattery.Pivot(g);
                if(Mathf.Abs(local.z-gun.z)<.78f && Mathf.Abs(local.x-gun.x)<1.23f) return false;
            }
            return true;
        }

        internal float Progress => Duration>0 ? Mathf.Clamp01(Clock/Duration) : 0;

        internal const float Reach=13, Lane=1.58f, HalfWidth=.54f;
        internal const float Pickup=.36f, Windup=1.16f, Flight=.92f, CastSeconds=Windup+Flight;
        internal const float PlankSeconds=2.96f, CheerSeconds=4;
        // One transverse plank, with room for the forward hand behind the mast.
        internal const float StowZ=-1.82f, Length=2.53f, Thickness=.124f, Passage=1.32f;
        internal const float StepFoot=1.46f, StepTop=2.45f, Rail=2.82f, RailHeight=1.02f;
        internal static Vector3 Stow => new(0,Thickness,StowZ);
        internal static float StepHeight(float x) =>
            Mathf.SmoothStep(0,RailHeight,Mathf.InverseLerp(StepFoot,StepTop,Mathf.Abs(x)));

        // Both sets of steps remain usable when the shared plank leaves the deck.
        internal float Footing(float x,float z)
        {
            float across=Mathf.Abs(x);
            if(across<=StepTop && Mathf.Abs(z-Lane)<=HalfWidth) return StepHeight(x);
            if(across>Length*.5f || Mathf.Abs(z-StowZ)>HalfWidth) return 0;
            return Bridged || Stage==Phase.Lay && Clock>LiftAt ? 0 : Thickness;
        }

        // Share the lift and carry between the sailors' feet, hands and
        // the board. All tracks are sampled from the same phase clock.
        internal const float LiftAt=.62f, ReleaseAt=2.48f, Handle=.63f, HandleDepth=.06f;
        internal const float GripWidth=.19f;
        // The two outer iron cleats run across the short ends of the board.
        internal const float EndCleat=.438f;
        internal readonly struct Lift
        {
            internal readonly float Grip, Raise, Shift, Carry, Dip, Push, Throw, LetGo, Hold, Tilt;
            internal Lift(float age)
            {
                float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,age));
                Raise=Ease(LiftAt,1.34f);
                Grip=Ease(.04f,LiftAt)-Raise;
                Shift=Ease(.70f,1.35f);
                Carry=Ease(1.32f,2.22f);
                Tilt=52*(Ease(.92f,1.35f)-Ease(1.88f,2.23f));
                Push=Ease(2.24f,ReleaseAt);
                Dip=Ease(2.02f,2.24f)-Push;
                Throw=Mathf.Clamp01((age-ReleaseAt)/(PlankSeconds-ReleaseAt));
                LetGo=Ease(ReleaseAt+.06f,PlankSeconds-.04f);
                Hold=Ease(.42f,LiftAt)-Ease(ReleaseAt-.04f,ReleaseAt+.08f);
            }
            // Step slightly forward as the plank comes up. The aft carrier
            // clears the standing lane before the pair sidesteps together.
            internal float Z => Mathf.Lerp(StowZ+.15f*Raise,Lane,Carry);
            internal float Stance => Passage*Shift+.09f*Push;
            internal float Reach => .30f+.04f*Raise;
            internal Quaternion Rotation(int side) => Quaternion.Euler(-Tilt*side,90,0);
            internal Vector3 Position(int side) => new(side*(Passage*Shift-.06f*Dip+.30f*Push),
                Thickness+1.15f*Raise-.16f*Dip+.18f*Push,Z);

            // Pitch the two grips around the centre of the same rigid board.
            // Each carrier sees the uphill end on a different side.
            internal Vector3 Palm(int hand,float outward)
            {
                var grip=Quaternion.AngleAxis(outward*Tilt,Vector3.forward)*
                    new Vector3(hand*GripWidth,-HandleDepth,Reach);
                var board=Position(1);
                return grip+new Vector3(outward*(board.x-Stance),board.y,0);
            }
        }
        internal static float Heave(float age) => .5f-.5f*Mathf.Cos(Mathf.Max(0,age-.28f)*5.6f);
        internal const float KneeDrop=.36f, LowerSeconds=.52f, RiseSeconds=.57f;
        internal static float Crouch(TaskAtSea action,float age) => action switch {
            TaskAtSea.Kneel or TaskAtSea.Surrender=>Mathf.SmoothStep(0,1,age/LowerSeconds),
            TaskAtSea.Rise=>Mathf.SmoothStep(1,0,age/RiseSeconds),
            _=>0 };
        internal static float Post(int i) => Lane+(i==0 ? -1.15f : 1.15f);
        internal static Vector3 Chain(int side,int i) => new(side*2.61f,.92f,Post(i));
        // The aft hand walks forward. The forward hand backs toward the bow.
        internal static int CarrierEdge(int post) => post%2==0 ? -1 : 1;
        // Leave room for both shoulders if the captain follows immediately.
        internal const float PassingLane=.35f;
        internal float CaptainLane => CarrierEdge(CaptainPost)*PassingLane;
        internal float WorkFacing(int post) => Stage==Phase.Lay ? (post%2==0 ? 0 : 180) : 90*Side;
        internal Vector3 Station(int post) => new(Side*1.97f,Footing(Side*1.97f,Post(post)),Post(post));
        internal Vector3 WorkPosition(int post)
        {
            if(Stage!=Phase.Lay) return Station(post);
            var lift=new Lift(Clock);
            return new Vector3(Side*lift.Stance,0,lift.Z+CarrierEdge(post)*(Handle+lift.Reach));
        }
        internal Vector3 CaptainPosition
        {
            get
            {
                var work=WorkPosition(CaptainPost);
                // Step clear of the hire's run and face the crossing on release.
                if(Stage!=Phase.Lay) return work;
                return Vector3.Lerp(work,new Vector3(Side*1.10f,0,Lane+CaptainLane),new Lift(Clock).LetGo);
            }
        }
        internal float CaptainFacing => Stage==Phase.Lay
            ? Mathf.LerpAngle(WorkFacing(CaptainPost),90*Side,new Lift(Clock).LetGo) : 90*Side;
        internal Vector3 Hook(int i) => new(Bank*(Beam-.08f),1.17f,Gate+(i==0 ? -1 : 1)*Ahead*1.09f);
        internal Vector3 Near => new(Side*Rail,RailHeight,Lane);
        internal Vector3 Far => new(Bank*(Beam-.27f),.11f,Gate);
        internal Vector3 Entry => new(Bank*(Plan?.Aisle ?? (Tier==0 ? 1.12f : 1.42f)),0,Gate);

        internal void Begin(Phase stage,float duration=0)
        {
            Stage=stage;
            Clock=0;
            Duration=duration;
        }

        internal static bool Find(in Sailing.State s,PatrolRange range,out Boarding best,BoardingRoutes routes=null)
        {
            best=default;
            float nearest=float.PositiveInfinity;
            var bow=PatrolBrig.Forward(s.Heading);
            var right=new Vector2(bow.y,-bow.x);
            for(int i=0;i<range.Brigs.Length;i++)
            {
                ref var b=ref range.Brigs[i];
                if(!b.Afloat(s.Seconds) || b.Boarded || b.ShipTier>(routes?.Tier ?? 1)+1 || !range.SailsDown(i)) continue;
                float dot=Vector2.Dot(bow,PatrolBrig.Forward(b.Heading));
                if(Mathf.Abs(dot)<.72f) continue;
                var d=b.Position-s.Position;
                float across=Vector2.Dot(d,right);
                if(Mathf.Abs(across)<5 || Mathf.Abs(Vector2.Dot(d,bow))>8) continue;
                var test=new Boarding { Ship=i,Commission=(byte)b.Code,BrokenStores=b.BrokenStores,Side=across>0 ? 1 : -1,Ahead=dot>0 ? 1 : -1 };
                var pose=test.Relative(new Ocean.Frame(s),b);
                float span=0;
                if(routes!=null)
                {
                    if(!routes.InReach(test,pose,ref span)) continue;
                }
                else for(int j=0;j<2;j++)
                {
                    var start=Chain(test.Side,j);
                    var end=pose.position+pose.rotation*test.Hook(j);
                    span=Mathf.Max(span,Vector3.Distance(start,end));
                }
                if(span>Reach || span>=nearest || !range.ClearShot(s.Position,i,s.Seconds)) continue;
                bool living=false;
                foreach(var hand in range.Watch[i]) living|=hand.Combatant;
                if(!living) continue;
                nearest=span;
                best=test;
            }
            return best.Side!=0;
        }

        internal Pose Relative(Ocean.Frame sea,in PatrolBrig brig)
        {
            var pose=brig.At(sea.Time);
            return new Pose(sea.ToDeck(pose.position),Quaternion.Inverse(sea.Rotation)*pose.rotation);
        }

        // Align the waist with the open entry between gun ports. Leave some
        // overlap at the far rail for the rigid plank as the two decks roll.
        internal void Alongside(in PatrolBrig target,out Vector2 centre,out float heading,BoardingRoutes routes=null)
        {
            heading=target.Heading+(Ahead<0 ? 180 : 0);
            var bow=PatrolBrig.Forward(heading);
            var right=new Vector2(bow.y,-bow.x);
            float rail=routes==null ? Rail : routes.Paths[routes.Paths.Length/2].rail;
            float gap=Plan?.Span ?? (routes==null ? 1.95f : 2.20f);
            centre=target.Position+bow*(routes?.Centre(this) ?? Gate*Ahead-Lane)-right*(Side*(Beam+rail+gap));
        }
    }

    // The authority plans once, before anyone leaves a station. Both hulls
    // sample the same approach, including when the hands pause to save the ship.
    internal struct BoardingApproach
    {
        const float DriftLimit=.12f, DriftRate=.36f, PullSpeed=1.65f;
        readonly Vector2 home,away,travel;
        readonly float heading,bearing,turn,share;
        internal readonly float HaulSeconds;
        float drift;

        internal BoardingApproach(Boarding order,in Sailing.State ship,PatrolBrig target,
            bool moored,BoardingRoutes routes)
        {
            home=ship.Position;
            away=target.Position;
            heading=ship.Heading;
            bearing=target.Heading;
            share=moored ? 0 : .3f;
            turn=Mathf.DeltaAngle(heading,bearing+(order.Ahead<0 ? 180 : 0));
            target.Heading=bearing-turn*share;
            order.Alongside(target,out var end,out _,routes);
            travel=end-home;
            HaulSeconds=Mathf.Clamp(travel.magnitude/PullSpeed,2.5f,8);
            drift=0;
        }

        internal void Step(ref Sailing.State ship,ref PatrolBrig target,Boarding order,float dt)
        {
            // Even a long muster cannot pull the ships together without hooks.
            // Accelerate from release through flight and ease to rest at the lift.
            float elapsed=order.Stage==Boarding.Phase.Haul ? Boarding.Flight+order.Clock :
                order.Stage==Boarding.Phase.Cast ? order.Clock-Boarding.Windup : -1;
            if(elapsed<0) drift=Mathf.Lerp(drift,DriftLimit,1-Mathf.Exp(-DriftRate*dt));
            float duration=Boarding.Flight+HaulSeconds;
            float u=Mathf.Clamp01(elapsed/duration);
            // Carry the closing speed through the release instead of briefly stopping.
            float speed=(DriftLimit-drift)*DriftRate;
            float t=Mathf.SmoothStep(drift,1,u)+speed*duration*u*(1-u)*(1-u);
            ship.Position=home+travel*(t*(1-share));
            ship.Heading=heading+turn*(t*(1-share));
            target.Position=away-travel*(t*share);
            target.Heading=bearing-turn*(t*share);
        }
    }

    // Player and hires always stay in Jackal coordinates. The enemy deck has
    // a changing elevation and slope in that frame, even with both ships stopped.
    internal readonly partial struct BoardingDeck
    {
        internal readonly Boarding Fight;
        readonly Pose pose;
        readonly Quaternion inverse;
        readonly float beyondPlanks;
        internal readonly Vector3 End;
        internal BoardingDeck(Boarding fight,Ocean.Frame sea,in PatrolBrig brig,BoardingRoutes routes=null)
        {
            Fight=fight;
            Routes=routes;
            pose=fight.Relative(sea,brig);
            inverse=Quaternion.Inverse(pose.rotation);
            End=pose.position+pose.rotation*fight.Far;
            // Once a foot is past every landing it cannot be on a ramp.
            // Recompute the bound for each new relative pitch of the hulls.
            beyondPlanks=0;
            if(routes!=null && fight.Bridged)
                for(int j=0;j<routes.Paths.Length;j++)
                {
                    beyondPlanks=Mathf.Max(beyondPlanks,routes.Paths[j].rail);
                    beyondPlanks=Mathf.Max(beyondPlanks,Far(j).x*fight.Side);
                    beyondPlanks=Mathf.Max(beyondPlanks,Entry(j).x*fight.Side);
                }
        }
        internal Vector3 Here(Vector3 local) => pose.position+pose.rotation*local;
        internal Vector3 There(Vector3 feet) => inverse*(feet-pose.position);
        internal Vector3 Direction(Vector3 d) => inverse*d;
        internal bool Won => Fight.Stage==Boarding.Phase.Victory;

        // Intersect the vertical line over a Jackal-space footstep with the
        // moving stair slope. Reproject after clamping to either landing.
        bool StairFloor(Vector3 local, float deckHeight, ref float height)
        {
            var hold=new PrizeHold(Fight.Tier);
            var axis=inverse*Vector3.up;
            float slope=hold.Floor/(hold.Foot-hold.Rim);
            float dy=Mathf.Clamp(slope*(local.z-hold.Rim)/(axis.y-slope*axis.z),hold.Floor/axis.y,0);
            if(!hold.OnStairs(local+axis*dy)) return false;
            height=deckHeight+dy;
            return true;
        }
        // All three patrols have a second stair rising to the cabin under
        // the wheel. Use the actual two landings, in the same frame as StairFloor.
        bool PatrolCabin(Vector3 local,ref float height)
        {
            int tier=Fight.Tier;
            (float bottom,float rim,float sole,float limit)=tier switch {
                0=>(-7.646f,-8.312f,-1.79f,-9.04f),
                1=>(-9.025f,-10.244f,-1.41f,-11.40f),
                _=>(-10.521f,-11.94f,-1.26f,-13.35f)
            };
            var hold=Fight.Hold;
            var axis=inverse*Vector3.up;
            float slope=(sole-hold.Floor)/(rim-bottom);
            float dy=Mathf.Clamp((hold.Floor+slope*(local.z-bottom))/(axis.y-slope*axis.z),
                hold.Floor/axis.y,sole/axis.y);
            var p=local+axis*dy;
            float across=Mathf.Abs(p.x);
            if(p.z>hold.Foot-.1f || p.z<limit) return false;
            if(tier<2)
            {
                // On the smaller patrols the mess table closes the port
                // lane. Pass the rack to starboard, then clear the pumps
                // and lockers before centring on the open companionway.
                if(p.z>hold.Rack-.69f)
                {
                    if(p.x<-.99f || p.x>1.72f) return false;
                    if(p.z<hold.Rack+.65f && p.x<hold.Station.x+1.326f+CharacterBody.Radius) return false;
                }
                else if(p.z>bottom+.34f)
                {
                    if(tier==0)
                    {
                        if(p.z< -4.91f ? across>.81f : p.x<.73f || p.x>1.72f) return false;
                    }
                    else
                    {
                        float width=p.z< -7.9f ? .85f : p.z< -5.4f ? 1.35f : p.z< -4.32f ? 1.13f : 1.72f;
                        if(across>width || (p.z< -5.60f && p.z> -6.61f && across<1.12f)) return false;
                    }
                }
                else if(p.z>rim-.38f ? across>.26f :
                    tier==0 ? across>.37f : p.x<-.64f || p.x>.18f) return false;
            }
            else if(p.z>bottom+.3f)
            {
                // Go around either end of the rack. The hammocks and the
                // lantern brackets narrow both aisles past the mainmast.
                if(p.z<hold.Rack+.57f && p.z>hold.Rack-.66f &&
                    Mathf.Abs(p.x-hold.Station.x)<1.326f+CharacterBody.Radius) return false;
                if(Mathf.Abs(p.z+4.61f)<.78f && across<.78f) return false;
                if(across>(p.z> -5.46f ? 1.86f : p.z> -9.2f ? 1.46f : 1.31f)) return false;
            }
            else
            {
                // Stay between the rails and the folded door leaves. Inside,
                // the berth is to port and the chair stands beside the desk.
                if(p.z> -13f ? across>.43f : p.x< -1.02f) return false;
                if(p.z< -12.72f && p.x>.03f) return false;
            }
            height+=dy;
            return true;
        }

        internal bool Away(Vector3 feet) => Fight.Bridged && (Routes!=null ? FleetAway(feet) : feet.x*Fight.Side>1.48f &&
            (feet.x*Fight.Side>DeckLayout.WidthAt(feet.z)-.49f || Mathf.Abs(feet.z-Boarding.Lane)<=Boarding.HalfWidth && feet.y>0));

        internal Vector3 Plank(float along) => Vector3.Lerp(Fight.Near,End,along);

        // Keep a planted foot in its original local frame while the far end
        // pitches. A footprint halfway across inherits half the displacement.
        internal Vector3 Carry(BoardingDeck previous,Vector3 p,float air=0)
        {
            if(!previous.Away(p) || previous.Home(p)) return p;
            int lane=previous.PathAt(p);
            var end=previous.Far(lane);
            if(p.x*Fight.Side>=end.x*Fight.Side)
            {
                // Keep the support point planted. Rotating a free jump with
                // the hull can swing its landing through a rail or a gun.
                var lift=Vector3.up*air;
                return Here(previous.There(p-lift))+lift;
            }
            float t=Mathf.InverseLerp(previous.Near(lane).x,end.x,p.x);
            return p+t*(Far(lane)-end);
        }

        // Meet the permanent steps at the rail and follow the inclined timber.
        internal bool Floor(Vector3 at,out float height)
        {
            height=0;
            if(!Fight.Bridged) return false;
            if(Routes!=null)
            {
                if(at.x*Fight.Side<=beyondPlanks)
                {
                    if(Ramp(at,out height)) return true;
                    if(at.x*Fight.Side<Far(PathAt(at)).x*Fight.Side) return false;
                }
            }
            else
            {
                if(at.x*Fight.Side<Boarding.StepFoot) return false;
                float x=at.x*Fight.Side;
                float along=Mathf.InverseLerp(Boarding.Rail,End.x*Fight.Side,x);
                var p=Plank(along);
                if(x<End.x*Fight.Side && Mathf.Abs(at.z-p.z)<=Boarding.HalfWidth)
                {
                    height=x<Boarding.Rail ? Boarding.StepHeight(x) : p.y;
                    return true;
                }
            }
            var up=pose.rotation*Vector3.up;
            height=Vector3.Dot(pose.position-new Vector3(at.x,0,at.z),up)/up.y;
            if(Fight.Plan is WarshipPlan plan)
            {
                var query=There(at);
                var plumb=(inverse*Vector3.up)/up.y;
                if(!plan.Floor(query,out float deck,broken:Fight.BrokenStores,plumb:plumb)) return false;
                height+=deck/up.y;
                return true;
            }
            var local=There(new Vector3(at.x,height,at.z));
            if(Won && StairFloor(local,height,ref height)) return true;
            // A sailor on the upper deck can stand directly over the cabin.
            if(Won && There(at).y<-.9f)
                return PatrolCabin(local,ref height);
            if(local.z<Fight.QuarterFoot)
            {
                // Reproject the sloping stair as the two hulls roll.
                height+=Fight.QuarterFloor(local.z)/up.y;
                local=There(new Vector3(at.x,height,at.z));
                height+=(Fight.QuarterFloor(local.z)-local.y)/up.y;
            }
            return Fight.OpenDeck(local);
        }
    }
}
