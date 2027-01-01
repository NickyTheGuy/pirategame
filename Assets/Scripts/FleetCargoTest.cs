using System.Collections;
using System.Collections.Generic;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Save values, not references. A second fit must preserve the exact
        // parcel, facing, location and partial stacks, even on an empty deck.
        sealed class SavedManifest
        {
            readonly List<(Parcel.State state,Stack[] contents)> entries=new();

            internal SavedManifest(PrizeCargo manifest)
            {
                foreach(var box in manifest.Items)
                {
                    var contents=new Stack[box.Contents.Capacity];
                    for(int i=0;i<contents.Length;i++) contents[i]=box.Contents[i];
                    entries.Add((box.Data,contents));
                }
            }

            internal void Check(PrizeCargo manifest,int tier)
            {
                Verify(manifest.Items.Count==entries.Count,$"T{tier} prizes on return");
                foreach(var (state,contents) in entries)
                {
                    var box=manifest.Find(state.Id);
                    Verify(box!=null && box.Data.Equals(state),$"T{tier} prize {state.Id} location and identity");
                    for(int i=0;i<contents.Length;i++)
                        Verify(contents[i].Equals(box.Contents[i]),$"T{tier} prize {state.Id} stack {i}");
                }
            }
        }

        // Exercise both elevations and both carrying poses. These are the
        // actual foot positions throughout the slide, including the turn at
        // the foot of the hatch on the shorter hulls.
        static Vector3 CheckRackStance(PrizeCargo load,PirateWalk walk,int tier,int slot)
        {
            bool port=slot>=6;
            int columns=port ? tier-1 : 3;
            int cell=port ? slot-6 : slot;
            bool upper=cell>=columns;
            var origin=port ? load.PortShelf : load.Shelf;
            var place=load.Berth(slot);
            var desired=origin+new Vector3(0,upper ? .735f : .055f,
                (cell%columns-(columns-1)*.5f)*.846f);
            Verify(load.Upper(slot)==upper && load.Port(slot)==port && place==desired,
                $"T{tier} rack berth {slot} at {place:F3}");
            var stance=new Vector3(place.x,origin.y,place.z);
            var inward=port ? Vector3.right : Vector3.left;
            for(int size=0;size<2;size++)
            for(int i=0;i<=8;i++)
            {
                // Small parcels finish exactly on the 610 mm collision
                // boundary. Stay one millimetre inside the aisle at that end.
                float step=Mathf.Max(.611f,OnShelf(size==1)+i*SlideLength(size==1)/8);
                var p=stance+inward*step;
                bool clear=walk==null ? DeckLayout.Clear(p.x,p.z,true,0) :
                    walk.ClearOnLevel(p.x,p.z,p.y) && Mathf.Abs(walk.Surface(p)-p.y)<.01f;
                Verify(clear && load.NearShelf(p,slot),$"T{tier} rack {slot} delivery obstructed at {p:F3}");
            }
            return stance+inward*.86f;
        }

        // Use an independent voyage. Keep every reservation open at once,
        // including the two deck positions, before any sailor sets down.
        static void CheckPrizeProgression()
        {
            var voyage=new PrizeCargo();
            var previous=new SavedManifest[10];
            var ids=new HashSet<int>();
            PirateHull HullAt(int tier)=>tier==1 ? null : PirateHull.At(tier);
            for(int tier=1;tier<=9;tier++)
            {
                var hull=HullAt(tier);
                voyage.Fit(hull);
                var walk=hull==null ? null : new PirateWalk(hull,PirateWalk.Hold);
                int shelves=6+2*(tier-1), capacity=shelves+2;
                Verify(voyage.Items.Count==0 && voyage.RackSlots==shelves,$"T{tier} new hold capacity");
                if(tier>1)
                {
                    voyage.Board(0,99+tier);
                    Verify(voyage.Items.Count==0,$"T{tier} cannot claim the same prize twice");
                }
                for(int group=0;group*6<=capacity;group++) voyage.Board(group,100+tier);
                for(int i=0;i<capacity;i++)
                {
                    var box=voyage.Items[i];
                    ulong hand=(ulong)i+1;
                    Verify(ids.Add(box.Data.Id) && !box.Empty && voyage.Take(box,hand) &&
                        box.Data.Slot==i && voyage.Load(hand)==box,$"T{tier} reserve prize berth {i}");
                    Verify(!voyage.Take(voyage.Items[capacity],hand),$"T{tier} duplicate lift {i}");
                }
                Verify(voyage.Space()==-1 && !voyage.Take(voyage.Items[capacity],99),$"T{tier} hold full");
                var feet=new Vector3[shelves];
                for(int i=0;i<shelves;i++)
                {
                    var box=voyage.Items[i];
                    var p=feet[i]=CheckRackStance(voyage,walk,tier,i);
                    Verify(voyage.Shelve(box,null,feet:p) && box.Data.Place==Stowage.Rack &&
                        box.Data.Slot==i && box.Data.Feet==voyage.Berth(i) && box.Data.Yaw==(i<6 ? -90 : 90),
                        $"T{tier} stow rack {i}");
                    var bag=Inventory.Hire();
                    var lot=box.Contents[0];
                    int revision=box.Data.Revision;
                    Verify(!voyage.Withdraw(box.Data.Id,revision,0,bag,p+Vector3.up,true) &&
                        voyage.Withdraw(box.Data.Id,revision,0,bag,p,true) &&
                        !voyage.Withdraw(box.Data.Id,revision,0,bag,p,true) &&
                        bag[Inventory.PackStart].Kind==lot.Kind && bag[Inventory.PackStart].Count==1 &&
                        box.Contents[0].Count==lot.Count-1,$"T{tier} remove one item from rack {i}");
                }
                for(int i=shelves;i<capacity;i++)
                {
                    var box=voyage.Items[i];
                    voyage.Stow(box);
                    Verify(box.Data.Place==Stowage.Deck && box.Data.Feet.y==0 &&
                        Mathf.Sign(box.Data.Feet.x)==(i==shelves ? -1 : 1),$"T{tier} deck overflow {i}");
                }
                voyage.Release();
                Verify(voyage.Items.Count==capacity && voyage.DeckLoad()==null,$"T{tier} reservations released");
                var incoming=voyage.Items[shelves];
                var replaced=voyage.Items[shelves-1];
                Verify(voyage.Take(incoming,99) && !voyage.Shelve(incoming,null,feet:feet[0]),
                    $"T{tier} full rack requires an exchange");
                if(tier>1)
                    Verify(!voyage.Shelve(incoming,replaced,feet:feet[0]),$"T{tier} cannot swap across the hold");
                Verify(voyage.Shelve(incoming,replaced,feet:feet[shelves-1]) && voyage.Load(99)==replaced &&
                    replaced.Data.Slot==shelves && incoming.Data.Slot==shelves-1,$"T{tier} exchange");
                voyage.Drop(replaced,voyage.Berth(shelves),27,true);
                Verify(replaced.Data.Place==Stowage.Loose && voyage.Space()==-1,$"T{tier} loose crate reservation");
                previous[tier]=new SavedManifest(voyage);
                Debug.Log($"PG-Test T{tier} cargo: {shelves} rack stances, two overflow, withdrawal and exchange passed");
            }
            for(int tier=9;tier>=1;tier--)
            {
                voyage.Fit(HullAt(tier));
                previous[tier].Check(voyage,tier);
            }
            voyage.ClearVoyage();
            for(int tier=1;tier<=9;tier++)
            {
                voyage.Fit(HullAt(tier));
                Verify(voyage.Items.Count==0,$"T{tier} new voyage starts empty");
            }
        }

        // The boarding trial leaves the original six places filled. Give
        // one hand a loose case on deck and let the ordinary watch take it
        // down the hatch, turn to port and serve the second rack.
        IEnumerator CheckFullPortRack()
        {
            Range.Reset();
            Enemy=new Gunnery.PatrolBattery();
            sailing.Ship=default;
            while(Hands.Roster.Count>0) Hands.Dismiss(Hands.Roster[0]);
            Watch.Sync(Hands,Battery,Hull);
            Verify(Hands.Hire(Hands.Offers[0]),"port rack porter hire");
            Watch.Sync(Hands,Battery,Hull);
            Parcel DropPrize(int generation)
            {
                int start=cargo.Items.Count;
                cargo.Board(0,generation);
                var box=cargo.Items[start];
                Verify(cargo.Take(box,LocalId),"take a prize for the deck");
                cargo.Drop(box,cargo.Berth(cargo.RackSlots),180,true);
                cargo.Release();
                return box;
            }
            var delivery=DropPrize(91001);
            Verify(cargo.DeckLoad()==delivery,"waiting port delivery");
            bool lifted=false;
            for(int i=0;i<2000 && delivery.Data.Place!=Stowage.Rack;i++)
            {
                Simulate(.02f);
                lifted|=delivery.Held && delivery.Data.Carrier==CrewWatch.Id(0);
            }
            Verify(lifted && delivery.Data.Place==Stowage.Rack && cargo.Port(delivery.Data.Slot),
                $"T9 port delivery {delivery.Data.Place} slot {delivery.Data.Slot} at {Watch.Poses[0].Feet:F2} {Watch.TrialRoute(0)}");
            for(int i=0;i<200;i++) Simulate(.02f);

            // Stage the rest in three captures. Draw the real rack and
            // loaded models, then inspect each case through the reticle.
            for(int wave=0;wave<3;wave++)
            {
                int start=cargo.Items.Count;
                cargo.Board(0,91002+wave);
                for(int i=start;i<Mathf.Min(cargo.RackSlots,cargo.Items.Count);i++)
                {
                    var box=cargo.Items[i];
                    Verify(cargo.Take(box,LocalId),"fill T9 berth "+i);
                    cargo.Stow(box);
                }
                cargo.Release();
            }
            Verify(cargo.Items.Count==22 && cargo.Items.TrueForAll(b=>b.Data.Place==Stowage.Rack),"T9 full hold");
            aligned=false;
            yield return null;
            yield return new WaitForEndOfFrame();
            Verify(portShelf && portShelf.gameObject.activeInHierarchy && portColumns==8 &&
                portShelf.position==cargo.PortShelf,"T9 port shelf rendered");
            foreach(var box in cargo.Items)
                Verify(parcels.TryGetValue(box.Data.Id,out var model) && model.gameObject.activeInHierarchy &&
                    model.position==cargo.Berth(box.Data.Slot),"T9 visible prize "+box.Data.Slot);
            CrewPlaytest.Picture(view,"PG-Test-FullPortRack",cargo.PortShelf+new Vector3(4.21f,1.34f,.86f),
                cargo.PortShelf+Vector3.up*.75f,1920);
            deckWalk=new PirateWalk(Vessel,cargo.PortShelf.y,Outfit);
            foreach(var box in cargo.Items)
            {
                if(!cargo.Port(box.Data.Slot)) continue;
                var feet=cargo.PortShelf+Vector3.right*1.32f;
                feet.z=box.Data.Feet.z;
                crew[LocalId].Pose.Feet=feet;
                eyes.transform.position=feet+Vector3.up*EyeHeight;
                eyes.transform.LookAt(box.Data.Feet+Vector3.up*.24f);
                Verify(UseCargo() && InventoryOpen && OpenCargo==box,"T9 inspect port prize "+box.Data.Slot);
                CloseInventory();
            }
            var loose=DropPrize(91005);
            var full=new SavedManifest(cargo);
            Shipyard.Toggle();
            Verify(BoardPirate(1) && cargo.Items.Count==0,"T9 loose cargo stays aboard");
            Shipyard.Toggle();
            Verify(BoardPirate(9) && cargo.Find(loose.Data.Id)?.Data.Place==Stowage.Loose,"T9 loose cargo recovered");
            full.Check(cargo,9);
            Debug.Log("PG-Test T9 porter served the port rack, 16 port prizes inspected, 22 stowed and one loose restored");
        }
    }
}
