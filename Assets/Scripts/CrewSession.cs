using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using PirateGame.Shipwright;

namespace PirateGame.Shipwright
{
    internal enum CrewAction : byte { Hire, Refresh, Release, Promote, StandBy, Repair, Fire }

    public sealed partial class Crew
    {
        internal Hand Find(int id)
        {
            for(int i=0;i<roster.Count;i++) if(roster[i].Id==id) return roster[i];
            return null;
        }

        internal bool Apply(CrewAction action,int id,ulong sender=0)
        {
            var hand=Find(id);
            switch(action)
            {
                case CrewAction.Refresh: Refresh(); return true;
                case CrewAction.Hire:
                    foreach(var h in offers)
                        if(h.Id==id && Hire(h)) { h.Owner=sender; return true; }
                    return false;
                case CrewAction.Release: return hand!=null && Dismiss(hand);
                case CrewAction.Promote: return hand!=null && SetMate(hand.IsMate ? null : hand);
                case CrewAction.StandBy: return Assign(hand,Duty.Auto);
                case CrewAction.Repair: return Assign(hand,Duty.Shipwright);
                case CrewAction.Fire: return Assign(hand,Duty.Gunner);
                default: return false;
            }
        }

        // The slow roster travels reliably, separately from the moving deck snapshots.
        internal void Write(FastBufferWriter w,ulong recipient)
        {
            w.WriteValueSafe(Revision);
            w.WriteValueSafe(roster.Count);
            for(int i=0;i<offers.Length+roster.Count;i++)
            {
                var h=i<offers.Length ? offers[i] : roster[i-offers.Length];
                w.WriteValueSafe(h.Id);
                w.WriteValueSafe((byte)h.Appearance);
                w.WriteValueSafe((byte)h.Specialty);
                w.WriteValueSafe((byte)System.Array.IndexOf(traits,h.Trait));
                w.WriteValueSafe((byte)h.Order);
                w.WriteValueSafe(h.IsMate);
                w.WriteValueSafe((float)h.Trust);
                if(i>=offers.Length)
                {
                    w.WriteValueSafe(h.Owner);
                    if(h.Owner==recipient) h.Bag.Write(w);
                    else { w.WriteValueSafe(h.Outfit); w.WriteValueSafe(h.Look); w.WriteValueSafe(h.Strap); w.WriteValueSafe(h.NeedsUnloading); }
                }
                for(int j=0;j<4;j++)
                {
                    w.WriteValueSafe((byte)h.levels[j]);
                    w.WriteValueSafe((float)h.xp[j]);
                }
            }
        }

        internal void Read(FastBufferReader r,ulong recipient)
        {
            r.ReadValueSafe(out int revision);
            r.ReadValueSafe(out int n);
            if(n<0 || n>Limit) return;
            Revision=revision;
            Mate=null;
            for(int i=0;i<offers.Length+n;i++)
            {
                r.ReadValueSafe(out int id);
                r.ReadValueSafe(out byte face);
                r.ReadValueSafe(out byte role);
                r.ReadValueSafe(out byte trait);
                r.ReadValueSafe(out byte order);
                r.ReadValueSafe(out bool mate);
                r.ReadValueSafe(out float trust);
                int berth=i-offers.Length;
                Hand h=berth<0 ? offers[i] : berth<roster.Count ? roster[berth] : null;
                if(h==null || h.Id!=id || h.Appearance!=face || h.Trait!=traits[trait])
                    h=new Hand(random,names[face],face,(Duty)role,traits[trait]) { Id=id };
                if(berth<0) offers[i]=h;
                else if(berth<roster.Count) roster[berth]=h;
                else roster.Add(h);
                h.Order=(Duty)order;
                h.IsMate=mate;
                if(mate) Mate=h;
                h.Trust=trust;
                if(berth>=0)
                {
                    r.ReadValueSafe(out h.Owner);
                    if(!h.PrivateBag && h.Owner!=recipient) h.Bag=Inventory.Hire();
                    h.PrivateBag=h.Owner!=recipient;
                    if(!h.PrivateBag) h.Bag.Read(r);
                    else { r.ReadValueSafe(out h.PublicOutfit); r.ReadValueSafe(out h.PublicLook); r.ReadValueSafe(out h.PublicStrap); r.ReadValueSafe(out h.PublicUnload); }
                }
                for(int j=0;j<4;j++)
                {
                    r.ReadValueSafe(out byte level);
                    r.ReadValueSafe(out float xp);
                    h.levels[j]=level;
                    h.xp[j]=xp;
                }
            }
            while(roster.Count>n) roster.RemoveAt(roster.Count-1);
        }
    }
}

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        const string Orders="crew.orders", Manifest="crew.roster";
        internal Crew Hands {get;private set;}=new();
        internal CrewWatch Watch {get;private set;}=new();
        internal bool CrewReady {get;private set;}
        // Display only. Never overwrite the player's solo preference.
        internal bool ServerKnockback {get;private set;} = true;
        float nextRoster;
        CrewDisplay displayHands;
        internal void GatherHires(System.Collections.Generic.List<PirateModel> models)
        {
            if(displayHands==null) return;
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                var hire=displayHands.Body(i);
                if(hire!=null && hire.Wardrobe) models.Add(hire);
            }
        }
        struct OrderRequest : INetworkSerializeByMemcpy
        {
            public int Recruit, Revision;
            public CrewAction Action;
            public Duty Previous;
        }

        void ResetHands()
        {
            Hands=new Crew();
            Watch=new CrewWatch(this);
            CrewReady=false;
            ServerKnockback=true;
            nextRoster=0;
            displayHands?.Clear();
        }

        internal void GiveOrder(CrewAction action,int id)
        {
            if(!Playing || !CrewReady || BoardingActive || Hull.Lost || LocalHealth.Disabled) return;
            if(solo)
            {
                if(Hands.Apply(action,id,LocalId)) Watch.Sync(Hands,Battery,Hull);
                return;
            }
            if(!network.IsConnectedClient) return;
            using var data=new FastBufferWriter(24,Allocator.Temp);
            data.WriteValueSafe(new OrderRequest { Action=action,Recruit=id,Revision=Hands.Revision,
                Previous=Hands.Find(id)?.Order ?? Duty.Auto });
            network.CustomMessagingManager.SendNamedMessage(Orders,NetworkManager.ServerClientId,data,
                NetworkDelivery.ReliableSequenced);
        }

        void TakeOrder(ulong sender, FastBufferReader reader)
        {
            if(!network.IsServer || BoardingActive || !crew.TryGetValue(sender,out var sailor) || sailor.Health.Disabled || Hull.Lost ||
               !reader.TryBeginRead(FastBufferWriter.GetWriteSize<OrderRequest>())) return;
            reader.ReadValueSafe(out OrderRequest request);
            // Independent orders can arrive in one tick. Conflicting choices need fresh state.
            bool job=request.Action==CrewAction.StandBy || request.Action==CrewAction.Repair || request.Action==CrewAction.Fire;
            if(request.Revision!=Hands.Revision &&
                (!job || Hands.Find(request.Recruit)?.Order!=request.Previous)) return;
            if(!Hands.Apply(request.Action,request.Recruit,sender)) return;
            Watch.Sync(Hands,Battery,Hull);
            SendRoster();
        }

        void SendRoster()
        {
            foreach(var id in crew.Keys)
            {
                using var w=new FastBufferWriter(321+Hands.Limit*(48+3*Inventory.Personal),Allocator.Temp);
                w.WriteValueSafe(deckRevision);
                Hands.Write(w,id);
                // Optional trailing field for the read-only Knockback setting.
                w.WriteValueSafe(Melee.Knockback);
                network.CustomMessagingManager.SendNamedMessage(Manifest,id,w,NetworkDelivery.ReliableFragmentedSequenced);
            }
            nextRoster=Time.fixedTime+1;
        }

        void ReadRoster(ulong sender, FastBufferReader reader)
        {
            if(solo || sender!=NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out int revision);
            if(revision!=deckRevision) return;
            int old=Hands.Revision;
            Hands.Read(reader,LocalId);
            if(reader.Position < reader.Length)
            {
                reader.ReadValueSafe(out bool knockback);
                ServerKnockback=knockback;
            }
            if(ManagingCrew && old!=Hands.Revision) SyncManagedHire();
            CrewReady=true;
            if(Shipyard) Shipyard.SyncRoster(old!=Hands.Revision);
        }
    }
}
