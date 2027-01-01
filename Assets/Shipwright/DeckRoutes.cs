using System.Collections.Generic;
using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // A walk graph in deck coordinates. Separate overlapping floors are joined
    // only at the actual companionways. Keep the fitted grid until a refit.
    // Breaking cargo only needs another pass over the store footprints.
    internal sealed partial class DeckRoutes
    {
        readonly List<Vector3> nodes=new();
        readonly int[] via,queue,edges,degree;
        readonly int stride;
        readonly PirateHull hull;
        readonly StorePlan stores;
        readonly List<(Vector3 at,int back,int left)> cells=new();
        readonly List<(Vector3 top,Vector3 foot)> stairs=new();
        readonly List<(int first,int end)> rows=new();
        const float Grid=.36f;
        const int HalfSpan=18, Steps=11;
        internal readonly Vector3[] posts;
        internal readonly Vector3[] standby;
        readonly BoardingRoutes ramps;
        int Node(Vector3 p)
        {
            degree[nodes.Count]=0;
            nodes.Add(p);
            return nodes.Count-1;
        }
        void Link(int a,int b)
        {
            edges[a*stride+degree[a]++]=b;
            edges[b*stride+degree[b]++]=a;
        }
        int Closest(Vector3 p)
        {
            float best=float.PositiveInfinity;
            int nearest=0;
            foreach(var row in rows)
            {
                // All points on a row share height and distance along
                // the keel. Preserve the original order for ties.
                var offset=nodes[row.first]-p;
                if(offset.z*offset.z+offset.y*offset.y*20>=best) continue;
                int left=row.first, right=row.end;
                while(left<right)
                {
                    int mid=(left+right)/2;
                    if(nodes[mid].x<p.x) left=mid+1;
                    else right=mid;
                }
                // Rows run from port to starboard. Only the points either
                // side of the requested x can be closest.
                for(int i=Mathf.Max(row.first,left-1);i<=left && i<row.end;i++)
                {
                    var v=nodes[i]-p;
                    float score=v.sqrMagnitude+v.y*v.y*20;
                    if(score>=best) continue;
                    nearest=i;
                    best=score;
                }
            }
            return nearest;
        }
        void Stairs(Vector3 a,Vector3 b)
        {
            int start=Closest(a),end=Closest(b);
            for(int i=0;i<Steps;i++)
            {
                int step=Node(Vector3.Lerp(a,b,i*(1f/(Steps-1))));
                rows.Add((step,step+1));
                Link(start,step);
                start=step;
            }
            Link(start,end);
        }

        internal DeckRoutes(FleetFit fit)
        {
            hull=fit.Hull;
            var h=hull;
            stores=StorePlan.Pirate(h.tier);
            float q=h.QuarterHeight;
            float head=h.tier==2 ? -4.788f : h.tier<6 ? -1.435f : .029f*h.length;
            float foot=head+(h.tier==2 ? 3.277f : h.tier<6 ? 3.28f : 3.328f);
            void Level(float y,float low,float high)
            {
                var mask=new PirateWalk(h,y,fit);
                // Keep the previous row's cell at each x, with -1 for
                // gaps left by fixed obstacles.
                int[] last=new int[2*HalfSpan+1];
                System.Array.Fill(last,-1);
                for(int z=Mathf.CeilToInt(low/Grid);z<=Mathf.FloorToInt(high/Grid);z++)
                {
                    int left=-1;
                    for(int x=-HalfSpan;x<=HalfSpan;x++)
                    {
                        var p=new Vector3(x*Grid,y,z*Grid);
                        // Leave room to turn a porter and the leading corner
                        // of the case past the Black Kite's pump handles.
                        if(h.tier==2 && y<0 && x==2 && p.z>=-.74f && p.z<=.74f) p.x=.574f;
                        int index=-1;
                        if(mask.ClearFittings(p.x,p.z,y) &&
                            !(y==0 && Mathf.Abs(p.x)<.78f && p.z>head && p.z<foot) &&
                            // Beneath the sloping treads there is no standing
                            // room for a porter or for a box at chest height.
                            !(y<0 && Mathf.Abs(p.x)<1.036f && p.z>head+.812f && p.z<foot+.49f))
                        {
                            index=cells.Count;
                            cells.Add((p,last[x+HalfSpan],left));
                        }
                        last[x+HalfSpan]=left=index;
                    }
                }
            }
            Level(0,h.tier<5 ? h.quarter : -.5f*h.length,.5f*h.length);
            Level(-2.49f,-.36f*h.length,.36f*h.length);
            Level(q,-.5f*h.length,h.quarter);
            if(h.tier>=8) Level(q,h.forecastle,.5f*h.length);
            if(h.tier==9) Level(2*q,-.5f*h.length,-.338f*h.length);
            stairs.Add((new(0,0,head),new(0,-2.49f,foot)));
            if(h.tier<5) stairs.Add((new(0,q,h.quarter),new(0,0,h.quarter+1.075f)));
            else stairs.Add((new(-1.336f,q,h.quarter),new(-1.336f,0,h.quarter+2.967f)));
            if(h.tier>=8) stairs.Add((new(1.34f,0,h.forecastle-2.967f),new(1.34f,q,h.forecastle)));
            if(h.tier==9) stairs.Add((new(-1.371f,2*q,-.338f*h.length),new(-1.371f,q,-.338f*h.length+3.177f)));
            via=new int[cells.Count+stairs.Count*Steps];
            queue=new int[via.Length];
            // Four grid neighbours and at most both ends of each stair.
            // Fixed storage avoids allocating a list per node on a big ship.
            stride=4+2*stairs.Count;
            degree=new int[via.Length];
            edges=new int[via.Length*stride];
            posts=new Vector3[h.guns];
            standby=new Vector3[h.hires];
            ramps=new BoardingRoutes(h);
            Refresh(fit.BrokenStores);
        }

        internal void Refresh(uint broken)
        {
            nodes.Clear();
            rows.Clear();
            int first=0;
            for(int i=0;i<cells.Count;i++)
            {
                var (p,back,left)=cells[i];
                // Reuse the path search scratch space for the cell-to-node
                // mapping. Both neighbours have already been visited.
                if(stores.Blocks(p,p,broken)) { via[i]=-1; continue; }
                int point=via[i]=Node(p);
                if(point>first && (p.y!=nodes[first].y || p.z!=nodes[first].z))
                {
                    rows.Add((first,point));
                    first=point;
                }
                if(back>=0 && via[back]>=0 && !stores.Blocks(p,nodes[via[back]],broken)) Link(point,via[back]);
                if(left>=0 && via[left]>=0 && !stores.Blocks(p,nodes[via[left]],broken)) Link(point,via[left]);
            }
            if(nodes.Count>first) rows.Add((first,nodes.Count));
            foreach(var stair in stairs) Stairs(stair.top,stair.foot);
            var h=hull;
            for(int i=0;i<posts.Length;i++)
            {
                var gun=h.cannons[i];
                posts[i]=nodes[Closest(gun-Vector3.right*Mathf.Sign(gun.x)*1.06f)];
            }
            PlaceWatch();
            ReadPassages();
        }
        partial void ReadPassages();

        // Reserve walkable idle stations separately from the gun crews.
        // Keep the priming side of each gun, the stair lips and both
        // carrier lanes clear before the order to muster.
        void PlaceWatch()
        {
            for(int i=0;i<standby.Length;i++)
            {
                var gun=posts[i*posts.Length/standby.Length];
                var to=gun-Vector3.right*(Mathf.Sign(gun.x)*.79f);
                float best=float.PositiveInfinity;
                foreach(var p in nodes)
                {
                    if(Mathf.Abs(p.y-gun.y)>.012f) continue;
                    float score=(p-to).sqrMagnitude;
                    if(score>=best) continue;
                    bool taken=false;
                    for(int j=0;j<i;j++)
                        if((p-standby[j]).sqrMagnitude<.72f*.72f-.0001f) { taken=true; break; }
                    if(taken) continue;
                    foreach(var gunner in posts)
                        if((p-gunner).sqrMagnitude<.68f*.68f) { score+=140; break; }
                    foreach(var stair in stairs)
                        if((p-stair.foot).sqrMagnitude<.82f || (p-stair.top).sqrMagnitude<.82f)
                        { score+=21; break; }
                    if(p.y==0)
                        foreach(var path in ramps.Paths)
                            if(Mathf.Abs(p.x)>path.rail-3.39f && Mathf.Abs(p.z-path.z)<Boarding.Handle+1.01f)
                            { score+=28; break; }
                    if((p-hull.helm).sqrMagnitude<.86f || (p-hull.spawn).sqrMagnitude<.86f) score+=24;
                    if(score>=best) continue;
                    best=score;
                    standby[i]=p;
                }
                if(float.IsPositiveInfinity(best)) standby[i]=gun;
            }
        }

        // A blocked home station can exhaust the ordinary route just
        // inside a boarding ramp. Find the first reachable space off
        // the apron. Use the actual graph and the current crew positions,
        // just as on the approach, and keep both sides of the ramp free.
        internal bool LeaveRamp(List<Vector3> path,Vector3 from,DeckSession deck,ulong id)
        {
            int side=deck.ActionAboard.Side;
            bool AtFoot(Vector3 p)
            {
                // The main stair doubles as the only return from the rack.
                // Clear the first step as well as the end of the gangway.
                var at=p-stairs[0].top;
                if(Mathf.Abs(at.x)<.979f && Mathf.Abs(at.z)<.93f) return true;
                foreach(var ramp in ramps.Paths)
                {
                    var d=p-ramp.Base(side);
                    // Keep space for two sailors to pass and turn onto the grid.
                    if(d.x*side>-(2*CharacterBody.Spacing+Grid) && Mathf.Abs(d.z)<1.18f) return true;
                }
                return false;
            }
            if(Mathf.Abs(from.y)>.06f || !AtFoot(from)) return false;
            int a=Closest(from),head=0,end=0;
            System.Array.Fill(via,-1);
            queue[end++]=a;
            via[a]=a;
            while(head<end)
            {
                int n=queue[head++];
                if(n!=a && !AtFoot(nodes[n]))
                {
                    path.Clear();
                    for(int j=n;j!=a;j=via[j]) path.Add(nodes[j]);
                    return true;
                }
                for(int k=0;k<degree[n];k++)
                {
                    int j=edges[n*stride+k];
                    var point=nodes[j];
                    if(via[j]>=0 || Mathf.Abs(point.y)>.01f ||
                        deck.Blocked(id,n==a ? from : nodes[n],point)) continue;
                    via[j]=n;
                    queue[end++]=j;
                }
            }
            return false;
        }

        internal const float RackApproach=1.1f;
        internal void Route(List<Vector3> path,Vector3 from,Vector3 to,DeckSession deck=null,ulong id=0)
        {
            bool avoidCrew=deck;
            int a=Closest(from),b=Closest(to);
            System.Array.Fill(via,-1);
            int start=0,end=0,approach=-1,closest=-1;
            float best=(from-to).sqrMagnitude;
            queue[end++]=a;
            via[a]=a;
            while(start<end && via[b]<0)
            {
                int next=queue[start++];
                // If the nearest cell is inaccessible, let StepPast finish
                // from a reachable spot beside the rack. The last step may
                // itself need to curve around the carrier at the other hook.
                if(avoidCrew && approach<0 && next!=a && (nodes[next]-to).sqrMagnitude<=RackApproach*RackApproach)
                    approach=next;
                if(avoidCrew && next!=a && (nodes[next]-to).sqrMagnitude<best-.04f)
                {
                    best=(nodes[next]-to).sqrMagnitude;
                    closest=next;
                }
                int offset=next*stride;
                for(int i=0;i<degree[next];i++)
                {
                    int j=edges[offset+i];
                    if(via[j]>=0) continue;
                    if(avoidCrew && deck.Blocked(id,next==a ? from : nodes[next],j==b ? to : nodes[j])) continue;
                    via[j]=next;
                    queue[end++]=j;
                }
            }
            if(via[b]<0)
            {
                // Do not keep retrying an occupied waypoint. When a sailor
                // is boxed in beside the rack use the same local collision
                // detour as the last metre of the approach.
                if(!deck || Mathf.Abs(from.y-to.y)<.1f && (from-to).sqrMagnitude<4.84f) path.Clear();
                // A blocked station several lanes away must not keep a
                // sailor trying to pass through the same stationary neighbour.
                // Move to the nearest open cell, then reassess the last leg.
                if(approach<0 && deck && best>RackApproach*RackApproach) approach=closest;
                if(approach<0) return;
                b=approach;
            }
            path.Clear();
            for(int j=b;j!=a;j=via[j]) path.Add(deck && b!=approach && j==b ? to : nodes[j]);
            if(!deck) path.Add(nodes[a]);
        }
    }

    internal sealed partial class CrewWatch
    {
        DeckRoutes routes;
        uint brokenStores;
        float planAt;
        float[] aimCost;
        const float SurveySeconds=.48f;
        int[] claimed;
        internal void Stations(FleetFit fit)
        {
            brokenStores=fit.BrokenStores;
            routes=new DeckRoutes(fit);
            aimCost=new float[fit.Hull.guns];
            claimed=new int[fit.Hull.guns];
            PlanRoutes();
        }

        void PlanRoutes()
        {
            planAt=0;
            foreach(var worker in team) worker.routed=false;
        }

        Vector3 FleetHome(int i)
        {
            return routes.standby[i%routes.standby.Length];
        }

        // Spare hands check their stretch of rail and turn back at the
        // next gun. Orders to repair or tend a casualty take priority.
        void WatchRail(int i,float now,float dt)
        {
            var home=FleetHome(i);
            var goal=home;
            int leg=Mathf.FloorToInt((now+i*1.31f)/2.8f);
            if((leg&1)!=0)
            {
                float best=4.5f;
                foreach(var post in routes.posts)
                {
                    float gap=Mathf.Abs(post.z-home.z);
                    if(post.x*home.x<=0 || Mathf.Abs(post.y-home.y)>.15f || gap<1 || gap>=best) continue;
                    best=gap;
                    goal=post;
                }
            }
            ref var hand=ref Poses[i];
            var start=hand.Feet;
            bool walking=Travel(i,goal,dt*WalkSpeed/SprintSpeed,muster:true);
            if(deck.Blocked(Id(i),start,hand.Feet))
            {
                hand.Feet=start;
                team[i].routed=false;
            }
            else if(walking) return;
            hand.Facing=90*deck.ActionAboard.Side;
            hand.Action=TaskAtSea.Block;
        }

        internal void ReturnToWatch(int i,float dt)
        {
            var w=team[i];
            bool walking=Travel(i,FleetHome(i),dt);
            // Keep the detour as the route to this same station. Re-asking
            // for the occupied point every frame would turn the sailor back.
            if((!walking || w.blocked>=.18f) && routes.LeaveRamp(w.waypoints,Poses[i].Feet,deck,w.Id))
                w.blocked=0;
        }

        internal bool Travel(int i,Vector3 destination,float dt,bool muster=true)
        {
            var w=team[i];
            ref var p=ref Poses[i];
            if(!w.routed || (destination-w.destination).sqrMagnitude>.09f)
            {
                w.routed=true;
                w.blocked=0;
                w.destination=destination;
                routes.Route(w.waypoints,p.Feet,destination);
            }
            var path=w.waypoints;
            float travel=dt*SprintSpeed*(deck.Outfit.Has(Part.Galley) ? 1.25f : 1);
            while(path.Count>0 && travel>0)
            {
                var target=path[path.Count-1];
                var v=target-p.Feet;
                float d=v.magnitude;
                if(d>.001f) p.Facing=Mathf.Atan2(v.x,v.z)*Mathf.Rad2Deg;
                var next=Vector3.MoveTowards(p.Feet,target,travel);
                if(muster && deck.Blocked(w.Id,p.Feet,next))
                {
                    // At a stair foot, the nearest grid point can be a
                    // fraction of a step behind us. If a follower is already
                    // there, continue into the next clear cell. Never skip a
                    // riser, an occupied cell or a fitting.
                    if(path.Count>1 && d<.366f && Mathf.Abs(v.y)<.01f &&
                        deck.ClearLandingStep(w.Id,p.Feet,path[path.Count-2]))
                    {
                        path.RemoveAt(path.Count-1);
                        continue;
                    }
                    // Give way to a passing carrier. If the lane stays busy,
                    // try another route through the same deck and stair graph.
                    w.blocked+=dt;
                    if(w.blocked>=.24f)
                    {
                        routes.Route(path,p.Feet,destination,deck,w.Id);
                        w.blocked=0;
                    }
                    p.Action=TaskAtSea.Ready;
                    return true;
                }
                w.blocked=0;
                p.Feet=next;
                travel-=d;
                if(travel>=0) path.RemoveAt(path.Count-1);
            }
            if(path.Count==0)
            {
                // A temporary detour can end on the deck above the work.
                // Once the stair clears, pick up the interrupted route.
                if(Mathf.Abs(p.Feet.y-destination.y)>.34f)
                {
                    w.routed=false;
                    p.Action=TaskAtSea.Ready;
                    return true;
                }
                return false;
            }
            p.Action=TaskAtSea.Walk;
            return true;
        }

        // Use the same crew-aware paths on the approach to a gun as on
        // the way to the hooks. A detour can end beside the post, and a
        // gunner must actually arrive before taking control of the piece.
        bool ApproachStation(int i,Vector3 post,float dt)
        {
            ref var p=ref Poses[i];
            if(Arrived(p.Feet,post)) return false;
            if(Travel(i,post,dt,muster:true)) return true;
            if(Arrived(p.Feet,post)) return false;
            if(Mathf.Abs(p.Feet.y-post.y)<.10f && (p.Feet-post).sqrMagnitude<4.84f)
            {
                var next=deck.StepPast(Id(i),p.Feet,post,dt*SprintSpeed);
                if((next-p.Feet).sqrMagnitude>.000001f)
                {
                    p.Facing=Mathf.Atan2(next.x-p.Feet.x,next.z-p.Feet.z)*Mathf.Rad2Deg;
                    p.Feet=next;
                    p.Action=TaskAtSea.Walk;
                }
            }
            else team[i].routed=false;
            return true;
        }

        void AssignGuns(GunBattery battery,PatrolRange range,Ocean.Frame frame,PatrolRange.Preview trial)
        {
            var active=false;
            foreach(var w in team) active|=w.order==Duty.Gunner && Poses[w.home-1].Recruit!=0;
            if(!active) return;
            // Only survey guns a hand could take. Keep the result (including
            // a miss) for every other gunner in this watch.
            System.Array.Fill(aimCost,-1f);
            float Survey(int g)
            {
                if(aimCost[g]<0)
                    aimCost[g]=battery.Installed(g) && CrewAim.Find(battery,range,frame,g,.9f,out var aim,trial:trial)
                        ? aim.Cost+(aim.Canvas ? CanvasPenalty : 0) : float.PositiveInfinity;
                return aimCost[g];
            }

            System.Array.Fill(claimed,-1);
            for(int i=0;i<team.Length;i++)
            {
                var w=team[i];
                if(w.gun<0) continue;
                ref var state=ref battery.Guns[w.gun];
                if(!battery.Installed(w.gun) || state.Owner!=0 && state.Owner!=w.Id)
                    Release(w,battery,deck.Hull);
                else claimed[w.gun]=i;
            }
            for(int i=0;i<team.Length;i++)
            {
                var w=team[i];
                var p=Poses[i];
                if(p.Recruit==0 || p.Health.Disabled || p.Aid.Target!=0 || w.order!=Duty.Gunner) continue;
                int old=w.gun;
                bool loading=old>=0 && !battery.Guns[old].Ready;
                if(old>=0 && (w.tracking || Survey(old)<float.PositiveInfinity))
                {
                    w.gap=0;
                    continue;
                }
                int pick=-1;
                float best=float.PositiveInfinity;
                for(int g=0;g<aimCost.Length;g++)
                {
                    if(claimed[g]>=0 || battery.Guns[g].Owner!=0) continue;
                    if(loading && battery.Facing(g)==battery.Facing(old)) continue;
                    var delta=routes.posts[g]-p.Feet;
                    float walk=(delta.magnitude+4*Mathf.Abs(delta.y))/SprintSpeed;
                    float ready=Mathf.Max(walk+SettleSeconds,battery.Guns[g].Remaining);
                    if(loading && ready+SwitchAdvantage>=battery.Guns[old].Remaining) continue;
                    if(ready>=best) continue;
                    float cost=ready+Survey(g);
                    if(cost>=best) continue;
                    best=cost;
                    pick=g;
                }
                if(old>=0)
                {
                    // A rolling ship can briefly conceal a target. Hold the
                    // reservation until consecutive surveys agree on the side.
                    int side=pick<0 ? 0 : battery.Facing(pick);
                    if(w.alternative!=side) w.gap=0;
                    w.alternative=side;
                    w.gap+=SurveySeconds;
                    if(w.gap<SwitchSeconds) continue;
                    if(loading)
                    {
                        if(pick<0 || !GunLoading.CanCross(battery.Guns[old].Remaining,battery.ReloadTime) ||
                            !CrewAim.Find(battery,range,frame,pick,0,out _,trial:trial)) continue;
                        battery.CrossDeck(old);
                    }
                    claimed[old]=-1;
                    Release(w,battery,deck.Hull);
                }
                if(pick>=0) claimed[pick]=i;
                w.gun=pick;
            }
        }

        void FleetStep(Crew crew,HullDamage hull,Inventory stores,GunBattery battery,PatrolRange range,Ocean.Frame frame,float dt)
        {
            if(brokenStores!=deck.Outfit.BrokenStores)
            {
                brokenStores=deck.Outfit.BrokenStores;
                routes.Refresh(brokenStores);
                PlanRoutes();
            }
            // The survey and all gunners see the same fleet this tick.
            // Only a later physics step can change the target or its crew.
            var trial=deck.BoardingActive ? null : range.PreviewShot();
            if(!deck.BoardingActive && frame.Time>=planAt)
            {
                planAt=frame.Time+SurveySeconds;
                AssignGuns(battery,range,frame,trial);
            }
            for(int i=0;i<team.Length;i++)
            {
                ref var p=ref Poses[i];
                if(p.Recruit==0) continue;
                var hand=crew.Find(p.Recruit);
                var w=team[i];
                p.Reaction.Step(dt);
                p.Action=TaskAtSea.Ready;
                if(p.Health.Disabled)
                {
                    var delta=p.Health.Step(dt);
                    if(deck.BoardingActive) deck.ShoveHire(i,delta);
                    p.Action=TaskAtSea.Stunned;
                    p.Aid=default;
                    continue;
                }
                if(Gathering(w,dt)) continue;
                if(deck.BoardingActive)
                {
                    // Even a required carrier finishes pumping before taking the chain.
                    if(deck.OnRepairs(i))
                    {
                        if(deck.HomeForRepair(i,dt)) FleetRepair(i,hand,hull,stores,dt);
                        continue;
                    }
                    if(deck.ActionAboard.Stage==Boarding.Phase.Victory && deck.MakeRoomForAid(i,dt)) continue;
                    if(deck.BoardingParty(i))
                    {
                        if(hand.Specialty==Duty.Surgeon && deck.RescueCaptain(i,dt)) continue;
                        if(w.section>=0 || hull.Stroke(w.Id)>0) Release(w,battery,hull);
                        if(!deck.FetchDeckLoad(i,dt)) deck.BoardingDuty(i,dt);
                        continue;
                    }
                    if(hull.Leaks>0 && w.order==Duty.Shipwright)
                    {
                        FleetRepair(i,hand,hull,stores,dt);
                        continue;
                    }
                    if(hand.Specialty==Duty.Surgeon && deck.TendCrew(i,dt)) continue;
                    hull.Release(w.Id);
                    w.section=-1;
                    if(deck.ActionAboard.Stage==Boarding.Phase.Storm) WatchRail(i,frame.Time,dt);
                    else if(deck.ActionAboard.Stage==Boarding.Phase.Victory) ReturnToWatch(i,dt);
                    else Travel(i,FleetHome(i),dt,muster:true);
                    continue;
                }
                if(deck.FinishDelivery(i,dt) || deck.FetchDeckLoad(i,dt)) continue;
                if(hand.Specialty==Duty.Surgeon && deck.TendCrew(i,dt)) continue;
                if(w.order==Duty.Gunner && w.gun>=0)
                {
                    int gun=w.gun;
                    if(ApproachStation(i,routes.posts[gun],dt)) continue;
                    w.check-=dt;
                    WorkGun(hand,w,ref p,battery,range,frame,gun,dt,trial);
                    continue;
                }
                if(w.order==Duty.Shipwright && (hull.Leaks>0 || hull.Water>0))
                {
                    FleetRepair(i,hand,hull,stores,dt);
                    continue;
                }
                hull.Release(w.Id);
                w.section=-1;
                if(!ApproachStation(i,FleetHome(i),dt))
                    p.Facing=p.Feet.x<0 ? 90 : -90;
            }
        }

        void FleetRepair(int i,Hand hand,HullDamage hull,Inventory stores,float dt)
        {
            var w=team[i];
            ref var p=ref Poses[i];
            if(ClearBrace(w,ref p,dt)) return;
            if(w.section>=0 && !hull.Sections[w.section].CanPatch) w.section=-1;
            if(w.section<0 && stores.SupplyCount(Item.Planks)>0)
                for(int s=0;s<HullDamage.Count;s++)
                {
                    if(!hull.Sections[s].CanPatch || hull.Sections[s].Worker!=0) continue;
                    bool busy=false;
                    foreach(var other in team) if(other.section==s) busy=true;
                    if(!busy) { w.section=s; break; }
                }
            if(stores.SupplyCount(Item.Planks)==0) w.section=-1;
            bool patch=w.section>=0;
            var h=deck.Vessel;
            float z=patch ? (w.section%3-1)*h.length*.24f : ((i%5)-2)*1.18f;
            float x=patch ? HullDamage.Side(w.section)*(h.HalfWidth(z)-1.5f) : (i%2==0 ? -.85f : .85f);
            if(!patch && h.tier<=3)
            {
                // The lower flight ends between the two fitted rooms.
                // Draw from open bilge forward of it, clear of the rack.
                z=(h.tier==2 ? .42f : 3.02f)+(i/2%3)*.86f;
                x=(i%2==0 ? -1 : 1)*1.08f;
            }
            if(Travel(i,new Vector3(x,-2.49f,z),dt)) return;
            if(Mathf.Abs(p.Feet.y+2.49f)>.1f) return;
            p.Action=patch ? TaskAtSea.Repair : TaskAtSea.Bail;
            p.Facing=x<0 ? -90 : 90;
            hull.Work(stores,w.Id,patch ? x : p.Feet.x,p.Feet.y,patch ? z : p.Feet.z,
                patch ? HullDamage.Repair : HullDamage.Bail,dt*(float)hand.Rate(Duty.Shipwright));
            if(patch && !hull.Sections[w.section].CanPatch) w.unbrace=.196f;
            p.Bucket=(ushort)Mathf.RoundToInt(hull.Stroke(w.Id)*65535);
            if(patch || hull.Water>0) Earn(hand,Duty.Shipwright,dt);
        }
    }
}
