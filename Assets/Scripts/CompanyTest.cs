using System.Collections;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        IEnumerator PhotographMenu(string name,bool compact=false)
        {
            var target=new RenderTexture(compact ? 960 : Screen.width,compact ? 540 : Screen.height,24);
            target.Create();
            Shipyard.Settings.targetTexture=target;
            Shipyard.Panel.Refresh();
            yield return RefitPlaytest.Capture(target,name);
            Shipyard.Settings.targetTexture=null;
            Destroy(target);
        }

        // Two independent captains, only the first has taken fire. A
        // change of vessel must not carry a damaged cloth or deck across.
        void CompanyDamage()
        {
            if(target.State(0).Hits>0) return;
            if(OnJackal)
            {
                var cloth=new PatrolBrig.Sail();
                cloth.Tear(3,new Vector2(.42f,.57f));
                target.Sync(0,cloth);
                // Only the first captain hits this target. Let the shared sea finish the sinking.
                if(!HasFlag("-silverReload")) StageSilverBreach(0);
            }
            else target.Tear(new Gunnery.PatrolRange.Contact {
                Panel=0,Kind=Gunnery.GunCycle.Impact.Canvas,
                Mark=new PatrolBrig.Mark{Point=new Vector3(.75f,6.5f,-1)}
            });
            float x=OnJackal ? 2.64f : 2.88f;
            Hull.Strike(74201,HullDamage.Zone(x,3),x,3,12,.79f,.06f,3,1,0,0);
        }

        // Seed a single identifiable receipt on the first T2, then fill
        // all 22 rack berths and both overflow reservations on the T9.
        // Run the real pickup and set-down path on the server.
        void StageCompanyCargo()
        {
            int count=PirateTier==9 ? 24 : 1;
            Verify(cargo.Items.Count==0,"company fresh hold T"+PirateTier);
            for(int i=0;i<count;i++)
            {
                if(i%6==0) cargo.Board(i/6,92000+PirateTier);
                var box=cargo.Items[i];
                Verify(cargo.Take(box,owner),"company reserve berth "+i);
                if(i==23) cargo.Drop(box,cargo.Berth(i),27,true);
                else cargo.Stow(box);
            }
            cargo.Release();
            if(PirateTier==9)
            {
                // Only a captain in the aisle receives the private contents.
                var captain=crew[owner];
                captain.Pose.Feet=cargo.PortShelf+Vector3.right*1.1f;
                captain.Walk=new PirateWalk(Vessel,captain.Pose.Feet.y,Outfit);
            }
        }

        void CheckCompanyCargo(int earlierId)
        {
            Verify(receivedShelves && cargo.Items.Count==24,"company full T9 cargo snapshot");
            var ids=new System.Collections.Generic.HashSet<int>();
            for(int i=0;i<24;i++)
            {
                var box=cargo.Items.Find(b=>b.Data.Slot==i);
                var place=i<22 ? Stowage.Rack : i==22 ? Stowage.Deck : Stowage.Loose;
                var kind=(Freight)Mathf.Min(i%6,4);
                Verify(box!=null && box.Home && box.Data.Id!=earlierId && ids.Add(box.Data.Id) &&
                    box.Data.Place==place && box.Data.Feet==cargo.Berth(i) && box.Data.Kind==kind &&
                    box.Data.Source==i%6 && (i!=23 || box.Data.Yaw==27),"company T9 prize "+i);
                if(i>=22)
                {
                    Verify(box.Empty,"company unshelved contents stay private");
                    continue;
                }
                var expected=TradeGoods.Load(kind,i/6,92009,i%6);
                for(int j=0;j<expected.Capacity;j++)
                    Verify(box.Contents[j].Equals(expected[j]),$"company T9 prize {i} contents {j}");
            }
            Debug.Log("PG-Test company received 22 prize inventories, one deck and one loose case");
        }

        IEnumerator CompanyTrial()
        {
            helmTest=true;
            float until=Time.realtimeSinceStartup+100;
            bool first=LocalId==1;
            command.Yaw=first ? 90 : -90;
            while(Time.realtimeSinceStartup<until && (testPeer==0 || !CrewReady ||
                !crew.ContainsKey(LocalId) || neighbours.Count==0)) yield return null;
            Verify(testPeer>0 && friendCode!=testPeer && IsCaptain && OnJackal && crew.Count==1 &&
                neighbours.Count==1,"two independent captains");
            if(companyTest && view)
            {
                ulong peer=first ? 2UL : 1UL;
                while(!first && Time.realtimeSinceStartup<until &&
                    !neighbourScars.ContainsKey(peer)) yield return null;
                var sail=neighbours[peer].panels[0];
                Verify(sail.damage.Hits==(first ? 0 : 1) && sail.tatters.enabled==!first &&
                    Range.JackalHull.State(0).Hits==(first ? 1 : 0),"separate visible sails");
                if(!first) Verify(neighbourScars.TryGetValue(peer,out var scar) &&
                    scar.Code==1 && scar.Hull.Cuts.Count==1,"other captain's broken rail");
                Debug.Log("PG-Test independent captain sail and timber damage");
                while(Bag==null && Time.realtimeSinceStartup<until) yield return null;
                if(!first) yield return MoveTestGear(Inventory.HammerSlot,1,Item.Hammer,until);
                Equip(1);
                var rig=neighbours[peer].Players[0].Model.Wardrobe;
                var expected=first ? Item.Hammer : Item.Lantern;
                while(rig.HeldTool!=expected && Time.realtimeSinceStartup<until) yield return null;
                Verify(rig.HeldTool==expected && rig.LanternLit==!first,"visible tool on nearby ship");
                Debug.Log("PG-Test nearby captain holding "+expected);
            }
            Debug.Log("PG-Test separate T1 ships in sight");
            bool reloading=HasFlag("-silverReload");
            int afterSplit=first ? 213 : 112; // T1 solo, then T2 split 113/112.
            int ownSilver=!companyTest ? 0 : reloading ? afterSplit : first ? 100 : 0;
            while(Time.realtimeSinceStartup<until && (Bag==null || Silver!=ownSilver)) yield return null;
            Verify(Bag!=null && Silver==ownSilver,"only the attacking ship receives the bounty");
            Debug.Log($"PG-Test private balance {Silver}, returning character {reloading}");
            command.Yaw=first ? 80 : -80;
            pitch=0;
            yield return new WaitForSecondsRealtime(.6f);
            if(view)
            {
                yield return new WaitForEndOfFrame();
                view.Capture("PG-Test-Company");
                if(companyTest)
                {
                    yield return MoveTestGear(Inventory.PackStart,0,Item.Compass,until);
                    Equip(0);
                    var rig=neighbours[first ? 2UL : 1UL].Players[0].Model.Wardrobe;
                    while(rig.HeldTool!=Item.Compass && Time.realtimeSinceStartup<until) yield return null;
                    CheckWorldNeedle(rig.CompassNeedle);
                    Debug.Log("PG-Test nearby captain compass points north");
                }
                Shipyard.Toggle();
                Shipyard.Menu.Click(460,45);
                yield return null;
                yield return new WaitForEndOfFrame();
                Verify(Shipyard.Menu.FriendsOpen,"friends tab");
                yield return PhotographMenu("PG-Test-Friends");
                if(companyTest)
                {
                    var saved=friends.ToArray();
                    friends.Clear();
                    for(int n=0;n<7;n++) friends.Add((200000+n,(Relation)(1+n)));
                    yield return PhotographMenu("PG-Test-FullList");
                    friends.Clear();
                    friends.AddRange(saved);
                }
                Shipyard.Toggle();
            }
            if(companyTest)
            {
                OrderHelm(Sailing.Order.Take);
                while(!Piloting && Time.realtimeSinceStartup<until) yield return null;
                Verify(Piloting,"own wheel");
                OrderHelm(Sailing.Order.Raise);
                ulong peer=first ? 2UL : 1UL;
                while(Time.realtimeSinceStartup<until && (sailing.Ship.Position.y<1 ||
                    !neighbours.TryGetValue(peer,out var other) || other.State.Position.y<1)) yield return null;
                Verify(sailing.Ship.Position.y>=1 && neighbours[peer].State.Position.y>=1,"both vessels moved");
                if(view)
                {
                    yield return new WaitForEndOfFrame();
                    var otherShip=neighbours[peer];
                    var bow=otherShip.Spray;
                    Verify(bow && bow.transform.parent==view.transform,"spray in the observer's deck frame");
                    var mesh=bow.GetComponent<MeshFilter>().sharedMesh;
                    Verify(bow.GetComponent<Renderer>().enabled && mesh.vertexCount>0 &&
                        mesh.bounds.SqrDistance(otherShip.Root.position)<25,"other captain's moving bow");
                    Debug.Log($"PG-Test company spray {mesh.vertexCount} vertices at {otherShip.State.Speed:F2} m/s, entry {bow.Press:F2}");
                    view.Capture("PG-Test-Alongside");
                }
                OrderHelm(Sailing.Order.Lower);
                OrderHelm(Sailing.Order.Release);
                while(Piloting && Time.realtimeSinceStartup<until) yield return null;
                Debug.Log("PG-Test sailed alongside another player");
            }

            if(first)
            {
                Parcel.State firstPrize=default;
                foreach(int tier in companyTest ? new[]{2,3,4,5,6,7,8,9,2} : new[]{2})
                {
                    if(view)
                    {
                        Shipyard.Toggle();
                        var menu=Shipyard.Menu;
                        menu.Click(300,43);
                        if(tier==3)
                        {
                            yield return new WaitForEndOfFrame();
                            yield return PhotographMenu("PG-Test-Ships");
                            yield return PhotographMenu("PG-Test-Ships-Compact",true);
                        }
                        menu.Click(UpgradeMenu.CardLeft(tier-1)+100,UpgradeMenu.CardTop(tier-1)+60);
                    }
                    else SocialOrder(ContactAction.Ship,tier);
                    while(Time.realtimeSinceStartup<until && (!CrewReady || PirateTier!=tier ||
                        !crew.ContainsKey(LocalId) || tier==9 && Hands.Roster.Count<38)) yield return null;
                    Verify(CrewReady && PirateTier==tier && Watch.Poses.Length==Vessel.hires &&
                        Battery.Guns.Length==Vessel.guns && (tier!=9 || Hands.Roster.Count==38),"fleet T"+tier);
                    if(companyTest && (tier==2 || tier==9))
                    {
                        int count=tier==9 ? 24 : 1;
                        while(Time.realtimeSinceStartup<until && (cargo.Items.Count!=count ||
                            tier==9 && !receivedShelves)) yield return null;
                        if(tier==9) CheckCompanyCargo(firstPrize.Id);
                        else
                        {
                            Verify(cargo.Items.Count==1 && cargo.Items[0].Data.Place==Stowage.Rack &&
                                cargo.Items[0].Data.Feet==cargo.Berth(0),"company T2 cargo");
                            if(firstPrize.Id==0) firstPrize=cargo.Items[0].Data;
                            else
                            {
                                Verify(cargo.Items[0].Data.Equals(firstPrize),"company original T2 prize restored");
                                Debug.Log("PG-Test company T2 prize restored after T9");
                            }
                        }
                    }
                    Debug.Log("PG-Test equipped T"+tier);
                }
            }

            bool requested=false,accepted=false,invited=false,joined=false,leaving=false;
            while(Time.realtimeSinceStartup<until)
            {
                yield return null;
                if(!CrewReady || !crew.ContainsKey(LocalId)) continue;
                Relation state=friends.Find(f=>f.code==testPeer).relation;
                if(first && !requested && state==Relation.None)
                {
                    SocialOrder(ContactAction.Add,testPeer);
                    requested=true;
                }
                if(!accepted && state==Relation.Request)
                {
                    if(companyTest && view)
                    {
                        if(!neighbours.TryGetValue(1,out var ship) || ship.Tier!=2) continue;
                        Verify(ship.fit.Damage[0].Hits==1 && TornCanvas.Point(ship.fit.Damage[0].Wound(0))==new Vector3(.75f,6.5f,-1),
                            "fitted neighbour's torn canvas");
                    }
                    SocialOrder(ContactAction.Accept,testPeer);
                    accepted=true;
                }
                if(first && !invited && state==Relation.Online)
                {
                    if(view)
                    {
                        Shipyard.Toggle();
                        Shipyard.Menu.Click(460,45);
                        Shipyard.Menu.Click(1150,240);
                        Shipyard.Toggle();
                    }
                    else SocialOrder(ContactAction.Invite,testPeer);
                    invited=true;
                }
                if(!first && !joined && state==Relation.Invited)
                {
                    SocialOrder(ContactAction.Join,testPeer);
                    joined=true;
                }
                if(!leaving && state==Relation.Aboard && crew.Count==2 && Bag!=null)
                {
                    Verify(owner==1 && PirateTier==2 && Hands.Limit==Vessel.hires,"two players, full hire capacity");
                    if(companyTest)
                    {
                        if(Silver!=afterSplit) continue;
                        Debug.Log($"PG-Test shared naval reward, private total {Silver}");
                    }
                    Debug.Log("PG-Test joined captain without using a hire");
                    if(moraleTest) yield break;
                    leaving=true;
                    if(!first)
                    {
                        yield return new WaitForSecondsRealtime(1);
                        SocialOrder(ContactAction.Leave);
                    }
                }
                if(leaving && IsCaptain && crew.Count==1 && state==Relation.Online && neighbours.Count>0 && Bag!=null)
                {
                    Verify(PirateTier==(first ? 2 : 1),"returned to own ship");
                    Verify(Silver==afterSplit,"independent balances after returning to own ship");
                    Debug.Log("PG-Test crew leave passed");
                    yield return new WaitForSecondsRealtime(1);
                    Application.Quit();
                    yield break;
                }
            }
            Verify(false,"crew timeout "+socialError);
        }
    }
}
