using PirateGame.Shipwright;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        const string PrizeAction="prize.action", PrizeState="prize.state";
        readonly PrizeCargo cargo=new();
        internal bool Carrying => cargo.Load(LocalId)!=null;
        int inspecting;
        internal Parcel OpenCargo => inspecting==0 ? null : cargo.Find(inspecting);
        int cargoFrame=-1;
        internal bool CargoUsed => cargoFrame==Time.frameCount;
        BoardingDeck VisibleSpan => fight.Bridged ? new BoardingDeck(fight,Sea,Range.Brigs[fight.Ship],gangways) : default;

        static bool Across(BoardingDeck span,Vector3 p) =>
            span.Home(p);

        static Vector3 Location(Parcel box,BoardingDeck span) => box.Data.Place switch {
            Stowage.Enemy or Stowage.Foreign => span.Here(box.Data.Feet),
            Stowage.Plank => span.Plank(box.Data.Feet.x,(int)box.Data.Feet.z),
            _ => box.Data.Feet
        };

        bool Reachable(Parcel box,Vector3 feet,BoardingDeck span)
        {
            if(box==null || box.Held) return false;
            var p=box.Data.Place;
            if(p==Stowage.Rack) return cargo.NearShelf(feet,box.Data.Slot);
            if(p is Stowage.Enemy or Stowage.Foreign or Stowage.Plank && (!span.Won || fight.Recalling))
                return false;
            if(p==Stowage.Enemy)
            {
                var local=span.There(feet);
                var hold=span.Fight.Hold;
                if(span.Fight.Plan?.Merchant==true)
                {
                    var dunnage=local-box.Data.Feet;
                    return Mathf.Abs(local.y-hold.Floor)<.29f &&
                        dunnage.x*dunnage.x+dunnage.z*dunnage.z<=1.85f*1.85f;
                }
                return hold.OnStairs(local) && local.y<hold.Floor+.27f;
            }
            var d=Location(box,span)-feet;
            return Mathf.Abs(d.y)<1.36f && d.sqrMagnitude<2.15f*2.15f;
        }

        Parcel AimCargo()
        {
            var span=VisibleSpan;
            var ray=new Ray(eyes.transform.position,eyes.transform.forward);
            Parcel hit=null;
            float near=3;
            foreach(var box in cargo.Items)
            {
                if(!Reachable(box,LocalFeet,span)) continue;
                var state=box.Data;
                var dir=ray.direction;
                var delta=ray.origin-Location(box,span);
                if(state.Place is Stowage.Enemy or Stowage.Foreign)
                {
                    delta=span.Direction(delta);
                    dir=span.Direction(dir);
                }
                var inv=Quaternion.Euler(0,-state.Yaw,0);
                var size=box.Small ? new Vector3(.68f,.5f,.48f) : new Vector3(.846f,.65f,.66f);
                var bounds=new Bounds(Vector3.up*(size.y*.5f),size);
                if(bounds.IntersectRay(new Ray(inv*delta,inv*dir),out float t) && t<near)
                {
                    hit=box;
                    near=t;
                }
            }
            return hit;
        }

        internal bool FocusedCargo
        {
            get
            {
                if(StationLocked || !Playing || !eyes) return false;
                if(Carrying) return cargo.NearShelf(LocalFeet) &&
                    (cargo.Space(cargo.Load(LocalId),LocalFeet,local:true)>=0 || AimCargo()?.Data.Place==Stowage.Rack);
                var box=AimCargo();
                return box!=null && (box.Data.Place==Stowage.Rack || cargo.Space(box)>=0);
            }
        }

        // Only the id and the observed revision cross the wire. All positions,
        // claims, contents and the side of the plank come from the authority.
        struct CargoRequest : INetworkSerializeByMemcpy
        {
            internal int Id,Revision,Exchange,OtherRevision;
            internal bool SetDown,AtRack;
        }

        bool UseCargo()
        {
            var held=cargo.Load(LocalId);
            var box=held ?? AimCargo();
            if(box==null) return false;
            cargoFrame=Time.frameCount;
            if(box.Data.Place==Stowage.Rack)
            {
                if(!solo && !receivedShelves) return true;
                inspecting=box.Data.Id;
                if(!OpenInventory(false)) inspecting=0;
                return true;
            }
            bool rack=held!=null && cargo.NearShelf(LocalFeet);
            var other=rack ? AimCargo() : null;
            var action=new CargoRequest { Id=box.Data.Id, Revision=box.Data.Revision,
                SetDown=held!=null,AtRack=rack,Exchange=other?.Data.Id ?? 0,OtherRevision=other?.Data.Revision ?? 0 };
            RequestCargo(action);
            return true;
        }

        void RequestCargo(CargoRequest action)
        {
            if(solo) ApplyCargo(LocalId,action);
            else if(network.IsConnectedClient)
            {
                using var writer=new FastBufferWriter(32,Allocator.Temp);
                writer.WriteValueSafe(action);
                network.CustomMessagingManager.SendNamedMessage(PrizeAction,NetworkManager.ServerClientId,
                    writer,NetworkDelivery.ReliableSequenced);
            }
        }

        bool Outward(Parcel box,float facing)
        {
            if(box==null) return false;
            float yaw=box.Data.Yaw;
            if((box.Data.Place is Stowage.Enemy or Stowage.Foreign) && fight.Ahead<0) yaw+=180;
            return Mathf.Abs(Mathf.DeltaAngle(facing,yaw))<90;
        }

        bool ApplyCargo(ulong id,CargoRequest action)
        {
            if(!crew.TryGetValue(id,out var sailor) || sailor.Health.Disabled || Hull.Lost ||
                WorkingCaptain(id) || sailing.Ship.Pilot==id || Battery.Held(id)>=0) return false;
            var box=cargo.Find(action.Id);
            if(box==null || box.Data.Revision!=action.Revision) return false;
            var feet=sailor.Pose.Feet;
            if(!action.SetDown)
            {
                if(!Reachable(box,feet,crossing) || !cargo.Take(box,id,outward:Outward(box,sailor.Pose.Yaw))) return false;
                Hull.Release(id);
                SelectFirearm(sailor,-1);
                if(solo) Equipped=-1;
                return true;
            }
            if(!box.Held || box.Data.Carrier!=id) return false;
            if(action.AtRack)
            {
                if(!cargo.NearShelf(feet)) return false;
                var exchange=cargo.Find(action.Exchange);
                if(exchange!=null && exchange.Data.Revision!=action.OtherRevision) return false;
                return cargo.Shelve(box,exchange,Outward(exchange,sailor.Pose.Yaw),feet);
            }
            SetDown(box,feet,sailor.Pose.Yaw);
            return true;
        }

        void SetDown(Parcel box,Vector3 feet,float yaw)
        {
            if(box==null) return;
            if(!box.Data.Outward) yaw=Mathf.DeltaAngle(0,yaw+180);
            if(Across(crossing,feet))
                cargo.Drop(box,feet,yaw,true);
            else
            {
                int lane=crossing.PathAt(feet);
                var end=crossing.Far(lane);
                if(feet.x*fight.Side<end.x*fight.Side)
                    cargo.Drop(box,new Vector3(Mathf.InverseLerp(crossing.Near(lane).x,end.x,feet.x),0,lane),
                        yaw,false,true);
                else cargo.Drop(box,crossing.There(feet),yaw-(fight.Ahead<0 ? 180 : 0),false);
            }
        }

        void InterruptCargo()
        {
            foreach(var pair in crew)
                if(pair.Value.Health.Disabled)
                    SetDown(cargo.Load(pair.Key),pair.Value.Pose.Feet,pair.Value.Pose.Yaw);
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                var hand=Watch.Poses[i];
                if(hand.Health.Disabled || hand.Recruit==0)
                {
                    if(Across(crossing,hand.Feet)) EndDelivery(i);
                    else SetDown(cargo.Load(CrewWatch.Id(i)),hand.Feet,hand.Facing);
                    trips[i].AfterCastOff=0;
                    trips[i].Pickup=0;
                }
            }
        }

        void FinishCargo()
        {
            foreach(var pair in crew)
            {
                var p=pair.Value.Pose;
                var box=cargo.Load(pair.Key);
                if(box==null) continue;
                if(Across(crossing,p.Feet)) cargo.Retain(box);
                else SetDown(box,p.Feet,p.Yaw);
            }
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                var box=cargo.Load(CrewWatch.Id(i));
                if(box==null || !Across(crossing,Watch.Poses[i].Feet)) continue;
                cargo.Retain(box);
                // Keep walking with this load even after the two ships separate.
                ref var trip=ref trips[i];
                trip.Returning=true;
                if(trip.Goal==Stop.Board) trip.Goal=Stop.Rail;
                trip.AfterCastOff=fight.Side;
                advance[i]=0;
            }
            if(fight.Plan?.Merchant==true) Range.Brigs[fight.Ship].Unloaded=cargo.Taken(fight.Ship);
            cargo.Release();
        }

        void ReceiveCargoAction(ulong sender,FastBufferReader reader)
        {
            if(!network.IsServer || !reader.TryBeginRead(FastBufferWriter.GetWriteSize<CargoRequest>())) return;
            reader.ReadValueSafe(out CargoRequest action);
            ApplyCargo(sender,action);
        }

        // At the rack, reveal only room for the largest salvage yield.
        byte receivedPlankSpace;
        byte ChestPlankSpace => (byte)Mathf.Min(2,Chest.RoomFor(new Stack(Item.Planks)));
        internal int SalvageSpace => solo ? ChestPlankSpace : receivedPlankSpace;

        void SendCargo()
        {
            byte room=ChestPlankSpace;
            foreach(var pair in crew)
            {
                var sailor=pair.Value;
                bool near=cargo.NearShelf(sailor.Pose.Feet);
                if(sailor.SentCargo==cargo.Revision && near==sailor.SentShelves &&
                    (!near || room==sailor.SentPlankSpace)) continue;
                // Up to 24 home parcels and 44 cases on a merchantman.
                // Only snapshots larger than a datagram need fragmentation.
                int parcelBytes=FastBufferWriter.GetWriteSize<Parcel.State>()+(near ? 4+3*Inventory.ParcelSlots : 0);
                using var w=new FastBufferWriter(6+parcelBytes*cargo.Items.Count,Allocator.Temp);
                w.WriteValueSafe(near);
                if(near) w.WriteValueSafe(room);
                w.WriteValueSafe(cargo.Items.Count);
                foreach(var box in cargo.Items)
                {
                    w.WriteValueSafe(box.Data);
                    if(near && box.Data.Place==Stowage.Rack) box.Contents.Write(w);
                }
                network.CustomMessagingManager.SendNamedMessage(PrizeState,pair.Key,w,NetworkDelivery.ReliableFragmentedSequenced);
                sailor.SentCargo=cargo.Revision;
                sailor.SentShelves=near;
                sailor.SentPlankSpace=room;
            }
        }

        bool receivedShelves;
        void ReceiveCargo(ulong sender,FastBufferReader reader)
        {
            if(solo || sender!=NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out receivedShelves);
            if(receivedShelves) reader.ReadValueSafe(out receivedPlankSpace);
            reader.ReadValueSafe(out int count);
            cargo.Items.Clear();
            for(int i=0;i<count;i++)
            {
                var box=new Parcel();
                reader.ReadValueSafe(out box.Data);
                if(receivedShelves && box.Data.Place==Stowage.Rack) box.Contents.Read(reader);
                cargo.Items.Add(box);
            }
            if(Carrying) Equipped=-1;
            if(inspecting!=0)
            {
                if(!receivedShelves || OpenCargo?.Data.Place!=Stowage.Rack) CloseInventory();
                else inventoryPanel?.Refresh();
            }
        }
    }
}
