using System;
using System.Buffers;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Shipwright
{
    // Ranges in the two existing index streams. The editor chooses a whole
    // connected piece at a time. A mast, rope or flag must never be half
    // present, even when its thickness is less than one distant grid cell.
    public sealed class HorizonRig : ScriptableObject
    {
        [Serializable]
        public struct Layout
        {
            public string key;
            public int near, far, total;
            public int[] triangles, strands;

            internal void Mark(Color32[] tags)
            {
                for(int r=0;r<strands.Length;r+=2)
                {
                    int end=strands[r]+strands[r+1];
                    for(int v=strands[r];v<end;v++)
                        if(tags[v].r==0) tags[v].g=255;
                }
            }

            internal int Upload(Mesh mesh,byte[] data,int start,int full,int reduced,GateLining gate)
            {
                if(near!=full || far!=reduced) throw new InvalidDataException("Reimport distant rig "+key);
                // Share the gate between both ranges, at the end of the near
                // indices and the beginning of the distant ones.
                int shared=gate?.Indices ?? 0;
                mesh.SetIndexBufferParams(full+shared+total,IndexFormat.UInt32);
                mesh.SetIndexBufferData(data,start,0,full*4);
                gate?.AddIndices(mesh,full);
                if(total==0) return shared;
                var indices=ArrayPool<int>.Shared.Rent(total);
                try
                {
                    int offset=0;
                    for(int i=0;i<triangles.Length;i+=2)
                    {
                        int size=triangles[i+1]*4;
                        Buffer.BlockCopy(data,start+triangles[i]*4,indices,offset,size);
                        offset+=size;
                    }
                    mesh.SetIndexBufferData(indices,0,full+shared,total);
                }
                finally { ArrayPool<int>.Shared.Return(indices); }
                return total+shared;
            }
        }

        public Layout[] ships;
        static HorizonRig book;

        internal static Layout Lookup(string key,int full,int reduced)
        {
            if(reduced==0) return new Layout{near=full};
            if(!book) book=Resources.Load<HorizonRig>("Rigging");
            foreach(var entry in book.ships)
                if(entry.key==key) return entry;
            throw new InvalidDataException("Missing distant rig "+key);
        }
    }
}
