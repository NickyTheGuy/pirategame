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
        internal enum Phase : byte { Free, Muster, Cast, Haul, Lay, Storm, Victory, Defeat }
        internal Phase Stage;
        internal int Ship, Side, Ahead, Caught, Casting;
        internal ulong Captain;
        internal float Clock, Duration;
        internal bool Active => Stage!=Phase.Free;
        internal bool Finished => Stage==Phase.Victory || Stage==Phase.Defeat;
        internal bool Bridged, Recalling;
        internal int Tier => Ship/2;
        internal int Bank => -Side*Ahead;
        internal float Gate => PatrolRange.Gate(Tier);
        internal float Beam => Tier==0 ? 3.06f : Tier==1 ? 3.84f : 4.29f;
        internal float Progress => Duration>0 ? Mathf.Clamp01(Clock/Duration) : 0;

        internal const float Reach=13, Lane=1.58f, HalfWidth=.54f;
        internal const float Windup=.48f, Flight=.85f, CastSeconds=Windup+Flight;
        internal const float PlankSeconds=3.25f, CheerSeconds=4;
        internal const float StowX=1.85f, StowZ=-.49f, Length=2.72f, Thickness=.124f;
        internal const float StepFoot=1.46f, Rail=2.45f, RailHeight=1.02f;
        internal static Vector3 Stow(int side) => new(side*StowX,Thickness,StowZ);
        internal static float StepHeight(float x) =>
            Mathf.SmoothStep(0,RailHeight,Mathf.InverseLerp(StepFoot,Rail,Mathf.Abs(x)));

        // Both rails are fitted even when no target is in range. Only the
        // timber on the working side leaves the floor when the crew lifts it.
        internal float Footing(float x,float z)
        {
            float across=Mathf.Abs(x);
            if(across<=Rail && Mathf.Abs(z-Lane)<=HalfWidth) return StepHeight(x);
            if(Mathf.Abs(across-StowX)>HalfWidth || Mathf.Abs(z-StowZ)>Length*.5f) return 0;
            return x*Side>0 && (Bridged || Stage==Phase.Lay && Clock>LiftAt) ? 0 : Thickness;
        }

        // Share the lift and sidestep between the sailors' feet, hands and
        // the board. All tracks are sampled from the same phase clock.
        internal const float LiftAt=.38f;
        internal readonly struct Lift
        {
            internal readonly float Grip, Raise, Carry, Turn, Throw, LetGo;
            internal Lift(float age)
            {
                float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,age));
                Raise=Ease(LiftAt,1.03f);
                Grip=Ease(0,LiftAt)-Raise;
                Carry=Ease(.95f,2.12f);
                Turn=Ease(1.92f,2.75f);
                Throw=Ease(2.67f,PlankSeconds);
                LetGo=Ease(2.85f,PlankSeconds);
            }
            internal float Z => Mathf.Lerp(StowZ,Lane,Carry);
        }
        internal const float KneeDrop=.36f, LowerSeconds=.52f, RiseSeconds=.57f;
        internal static float Crouch(TaskAtSea action,float age) => action switch {
            TaskAtSea.Kneel=>Mathf.SmoothStep(0,1,age/LowerSeconds),
            TaskAtSea.Rise=>Mathf.SmoothStep(1,0,age/RiseSeconds),
            _=>0 };
        internal static float Post(int i) => Lane+(i==0 ? -1.15f : 1.15f);
        internal static Vector3 Chain(int side,int i) => new(side*2.61f,.92f,Post(i));
        internal Vector3 Station(int i) => new(Side*1.97f,i==0 ? Thickness : 0,Post(i));
        internal Vector3 WorkPosition(int i)
        {
            if(Stage!=Phase.Lay) return Station(i);
            var lift=new Lift(Clock);
            float offset=i==0 ? -.56f : .56f;
            return new Vector3(Side*(1.01f+.23f*lift.Turn),0,lift.Z+offset);
        }
        internal Vector3 Hook(int i) => new(Bank*(Beam-.08f),1.17f,Gate+(i==0 ? -1 : 1)*Ahead*1.09f);
        internal Vector3 Near => new(Side*Rail,RailHeight,Lane);
        internal Vector3 Far => new(Bank*(Beam-.27f),.11f,Gate);
        internal Vector3 Entry => new(Bank*(Tier==0 ? 1.12f : 1.42f),0,Gate);

        internal void Begin(Phase stage,float duration=0)
        {
            Stage=stage;
            Clock=0;
            Duration=duration;
        }

        internal static bool Find(in Sailing.State s,PatrolRange range,out Boarding best)
        {
            best=default;
            float nearest=float.PositiveInfinity;
            var bow=PatrolBrig.Forward(s.Heading);
            var right=new Vector2(bow.y,-bow.x);
            for(int i=0;i<range.Brigs.Length;i++)
            {
                ref var b=ref range.Brigs[i];
                if(!b.Afloat(s.Seconds) || b.Boarded) continue;
                float dot=Vector2.Dot(bow,PatrolBrig.Forward(b.Heading));
                if(Mathf.Abs(dot)<.72f) continue;
                var d=b.Position-s.Position;
                float across=Vector2.Dot(d,right);
                if(Mathf.Abs(across)<5 || Mathf.Abs(Vector2.Dot(d,bow))>8) continue;
                var test=new Boarding { Ship=i,Side=across>0 ? 1 : -1,Ahead=dot>0 ? 1 : -1 };
                var pose=test.Relative(new Ocean.Frame(s),b);
                float span=0;
                for(int j=0;j<2;j++)
                {
                    var start=Chain(test.Side,j);
                    var end=pose.position+pose.rotation*test.Hook(j);
                    span=Mathf.Max(span,Vector3.Distance(start,end));
                }
                if(span>Reach || span>=nearest || !range.ClearShot(s.Position,i,s.Seconds)) continue;
                bool living=false;
                foreach(var hand in range.Watch[i]) living|=!hand.Health.Dead;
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

        // The larger ship is the anchor. Pull the Jackal's waist to the open
        // entry between gun ports, preserving a clear strip of water for the board.
        internal void Alongside(in PatrolBrig target,out Vector2 centre,out float heading)
        {
            heading=target.Heading+(Ahead<0 ? 180 : 0);
            var bow=PatrolBrig.Forward(heading);
            var right=new Vector2(bow.y,-bow.x);
            centre=target.Position+bow*(Gate*Ahead-Lane)-right*(Side*(Beam+4.65f));
        }
    }

    // Player and hires always stay in Jackal coordinates. The enemy deck has
    // a changing elevation and slope in that frame, even with both ships stopped.
    internal readonly struct BoardingDeck
    {
        internal readonly Boarding Fight;
        readonly Pose pose;
        readonly Quaternion inverse;
        internal readonly Vector3 End;
        internal BoardingDeck(Boarding fight,Ocean.Frame sea,in PatrolBrig brig)
        {
            Fight=fight;
            pose=fight.Relative(sea,brig);
            inverse=Quaternion.Inverse(pose.rotation);
            End=pose.position+pose.rotation*fight.Far;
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
        internal bool Away(Vector3 feet) => Fight.Bridged && feet.x*Fight.Side>1.48f &&
            (feet.x*Fight.Side>DeckLayout.WidthAt(feet.z)-.49f || Mathf.Abs(feet.z-Boarding.Lane)<=Boarding.HalfWidth && feet.y>0);

        internal Vector3 Plank(float along) => Vector3.Lerp(Fight.Near,End,along);

        // Keep a planted foot in its original local frame while the far end
        // pitches. A footprint halfway across inherits half the displacement.
        internal Vector3 Carry(BoardingDeck previous,Vector3 p)
        {
            if(!previous.Away(p) || p.x*Fight.Side<=Boarding.Rail) return p;
            if(p.x*Fight.Side>=previous.End.x*Fight.Side) return Here(previous.There(p));
            float t=Mathf.InverseLerp(Boarding.Rail,previous.End.x*Fight.Side,p.x*Fight.Side);
            return p+t*(End-previous.End);
        }

        // Meet the permanent steps at the rail and follow the inclined timber.
        internal bool Floor(Vector3 at,out float height)
        {
            height=0;
            if(!Fight.Bridged || at.x*Fight.Side<Boarding.StepFoot) return false;
            float x=at.x*Fight.Side;
            float along=Mathf.InverseLerp(Boarding.Rail,End.x*Fight.Side,x);
            var p=Plank(along);
            if(x<End.x*Fight.Side && Mathf.Abs(at.z-p.z)<=Boarding.HalfWidth)
            {
                height=x<Boarding.Rail ? Boarding.StepHeight(x) : p.y;
                return true;
            }
            var up=pose.rotation*Vector3.up;
            height=Vector3.Dot(pose.position-new Vector3(at.x,0,at.z),up)/up.y;
            var local=There(new Vector3(at.x,height,at.z));
            if(Won && StairFloor(local,height,ref height)) return true;
            int tier=Fight.Tier;
            float across=Mathf.Abs(local.x);
            float gap=Mathf.Abs(local.z-Fight.Gate);
            if(gap<=.55f && across<=Fight.Beam+.05f) return true;
            // Keep feet off both open stairwells and out of the gun carriages.
            if(across<(tier==0 ? .86f : 1.12f) || across>Fight.Beam-.52f ||
                local.z<-(tier==0 ? 6.65f : tier==1 ? 8.3f : 9.6f) ||
                local.z>(tier==0 ? 5.4f : tier==1 ? 6.8f : 8.2f)) return false;
            for(int g=PatrolBattery.Start(tier);g<PatrolBattery.Start(tier+1);g++)
            {
                var gun=PatrolBattery.Pivot(g);
                if(Mathf.Abs(local.z-gun.z)<.78f && Mathf.Abs(local.x-gun.x)<1.23f) return false;
            }
            return true;
        }
    }
}
