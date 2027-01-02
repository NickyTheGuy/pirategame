using System.Collections.Generic;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly Dictionary<int,Transform> parcels=new();
        readonly Dictionary<int,VoyageMotion> porters=new();
        readonly List<int> departed=new();
        Transform homeShelf, enemyShelf, portShelf;
        int portColumns;
        List<Parcel> drawnCargo;
        static readonly Quaternion PortFacing=Quaternion.Euler(0,90,0);
        PirateModel sleeves;
        Mesh carryMesh;

        void HideCargo()
        {
            if(tradeLight) tradeLight.gameObject.SetActive(false);
            if(homeShelf) homeShelf.gameObject.SetActive(false);
            if(enemyShelf) enemyShelf.gameObject.SetActive(false);
            if(portShelf) portShelf.gameObject.SetActive(false);
            if(sleeves!=null) sleeves.Root.gameObject.SetActive(false);
            handParcel=0;
            foreach(var item in parcels.Values)
            {
                item.gameObject.SetActive(false);
                Destroy(item.gameObject);
            }
            parcels.Clear();
            porters.Clear();
        }

        internal bool ShowingPrize(int slot)=>VisibleSpan.Won && fight.Ship==slot;
        Transform tradeLight;

        void DrawCargo()
        {
            // A hull change can bring a different manifest with the same
            // parcel numbers. Discard only the previous visual instances.
            if(drawnCargo!=cargo.Items)
            {
                HideCargo();
                drawnCargo=cargo.Items;
            }
            if(!homeShelf) homeShelf=CargoRack.Build(transform,view.Stores);
            homeShelf.SetPositionAndRotation(cargo.Shelf,PrizeCargo.Facing);
            homeShelf.gameObject.SetActive(!Hull.Lost);
            if(cargo.Columns>0)
            {
                if(!portShelf) portShelf=CargoRack.Build(transform,view.Stores,cargo.Columns);
                else if(portColumns!=cargo.Columns)
                    portShelf.GetComponent<MeshFilter>().sharedMesh=view.Stores.PrizeRack(cargo.Columns);
                portColumns=cargo.Columns;
                portShelf.SetPositionAndRotation(cargo.PortShelf,PortFacing);
            }
            if(portShelf) portShelf.gameObject.SetActive(cargo.Columns>0 && !Hull.Lost);
            var span=VisibleSpan;
            var tilt=Quaternion.identity;
            bool trade=span.Won && fight.Plan?.Merchant==true;
            if(tradeLight) tradeLight.gameObject.SetActive(trade);
            if(trade)
            {
                tilt=fight.Relative(Sea,Range.Brigs[fight.Ship]).rotation;
                if(!tradeLight)
                {
                    var lamp=new GameObject("Hold lantern").AddComponent<Light>();
                    tradeLight=lamp.transform;
                    tradeLight.SetParent(transform,false);
                    lamp.color=new Color(1,.76f,.48f);
                    lamp.intensity=4;
                    lamp.range=9;
                }
                tradeLight.position=span.Here(Vector3.up*(fight.Hold.Floor+1.8f));
            }
            else if(span.Won)
            {
                if(!enemyShelf)
                {
                    enemyShelf=CargoRack.Build(transform,view.Stores);
                    var lamp=new GameObject("Prize hold light").AddComponent<Light>();
                    lamp.transform.SetParent(enemyShelf,false);
                    lamp.transform.localPosition=new Vector3(-.55f,1.76f,1.17f);
                    lamp.color=new Color(1,.72f,.39f);
                    lamp.intensity=3;
                    lamp.range=5;
                }
                tilt=fight.Relative(Sea,Range.Brigs[fight.Ship]).rotation;
                enemyShelf.SetPositionAndRotation(span.Here(fight.Hold.Station),tilt);
            }
            if(enemyShelf) enemyShelf.gameObject.SetActive(span.Won && !trade);
            if(handParcel!=0)
            {
                var previous=cargo.Find(handParcel);
                if(previous==null || Surveying || (previous.Held ? previous.Data.Carrier!=LocalId :
                    Carrying || StationLocked || InventoryOpen || WorkingByHand || InHand!=Item.Empty))
                    ReleaseParcel();
            }
            departed.Clear();
            foreach(var pair in parcels)
                if(cargo.Find(pair.Key)==null) departed.Add(pair.Key);
            foreach(int id in departed)
            {
                Destroy(parcels[id].gameObject);
                parcels.Remove(id);
                porters.Remove(id);
            }
            foreach(var box in cargo.Items)
            {
                var b=box.Data;
                bool known=parcels.TryGetValue(b.Id,out var item);
                if(!known)
                {
                    item=parcels[b.Id]=new GameObject(b.Kind.ToString()).transform;
                    item.SetParent(transform,false);
                    Instantiate(Resources.Load<GameObject>("Cargo/"+b.Kind),item,false);
                }
                if(!box.Held)
                {
                    bool away=b.Place is Stowage.Foreign or Stowage.Enemy;
                    item.gameObject.SetActive(span.Won || !away && b.Place!=Stowage.Plank);
                    var basis=away ? tilt : Quaternion.identity;
                    var pose=new UnityEngine.Pose(Location(box,span),basis*Quaternion.Euler(0,b.Yaw,0));
                    var destination=b.Place!=Stowage.Rack ? null : cargo.Port(b.Slot) ? portShelf : homeShelf;
                    bool upper=cargo.Upper(b.Slot);
                    if(b.Id==handParcel && item.gameObject.activeSelf)
                        PutDown(box.Small,item,pose,destination,upper);
                    else if(item.gameObject.activeSelf && porters.TryGetValue(b.Id,out var porter) &&
                        porter && porter.Stow(item,pose,destination!=null,upper)) continue;
                    else
                    {
                        porters.Remove(b.Id);
                        if(b.Id==handParcel) ReleaseParcel();
                        item.SetPositionAndRotation(pose.position,pose.rotation);
                    }
                    continue;
                }
                var rack=!box.Home && span.Won && (b.Feet-fight.Hold.Position(b.Source)).sqrMagnitude<.01f;
                var stored=rack ? new UnityEngine.Pose(span.Here(b.Feet),tilt*Quaternion.Euler(0,b.Yaw,0)) : default;
                PirateModel model=null;
                if(b.Carrier==LocalId && !Surveying)
                {
                    porters.Remove(b.Id);
                    LiftLocal(box,item,known && item.gameObject.activeSelf,rack,stored);
                    continue;
                }
                else if(crew.TryGetValue(b.Carrier,out var sailor)) model=sailor.Figure?.Rig;
                else for(int i=0;i<Watch.Poses.Length;i++)
                    if(CrewWatch.Id(i)==b.Carrier) model=displayHands.Body(i);
                bool here=known && item.gameObject.activeSelf;
                item.gameObject.SetActive(model!=null);
                if(model!=null && model.Wardrobe && model.Wardrobe.Motion &&
                    model.Wardrobe.Motion.Hoist(item,box.Small,here,rack,stored,b.Source>=3,b.Outward))
                    porters[b.Id]=model.Wardrobe.Motion;
                else
                {
                    porters.Remove(b.Id);
                    model?.LiftCargo(item,box.Small);
                }
            }
        }
    }
}
