using System.Collections.Generic;
using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Gunnery
{
    // Cosmetic scars belong to this commission. Each ridge is seated on
    // the local collision surface at impact, so a cracked yard follows the
    // ship without a depth texture, a decal camera or another moving part.
    internal sealed class SparDamage : MonoBehaviour
    {
        const int Marks=10, Ridges=13;
        struct Sliver
        {
            internal Vector3 at,outward;
        }
        struct Blow
        {
            internal Vector3 at,axis,side;
            internal float seed;
        }
        readonly Blow[] hits=new Blow[Marks];
        readonly Sliver[] slivers=new Sliver[Marks*Ridges];
        readonly List<Vector3> points=new();
        readonly List<Vector2> uv=new();
        readonly List<Color32> paint=new();
        readonly List<int> indices=new();
        int next;
        HullDamage timber;
        int generation,commission;
        Mesh mesh;
        MeshRenderer display;
        Material oak;

        internal void Follow(Transform ship,HullDamage hull,int count,int code)
        {
            if(!ship)return;
            if(transform.parent==ship && timber==hull && generation==count && commission==code)return;
            timber=hull;
            generation=count;
            commission=code;
            if(transform.parent!=ship)transform.SetParent(ship,false);
            System.Array.Clear(hits,0,hits.Length);
            next=0;
            if(display)display.enabled=false;
        }

        internal bool Cut(in SparStrike blow,RaycastHit wood)
        {
            var n=blow.Radius>0 ? blow.Normal : wood.normal;
            var spot=blow.Radius>0 ? blow.Point : wood.point;
            var grain=Vector3.ProjectOnPlane(blow.Grain,n);
            if(grain.sqrMagnitude<.42f)return false;
            grain.Normalize();
            var side=Vector3.Cross(grain,n);
            // Reuse the old notch if a battery sends two rounds into it.
            int slot=next;
            for(int i=0;i<hits.Length;i++)
                if(hits[i].axis.sqrMagnitude>0 && (spot-hits[i].at).sqrMagnitude<.018f)
                {slot=i;break;}
            if(slot==next)next=(next+1)%Marks;
            hits[slot]=new Blow{at=spot,axis=grain,side=side,
                seed=Vector3.Dot(spot,new Vector3(37,29,43))};
            // Hug the curvature. Reject the far side, nearby fittings and
            // perpendicular faces. Only cast at a fresh hit, never per frame.
            for(int j=0;j<Ridges;j++)
            {
                var p=spot+side*((j-Ridges/2)*.021f);
                var ray=new Ray(p+n*.11f,-n);
                ref var fibre=ref slivers[slot*Ridges+j];
                fibre=default;
                if(blow.Radius>0)
                {
                    // Follow the curved flank of a turned mast. Leave the
                    // silhouette clear when the upper spar is very narrow.
                    float x=(j-Ridges/2)*.021f;
                    float r=blow.Radius;
                    if(Mathf.Abs(x)>.9f*r)continue;
                    float depth=Mathf.Sqrt(r*r-x*x);
                    fibre=new Sliver{at=p+n*(depth-r),outward=(n*depth+side*x)/r};
                    continue;
                }
                if(!wood.collider.Raycast(ray,out var hit,.26f) || Vector3.Dot(n,hit.normal)<.38f ||
                    Mathf.Abs(Vector3.Dot(grain,hit.normal))>.37f)continue;
                fibre=new Sliver{at=hit.point,outward=hit.normal};
            }
            Rebuild();
            return display.enabled;
        }

        void Point(Vector3 p,Color32 c,float x,float y)
        {
            points.Add(p);
            paint.Add(c);
            uv.Add(new Vector2(x,y));
        }

        void Split(in Blow hit,in Sliver sliver,int j)
        {
            if(sliver.outward==Vector3.zero)return;
            var side=hit.side;
            var n=sliver.outward;
            var up=hit.axis;
            float seed=hit.seed+17.1f*j;
            float w=1-Mathf.Abs(j-Ridges/2f+.5f)*.14f;
            float scatter=Mathf.Sin(seed*.69f)*Mathf.Cos(seed*2.83f);
            float r=Mathf.Sin(seed+1.7f*scatter);
            // One side of a yard hit often runs well past the other.
            // Keep that bias consistent across the whole bundle of fibres.
            float run=Mathf.Sin(hit.seed*1.37f);
            float uvTop=.72f+.18f*scatter;
            float high=(.22f+.15f*r+.11f*Mathf.Sin(5*seed))*w+.143f;
            float low=(.26f+.2f*Mathf.Cos(2.4f*seed))*w+.14f;
            high*=1+.35f*run;
            low*=1-.35f*run;
            float core=(.041f+.067f*w+.014f*r)*(1+.14f*Mathf.Sin(hit.seed+j*.41f));
            float nick=core*w*(.73f+.26f*scatter);
            // The shot crushes an irregular bowl. Adjacent fibres part
            // at different heights, a few still attached to the rim.
            var p=sliver.at+n*(.01f+.0039f*scatter)
                +up*(.026f*r+.017f*scatter+.003f*(j-Ridges/2));
            var edge=side*.0113f;
            var lip=n*(.019f+.013f*Mathf.Cos(seed));
            Color32 heart=new(74,36,13,255);
            Color32 crack=new(32,16,10,255);
            Color32 bark=new(148,79,36,255);
            Color32 grain=new(208,132,61,255);
            Color32 torn=new(245,193,120,255);
            int k=points.Count;
            Point(p-low*up,crack,.4f,.01f);
            Point(p-edge-core*up,bark,.38f,.36f);
            Point(p+edge-core*up+lip,r<.2f ? torn : grain,.33f,.36f);
            Point(p-edge-up*nick,heart,.45f,.43f);
            Point(p+edge-up*(nick*.87f)+n*.003f,crack,.55f,.46f);
            Point(p-edge+up*(nick*.72f)+n*.002f,crack,.45f,.56f);
            Point(p+edge+up*nick,scatter>.24f ? bark : heart,.55f,.57f);
            Point(p-edge+up*core+lip,r>0 ? grain : bark,.6f,uvTop);
            Point(p+edge+up*core,r<.2f ? grain : torn,.67f,uvTop);
            Point(p+up*high,crack,.59f,1);
            Tri(0,1,2); Tri(1,3,2); Tri(3,4,2);
            Tri(3,5,4); Tri(4,5,6); Tri(5,7,6);
            Tri(6,7,8); Tri(7,9,8);
            if(r>.37f)
            {
                Point(p+up*high+lip*2.1f+edge*r,torn,.69f,1);
                Tri(7,8,10); Tri(7,10,9);
            }
            if(r<-.51f)
            {
                Point(p-low*up+lip*2.46f-edge*r,torn,.28f,.01f);
                Tri(10,2,1); Tri(10,0,2);
            }
            void Tri(int a,int b,int c)
            {
                indices.Add(k+a);
                indices.Add(k+b);
                indices.Add(k+c);
            }
        }

        void Rebuild()
        {
            if(!mesh)
            {
                mesh=new Mesh{name="Scored timbers"};
                oak=new Material(Resources.Load<Shader>("Driftwood"));
                gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                display=gameObject.AddComponent<MeshRenderer>();
                display.sharedMaterial=oak;
                display.shadowCastingMode=ShadowCastingMode.Off;
            }
            points.Clear();
            paint.Clear();
            uv.Clear();
            indices.Clear();
            for(int i=0;i<Marks;i++)
            {
                if(hits[i].axis==Vector3.zero)continue;
                for(int j=0;j<Ridges;j++)Split(hits[i],slivers[i*Ridges+j],j);
            }
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(paint);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
            display.enabled=points.Count>0;
        }

        void OnDestroy()
        {
            if(oak)Destroy(oak);
            if(mesh)Destroy(mesh);
        }
    }
}
