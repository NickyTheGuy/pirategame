using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace PirateGame.Gunnery
{
    // Broad phase for trial shots. Keep a column of 64 height bits for each
    // cell of the deck plan. A triangle covers every cell touched by its box,
    // leaving the exact sweep to resolve hits, gaps and overlapping surfaces.
    internal sealed class ShotMask
    {
        const int Width=32, Length=64;
        readonly Cells space;
        NativeArray<ulong> occupied;
        Mesh.MeshDataArray source;
        JobHandle build;
        bool ready;

        readonly struct Cells
        {
            readonly Vector3 origin, scale;

            internal Cells(Bounds bounds)
            {
                bounds.Expand(1f);
                origin=bounds.min;
                var extent=bounds.size;
                scale=new Vector3(Width/extent.x,64/extent.y,Length/extent.z);
            }

            internal int X(float x)=>Mathf.Clamp((int)((x-origin.x)*scale.x),0,Width-1);
            internal int Y(float y)=>Mathf.Clamp((int)((y-origin.y)*scale.y),0,63);
            internal int Z(float z)=>Mathf.Clamp((int)((z-origin.z)*scale.z),0,Length-1);
        }

        static ulong Levels(int lo,int hi)=>(ulong.MaxValue<<lo) & (ulong.MaxValue>>(63-hi));

        // Take a read-only snapshot on the main thread. A relief ship can
        // enter battle immediately, even while the index is still building.
        internal ShotMask(Mesh[] probes)
        {
            var meshes=new List<Mesh>(probes.Length);
            var bounds=new Bounds();
            foreach(var mesh in probes)
            {
                if(!mesh)continue;
                bounds.Encapsulate(mesh.bounds);
                meshes.Add(mesh);
            }
            space=new Cells(bounds);
            source=Mesh.AcquireReadOnlyMeshData(meshes);
            occupied=new NativeArray<ulong>(Width*Length,Allocator.Persistent);
            build=new Fill { space=space, source=source, occupied=occupied }.Schedule();
        }

        struct Fill : IJob
        {
            internal Cells space;
            [ReadOnly] internal Mesh.MeshDataArray source;
            internal NativeArray<ulong> occupied;

            public void Execute()
            {
                // These are the immutable, single-stream UInt32 collision meshes
                // produced by WarshipModel, including the gate, spars and sheets.
                for(int part=0;part<source.Length;part++)
                {
                    var positions=source[part].GetVertexData<Vector3>();
                    var indices=source[part].GetIndexData<int>();
                    for(int i=0;i<indices.Length;i+=3)
                    {
                        var a=positions[indices[i]];
                        var b=positions[indices[i+1]];
                        var c=positions[indices[i+2]];
                        // Pad the surface here so the ray query just needs its endpoints.
                        const float edge=PatrolRange.Radius+.08f;
                        int x0=space.X(Mathf.Min(a.x,Mathf.Min(b.x,c.x))-edge),x1=space.X(Mathf.Max(a.x,Mathf.Max(b.x,c.x))+edge);
                        int z0=space.Z(Mathf.Min(a.z,Mathf.Min(b.z,c.z))-edge),z1=space.Z(Mathf.Max(a.z,Mathf.Max(b.z,c.z))+edge);
                        int y0=space.Y(Mathf.Min(a.y,Mathf.Min(b.y,c.y))-edge),y1=space.Y(Mathf.Max(a.y,Mathf.Max(b.y,c.y))+edge);
                        ulong mask=Levels(y0,y1);
                        for(int z=z0;z<=z1;z++)
                            for(int x=x0;x<=x1;x++)occupied[z*Width+x]|=mask;
                    }
                }
            }
        }

        void Finish()
        {
            build.Complete();
            source.Dispose();
            ready=true;
        }

        internal void Dispose()
        {
            if(!ready)Finish();
            occupied.Dispose();
        }

        internal bool Possible(Vector3 a,Vector3 b)
        {
            if(!ready)
            {
                if(!build.IsCompleted)return true;
                Finish();
            }
            int x0=space.X(a.x),x1=space.X(b.x);
            int z0=space.Z(a.z),z1=space.Z(b.z);
            int y0=space.Y(a.y),y1=space.Y(b.y);
            if(x0>x1)(x0,x1)=(x1,x0);
            if(z0>z1)(z0,z1)=(z1,z0);
            if(y0>y1)(y0,y1)=(y1,y0);
            ulong mask=Levels(y0,y1);
            for(int z=z0;z<=z1;z++)
                for(int x=x0;x<=x1;x++)
                    if((occupied[z*Width+x]&mask)!=0)return true;
            return false;
        }
    }
}
