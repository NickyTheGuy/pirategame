using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using PirateGame.Shipwright;
using UnityEngine;
using Phase=PirateGame.Boarding.Phase;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // The starter case draws a classical prize. For the larger hull use
        // the FleetBoardTest muster, working ramps, hold and actual crew
        // navigation. Only the end of combat is staged in either case.
        IEnumerator FilmCommission(int tier)
        {
            Verify(tier>=2 && tier<=9,"delivery hull");
            Range.Reset();
            Enemy=new Gunnery.PatrolBattery();
            sailing.Ship=default;
            var me=crew[LocalId];
            ChangeSoloShip(tier,me);
            int ship=2*((tier-2)%3);
            int side=tier%2==0 ? -1 : 1;
            Range.Brigs[ship].Position=new Vector2(side*14,0);
            Range.Brigs[ship].Heading=tier%3==0 ? 180 : 0;
            StrikeSails(ship);
            for(int i=0;i<gangways.Hands;i++)
                Verify(Hands.Hire(Hands.Offers[0]),"delivery crew");
            Watch.Sync(Hands,Battery,Hull);
            var end=new WaitForEndOfFrame();
            for(int i=0;i<24;i++) yield return end;
            if(HasFlag("-voyageHullStudy")) FilmRoomMesh();
            Debug.Log($"PG-Test T{tier} delivery muster, captain {me.Pose.Feet:F3}, rack {cargo.Shelf:F3}, hires {Living()}");
            Verify(ApplyGrapple(LocalId,false) && fight.Ship==ship,"full delivery complement");
            for(int n=0;n<2400 && fight.Active && fight.Stage!=Phase.Storm;n++) yield return end;
            Verify(fight.Stage==Phase.Storm && fight.Bridged,"delivery boarding");
            var defenders=Range.Watch[ship];
            for(int i=0;i<defenders.Length;i++) defenders[i].Health.Damage(100);
            Debug.Log($"PG-Test staged delivery after T{tier} muster, {defenders.Length} defeated guards");
        }

        // The main hull is decoded offline from the fitted Dock/P*.bytes.
        // Furnishings are instantiated independently. Keep their actual
        // bounds, and fitted faces wherever Unity retains readable meshes.
        void FilmRoomMesh()
        {
            using var csv=new StreamWriter("PG-Test-fittings.csv");
            using var bin=new BinaryWriter(File.Create("PG-Test-fittings.bin"));
            csv.WriteLine("piece,path,source,vertices,faces,minX,minY,minZ,maxX,maxY,maxZ");
            var ship=view.FittedModel.Root;
            int count=0;
            void Point(Vector3 p) { bin.Write(p.x); bin.Write(p.y); bin.Write(p.z); }
            foreach(var filter in ship.GetComponentsInChildren<MeshFilter>())
            {
                var t=filter.transform;
                var part=filter.GetComponent<Renderer>();
                var mesh=filter.sharedMesh;
                if(t==ship || !part || !part.enabled || !mesh || part.bounds.min.y>-.3f) continue;
                string path=t.name;
                for(var p=t.parent;p && p!=ship;p=p.parent) path=p.name+"/"+path;
                var lo=part.bounds.min;
                var hi=part.bounds.max;
                bool actual=mesh.isReadable;
                int vertices=0,faces=0;
                if(actual)
                {
                    var indices=mesh.triangles;
                    vertices=mesh.vertexCount;
                    faces=indices.Length/3;
                    foreach(var point in mesh.vertices) Point(t.TransformPoint(point));
                    foreach(int index in indices) bin.Write(index);
                }
                csv.Write(System.FormattableString.Invariant($"{count++},{path.Replace(',',' ')},{(actual ? "mesh" : "bounds")},{vertices},{faces}"));
                csv.WriteLine(System.FormattableString.Invariant($",{lo.x:F6},{lo.y:F6},{lo.z:F6},{hi.x:F6},{hi.y:F6},{hi.z:F6}"));
            }
            Debug.Log($"PG-Test surveyed {count} fitted parts");
        }

        // Reverse and forward views use the same rack transform as the
        // delivered parcel. This is only the secondary replay camera.
        bool FilmShelfView()
        {
            if(!HasFlag("-voyageAtShelf") || !homeShelf) return false;
            var offset=filmReverse ? new Vector3(-1.84f,1.28f,1.63f) : new Vector3(1.86f,1.33f,1.62f);
            var at=homeShelf.TransformPoint(new Vector3(0,.81f,.57f));
            if(filmBroadside)
            {
                offset=new Vector3(-.30f,1.92f,2.65f);
                at=homeShelf.TransformPoint(new Vector3(.19f,.77f,.89f));
            }
            var from=homeShelf.TransformPoint(offset);
            eyes.transform.SetPositionAndRotation(from,Quaternion.LookRotation(at-from));
            eyes.fieldOfView=filmBroadside ? 74 : 65;
            return true;
        }

        // Establish the first chosen delivery while the normal game runs,
        // then retain the approach down the stair, release and return.
        // This short shot is independent of the complete six-load test.
        IEnumerator FilmRackPass(FilmFrames shoot,int delivery)
        {
            var end=new WaitForEndOfFrame();
            int Count()
            {
                int count=0;
                foreach(var item in cargo.Items)
                    if(item.Data.Place==Stowage.Rack) count++;
                return count;
            }
            int Nearby()
            {
                if(Count()<delivery-1) return -1;
                for(int i=0;i<Watch.Poses.Length;i++)
                {
                    if(cargo.Load(CrewWatch.Id(i))==null || advance[i]>0) continue;
                    var p=Watch.Poses[i].Feet;
                    if(p.y<-.83f && (p-cargo.Shelf).sqrMagnitude<19) return i;
                }
                return -1;
            }
            for(int f=0;f<7800 && Nearby()<0;f++) yield return end;
            int carrier=Nearby();
            Verify(carrier>=0,"carrier came down to the receiving shelf");
            int first=Count(),frame=-1,reached=-1;
            Debug.Log($"PG-Test receiving shelf T{PirateTier} starts with {first}, following C{carrier}");
            yield return shoot(800,f=>
            {
                frame=f;
                if(Count()>first && reached<0) reached=f;
                FilmLook(cargo.Shelf+Vector3.up*.86f);
            },0,()=>reached>=0 && frame>reached+270);
            Debug.Log($"PG-Test receiving shelf released {reached}, after {frame+1} frames, rack {Count()}");
            Verify(reached>=0,"first selected delivery stowed");
        }

#if !PG_TEST_PRE_VOYAGE
        sealed partial class FilmSpace
        {
            StreamWriter rack,lifts;
            readonly Dictionary<int,ulong> carriedBy=new();

            // Measurements remain in the visible receiving rack's frame,
            // also while the parcel is on the other moving deck. Keep the
            // former carrier through release and return to station.
            void ObserveRack(int frame)
            {
                if(deck.cargo.Items.Count==0) return;
                for(int i=0;i<deck.Watch.Poses.Length;i++)
                {
                    if(deck.Watch.Poses[i].Recruit==0) continue;
                    var body=deck.displayHands?.Body(i)?.Wardrobe?.Motion;
                    if(body) body.FilmLift(ref lifts,deck.parcels,frame,"C"+i);
                }
                foreach(var player in deck.crew)
                {
                    var body=player.Value.Figure?.Rig?.Wardrobe?.Motion;
                    if(body) body.FilmLift(ref lifts,deck.parcels,frame,"P"+player.Key);
                }
                if(!deck.homeShelf || !deck.homeShelf.gameObject.activeSelf) return;
                if(rack==null)
                {
                    rack=new StreamWriter("PG-Test-rack.csv");
                    rack.WriteLine("frame,tier,id,location,slot,lastCarrier,shown,shelfX,shelfY,shelfZ,baseX,baseY,baseZ,"+
                        "frontX,frontY,frontZ,berthX,berthY,berthZ,deltaX,deltaY,deltaZ,actor,feetX,feetY,feetZ,"+
                        "rootX,rootY,rootZ,facingX,facingY,facingZ,travel,goal,pause");
                }
                var shelf=deck.homeShelf;
                string Position(Vector3 point)=>XYZ(shelf.InverseTransformPoint(point));
                string Direction(Vector3 vector)=>XYZ(shelf.InverseTransformDirection(vector));
                foreach(var item in deck.cargo.Items)
                {
                    var b=item.Data;
                    if(!deck.parcels.TryGetValue(b.Id,out var prop) || !prop) continue;
                    if(item.Held) carriedBy[b.Id]=b.Carrier;
                    carriedBy.TryGetValue(b.Id,out var last);
                    string name=last==0 ? "" : deck.RoutePirate(last);
                    rack.Write($"{frame},{deck.PirateTier},{b.Id},{b.Place},{b.Slot},{last},{(prop.gameObject.activeInHierarchy ? 1 : 0)}");
                    rack.Write(XYZ(shelf.position)+Position(prop.position)+Direction(prop.forward));
                    if(b.Slot>=0 && b.Slot<deck.cargo.RackSlots)
                    {
                        var berth=deck.cargo.Berth(b.Slot);
                        rack.Write(Position(berth)+XYZ(shelf.InverseTransformVector(prop.position-berth)));
                    }
                    else rack.Write(",,,,,,");
                    rack.Write(","+name);
                    int i=name.StartsWith("C",StringComparison.Ordinal) ? CrewWatch.Berth(last) : -1;
                    if(i>=0 && i<deck.Watch.Poses.Length)
                    {
                        var rig=deck.displayHands?.Body(i);
                        rack.Write(Position(deck.Watch.Poses[i].Feet));
                        rack.Write(rig!=null && rig.Root ? Position(rig.Root.position)+Direction(rig.Root.forward) : ",,,,,,");
                        rack.WriteLine(FormattableString.Invariant($",{deck.advance[i]:F5},{deck.trips[i].Goal},{deck.trips[i].Pause:F5}"));
                    }
                    else if(deck.crew.TryGetValue(last,out var sailor))
                        rack.WriteLine(Position(sailor.Pose.Feet)+",,,,,,,,,");
                    else rack.WriteLine(",,,,,,,,,,,,");
                }
            }
        }
#endif
    }
}

#if !PG_TEST_PRE_VOYAGE
namespace PirateGame.Shipwright
{
    internal sealed partial class VoyageMotion
    {
        // Measure the animated hand, independently of the requested grip.
        // The small chest uses a wrapped grip on the two rings. A crate
        // rests against the open palm. Approaches and releases intentionally
        // create air gaps, so retain both the exact work phase and load age.
        internal void FilmLift(ref StreamWriter csv,Dictionary<int,Transform> props,int frame,string actor)
        {
            if(!parcel || !parcel.gameObject.activeInHierarchy || liftStamp!=serial) return;
            int item=-1;
            foreach(var p in props)
                if(p.Value==parcel) { item=p.Key; break; }
            if(item<0 || !model.Wardrobe) return;
            if(csv==null)
            {
                csv=new StreamWriter("PG-Test-lift.csv");
                csv.WriteLine("frame,actor,id,motion,age,progress,deposit,little,shelf,upper,slide,side,"+
                    "handX,handY,handZ,targetX,targetY,targetZ,errorMM,reachMM,wristX,wristY,wristZ");
            }
            var axis=parcel.rotation*towardLoad;
            var centre=parcel.position+axis*(little ? new Vector3(0,.107f,.007f) : new Vector3(0,.335f,-.217f));
            for(int s=-1;s<=1;s+=2)
            {
                var target=centre+axis*Vector3.right*(s*(little ? .283f : .394f));
                var touch=little ? model.Wardrobe.ShaftContact(s>0) : model.Wardrobe.PalmContact(s>0);
                var shoulder=map[s>0 ? "RightUpperArm" : "LeftUpperArm"];
                var wrist=map[s>0 ? "RightHand" : "LeftHand"].position;
                var reach=1000*Vector3.Distance(target,shoulder.position);
                var gap=1000*Vector3.Distance(target,touch);
                csv.Write(System.FormattableString.Invariant($"{frame},{actor},{item},{Id},{loadAge:F5},{workTime:F5},{deposit},{little},{shelving},{upperRow},{slide:F5},{(s>0 ? "R" : "L")}"));
                csv.Write(System.FormattableString.Invariant($",{touch.x:F5},{touch.y:F5},{touch.z:F5},{target.x:F5},{target.y:F5},{target.z:F5}"));
                csv.WriteLine(System.FormattableString.Invariant($",{gap:F3},{reach:F3},{wrist.x:F5},{wrist.y:F5},{wrist.z:F5}"));
            }
        }
    }
}
#endif
