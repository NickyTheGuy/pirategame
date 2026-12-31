using System;
using System.Collections.Generic;
using System.IO;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;
using Phase=PirateGame.Boarding.Phase;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
#if !PG_TEST_PRE_VOYAGE
        // Read only. The assignments come from the last authority tick.
        // Probe a copy of each path against the present snapshot, then log
        // what the next authority tick actually did. An interrupted action,
        // a different target, or a moving peer can change the actual stride.
        sealed partial class FilmSpace
        {
            StreamWriter routes;
            int routePeriod;
            float routeTime;
            readonly List<(bool guard,int id,string prefix)> pending=new(90);

            internal void StartRoutes()
            {
                if(!HasFlag("-voyageRoutes")) return;
                var args=Environment.GetCommandLineArgs();
                StartSteel(args);
                int key=Array.IndexOf(args,"-voyageRouteEvery");
                routePeriod=key>=0 && key+1<args.Length && int.TryParse(args[key+1],out var period)
                    ? Mathf.Clamp(period,1,600) : 30;
                routes=new StreamWriter("PG-Test-routes.csv");
                routes.WriteLine("frame,stamp,storm,actor,role,health,action,active,holdEntry,leaderAlive,mode,advance,post,lane,"+
                    "assigned,locked,choice,sight,front,nearest,nearestGap,nearestSameFloor,entryGap,assignedGap,"+
                    "homeX,homeY,homeZ,prizeX,prizeY,prizeZ,entryX,entryY,entryZ,leaderX,leaderY,leaderZ,"+
                    "targetX,targetY,targetZ,goalX,goalY,goalZ,wayX,wayY,wayZ,attemptX,attemptY,attemptZ,"+
                    "tests,first,blocked,nearby,nextFrame,nextStamp,actualX,actualY,actualZ,afterX,afterY,afterZ");
            }

            void ObserveRoutes(int frame)
            {
                if(routes==null) return;
                if(frame>=0)
                {
                    ObserveSteel(frame);
                    ObserveRack(frame);
                }
                float now=deck.AuthorityFrame.Time;
                if(pending.Count!=0 && now==routeTime && frame>=0) return;
                bool valid=frame>=0 && deck.fight.Bridged;
                var line=valid ? deck.Range.Watch[deck.fight.Ship] : null;
                foreach(var item in pending)
                {
                    routes.Write(item.prefix);
                    if(!valid || item.guard && item.id>=line.Length)
                    {
                        routes.WriteLine(",,,,,,,,");
                        continue;
                    }
                    Vector3 pos=item.guard ? deck.crossing.Here(line[item.id].Feet) : deck.Watch.Poses[item.id].Feet;
                    routes.Write(FormattableString.Invariant($",{frame},{now:F5}"));
                    routes.WriteLine(XYZ(deck.crossing.There(pos))+XYZ(pos));
                }
                pending.Clear();
                if(!valid || deck.fight.Stage!=Phase.Storm || frame%routePeriod!=0 ||
                    deck.attackers==null || deck.defence==null || deck.guardPaths==null) return;
                routeTime=now;
                bool hold=deck.HoldEntry(out var lead,out bool alive);
                foreach(var actor in actors)
                {
                    if(actor.Team=='P') continue;
                    int i=actor.Id;
                    bool guard=actor.Team=='W';
                    if(guard && (i>=deck.defence.Length || i>=deck.guardPaths.Length ||
                        i>=deck.attackers.Length || i>=deck.stabs.Length)) continue;
                    if(!guard && (i>=deck.opponent.Length || !deck.BoardingParty(i))) continue;
                    string row=deck.FilmRoute(frame,now,i,guard,actor.Active,hold,alive,lead);
                    pending.Add((guard,i,row));
                }
            }

            internal void EndRoutes()
            {
                if(routes==null) return;
                ObserveRoutes(-1);
                routes.Dispose();
                rack?.Dispose();
                lifts?.Dispose();
                EndSteel();
            }
        }

        static string RoutePoint(Vector3? p)=>p.HasValue
            ? FormattableString.Invariant($",{p.Value.x:F5},{p.Value.y:F5},{p.Value.z:F5}") : ",,,";

        string RoutePirate(ulong id)
        {
            if(id==0) return "";
            if(crew.ContainsKey(id)) return "P"+id;
            for(int i=0;i<Watch.Poses.Length;i++) if(id==CrewWatch.Id(i)) return "C"+i;
            return "unknown";
        }

        string FilmRoute(int frame,float now,int i,bool naval,bool active,bool hold,bool alive,Vector3 lead)
        {
            var line=Range.Watch[fight.Ship];
            var home=naval ? crossing.Here(line[i].Feet) : Watch.Poses[i].Feet;
            var here=naval ? line[i].Feet : crossing.There(home);
            var id=naval ? 0UL : CrewWatch.Id(i);
            var actor=(naval ? "W" : "C")+i;
            string role=naval ? line[i].Role.ToString() : Hands.Find(Watch.Poses[i].Recruit).Order.ToString();
            var action=naval ? line[i].Action : Watch.Poses[i].Action;
            var health=naval ? line[i].Health.HP : Watch.Poses[i].Health.HP;
            int post=naval ? (landingOrder?[i] ?? -1) : PostFor(i);
            int lane=naval ? -1 : PathFor(i);
            float progress=naval ? -1 : advance[i];
            var entry=naval ? fight.Entry : gangways?.Entry(fight,lane) ?? fight.Entry;
            int guard=naval ? i : -1;
            string mode="hold",assigned="",locked="",choice="",sight="",front="",nearest="",sameFloor="";
            Vector3? target=null,goal=null,way=null;
            var foot=naval ? defence[i].Feet : swords[i];
            float nearestGap=float.PositiveInfinity,levelGap=float.PositiveInfinity,entryGap=float.PositiveInfinity;
            string close="";
            void Peer(string name,Vector3 point,bool enemy)
            {
                float gap=Vector3.Distance(point,here);
                if(gap<1.22f) close+=FormattableString.Invariant($"{name}@{gap:F3} ");
                if(!enemy) return;
                if(gap<nearestGap) {nearestGap=gap; nearest=name;}
                if(fight.Plan!=null && Mathf.Abs(point.y-here.y)>1.3f || gap>=levelGap) return;
                levelGap=gap;
                sameFloor=name;
                entryGap=Vector3.Distance(point,entry);
            }
            foreach(var pair in crew)
                if(!pair.Value.Health.Dead) Peer("P"+pair.Key,crossing.There(pair.Value.Pose.Feet),naval);
            for(int n=0;n<Watch.Poses.Length;n++)
                if((naval || n!=i) && Watch.Poses[n].Recruit!=0 && !Watch.Poses[n].Health.Dead)
                    Peer("C"+n,crossing.There(Watch.BodyAt(n)),naval);
            for(int n=0;n<line.Length;n++)
                if((!naval || n!=i) && !line[n].Health.Dead) Peer("W"+n,line[n].Feet,!naval);

            Vector3? forced=null;
            float stride=Time.fixedDeltaTime*(naval ? 3.45f : 3.35f);
            if(naval)
            {
                var d=defence[i];
                assigned=RoutePirate(attackers[i]);
                locked=RoutePirate(stabs[i].Target);
                front=RoutePirate(d.Front);
                sight=RoutePirate(d.Sight);
                choice=RoutePirate(d.Nearest);
                if(attackers[i]!=0 && BoarderPosition(attackers[i],out var pos)) target=crossing.There(pos);
                if(d.Withdrawing) { mode="shelter"; goal=d.Shelter; }
                else if(target.HasValue)
                {
                    mode="pursue";
                    goal=FightingSpot(here,target.Value,i);
                    if((target.Value-here).sqrMagnitude>CloseQuarters*CloseQuarters) stride*=DeckLayout.SprintFactor;
                }
                else if(d.PatrolUntil>now) { mode="patrol"; goal=d.PatrolGoal; }
                else if(fight.Plan==null || landingOrder!=null && i<landingOrder.Length)
                {
                    mode=AtStern(i) ? "stern" : "post";
                    goal=Perimeter(i);
                    stride=2.12f*DeckLayout.SprintFactor*Time.fixedDeltaTime;
                }
            }
            else
            {
                int enemy=opponent[i];
                if(enemy>=0 && enemy<line.Length)
                {
                    assigned="W"+enemy;
                    if(!line[enemy].Health.Dead) target=line[enemy].Feet;
                }
                if(cuts[i].Target!=0) locked="W"+(cuts[i].Target-1);
                if(progress<1)
                {
                    mode="cross";
                    goal=crossing.There(Landing(i));
                    if(gangways!=null)
                    {
                        var start=gangways.Paths[lane].Base(fight.Side)+Vector3.forward*LaneOffset(i);
                        stride=Time.fixedDeltaTime*CrewWatch.SprintSpeed;
                        if(progress==0 && (start-home).sqrMagnitude>.0025f)
                        {
                            mode="approach";
                            way=crossing.There(start);
                        }
                        else forced=crossing.There(FleetPoint(i,progress,0,stride,out _));
                    }
                }
                else
                {
                    int picked=PickOpponent(i,here);
                    if(picked>=0) choice="W"+picked;
                    if(picked<0)
                    {
                        var p=LandingPost(i);
                        mode="entry";
                        if(!hold && alive)
                        {
                            mode="follow";
                            if(passage!=null && (Mathf.Abs(lead.y-here.y)>.25f || (here-lead).sqrMagnitude>16))
                            {
                                filmProbeMap??=new BoardingPassage(fight.Plan);
                                way=filmProbeMap.Next(here,lead);
                                p=lead;
                            }
                            else
                            {
                                var beside=lead+Vector3.forward*Mathf.Sign(LaneOffset(i));
                                p=fight.OpenDeck(beside) ? beside : Vector3.MoveTowards(lead,here,1);
                            }
                        }
                        else if(alive && (Mathf.FloorToInt(fight.Clock/2.35f)+i)%2==0)
                        {
                            var edge=p+Vector3.forward*(fight.Ahead*Mathf.Sign(LaneOffset(i))*1.16f);
                            if(fight.OpenDeck(edge) && !InFiringLine(crossing.Here(edge))) { p=edge; mode="flank"; }
                        }
                        goal=p;
                        if(!way.HasValue && (here-p).sqrMagnitude>CloseQuarters*CloseQuarters) stride*=DeckLayout.SprintFactor;
                    }
                    else
                    {
                        var threat=line[picked].Feet;
                        float gap=Vector3.Distance(here,threat);
                        if((gap>PatrolRange.CutReach || now<nextCut[i]-.4f) && FallBack(i,here,threat,out var cover))
                        {
                            mode="cover";
                            goal=cover;
                            if(gap>CloseQuarters) stride*=DeckLayout.SprintFactor;
                        }
                        else if(gap>PatrolRange.CutReach)
                        {
                            mode="pursue";
                            goal=FightingSpot(here,threat,-1,id);
                            if(gap>(health>35 && now>=nextCut[i] ? PirateRush : CloseQuarters)) stride*=DeckLayout.SprintFactor;
                        }
                        else mode="in reach";
                    }
                }
            }
            if(now<foot.Until)
            {
                mode=foot.Evading ? "evade" : "orbit";
                goal=way=foot.Goal;
                float distance=Vector3.Distance(here,foot.Goal),length=foot.Speed*Time.fixedDeltaTime;
                forced=distance<=length ? foot.Goal : foot.Orbit
                    ? AlongArc(here,foot.Goal,foot.Pivot,length/distance)
                    : Vector3.MoveTowards(here,foot.Goal,length);
            }
            else if(!way.HasValue && goal.HasValue) way=OnDeck(here,goal.Value);

            int tests=0;
            string first="",blocked=" ";
            var direct=new Passage(this,id,guard);
            bool Probe(Vector3 a,Vector3 b,bool detour)
            {
                tests++;
                var open=direct.Clear(a,b,detour);
                if(!open)
                {
                    string why=FilmStop(i,naval,a,b,detour);
                    if(tests==1) first=why;
                    if(!blocked.Contains(" "+why+" ")) blocked+=why+" ";
                }
                return open;
            }
            Vector3? attempt=null;
            if(forced.HasValue)
            {
                var to=forced.Value;
                if(Probe(naval ? here : home,naval ? to : crossing.Here(to),false)) attempt=to;
                else attempt=here;
            }
            else if(way.HasValue)
            {
                var copy=naval ? guardPaths[i] : hirePaths[i];
                var step=copy.Step(new FilmProbe(Probe),naval ? here : home,
                    naval ? way.Value : crossing.Here(way.Value),stride);
                attempt=naval ? step : crossing.There(step);
            }
            static string Gap(float d)=>float.IsInfinity(d) ? "" : FormattableString.Invariant($"{d:F4}");
            var gapText=target.HasValue ? Gap(Vector3.Distance(here,target.Value)) : "";
            return FormattableString.Invariant($"{frame},{now:F5},{fight.Clock:F4},{actor},{role},{health},{action},{(active ? 1 : 0)},{(hold ? 1 : 0)},{(alive ? 1 : 0)},{mode},{progress:F6},{post},{lane},")+
                $"{assigned},{locked},{choice},{sight},{front},{nearest},{Gap(nearestGap)},{sameFloor},{Gap(entryGap)},{gapText}"+
                RoutePoint(home)+RoutePoint(here)+RoutePoint(entry)+RoutePoint(lead)+RoutePoint(target)+
                RoutePoint(goal)+RoutePoint(way)+RoutePoint(attempt)+$",{tests},{first},{blocked.Trim()},{close.Trim()}";
        }

        // Match the blockers tested by Passage.Clear in the caller's frame.
        string FilmStop(int slot,bool naval,Vector3 from,Vector3 to,bool detour)
        {
            var a=naval ? from : crossing.There(from);
            var b=naval ? to : crossing.There(to);
            var start=naval ? crossing.Here(from) : from;
            var end=naval ? crossing.Here(to) : to;
            if(naval || crossing.Away(from))
            {
                if(ClosesLanding(a,b,naval)) return "landing";
                if(ClosesSwing(slot,naval,a,b)) return "swing";
                if(fight.Stores.Blocks(a,b,fight.BrokenStores)) return "stores";
                if(naval && fight.Plan!=null && (!fight.Plan.Floor(b,out float y,broken:fight.BrokenStores) ||
                    Mathf.Abs(y-a.y)>.32f)) return "floor";
                if(naval && fight.Plan==null && detour && !fight.OpenDeck(b)) return "edge";
                if(!naval && detour && (!crossing.Floor(to,out end.y) || Mathf.Abs(end.y-from.y)>.24f)) return "floor";
            }
            else if(Range.JackalHull.Stores.Blocks(start,end,Range.JackalHull.BrokenStores)) return "home-stores";
            var line=Range.Watch[fight.Ship];
            for(int n=0;n<line.Length;n++)
            {
                if(naval && n!=slot && !line[n].Health.Dead && CharacterBody.Blocks(a,b,line[n].Feet)) return "W"+n;
                if(!naval && line[n].Combatant && CharacterBody.Blocks(start,end,crossing.Here(line[n].Feet))) return "W"+n;
            }
            float radius=CharacterBody.Spacing+(crossing.Away(end) ? .02f : 0);
            foreach(var pair in crew)
                if(!pair.Value.Health.Dead && CharacterBody.Blocks(start,end,pair.Value.Pose.Feet,radius)) return "P"+pair.Key;
            for(int n=0;n<Watch.Poses.Length;n++)
            {
                if(!naval && n==slot || Watch.Poses[n].Recruit==0 || Watch.Poses[n].Health.Dead) continue;
                if(CharacterBody.Blocks(start,end,Watch.BodyAt(n),radius)) return "C"+n;
                if(!naval && SlideBlocked(n,start,end)) return "stow-C"+n;
            }
            return "geometry";
        }
#endif
    }
}
