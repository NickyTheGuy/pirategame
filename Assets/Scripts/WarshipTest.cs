using System;
using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        static readonly bool PatrolBoard=HasFlag("-patrolBoard");
        static readonly bool networkTrial=HasFlag("-warshipTest");
        static bool PassingDrill=>!PatrolBoard && HasFlag("-matchBoard") && PatrolChoice>=WarshipPlan.FirstMerchant;
        static int PatrolOutfit=>WarshipPlan.Get(PatrolChoice)?.Outfit ?? PatrolChoice%10;
        static int PatrolChoice
        {
            get
            {
                var args=Environment.GetCommandLineArgs();
                int pos=Array.IndexOf(args,PatrolBoard ? "-patrolBoard" : "-patrolVoyage");
                if(pos<0) return 0;
                var id=pos+1<args.Length ? args[pos+1].ToUpperInvariant() : "";
                int merchant=WarshipPlan.MerchantCode(id);
                if(merchant!=0) return merchant;
                return id.Length==2 && (id[0]=='S'||id[0]=='B') && id[1]>='1' && id[1]<='9'
                    ? (id[0]=='S' ? 10 : 0)+(id[1]-'0') : 14;
            }
        }
        // Exercises with fixed station numbers use the original gunnery range.
        static bool UseWarships=>PatrolChoice!=0 || HasFlag("-warshipTest") ||
            !HasFlag("-classicPatrol") && !HasFlag("-fleetTest") && !HasFlag("-rifleFireTest") &&
            !HasFlag("-broadsideTest") && !HasFlag("-riflemanTest") && !HasFlag("-patrolTest") &&
            !HasFlag("-inventoryTest") && !HasFlag("-brigTest") && !HasFlag("-boardingTest") && !HasFlag("-grappleTest") && !HasFlag("-sailTest") &&
            !HasFlag("-watchDrill") && !HasFlag("-watchFit") && !HasFlag("-mooredDrill");

        void CheckCommission(int slot)
        {
            var ship=Range.Brigs[slot];
            var plan=ship.Plan;
            var line=Range.Watch[slot];
            var grade=ship.ShipTier<=3 ? 1 : ship.ShipTier<=6 ? 2 : 3;
            int[] count=new int[4];
            foreach(var h in line)
            {
                count[(int)h.Role]++;
                Verify(h.Weapon==PatrolRange.Firearm(h.Rifle,grade),"issued gun");
                Verify(!h.Rifle || h.InHand(true)==h.InHand(false),"fixed bayonet");
            }
            Verify(count[0]==1 && count[1]>0 && (count[2]>0 || plan?.Merchant==true && plan.guns.Length==0) && count[3]>0,"all stations");
            if(plan!=null)
            {
                Verify(line.Length==plan.posts.Length && Range.Ships[slot].Probes[0],"watch and timber");
                Verify(Mathf.Abs(Range.Ships[slot].Waterline-plan.water)<.01f,"waterline "+plan.key);
                if(Range.Ships[slot].Rig is { } rig)
                    Verify(rig.HasSailSamples,"sail debris colours "+plan.key);
                foreach(var gun in plan.guns) Verify(line[gun.hand].Role==PatrolRange.WatchRole.Gunner,"assigned broadside");
                var ports=new System.Collections.Generic.HashSet<int>();
                for(int g=PatrolBattery.Start(slot/2);g<PatrolBattery.Start(slot/2+1);g++)
                    for(uint turn=0;turn<plan.guns.Length;turn++)
                        if(Range.NavalPort(g,out int port,turn)) ports.Add(port);
                Verify(ports.Count==plan.guns.Length,"every gun in rotation");
                if(plan.Merchant) return;
                var paths=new BoardingPassage(plan);
                foreach(var s in plan.stairs)
                {
                    Verify(paths.OpensOntoDeck(s.Rim) && paths.OpensOntoDeck(s.Foot),
                        "disconnected stair landing "+plan.key+" "+s.Rim);
                    var middle=Vector3.Lerp(s.Rim,s.Foot,.5f);
                    var rail=middle+Vector3.right*.624f;
                    Verify(!plan.Floor(rail,out float tread) || Mathf.Abs(tread-rail.y)>.34f,
                        "no flank at rail "+plan.key+" "+rail);
                    var under=rail;
                    under.y=s.bottom;
                    Verify(!plan.Floor(under,out float low) || Mathf.Abs(low-under.y)>.34f,
                        "no post through tread "+plan.key+" "+under);
                    if(s.top<=0) foreach(int side in new[]{-1,1})
                    {
                        var end=s.Rim+Vector3.right*(side*.631f)-Vector3.forward*(Mathf.Sign(s.end-s.start)*.273f);
                        Verify(!plan.Floor(end,out float coaming) || Mathf.Abs(coaming-s.top)>.34f,
                            "no boot on coaming "+plan.key+" "+end);
                    }
                    foreach(bool up in new[]{false,true})
                    {
                        var edge=up ? s.Foot : s.Rim;
                        var enter=(up ? s.Rim : s.Foot)-edge;
                        enter.y=0;
                        enter.Normalize();
                        var clear=edge-enter*.45f;
                        Verify(plan.CrossesCompanionway(clear,edge+enter*.19f) &&
                            !plan.CrossesCompanionway(edge,clear),"combat stair lip "+plan.key+" "+edge);
                        var centre=edge+enter*.7f;
                        Verify(plan.CrossesCompanionway(centre-Vector3.right,centre+Vector3.right),
                            "flank cuts through stair "+plan.key+" "+edge);
                    }
                    for(int k=0;k<=25;k++){
                        var at=Vector3.Lerp(s.Rim,s.Foot,k/25f);
                        Verify(plan.Floor(at,out float y) && Mathf.Abs(y-at.y)<.07f,"stair "+plan.key+" "+at);
                    }
                }
            }
            Debug.Log($"PG-Test {ship.Fleet} T{ship.ShipTier} {plan?.title} grade {grade} crew {line.Length} C/W/G/R {string.Join("/",count)}");
        }

        void CheckPlunge(int slot)
        {
            var ship=Range.Brigs[slot];
            var hull=HullWaterline.Patrol(ship);
            for(int i=0;i<=30;i++)
            {
                float t=i/90f;
                float delta=Mathf.Abs(hull.Plunge(t,33)-33*t*t);
                Verify(delta<.000001f,$"early wreck {ship.Code} at {t:F3} changed by {delta:R} m");
            }
            ship.FounderedAt=0;
            ship.WaterLevel=1;
            float end=PatrolBrig.SinkSeconds-.1f;
            Verify(ship.Visible(end) && !ship.Visible(PatrolBrig.SinkSeconds),"wreck lifetime");
            if(ship.Plan==null) return;
            var vertices=Range.Ships[slot].Root.GetComponent<MeshFilter>().sharedMesh.vertices;
            float highest=float.NegativeInfinity;
            for(int side=-1;side<=1;side+=2)
            {
                ship.Heel=side*6;
                var pose=ship.At(end);
                var up=Quaternion.Inverse(pose.rotation)*Vector3.up;
                foreach(var p in vertices) highest=Mathf.Max(highest,pose.position.y+Vector3.Dot(up,p));
            }
            Verify(highest<Ocean.Level-3,"rig below the sea before removal "+ship.Code);
            Debug.Log($"PG-Test wreck {ship.Code} top {Ocean.Level-highest:F2} m below sea");
        }

        void CheckBroadsidePreview(int slot)
        {
            var ship=Range.Brigs[slot];
            var frame=AuthorityFrame;
            var trial=Range.PreviewShot();
            var battery=new GunBattery(Range,ship.ShipTier==1 ? null : PirateHull.At(ship.ShipTier));
            // Compare the shared survey against an independent solution for
            // each gun before the watch moves or fires.
            for(int gun=0;gun<battery.Guns.Length;gun++)
            {
                bool exact=CrewAim.Find(battery,Range,frame,gun,.9f,out var aim);
                bool shared=CrewAim.Find(battery,Range,frame,gun,.9f,out var other,trial:trial);
                Verify(exact==shared && (!exact || aim.Canvas==other.Canvas &&
                    aim.Angles.Equals(other.Angles) && aim.Cost==other.Cost),"gun survey "+ship.Code+" "+gun);
            }
            // Sample through the waist, at the crew and well clear of the hull,
            // including adjacent segments which reuse an endpoint.
            float beam=ship.Plan?.beam ?? 7;
            var watch=Range.Watch[slot];
            for(int i=0;i<24;i++)
            {
                float t=frame.Time+i*.02f;
                var pose=ship.At(t);
                var end=ship.At(t+.02f);
                var post=Range.BodyAt(watch[i%watch.Length]);
                var point=i%3==0 ? post+Vector3.up : new Vector3(i%3==1 ? 0 : 2*beam,
                    (ship.Plan?.water ?? -1.4f)+.2f,i*.37f-4);
                var a=pose.position+pose.rotation*(point+Vector3.right*(beam+1));
                var b=end.position+end.rotation*point;
                bool exact=Range.Sweep(a,b,t,t+.02f,out var hit);
                bool shared=trial.Sweep(a,b,t,t+.02f,out var predicted);
                Verify(exact==shared && (!exact || hit.Kind==predicted.Kind && hit.Index==predicted.Index &&
                    hit.Sailor==predicted.Sailor && hit.Time==predicted.Time && hit.Point.Equals(predicted.Point)),
                    "preview contact "+ship.Code+" "+i);
                float wave=Ocean.Rise(b,t);
                Verify(Ocean.RiseAbove(b,t,wave)==wave && Ocean.RiseAbove(b,t,wave+.01f)<wave+.01f,
                    "wave cutoff "+ship.Code+" "+i);
            }
        }

        // Aim at a real upper plank between two ports. Keep this exercise
        // inside the existing fleet tests, with no live voyage shortcuts.
        Vector3 CheckRail(int slot,int side)
        {
            bool own=slot<0;
            var dir=Vector3.left*side;
            float t=AuthorityFrame.Time;
            var frame=AuthorityFrame;
            if(own) Range.JackalHull.Move(frame,frame,1);
            var pose=own ? new UnityEngine.Pose(frame.Origin,frame.Rotation) : Range.Brigs[slot].At(t);
            bool Solid(Vector3 p,float distance)=>own ?
                Range.JackalHull.HullCover(p,dir,out _,distance) : !Range.ClearDeckShot(slot,p,dir,distance);
            bool Shot(Vector3 start,float distance,out PatrolRange.Contact hit)
            {
                var a=pose.position+pose.rotation*start;
                var b=a+pose.rotation*dir*distance;
                return own ? Range.JackalHull.Sweep(a,b,t,t,out hit) : Range.Sweep(a,b,t,t,out hit);
            }
            string title=own ? "P"+PirateTier : Range.Brigs[slot].Fleet+Range.Brigs[slot].ShipTier;
            foreach(float y in new[]{.79f,.93f,.64f,1.02f,.51f})
                for(int j=0;j<78;j++)
                {
                    float z=(j%2==0 ? 1 : -1)*(j/2)*.134f+.107f;
                    var from=new Vector3(side*14,y,z);
                    if(!Shot(from,13,out var contact) || contact.Kind!=GunCycle.Impact.Wood ||
                        (!own && contact.Index!=slot) || contact.Mark.Normal.x*side<.93f ||
                        Mathf.Abs(contact.Mark.Normal.y)>.27f || contact.Mark.Point.x*side<1.25f) continue;
                    var p=contact.Mark.Point;
                    if(!Solid(p-dir*.46f,.49f)) continue;
                    if(own)
                        Verify(HitHull((ulong)(62301+side),p,1,0,2,contact.Mark.Normal),"mark rail "+title);
                    else Range.Apply(contact,0,1);
                    Verify(!Solid(p-dir*.46f,.59f),"ray through rail "+title+" "+p);
                    Verify(!Shot(p-dir*.46f,.51f,out _),"round through rail "+title+" "+p);
                    Debug.Log($"PG-Test {title} side {side} ray and round through {p}");
                    return p;
                }
            Verify(false,"upper plank "+title);
            return default;
        }

        void StageTimber()
        {
            // The second sailor joins after the first cut has left the
            // five recent marks. Both should see and shoot through it.
            const int slot=5;
            var p=CheckRail(slot,-1);
            for(int j=0;j<7;j++)
            {
                var at=new Vector3(p.x,-.77f,j-3);
                Range.Apply(new PatrolRange.Contact{Index=slot,Time=AuthorityFrame.Time,
                    Kind=GunCycle.Impact.Wood,Point=Vector3.up*3,
                    Mark=new PatrolBrig.Mark{Point=at,Normal=Vector3.left}},0,1);
            }
            Verify(Range.Timber(slot).Cuts.Count==8,"initial structural marks");
        }

        // Sweep real fitted planking close to the travelling wave. Follow
        // the same short line again. A fitting can sit directly behind a
        // board, so also find a lane with open space behind the timber.
        Vector3 CheckCriticalTimber(int slot)
        {
            float time=AuthorityFrame.Time;
            var ship=Range.Brigs[slot];
            var pose=ship.At(time);
            Vector3 World(Vector3 p)=>pose.position+pose.rotation*p;
            var inward=pose.rotation*Vector3.left;
            // When a whole row meets gun ports or fittings at this roll,
            // probe the adjacent boards within the same critical band.
            foreach(float height in new[]{.09f,-.23f,.27f})
            for(int j=0;j<(ship.Plan.Merchant ? 64 : 28);j++)
            {
                // A full row of dunnage can back the entire central bay.
                float z=ship.Plan.Merchant ? (j-31.5f)*ship.Plan.length*.011f : j*.25f-3.25f;
                var start=World(new Vector3(ship.Plan.beam*.5f+1.4f,ship.Plan.water,z));
                start.y=Ocean.Level+Ocean.Rise(start+inward*1.4f,time)+height;
                if(!Range.Sweep(start,start+inward*4,time,time,out var hit) ||
                    hit.Index!=slot || hit.Kind!=GunCycle.Impact.Wood) continue;
                float power=-Vector3.Dot(hit.Normal,inward)*.96f;
                if(Mathf.Abs(hit.AboveSea)>HullDamage.CriticalBand || power<HullDamage.CriticalPower) continue;
                var p=hit.Mark.Point;
                var from=p+Vector3.right*.39f;
                if(Range.ClearDeckShot(slot,from,Vector3.left,.50f)) continue;
                var hull=Range.Timber(slot);
                if(hull.Cuts.Exists(c=>c.Critical && Mathf.Abs(c.Z-p.z)<.4f &&
                    Mathf.Abs(c.Y-p.y)<.28f)) continue;
                int before=hull.Cuts.Count;
                Range.Apply(hit,power);
                Verify(hull.Cuts.Count==before+1 && hull.Cuts[before].Critical &&
                    hull.Cuts[before].Open,"fitted critical breach "+ship.Plan.key);
                bool clear=Range.ClearDeckShot(slot,from,Vector3.left,.50f);
                bool stopped=Range.Sweep(World(from),World(from)+inward*.50f,time,time,out var next);
                if(!clear || stopped)
                {
                    // A ball has a wider path than a ray. Both must get past
                    // the original face, even if only the ball clips a fitting.
                    Verify(clear || Range.SparSurface(slot,from,Vector3.left,out var fitting) &&
                        fitting.point.x<p.x,"ray stopped at broken timber "+ship.Plan.key);
                    Verify(!stopped || next.Index==slot && next.Kind==GunCycle.Impact.Spar &&
                        next.Mark.Point.x<p.x,"ball stopped at broken timber "+ship.Plan.key);
                    Debug.Log($"PG-Test fitting behind critical timber {ship.Plan.key} at {p:F3}");
                    j+=2; // sample a fresh plank beyond this opening
                    continue;
                }
                Debug.Log($"PG-Test critical timber {ship.Plan.key} at {p:F3}, wave {hit.AboveSea:F3}, power {power:F3}");
                return p;
            }
            Verify(false,"waterline lane "+ship.Plan.key);
            return default;
        }

        void TestTimber(int slot)
        {
            var ship=Range.Brigs[slot];
            var plan=ship.Plan;
            if(plan==null) return;
            float time=AuthorityFrame.Time;
            var pose=ship.At(time);
            for(int side=-1;side<=1;side+=2)
            {
                if(plan.code is 11 or 12 or 13)
                {
                    Vector3 across=Vector3.left*side;
                    bool Gate(float z)=>Range.ClearDeckShot(slot,
                        new Vector3(side*(plan.beam*.5f+.64f),.43f,plan.gate+z),across,1.11f);
                    Verify(Gate(0) && Gate(.7f) && Gate(-.7f) && !Gate(.88f) && !Gate(-.88f),
                        "gate and jambs "+plan.key+" side "+side);
                }
                bool wood=false;
                for(int i=-3;i<=3 && !wood;i++)
                {
                    var centre=pose.position+pose.rotation*new Vector3(0,plan.water+.06f,i);
                    var from=centre+pose.rotation*Vector3.right*(side*(plan.beam/2+2));
                    wood=Range.Sweep(from,centre,time,time,out var hit) && hit.Index==slot && hit.Kind==GunCycle.Impact.Wood;
                }
                Verify(wood,"ball on timber "+plan.key+" side "+side);
            }
        }

        // Fire across a short section of a real sheet. Check both cannon
        // and pistol clearance on the first tear, then restore the cloth.
        void TestSheet(int slot,bool fore)
        {
            for(int panel=0;panel<Range.JackalHull.Panels;panel++)
                if(Outfit.Plan.Group(panel)==(fore ? 1 : 0) && Range.JackalHull.Fitted(panel))
                {
                    TestSheet(slot,panel);
                    return;
                }
            Verify(false,"fitted sheet");
        }

        void TestSheet(int slot,int panel)
        {
            bool own=slot<0;
            var face=own ? Range.JackalHull.Panel(panel).Item1 : null;
            var mesh=own ? face.sharedMesh : Range.Ships[slot].Probes[2+panel];
            var vertices=mesh.vertices;
            if(own)
                for(int i=0;i<vertices.Length;i++) vertices[i]=face.transform.TransformPoint(vertices[i]);
            var triangles=mesh.triangles;
            var frame=AuthorityFrame;
            float now=frame.Time;
            var pose=own ? default : Range.Brigs[slot].At(now);
            string label=(own ? "P"+PirateTier : Range.Brigs[slot].Plan.key)+" sail "+panel;
            for(int i=0;i<triangles.Length;i+=15)
            {
                var a=vertices[triangles[i]];
                var b=vertices[triangles[i+1]];
                var c=vertices[triangles[i+2]];
                var centre=(a+b+c)/3;
                var normal=Vector3.Cross(b-a,c-a).normalized*.45f;
                var from=centre+normal;
                var to=centre-normal;
                bool Hit(out PatrolRange.Contact hit) => (own ?
                    Range.JackalHull.Sweep(frame.ToWorld(from),frame.ToWorld(to),now,now,out hit) :
                    Range.Sweep(pose.position+pose.rotation*from,pose.position+pose.rotation*to,now,now,out hit)
                        && hit.Index==slot) && hit.Kind==GunCycle.Impact.Canvas && hit.Panel==panel;
                bool Open() => own ? !Range.JackalHull.HullCover(from,-normal.normalized,out _,.9f) :
                    Range.ClearDeckShot(slot,from,-normal.normalized,.9f);
                if(!Hit(out var contact) || Open()) continue;
                if(!own)
                {
                    // Some panels are furled against a yard. Choose an open
                    // line through the sheet, clear of the spar behind it.
                    var missing=new PatrolBrig.Sail();
                    for(int k=0;k<4;k++) missing.Tear(1);
                    Range.Brigs[slot].SetCloth(panel,missing);
                    Range.Sync(slot);
                    bool clear=Open();
                    Range.Brigs[slot].SetCloth(panel,default);
                    Range.Sync(slot);
                    if(!clear) continue;
                }
                if(own)
                {
                    float drive=Outfit.Drive;
                    Range.JackalHull.Tear(contact);
                    Verify(Outfit.Drive<drive && Range.JackalHull.Damaged,"torn "+label);
                }
                else
                {
                    Range.Apply(contact);
                    var sail=Range.Brigs[slot].Cloth(panel);
                    Verify(sail.Hits==1 && Vector3.Distance(TornCanvas.Point(sail.Wound(0)),
                        contact.Mark.Point)<.056f,"packed "+label);
                }
                bool struck=Hit(out var again);
                Verify(!struck,"cannon through first rip "+label+" "+contact.Mark.Point+" vs "+again.Mark.Point);
                Verify(Open(),"pistol through first rip "+label+" at "+contact.Mark.Point);
                if(own) Range.JackalHull.Repair(Chest,true,4.1f);
                else
                {
                    for(int n=1;n<4;n++) Range.Apply(contact);
                    var ship=Range.Brigs[slot];
                    Verify(ship.Cloth(panel).Health==0 && !Hit(out _),"no invisible "+label);
                    Verify(Range.SailsDown(slot)==(ship.SailCount==1) && Mathf.Approximately(ship.SpeedScale,1-1f/ship.SailCount),
                        "lost only "+label);
                    for(int p=0;p<ship.SailCount;p++)
                        if(p!=panel) Verify(ship.Cloth(p).Health==100,"independent "+label+" and "+p);
                    Range.MendSails(slot,now+185,4);
                    Verify(Range.Brigs[slot].Cloth(panel).Health==100,"mended "+label);
                }
                Verify(Hit(out _) && !Open(),"restored "+label);
                return;
            }
            Verify(false,"find "+label);
        }

        void TestWarshipFire(int code,bool dismasted=false)
        {
            int slot=PatrolRange.Berth(code);
            var ship=new Sailing();
            ship.Ship.Position=new Vector2(0,210);
            Range.Reset();
            Range.Deploy(code);
            Enemy=new PatrolBattery();
            Hull=new HullDamage();
            ref var brig=ref Range.Brigs[1];
            // A merchant is already moving when surprised. Let it cross
            // the beam while the ordinary port gun crew runs out its piece.
            float run=code>=WarshipPlan.FirstMerchant ? 11 : 0;
            brig.Position=ship.Ship.Position+new Vector2(38,58*(slot/2)-run);
            brig.Heading=0;
            Range.LineUp();
            if(code>=WarshipPlan.FirstMerchant) Range.AlarmTrader(slot,ship.Ship.Seconds);
            if(dismasted)
            {
                for(int j=0;j<3;j++)
                {
                    for(int hit=0;hit<4;hit++) StrikeEnemyMast(slot,j);
                }
                Verify(Range.SailsDown(slot) && !Range.Engaged && Range.EngagedAt(slot),"independent defence");
            }
            int shots=0;
            for(int i=0;i<450 && shots==0;i++)
            {
                var before=new Ocean.Frame(ship.Ship);
                ship.Step(.02f,0);
                Range.Step(ref ship.Ship,.02f,Enemy);
                Enemy.Step(this,before,new Ocean.Frame(ship.Ship),ship.Ship.Canvas,.02f);
                for(int g=PatrolBattery.Start(slot/2);g<PatrolBattery.Start(slot/2+1);g++) shots+=(int)Enemy.Guns[g].Shot;
            }
            Verify(shots>0,"live broadside "+code);
            Debug.Log("PG-Test live broadside "+Range.Brigs[slot].Plan.key+(dismasted ? " without masts" : ""));
        }

        static void CheckRigPacket(PatrolBrig ship)
        {
            using var writer=new Unity.Netcode.FastBufferWriter(ship.SnapshotBytes,Unity.Collections.Allocator.Temp);
            ship.WriteSnapshot(writer);
            using var reader=new Unity.Netcode.FastBufferReader(writer,Unity.Collections.Allocator.Temp);
            Verify(PatrolBrig.ReadSnapshot(reader,out var copy) && writer.Length==ship.SnapshotBytes &&
                reader.Position==writer.Length && copy.Code==ship.Code && copy.Masts.Matches(ship.Masts) &&
                copy.Fleeing==ship.Fleeing && copy.Position==ship.Position,"fleet snapshot "+ship.Code);
            for(int i=0;i<ship.SailCount;i++)
                Verify(copy.Cloth(i).Matches(ship.Cloth(i)),"fleet snapshot sail "+i);
        }

        IEnumerator WarshipTest()
        {
            helmTest=true;
            yield return new WaitForSeconds(1);
            if(solo && HasFlag("-merchantTest"))
            {
                yield return MerchantTrial();
                Application.Quit();
                yield break;
            }
            if(!solo)
            {
                float until=Time.realtimeSinceStartup+60;
                while((!WatchReady(5) || !WatchReady(3) || Range.Brigs[5].Plan==null) && Time.realtimeSinceStartup<until) yield return null;
                Verify(Range.Brigs[5].Plan!=null,"commission snapshot");
                while(Range.Timber(5).Cuts.Count<8 && Time.realtimeSinceStartup<until) yield return null;
                Verify(Range.Timber(5).Cuts.Count>=8,"late structural history");
                var rail=Range.Timber(5).Cuts[0];
                var from=new Vector3(rail.X-.46f,rail.Y,rail.Z);
                Verify(Range.ClearDeckShot(5,from,Vector3.right,.59f),"shared opening");
                Debug.Log("PG-Test eight structural marks and clear rail on "+LocalId);
                var start=Range.Brigs[5].Position;
                yield return new WaitForSeconds(4);
                for(int slot=1;slot<6;slot+=2) CheckCommission(slot);
                Verify(Vector2.Distance(start,Range.Brigs[5].Position)>1,"moving fleet");
                command.Yaw=36;
                bool volley=false,blade=false;
                until=Time.realtimeSinceStartup+100;
                while(Time.realtimeSinceStartup<until && !(volley && blade))
                {
                    yield return new WaitForEndOfFrame();
                    if(!fight.Bridged || fight.Ship!=1 || Range.Brigs[1].Code!=12) continue;
                    Verify(Range.SailsDown(1) && Range.Brigs[1].SailCount==4,"replicated S2 with all sails down");
                    for(int j=0;j<Range.Watch[1].Length;j++)
                    {
                        var h=Range.Watch[1][j];
                        var actor=GetComponent<GunView>().WatchModel(1,j);
                        if(actor==null) continue;
                        volley|=h.FiredAt>0;
                        blade|=actor.BladeDrawn && actor.Kit.Held && actor.Kit.Held.combatGrade=="Service";
                    }
                }
                Verify(volley && blade,"live volley and Service melee");
                view.Capture("PG-Test-Convoy",1280);
                Debug.Log("PG-Test network warships passed on "+LocalId);
            }
            else
            {
                for(int f=0;f<2;f++) for(int tier=1;tier<=9;tier++)
                {
                    int id=10*f+tier,slot=PatrolRange.Berth(id);
                    Range.Deploy(id,true);
                    CheckCommission(slot);
                    CheckRigPacket(Range.Brigs[slot]);
                    CheckPlunge(slot);
                    CheckGunMotion(slot);
                    TestTimber(slot);
                    CheckBroadsidePreview(slot);
                    int sails=0;
                    for(int p=0;p<Range.Brigs[slot].SailCount;p++) if(Range.WorkingSail(slot,p)) sails++;
                    if(Range.Brigs[slot].Plan==null) Verify(sails==4,"classic sail count "+id);
                    else
                    {
                        Verify(sails==Range.Ships[slot].Probes.Length-2 && sails>=2,"working sail count "+id);
                        for(int p=0;p<sails;p++) TestSheet(slot,p);
                    }
                    StrikeSails(slot);
                    CheckRigPacket(Range.Brigs[slot]);
                    bool allowed=Boarding.Find(sailing.Ship,Range,out var test);
                    Verify(allowed==(tier<=2) && (!allowed || test.Ship==slot),"Jackal tier limit "+id);
                    if(!allowed)
                    {
                        var eligible=new BoardingRoutes(PirateHull.At(tier-1));
                        Verify(Boarding.Find(sailing.Ship,Range,out test,eligible) && test.Ship==slot,"one tier up "+id);
                    }
                    // Exercise the legacy single-plank geometry on every model as well.
                    test.Alongside(Range.Brigs[slot],out var centre,out var heading);
                    var state=sailing.Ship;
                    state.Position=centre; state.Heading=heading;
                    test.Bridged=true;
                    var span=new BoardingDeck(test,new Ocean.Frame(state),Range.Brigs[slot]);
                    for(int i=0;i<=25;i++){
                        var point=span.Plank(i/25f);
                        Verify(span.Floor(point,out float y) && Mathf.Abs(y-point.y)<.29f,"bridge "+id+" "+point);
                    }
                    Verify(test.OpenDeck(test.Entry),"entry "+id);
                    if(test.Plan!=null)
                    {
                        var routes=new BoardingRoutes(PirateHull.At(9));
                        for(int side=-1;side<=1;side+=2)
                        for(int ahead=-1;ahead<=1;ahead+=2)
                        {
                            var order=test;
                            order.Side=side;
                            order.Ahead=ahead;
                            float previous=0;
                            for(int lane=0;lane<routes.Paths.Length;lane++)
                            {
                                var entry=routes.Entry(order,lane);
                                Verify(order.OpenDeck(entry) && (lane==0 || (entry.z-previous)*ahead>Boarding.HalfWidth*2),
                                    $"clear landing {id} side {side} lane {lane} at {entry}");
                                previous=entry.z;
                            }
                        }
                    }
                    var motion=new DeckLayout.Motion {Crossing=span};
                    var feet=new Vector3(1.3f,0,Boarding.Lane);
                    for(int step=0;step<220 && feet.x<span.End.x+.62f;step++)
                        motion.Step(ref feet,Vector3.right,0,.02f);
                    Verify(feet.x>span.End.x+.35f,"walk the plank "+id+" at "+feet+" end "+span.End);
                    for(int step=0;step<220 && feet.x>1.4f;step++)
                        motion.Step(ref feet,Vector3.left,0,.02f);
                    Verify(feet.x<1.6f,"return crossing "+id+" at "+feet);
                    yield return new WaitForEndOfFrame();
                    if(id==19) PhotographGun(slot);
                    var guns=GetComponent<GunView>();
                    for(int j=0;j<Range.Watch[slot].Length;j++)
                    {
                        var model=guns.WatchModel(slot,j);
                        if(model==null) continue;
                        var kit=model.Kit;
                        var ship=Range.Brigs[slot];
                        string grade=ship.Grade==1?"Service":ship.Grade==2?"Fine":"Officer";
                        Verify(kit.Current.fleet==ship.Fleet && kit.Current.tier==ship.Grade &&
                            kit.Weapon(false).combatGrade==grade && kit.Weapon(true).combatGrade==grade,"visible grade");
                    }
                    CheckRail(slot,-1);
                    CheckRail(slot,1);
                    if(Range.Brigs[slot].Plan!=null)
                    {
                        var p=CheckCriticalTimber(slot);
                        if(id==4 || id==19)
                        {
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            SailPlaytest.Picture(this,view,"CriticalTimber"+id,
                                p+new Vector3(4,1.1f,-.87f),p,33,null,slot);
                        }
                    }
                    int poles=FleetSpars.On(FleetWater.Navy(Range.Brigs[slot])).Length;
                    for(int j=0;j<poles;j++)
                    {
                        for(int hit=0;hit<4;hit++) StrikeEnemyMast(slot,j);
                        Verify(Range.Brigs[slot].SpeedScale==0,"no drive from torn sails "+id);
                    }
                }
                // Photograph a fresh rig with its sails still set. Keep this
                // wait out of the wave-sensitive waterline checks above.
                if(view)
                {
                    Range.Reset();
                    Range.Deploy(4,true);
                    // Clear the Jackal's rig from the far side of the frame.
                    Range.Brigs[1].Position+=Vector2.up*71;
                    Range.LineUp();
                    int slot=PatrolRange.Berth(4);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    for(int j=0;j<3;j++)
                    {
                        for(int hit=0;hit<4;hit++) StrikeEnemyMast(slot,j);
                        Verify(Range.SailsDown(slot)==(j==2),"independent B4 masts");
                    }
                    yield return new WaitForEndOfFrame();
                    float began=Sea.Time;
                    while(Sea.Time<began+1.12f) yield return null;
                    yield return new WaitForEndOfFrame();
                    SailPlaytest.Picture(this,view,"PG-Test-B4Snap",new(-4,6,-4),new(0,4.4f,-11.3f),38,null,slot);
                    while(Sea.Time<began+3.6f) yield return null;
                    yield return new WaitForEndOfFrame();
                    SailPlaytest.Picture(this,view,"PG-Test-B4Down",new(32,13,22),new(0,3,0),42,null,slot);
                    SailPlaytest.Picture(this,view,"PG-Test-B4Oak",new(-1.5f,5.9f,-9.7f),new(0,4.50f,-11.35f),42,null,slot);
                    SailPlaytest.Picture(this,view,"PG-Test-B4Stump",new(-4,6,-4),new(0,4.1f,-11.3f),38,null,slot);
                }
                TestWarshipFire(14);
                TestWarshipFire(7);
                TestWarshipFire(19);
                TestWarshipFire(14,true);
                Debug.Log("PG-Test warships passed on both fleets T1–9");
            }
            Application.Quit();
        }

        IEnumerator RaidTest()
        {
            helmTest=true;
            int i=PatrolRange.Berth(PatrolChoice);
            yield return new WaitForSeconds(1.2f);
            CheckCommission(i);
            view.Capture("PG-Test-Alongside",1600);
            bool clip=HasFlag("-boardingClip");
            if(clip)
            {
                Time.captureFramerate=24;
                System.IO.Directory.CreateDirectory("Builds/Film");
                GetComponent<GunView>().HideSightForCapture();
            }
            using var mix=clip ? new CannonPlaytest.Mix("Boarding") : null;
            int frame=0;
            Verify(ApplyGrapple(LocalId,false) && fight.Ship==i,"selected patrol");
            int lanes=gangways?.Paths.Length ?? 1;
            var span=new BoardingDeck(fight,Sea,Range.Brigs[i],gangways);
            var aim=(span.Near(0)+span.Far(lanes-1))*.5f-Vector3.right;
            float height=Mathf.Max(7+lanes,Mathf.Abs(span.Far(0).x-span.Near(0).x)+7);
            float stop=AuthorityFrame.Time+45;
            var last=Boarding.Phase.Free;
            bool landed=false,shots=false,cut=false;
            float since=0;
            while(AuthorityFrame.Time<stop)
            {
                yield return new WaitForEndOfFrame();
                if(clip)
                {
                    bool record=!fight.Bridged || fight.Clock<4.4f;
                    mix.Render(record);
                    if(record) CrewPlaytest.Picture(view,$"Film/Frame{frame++:0000}",
                        aim+new Vector3(-.6f,height,-1.4f),aim,1920);
                }
                if(last!=fight.Stage)
                {
                    last=fight.Stage;
                    Debug.Log("PG-Test boarding "+last+" at "+AuthorityFrame.Time);
                    if(last==Boarding.Phase.Lay) view.Capture("PG-Test-Hooks",1600);
                }
                if(!fight.Bridged) continue;
                if(since==0){since=AuthorityFrame.Time;view.Capture("PG-Test-Plank",1600);}
                foreach(var h in Range.Watch[i]){
                    shots|=h.FiredAt>since;
                    cut|=!h.Rifle && Stack.IsCutlass(h.InHand(true));
                }
                if(!landed && System.Array.Exists(advance,t=>t>=1))
                {
                    landed=true;view.Capture("PG-Test-Crossing",1600);
                }
                if(AuthorityFrame.Time-since>7 || fight.Finished) break;
            }
            Debug.Log($"PG-Test ashore {System.Array.FindAll(advance,t=>t>=1).Length} shots {shots} melee {cut}");
            Verify(landed && shots,"board and engage");
            view.Capture("PG-Test-Fight",1600);
            var pos=eyes.transform.position;
            var look=eyes.transform.rotation;
            eyes.transform.position=crossing.Plank(.9f,(gangways?.Paths.Length ?? 1)/2)+Vector3.up*1.6f;
            eyes.transform.rotation=Quaternion.LookRotation(crossing.Here(fight.Entry+Vector3.up*1.18f)-eyes.transform.position);
            view.Capture("PG-Test-Deck",1600);
            eyes.transform.SetPositionAndRotation(pos,look);
            Debug.Log("PG-Test patrol boarding passed");
            Application.Quit();
        }
    }
}
