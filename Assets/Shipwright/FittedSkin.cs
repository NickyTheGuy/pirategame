using System;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Keep only the 16 edges of the lower spar after the packed ship returns
    // to its loader. Every side has an authored diagonal and repeating UVs.
    internal sealed class FittedSkin
    {
        const int Sides=16, Span=6*Sides;
        readonly Edge[] stock=new Edge[Sides], diagonal=new Edge[Sides];
        readonly Color32 colour;
        readonly Edge axis;

        readonly struct Edge
        {
            readonly Vector3 start,step;
            readonly Vector2 uv,grain;

            internal Edge(Vector3 a,Vector3 b,Vector2 u=default,Vector2 v=default)
            {
                start=a;
                uv=u;
                float scale=1/(b.y-a.y);
                step=(b-a)*scale;
                grain=(v-u)*scale;
            }

            internal Vector3 At(float y) => start+step*(y-start.y);
            internal Vector2 Weave(float y) => uv+grain*(y-start.y);
        }

        static Vector2 UV(uint bits) =>
            new(Mathf.HalfToFloat((ushort)bits),Mathf.HalfToFloat((ushort)(bits>>16)));

        FittedSkin(ReadOnlySpan<DeckCarving.Vertex> points,ReadOnlySpan<int> tube)
        {
            colour=points[tube[2]].colour;
            Vector3 foot=default,head=default;
            for(int j=0;j<Sides;j++)
            {
                // The export starts at -Z and steps towards +X, opposite
                // to the angle used by MastTimber. Store in +Z to +X order.
                int k=6*j, i=(8-j)&15;
                var a=points[tube[k+2]];
                var b=points[tube[k+3]];
                var c=points[tube[k]];
                stock[i]=new Edge(a.p,b.p,UV(a.uv),UV(b.uv));
                diagonal[(i-1)&15]=new Edge(a.p,c.p,UV(a.uv),UV(c.uv));
                foot+=a.p;
                head+=b.p;
            }
            axis=new Edge(foot/Sides,head/Sides);
        }

        static bool IsShaft(ReadOnlySpan<DeckCarving.Vertex> points,ReadOnlySpan<int> tube,SparLine line)
        {
            float slope=(line.Head.z-line.Foot.z)/line.Head.y;
            var ink=points[tube[2]].colour;
            if(ink.a==0 || ink.a>=64) return false;
            for(int k=0;k<Span;k+=6)
            {
                // Two triangles [next head, next foot, foot], [head,
                // next head, foot]. Check the last pair closes the tube.
                int next=(k+6)%Span;
                if(tube[k]!=tube[k+4] || tube[k+2]!=tube[k+5] ||
                    tube[k]!=tube[next+3] || tube[k+1]!=tube[next+2]) return false;
                var a=points[tube[k+2]];
                var b=points[tube[k+3]];
                if(a.p.y>.1f || b.p.y<8 || Mathf.Abs(a.p.x)>.5f || Mathf.Abs(b.p.x)>.5f ||
                    Mathf.Abs(a.p.z-line.Foot.z-a.p.y*slope)>.52f ||
                    Mathf.Abs(b.p.z-line.Foot.z-b.p.y*slope)>.52f ||
                    !a.colour.Equals(ink) || !b.colour.Equals(ink)) return false;
            }
            return true;
        }

        internal static FittedSkin[] Read(int slice,ReadOnlySpan<DeckCarving.Vertex> points,ReadOnlySpan<int> triangles)
        {
            var lines=FleetSpars.On(slice);
            int left=lines.Length;
            var skins=new FittedSkin[left];
            for(int k=0;k<=triangles.Length-Span && left>0;k+=3)
            {
                if(triangles[k]!=triangles[k+4] || triangles[k+2]!=triangles[k+5]) continue;
                var foot=points[triangles[k+2]].p;
                if(foot.y>.1f || Mathf.Abs(foot.x)>.5f || points[triangles[k]].p.y<8) continue;
                var tube=triangles.Slice(k,Span);
                for(int i=0;i<lines.Length;i++)
                {
                    if(skins[i]!=null || !IsShaft(points,tube,lines[i])) continue;
                    skins[i]=new FittedSkin(points,tube);
                    left--;
                    k+=Span-3;
                    break;
                }
            }
            return skins;
        }

        internal void Sample(float y,float angle,out Vector3 point,out Vector2 uv,out Color32 ink)
        {
            // Intersect a horizontal ray with the actual facet. Quantisation
            // can put a spoke just to either side of its nominal angle.
            var centre=axis.At(y);
            float x=Mathf.Sin(angle),z=Mathf.Cos(angle);
            float Side(Vector3 p) => (p.x-centre.x)*z-(p.z-centre.z)*x;
            int i=Mathf.FloorToInt(angle*(8/Mathf.PI))&15;
            if(Side(stock[i].At(y))>0) i=(i-1)&15;
            else if(Side(stock[(i+1)&15].At(y))<0) i=(i+1)&15;
            ref readonly var a=ref stock[i];
            ref readonly var b=ref stock[(i+1)&15];
            ref readonly var d=ref diagonal[i];
            float left=Side(a.At(y)),right=Side(b.At(y)),mid=Side(d.At(y));
            // Outside the original span, carry the grain up the new timber
            // by extending the two longitudinal edges alone.
            ref readonly var from=ref (mid>left && mid<0 ? ref d : ref a);
            ref readonly var to=ref (mid<right && mid>=0 ? ref d : ref b);
            var p=from.At(y);
            var q=to.At(y);
            float t=Mathf.InverseLerp(Side(p),Side(q),0);
            point=Vector3.LerpUnclamped(p,q,t);
            point.y=y;
            uv=Vector2.LerpUnclamped(from.Weave(y),to.Weave(y),t);
            ink=colour;
        }
    }
}
