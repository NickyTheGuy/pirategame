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
        int FileFor(int i) => (fight.Recalling || fight.Stage==Phase.Victory) && trips[i].Exit>0
            ? trips[i].Exit-1 : postOf[i];
        int PathFor(int i) => gangways==null ? 0 : FileFor(i)%gangways.Hands/2;

        // A survivor can be several decks away from their original hook.
        // Pick an open file on this side of the fight. Commit through the
        // whole crossing, including the step off the foot of the ramp.
        void ChooseExit(int i,float dt)
        {
            if(advance[i]<1) return;
            ref var trip=ref trips[i];
            var feet=Watch.Poses[i].Feet;
            if(trip.Exit!=0)
            {
                float gap=Vector3.Distance(feet,Landing(i));
                if(gap<trip.Remaining-.092f) { trip.Remaining=gap; trip.Wait=0; }
                trip.Wait+=dt;
                if(trip.Wait<.73f+.065f*(i%4)) return;
            }
            var local=crossing.There(feet);
            float best=float.PositiveInfinity;
            int file=0;
            for(int k=0;k<gangways.Hands;k++)
            {
                var arrival=gangways.Entry(fight,k/2)+
                    Vector3.forward*(fight.Ahead*Boarding.CarrierEdge(k)*Boarding.PassingLane);
                var to=crossing.Here(arrival);
                float cost=Vector3.Distance(local,arrival);
                if(k+1==trip.Exit) cost+=2.4f;
                if(Blocked(CrewWatch.Id(i),to,to)) cost+=3.6f;
                // A free step onto the actual descending timber matters more
                // than an open point at the edge of the weather deck.
                var first=Vector3.MoveTowards(to,crossing.Far(k/2)+
                    Vector3.forward*(Boarding.CarrierEdge(k)*Boarding.PassingLane),.53f);
                if(Blocked(CrewWatch.Id(i),to,first)) cost+=3.15f;
                for(int j=0;j<trips.Length;j++)
                    if(i!=j && trips[j].Exit==k+1 && advance[j]>.88f &&
                        !Watch.Poses[j].Health.Disabled) cost+=1.85f;
                if(cost>=best) continue;
                best=cost;
                file=k;
            }
            trip.Exit=file+1;
            trip.Wait=0;
            trip.Remaining=Vector3.Distance(feet,Landing(i));
            hirePaths[i]=default;
        }
        int PostFor(int i) => gangways==null ? fight.HirePost(i) : postOf[i];
        internal Vector3? HireRack(int i) => FleetRack(PostFor(i));
        Vector3? FleetRack(int post) => gangways==null || post<0 ? null :
            gangways.Paths[post/2].Chain(fight.Side,post%2);
        Vector3 Station(int post) => gangways==null ? fight.Station(post) :
            gangways.Paths[post/2].Station(fight.Side,post%2);
        Vector3 WorkAt(int post)
        {
            if(gangways==null) return fight.WorkPosition(post);
            if(fight.Stage!=Phase.Lay) return Station(post);
            var path=gangways.Paths[post/2];
            var lift=new Boarding.Lift(fight.Clock);
            var at=path.Carrier(fight.Side,post%2,lift);
            var exit=path.Base(fight.Side)+Vector3.forward*(Boarding.CarrierEdge(post)*Boarding.PassingLane);
            return Vector3.Lerp(at,exit,lift.LetGo);
        }
        Vector3 CaptainAt => gangways==null ? fight.CaptainPosition : WorkAt(fight.CaptainPost);

        // Leave the gun gap before turning out to the handles.
        Vector3 ApproachPlank(Vector3 feet,Vector3 goal)
        {
            if(fight.Stage==Phase.Lay && fight.Clock==0 && (feet.x-goal.x)*fight.Side>.35f)
                goal.z=feet.z;
            return goal;
        }
        bool Hint(string message)
        {
            grappleHint=message;
            hintUntil=Time.unscaledTime+3.5f;
            return false;
        }

        void OnGUI()
        {
            if(!view || !Playing || InMenu || Shipyard.IsOpen || UsingSpyglass || Hull.Lost) return;
            if(showMorale)
                DrawMorale();
            if(Time.unscaledTime>=hintUntil) return;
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
            MakeRackRoom(choice,captain,id);
            hintUntil=0;
            return true;
        }

        // In narrow gun gaps a captain standing on the plank centreline
        // leaves less than one shoulder width on BOTH approaches. Giving
        // the order there includes a short step back from the working line.
        // Never change the view, pull the helm, or compete with input.
        float rackRoom,roomTime;
        void MakeRackRoom(Boarding order,Sailor caller,ulong id)
        {
            rackRoom=roomTime=0;
            if(order.CaptainPost>=0 || sailing.Ship.Pilot==id || caller.Input.Buttons!=0 ||
                caller.Input.Move.sqrMagnitude>.0001f) return;
            var at=caller.Pose.Feet;
            if(Mathf.Abs(at.y)>.01f) return;
            foreach(var path in gangways.Paths)
            {
                var centre=path.Base(order.Side);
                float gap=Mathf.Abs(path.Station(order.Side,0).z-centre.z);
                // The station leaves .70 m to the gun centre. The last
                // .66 m belongs to the truck, its taper and a boot.
                if(gap+.04f+Mathf.Abs(at.z-centre.z)>=CharacterBody.Spacing ||
                    Mathf.Abs(at.x-centre.x)>.49f) continue;
                rackRoom=Mathf.Clamp(order.Side*(at.x-centre.x)+.87f,0,1.05f);
                return;
            }
        }

        Vector3 RackStep(ulong id,Sailor hand,Vector3 direction,float dt)
        {
            if(rackRoom<=0 || fight.Captain!=id) return direction;
            if(fight.Stage!=Phase.Muster || direction.sqrMagnitude>.0001f ||
                hand.Input.Buttons!=0 || hand.Health.Disabled || roomTime>=.86f ||
                Mathf.Abs(hand.Pose.Feet.y)>.01f)
            {
                rackRoom=0;
                return direction;
            }
            var from=hand.Pose.Feet;
            var inward=Vector3.left*fight.Side;
            float t=Mathf.Clamp01((roomTime+dt)/.86f);
            float next=Mathf.SmoothStep(0,rackRoom,t);
            float last=Mathf.SmoothStep(0,rackRoom,roomTime/.86f);
            float travel=next-last;
            roomTime+=dt;
            if(dt<=0 || !ClearLandingStep(id,from,from+inward*travel))
            {
                rackRoom=0;
                return direction;
            }
            return inward*(travel/(dt*DeckLayout.Speed));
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
            var goal=ApproachPlank(sailor.Feet,WorkAt(postOf[i]));
            if(fight.Stage==Phase.Muster && (goal-sailor.Feet).sqrMagnitude>DeckRoutes.RackApproach*DeckRoutes.RackApproach &&
                Watch.Travel(i,goal,dt,muster:true)) return;
            var prev=sailor.Feet;
            float stride=CrewWatch.SprintSpeed*dt;
            if(fight.Stage==Phase.Muster)
            {
                var id=CrewWatch.Id(i);
                var step=StepPast(id,prev,goal,stride);
                // The captain can be standing directly between the two
                // hands. Round the last shoulder one stride at a time.
                // A long detour from here can lead back into the same gap.
                if((goal-prev).sqrMagnitude<1.08f && Mathf.Abs(prev.y)<.018f &&
                    Vector3.Dot(step-prev,goal-prev)<=.84f*(step-prev).magnitude*(goal-prev).magnitude)
                {
                    var dir=(goal-prev).normalized;
                    for(int n=0;n<=14;n++)
                    {
                        var along=Quaternion.AngleAxis((n%2==0 ? -1 : 1)*((n+1)/2)*7.5f,Vector3.up)*dir;
                        var next=prev+along*Mathf.Min(stride,(goal-prev).magnitude);
                        if(!ClearLandingStep(id,prev,next))
                        {
                            // When the existing approach ends in gun padding,
                            // round the captain toward the clear rack, without
                            // walking deeper into that padding or past the post.
                            if(deckWalk==null || Mathf.Abs(next.x)>Mathf.Abs(goal.x) ||
                                Mathf.Abs(next.z-goal.z)>=Mathf.Abs(prev.z-goal.z) ||
                                Blocked(id,prev,next) || !deckWalk.ClearOnLevel(
                                    next.x,next.z,prev.y,prev,leaveGun:true)) continue;
                        }
                        step=next;
                        break;
                    }
                }
                sailor.Feet=step;
            }
            else sailor.Feet=Vector3.MoveTowards(prev,goal,stride);
            if(sailor.Feet!=goal)
            {
                sailor.Action=TaskAtSea.Walk;
                sailor.Facing=Bearing(goal-prev);
                return;
            }
            sailor.Facing=fight.Stage==Phase.Lay ? Mathf.LerpAngle(fight.WorkFacing(postOf[i]),
                fight.Side*90,new Boarding.Lift(fight.Clock).LetGo) : fight.WorkFacing(postOf[i]);
            sailor.ActionStart=AuthorityFrame.Time-fight.Clock;
            sailor.Action=WorkAction;
        }

        // The tallest patrols need a much longer span. Spend the same metres
        // per stride on the steps and the stretch over open water, in either direction.
        Vector3 FleetPoint(int i,float t,float lateral,float travel,out float progress)
        {
            int lane=PathFor(i);
            var path=gangways.Paths[lane];
            var offset=Vector3.forward*(LaneOffset(i)+lateral);
            var start=path.Base(fight.Side)+offset;
            var near=crossing.Near(lane)+offset;
            var far=crossing.Far(lane)+offset;
            var end=Landing(i);
            float up=Vector3.Distance(start,near),span=Vector3.Distance(near,far),down=Vector3.Distance(far,end);
            float length=up+span+down;
            progress=Mathf.Clamp01(t+travel/length);
            float distance=progress*length;
            if(distance<up) return Vector3.Lerp(start,near,distance/up);
            if(distance<up+span) return Vector3.Lerp(near,far,(distance-up)/span);
            return Vector3.Lerp(far,end,(distance-up-span)/down);
        }
        void CrossFleet(int i,float dt,bool sprint)
        {
            ref var p=ref Watch.Poses[i];
            var goal=gangways.Paths[PathFor(i)].Base(fight.Side)+Vector3.forward*LaneOffset(i);
            float speed=sprint ? CrewWatch.SprintSpeed : 2.52f;
            if(advance[i]==0 && dt>0 && (goal-p.Feet).sqrMagnitude>.0025f)
            {
                if((goal-p.Feet).sqrMagnitude>DeckRoutes.RackApproach*DeckRoutes.RackApproach &&
                    Watch.Travel(i,goal,dt,muster:true)) return;
                var nextPoint=StepPast(CrewWatch.Id(i),p.Feet,goal,dt*speed);
                if((nextPoint-p.Feet).sqrMagnitude>.000001f)
                {
                    p.Facing=Bearing(nextPoint-p.Feet);
                    p.Feet=nextPoint;
                    p.Action=TaskAtSea.Walk;
                }
                else p.Action=TaskAtSea.Guard;
                return;
            }
            int lane=PathFor(i);
            float length=3.9f+Vector3.Distance(crossing.Near(lane),crossing.Far(lane));
            // Wait for the previous file to clear the ramp, including late arrivals
            // from the hold. A fallen sailor must never block the queue.
            if(dt>0 && fight.Stage==Phase.Storm)
                for(int j=0;j<postOf.Length;j++)
                    if(j!=i && postOf[j]>=0 && PathFor(j)==lane && !Watch.Poses[j].Health.Dead &&
                        // A companion in the other file may have reached
                        // a defender. Use the actual swept separation below
                        // instead of freezing both files outside the rail.
                        LaneOffset(j)*LaneOffset(i)>0 &&
                        advance[j]>0 && advance[j]<1 && advance[j]>=advance[i] &&
                        (advance[j]-advance[i])*length<.85f) return;
            Vector3 step=FleetPoint(i,advance[i],0,dt*speed,out float next);
            if(Blocked(CrewWatch.Id(i),p.Feet,step))
            {
                // Stay behind the lead shoulder when the apron is full.
                // Keep the weapon up while the file in front breaks left or right.
                p.Facing=Bearing(step-p.Feet);
                p.Action=fight.Stage==Phase.Storm ? TaskAtSea.Guard : TaskAtSea.Ready;
                return;
            }
            p.Facing=Bearing(step-p.Feet);
            p.Feet=step;
            p.Action=sprint && dt>0 ? TaskAtSea.Charge : TaskAtSea.Walk;
            advance[i]=next;
        }
    }
}
