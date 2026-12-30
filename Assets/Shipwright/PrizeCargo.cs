using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal enum Freight : byte { Rum, NavalStores, Munitions, CashCrops, TreasureChest }
    internal enum Stowage : byte { Enemy, Held, Loose, Foreign, Plank, Rack, Deck }

    // A parcel has one physical location and one inventory throughout a voyage.
    // Only the authority generates and changes the manifest.
    internal sealed class Parcel
    {
        internal struct State : INetworkSerializeByMemcpy
        {
            internal int Id, Origin, Source, Slot, Revision;
            internal Freight Kind;
            internal Stowage Place;
            // Which face the sailor picked up. Kept through carry and
            // set-down, including on peers that missed the original lift.
            internal bool Outward;
            internal ulong Carrier;
            internal Vector3 Feet;
            internal float Yaw;
        }
        internal State Data;
        // A failed trip stays available to players. Don't immediately send
        // another porter down the same blocked route with this parcel.
        internal bool Deferred;
        internal readonly Inventory Contents;
        internal Parcel(Inventory contents=null) => Contents=contents ?? Inventory.Parcel();
        internal bool Small => Data.Kind==Freight.TreasureChest;
        internal bool Empty => Contents.Used(0,Contents.Capacity)==0;
        internal int PlankYield => Small ? 1 : 2;
        internal bool Home => Data.Origin<0;
        internal bool Held => Data.Place==Stowage.Held;
        internal string Title => Data.Kind switch {
            Freight.CashCrops=>"Cash crops",Freight.NavalStores=>"Naval stores",
            Freight.TreasureChest=>"Treasure chest",_=>Data.Kind.ToString()
        };
    }

    internal sealed class PrizeCargo
    {
        internal const int Shelves=6, Capacity=Shelves+2;
        internal static readonly Vector3 Rack=new(1.26f,DeckLayout.Hold,-2.83f);
        internal static readonly Quaternion Facing=Quaternion.Euler(0,-90,0);
        internal static Vector3 Stowed(int slot) => slot<Shelves ?
            Rack+Facing*PrizeHold.Berth(slot) : new Vector3((slot==Shelves ? -1 : 1)*.94f,0,5.47f);
        internal static bool ByRack(Vector3 p) => Mathf.Abs(p.y-DeckLayout.Hold)<.05f &&
            p.x>=-.34f && p.x<1 && Mathf.Abs(p.z-Rack.z)<1.64f;

        internal readonly List<Parcel> Items=new();
        PirateHull hull;
        internal Vector3 Shelf => hull?.Shelf ?? Rack;
        internal Vector3 Berth(int slot) => hull==null ? Stowed(slot) : slot<Shelves ?
            Shelf+Facing*PrizeHold.Berth(slot) : new Vector3(slot==Shelves ? -1 : 1,0,
                hull.tier==2 ? -5.74f : hull.tier<5 ? -6.39f : -1.05f);
        internal bool NearShelf(Vector3 feet) => hull==null ? ByRack(feet) :
            Mathf.Abs(feet.y-Shelf.y)<.06f && Mathf.Abs(feet.z-Shelf.z)<1.66f &&
            feet.x<Shelf.x && feet.x>Shelf.x-1.86f;

        internal void Fit(PirateHull nextHull)
        {
            hull=nextHull;
            // Only secured prizes travel. Preserve the same parcel, stock,
            // reservation and source history, even when the rack moves.
            foreach(var box in Items)
                if(box.Home && box.Data.Slot>=0) Stow(box);
        }

        readonly int[] generation=new int[PatrolBrig.Count], taken=new int[PatrolBrig.Count];
        internal int Revision { get; private set; }
        int next;
        internal void Reset()
        {
            Items.Clear();
            System.Array.Clear(taken,0,taken.Length);
            next=0;
            Revision++;
        }

        internal void Board(int ship,int life,WarshipPlan plan=null)
        {
            if(generation[ship]!=life) { generation[ship]=life; taken[ship]=0; }
            var hold=new PrizeHold(ship/2,plan);
            for(int i=0;i<Shelves;i++)
            {
                if((taken[ship]&(1<<i))!=0) continue;
                var kind=(Freight)Mathf.Min(i,4);
                Items.Add(new Parcel(TradeGoods.Load(kind,ship,life,i)) { Data=new Parcel.State {
                    Id=++next, Origin=ship, Source=i, Slot=-1, Kind=kind,
                    Feet=hold.Station+PrizeHold.Berth(i), Place=Stowage.Enemy
                }});
            }
            Revision++;
        }
        internal bool Withdraw(int id,int revision,int slot,Inventory bag,Vector3 feet,bool single)
        {
            var box=Find(id);
            if(box==null || box.Data.Place!=Stowage.Rack || box.Data.Revision!=revision ||
                !NearShelf(feet) || !bag.TakeFrom(box.Contents,slot,single)) return false;
            box.Data.Revision=++Revision;
            return true;
        }

        internal bool BreakDown(int id,int revision,Inventory bag,Inventory chest,Vector3 feet)
        {
            var box=Find(id);
            if(box==null || box.Data.Place!=Stowage.Rack || box.Data.Revision!=revision ||
                !NearShelf(feet) || !box.Empty || !Inventory.RecoverPlanks(box.PlankYield,bag,chest)) return false;
            Items.Remove(box);
            foreach(var other in Items) other.Deferred=false;
            Revision++;
            return true;
        }

        internal void ForfeitLoot()
        {
            // Preserve source history so paid cargo cannot appear a second time.
            for(int i=Items.Count-1;i>=0;i--)
            {
                var box=Items[i];
                if(!box.Home || !box.Contents.ForfeitLoot()) continue;
                box.Data.Revision=++Revision;
                if(box.Empty) Items.RemoveAt(i);
            }
        }

        internal void Release()
        {
            Items.RemoveAll(p=>!p.Home || p.Data.Place is Stowage.Plank or Stowage.Foreign);
            Revision++;
        }
        internal Parcel Find(int id)
        {
            foreach(var box in Items) if(box.Data.Id==id) return box;
            return null;
        }
        internal Parcel Load(ulong id)
        {
            if(id!=0) foreach(var box in Items) if(box.Data.Carrier==id) return box;
            return null;
        }

        // Reserve a destination on pickup. Two sailors at the last space
        // cannot both start a run. Always prefer a newly freed shelf.
        internal int Space(Parcel except=null,Vector3? near=null,bool deckOnly=false)
        {
            int used=0;
            foreach(var box in Items)
                if(box!=except && box.Data.Slot>=0) used|=1<<box.Data.Slot;
            int best=-1;
            float distance=float.PositiveInfinity;
            for(int i=deckOnly ? Shelves : 0;i<Capacity;i++)
            {
                if(i==Shelves && best>=0) break;
                if((used&(1<<i))!=0) continue;
                if(!near.HasValue) return i;
                var offset=Berth(i)-near.Value;
                // Both tiers of a column are accessible from the same stance.
                float d=offset.x*offset.x+offset.z*offset.z;
                if(d>=distance) continue;
                best=i;
                distance=d;
            }
            return best;
        }

        internal void ReserveNearest(Parcel box,Vector3 near)
        {
            int slot=Space(box,near);
            if(slot<0 || slot==box.Data.Slot) return;
            box.Data.Slot=slot;
            box.Data.Revision=++Revision;
        }

        internal void LeaveOnDeck(Parcel box,Vector3 feet)
        {
            box.Deferred=true;
            int slot=Space(box,feet,true);
            if(slot>=0)
            {
                box.Data.Slot=slot;
                Stow(box);
                return;
            }
            // Both deck berths are spoken for. Keep the parcel's existing
            // capacity reservation and put it clear of the hatch and guns.
            int berth=box.Data.Slot;
            var point=new Vector3(berth%2==0 ? -.49f : .49f,0,-6.82f+.82f*(berth/2));
            Drop(box,point,180,true);
        }
        // A dropped load may already have a shelf reserved. Count that space
        // as available to its own carrier, just as for a manual pickup.
        internal Parcel DeckLoad()
        {
            foreach(var box in Items)
            {
                if(box.Deferred) continue;
                if(box.Data.Place!=Stowage.Deck &&
                    !(box.Data.Place==Stowage.Loose && box.Data.Feet.y>=0)) continue;
                int slot=Space(box);
                if(slot>=0 && slot<Shelves) return box;
            }
            return null;
        }

        internal bool Take(Parcel box,ulong id,Vector3? near=null,bool outward=false)
        {
            if(id==0 || box==null || box.Held || box.Data.Place==Stowage.Rack || Load(id)!=null) return false;
            int slot=Space(box,near);
            if(slot<0) return false;
            box.Deferred=false;
            ref var b=ref box.Data;
            b.Slot=slot;
            b.Carrier=id;
            b.Outward=outward;
            b.Place=Stowage.Held;
            b.Revision=++Revision;
            return true;
        }
        void Secure(Parcel box)
        {
            if(box.Home) return;
            ref var b=ref box.Data;
            taken[b.Origin]|=1<<b.Source;
            b.Origin=-1;
        }
        internal void Retain(Parcel box)
        {
            Secure(box);
            box.Data.Revision=++Revision;
        }
        void PutDown(Parcel box)
        {
            box.Data.Carrier=0;
            box.Data.Revision=++Revision;
        }
        // Exchange the carrier's overflow reservation for one occupied berth.
        // The displaced parcel stays sealed and in that same sailor's hands.
        internal bool Shelve(Parcel box,Parcel exchange,bool outward=false)
        {
            if(!box.Held) return false;
            int slot=Space(box);
            if(slot<Shelves) box.Data.Slot=slot;
            else
            {
                if(exchange==null || exchange.Data.Place!=Stowage.Rack) return false;
                exchange.Data.Place=Stowage.Held;
                exchange.Data.Carrier=box.Data.Carrier;
                exchange.Data.Outward=outward;
                exchange.Data.Revision=++Revision;
                (box.Data.Slot,exchange.Data.Slot)=(exchange.Data.Slot,box.Data.Slot);
            }
            Stow(box);
            return true;
        }
        internal void Stow(Parcel box)
        {
            Secure(box);
            PutDown(box);
            ref var b=ref box.Data;
            b.Place=b.Slot<Shelves ? Stowage.Rack : Stowage.Deck;
            b.Feet=Berth(b.Slot);
            b.Yaw=b.Slot<Shelves ? (b.Outward ? 90 : -90) : 180;
        }
        internal void Drop(Parcel box,Vector3 point,float yaw,bool aboard,bool plank=false)
        {
            ref var b=ref box.Data;
            if(aboard) Secure(box);
            else if(!box.Home) b.Slot=-1;
            PutDown(box);
            b.Place=plank ? Stowage.Plank : aboard ? Stowage.Loose : Stowage.Foreign;
            b.Feet=point;
            b.Yaw=yaw;
        }
    }
}
