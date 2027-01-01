using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Extend the existing solid fittings in the firing scene. Colour, books,
    // knots, bevels and other small decorations do not need separate probes.
    internal sealed class DeckCover
    {
        readonly List<Vector3> points=new();
        readonly List<int> triangles=new();

        void Timber(Vector3 centre,float w,float h,float l)
        {
            int start=points.Count;
            for(int i=0;i<8;i++)
                points.Add(centre+new Vector3((i&1)==0 ? -w : w,(i&2)==0 ? -h : h,(i&4)==0 ? -l : l)*.5f);
            void Face(int a,int b,int c,int d)
            {
                triangles.Add(start+a); triangles.Add(start+b); triangles.Add(start+c);
                triangles.Add(start+a); triangles.Add(start+c); triangles.Add(start+d);
            }
            Face(0,2,3,1); Face(4,5,7,6); Face(0,1,5,4);
            Face(2,6,7,3); Face(0,4,6,2); Face(1,3,7,5);
        }

        internal DeckCover(DeckJoinery plan)
        {
            if(plan.Room is { } c)
            {
                float height=c.Height;
                float y=c.Floor+height*.5f;
                for(int side=-1;side<=1;side+=2)
                {
                    // The original hull probes supply both sides and the
                    // transom. Only the transverse bulkhead is extra cover.
                    float edge=c.Inside(height*.5f);
                    Timber(new Vector3(side*(edge+c.Door)*.5f,y,c.Front),edge-c.Door,height,.102f);
                }
                float head=height-c.ClearHeight;
                Timber(new Vector3(0,c.Floor+height-head*.5f,c.Front),2*c.Door,head,.134f);
                Timber(c.Desk+Vector3.up*.75f,c.Breadth,.217f,c.Length);
                if(c.Seat!=default)
                {
                    Timber(c.Seat+Vector3.up*.45f,.45f,.09f,.45f);
                    Timber(c.Seat+new Vector3(.19f,.86f,0),.066f,.17f,.333f);
                }
                if(c.CanSleep) Timber(c.Berth+Vector3.up*.282f,.7f,.564f,1.88f);
            }
            foreach(var f in plan.Frames)
            {
                float width=f.Width(plan.Tier);
                for(int i=-1;i<=1;i+=2)
                    Timber(new Vector3(i*f.x,f.floor+f.height*.5f,f.z),width,f.height,width);
                if(!f.hatch && !f.rider)
                {
                    float depth=f.Soffit(plan.Fleet=='P');
                    for(int i=-1;i<=1;i+=2)
                        Timber(new Vector3(i*(f.beam+f.mast)*.5f,f.floor+f.height-depth+.08f,f.z),
                            f.beam-f.mast,.16f,.189f);
                }
            }
            foreach(var e in plan.Edges)
            {
                if(e.naval || e.step) continue;
                void Rail(float left,float right)
                {
                    float run=right-left;
                    if(run<.08f) return;
                    var p=new Vector3((left+right)*.5f,e.y,e.z-DeckJoinery.Edge.Setback*e.sign);
                    Timber(p+Vector3.up*.846f,run+.142f,.123f,.159f);
                    Timber(p+Vector3.up*(e.sill+.065f),run,.13f,.116f);
                    int count=e.Panels(plan.Tier,run);
                    float bay=run/count;
                    int rods=e.Spindles(plan.Tier,bay);
                    for(int i=0;i<=count;i++)
                    {
                        float x=left+i*bay;
                        Timber(new Vector3(x,p.y+.393f,p.z),.131f,.786f,.131f);
                        if(i==count) continue;
                        for(int j=1;j<=rods;j++)
                            Timber(new Vector3(x+bay*j/(rods+1),p.y+.458f+e.sill*.5f,p.z),
                                .072f,.656f-e.sill,.072f);
                    }
                }
                e.Runs(Rail);
            }
        }

        // Called for probe 1 on the server too, before cooking or building a shot mask.
        internal void Fit(Mesh mesh)
        {
            if(points.Count==0) return;
            int start=mesh.vertexCount;
            var vertices=new List<Vector3>(start+points.Count);
            mesh.GetVertices(vertices);
            vertices.AddRange(points);
            var indices=new List<int>((int)mesh.GetIndexCount(0)+triangles.Count);
            mesh.GetTriangles(indices,0);
            foreach(int index in triangles) indices.Add(start+index);
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices,0);
        }
    }
}
