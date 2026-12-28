using PirateGame.Shipwright;
using UnityEngine;
using Phase=PirateGame.Boarding.Phase;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        internal BoardingRoutes gangways;
        int[] postOf, berthAt;
        string grappleHint;
        float hintUntil;
        void ConfigureBoarding(PirateHull hull)
        {
            int count=hull?.hires ?? Crew.Capacity;
            gangways=hull==null ? null : new BoardingRoutes(hull);
            advance=new float[count];
            nextCut=new float[count];
            cuts=new Strike[count];
            braceAgain=new float[count];
            passing=new float[count];
            switched=new bool[count];
            opponent=new int[count];
            swords=new Footwork[count];
            trips=new Trip[count];
            hirePaths=new CrewPath[count];
            postOf=new int[count];
            berthAt=new int[gangways?.Hands ?? 2];
            System.Array.Fill(postOf,-1);
            hintUntil=0;
            cargo.Fit(hull);
        }

        int Living()
        {
            int n=0;
            foreach(var p in Watch.Poses) if(p.Recruit!=0 && !p.Health.Dead) n++;
            return n;
        }
        internal bool Carrier(int i) => gangways==null ? (workers & (1<<i))!=0 : postOf[i]>=0 && postOf[i]<gangways.Hands;
        int Partner(int i)
        {
            if(gangways==null) return 1-i;
            int mate=postOf[i]<gangways.Hands ? berthAt[postOf[i]^1] : System.Array.IndexOf(postOf,postOf[i]^1);
            return mate<0 ? i : mate;
        }
        int PathFor(int i) => gangways==null ? 0 : postOf[i]%gangways.Hands/2;
        int PostFor(int i) => gangways==null ? fight.HirePost(i) : postOf[i];
        Vector3 Station(int post) => gangways==null ? fight.Station(post) :
            gangways.Paths[post/2].Station(fight.Side,post%2);
        Vector3 WorkAt(int post)
        {
            if(gangways==null) return fight.WorkPosition(post);
            if(fight.Stage!=Phase.Lay) return Station(post);
            return gangways.Paths[post/2].Carrier(fight.Side,post%2,new Boarding.Lift(fight.Clock));
        }
        Vector3 CaptainAt
        {
            get
            {
                if(gangways==null) return fight.CaptainPosition;
                var at=WorkAt(fight.CaptainPost);
                if(fight.Stage!=Phase.Lay) return at;
                var foot=gangways.Paths[fight.CaptainPost/2].Base(fight.Side);
                return Vector3.Lerp(at,foot+Vector3.forward*fight.CaptainLane,new Boarding.Lift(fight.Clock).LetGo);
            }
        }
        bool Hint(string message)
        {
            grappleHint=message;
            hintUntil=Time.unscaledTime+3.5f;
            return false;
        }

        void OnGUI()
        {
            if(!Playing || !solo || InMenu || Shipyard.IsOpen || UsingSpyglass || Time.unscaledTime>=hintUntil) return;
            float w=Mathf.Min(Screen.width-12,560);
            GUI.Box(new Rect((Screen.width-w)*.5f,Screen.height-96,w,34),grappleHint);
        }

        // A fixed assignment for the entire operation. A lost carrier aborts
        // the lift, even if someone else on the ship could replace them.
        bool Muster(ref Boarding choice,Sailor captain,ulong id)
        {
            int required=gangways.Hands;
            int count=Living();
            choice.CaptainPost=-1;
            System.Array.Fill(postOf,-1);
            System.Array.Fill(berthAt,-1);
            if(count==required-1)
            {
                float nearest=1.66f*1.66f;
                if(sailing.Ship.Pilot!=id && cargo.Load(id)==null)
                for(int p=0;p<required;p++)
                {
                    var at=gangways.Paths[p/2].Station(choice.Side,p%2);
                    float d=(captain.Pose.Feet-at).sqrMagnitude;
                    if(d>=nearest || Mathf.Abs(captain.Pose.Feet.y)>.15f) continue;
                    nearest=d;
                    choice.CaptainPost=p;
                }
                if(choice.CaptainPost<0) return Hint("Take a glowing chain rack on the facing side and press G to help lift.");
            }

            // Prefer free hands for the lift. Specialists may finish their work until the planks land.
            for(int p=0;p<required;p++)
            {
                if(p==choice.CaptainPost) continue;
                var station=gangways.Paths[p/2].Station(choice.Side,p%2);
                float best=float.PositiveInfinity;
                for(int i=0;i<postOf.Length;i++)
                {
                    var hand=Watch.Poses[i];
                    if(hand.Recruit==0 || hand.Health.Dead || postOf[i]>=0) continue;
                    var h=Hands.Find(hand.Recruit);
                    float score=Vector3.Distance(hand.Feet,station)+3*Mathf.Abs(hand.Feet.y);
                    if(h.Specialty==Duty.Surgeon || h.Order==Duty.Shipwright) score+=60;
                    if(score>=best) continue;
                    best=score;
                    berthAt[p]=i;
                }
                if(berthAt[p]<0) return false;
                postOf[berthAt[p]]=p;
            }
            hintUntil=0;
            return true;
        }

        // Keep the lift pairs fixed. Subsequent rows share the same lanes.
        // Muster again at touchdown so a hand treated during the haul joins too.
        void SendBoarders()
        {
            if(gangways==null) return;
            int rank=gangways.Hands;
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                ref var p=ref Watch.Poses[i];
                if(p.Recruit==0 || p.Health.Dead || Carrier(i)) continue;
                postOf[i]=rank++;
                p.Aid=default;
                Watch.LeaveStation(i);
            }
        }

        internal bool BoardingParty(int i) => Carrier(i) || fight.Bridged && postOf[i]>=0;

        bool LostCarrier()
        {
            if(gangways==null) return workers==0 || !fight.Paired && workers!=3;
            foreach(int i in berthAt)
                if(i>=0 && (Watch.Poses[i].Recruit==0 || Watch.Poses[i].Health.Dead)) return true;
            return false;
        }

        internal void FleetWork(int i,float dt)
        {
            ref var sailor=ref Watch.Poses[i];
            var goal=WorkAt(postOf[i]);
            if((goal-sailor.Feet).sqrMagnitude>.26f && Watch.Travel(i,goal,dt)) return;
            var prev=sailor.Feet;
            sailor.Feet=Vector3.MoveTowards(prev,goal,CrewWatch.SprintSpeed*dt);
            if(sailor.Feet!=goal)
            {
                sailor.Action=TaskAtSea.Walk;
                sailor.Facing=Bearing(goal-prev);
                return;
            }
            sailor.Facing=fight.WorkFacing(postOf[i]);
            sailor.ActionStart=AuthorityFrame.Time-fight.Clock;
            sailor.Action=WorkAction;
        }

        Vector3 FleetPoint(int i,float t,float lateral)
        {
            int lane=PathFor(i);
            var path=gangways.Paths[lane];
            var offset=Vector3.forward*(LaneOffset(i)+lateral);
            var start=path.Base(fight.Side);
            var near=crossing.Near(lane);
            var far=crossing.Far(lane);
            if(t<.26f) return Vector3.Lerp(start,near,t/.26f)+offset;
            if(t<.73f) return Vector3.Lerp(near,far,(t-.26f)/.47f)+offset;
            return Vector3.Lerp(far+offset,Landing(i),(t-.73f)/.27f);
        }
        void CrossFleet(int i,float dt,bool sprint)
        {
            ref var p=ref Watch.Poses[i];
            var goal=FleetPoint(i,0,0);
            float speed=sprint ? CrewWatch.SprintSpeed : 2.52f;
            if(advance[i]==0 && dt>0 && (goal-p.Feet).sqrMagnitude>.025f)
            {
                if((goal-p.Feet).sqrMagnitude>.36f && Watch.Travel(i,goal,dt)) return;
                p.Feet=Vector3.MoveTowards(p.Feet,goal,dt*speed);
                p.Action=TaskAtSea.Walk;
                return;
            }
            int lane=PathFor(i);
            float length=3.9f+Vector3.Distance(crossing.Near(lane),crossing.Far(lane));
            // Wait for the previous file to clear the ramp, including late arrivals
            // from the hold. A fallen sailor must never block the queue.
            if(dt>0 && fight.Stage==Phase.Storm)
                for(int j=0;j<postOf.Length;j++)
                    if(j!=i && postOf[j]>=0 && PathFor(j)==lane && !Watch.Poses[j].Health.Dead &&
                        advance[j]>0 && advance[j]<1 && advance[j]>=advance[i] &&
                        (advance[j]-advance[i])*length<.85f) return;
            float next=Mathf.Clamp01(advance[i]+dt*speed/length);
            Vector3 step=FleetPoint(i,next,0);
            p.Facing=Bearing(step-p.Feet);
            p.Feet=step;
            p.Action=sprint ? TaskAtSea.Charge : TaskAtSea.Walk;
            advance[i]=next;
        }
    }
}
