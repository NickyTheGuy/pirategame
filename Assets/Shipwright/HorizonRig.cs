using System;
using Unity.Collections;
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

            internal void Upload(Mesh.MeshData mesh,byte[] data,int start,int shared,int first,int remove)
            {
                // Reserve a common span for the gate between the two fitted views.
                mesh.SetIndexBufferParams(near-remove+shared+total,IndexFormat.UInt32);
                var indices=mesh.GetIndexData<byte>();
                if(first>0) NativeArray<byte>.Copy(data,start,indices,0,first*4);
                NativeArray<byte>.Copy(data,start+(first+remove)*4,indices,first*4,(near-first-remove)*4);
                if(total==0)return;
                int offset=(near-remove+shared)*4;
                for(int i=0;i<triangles.Length;i+=2)
                {
                    int size=triangles[i+1]*4;
                    NativeArray<byte>.Copy(data,start+triangles[i]*4,indices,offset,size);
                    offset+=size;
                }
            }
        }

        public Layout[] ships;
        static HorizonRig book;

        internal static Layout Lookup(string key,int full,int reduced)
        {
            if(reduced==0) return new Layout{near=full};
            if(!book) book=Resources.Load<HorizonRig>("Rigging");
            foreach(var entry in book.ships)
                if(entry.key==key)
                {
                    if(entry.near!=full || entry.far!=reduced)
                        throw new InvalidDataException("Reimport distant rig "+key);
                    return entry;
                }
            throw new InvalidDataException("Missing distant rig "+key);
        }
    }
}
