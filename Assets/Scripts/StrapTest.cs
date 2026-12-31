using System.Collections;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        static bool StrapTrial => HasFlag("-strapTest") || HasFlag("-strapDrill");

        // Test supplies only. Keep the ordinary starting pair, chest and economy intact.
        void StageStraps(ulong id)
        {
            var bag=crew[id].Bag;
            void Give(Inventory target,int slot,Item kind)
            {
                Verify(Inventory.Move(Inventory.Parcel(new Stack(kind)),0,target,slot),"place "+kind);
            }
            int belt=Inventory.Accessories;
            Give(bag,FreePack+1,Item.FourStrap);
            Verify(Inventory.Move(bag,FreePack+1,bag,belt),"exchange the original sling");
            Give(bag,FreePack,Item.SingleStrap);
            Give(bag,FreePack+2,Item.TripleStrap);
            Give(bag,7,Item.Flintlock);
            Give(bag,8,Item.FineFlintlock);
            // Clothes now arrive with the initial loadout.
            if(Hands.Roster.Count!=0) return;
            for(int i=0;i<2;i++)
            {
                Hands.Apply(CrewAction.Hire,Hands.Offers[i].Id,id);
                var other=Hands.Roster[i].Bag;
                EmptyTrialClothes(other);
                Give(other,belt,i==0 ? Item.TripleStrap : Item.SingleStrap);
                Give(other,5,Item.OfficerFlintlock);
                if(i==0) Give(other,7,Item.Flintlock);
                else Give(other,Inventory.Rifle,Item.FineMusket);
            }
            Watch.Sync(Hands,Battery,Hull);
        }

        static void StrapRules()
        {
            var uniform=Inventory.Sailor();
            var drawn=new WeaponKit(uniform.Look(Inventory.Pistol));
            Verify(drawn.Pistol==Item.Empty && drawn.Cutlass==Item.Cutlass && drawn.Musket==Item.Musket,
                "drawing from the belt only vacates that hip");
            Verify(new WeaponKit(uniform.Look(Inventory.BaseKeys)).Pistol==Item.Flintlock,
                "drawing a spare leaves the belt occupied");
            Verify(Inventory.Move(uniform,Inventory.Rifle,uniform,Inventory.PackStart+3) &&
                new WeaponKit(uniform.Look()).Musket==Item.Empty,"packed weapons are private");
            var bag=Inventory.Hire();
            var sizes=new[]{Item.SingleStrap,Item.PistolHolster,Item.TripleStrap,Item.FourStrap};
            var pistols=new[]{Item.OfficerFlintlock,Item.FineFlintlock,Item.Flintlock};
            const int belt=Inventory.Accessories;
            for(int n=1;n<=4;n++)
            {
                var item=Inventory.Parcel(new Stack(sizes[n-1]));
                Verify(Inventory.Move(item,0,bag,belt) && bag.KeyCount==5+n,"strap capacity");
                for(int i=0;i<4;i++)
                {
                    var gun=Inventory.Parcel(new Stack(pistols[i%3],1,i==0));
                    Verify(Inventory.Move(gun,0,bag,5+i)==(i<n),"pistol capacity");
                }
                for(int i=0;i<n;i++)
                {
                    Verify(Inventory.Seated(bag.Stowed(),i)==pistols[i%3],"finish");
                    Verify(Inventory.Seated(bag.Stowed(5+i),i)==Item.Empty,"drawn seat");
                }
                var smaller=Inventory.Parcel(new Stack(Item.SingleStrap));
                Verify(!Inventory.Move(smaller,0,bag,belt+1) && !Inventory.Move(bag,belt,item,0),"no stacking or loss");
                if(n>1) Verify(!Inventory.Move(smaller,0,bag,belt),"unsafe downgrade");
                for(int i=n-1;i>0;i--) Verify(Inventory.Move(bag,5+i,item,i),"unload upper slot");
                if(n>1) Verify(Inventory.Move(smaller,0,bag,belt) && bag.KeyCount==6,"safe downgrade");
                Verify(bag[5].Spent && Inventory.Move(bag,5,item,4) && Inventory.Move(bag,belt,item,0)
                    && bag.KeyCount==5 && bag.Stowed()==0,"preserve spent charge and remove");
            }
        }

        static void CheckVisibleStrap(PirateModel model,ushort word)
        {
            var rack=model.Wardrobe.GetComponent<PG.CrewBases1710.PistolSling>();
            Verify(rack && rack.Appearance==word && rack.Leather && rack.Leather.enabled,"02U sling visible");
            for(int i=0;i<rack.Capacity;i++)
            {
                Item item=Inventory.Seated(word,i);
                var parts=rack.Seat(i).GetComponentsInChildren<MeshRenderer>();
                Verify((parts.Length>0)==(item!=Item.Empty),"02U occupied case "+i);
                foreach(var r in parts)
                    Verify(r.enabled && r.sharedMaterial.GetTexture("_Grain").name==WeaponKit.Model(item).id &&
                        Mathf.Abs(r.transform.lossyScale.x-WeaponKit.PistolScale)<.001f,
                        "02U finish "+i);
            }
        }

        IEnumerator StrapTest()
        {
            float until=Time.realtimeSinceStartup+75;
            while((Bag==null || !CrewReady || Hands.Roster.Count!=2 || (!solo && crew.Count<2)) &&
                Time.realtimeSinceStartup<until) yield return null;
            Verify(Bag!=null && Bag.KeyCount==9 && Hands.Roster.Count==2,"strap drill ready");
            yield return new WaitForSeconds(.8f);
            StrapRules();
            var hire=Hands.Roster[0];
            Verify(new WeaponKit(hire.Look).Pistol==Item.Flintlock && new WeaponKit(hire.Look).Cutlass==Item.Cutlass &&
                new WeaponKit(hire.Look).Musket==Item.Empty,"actual hired equipment");
            Verify((hire.Strap&7)==3 && Inventory.Seated(hire.Strap,1)==Item.Empty &&
                Inventory.Seated(hire.Strap,2)==Item.Flintlock,"hire shows actual gaps");
            if(view) Verify(displayHands.Body(0).WornStrap==hire.Strap,"hire wears its own strap");
            if(view) CheckVisibleStrap(displayHands.Body(0),hire.Strap);
            var rifleman=Hands.Roster[1];
            Verify(new WeaponKit(rifleman.Look).Musket==Item.FineMusket &&
                (!view || displayHands.Body(1).Wardrobe.Gear.Kit.Musket==Item.FineMusket),
                "second hire shows the fitted musket on both clients");
            if(!solo)
            {
                bool owner=Owns(hire);
                // Two seats carry the same grade. Verify the exact vacated case, not just a count.
                if(owner) yield return new WaitForSecondsRealtime(2);
                IEnumerator MoveForTest(int from,int to)
                {
                    int revision=Bag.Revision;
                    Verify(MoveItem(from,to),"requested live harness change");
                    while(waitingMove && Time.realtimeSinceStartup<until) yield return null;
                    Verify(!waitingMove && Bag.Revision>revision,"accepted live harness change");
                }
                for(int capacity=4;capacity>=1;capacity--)
                {
                    if(owner && capacity<4)
                    {
                        Verify(OpenInventory(false),"open harness pack");
                        yield return MoveForTest(Inventory.BaseKeys+capacity,FreePack+2+capacity);
                        yield return MoveForTest(FreePack+capacity-1,Inventory.Accessories);
                        Verify(Bag.KeyCount==Inventory.BaseKeys+capacity,"equipped smaller sling");
                        CloseInventory();
                        yield return new WaitForSecondsRealtime(.75f);
                    }
                    for(int key=Inventory.BaseKeys+capacity-1;key>=Inventory.BaseKeys;key--)
                    {
                        if(owner)
                        {
                            Equip(key);
                            yield return new WaitForSecondsRealtime(2.25f);
                            Equip(key);
                            yield return new WaitForSecondsRealtime(2.25f);
                            continue;
                        }
                        var mate=crew[hire.Owner];
                        Verify(hire.Bag.Used(0,Inventory.Personal)==0,"public loadout only");
                        foreach(bool drawn in new[]{true,false})
                        {
                            int mask=(1<<(3+2*capacity))-8;
                            ushort expected=(ushort)((Bag.Stowed(drawn ? key : -1)&mask)|capacity);
                            while(mate.Strap!=expected && Time.realtimeSinceStartup<until) yield return null;
                            Verify(mate.Strap==expected,"replicated seat "+key+" drawn "+drawn);
                            if(view)
                            {
                                var rig=mate.Figure.Rig;
                                var bodyAtSeat=rig.Wardrobe;
                                // A replicated slot changes before the hand reaches it.
                                // Check the rendered destination, including the musket
                                // transfer, before the next command from the other peer.
                                var rendered=new WaitForEndOfFrame();
                                float changed=Time.realtimeSinceStartup,started=Time.time;
                                bool Arrived() => !bodyAtSeat.MovingPistol && (drawn ||
                                    bodyAtSeat.Gear.CarryWeight>=.999f && bodyAtSeat.Gear.Unslung>=.999f);
                                do { yield return rendered; }
                                while(mate.Strap==expected && Time.time-started<1.5f &&
                                    Time.realtimeSinceStartup-changed<2 && (rig.WornStrap!=expected || !Arrived()));
                                Verify(mate.Strap==expected && Arrived(),
                                    $"remote pistol transition {key} drawn={drawn} seat={mate.Strap}/{expected} "+
                                    $"motion={Time.time-started:F3} real={Time.realtimeSinceStartup-changed:F3} "+
                                    $"moving={bodyAtSeat.MovingPistol} carry={bodyAtSeat.Gear.CarryWeight:F3} "+
                                    $"stock={bodyAtSeat.Gear.Unslung:F3}");
                                Debug.Log($"PG-Test peer transition {capacity}/{key} drawn={drawn} "+
                                    $"elapsed={Time.realtimeSinceStartup-changed:F3} carry={bodyAtSeat.Gear.CarryWeight:F3}");
                                Verify(rig.WornStrap==expected && (mate.Display!=null && mate.Display.Visible)==drawn,
                                    "remote hand and sling "+key);
                                Verify(rig.Wardrobe.Joined(true)==drawn && rig.Wardrobe.Gear.AtRest!=drawn,
                                    $"draw pistol or return both hands to musket {key} drawn={drawn} "+
                                    $"joined={rig.Wardrobe.Joined(true)} rest={rig.Wardrobe.Gear.AtRest}");
                                CheckVisibleStrap(rig,expected);
                                var root=rig.Root;
                                string label=(drawn?"DrawnFromHarness":"BackInHarness")+(key==8?"":capacity+"-Key"+Inventory.KeyLabel(key));
                                CrewPlaytest.Picture(view,label,root.TransformPoint(-.69f,1.44f,1.65f),
                                    root.TransformPoint(0,1.24f,.15f),1920);
                            }
                            Debug.Log("PG-Test sling "+capacity+" peer slot "+Inventory.KeyLabel(key)+(drawn?" drawn":" holstered"));
                        }
                    }
                }
                Debug.Log("Network straps passed, owner "+owner);
                Application.Quit();
                yield break;
            }
            Verify(view && OpenInventory(false),"open strap pack");
            var target=new RenderTexture(1920,1080,24);
            target.Create();
            inventorySettings.targetTexture=target;
            yield return RefitPlaytest.Capture(target,"StrapPack");
            Verify(!MoveItem(FreePack+2,Inventory.Accessories),"refuse occupied slot 0");
            var small=new RenderTexture(960,540,24);
            small.Create();
            inventorySettings.targetTexture=small;
            yield return RefitPlaytest.Capture(small,"StrapSmall");
            inventorySettings.targetTexture=null;
            target.Release(); Destroy(target);
            small.Release(); Destroy(small);
            CloseInventory();
            yield return new WaitForSeconds(.4f);
            Verify(crew[LocalId].Display.Resting && !WeaponDrawn,"resting musket is not selected");
            view.Capture("RestingMusket",1920);
            for(int i=5;i<=8;i++)
            {
                Equip(i);
                yield return new WaitForSeconds(.45f);
                Verify(Equipped==i && crew[LocalId].Key==i && crew[LocalId].Display.Visible,"draw "+i);
                var carried=eyes.GetComponentInChildren<PG.Enemy1710.EnemyWeapon>();
                Verify(carried && carried.id==WeaponKit.Model(InHand).id &&
                    Mathf.Abs(carried.transform.lossyScale.x-WeaponKit.PistolScale)<.001f,"same size in hand "+i);
                if(i==6) view.Capture("DrawnOfficer",1920);
                Equip(i);
                yield return new WaitForSeconds(.15f);
                Verify(Equipped<0 && crew[LocalId].Key<0,"return "+i);
            }
            var outfits=new ushort[5];
            outfits[4]=Bag.Stowed();
            Verify(OpenInventory(false),"swap sling");
            for(int n=3;n>0;n--)
            {
                Verify(MoveItem(5+n,FreePack+2+n) && MoveItem(FreePack+n-1,Inventory.Accessories),"downsize sling");
                outfits[n]=Bag.Stowed();
            }
            CloseInventory();
            var actor=view.MakeSailor(2,new Vector3(.55f,0,-1.46f));
            actor.Root.rotation=Quaternion.Euler(0,196,0);
            void Shot(PirateModel rig,string name,Vector3 from,Vector3 at)
            {
                CrewPlaytest.Picture(view,name,rig.Root.TransformPoint(from),rig.Root.TransformPoint(at),1920);
            }
            var frame=new WaitForEndOfFrame();
            var fit=Inventory.Hire();
            var hand=new FirearmView(eyes,actor,transform);
            foreach(var kind in new[]{Item.Flintlock,Item.FineFlintlock,Item.OfficerFlintlock,
                Item.Musket,Item.FineMusket,Item.OfficerMusket,Item.Cutlass,Item.FineCutlass,Item.OfficerCutlass})
            {
                int slot=Stack.IsMusket(kind) ? Inventory.Rifle : Stack.IsCutlass(kind) ? Inventory.Melee : Inventory.Pistol;
                var parcel=Inventory.Parcel(new Stack(kind));
                Verify(Inventory.Move(parcel,0,fit,slot),"fit "+kind);
                for(int pass=0;pass<3;pass++)
                {
                    bool draw=pass==1;
                    // Match the live display. Set the loadout and pose before
                    // LateUpdate, then inspect the rendered blade at frame end.
                    if(slot==Inventory.Melee) yield return null;
                    actor.Rig.Dress(15,0,fit.Look(draw ? slot : -1,draw),0);
                    actor.Rig.MovePlayer(Vector3.forward*.025f,false);
                    hand.Draw(draw ? kind : Item.Empty,false,0,0,0,Sea,false);
                    yield return frame;
                    var active=actor.Root.GetComponentsInChildren<PG.Enemy1710.EnemyWeapon>();
                    float scale=slot==Inventory.Pistol ? WeaponKit.PistolScale : 1;
                    Verify(active.Length==1 && active[0].id==WeaponKit.Model(kind).id &&
                        Mathf.Abs(active[0].transform.lossyScale.x-scale)<.001f,"single matching "+kind+" pass "+pass);
                    Verify(actor.Rig.Wardrobe.Gear.AtRest==(!draw && slot==Inventory.Rifle),"rest "+kind);
                    if(slot==Inventory.Melee && pass>0 && actor.Rig.Wardrobe.Motion && VoyageMotion.Available)
                    {
                        // The hand must reach the leather before it can take
                        // the hilt. Track the actual blade through both passes.
                        var rig=actor.Rig.Wardrobe;
                        var blade=active[0].transform;
                        float end=Time.time+1.4f;
                        Verify(rig.Motion.DrawingSteel,"scabbard transition "+kind);
                        // MovePlayer stores the pose interval. SeatEdge uses the
                        // interval of the frame it solves. Calling MovePlayer at
                        // frame end mixed two intervals on a slow/fast pair.
                        // Keep ordinary timing for the issue blade and exercise
                        // two uneven cadences on the other finishes in solo.
                        float savedInterval=Time.captureDeltaTime;
                        int steps=0;
                        float peak=0;
                        try
                        {
                            while(rig.Motion.DrawingSteel && Time.time<end)
                            {
                                var last=blade.position;
                                steps++;
                                if(kind==Item.FineCutlass)
                                    Time.captureDeltaTime=steps%2==0 ? 1f/15 : 1f/120;
                                else if(kind==Item.OfficerCutlass)
                                    Time.captureDeltaTime=steps%4==0 ? .097f : 1f/90;
                                yield return null;
                                float interval=Time.deltaTime;
                                actor.Rig.MovePlayer(Vector3.zero,false);
                                hand.Draw(draw ? kind : Item.Empty,false,0,0,0,Sea,false);
                                yield return frame;
                                Verify(blade && blade.gameObject.activeInHierarchy,"visible blade "+kind);
                                float travel=Vector3.Distance(last,blade.position);
                                float limit=.045f+7.8f*interval;
                                peak=Mathf.Max(peak,travel/limit);
                                Verify(travel<limit,$"continuous scabbard path {kind} draw={draw} step={steps} "+
                                    $"travel={travel:F4} limit={limit:F4} dt={interval:F5} frame={Time.deltaTime:F5}");
                            }
                        }
                        finally { Time.captureDeltaTime=savedInterval; }
                        Debug.Log($"PG-Test scabbard {kind} draw={draw} steps={steps} peak={peak:F3}");
                        float gap=Vector3.Distance(rig.Gear.Sheath.position,blade.position);
                        Verify(!rig.Motion.DrawingSteel && (draw ? gap>.35f : gap<.001f),
                            "settled cutlass "+kind+" gap "+gap);
                    }
                    if(draw) Verify(actor.Rig.Wardrobe.Joined(true),"joined weapon hand "+kind);
                    if(slot==Inventory.Pistol && pass>0)
                    {
                        var rig=actor.Rig.Wardrobe;
                        var belt=rig.Gear.Belt;
                        var pistol=active[0].transform;
                        float limit=Time.time+1.6f;
                        Verify(rig.MovingPistol,"belt transition "+kind);
                        while(rig.MovingPistol && Time.time<limit)
                        {
                            var last=pistol.position;
                            float dt=Time.deltaTime;
                            actor.Rig.MovePlayer(Vector3.zero,false);
                            hand.Draw(draw ? kind : Item.Empty,false,0,0,0,Sea,false);
                            yield return frame;
                            Verify(Vector3.Distance(pistol.position,last)<.055f+3*dt,"continuous belt path "+kind);
                        }
                        float gap=Vector3.Distance(belt.position,pistol.position);
                        Verify(!rig.MovingPistol && (draw ? gap>.35f && rig.Joined(true) : gap<.001f),
                            "settled pistol "+kind);
                    }
                    if(pass==2 && slot==Inventory.Rifle)
                    {
                        var gear=actor.Rig.Wardrobe.Gear;
                        float end=Time.time+.7f;
                        float previous=0;
                        do
                        {
                            float carry=gear.CarryWeight;
                            Verify(gear.Reaching && gear.Stock==active[0].transform && carry>=previous &&
                                carry-previous<=2.32f*Time.deltaTime+.001f,"continuous return "+kind);
                            previous=carry;
                            actor.Rig.MovePlayer(Vector3.forward*.025f,false);
                            hand.Draw(Item.Empty,false,0,0,0,Sea,false);
                            yield return frame;
                        } while(Time.time<end);
                        var barrel=actor.Root.InverseTransformDirection(gear.Stock.forward);
                        Verify(gear.CarryWeight==1 && barrel.x<-.45f && barrel.y>.25f,"settled carry "+kind);
                    }
                    if(draw && slot==Inventory.Rifle)
                    {
                        var rig=actor.Rig.Wardrobe;
                        var stock=active[0].transform.Find("Shoulder");
                        foreach(float drop in new[]{0f,DeckLayout.CrouchDrop,0f})
                        {
                            float end=Time.time+.25f;
                            do
                            {
                                actor.Rig.MovePlayer(Vector3.forward*.025f,false,lowered:drop);
                                hand.Draw(kind,false,0,0,drop>0 ? 12 : -6,Sea,true);
                                yield return frame;
                                Verify(rig.Joined(true) && rig.Joined(false),"two musket grips "+kind);
                            } while(Time.time<end);
                            Verify(Vector3.Distance(stock.position,rig.ShoulderPocket)<.002f,
                                "shouldered "+kind+" at drop "+drop);
                        }
                    }
                }
                Verify(Inventory.Move(fit,slot,parcel,0),"remove "+kind);
            }
            // Reverse while passing the musket to the sling, then interrupt a
            // second draw with a station. Neither arm can retain a stale grip.
            var loadout=Inventory.Sailor();
            loadout.Issue(1);
            var body=actor.Rig.Wardrobe;
            void Belt(bool draw,bool busy=false)
            {
                int key=draw ? Inventory.Pistol : -1;
                actor.Rig.Dress(15,loadout.Stowed(key),loadout.Look(key,busy),0);
                actor.Rig.MovePlayer(Vector3.zero,false);
                hand.Draw(draw ? loadout[key].Kind : Item.Empty,false,0,0,0,Sea,false);
            }
            Belt(false);
            yield return frame;
            float pause=Time.time+.44f;
            do { Belt(true); yield return frame; } while(Time.time<pause);
            Verify(body.ReachingBelt && body.Joined(true),"musket transfer on draw");
            float deadline=Time.time+1;
            do { Belt(false); yield return frame; } while(body.MovingPistol && Time.time<deadline);
            Verify(!body.MovingPistol && body.Gear.Reaching,"reversed belt draw");
            Belt(true);
            yield return frame;
            Belt(false,true);
            yield return frame;
            Verify(!body.MovingPistol && !body.Joined(true) && !body.Joined(false) && !body.Gear.AtRest,
                "station releases both hands");
            if(VoyageMotion.Available)
            {
                // Identical finishes on purpose. The released gun must return
                // to the same moving socket, including under a lifted knee.
                var rack=Inventory.Hire();
                void FitSlot(int slot,Item type) =>
                    Verify(Inventory.Move(Inventory.Parcel(new Stack(type)),0,rack,slot),"mount "+type);
                FitSlot(Inventory.Accessories,Item.FourStrap);
                for(int n=0;n<4;n++) FitSlot(Inventory.BaseKeys+n,Item.FineFlintlock);
                for(int n=0;n<4;n++)
                {
                    if(n==2) FitSlot(Inventory.Rifle,Item.Musket);
                    int chosen=Inventory.BaseKeys+n;
                    void Seat(int slot)
                    {
                        actor.Rig.Dress(15,rack.Stowed(slot),rack.Look(slot),n);
                        actor.Rig.MovePlayer(Vector3.zero,false,lowered:(n&1)==0 ? 0 : DeckLayout.CrouchDrop);
                        hand.Draw(slot<0 ? Item.Empty : rack[slot].Kind,false,0,0,0,Sea,false);
                    }
                    Seat(-1);
                    yield return frame;
                    var band=body.GetComponent<PG.CrewBases1710.PistolSling>();
                    var original=band.SeatedGun(n);
                    foreach(int slot in new[]{chosen,-1})
                    {
                        float end=Time.time+2.4f;
                        Seat(slot);
                        yield return frame;
                        Verify(body.SparePistol && body.MovingPistol,"moving from seat "+n);
                        while(body.MovingPistol && Time.time<end)
                        {
                            Verify((slot<0)==original.gameObject.activeInHierarchy,"single spare "+n);
                            Seat(slot);
                            yield return frame;
                        }
                        Verify(!body.MovingPistol,"spare reached destination "+n);
                    }
                    Verify(original==band.SeatedGun(n) && original.localPosition.sqrMagnitude<.000001f &&
                        Quaternion.Angle(original.localRotation,Quaternion.identity)<.05f,"seated spare "+n);
                }
                Debug.Log("PG-Test four spare returns passed");
            }
            hand.Dispose();
            Debug.Log("PG-Test nine weapon fits passed");
            for(int n=1;n<=4;n++)
            {
                actor.Rig.Dress(0,outfits[n]);
                actor.Rig.MovePlayer(Vector3.zero,false);
                yield return frame;
                Verify(actor.Rig.WornStrap==outfits[n],"bind player strap "+n);
                CheckVisibleStrap(actor.Rig,outfits[n]);
                Shot(actor.Rig,"Strap"+n,new Vector3(.22f,1.38f,1.23f),new Vector3(0,1.24f,0));
            }
            actor.Rig.Dress(0,4);
            yield return frame;
            CheckVisibleStrap(actor.Rig,4);
            Shot(actor.Rig,"EmptyStrap",new Vector3(.38f,1.51f,1.16f),new Vector3(0,1.22f,0));
            // Keep the full stride in view, clear of the sea chest.
            actor.Root.position=new Vector3(0,0,-5.15f);
            actor.Root.rotation=Quaternion.Euler(0,175,0);
            actor.Rig.Dress(15,outfits[4]);
            actor.Rig.MovePlayer(Vector3.zero,false,lowered:DeckLayout.CrouchDrop);
            yield return frame;
            var joints=actor.Rig.Root.GetComponentsInChildren<Transform>();
            Vector3 Joint(string name) => actor.Rig.Root.InverseTransformPoint(System.Array.Find(joints,t=>t.name==name).position);
            void CheckKnees()
            {
                foreach(var suffix in new[]{"L","R"})
                {
                    var hip=Joint("Leg"+suffix);
                    var knee=Joint("Shin"+suffix);
                    Verify(knee.x*Mathf.Sign(hip.x)>Mathf.Abs(hip.x),"knee outside hip on "+suffix+" at "+knee);
                }
            }
            CheckKnees();
            Shot(actor.Rig,"StrapAtRest",new Vector3(.5f,.9f,2.24f),new Vector3(0,.62f,0));
            for(int i=0;i<12;i++)
            {
                actor.Rig.MovePlayer(Vector3.forward*.04f,false,lowered:DeckLayout.CrouchDrop);
                yield return frame;
            }
            Shot(actor.Rig,"StrapCrouch",new Vector3(-.79f,1.0f,1.34f),new Vector3(0,.78f,0));
            for(int i=0;i<24;i++)
            {
                actor.Rig.MovePlayer(Vector3.forward*.036f,false,lowered:DeckLayout.CrouchDrop);
                yield return frame;
                CheckKnees();
                if(i%4==0) Shot(actor.Rig,"Knees"+i,new Vector3(.16f,.82f,2.24f),new Vector3(0,.62f,0));
            }
            actor.Rig.Dress(0,0);
            Destroy(actor.Root.gameObject);
            for(int i=0;i<4;i++)
            {
                var model=new PirateModel(i,transform,i+1);
                model.Root.SetPositionAndRotation(new Vector3(.55f,0,-1.46f),Quaternion.Euler(0,196,0));
                for(int n=1;n<=4;n++)
                {
                    model.Dress(15,outfits[n]);
                    model.Pose(TaskAtSea.Walk,1+n*.2f,.1f);
                    yield return frame;
                    Verify(model.WornStrap==outfits[n],"hire binding");
                    CheckVisibleStrap(model,outfits[n]);
                }
                Shot(model,"StrapCrew"+i,new Vector3(.46f,1.41f,1.35f),new Vector3(0,1.21f,0));
                model.Dress(0,4);
                model.Pose(TaskAtSea.Repair,1,.2f);
                yield return frame;
                Shot(model,"EmptyCrew"+i,new Vector3(-.64f,1.44f,1.34f),new Vector3(0,1.15f,0));
                Destroy(model.Root.gameObject);
            }
            Debug.Log("Pistol straps passed");
            Application.Quit();
        }
    }
}
