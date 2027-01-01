using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // The carving uses the same packed vertices as the baked hull. Build it
    // with the near index span, never a GameObject or a draw per spindle.
    internal sealed partial class DeckCarving
    {
        internal struct Vertex
        {
            public Vector3 p;
            public Color32 colour;
            public uint uv;
        }

        internal readonly List<Vertex> vertices=new();
        internal readonly List<int> indices=new();
        readonly float rise;
        readonly int tier;
        readonly char fleet;
        readonly Color32 paint,trim;
        static readonly Color32 Oak=new(143,77,40,0), Honey=new(190,120,60,0),
            Walnut=new(92,45,30,0), Pitch=new(46,29,25,0), Gold=new(241,177,70,0),
            Brass=new(192,122,52,0), Iron=new(57,59,63,0), Bone=new(231,205,156,0);
        static readonly Vector3 X=Vector3.right,Y=Vector3.up,Z=Vector3.forward;

        internal DeckCarving(DeckJoinery plan,float rise)
        {
            this.rise=rise;
            tier=plan.Tier;
            fleet=plan.Fleet;
            paint=fleet switch {
                'B'=>new(34,67,95,0), 'S'=>new(153,47,29,0),
                _=>tier switch { 6=>new(97,45,32,0), 7=>new(31,63,68,0),
                    8=>new(41,79,68,0), _=>new(104,28,40,0) }
            };
            trim=tier>=8 ? Gold : tier>=6 ? Brass : Honey;
            if(plan.Room!=null) GreatCabin(plan.Room);
            foreach(var edge in plan.Edges) Rim(edge);
            foreach(var bent in plan.Frames) Support(bent);
        }

        void Point(Vector3 p,Color32 c)=>vertices.Add(new Vertex { p=p+rise*Y, colour=c });
        void Tri(int a,int b,int c) { indices.Add(a); indices.Add(b); indices.Add(c); }
        void Cap(int offset,int sides)
        {
            for(int j=1;j<sides-1;j++) Tri(offset,offset+j,offset+j+1);
        }

        // All fleet materials are two-sided. The shader derives a face normal
        // from the surface, so mouldings keep crisp lands and catch the sun.
        void Strip(int first,int sides)
        {
            for(int j=0;j<sides;j++)
            {
                int a=first+j,b=first+(j+1)%sides;
                Tri(a,b,b+sides);
                Tri(b+sides,a+sides,a);
            }
        }

        void Beam(Vector3 a,Vector3 b,float width,float depth,Color32 c,float bevel=.012f)
        {
            var axis=(b-a).normalized;
            var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.99f ? Z : Y).normalized;
            var v=Vector3.Cross(u,axis);
            var w=width*.5f*u;
            var h=depth*.5f*v;
            float r=Mathf.Min(bevel,Mathf.Min(width,depth)*.4f);
            void Section(Vector3 p)
            {
                if(r==0)
                {
                    Point(p-w-h,c); Point(p+w-h,c); Point(p+w+h,c); Point(p-w+h,c);
                    return;
                }
                var du=r*u;
                var dv=r*v;
                Point(p-w-h+du,c); Point(p+w-h-du,c);
                Point(p+w-h+dv,c); Point(p+w+h-dv,c);
                Point(p+w+h-du,c); Point(p-w+h+du,c);
                Point(p-w+h-dv,c); Point(p-w-h+dv,c);
            }
            int start=vertices.Count,n=r>0 ? 8 : 4;
            Section(a); Section(b);
            Cap(start,n); Cap(start+n,n); Strip(start,n);
        }

        void Box(Vector3 p,float x,float y,float z,Color32 c,float bevel=0) =>
            Beam(p-Z*(z*.5f),p+Z*(z*.5f),x,y,c,bevel);

        void Round(Vector3 a,Vector3 b,float r,float s,Color32 c,int n=10)
        {
            int start=vertices.Count;
            var axis=(b-a).normalized;
            var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.99f ? Z : Y).normalized;
            var v=Vector3.Cross(u,axis);
            for(int i=0;i<n;i++)
            {
                float t=i*(2*Mathf.PI/n);
                Point(a+(u*Mathf.Cos(t)+v*Mathf.Sin(t))*r,c);
            }
            for(int i=0;i<n;i++) Point(b+(vertices[start+i].p-rise*Y-a)*(s/r),c);
            Cap(start,n); Cap(start+n,n); Strip(start,n);
        }

        // A grown timber knee has a concave throat and a finer outer lip.
        void Knee(Vector3 corner,Vector3 along,float reach,float drop,float width)
        {
            var across=Vector3.Cross(Y,along);
            int first=vertices.Count,prev=-1;
            for(int i=0;i<=7;i++)
            {
                float t=i/7f;
                var shoulder=corner+along*(.045f+reach*t*t);
                var bottom=shoulder-Y*(.045f+drop*(1-t)*(1-t));
                var half=across*(width*.5f);
                int k=vertices.Count;
                Point(shoulder-half,Walnut); Point(shoulder+half,Walnut);
                Point(bottom+half,Oak); Point(bottom-half,Oak);
                if(prev<0) Cap(k,4);
                else Strip(prev,4);
                prev=k;
            }
            Cap(prev,4);
            // Keep all knee sections contiguous for Strip before adding the inlay.
            if(tier>=8)
            {
                Vector3 Lip(int k)=>(vertices[k+2].p+vertices[k+3].p)*.5f-rise*Y;
                for(int k=first;k<prev;k+=4)
                    Beam(Lip(k),Lip(k+4),width+.009f,.018f,trim,.003f);
            }
        }

        void Support(DeckJoinery.Frame f)
        {
            float r=tier>=8 ? .133f : .108f;
            var centre=new Vector3(0,f.floor,f.z);
            var head=centre+Y*(f.height-.235f);
            if(!f.hatch)
                Beam(head-X*f.beam,head+X*f.beam,.205f,.184f,Walnut,.025f);
            for(int side=-1;side<=1;side+=2)
            {
                var foot=centre+X*(side*f.x);
                var top=foot+Y*(f.height-.255f);
                if(f.hatch) Beam(top-.52f*Z,top+.52f*Z,.17f,.23f,Walnut);
                else
                {
                    Knee(top,side*X,.88f,.62f,.168f);
                    Knee(top,-side*X,Mathf.Min(.76f,f.x-.15f),.57f,.168f);
                }
                float d=r*2;
                Beam(foot,foot+Y*.29f,d+.049f,d+.049f,Walnut,.027f);
                Beam(foot+.013f*Y,foot+.077f*Y,d+.075f,d+.075f,Iron,.024f);
                Beam(top-.34f*Y,top+.057f*Y,d+.055f,d+.055f,Walnut,.025f);
                var low=foot+.28f*Y;
                var high=top-.32f*Y;
                if(tier>=7)
                {
                    Round(low,low+Y*.22f,r*1.09f,r*.84f,Oak,12);
                    Round(low+Y*.22f,high,r*.84f,r,Oak,12);
                }
                else Beam(low,high,d,d,Oak,.046f);
                foreach(var p in new[]{low,high})
                {
                    Beam(p-.045f*Y,p+.045f*Y,d+.07f,d+.07f,Pitch,.034f);
                    Beam(p-.014f*Y,p+.014f*Y,d+.077f,d+.077f,trim,.034f);
                    if(tier>=7)
                    {
                        var edge=p+Y*(p==low ? .054f : -.054f);
                        Round(edge-Y*.016f,edge+Y*.016f,r+.023f,r+.023f,Honey);
                    }
                }
                if(tier>=6)
                    for(int face=-1;face<=1;face+=2)
                    {
                        var stud=top+Z*face*(r+.027f)-Y*.19f;
                        Round(stud,stud+Z*face*.019f,.039f,.025f,trim);
                    }
            }
        }

        void Rim(DeckJoinery.Edge e)
        {
            var inward=Z*e.sign;
            var lip=new Vector3(0,e.y,e.z);
            var centre=lip-inward*.096f;
            float left=e.stair-e.half,right=e.stair+e.half;
            void Run(float start,float end)
            {
                var a=centre+X*start;
                var b=centre+X*end;
                var baseLine=lip+inward*.006f-Y*.105f;
                var face=baseLine+X*start;
                var far=baseLine+X*end;
                Beam(face,far,.098f,.224f,Walnut,.023f);
                Beam(face+.063f*Y,far+.063f*Y,.115f,.063f,paint);
                Beam(face-.066f*Y,far-.066f*Y,.115f,.032f,trim);
                if(e.step)
                {
                    float x=start<0 ? start : end;
                    var post=centre+X*x;
                    Beam(post-Y*e.y,post+.916f*Y,.119f,.119f,Walnut);
                    Round(post+.907f*Y,post+.975f*Y,.098f,.041f,trim);
                    Knee(post-.103f*Y,-Mathf.Sign(x)*X,.42f,e.y-.18f,.133f);
                    return;
                }
                if(e.naval)
                {
                    int panels=Mathf.CeilToInt((end-start)/.93f);
                    for(int i=0;i<panels;i++)
                    {
                        var pin=Vector3.Lerp(face,far,(i+.5f)/panels)+inward*.058f;
                        Round(pin,pin+inward*.016f,.026f,.019f,trim,8);
                    }
                    return;
                }
                Beam(a+.804f*Y,b+.804f*Y,.13f,.093f,Honey,.024f);
                Beam(a+.745f*Y,b+.745f*Y,.095f,.041f,Walnut);
                Beam(a+.391f*Y,b+.391f*Y,.078f,.057f,Oak);
                int count=e.Panels(tier,end-start);
                for(int i=0;i<=count;i++)
                {
                    var p=Vector3.Lerp(a,b,i/(float)count);
                    bool finial=i==0 || i==count || i%3==0;
                    float d=finial ? .136f : .082f;
                    Beam(p,p+.82f*Y,d,d,Walnut,.018f);
                    if(finial)
                    {
                        Beam(p,p+Y*.123f,.177f,.177f,paint,.018f);
                        Beam(p+.85f*Y,p+.879f*Y,.155f,.155f,trim);
                        if(tier>=7) Round(p+.879f*Y,p+.925f*Y,.077f,.028f,trim);
                        var bolt=p+.19f*Y+.064f*inward;
                        Round(bolt,bolt+.022f*inward,.031f,.019f,trim);
                    }
                    if(tier<6 || i==0) continue;
                    var mid=p-X*((end-start)*.5f/count);
                    Round(mid+.41f*Y,mid+.57f*Y,.032f,.056f,Oak,8);
                    Round(mid+.57f*Y,mid+.74f*Y,.056f,.03f,Oak,8);
                    if(tier>=8) Round(mid+.55f*Y,mid+.592f*Y,.06f,.06f,trim,8);
                }
            }
            Run(-e.span,left);
            Run(right,e.span);
        }
    }
}
