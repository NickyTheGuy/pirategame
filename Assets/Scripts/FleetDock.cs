using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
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
            eyes.fieldOfView=75;
            eyes.transform.SetPositionAndRotation(sailor.Pose.Feet+Vector3.up*EyeHeight,Quaternion.Euler(pitch,0,0));
            Shipyard.Toggle();
            HelmView();
            return true;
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
        readonly List<(DockModel ship,Vector3 anchor,Quaternion heading)> exhibits=new();
        internal int DisplayCount => exhibits.Count;

        // One pair at a time, decoded off the main thread. A gap straight ahead
        // leaves the live patrol and its approach lane clear of the displays.
        IEnumerator LaunchDisplays()
        {
            while(!session.IsSolo) yield return null;
            for(int i=0;i<9;i++)
            for(int side=-1;side<=1;side+=2)
            {
                string key = (side<0 ? "B" : "S")+(i+1);
                var bytes=DockModel.Source(key);
                var job=Task.Run(()=>DockModel.Unpack(bytes));
                while(!job.IsCompleted) yield return null;
                var model=new DockModel((side<0 ? "British T" : "Spanish T")+(i+1),job.Result,transform);
                model.Root.gameObject.SetActive(false);
                // Display meshes keep the Blender origin. Combat plans put
                // the waist at zero. Align their waterlines before instancing.
                var plan = WarshipPlan.Get((side < 0 ? 0 : 10) + i + 1);
                float rise = plan == null ? 0 : model.Waterline - plan.water;
                model.Stores = Stores.Install(model.Root, key, rise);
                var berth=Gunnery.PatrolRange.Displays[exhibits.Count];
                var anchor=new Vector3(berth.at.x,Ocean.Level-model.Waterline,berth.at.y);
                exhibits.Add((model,anchor,Quaternion.Euler(0,berth.heading,0)));
                yield return null;
            }
        }

        void ShowDisplays(Ocean.Frame sea)
        {
            var inverse=Quaternion.Inverse(sea.Rotation);
            foreach (var (ship,anchor,heading) in exhibits)
            {
                var p=sea.ToDeck(sea.Float(anchor));
                var range=Vector3.Distance(p,viewer.position);
                bool show=session.Playing && session.IsSolo && range<1200;
                if(ship.Root.gameObject.activeSelf!=show) ship.Root.gameObject.SetActive(show);
                if (!show) continue;
                ship.Detail(range);
                ship.Root.SetPositionAndRotation(p,inverse*heading);
            }
        }

        internal void FitHull(PirateHull ship)
        {
            if (ship==null && fitted==null) return;
            var next=ship==null ? null : new DockModel(ship.title,
                DockModel.Unpack(DockModel.Source("P"+ship.tier)),transform);
            fittedStores=next==null ? null : Stores.Live(next.Root,"P"+ship.tier);
            fitted?.Dispose();
            fitted=next;
            Ship.gameObject.SetActive(ship==null);
            if (fittedMask) Destroy(fittedMask);
            if (ship==null)
            {
                ocean.SetTexture("_HoldWidths",holdWidths);
                ocean.SetVector("_HoldBounds",new Vector4(DeckLayout.Stern,DeckLayout.Bow,DeckLayout.Hold,0));
                return;
            }
            const int cols=192,rows=64;
            float half=ship.length*.5f;
            var profile=new Vector4[cols*rows];
            for(int j=0;j<rows;j++)
            for(int i=0;i<cols;i++)
            {
                float z=Mathf.Lerp(-half,half,i/(cols-1f));
                float width=ship.HalfWidth(z)-.09f-.30f*j/(rows-1f);
                profile[cols*j+i]=new Vector4(width,-half+.15f,half-.15f,0);
            }
            fittedMask=new Texture2D(cols,rows,TextureFormat.RGBAFloat,false,true)
                {wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            fittedMask.SetPixelData(profile,0);
            fittedMask.Apply(false,true);
            ocean.SetTexture("_HoldWidths",fittedMask);
            ocean.SetVector("_HoldBounds",new Vector4(-half,half,-2.49f,0));
        }

        void CloseDock()
        {
            Stores?.Dispose();
            foreach(var berth in exhibits) berth.ship.Dispose();
            exhibits.Clear();
            fitted?.Dispose();
            if(fittedMask) Destroy(fittedMask);
        }
    }
}
