using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        static void CheckTimbers(string key)
        {
            var join=DeckJoinery.Get(key);
            var mesh=join==null ? new DeckCarving(key) : new DeckCarving(join,0);
            if(join==null || key=="P1") mesh.ClassicHold();
            Verify(key=="S1" ? mesh.frames==24 : mesh.bunks>0 && mesh.lamps>0,key+" crew spaces");
            Debug.Log($"PG-Test {key} new ribs or sweeps {mesh.frames}, lanterns {mesh.lamps}, hammocks {mesh.bunks}");
            Verify(mesh.openings.Count>0,key+" hull window openings");
            Debug.Log($"PG-Test {key} {mesh.openings.Count} hull windows");
            Verify(mesh.headTriangles>0 && mesh.sternTriangles>0,key+" end carving");
            Debug.Log($"PG-Test {key} bow {mesh.headTriangles} and stern {mesh.sternTriangles} triangles");
            float clearance=mesh.FigureAir();
            if(join==null)
            {
                var exhibit=new DeckCarving(key,true);
                Debug.Log($"PG-Test {key} dock bow rope separation bound {exhibit.FigureAir():F3} m");
            }
            if(key!="S1") // The oared Guardacosta has no bowsprit.
            {
                Debug.Log($"PG-Test {key} bow rope separation bound {clearance:F3} m");
                Verify(float.IsFinite(clearance) && clearance>0,key+" rope crosses figurehead clearance");
            }
            if(join!=null) WindowAccess(key,join,mesh);
            var courses=HullCourses.For(join);
            if(courses!=null)
            {
                int port=0,starboard=0,offset=0,upper=0,before=mesh.indices.Count;
                foreach(var run in courses.runs)
                {
                    if(courses.edges[offset].x<0) port++; else starboard++;
                    if(!run.moulding && courses.edges[offset].y>.20f) upper++;
                    offset+=2*run.count;
                }
                Verify(port==starboard && port>0 && offset==courses.edges.Length,key+" hull station pairs");
                Verify(upper>=4,key+" missing upper side planks");
                mesh.Planking(courses,join);
                Debug.Log($"PG-Test {key} {port} hull runs per side, {(mesh.indices.Count-before)/3} plank and trim triangles");
            }
            var v=mesh.vertices;
            var tri=mesh.indices;
            Verify(mesh.normals.Count==v.Count,key+" timber direction count");
            int curved=0;
            foreach(var n in mesh.normals)
            {
                if(n.a==0) continue;
                float length=new Vector3(n.g-128,n.b-128,n.a-128).magnitude;
                if(n.r!=0 || Mathf.Abs(length-126)>1) Verify(false,key+" invalid carved direction");
                curved++;
            }
            for(int i=0;i<tri.Count;i+=3)
            {
                var a=v[tri[i]].p;
                var b=v[tri[i+1]].p;
                var c=v[tri[i+2]].p;
                float area=Vector3.Cross(b-a,c-a).sqrMagnitude;
                if(!(area>0) || !float.IsFinite(area))
                    Verify(false,$"{key} invalid timber triangle {i/3} at {a:F4}");
            }
            if(join!=null) foreach(var frame in join.Frames)
            {
                if(frame.hatch)
                    Verify(frame.x-frame.Width(join.Tier)*.5f>.75f,"clear companionway "+key);
                if(!frame.hatch && frame.mast>0)
                    Verify(frame.x-.16f>frame.mast,"mast partners "+key);
            }
            Debug.Log($"PG-Test {key} checked {tri.Count/3} timber triangles, {curved} shaded vertices");
        }

        // Walk a fine grid from an entrance we already use in the game.
        // Check every hull light against this connected part of its own
        // floor. A clear patch on the deck directly above must never count.
        static void WindowAccess(string key,DeckJoinery plan,DeckCarving carving)
        {
            var hull=plan.Pirate;
            var navy=plan.Naval;
            var room=plan.Room;
            float level=100;
            var floor=new System.Collections.Generic.List<Vector3>();
            var visited=new System.Collections.Generic.HashSet<Vector2Int>();
            float worst=0;
            foreach(var light in carving.openings)
            {
                var inner=light.centre+light.through;
                float y=hull!=null ? inner.y<0 ? PirateWalk.Hold :
                    plan.Tier<=4 || inner.y>hull.QuarterHeight ? hull.QuarterHeight : 0 :
                    Mathf.Floor(inner.y/2.44f)*2.44f;
                if(!Mathf.Approximately(level,y))
                {
                    level=y;
                    var walk=hull==null ? null : new PirateWalk(hull,y);
                    Vector3 start;
                    if(room!=null && Mathf.Approximately(room.Floor,y))
                        start=new Vector3(0,y,room.Front);
                    else if(hull!=null)
                        start=new Vector3(0,y,hull.quarter-.54f);
                    else if(y<0)
                        start=System.Array.Find(navy.stairs,s=>Mathf.Approximately(s.bottom,y)).Foot;
                    else
                        start=new Vector3(0,0,navy.waist.start+3.25f);

                    bool Stand(Vector3 p)=>walk!=null ?
                        Mathf.Abs(walk.Surface(p)-y)<.02f && walk.ClearOnLevel(p.x,p.z,y) :
                        navy.Floor(p,out float deck) && Mathf.Abs(deck-y)<.02f;
                    floor.Clear();
                    visited.Clear();
                    const float step=.18f;
                    var queue=new System.Collections.Generic.Queue<Vector2Int>();
                    void Visit(Vector2Int cell)
                    {
                        if(!visited.Add(cell)) return;
                        var at=start+new Vector3(cell.x*step,0,cell.y*step);
                        if(at.z>start.z+2 || !Stand(at)) return;
                        queue.Enqueue(cell);
                        floor.Add(at);
                    }
                    Visit(default);
                    while(queue.Count>0)
                    {
                        var at=queue.Dequeue();
                        Visit(at+Vector2Int.left); Visit(at+Vector2Int.right);
                        Visit(at+Vector2Int.down); Visit(at+Vector2Int.up);
                    }
                    Verify(floor.Count>0,$"{key} window approach from {start:F2}");
                }
                float nearest=float.PositiveInfinity;
                inner.y=y;
                foreach(var p in floor) nearest=Mathf.Min(nearest,(p-inner).sqrMagnitude);
                worst=Mathf.Max(worst,Mathf.Sqrt(nearest));
                Verify(nearest<2.5f*2.5f,$"{key} window at {light.centre:F2}, nearest walkable spot on {y:F2} is {Mathf.Sqrt(nearest):F2} m away");
            }
            Debug.Log($"PG-Test {key} connected floor within {worst:F2} m of every window");
        }

        // Run while each ship is fitted in the existing -dockTest -storesTest sweep.
        static void CheckCabin(string key, Transform root, System.Action<string,Vector3,Vector3> photo)
        {
            int tier=key[1]-'0';
            if(tier<3 || key=="B3") return;
            var room=DeckJoinery.Get(key).Room;
            Verify(room!=null && room.Half>room.Door && room.Front>room.Back,"cabin layout "+key);
            // With the sides and stern exposed the only added cover inside
            // this footprint should be furniture, never stored deck gear.
            foreach(var item in StorePlan.Get(key).Items)
                Verify(Mathf.Abs(item.at.y-room.Floor)>.4f || item.at.z>room.Front || item.at.z<room.Back,
                    key+" loose stores inside the cabin");
            bool pirate=key[0]=='P';
            var walk=pirate ? new PirateWalk(PirateHull.At(tier),room.Floor) : null;
            var plan=pirate ? null : WarshipPlan.Get(tier+(key[0]=='S' ? 10 : 0));

            Vector3 At(float x,float z)=>new(x,room.Floor,z);
            bool Clear(Vector3 p)=>pirate ? walk.ClearOnLevel(p.x,p.z,p.y) :
                plan.Floor(p,out float y) && Mathf.Abs(y-p.y)<.01f;
            float wall=(room.Half+room.Door)*.5f;
            Verify(!Clear(At(-wall,room.Front)) && !Clear(At(wall,room.Front)),key+" solid cabin walls");
            Verify(!Clear(room.Desk),key+" solid chart table");

            if(room.Seat!=default) Verify(!Clear(room.Seat),key+" solid chair");
            if(room.CanSleep) Verify(!Clear(room.Berth),key+" solid berth");

            // On the S3 the last step opens straight into the room. Stop at
            // the normal prize pickup position, short of the rack itself.
            float outside=room.Front+.85f, inside=(room.Front+room.Back)*.5f;
            var eye=At(-.36f,room.Front+1.95f)+Vector3.up*EyeHeight;
            if(key=="S3")
            {
                var hold=new PrizeHold(tier,plan);
                outside=hold.Foot;
                inside=hold.Landing.z;
                eye=hold.At(hold.Foot+1.22f)+Vector3.up*EyeHeight;
            }
            else if(pirate && tier<=4)
                eye=At(-.43f,room.Front+1.19f)+Vector3.up*EyeHeight;
            else if(!pirate && tier<=6)
                eye=At(.21f,room.Front+1.33f)+Vector3.up*EyeHeight;

            var feet=At(0,outside);
            Verify(outside>room.Front && inside<room.Front && Clear(feet),key+" cabin approach");
            void WalkTo(float z)
            {
                const float dt=.02f;
                float start=feet.z;
                int ticks=Mathf.CeilToInt(Mathf.Abs(z-start)/(DeckLayout.Speed*dt));
                var stride=Vector3.forward*((z-start)/(ticks*DeckLayout.Speed*dt));
                for(int i=1;i<=ticks;i++)
                {
                    var target=At(0,Mathf.Lerp(start,z,(float)i/ticks));
                    if(pirate) walk.Step(ref feet,stride,0,dt,default);
                    else
                    {
                        feet.z=target.z;
                        Verify(plan.Floor(feet,out float height),$"{key} cabin floor at {feet:F2}");
                        feet.y=height;
                    }
                    Verify((feet-target).sqrMagnitude<.0001f,$"{key} cabin passage {feet:F2} to {target:F2}");
                }
            }
            // Use a player's turn radius for the narrow aisle beside the
            // small companionway. Crew paths allow extra space for a crate.
            void StepTo(Vector3 goal)
            {
                for(int i=0;i<160;i++)
                {
                    var direction=goal-feet;
                    direction.y=0;
                    if(direction.sqrMagnitude<.00001f) break;
                    walk.Step(ref feet,Vector3.ClampMagnitude(direction/(DeckLayout.Speed*.02f),1),0,.02f,default);
                }
                Verify((feet-goal).sqrMagnitude<.0001f,$"{key} hold route to {goal:F2} stopped at {feet:F2}");
            }
            if(room.Hold)
            {
                feet=new Vector3(0,0,-1.435f);
                walk=new PirateWalk(PirateHull.At(tier),0);
                StepTo(At(0,1.96f));
                StepTo(At(-.82f,1.96f));
                StepTo(At(-.82f,outside));
                StepTo(At(0,outside));
            }
            WalkTo(inside);
            if(key is "P9" or "B9" or "S9")
            {
                // The old inset walls closed these lanes on either side of
                // the rug. Check them through the normal movement footprint.
                float lane=key=="P9" ? 2.36f : key=="B9" ? 2.9f : 3.03f;
                Verify(Clear(At(-lane,inside-.69f)) && Clear(At(lane,inside)),key+" full cabin width");
            }
            WalkTo(outside);
            if(room.Hold)
            {
                StepTo(At(-.82f,outside));
                StepTo(At(-.82f,1.96f));
                StepTo(At(0,1.96f));
                StepTo(new Vector3(0,0,-1.435f));
            }
            Debug.Log($"PG-Test {key} cabin entry, return, walls and table passed");

            Vector3 Here(Vector3 p)=>pirate ? p : root.TransformPoint(p);
            photo(key+"-Door",Here(eye),Here(At(0,room.Front)+Vector3.up*1.23f));
            var corner=At(-Mathf.Sign(room.Desk.x)*room.Door*.55f,room.Front-.34f);
            photo(key+"-Cabin",Here(corner+Vector3.up*EyeHeight),Here(room.Desk+Vector3.up*1.02f));
            photo(key+"-Interior",Here(At(0,room.Front-.09f)+Vector3.up*EyeHeight),
                Here(At(0,room.Back)+Vector3.up*1.12f));
            if(room.CanSleep)
                photo(key+"-Berth",Here(At(-room.Door*.52f,room.Front-.25f)+Vector3.up*EyeHeight),
                    Here(room.Berth+Vector3.up*1.01f));
        }
    }
}
