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
                float len=c.Front-c.Back,height=c.Height;
                float y=c.Floor+height*.5f;
                for(int side=-1;side<=1;side+=2)
                {
                    Timber(new Vector3(side*c.Half,y,c.Front-len*.5f),.102f,height,len);
                    Timber(new Vector3(side*(c.Half+c.Door)*.5f,y,c.Front),c.Half-c.Door,height,.102f);
                }
                float head=height-c.ClearHeight;
                Timber(new Vector3(0,c.Floor+height-head*.5f,c.Front),2*c.Door,head,.134f);
                if(!c.Hold) Timber(new Vector3(0,y,c.Back),2*c.Half,height,.102f);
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
                float width=plan.Tier>=8 ? .25f : .216f;
                for(int i=-1;i<=1;i+=2)
                    Timber(new Vector3(i*f.x,f.floor+f.height*.5f,f.z),width,f.height,width);
                if(!f.hatch) Timber(new Vector3(0,f.floor+f.height-.235f,f.z),2*f.beam,.184f,.205f);
            }
            foreach(var e in plan.Edges)
            {
                if(e.naval || e.step) continue; // Already fitted to the import.
                void Rail(float left,float right)
                {
                    var p=new Vector3((left+right)*.5f,e.y,e.z-.096f*e.sign);
                    Timber(p+Vector3.up*.785f,right-left,.13f,.13f);
                    Timber(p+Vector3.up*.391f,right-left,.057f,.078f);
                    int count=e.Panels(plan.Tier,right-left);
                    for(int i=0;i<=count;i++)
                    {
                        float w=i==0 || i==count || i%3==0 ? .136f : .082f;
                        float x=Mathf.Lerp(left,right,i/(float)count);
                        Timber(new Vector3(x,p.y+.41f,p.z),w,.82f,w);
                        if(i>0 && plan.Tier>=6)
                            Timber(new Vector3(x-(right-left)*.5f/count,p.y+.575f,p.z),.08f,.33f,.08f);
                    }
                }
                Rail(-e.span,e.stair-e.half);
                Rail(e.stair+e.half,e.span);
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
