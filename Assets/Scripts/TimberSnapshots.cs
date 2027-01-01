using System.Collections.Generic;
using PirateGame.Shipwright;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Keep the existing five recent hits in the fast patrol sample. A
        // reliable delta carries older cuts, repeat hits and repairs without
        // taking any room from the 1200 byte watch and station packets.
        const string TimberMessage="deck.timber";
        const int BatchCuts=24, CutBytes=40;
        struct SentTimber
        {
            internal HullDamage Hull;
            internal int Revision;
        }
        readonly SentTimber[] sentPatrol=new SentTimber[PatrolBrig.Count];
        readonly Dictionary<ulong,SentTimber> sentCompany=new();
        readonly Dictionary<ulong,(int Code,HullDamage Hull)> neighbourScars=new();

        void RestartTimber()
        {
            sentRevision=0;
            System.Array.Clear(sentPatrol,0,sentPatrol.Length);
            sentCompany.Clear();
        }

        void SendCuts()
        {
            if(sentRevision!=Hull.Revision)
            {
                WriteCuts(Hull,sentRevision);
                sentRevision=Hull.Revision;
            }
            for(int i=0;i<PatrolBrig.Count;i++)
            {
                var damage=Range.Timber(i);
                ref var sent=ref sentPatrol[i];
                if(sent.Hull!=damage) sent=new SentTimber{Hull=damage};
                if(sent.Revision==damage.Revision) continue;
                ref var b=ref Range.Brigs[i];
                WriteCuts(damage,sent.Revision,i,b.Code,b.Generation);
                sent.Revision=damage.Revision;
            }
        }

        // Each viewing crew has its own cursor. A boat can go out of
        // sight and come back with the same captain but a different hull.
        void UpdateNeighbour(ulong id,int tier,HullDamage source)
        {
            sentCompany.TryGetValue(id,out var sent);
            bool fresh=sent.Hull!=source;
            if(!fresh && sent.Revision==source.Revision) return;
            if(!fresh || sent.Hull!=null || source.Revision!=0)
                WriteCuts(source,fresh ? 0 : sent.Revision,PatrolBrig.Count,tier,0,id);
            sentCompany[id]=new SentTimber{Hull=source,Revision=source.Revision};
        }

        // Prefix only the supplementary message. The crew's own repair
        // stations retain their established cut format and delivery order.
        void WriteCuts(HullDamage hull,int since,int slot=-1,int code=0,int life=0,ulong id=0)
        {
            using var packet=new FastBufferWriter(24+BatchCuts*CutBytes,Allocator.Temp);
            int i=0;
            do
            {
                packet.Seek(0);
                bool reset=since==0 && i==0;
                if(slot>=0)
                {
                    packet.WriteValueSafe(slot);
                    packet.WriteValueSafe(code);
                    packet.WriteValueSafe(life);
                    packet.WriteValueSafe(id);
                    packet.WriteValueSafe(reset);
                }
                int written=0;
                while(i<hull.Cuts.Count && written<BatchCuts)
                {
                    var cut=hull.Cuts[i++];
                    if(cut.Changed<=since) continue;
                    packet.WriteValueSafe(cut.Index);
                    packet.WriteValueSafe(cut.Section);
                    packet.WriteValueSafe(cut.Hits);
                    packet.WriteValueSafe(cut.Open);
                    packet.WriteValueSafe(cut.Patched);
                    packet.WriteValueSafe(cut.Critical);
                    packet.WriteValueSafe(cut.Boards);
                    packet.WriteValueSafe(new Vector3(cut.X,cut.Y,cut.Z));
                    packet.WriteValueSafe(new Vector3(cut.Nx,cut.Ny,cut.Nz));
                    written++;
                }
                if(written==0 && !(reset && slot>=0)) continue;
                packet.Truncate();
                ToCrew(slot<0 ? CutMessage : TimberMessage,packet,NetworkDelivery.ReliableSequenced);
            }while(i<hull.Cuts.Count);
        }

        void ReceiveCuts(ulong sender,FastBufferReader reader)
        {
            if(Playing && !solo && sender==NetworkManager.ServerClientId) ReadCuts(Hull,reader);
        }

        void ReceiveTimber(ulong sender,FastBufferReader reader)
        {
            if(!Playing || solo || sender!=NetworkManager.ServerClientId) return;
            reader.ReadValueSafe(out int slot);
            reader.ReadValueSafe(out int code);
            reader.ReadValueSafe(out int life);
            reader.ReadValueSafe(out ulong id);
            reader.ReadValueSafe(out bool reset);
            if(slot==PatrolBrig.Count)
            {
                if(code<1 || code>9 || id==owner) return;
                if(reset) neighbourScars[id]=(code,new HullDamage{Ship=code>1 ? PirateHull.At(code) : null});
                if(neighbourScars.TryGetValue(id,out var state) && state.Code==code) ReadCuts(state.Hull,reader);
                return;
            }
            if((uint)slot>=PatrolBrig.Count) return;
            var hull=Range.ReplicateTimber(slot,code,life,reset);
            if(hull==null) return;
            ReadCuts(hull,reader);
            if(hull==Range.Timber(slot)) Range.Sync(slot);
        }

        static void ReadCuts(HullDamage hull,FastBufferReader reader)
        {
            while(reader.Position<reader.Length)
            {
                var cut=new HullDamage.Hole();
                reader.ReadValueSafe(out cut.Index);
                reader.ReadValueSafe(out cut.Section);
                reader.ReadValueSafe(out cut.Hits);
                reader.ReadValueSafe(out cut.Open);
                reader.ReadValueSafe(out cut.Patched);
                reader.ReadValueSafe(out cut.Critical);
                reader.ReadValueSafe(out cut.Boards);
                reader.ReadValueSafe(out Vector3 point);
                reader.ReadValueSafe(out Vector3 normal);
                if((uint)cut.Section>=HullDamage.Count || (uint)cut.Index>hull.Cuts.Count) return;
                (cut.X,cut.Y,cut.Z)=(point.x,point.y,point.z);
                (cut.Nx,cut.Ny,cut.Nz)=(normal.x,normal.y,normal.z);
                hull.ReceiveCut(cut);
            }
        }
    }
}
