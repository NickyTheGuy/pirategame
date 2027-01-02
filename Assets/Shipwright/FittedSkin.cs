using System;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Keep each spar's longitudinal edges and authored diagonals after
    // the packed ship returns to its loader. The topmasts overlap.
    internal sealed class FittedSkin
    {
        readonly Edge[] stock,diagonal;
        readonly float low,high;
        FittedSkin upper;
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
            int sides=tube.Length/6;
            stock=new Edge[sides];
            diagonal=new Edge[sides];
            for(int j=0;j<sides;j++)
            {
                // The export starts at -Z and steps towards +X, opposite
                // to the angle used by MastTimber. Store in +Z to +X order.
                int k=6*j, i=(sides+sides/2-j)%sides;
                var a=points[tube[k+2]];
                var b=points[tube[k+3]];
                var c=points[tube[k]];
                stock[i]=new Edge(a.p,b.p,UV(a.uv),UV(b.uv));
                diagonal[(i+sides-1)%sides]=new Edge(a.p,c.p,UV(a.uv),UV(c.uv));
                foot+=a.p;
                head+=b.p;
            }
            low=foot.y/sides;
            high=head.y/sides;
            axis=new Edge(foot/sides,head/sides);
        }

        static bool IsShaft(ReadOnlySpan<DeckCarving.Vertex> points,ReadOnlySpan<int> tube,SparLine line)
        {
            float slope=(line.Head.z-line.Foot.z)/line.Head.y;
            var ink=points[tube[2]].colour;
            if(ink.a==0 || ink.a>=64) return false;
            for(int k=0;k<tube.Length;k+=6)
            {
                // Two triangles [next head, next foot, foot], [head,
                // next head, foot]. Check the last pair closes the tube.
                int next=(k+6)%tube.Length;
                if(tube[k]!=tube[k+4] || tube[k+2]!=tube[k+5] ||
                    tube[k]!=tube[next+3] || tube[k+1]!=tube[next+2]) return false;
                var a=points[tube[k+2]];
                var b=points[tube[k+3]];
                if(b.p.y-a.p.y<2.5f || Mathf.Abs(a.p.x)>.5f || Mathf.Abs(b.p.x)>.5f ||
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
            for(int k=0;k<=triangles.Length-6*16 && left>0;k+=3)
            {
                if(triangles[k]!=triangles[k+4] || triangles[k+2]!=triangles[k+5]) continue;
                var foot=points[triangles[k+2]].p;
                if(Mathf.Abs(foot.x)>.001f) continue;
                float tip=points[triangles[k]].p.y;
                if(tip<8 || tip-foot.y<2.5f) continue;
                // The main tube has 16 sides. Upper stock may use 14 or
                // 10. Find the pair whose next foot is the starting foot.
                int sides=10;
                while(sides<16 && triangles[k+6*sides-5]!=triangles[k+2]) sides+=2;
                var tube=triangles.Slice(k,6*sides);
                for(int i=0;i<lines.Length;i++)
                {
                    var tail=skins[i];
                    if(tail==null)
                    {
                        if(foot.y>.1f || sides!=16) continue;
                    }
                    else
                    {
                        while(tail.upper!=null) tail=tail.upper;
                        if(tail.high>=lines[i].Head.y-.1f || tip<=tail.high ||
                            foot.y>tail.high || foot.y<tail.high-3) continue;
                    }
                    if(!IsShaft(points,tube,lines[i])) continue;
                    var tubeSkin=new FittedSkin(points,tube);
                    if(tail==null) skins[i]=tubeSkin;
                    else tail.upper=tubeSkin;
                    if(tubeSkin.high>=lines[i].Head.y-.1f) left--;
                    k+=tube.Length-3;
                    break;
                }
            }
            return skins;
        }

        // A scar belongs on the outside of the joint. The lower spar
        // usually has the wider head, but some pirate tops flare over it.
        internal Vector3 ScarPoint(float y,float angle)
        {
            var tube=this;
            while(y>tube.high && tube.upper!=null) tube=tube.upper;
            tube.Sample(y,angle,out var point,out _,out _);
            if(tube.upper!=null && y>=tube.upper.low)
            {
                tube.upper.Sample(y,angle,out var next,out _,out _);
                var centre=tube.axis.At(y);
                if((next-centre).sqrMagnitude>(point-centre).sqrMagnitude) return next;
            }
            return point;
        }

        internal void Sample(float y,float angle,out Vector3 point,out Vector2 uv,out Color32 ink)
        {
            // Intersect a horizontal ray with the actual facet. Quantisation
            // can put a spoke just to either side of its nominal angle.
            var centre=axis.At(y);
            float x=Mathf.Sin(angle),z=Mathf.Cos(angle);
            float Side(Vector3 p) => (p.x-centre.x)*z-(p.z-centre.z)*x;
            int sides=stock.Length;
            int i=Mathf.FloorToInt(angle*(sides/(2*Mathf.PI)))%sides;
            if(i<0) i+=sides;
            if(Side(stock[i].At(y))>0) i=(i+sides-1)%sides;
            else if(Side(stock[(i+1)%sides].At(y))<0) i=(i+1)%sides;
            ref readonly var a=ref stock[i];
            ref readonly var b=ref stock[(i+1)%sides];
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
