using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Three shallow Spanish hulls were baked with whole triangles removed
    // on either side of each boarding gate. Their exposed zigzag ends read
    // like cannon damage. Fair the ends under an oak post on the same skin.
    // Use the existing vertex and index buffers, also on the shot surface.
    internal sealed class GateLining
    {
        struct Vertex
        {
            public Vector3 p;
            public Color32 tint;
            public uint uv;
        }

        readonly Vertex[] vertices;
        readonly int[] triangles;
        internal int Corners=>vertices.Length;
        internal int Indices=>triangles.Length;
        static readonly Color32 Oak=new(130,67,37,0), End=new(174,95,50,0),
            Foot=new(50,42,35,0), Edge=new(221,163,77,0), Band=new(145,95,42,0);

        internal GateLining(byte[] data,WarshipPlan plan,bool graphics)
        {
            int count=BitConverter.ToInt32(data,0), width=BitConverter.ToInt32(data,12);
            int surfaces=24+count*20+(BitConverter.ToInt32(data,4)+BitConverter.ToInt32(data,8))*4+
                width*width*BitConverter.ToInt32(data,16)*4;
            int n=BitConverter.ToInt32(data,surfaces);
            float half=plan.beam*.5f,gate=plan.gate;
            bool shallow=plan.code==11;
            float height=shallow ? .7f : 1.245f;
            var ends=new HashSet<Vector3>();
            void Fit(int start,int stride,int size,bool probe)
            {
                for(int i=0,at=start;i<size;i++,at+=stride)
                {
                    float z=BitConverter.ToSingle(data,at+8);
                    float dz=Mathf.Abs(z-gate);
                    if(dz<.61f || dz>1.12f) continue;
                    var p=new Vector3(BitConverter.ToSingle(data,at),BitConverter.ToSingle(data,at+4),z);
                    if(p.y<-.006f || p.y>height+.006f || Mathf.Abs(p.x)<half-.36f) continue;
                    // Only move matching gun strake vertices. Oars and deck
                    // fittings also run through this part of the original rig.
                    if(probe) ends.Add(p);
                    else if(!ends.Contains(p))
                    {
                        // Tuck the thin ornamental wale and bolt heads into
                        // the post too. These do not belong to the shot skin.
                        if(p.y<.04f || p.y>.26f || dz>.8f ||
                            Mathf.Abs(p.x)<half-.085f || Mathf.Abs(p.x)>half+.105f) continue;
                        float x=Mathf.Sign(p.x)*(half-.031f);
                        BitConverter.TryWriteBytes(data.AsSpan(at,4),x);
                    }
                    float edge=gate+Mathf.Sign(z-gate)*(.798f+.264f*(dz-.61f));
                    BitConverter.TryWriteBytes(data.AsSpan(at+8,4),edge);
                }
            }
            Fit(surfaces+8,12,n,true);
            if(graphics) Fit(24,20,count,false);

            const int rows=10;
            vertices=new Vertex[4*8*rows];
            triangles=new int[4*((rows-1)*48+36)];
            int v=0,t=0;
            void Tri(int a,int b,int c)
            {
                triangles[t++]=a;
                triangles[t++]=b;
                triangles[t++]=c;
            }
            for(int beam=-1;beam<=1;beam+=2)
                for(int end=-1;end<=1;end+=2)
                {
                    int start=v;
                    void Ring(float y,float lip,Color32 tint)
                    {
                        float inset=(shallow ? .01f : .015f)+.005f*end;
                        float x=beam*(half-inset-.096f-y*(shallow ? .05f : .063f));
                        float z=gate+end*.875f;
                        float a=.147f+lip,b=.101f+lip;
                        const float r=.022f;
                        void Corner(float dx,float dz)
                        {
                            vertices[v++]=new Vertex {p=new Vector3(x+dx,y,z+dz),tint=tint,uv=0};
                        }
                        int first=v;
                        Corner(-a+r,-b); Corner(a-r,-b);
                        Corner(a,-b+r); Corner(a,b-r);
                        Corner(a-r,b); Corner(-a+r,b);
                        Corner(-a,b-r); Corner(-a,-b+r);
                        if(first==start) return;
                        for(int j=0;j<8;j++)
                        {
                            int u=first+j,w=first+(j+1)%8;
                            Tri(u-8,u,w-8);
                            Tri(u,w,w-8);
                        }
                    }
                    Ring(-.007f,.003f,Foot);
                    Ring(.052f,.003f,Foot);
                    Ring(.066f,0,Oak);
                    Ring(height-.19f,0,End);
                    Ring(height-.188f,.006f,Band);
                    Ring(height-.152f,.006f,Edge);
                    Ring(height-.149f,0,Oak);
                    Ring(height-.019f,0,Oak);
                    Ring(height+.013f,.009f,Edge);
                    Ring(height+.035f,-.01f,End);
                    for(int j=1;j<=6;j++)
                    {
                        Tri(start,start+j,start+j+1);
                        Tri(v-8,v-7+j,v-8+j);
                    }
                }
        }

        internal void Append(Mesh.MeshData mesh,int start,int offset)
        {
            NativeArray<Vertex>.Copy(vertices,0,mesh.GetVertexData<Vertex>(),start,Corners);
            var tags=mesh.GetVertexData<Color32>(1);
            for(int i=0;i<Corners;i++)tags[start+i]=new Color32(0,255,0,0);
            var items=mesh.GetIndexData<int>();
            for(int i=0;i<triangles.Length;i++)items[offset+i]=start+triangles[i];
        }

        internal void AddProbeVertices(Mesh mesh,int start)
        {
            var points=new Vector3[Corners];
            for(int i=0;i<Corners;i++) points[i]=vertices[i].p;
            mesh.SetVertexBufferData(points,0,start,Corners);
        }

        internal void AddIndices(Mesh mesh,int start)
        {
            int origin=mesh.vertexCount-Corners;
            var items=new int[Indices];
            for(int i=0;i<items.Length;i++) items[i]=origin+triangles[i];
            mesh.SetIndexBufferData(items,0,start,items.Length);
        }
    }
}
