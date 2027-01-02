using System;
using System.Collections.Generic;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        const string Stations="company.stations", Embarked="company.aboard", Nearby="company.nearby";
        const string Profile="company.profile", Social="company.social", Contacts="company.contacts";
        // Original automated fixtures start on a specific ship with assigned stations.
        static bool LegacyServer => Array.Exists(Environment.GetCommandLineArgs(),a=>a is
            "-gunCrewNet" or "-coverTest" or "-anchorTest" or "-boardingTest" or "-broadsideTest" or "-cannonTest" or "-clothingTest" or
            "-crewTest" or "-crouchTest" or "-cutlassTest" or "-damageTest" or "-repairPreview" or "-deliveryTest" or
            "-fleetTest" or "-healthTest" or "-heldToolTest" or "-helmTest" or "-inventoryTest" or "-lootTest" or
            "-musketTest" or "-pairedBoardingTest" or "-patrolTest" or "-pistolTest" or "-reviveTest" or
            "-rifleFireTest" or "-riflemanTest" or "-sailTest" or "-soloBoardingTest" or "-splinterTest" or "-spyglassTest" or
            "-sprintTest" or "-strapTest" or "-walkTest" or "-wardrobeTest" or "-warshipTest" or "-windTest");
        SharedOcean ocean;
        bool serverBoat,leadShip=true;
        internal bool LeadPatrol=>leadShip;
        internal bool TradeTarget=>!Hull.Lost && (!serverBoat || crew.Count>0);
        int deckRevision;
        ulong owner;
        internal bool IsCaptain => solo || owner==LocalId;
        Scene shotScene;
        JackalTarget target;
        Vector2[] shape;

        void ToCrew(string message,FastBufferWriter data,NetworkDelivery delivery)
        {
            foreach(var id in crew.Keys) network.CustomMessagingManager.SendNamedMessage(message,id,data,delivery);
        }

        // Even a full 38-hand watch and the largest battery use datagrams below 1200 bytes.
        void SendStations<T>(T[] items,bool hires) where T:unmanaged,INetworkSerializeByMemcpy
        {
            int capacity=(1200-13)/FastBufferWriter.GetWriteSize<T>();
            for(int start=0;start<items.Length;start+=capacity)
            {
                using var w=new FastBufferWriter(1200,Allocator.Temp);
                int count=Math.Min(capacity,items.Length-start);
                w.WriteValueSafe(deckRevision);
                w.WriteValueSafe(hires);
                w.WriteValueSafe(start);
                w.WriteValueSafe(count);
                for(int i=start;i<start+count;i++) w.WriteValueSafe(items[i]);
                network.CustomMessagingManager.SendNamedMessage(Stations,snapshotRecipients,w,NetworkDelivery.UnreliableSequenced);
            }
        }

        void ReceiveStations(ulong sender,FastBufferReader r)
        {
            if(!Playing || solo || sender!=NetworkManager.ServerClientId) return;
            r.ReadValueSafe(out int revision);
            if(revision!=deckRevision) return;
            r.ReadValueSafe(out bool hires);
            r.ReadValueSafe(out int start);
            r.ReadValueSafe(out int count);
            if(start<0 || count<1 || start+count>(hires ? Watch.Poses.Length : Battery.Guns.Length)) return;
            for(int i=start;i<start+count;i++)
                if(hires) r.ReadValueSafe(out Watch.Poses[i]);
                else r.ReadValueSafe(out Battery.Guns[i]);
        }

        void RegisterFleetClient()
        {
            var bus=network.CustomMessagingManager;
            bus.RegisterNamedMessageHandler(Stations,ReceiveStations);
            bus.RegisterNamedMessageHandler(Embarked,ReceiveShip);
            bus.RegisterNamedMessageHandler(Nearby,ReceiveNearby);
            bus.RegisterNamedMessageHandler(Profile,Identify);
            bus.RegisterNamedMessageHandler(Contacts,ReadFriends);
        }

        void CloseBoat()
        {
            target?.Close();
            if(shotScene.IsValid() && shotScene.isLoaded) SceneManager.UnloadSceneAsync(shotScene);
        }

        void Activate() => Range.UseHull(target);

        void ChangeVessel(int tier)
        {
            Activate();
            if(BoardingActive) CastOff();
            foreach(var pair in crew) ReleaseSailor(pair.Key,pair.Value);
            Transfer(tier==1 ? null : PirateHull.At(tier));
            shape=PatrolRange.Shape(Vessel);
            deckWalk=OnJackal ? null : new PirateWalk(Vessel,null,Outfit);
            foreach(var pair in crew)
            {
                var p=pair.Value;
                var health=p.Health;
                Respawn(pair.Key,p);
                // Clients stow all equipment when they reset their inventory on the new ship.
                SelectFirearm(p,-1);
                p.Health=health;
            }
        }

        // Send the deck identity before inventories, cuts or any new station assignments.
        void Announce(int revision,ulong departed=0)
        {
            deckRevision=revision;
            RestartTimber();
            nextSend=nextRoster=0;
            using var w=new FastBufferWriter(32,Allocator.Temp);
            w.WriteValueSafe(revision);
            w.WriteValueSafe(owner);
            w.WriteValueSafe(PirateTier);
            w.WriteValueSafe(departed);
            foreach(var p in crew.Values)
            {
                p.SentBag=p.SentChest=p.SentCargo=-1;
            }
            ToCrew(Embarked,w,NetworkDelivery.ReliableFragmentedSequenced);
        }

        void ReceiveShip(ulong sender,FastBufferReader r)
        {
            if(solo || sender!=NetworkManager.ServerClientId) return;
            r.ReadValueSafe(out int revision);
            r.ReadValueSafe(out ulong captain);
            r.ReadValueSafe(out int tier);
            r.ReadValueSafe(out ulong departed);
            if(tier<1 || tier>9) return;
            deckRevision=revision;
            if(captain==owner && tier==PirateTier)
            {
                if(departed!=0 && crew.Remove(departed,out var former))
                {
                    former.Display?.Dispose();
                    if(former.Model) Destroy(former.Model.gameObject);
                }
                return;
            }
            // Drop the previous crew's private inventories and damage history.
            foreach(var p in crew.Values)
            {
                p.Display?.Dispose();
                if(p.Model) Destroy(p.Model.gameObject);
            }
            crew.Clear();
            owner=captain;
            if(Shipyard) Shipyard.ResetVoyage();
            if(InventoryOpen) CloseInventory();
            ResetInventory();
            ClearShips();
            cargo.Reset();
            HideCargo();
            fight=default;
            crossing=default;
            sailing=new Sailing();
            Hull=new HullDamage();
            Battery=new GunBattery(Range);
            ResetHands();
            ConfigureBoarding(null);
            if(tier>1) Transfer(PirateHull.At(tier));
            else
            {
                if(view)
                {
                    view.FitHull(null);
                    GetComponent<GunView>().SwitchBattery();
                }
                Range.JackalHull.Change(null,null);
            }
            aligned=chase=false;
            command=default;
            pitch=StartPitch;
            nextSend=0;
            RemoveNeighbour(captain);
        }

        sealed partial class Neighbour : IDisposable
        {
            internal DockModel Model;
            internal Transform Root;
            internal GunEffects Spray;
            internal Sailing.State State;
            internal int Tier;
            internal float At;
            internal PlankDamage Planks;
            internal readonly List<(PirateModel Model,Item Tool)> Players=new();
            internal void SetHull(int tier,Transform parent,DeckView view)
            {
                Tier=tier;
                if(tier==1)
                {
                    Root=new GameObject("Red Jackal").transform;
                    Root.SetParent(parent,false);
                    var model=ShipFittings.Jackal();
                    model.SetParent(Root,false);
                    foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>())
                    {
                        var paints=renderer.sharedMaterials;
                        string part=renderer.name;
                        for(int i=0;i<paints.Length;i++)
                            paints[i]=view.ShipPaint(paints[i],part);
                        renderer.sharedMaterials=paints;
                    }
                    HangJackal(model,view.Finish);
                    jackalRig=new ClassicMasts(Root,FleetWater.Player(1));
                    Planks=new PlankDamage(Root,view.Finish);
                    view.Stores.Install(Root,"P1",exhibit:false);
                }
                else
                {
                    Model=new DockModel(PirateHull.At(tier).title,DockModel.Unpack(DockModel.Source("P"+tier)),parent,"P"+tier);
                    Root=Model.Root;
                    Model.Rig.Lace(Root,view.Finish);
                    fit=new FleetFit(PirateHull.At(tier));
                    Model.Cloth(fit);
                }
            }
            public void Dispose()
            {
                jackalRig?.Close();
                Planks?.Close();
                if(Spray) UnityEngine.Object.Destroy(Spray.gameObject);
                if(panels!=null) foreach(var p in panels) UnityEngine.Object.Destroy(p.torn);
                if(Model!=null) Model.Dispose();
                else if(Root) UnityEngine.Object.Destroy(Root.gameObject);
            }
        }

        readonly Dictionary<ulong,Neighbour> neighbours=new();
        readonly List<ulong> stale=new();

        void RemoveNeighbour(ulong id)
        {
            if(neighbours.Remove(id,out var n)) n.Dispose();
        }

        void BroadcastPosition(DeckSession viewer)
        {
            // Owner, tier and crew count take 16 bytes. Each sailor adds
            // an id, position, yaw and held item. Reserve all four tears.
            int bytes=16+FastBufferWriter.GetWriteSize<Sailing.State>()+25*crew.Count+
                FastBufferWriter.GetWriteSize<MastState>()+target.Panels*(1+4*sizeof(uint));
            using var w=new FastBufferWriter(bytes,Allocator.Temp);
            w.WriteValueSafe(owner);
            w.WriteValueSafe(PirateTier);
            w.WriteValueSafe(sailing.Ship);
            w.WriteValueSafe(crew.Count);
            foreach(var pair in crew)
            {
                w.WriteValueSafe(pair.Key);
                w.WriteValueSafe(pair.Value.Pose.Feet);
                w.WriteValueSafe(pair.Value.Pose.Yaw);
            }
            WriteCanvas(w);
            // Nearby crews see the carried item, without receiving a bag or combat state.
            foreach(var pair in crew) w.WriteValueSafe(PresentedWeapon(pair.Key,pair.Value).Tool);
            viewer.ToCrew(Nearby,w,w.Length<=1200 ? NetworkDelivery.UnreliableSequenced :
                NetworkDelivery.ReliableFragmentedSequenced);
            viewer.UpdateNeighbour(owner,PirateTier,Hull);
        }

        void ReceiveNearby(ulong sender,FastBufferReader r)
        {
            if(!Playing || solo || sender!=NetworkManager.ServerClientId) return;
            r.ReadValueSafe(out ulong id);
            if(id==owner) return;
            r.ReadValueSafe(out int tier);
            r.ReadValueSafe(out Sailing.State state);
            r.ReadValueSafe(out int count);
            if(!neighbours.TryGetValue(id,out var n) || n.Tier!=tier)
            {
                RemoveNeighbour(id);
                neighbours[id]=n=new Neighbour { Tier=tier };
                if(view) n.SetHull(tier,transform,view);
            }
            n.State=state;
            n.At=Time.unscaledTime;
            if(!view) return;
            for(int i=0;i<count;i++)
            {
                r.ReadValueSafe(out ulong who);
                r.ReadValueSafe(out Vector3 at);
                r.ReadValueSafe(out float yaw);
                if(n.Players.Count<=i) n.Players.Add((new PirateModel(PirateModel.Player,n.Root,(int)who),Item.Empty));
                var model=n.Players[i].Model;
                model.Root.gameObject.SetActive(true);
                model.Root.SetLocalPositionAndRotation(at,Quaternion.Euler(0,yaw,0));
                model.MovePlayer(Vector3.zero,false);
            }
            for(int i=count;i<n.Players.Count;i++) n.Players[i].Model.Root.gameObject.SetActive(false);
            n.ReceiveCanvas(r);
            bool hasTools=r.TryBeginRead(count);
            for(int i=0;i<count;i++)
            {
                Item tool=Item.Empty;
                if(hasTools) r.ReadValueSafe(out tool);
                n.Players[i]=(n.Players[i].Model,tool);
            }
        }

        internal void ShowCompany(FleetWater water,SurfaceWaves waves,Transform viewer)
        {
            stale.Clear();
            foreach(var pair in neighbours)
            {
                var n=pair.Value;
                float age=Time.unscaledTime-n.At;
                if(age>2) { stale.Add(pair.Key); continue; }
                var ship=n.State;
                float dt=Mathf.Min(age,.15f);
                ship.Position+=PatrolBrig.Forward(ship.Heading)*ship.Speed*dt;
                ship.Heading+=ship.TurnRate*dt;
                float offset=n.Model==null ? 0 : Ocean.Level-n.Model.Waterline;
                ship.Motion.x+=offset;
                var frame=new Ocean.Frame(ship);
                var local=Sea.ToDeck(frame.Origin);
                var rotation=Quaternion.Inverse(Sea.Rotation)*frame.Rotation;
                n.Root.SetPositionAndRotation(local,rotation);
                // The simplified crew holds its pose between position updates.
                foreach(var (model,tool) in n.Players)
                {
                    if(!model.Root.gameObject.activeSelf || !model.Wardrobe) continue;
                    model.Wardrobe.CarryTool(tool,Sea.Rotation);
                    model.Wardrobe.Spyglass(tool==Item.Spyglass,false,0);
                }
                n.Trim(Sea.Time,frame.Rotation,ship.Speed,local.sqrMagnitude);
                if(neighbourScars.TryGetValue(pair.Key,out var scar) && scar.Code==n.Tier)
                {
                    n.Planks?.Sync(scar.Hull);
                    n.Model?.Rig.ShowCuts(scar.Hull,n.Model.Root,null);
                }
                var shape=HullWaterline.Player(n.Tier==1 ? null : PirateHull.At(n.Tier),offset);
                int slice=FleetWater.Player(n.Tier);
                if(waves!=null)
                {
                    if(!n.Spray)
                    {
                        n.Spray=new GameObject("Company bow spray").AddComponent<GunEffects>();
                        // GunEffects writes in the observer's deck space.
                        n.Spray.transform.SetParent(view.transform,false);
                    }
                    n.Spray.WaterMasts=n.masts;
                    waves.Hull(false,new UnityEngine.Pose(frame.Origin,frame.Rotation),shape,ship.Speed,
                        ship.Foundering,Sea,viewer,n.Spray,water.Section(slice),n.Model?.Rig,ShipFittings.PirateCanvas.linear);
                }
                if(ship.Foundering<=0)
                    water.Add(local,rotation,shape,slice,ship.Speed,n.Spray);
            }
            foreach(var id in stale) RemoveNeighbour(id);
        }

        void ClearCompany()
        {
            foreach(var n in neighbours.Values) n.Dispose();
            neighbours.Clear();
            neighbourScars.Clear();
            owner=0;
            deckRevision=0;
            friendCode=0;
            friends.Clear();
        }
    }
}
