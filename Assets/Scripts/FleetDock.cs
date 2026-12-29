using System.Collections;
using System.Collections.Generic;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        PirateWalk deckWalk;
        internal int PirateTier => sailing.Hull?.tier ?? 1;
        internal bool OnJackal => sailing.Hull==null;

        internal bool BoardPirate(int tier)
        {
            if (!solo || !Playing || !Shipyard.IsOpen || tier<1 || tier>9 || tier==PirateTier ||
                BoardingActive || Carrying || Piloting || LocalGun>=0 || Hull.Lost || LocalHealth.Disabled ||
                !crew.TryGetValue(LocalId,out var sailor)) return false;

            ChangeSoloShip(tier,sailor);
            return true;
        }

        void ChangeSoloShip(int tier,Sailor sailor)
        {
            var next=tier==1 ? null : PirateHull.At(tier);
            Transfer(next);
            deckWalk=next==null ? null : new PirateWalk(next,null,Outfit);
            HideCargo();
            displayHands.Clear();
            command=default;
            pitch=9;
            sailor.Pose=new Pose { Feet=next?.spawn ?? FreeSpawn(LocalId,DeckLayout.Spawn(LocalId)) };
            sailor.BeforeHelm=sailor.Pose.Feet;
            sailor.Input=default;
            sailor.LastInput=Time.time;
            sailor.Kick=default;
            sailor.Motion=new DeckLayout.Motion { Blocked=(from,to)=>Blocked(LocalId,from,to) };
            aligned=chase=false;
            eyes.fieldOfView = Options.Fov;
            eyes.transform.SetPositionAndRotation(sailor.Pose.Feet+Vector3.up*EyeHeight,Quaternion.Euler(pitch,0,0));
            if(Shipyard.IsOpen) Shipyard.Toggle();
            HelmView();
        }
    }

    public sealed partial class DeckView
    {
        internal DeckStores Stores { get; private set; }
        DockModel fitted;
        StoreBatch jackalStores, fittedStores;
        internal StoreBatch ActiveStores => fitted==null ? jackalStores : fittedStores;
        Texture2D fittedMask;
        internal float WaterlineOffset => fitted==null ? 0 : Ocean.Level-fitted.Waterline;
        readonly List<(DockModel ship,PatrolBrig mooring,float deckHeight)> exhibits=new();
        internal int DisplayCount => exhibits.Count;
        readonly FleetExhibition exhibition=new();
        DockModel launching;
        internal int DisplayCrew=>exhibition.Total;

        // Decode the next display while this one's mesh and texture uploads
        // are spread over several frames. Only show complete ships and crews.
        IEnumerator LaunchDisplays()
        {
            while(!session.IsSolo) yield return null;
            var job=DockModel.DecodeDisplay("B1");
            for(int i=0;i<9;i++)
            for(int side=-1;side<=1;side+=2)
            {
                var key=(side<0 ? "B" : "S")+(i+1);
                while(!job.IsCompleted) yield return null;
                var model=launching=new DockModel((side<0 ? "British T" : "Spanish T")+(i+1),
                    job.Result.data,transform,key,prepared:job.Result.rig);
                job=side<0 ? DockModel.DecodeDisplay("S"+(i+1)) :
                    i<8 ? DockModel.DecodeDisplay("B"+(i+2)) : null;
                yield return null;
                while(!model.Prepare()) yield return null;
                yield return null;
                // Display meshes keep the Blender origin. Combat plans put
                // the waist at zero. Align their waterlines before instancing.
                var plan = WarshipPlan.Get((side < 0 ? 0 : 10) + i + 1);
                float rise = plan == null ? 0 : model.Waterline - plan.water;
                model.Stores = Stores.Install(model.Root, key, rise);
                var berth=Gunnery.PatrolRange.Displays[exhibits.Count];
                int code=(side<0 ? 0 : 10)+i+1;
                var mooring=PatrolBrig.Fresh();
                mooring.Commission(Gunnery.PatrolRange.Berth(code),code);
                mooring.Position=berth.at;
                mooring.Heading=berth.heading;
                exhibition.Muster(model,code,session.Range);
                float height=mooring.Plan==null ? 0 : model.Waterline-mooring.Plan.water;
                exhibits.Add((model,mooring,height));
                launching=null;
                yield return null;
            }
        }

        void ShowDisplays(Ocean.Frame sea)
        {
            var inverse=Quaternion.Inverse(sea.Rotation);
            float scale=DetailScale(viewCamera);
            foreach (var (ship,mooring,height) in exhibits)
            {
                var pose=mooring.At(sea.Time);
                var p=sea.ToDeck(pose.position-pose.rotation*Vector3.up*height);
                var range=Vector3.Distance(p,viewer.position);
                bool show=session.Playing && session.IsSolo && range<1200;
                if(ship.Root.gameObject.activeSelf!=show) ship.Root.gameObject.SetActive(show);
                if (!show) continue;
                float detailRange=range*scale;
                ship.Detail(detailRange);
                if(detailRange<165) ship.Rig.Wave(sea.Time,pose.rotation,0,detailRange);
                ship.Root.SetPositionAndRotation(p,inverse*pose.rotation);
                exhibition.Show(ship,range);
            }
        }

        internal void FitHull(PirateHull ship)
        {
            if (ship==null && fitted==null) return;
            var next=ship==null ? null : new DockModel(ship.title,
                DockModel.Unpack(DockModel.Source("P"+ship.tier)),transform,"P"+ship.tier);
            fittedStores=next==null ? null : Stores.Live(next.Root,"P"+ship.tier);
            fitted?.Dispose();
            fitted=next;
            Ship.gameObject.SetActive(ship==null);
            if (fittedMask) Destroy(fittedMask);
            if (ship==null)
            {
                ocean.SetTexture("_HoldWidths",holdWidths);
                ocean.SetVector("_ProfileStep",new Vector4(1f/holdWidths.width,1f/holdWidths.height,0,0));
                ocean.SetVector("_HoldBounds",new Vector4(DeckLayout.Stern,DeckLayout.Bow,DeckLayout.Hold,0));
                return;
            }
            fittedMask=FleetWater.Shell(fitted.Probes[0],ship.length,-2.69f);
            FleetWater.Bind(ocean,fittedMask,"_HoldWidths","_HoldBounds",ship.length,-2.69f);
            ocean.SetVector("_ProfileStep",new Vector4(1f/fittedMask.width,1f/fittedMask.height,0,0));
        }

        void CloseDock()
        {
            launching?.Dispose();
            Stores?.Dispose();
            foreach(var berth in exhibits) berth.ship.Dispose();
            exhibits.Clear();
            exhibition.Dispose();
            fitted?.Dispose();
            if(fittedMask) Destroy(fittedMask);
        }
    }
}
