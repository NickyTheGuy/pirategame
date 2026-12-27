using System.Collections.Generic;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly Dictionary<int,Transform> parcels=new();
        readonly List<int> departed=new();
        Transform homeShelf, enemyShelf;
        PirateModel sleeves;
        Mesh carryMesh;

        void HideCargo()
        {
            if(homeShelf) homeShelf.gameObject.SetActive(false);
            if(enemyShelf) enemyShelf.gameObject.SetActive(false);
            if(sleeves!=null) sleeves.Root.gameObject.SetActive(false);
            foreach(var item in parcels.Values) Destroy(item.gameObject);
            parcels.Clear();
        }

        void DrawCargo()
        {
            if(!homeShelf)
            {
                homeShelf=CargoRack.Build(transform,view.Finish);
                homeShelf.SetPositionAndRotation(PrizeCargo.Rack,PrizeCargo.Facing);
            }
            homeShelf.gameObject.SetActive(!Hull.Lost);
            var span=VisibleSpan;
            var tilt=Quaternion.identity;
            if(span.Won)
            {
                if(!enemyShelf)
                {
                    enemyShelf=CargoRack.Build(transform,view.Finish);
                    var lamp=new GameObject("Prize hold light").AddComponent<Light>();
                    lamp.transform.SetParent(enemyShelf,false);
                    lamp.transform.localPosition=new Vector3(-.55f,1.76f,1.17f);
                    lamp.color=new Color(1,.72f,.39f);
                    lamp.intensity=3;
                    lamp.range=5;
                }
                tilt=fight.Relative(Sea,Range.Brigs[fight.Ship]).rotation;
                enemyShelf.SetPositionAndRotation(span.Here(new PrizeHold(fight.Tier).Station),tilt);
            }
            if(enemyShelf) enemyShelf.gameObject.SetActive(span.Won);
            if(sleeves!=null) sleeves.Root.gameObject.SetActive(Carrying && !Surveying);
            departed.Clear();
            foreach(var pair in parcels)
                if(cargo.Find(pair.Key)==null) departed.Add(pair.Key);
            foreach(int id in departed)
            {
                Destroy(parcels[id].gameObject);
                parcels.Remove(id);
            }
            foreach(var box in cargo.Items)
            {
                var b=box.Data;
                if(!parcels.TryGetValue(b.Id,out var item))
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
                    item.SetPositionAndRotation(Location(box,span),basis*Quaternion.Euler(0,b.Yaw,0));
                    continue;
                }
                PirateModel model=null;
                if(b.Carrier==LocalId && !Surveying)
                {
                    if(sleeves==null)
                    {
                        sleeves=new PirateModel(PirateModel.Player,eyes.transform,armsOnly:true);
                        carryMesh=sleeves.CarrySleeves();
                    }
                    sleeves.Dress(Bag?.Outfit ?? 0,face:LocalFace);
                    sleeves.Root.localPosition=new Vector3(0,-EyeHeight+.095f,.065f);
                    sleeves.Root.localRotation=Quaternion.identity;
                    sleeves.Pose(TaskAtSea.Ready,Time.time,Time.deltaTime);
                    model=sleeves;
                }
                else if(crew.TryGetValue(b.Carrier,out var sailor)) model=sailor.Figure?.Rig;
                else for(int i=0;i<Crew.Capacity;i++)
                    if(CrewWatch.Id(i)==b.Carrier) model=displayHands.Body(i);
                item.gameObject.SetActive(model!=null);
                model?.LiftCargo(item,box.Small);
            }
        }
    }
}
