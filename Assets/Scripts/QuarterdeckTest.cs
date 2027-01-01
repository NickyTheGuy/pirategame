using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Use movement ticks, including the normal key-down edge. No
        // teleports or level changes between the two jumps. Advance the
        // far deck even in midair to exercise roll, heave and pitch.
        static void CrossLedge(BoardingDeck deck,PirateHull home,Vector3 foot,float rim,float top,string label,
            BoardingDeck[] swell=null)
        {
            bool away=deck.Fight.Bridged;
            Vector3 Here(Vector3 p)=>away ? deck.Here(p) : p;
            Vector3 There(Vector3 p)=>away ? deck.There(p) : p;
            var feet=Here(foot);
            var walk=home==null ? null : new PirateWalk(home,feet.y){Crossing=deck};
            int frame=0;
            bool blocked=false;
            bool Occupied(Vector3 from,Vector3 to)=>blocked && There(to).z<rim;
            var motion=new DeckLayout.Motion {Crossing=deck,Blocked=Occupied};
            if(walk!=null) walk.Blocked=Occupied;
            void Step(Vector3 d,byte key)
            {
                if(swell!=null)
                {
                    var next=swell[frame++];
                    feet=next.Carry(deck,feet,walk?.Air ?? motion.Air);
                    motion.Crossing=deck=next;
                    if(walk!=null) walk.Crossing=next;
                }
                var aim=Here(d)-Here(Vector3.zero);
                aim.y=0;
                if(walk!=null) walk.Step(ref feet,aim.normalized,key,.02f,default);
                else motion.Step(ref feet,aim.normalized,key,.02f);
            }
            float Jump(Vector3 direction,bool interrupt=false)
            {
                float peak=float.MinValue;
                for(int n=0;n<71;n++)
                {
                    if(interrupt && n==13) blocked=true;
                    Step(n<13 ? direction : default,n<8 ? DeckLayout.Jump : (byte)0);
                    peak=Mathf.Max(peak,There(feet).y);
                }
                return peak;
            }
            float peak=Jump(Vector3.back,true);
            var clear=There(feet);
            Verify(peak>foot.y+.4f && (clear-foot).sqrMagnitude<.012f,
                $"{label} occupied landing from {foot:F2} to {clear:F2} peak {peak:F2}");
            blocked=false;
            peak=Jump(Vector3.back);
            var high=There(feet);
            Verify(high.z<rim && Mathf.Abs(high.y-top)<.1f && peak>top+.5f,
                $"{label} climb from {foot:F2} to {high:F2} peak {peak:F2}");
            peak=Jump(Vector3.zero);
            Verify(peak>top+.36f && Mathf.Abs(There(feet).y-top)<.1f,
                $"{label} jump in place {There(feet):F2} peak {peak:F2}");
            Jump(Vector3.forward);
            var low=There(feet);
            Verify(low.z>rim && Mathf.Abs(low.y-foot.y)<.1f,$"{label} vault down at {low:F2}");
            Jump(Vector3.back);
            // Sprint and jump at the side rail far from any gangway.
            for(int n=0;n<122;n++)
            {
                var before=There(feet);
                Step(Vector3.right,(byte)(DeckLayout.Sprint|(n%19==0 ? DeckLayout.Jump : 0)));
                var after=There(feet);
                Verify(after.y>=top-.12f,$"{label} left high deck at tick {n} {before:F3} to {after:F3}");
            }
            for(int n=0;n<34;n++) Step(default,0);
            var rail=There(feet);
            bool solid=away ? deck.Fight.OpenDeck(rail) : walk.ClearOnLevel(rail.x,rail.z,top);
            Verify(solid && Mathf.Abs(rail.y-top)<.11f && rail.z<rim && (!away || deck.Away(feet)),
                $"{label} stayed inside rail at {rail:F2}");
        }

        void CheckAftEdges(int code)
        {
            var ledge=fight.Plan?.quarter;
            if(ledge==null && fight.Plan!=null) return; // Flat galliot and schooners.
            float toe=ledge?.end ?? fight.QuarterFoot;
            float lip=ledge?.end ?? fight.QuarterRim;
            float top=ledge?.y ?? fight.QuarterHeight;
            var from=new Vector3(1.04f,0,toe+.53f);
            var state=sailing.Ship;
            var swell=new BoardingDeck[5*71+122+34];
            for(int i=0;i<swell.Length;i++)
            {
                state.Seconds+=.02f;
                state.Motion.z=sailing.Ship.Motion.z+6*Mathf.Sin(i*.047f);
                state.Motion.y=sailing.Ship.Motion.y+3*Mathf.Sin(i*.031f);
                swell[i]=new BoardingDeck(fight,new Ocean.Frame(state),Range.Brigs[fight.Ship],gangways);
            }
            CrossLedge(crossing,null,from,lip,top,"Jackal to "+code,swell);
            CrossLedge(crossing,PirateHull.At(9),from,lip,top,"flagship to "+code,swell);
            if(ledge==null) return;
            var flight=System.Array.Find(fight.Plan.stairs,s=>s.start==lip && s.top>0);
            Verify(flight.top==top,"aft flight "+code);
            for(int i=0;i<=80;i++)
            {
                float z=Mathf.Lerp(flight.end+.12f,flight.start-.27f,i/80f);
                var tread=new Vector3(flight.x,flight.Height(z),z);
                Verify(fight.Plan.Floor(tread,out var height) && Mathf.Abs(height-tread.y)<.03f,
                    $"continuous stairs {code} {tread:F2}");
            }
        }

        static void CheckPatrolCabin(int slot,Transform root,System.Action<string,Vector3,Vector3> photo)
        {
            byte tier=(byte)(slot/2+1);
            var order=new Boarding {Ship=slot,Commission=tier,Side=1,Ahead=1,Bridged=true,Stage=Boarding.Phase.Storm};
            var ship=PatrolBrig.Fresh();
            ship.Commission(slot,tier);
            ship.Position=new Vector2(11,0);
            var sea=new Ocean.Frame(new Sailing.State { Motion=new Vector3(0,3,6) });
            var deck=new BoardingDeck(order,sea,ship);
            var chair=new Vector3(.56f,-1.26f,-13.15f);
            var desk=tier switch {
                1=>new Vector3(-.08f,-1.79f,-8.94f),
                2=>new Vector3(-.25f,-1.41f,-11.32f),
                _=>new Vector3(-.25f,-1.26f,-13.22f)
            };
            var target=deck.Here(desk);
            Verify(!deck.Floor(target,out float before) || before>target.y+1,"cabin closed during combat");
            order.Stage=Boarding.Phase.Victory;
            deck=new BoardingDeck(order,sea,ship);
            var hold=order.Hold;
            Verify(!deck.Floor(deck.Here(hold.Station),out _),$"B{tier} prize rack");
            if(tier==3)
                foreach(var p in new[]{ new Vector3(0,hold.Floor,-4.61f),
                    new Vector3(.85f,-1.26f,-12.3f),chair,new Vector3(0,-1.26f,-14.1f) })
                    Verify(!deck.Floor(deck.Here(p),out _),"B3 cabin obstruction "+p);

            var feet=deck.Here(hold.Head);
            var walk=new PirateWalk(PirateHull.At(3),feet.y){Crossing=deck};
            void Walk(Vector3 point)
            {
                var goal=deck.Here(point);
                for(int i=0;i<90;i++)
                {
                    var d=goal-feet;
                    d.y=0;
                    if(d.sqrMagnitude<.0001f) break;
                    walk.Step(ref feet,Vector3.ClampMagnitude(d/(DeckLayout.Speed*.02f),1),0,.02f,default);
                }
                Verify((goal-feet).sqrMagnitude<.003f,$"B{tier} cabin walk to {point:F2} stopped at {deck.There(feet):F2}");
            }
            if(tier<3)
            {
                // Approach from the prize stair. Return around the same end
                // of the rack, with a rolling deck and no position resets.
                Vector3 At(float x,float z)=>new(x,hold.Floor,z);
                var route=tier==1 ? new Vector3[] {
                    hold.At(-2.59f),At(1.68f,-2.59f),At(1.68f,-4.12f),At(.76f,-4.12f),
                    At(.76f,-5.15f),hold.At(-5.15f),hold.At(-7.646f),
                    new(0,-1.79f,-8.312f),desk
                } : new Vector3[] {
                    hold.At(-1.68f),At(1.68f,-1.68f),At(1.68f,-3.82f),At(1.04f,-3.82f),
                    At(1.04f,-5.48f),At(1.21f,-5.48f),At(1.21f,-7.24f),
                    hold.At(-7.24f),hold.At(-9.025f),new(0,-1.41f,-10.244f),desk
                };
                foreach(var p in route) Walk(p);
                photo($"B{tier}-Cabin",root.TransformPoint(deck.There(feet)+Vector3.up*EyeHeight),
                    root.TransformPoint(0,tier==1 ? -.45f : .25f,tier==1 ? -10.5f : -13));
                for(int i=route.Length-2;i>=0;i--) Walk(route[i]);
                Walk(hold.Head);
                Debug.Log($"PG-Test B{tier} cabin, starboard prize aisle and return passed");
                return;
            }
            // Descend from the waist, pass the shelf to port, climb to the
            // chart table and come back around the other end of the shelf.
            Walk(hold.At(-3.08f));
            foreach(int side in new[]{-1,1})
            {
                Vector3[] route={ new(side*1.73f,hold.Floor,-3.08f),new(side*1.73f,hold.Floor,-5.1f),
                    new(side*1.31f,hold.Floor,-5.1f),new(side*1.31f,hold.Floor,-6.4f),hold.At(-7.16f),
                    hold.At(-10.521f),new(0,-1.26f,-11.94f),new(0,-1.26f,-12.47f),desk };
                if(side>0) System.Array.Reverse(route);
                foreach(var p in route) Walk(p);
            }
            Walk(hold.At(-3.08f));
            Walk(hold.Head);
            foreach(var part in root.GetComponentsInChildren<MeshRenderer>())
                if(part.name=="Fixed fittings" && part.enabled)
                    Verify(part.bounds.size.sqrMagnitude>0,"visible brigantine fittings");
            photo("B3-Door",root.TransformPoint(0,hold.Floor+EyeHeight,-10.12f),root.TransformPoint(0,-.24f,-12.9f));
            photo("B3-Cabin",root.TransformPoint(0,EyeHeight-1.26f,-12.17f),root.TransformPoint(0,-.37f,-14.1f));
            Debug.Log("PG-Test brigantine cabin, both prize aisles, return and obstructions passed");
        }

        static void CheckHomeEdges()
        {
            for(int tier=5;tier<=9;tier++)
            {
                var hull=PirateHull.At(tier);
                // The Gilded Boar carries a cask right beside its landing.
                var from=new Vector3(tier==6 ? 1.84f : 1.24f,0,hull.quarter+.62f);
                CrossLedge(default,hull,from,hull.quarter,hull.QuarterHeight,"P"+tier);
                if(tier!=9) continue;
                var edge=new PirateWalk(hull).Command;
                var middle=new Vector3(1.22f,hull.QuarterHeight,edge+.59f);
                CrossLedge(default,hull,middle,edge,hull.helm.y,"P9 command deck");
            }
            Debug.Log("PG-Test climbs, drops, occupied landings, side rails and both flagship flights passed");
        }

        // During the dedicated-server victory drill the second player gets
        // the inside edge, leaving the captain's plank test undisturbed.
        ulong climber;
        Vector3 priorFeet;
        void StagePeerClimb()
        {
            foreach(var pair in crew)
            {
                if(pair.Key==fight.Captain) continue;
                climber=pair.Key;
                var hand=pair.Value;
                priorFeet=hand.Pose.Feet;
                hand.Health=default;
                hand.Pose.Feet=crossing.Here(new Vector3(1.06f,0,fight.QuarterFoot+.55f));
                return;
            }
        }

        void ObservePeerClimb(ref bool lifted,ref bool climbed,ref bool dropped)
        {
            var span=new BoardingDeck(fight,AuthorityFrame,Range.Brigs[fight.Ship]);
            float t=fight.Clock;
            foreach(var pair in crew)
            {
                if(pair.Key==fight.Captain) continue;
                if(pair.Key==LocalId)
                {
                    // Send the normal movement and jump buttons over the wire.
                    bool up=t>.35f && t<.61f;
                    bool down=t>1.96f && t<2.22f;
                    command.Move=up || down ? Vector2.up : Vector2.zero;
                    if(up || down)
                    {
                        var aim=span.Here(up ? Vector3.back : Vector3.forward)-span.Here(Vector3.zero);
                        command.Yaw=Bearing(aim);
                        command.Buttons|=DeckLayout.Jump;
                    }
                }
                var feet=span.There(pair.Value.Pose.Feet);
                if(!lifted && pair.Key!=LocalId && feet.y>fight.QuarterHeight+.35f && t<1.8f)
                    CrewPlaytest.Picture(view,"PG-Test-Vault",span.Here(new Vector3(-1.62f,2.65f,fight.QuarterFoot+1.75f)),
                        span.Here(new Vector3(1.02f,1.81f,fight.QuarterRim+.3f)),1920);
                lifted|=feet.y>fight.QuarterHeight+.35f && t<1.8f;
                climbed|=lifted && feet.z<fight.QuarterRim && Mathf.Abs(feet.y-fight.QuarterHeight)<.08f;
                dropped|=climbed && feet.z>fight.QuarterFoot && Mathf.Abs(feet.y)<.08f && t<3.8f;
                return;
            }
        }

        // Run inside the existing escort sweep. Hold the sea and the two
        // decks at the instant the plank landed. Give each guard a clear
        // opportunity on their own ship, then let the normal rush play out.
        void CheckSternSights(int code)
        {
            UpdateCrossing();
            CheckAftEdges(code);
            var player=crew[LocalId];
            var crewPose=player.Pose;
            var crewHealth=player.Health;
            var party=(WatchPose[])Watch.Poses.Clone();
            var guards=Range.Watch[fight.Ship];
            var original=(PatrolRange.Watchman[])guards.Clone();
            float began=invasion;
            var sea=AuthorityFrame;
            float now=sea.Time;
            invasion=now-4;
            System.Array.Clear(Watch.Poses,0,party.Length);
            int fromAbove=0;
            void CheckPost(int slot,bool escort)
            {
                ref var guard=ref guards[slot];
                var saved=defence[slot];
                guard.FiredAt=0;
                defence[slot]=new Defender { NearestGap=float.PositiveInfinity };
                player.Health=default;
                player.Pose.Lowered=0;
                var eye=crossing.Here(guard.Feet+Vector3.up*1.43f);
                bool found=false;
                Vector3 line=default;
                // Look down into the waist first. Some posts are screened
                // by other guards or masts, so also check aft approaches.
                var upper=fight.Plan?.quarter;
                for(int row=upper!=null ? -34 : 0;row<(escort ? 19 : 0) && !found;row++)
                for(int file=0;file<31 && !found;file++)
                {
                    var at=guard.Feet+new Vector3((file%2==0 ? 1 : -1)*((file+1)/2)*.48f,0,3.42f+row*.47f);
                    if(row<0)
                    {
                        at.x=(file-15)*.38f;
                        at.y=0;
                        at.z=upper.end+.82f+(row+34)*.52f;
                    }
                    if(fight.Plan==null) at.y=fight.QuarterFloor(at.z);
                    if(!fight.OpenDeck(at)) continue;
                    if(fight.Plan!=null && (!fight.Plan.Floor(at,out var floor) || Mathf.Abs(floor-at.y)>.06f)) continue;
                    player.Pose.Feet=crossing.Here(at);
                    line=player.Pose.Feet+Vector3.up*1.24f-eye;
                    if(!SightBoarder(slot,eye,ref line)) continue;
                    float gap=line.magnitude;
                    if(FirstPirate(sea,eye,line/gap,gap)!=LocalId) continue;
                    var back=player.Pose.Feet+Vector3.up*EyeHeight;
                    var ray=eye-back;
                    var cover=Range.TraceFirearm(back,ray.normalized,sea,Battery,ray.magnitude);
                    if(cover.Surface!=PistolSurface.Air) continue;
                    var hit=Range.FirearmHit(back,ray.normalized,sea,Battery,Item.Musket,false);
                    found=hit.Surface==PistolSurface.Character && guard.Health.HP<original[slot].Health.HP;
                    if(found && at.y<guard.Feet.y-.3f) fromAbove++;
                    original.CopyTo(guards,0);
                    guard.FiredAt=0;
                }
                if(!found && !escort)
                {
                    guards[slot]=original[slot];
                    defence[slot]=saved;
                    return;
                }
                Verify(found,$"two-way fire on {code} from guard {slot} at {guard.Feet:F1}");
                int other=slot==portEscort ? starboardEscort : portEscort;
                guards[other].Feet=crossing.There(eye+.5f*line)-Vector3.up*1.21f;
                Verify(!DefendPost(slot,now-1.1f) && guard.FiredAt==0,"hold fire behind a comrade");
                guards[other]=original[other];
                Verify(DefendPost(slot,now-.65f) && guard.Action==TaskAtSea.Aim && defence[slot].Sight==LocalId,
                    $"take a clear opportunity {code}/{slot} from {guard.Feet:F1} to {player.Pose.Feet:F1} bridged={crossing.Fight.Bridged} away={crossing.Away(player.Pose.Feet)} action={guard.Action} at {defence[slot].Sight}");
                Verify(DefendPost(slot,now-.22f) && guard.FiredAt==0,"commit before firing");
                Verify(DefendPost(slot,now) && guard.FiredAt==now && defence[slot].Empty,"stern fire "+code);
                Verify(DefendPost(slot,now+.51f) && guard.Action==TaskAtSea.LoadMusket,"reload at the post "+code);
                Verify(guard.Feet==original[slot].Feet,"stay with the captain "+code);
                original.CopyTo(guards,0);
                volleyAim[slot]=default;
                defence[slot]=saved;
            }
            CheckPost(portEscort,true);
            CheckPost(starboardEscort,true);
            if(fight.Plan?.quarter!=null)
            {
                // On a deep stern the wheel may be too far behind the
                // rail to sight down into the waist. Check the forward
                // sentries on that same deck as well.
                for(int i=0;i<guards.Length && fromAbove==0;i++)
                    if(!AtStern(i) && OnQuarterdeck(i)) CheckPost(i,false);
            }
            if(fight.Plan==null || fight.Plan.quarter!=null)
                Verify(fromAbove>0,"mutual quarterdeck and waist fire "+code);
            invasion=began;
            player.Pose=crewPose;
            player.Health=crewHealth;
            party.CopyTo(Watch.Poses,0);
            Debug.Log($"PG-Test {code} both escorts held, aimed, fired, reloaded and took return fire, {fromAbove} clear cross-deck exchanges");
        }
    }
}
