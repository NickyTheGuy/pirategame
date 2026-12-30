using System;
using System.Collections;
using System.IO;
using PirateGame.Shipwright;
using UnityEngine;
using Phase=PirateGame.Boarding.Phase;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        Vector3 FilmOpenStep(Vector3 landing,ulong id,int direction)
        {
            // MatchBoardingDrill normally begins on the centreline of the
            // stowed plank, between two working sailors. Start a step behind
            // them on the same deck, then move only through captain input.
            foreach(float width in new[]{.78f,.69f,.64f,.89f,1.02f,1.17f})
                foreach(float side in new[]{0,.56f,-.56f,1.06f,-1.06f})
                {
                    var stand=landing+new Vector3(-width*direction,0,side);
                    if(deckWalk.OnStairs(stand) || !deckWalk.Clear(stand.x,stand.z,0) ||
                        Blocked(id,stand,stand) || Mathf.Abs(deckWalk.Surface(stand))>.02f) continue;
                    return stand;
                }
            throw new InvalidOperationException("No open captain position behind the centre plank");
        }

        void FilmStartingStep(Vector3 landing)
        {
            var stand=FilmOpenStep(landing,LocalId,1);
            crew[LocalId].Pose.Feet=stand;
            FilmLook(landing+new Vector3(2,1.13f,0));
            Debug.Log($"PG-Test captain starts {stand:F3}, lane {landing:F3}");
        }

        // The public combat trial supplies ordinary captain input. For this
        // run keep the game camera in place, including separation or a fall.
        IEnumerator FilmPlayerPush(FilmFrames shoot,int lane)
        {
            var me=crew[LocalId];
            captainRoute=fight.Plan==null ? null : new BoardingPassage(fight.Plan);
            int leg=0,boarded=-1,struck=-1,dead=-1,stop=-1,frame=-1;
            yield return shoot(1314,f=>
            {
                frame=f;
                command.Move=default;
                testGuard=false;
                if(fight.Stage!=Phase.Storm)
                {
                    if(stop<0) stop=f;
                    return;
                }
                if(me.Health.Dead && dead<0) dead=f;
                if(fight.Clock<.95f || me.Health.Disabled) return;
                TrialCaptain(me,lane,ref leg,f);
                if(boarded<0 && crossing.Away(me.Pose.Feet) && !crossing.Home(me.Pose.Feet)) boarded=f;
                if(struck<0 && me.Thrusts>0) struck=f;
                var input=me.Input;
                // Preserve the trial's deck-space translation while limiting
                // the speed of the pilot's turn. No direct pose assignments.
                testGuard=(input.Buttons&GuardButton)!=0;
                if(input.Move.sqrMagnitude>.001f || testGuard)
                    command.Yaw=Mathf.MoveTowardsAngle(command.Yaw,input.Yaw,3.5f);
                var move=Quaternion.Euler(0,input.Yaw-command.Yaw,0)*new Vector3(input.Move.x,0,input.Move.y);
                command.Move=new Vector2(move.x,move.z);
                pitch=Mathf.MoveTowards(pitch,testGuard ? 7 : 13,.72f);
                command.Pitch=pitch;
                command.Buttons=testGuard ? GuardButton : (byte)0;
            },0,()=>stop>=0 && frame>stop+176);
            Debug.Log($"PG-Test player push leg {leg}, across {boarded}, first swing {struck}, down {dead}, result {fight.Stage}, HP {me.Health.HP}");
            // A jam or casualty is a finding. Leave the take readable.
            Verify(leg>=1,"captain attempted to cross");
        }

        // Let the ordinary party fight with the observing captain on the
        // home ship. A win is recalled after the cheer. On a loss, no orders
        // are necessary. Keep rolling as survivors resume their duties.
        Vector3 filmLanding;
        void FilmReturnQueue(int f,int order)
        {
            int since=f-order;
            if(since<180 || since%180!=0 && f!=8399) return;
            Debug.Log($"PG-Test return queue f{f} after {since}, stage {fight.Stage}, recalling {fight.Recalling}, home {EveryoneAboard()}");
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                ref var p=ref Watch.Poses[i];
                if(p.Recruit==0 || p.Health.Dead || gangways!=null && !BoardingParty(i)) continue;
                var blocked=advance[i]>0 || crossing.Away(p.Feet);
                if(!blocked && since>360) continue;
                int lane=crossing.PathAt(p.Feet);
                var a=crossing.Near(lane);
                var trip=trips[i];
                Debug.Log($"PG-Test berth f{f} C{i} blocked {blocked} feet {p.Feet:F4}, {p.Action}, progress {advance[i]:F5} lane {lane}, rail {a:F3}, away {crossing.Away(p.Feet)}, home {crossing.Home(p.Feet)}, leg {trip.Goal}, return {trip.Returning}, hold {trip.Pause:F3}, held {cargo.Load(CrewWatch.Id(i))!=null}");
#if !PG_TEST_PRE_VOYAGE
                if(gangways!=null && blocked) FilmQueueObstacle(i,f);
#endif
            }
        }

#if !PG_TEST_PRE_VOYAGE
        // Re-probe one stride in this snapshot. CrewPath has only value
        // fields, so a copy exercises the real detours without affecting
        // the next simulation tick or the assigned file.
        readonly struct FilmProbe : IDeckPassage
        {
            readonly Func<Vector3,Vector3,bool,bool> test;
            internal FilmProbe(Func<Vector3,Vector3,bool,bool> check) { test=check; }
            public bool Clear(Vector3 a,Vector3 b,bool detour)=>test(a,b,detour);
        }
        BoardingPassage filmProbeMap;
        void FilmQueueObstacle(int i,int f)
        {
            var pos=Watch.Poses[i].Feet;
            var here=crossing.There(pos);
            var landing=crossing.There(Landing(i));
            var on=OnDeck(here,landing);
            var goal=(on-landing).sqrMagnitude<.0225f ? landing : on;
            var id=CrewWatch.Id(i);
            bool run=fight.Stage==Phase.Retreat;
            var direct=new Passage(this,id,-1);
            string Blocker(Vector3 from,Vector3 to,bool geometry,bool detour)
            {
                if(geometry && crossing.Away(from))
                {
                    var a=crossing.There(from);
                    var b=crossing.There(to);
                    if(ClosesLanding(a,b,false)) return "landing";
                    if(fight.Stores.Blocks(a,b,fight.BrokenStores)) return "stores";
                    if(detour && (!crossing.Floor(to,out to.y) || Mathf.Abs(to.y-from.y)>.24f)) return "floor";
                }
                else if(geometry && detour && !deckWalk.ClearOnLevel(to.x,to.z,from.y)) return "home-floor";
                float radius=CharacterBody.Spacing+(crossing.Away(to) ? .02f : 0);
                foreach(var pair in crew)
                    if(!pair.Value.Health.Dead && CharacterBody.Blocks(from,to,pair.Value.Pose.Feet,radius))
                        return "P"+pair.Key;
                for(int j=0;j<Watch.Poses.Length;j++)
                {
                    ref var other=ref Watch.Poses[j];
                    if(i==j || other.Recruit==0 || other.Health.Dead) continue;
                    if(CharacterBody.Blocks(from,to,Watch.BodyAt(j),radius)) return "C"+j;
                    if(SlideBlocked(j,from,to)) return "stow-C"+j;
                }
                var line=Range.Watch[fight.Ship];
                for(int j=0;j<line.Length;j++)
                    if(line[j].Combatant && CharacterBody.Blocks(from,to,crossing.Here(line[j].Feet))) return "W"+j;
                return "geometry";
            }
            int tests=0;
            string first="none",others=" ";
            bool Probe(Vector3 a,Vector3 b,bool detour)
            {
                bool open=direct.Clear(a,b,detour);
                tests++;
                if(open) return true;
                string who=Blocker(a,b,true,detour);
                if(tests==1) first=who;
                if(!others.Contains(" "+who+" ")) others+=who+" ";
                return false;
            }
            float dt=Time.fixedDeltaTime;
            var next=pos;
            string mode="walk";
            bool board=advance[i]<1;
            if(!board && passage!=null && Mathf.Abs(here.y-landing.y)>.12f)
            {
                // The route map caches a search tree. Use a separate copy.
                filmProbeMap??=new BoardingPassage(fight.Plan);
                goal=filmProbeMap.Next(here,landing);
                var step=Vector3.MoveTowards(here,goal,dt*3.35f);
                mode="stairs";
                if(!fight.Plan.Floor(step,out float y) || Mathf.Abs(y-here.y)>.35f) first="floor";
                else
                {
                    step.y=y;
                    next=crossing.Here(step);
                    if(Blocked(id,pos,next)) first=Blocker(pos,next,false,false);
                }
            }
            else if(!board)
            {
                var target=crossing.Here(goal);
                if((pos-target).sqrMagnitude<.0025f && (pos==target || !Blocked(id,pos,target)))
                {
                    next=target;
                    board=(next-Landing(i)).sqrMagnitude<=.01f;
                    if(!board) mode="waiting";
                }
                else
                {
                    var path=hirePaths[i];
                    next=path.Step(new FilmProbe(Probe),pos,target,dt*3.35f*(run ? DeckLayout.SprintFactor : 1));
                }
            }
            if(board)
            {
                mode="wood";
                var p=FleetPoint(i,advance[i],0,-dt*(run ? CrewWatch.SprintSpeed : 2.52f),out _);
                if(Blocked(id,next,p)) first=Blocker(next,p,false,false);
                next=p;
            }
            Debug.Log($"PG-Test route f{f} C{i} post {PostFor(i)} exit {trips[i].Exit} assigned {PathFor(i)} nullPlan {fight.Plan==null} here {here:F4} landing {landing:F4} OnDeck {on:F4} target {goal:F4} mode {mode} next {crossing.There(next):F4} probes {tests} first {first} blockers{others}");
        }
#endif

        IEnumerator FilmHomeward(FilmFrames shoot,int lane)
        {
            filmLanding=crossing.Near(lane);
            int retreat=-1,won=-1,lost=-1,called=-1,cast=-1,frame=-1;
            Phase last=Phase.Free;
            yield return shoot(8400,f=>
            {
                frame=f;
                if(fight.Stage!=last)
                {
                    last=fight.Stage;
                    Debug.Log($"PG-Test home {last} at {f}, {Living()} living, morale {fight.PirateMorale}/{fight.EnemyMorale}");
                }
                if(fight.Stage==Phase.Retreat && retreat<0) retreat=f;
                if(fight.Stage==Phase.Defeat && lost<0) lost=f;
                if(fight.Stage==Phase.Victory && won<0) won=f;
                if(fight.Stage==Phase.Victory && called<0 && fight.Clock>Boarding.CheerSeconds+1)
                {
                    Verify(ApplyGrapple(LocalId,true),"captain called the party home");
                    called=f;
                }
                if(!fight.Active && cast<0) cast=f;
                if(fight.Active && (called>=0 || fight.Stage==Phase.Retreat))
                    FilmReturnQueue(f,called>=0 ? called : retreat);
                FilmLook(filmLanding+Vector3.up*.9f);
            },0,()=>cast>=0 ? frame>=cast+420 : called>=0 && frame>=called+3060);
            Debug.Log($"PG-Test home offset {filmOffset}, retreat {retreat}, defeat {lost}, victory {won}, recall {called}, free {cast}, {Living()} living after {frame+1} frames, 0 staged casualties");
            if(called>=0 && cast<0) Debug.Log($"PG-Test recall pending after {(frame-called)/60f:F2}s");
            if(cast<0) Debug.Log("PG-Test home still active at the end of the observation window");
        }

        void FilmDeckReturn()
        {
            var from=filmLanding+new Vector3(-2.21f,3.21f,-5.18f);
            var at=filmLanding+new Vector3(.56f,.91f,0);
            eyes.transform.SetPositionAndRotation(from,Quaternion.LookRotation(at-from));
            eyes.fieldOfView=57;
        }

        // The separate cargo drill uses PrizeFixture's staged victory. Keep
        // all three round trips, including the turn and empty return legs.
        IEnumerator FilmDelivery(FilmFrames shoot)
        {
            int count=0,finished=-1,cast=-1,frame=-1;
            yield return shoot(10200,f=>
            {
                frame=f;
                FilmLook(Watch.Poses[0].Feet+Vector3.up*.87f);
                int delivered=0;
                foreach(var parcel in cargo.Items)
                    if(parcel.Data.Place==Stowage.Rack) delivered++;
                if(count!=delivered)
                {
                    Debug.Log($"PG-Test delivery {delivered} racked at {f}");
                    count=delivered;
                }
                if(delivered==6 && finished<0) finished=f;
                if(finished>=0 && f==finished+110 && fight.Active)
                    Verify(ApplyGrapple(LocalId,true),"captain signalled cast-off");
                if(!fight.Active && cast<0) cast=f;
            },0,()=>cast>=0 && frame>=cast+240);
            Debug.Log($"PG-Test staged delivery full {finished}, cast off {cast}, final rack count {count}, {frame+1} frames");
            Verify(count==6 && cast>=0,"six parcels stowed before cast-off");
        }

        int filmFocus=-1,filmOffset,filmGuard=-1,filmGuardCut=int.MaxValue,filmGuardNext=-1;
        bool filmReverse,filmBroadside;
        void FilmFocusArgs(string[] args)
        {
            int offset=Array.IndexOf(args,"-voyageOffset");
            if(offset>=0 && (offset+1>=args.Length || !int.TryParse(args[offset+1],out filmOffset) ||
                filmOffset<0 || filmOffset>180)) throw new ArgumentException("Expected a 0-180 frame offset");
            filmReverse=HasFlag("-voyageReverse");
            filmBroadside=HasFlag("-voyageBroadside");
            int guard=Array.IndexOf(args,"-voyageWatch");
            if(guard>=0 && (guard+1>=args.Length || !int.TryParse(args[guard+1],out filmGuard) || filmGuard<0))
                throw new ArgumentException("Expected a patrol index after -voyageWatch");
            int cut=Array.IndexOf(args,"-voyageSwitch");
            if(cut>=0 && (guard<0 || cut+2>=args.Length || !int.TryParse(args[cut+1],out filmGuardCut) ||
                filmGuardCut<1 || !int.TryParse(args[cut+2],out filmGuardNext) || filmGuardNext<0))
                throw new ArgumentException("Expected -voyageWatch before -voyageSwitch FRAME PATROL");
            int index=Array.IndexOf(args,"-voyageFocus");
            if(index<0) return;
            if(guard>=0 || index+1>=args.Length || !int.TryParse(args[index+1],out filmFocus) || filmFocus<0)
                throw new ArgumentException("Expected a crew index after -voyageFocus");
        }
        bool FilmFocus(int frame)
        {
            if(FilmShelfView()) return true;
            Vector3 p;
            if(filmGuard>=0)
            {
                if(!fight.Active) return false;
                int index=frame<filmGuardCut ? filmGuard : filmGuardNext;
                var line=Range.Watch[fight.Ship];
                if(index>=line.Length) return false;
                p=crossing.Here(Range.BodyAt(line[index]));
            }
            else
            {
                if(filmFocus<0 || filmFocus>=Watch.Poses.Length || Watch.Poses[filmFocus].Recruit==0) return false;
                p=Watch.BodyAt(filmFocus);
            }
            var side=filmReverse ? -1 : 1;
            var from=p+(filmBroadside ? new Vector3(2.42f*side,2.07f,.32f*side)
                : new Vector3(.95f*side,2.37f,-2.06f*side));
            var at=p+Vector3.up*(filmBroadside ? 1.14f : .94f);
            eyes.transform.SetPositionAndRotation(from,Quaternion.LookRotation(at-from));
            eyes.fieldOfView=55;
            return true;
        }

        // Crowded-deck evidence is optional. Use after LateUpdate, before any
        // replay camera move. The first-person player has no outside body.
        // Only its real eye is logged, with absent bones left blank.
        sealed partial class FilmSpace
        {
            const string FigureFields="frame,stage,actor,active,action,age,kind,motion,x,y,z,low,hx,hy,hz,nx,ny,nz,ex,ey,ez,rx,ry,rz,lx,ly,lz,deck,poseLag";
            StreamWriter figures,tide,soles,held,drills;
#if !PG_TEST_PRE_VOYAGE
            bool ordinaryFeet,stairFeet;
            readonly Plane[] eyePlanes=new Plane[6],screenPlanes=new Plane[6];
            readonly System.Collections.Generic.List<Renderer> parts=new(56);
#endif
            internal void StartCrowd()
            {
#if !PG_TEST_PRE_VOYAGE
                StartRoutes();
#endif
                if(!HasFlag("-voyageCrowd")) return;
#if !PG_TEST_PRE_VOYAGE
                held=new StreamWriter("PG-Test-held-poses.csv");
                held.WriteLine("frame,actor,active,action,motion,lag,replay,u,v,depth,margin,parts,skins,props,firstSkin,firstProp,eyeSkins,eyeProps");
                ordinaryFeet=HasFlag("-voyageSoles");
                stairFeet=HasFlag("-voyageStairSoles");
                if(ordinaryFeet || stairFeet)
                {
                    soles=new StreamWriter("PG-Test-soles.csv");
                    soles.WriteLine("frame,actor,motion,footwork,u,support,mix,plants,driftMM,stretchMM,dx,dy,dz,qx,qy,qz,qw,"+
                        "rx,ry,rz,upX,upY,upZ,leftX,leftY,leftZ,leftHeelX,leftHeelY,leftHeelZ,leftToeX,leftToeY,leftToeZ,"+
                        "rightX,rightY,rightZ,rightHeelX,rightHeelY,rightHeelZ,rightToeX,rightToeY,rightToeZ,"+
                        "rootX,rootY,rootZ,leftTimberMM,rightTimberMM,poseLag");
                }
#endif
                figures=new StreamWriter("PG-Test-figures.csv");
                figures.WriteLine(FigureFields);
                tide=new StreamWriter("PG-Test-tide.csv");
                tide.WriteLine("frame,stage,time,cx,cy,cz,fx,fy,fz,ux,uy,uz,fov,farX,farY,farZ,bowX,bowY,bowZ,upX,upY,upZ,nearX,nearY,nearZ,endX,endY,endZ,moveX,moveZ,buttons,pixelHeight,detailScale");
            }

            static string XYZ(Vector3 p)=>FormattableString.Invariant($",{p.x:F5},{p.y:F5},{p.z:F5}");

            // The patrol can hold distant poses behind the player's back.
            // An observer camera can still include them. Compare the view
            // used during LateUpdate with the actual requested exposure.
            // Renderer bounds give candidates, including partial props,
            // without claiming the pixels survive depth tests or occlusion.
            internal void Screen(int frame,Camera eyes,bool replay)
            {
#if !PG_TEST_PRE_VOYAGE
                SteelView(frame,eyes,replay);
                if(held==null) return;
                bool found=false;
                foreach(var a in actors)
                {
                    var model=a.Body ?? a.Player?.Figure?.Rig;
                    if(model==null || !model.Root || !model.Root.gameObject.activeInHierarchy ||
                        !model.Wardrobe || !model.Wardrobe.Motion || !model.Wardrobe.Motion.Active) continue;
                    int lag=Time.frameCount-model.Wardrobe.Motion.LastSample;
                    if(lag<=0) continue;
                    if(!found)
                    {
                        GeometryUtility.CalculateFrustumPlanes(eyes,screenPlanes);
                        found=true;
                    }
                    var p=model.Root.position+Vector3.up*1.1f;
                    var uv=eyes.WorldToViewportPoint(p);
                    float margin=float.PositiveInfinity;
                    foreach(var plane in screenPlanes) margin=Mathf.Min(margin,plane.GetDistanceToPoint(p));
                    int count=0,skin=0,prop=0,eyeSkin=0,eyeProp=0;
                    string firstSkin="",firstProp="";
                    model.Root.GetComponentsInChildren<Renderer>(false,parts);
                    foreach(var r in parts)
                    {
                        if(!r.enabled || r.forceRenderingOff || (eyes.cullingMask & (1<<r.gameObject.layer))==0) continue;
                        bool skinned=r is SkinnedMeshRenderer;
                        if(!skinned && !(r is MeshRenderer)) continue;
                        count++;
                        var bounds=r.bounds;
                        if(GeometryUtility.TestPlanesAABB(eyePlanes,bounds))
                        {
                            if(skinned) eyeSkin++;
                            else eyeProp++;
                        }
                        if(!GeometryUtility.TestPlanesAABB(screenPlanes,bounds)) continue;
                        if(skinned) { if(skin++==0) firstSkin=r.name.Replace(',',' '); }
                        else if(prop++==0) firstProp=r.name.Replace(',',' ');
                    }
                    held.Write(FormattableString.Invariant($"{frame},{a.Name},{(a.Active ? 1 : 0)},{Move(a)},{model.Wardrobe.Motion.Id},{lag},{(replay ? 1 : 0)}"));
                    held.Write(XYZ(uv));
                    held.WriteLine(FormattableString.Invariant($",{margin:F4},{count},{skin},{prop},{firstSkin},{firstProp},{eyeSkin},{eyeProp}"));
                }
#endif
            }
#if !PG_TEST_PRE_VOYAGE
            // Allow a narrow survey of patrol flights without tracing the
            // entire watch. Include a stride on either side of both ends.
            bool RecordSoles(in Actor actor)
            {
                if(ordinaryFeet && (actor.Team!='W' || deck.fight.Bridged &&
                    Mathf.Abs(actor.At.x-deck.crossing.Far(deck.crossing.PathAt(actor.At)).x)<2.85f)) return true;
                if(!stairFeet || !deck.fight.Bridged || deck.fight.Plan==null) return false;
                var foot=deck.crossing.There(actor.At);
                foreach(var flight in deck.fight.Plan.stairs)
                    if(Mathf.Abs(foot.x-flight.x)<=1.25f &&
                        foot.z>=Mathf.Min(flight.start,flight.end)-.85f &&
                        foot.z<=Mathf.Max(flight.start,flight.end)+.85f &&
                        foot.y>=flight.bottom-.45f && foot.y<=flight.top+.45f) return true;
                return false;
            }
#endif
            void SampleCrowd(int frame)
            {
#if !PG_TEST_PRE_VOYAGE
                ObserveRoutes(frame);
#endif
                if(figures==null) return;
#if !PG_TEST_PRE_VOYAGE
                GeometryUtility.CalculateFrustumPlanes(deck.eyes,eyePlanes);
#endif
                var state=deck.fight.Stage.ToString();
                var eye=deck.eyes.transform;
                tide.Write(FormattableString.Invariant($"{frame},{state},{deck.sailing.Ship.Seconds:F5}"));
                tide.Write(XYZ(eye.position)+XYZ(eye.forward)+XYZ(eye.up));
                tide.Write(FormattableString.Invariant($",{deck.eyes.fieldOfView:F3}"));
                if(deck.fight.Bridged)
                {
                    var span=deck.crossing;
                    var origin=span.Here(Vector3.zero);
                    int lane=deck.gangways==null ? 0 : deck.gangways.Paths.Length/2;
                    tide.Write(XYZ(origin)+XYZ(span.Here(Vector3.forward)-origin)+XYZ(span.Here(Vector3.up)-origin));
                    tide.Write(XYZ(span.Near(lane))+XYZ(span.Far(lane)));
                }
                else tide.Write(",,,,,,,,,,,,,,,");
                tide.WriteLine(FormattableString.Invariant($",{deck.command.Move.x:F4},{deck.command.Move.y:F4},{deck.command.Buttons},{deck.eyes.pixelHeight},{DeckView.DetailScale(deck.eyes):F5}"));
                foreach(var a in actors)
                {
                    var model=a.Body ?? a.Player?.Figure?.Rig;
                    bool first=a.Player!=null && a.Id==(int)deck.LocalId;
                    var where=first ? "eye" : model==null || !model.Root || !model.Root.gameObject.activeInHierarchy ?
                        "absent" : model.Wardrobe ? "rig" : "driver";
                    int clip=0,lag=-1;
#if !PG_TEST_PRE_VOYAGE
                    if(model!=null && model.Wardrobe && model.Wardrobe.Motion)
                    {
                        clip=model.Wardrobe.Motion.Id;
                        if(clip>0) lag=Time.frameCount-model.Wardrobe.Motion.LastSample;
                        if(soles!=null && where=="rig" && RecordSoles(a))
                            model.Wardrobe.Motion.FilmSoles(soles,frame,a.Name);
                    }
#endif
                    figures.Write(FormattableString.Invariant($"{frame},{state},{a.Name},{(a.Active ? 1 : 0)},{Move(a)},{a.Age:F4},{where},{clip}"));
                    figures.Write(XYZ(a.At));
                    figures.Write(FormattableString.Invariant($",{a.Low:F4}"));
                    if(first) figures.Write(",,,,,,"+XYZ(eye.position)+",,,,,,");
                    else if(where=="absent") figures.Write(",,,,,,,,,,,,,,,");
                    else
                    {
                        model.FilmBody(out var hip,out var neck,out var head,out var right,out var left);
                        figures.Write(XYZ(hip)+XYZ(neck)+XYZ(head)+XYZ(right)+XYZ(left));
                    }
                    // Away also covers the plank and the approach. Use the
                    // same far hinge as PirateModel for the patrol boundary.
                    var span=deck.crossing;
                    var station=a.Team=='W' ? "patrol" : !deck.fight.Bridged || span.Home(a.At) ?
                        "home" : (a.At.x-span.Far(span.PathAt(a.At)).x)*deck.fight.Side>=0 ? "patrol" : "plank";
                    figures.WriteLine(","+station+","+lag);
                }
#if !PG_TEST_PRE_VOYAGE
                // FilmSpace counts living combatants. The practice target
                // and fallen recruits still have visible contact frames.
                // Record those bodies separately, including the roll before
                // treatment. Keep the original clearances and counts intact.
                void Target(PirateModel model,string id,Vector3 feet,string action,bool standing=false)
                {
                    if(model==null || !model.Root || !model.Root.gameObject.activeInHierarchy ||
                        !model.Wardrobe || !model.Wardrobe.Motion) return;
                    var motion=model.Wardrobe.Motion;
                    if(id!="D0" && motion.Id is not (35 or 36 or 67 or 70)) return;
                    if(drills==null)
                    {
                        drills=new StreamWriter("PG-Test-targets.csv");
                        drills.WriteLine(FigureFields);
                    }
                    int delay=motion.Id>0 ? Time.frameCount-motion.LastSample : -1;
                    drills.Write(FormattableString.Invariant($"{frame},{state},{id},{(standing ? 1 : 0)},{action},,rig,{motion.Id}"));
                    drills.Write(XYZ(feet)+",0");
                    model.FilmBody(out var hips,out var throat,out var crown,out var starboard,out var port);
                    var side=id[0]=='W' ? "patrol" : !deck.fight.Bridged || deck.crossing.Home(feet) ? "home" :
                        (feet.x-deck.crossing.Far(deck.crossing.PathAt(feet)).x)*deck.fight.Side>=0 ? "patrol" : "plank";
                    drills.WriteLine(XYZ(hips)+XYZ(throat)+XYZ(crown)+XYZ(starboard)+XYZ(port)+","+side+","+delay);
                }
                for(int i=0;i<deck.Watch.Poses.Length;i++)
                {
                    ref var p=ref deck.Watch.Poses[i];
                    if(p.Recruit!=0 && p.Health.Dead)
                        Target(deck.displayHands?.Body(i),"C"+i,deck.Watch.BodyAt(i),"Down");
                }
                if(deck.fight.Active && guns)
                {
                    var watch=deck.Range.Watch[deck.fight.Ship];
                    for(int i=0;i<watch.Length;i++)
                    {
                        ref var p=ref watch[i];
                        if(p.Health.Dead)
                            Target(guns.WatchModel(deck.fight.Ship,i),"W"+i,deck.crossing.Here(deck.Range.BodyAt(p)),"Down");
                    }
                }
                var drill=deck.practiceModel;
                if(drill==null || deck.Range.Practice is not {Length:>0}) return;
                var target=deck.Range.Practice[0];
                string action=target.Health.Dead ? "Down" : target.Health.Staggered ? "Stunned" : "Ready";
                Target(drill,"D0",target.Feet,action,!target.Health.Dead);
#endif
            }
        }
    }
}

namespace PirateGame.Shipwright
{
#if !PG_TEST_PRE_VOYAGE
    internal sealed partial class VoyageMotion
    {
        // Use the final ankle pose and the dressed scale. The local metre
        // offsets exclude the FBX centimetre conversion on the bone itself.
        // Record anchor flags independently so the reader
        // can check drift attained as well as the solver's own error report.
        internal void FilmSoles(StreamWriter writer,int frame,string actor)
        {
            if(!Active || left==null || right==null) return;
            var q=deck.rotation;
            var inv=Quaternion.Inverse(q);
            void Add(Vector3 p)=>writer.Write(FormattableString.Invariant($",{p.x:F6},{p.y:F6},{p.z:F6}"));
            Vector3 Local(Vector3 p)=>inv*(p-deck.position);
            void Record(Foot foot)
            {
                var ankle=foot.ankle;
                void Point(Vector3 p)=>Add(Local(ankle.position+ankle.rotation*(p*root.lossyScale.y)));
                Point(sole);
                Point(new Vector3(-foot.side*.0041817f,-.0007258f,-.101995f));
                Point(new Vector3(foot.side*.0125461f,.1868862f,-.0295318f));
            }
            writer.Write(FormattableString.Invariant($"{frame},{actor},{Id},{feetId},{feetU:F6},{support},{mix:F4},{Plants},{1000*Drift:F5},{1000*Stretch:F5}"));
            Add(deck.position);
            writer.Write(FormattableString.Invariant($",{q.x:F6},{q.y:F6},{q.z:F6},{q.w:F6}"));
            Add(Local(root.position));
            Add(root.up);
            Record(left);
            Record(right);
            Add(root.position);
            if(nearSpan)
            {
                float Millimetres(Foot leg)=>1000*SoleGap(leg,leg.ankle.position,leg.ankle.rotation,root.lossyScale.y);
                writer.Write(FormattableString.Invariant($",{Millimetres(left):F4},{Millimetres(right):F4}"));
            }
            else writer.Write(",,");
            // A watchman far behind the game camera may follow its hull
            // while holding a previous pose. Keep those flags identifiable.
            writer.WriteLine(","+(Time.frameCount-LastSample));
        }
    }
#endif

    internal sealed partial class PirateModel
    {
        internal void FilmBody(out Vector3 hip,out Vector3 joint,out Vector3 head,out Vector3 right,out Vector3 left)
        {
            if(Wardrobe) { Wardrobe.FilmBody(out hip,out joint,out head,out right,out left); return; }
            hip=hips.position;
            joint=neck.bone.position;
            head=joint+FaceFrame*new Vector3(0,.126f,.03f);
            right=armR.bone.position;
            left=armL.bone.position;
        }
    }

    internal sealed partial class JackalRig
    {
        internal void FilmBody(out Vector3 hip,out Vector3 joint,out Vector3 head,out Vector3 right,out Vector3 left)
        {
            hip=hips.position;
            joint=torso[3].position;
            head=torso[4].position+torso[4].rotation*new Vector3(0,.079f,.026f);
            right=sleeves[0].upper.position;
            left=sleeves[1].upper.position;
        }
    }
}
