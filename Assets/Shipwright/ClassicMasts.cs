using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // The original FBX ships keep their rig in named pieces. Bind these
    // before PatrolFittings combines the stationary parts of the deck.
    internal sealed class ClassicMasts
    {
        const float Hinge = MastState.Hinge;
        readonly Spar[] spars;
        readonly List<JackalPart> jackal;
        readonly Transform stays;
        float last = float.NegativeInfinity, angle, startAngle;

        sealed class Spar
        {
            internal Transform frame;
            internal Vector3 pivot;
            internal int hits = -1;
            internal float changed;
            internal MastTimber wood;
            internal MeshFilter shaft;
            Mesh whole,upper;

            // The lower mast export also includes shrouds. Cut only the
            // shaft, in deck metres, and leave the shared FBX untouched.
            internal void Snap()
            {
                if(!upper)
                {
                    whole=shaft.sharedMesh;
                    upper=Object.Instantiate(whole);
                    var points=whole.vertices;
                    var deck=frame.worldToLocalMatrix*shaft.transform.localToWorldMatrix;
                    var local=deck.inverse;
                    for(int j=0;j<points.Length;j++)
                    {
                        var p=deck.MultiplyPoint3x4(points[j]);
                        if(p.y>=Hinge) continue;
                        var radial=p-wood.Centre(p.y);
                        if(radial.sqrMagnitude>.45f*.45f) continue;
                        float cut=Hinge+MastTimber.Splinter(Mathf.Atan2(radial.x,radial.z));
                        points[j]=local.MultiplyPoint3x4(wood.Centre(cut)+radial);
                    }
                    upper.vertices=points;
                    upper.RecalculateBounds();
                }
                shaft.sharedMesh=upper;
            }

            internal void Restore()
            {
                if(whole) shaft.sharedMesh=whole;
                frame.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                frame.gameObject.SetActive(true);
            }

            internal void Close()
            {
                if(upper) Object.Destroy(upper);
                wood.Close();
            }
        }

        static Transform Child(Transform parent,string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent,false);
            return t;
        }

        internal ClassicMasts(Transform root,int slice)
        {
            if(slice==FleetWater.Player(1))
            {
                // Both copies of the sloop are bound at the deck origin.
                // The local FBX may be reflected, the neighbour root is not.
                var frame = new GameObject("Mast fracture").transform;
                frame.SetParent(root,true);
                spars = new[] { new Spar {wood=new MastTimber(frame,slice,0),pivot=Vector3.up*Hinge} };
                jackal = new List<JackalPart>();
                foreach(var t in root.GetComponentsInChildren<Transform>(true))
                {
                    // Rotate each sail's parent, retaining its existing reef scale.
                    bool fold = t.name is "Gaff mainsail" or "Flying jib" or "Gaff mainsail fold" or "Flying jib fold";
                    if(fold && t.GetComponent<MeshFilter>()) continue;
                    bool fixedFoot = t.name is "Mast" or "Port shrouds" or "Starboard shrouds" or
                        "Standing rig" or "Running tackle" or "Sheets";
                    if(fold || fixedFoot || t.name is "Gaff" or "Boom" or "Swallowtail" or "Gaff halyard")
                        jackal.Add(new JackalPart(t,fixedFoot));
                }
                return;
            }

            spars = new Spar[2];
            for(int i=0;i<2;i++)
                spars[i] = new Spar {
                    frame=Child(root,i==0 ? "Main rig" : "Fore rig"),
                    wood=new MastTimber(root,slice,i),
                    pivot=new Vector3(0,Hinge,MastState.ClassicZ(slice,i,Hinge))
                };

            stays = Child(root,"Stays between masts");
            foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                string name = renderer.name;
                // Deck channels, pin rails and the separate bowsprit stay put.
                if(name.Contains("chainplates") || name.Contains("pin rail")) continue;
                Transform rig;
                if(name.StartsWith("Stays |") || name.StartsWith("Halyard tails |")) rig=stays;
                else if(name.StartsWith("Main ") || name.StartsWith("Pennant") ||
                    name.StartsWith("Canvas | Main") || name.StartsWith("Canvas | Gaff") ||
                    slice==2 && name.StartsWith("Ensign")) rig=spars[0].frame;
                else if(name.StartsWith("Fore ") || name.StartsWith("Topsail |") || name.StartsWith("Jib |") ||
                    name.StartsWith("Canvas | Fore") || name.StartsWith("Canvas | Jib")) rig=spars[1].frame;
                else continue;
                // Includes the live torn mesh alongside the uncut export.
                renderer.transform.SetParent(rig,true);
                if(name.Contains("lower mast"))
                    spars[rig==spars[0].frame ? 0 : 1].shaft=renderer.GetComponent<MeshFilter>();
            }
        }

        internal void Show(MastState state,float seaTime)
        {
            bool continuous=seaTime>=last && seaTime-last<.5f;
            last=seaTime;
            bool broken=false;
            for(int i=0;i<spars.Length;i++)
            {
                var spar=spars[i];
                int hits=state.Hits(i);
                bool changed=hits!=spar.hits;
                if(changed)
                {
                    spar.changed=seaTime;
                    startAngle=angle;
                    spar.hits=hits;
                }
                // Do not replay a wreck on first sight or after time away.
                if(!continuous) spar.changed=float.NegativeInfinity;
                float dt=Mathf.Max(0,seaTime-spar.changed);
                int stage=state.Stage(i);
                if(hits<4)
                {
                    if(jackal!=null)
                    {
                        float target=state.Lean(i);
                        if(!changed && angle==target) continue;
                        angle=Mathf.SmoothStep(startAngle,target,dt/.4f);
                        foreach(var part in jackal) part.Bend(angle);
                    }
                    else
                    {
                        if(!changed) continue;
                        spar.Restore();
                    }
                    spar.wood.Show(hits,0,angle);
                    continue;
                }

                broken=true;
                spar.wood.Show(4,stage,0);
                if(dt>=3.2f || stage>0)
                {
                    if(jackal!=null)
                    {
                        foreach(var part in jackal) part.Hide(true);
                        angle=0;
                    }
                    else if(spar.frame.gameObject.activeSelf) spar.frame.gameObject.SetActive(false);
                    continue;
                }
                // The severed rig pivots, clears the rail, then drops into the
                // sea. Its own canvas and tears stay with it until immersion.
                float t=Mathf.Clamp01(dt/1.8f);
                float loose=Mathf.Max(0,dt-1.44f);
                float degrees=Mathf.Lerp(startAngle,90,t*(.17f+.83f*t))+17*Mathf.Min(loose,1);
                float slide=4.7f*loose, drop=4.905f*loose*loose;
                if(jackal!=null)
                {
                    foreach(var part in jackal) part.Fall(degrees,slide,drop);
                }
                else
                {
                    if(changed) spar.Snap();
                    var fall=Quaternion.AngleAxis(degrees,Vector3.back);
                    var drift=new Vector3(slide,-drop,0);
                    spar.frame.SetLocalPositionAndRotation(spar.pivot-fall*spar.pivot+drift,fall);
                }
            }
            if(stays && stays.gameObject.activeSelf==broken) stays.gameObject.SetActive(!broken);
        }

        // The mast step and shroud feet never leave the deck until the break.
        // Only a few meshes span the hinge. Sail hoist still owns scale and
        // the normal sail and flag updates still own the rendered cloth.
        sealed class JackalPart
        {
            readonly Transform part;
            readonly Vector3 at,pivot,right,up,axis;
            readonly Quaternion rest;
            readonly MeshFilter filter;
            readonly Vector3 toe,stock,across;
            Mesh original,bent;
            Vector3[] points,moved;
            Renderer[] renderers;
            bool hidden,falling;

            internal JackalPart(Transform t,bool fixedFoot)
            {
                part=t;
                at=t.localPosition;
                rest=t.localRotation;
                pivot=t.parent.InverseTransformPoint(Vector3.up*Hinge);
                up=t.parent.InverseTransformVector(Vector3.up);
                right=t.parent.InverseTransformVector(Vector3.right);
                axis=Vector3.Cross(up,right).normalized;
                if(!fixedFoot) return;
                filter=t.GetComponent<MeshFilter>();
                toe=t.InverseTransformPoint(Vector3.up*Hinge);
                stock=t.InverseTransformVector(Vector3.up).normalized;
                across=Vector3.Cross(stock,t.InverseTransformVector(Vector3.right)).normalized;
            }

            internal void Hide(bool value)
            {
                if(hidden==value) return;
                hidden=value;
                renderers??=part.GetComponentsInChildren<Renderer>(true);
                foreach(var r in renderers) r.forceRenderingOff=value;
            }

            void Pose(float angle,float slide=0,float drop=0)
            {
                var turn=Quaternion.AngleAxis(angle,axis);
                var p=pivot+turn*(at-pivot)+right*slide-up*drop;
                part.SetLocalPositionAndRotation(p,turn*rest);
            }

            internal void Fall(float angle,float slide,float drop)
            {
                if(!falling && filter)
                {
                    // Clip the departing stock at the split so the foot
                    // never swings out through the stump or nearby sailors.
                    if(part.name=="Mast") Shape(0,true);
                    else if(original) filter.sharedMesh=original;
                }
                falling=true;
                Pose(angle,slide,drop);
            }

            internal void Bend(float angle)
            {
                Hide(false);
                if(falling)
                {
                    part.SetLocalPositionAndRotation(at,rest);
                    falling=false;
                }
                if(!filter) { Pose(angle); return; }
                if(angle==0)
                {
                    if(original) filter.sharedMesh=original;
                    return;
                }
                Shape(angle,false);
            }

            void Shape(float angle,bool sever)
            {
                if(!bent)
                {
                    original=filter.sharedMesh;
                    bent=Object.Instantiate(original);
                    points=original.vertices;
                    moved=new Vector3[points.Length];
                }
                var turn=Quaternion.AngleAxis(angle,across);
                for(int j=0;j<points.Length;j++)
                {
                    Vector3 d=points[j]-toe;
                    float h=Vector3.Dot(d,stock);
                    if(sever) moved[j]=points[j]-Mathf.Min(0,h)*stock;
                    else moved[j]=h>0 ? toe+turn*d : points[j];
                }
                bent.vertices=moved;
                bent.RecalculateBounds();
                if(filter.sharedMesh!=bent) filter.sharedMesh=bent;
            }

            internal void Close()
            {
                if(bent) Object.Destroy(bent);
            }
        }

        internal void Close()
        {
            if(jackal!=null) foreach(var part in jackal) part.Close();
            foreach(var spar in spars) spar.Close();
        }
    }

    // Deck-space oak shared by the original and fitted ships.
    // Recut only on a hit or completed repair, never on a draw or wave.
    internal sealed class MastTimber
    {
        float Hinge => line.Snap;
        readonly Transform deck;
        readonly SparLine line;
        readonly int slice,index;
        int lastHits,lastStage;
        float lastLean;
        Mesh mesh;
        Material oak;
        Renderer wood;
        Vector3[] rest,moved;

        internal MastTimber(Transform root,int slice,int mast)
        {
            deck=root;
            this.slice=slice;
            index=mast;
            line=FleetSpars.On(slice)[mast];
        }

        internal Vector3 Centre(float y) => new(0,y,slice<3 ? MastState.ClassicZ(slice,index,y) :
            Mathf.Lerp(line.Foot.z,line.Head.z,y/line.Head.y));

        internal static float Splinter(float angle) =>
            .17f*Mathf.Sin(angle*3)+.13f*Mathf.Sin(angle*7)+.115f*Mathf.Cos(angle*11);

        // Shaft tapers from the source meshes. The sloop has a short heel
        // below the boom, and the larger ships have an overlapping topmast.
        float Radius(float y)
        {
            if(slice<3) return .313f-.0088f*y;
            if(slice<FleetWater.Player(1)) return line.Radius-.005f*(y-line.Deck);
            if(slice==FleetWater.Player(1)) return y<2.6f ? .266f-.0177f*y : .22f-.0068f*(y-2.6f);
            if(y<line.Join) return line.Radius*(1-.293f*y/line.Join);
            return Mathf.Lerp(line.Radius*.73f,.077f,Mathf.InverseLerp(line.Join,line.Head.y,y));
        }

        Vector3 Surface(float y,float a,float lift=0) =>
            Centre(y)+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*(Radius(y)+lift);

        internal void Show(int hits,int stage,float leanDegrees)
        {
            if(hits==4) leanDegrees=0;
            bool changed=lastHits!=hits || lastStage!=stage;
            if(!changed && leanDegrees==lastLean) return;
            lastHits=hits;
            lastStage=stage;
            lastLean=leanDegrees;
            if(hits==0)
            {
                if(wood) wood.enabled=false;
                return;
            }
            if(!mesh)
            {
                var t=new GameObject("Fractured timber");
                t.transform.SetParent(deck,false);
                mesh=new Mesh {name="Split oak"};
                t.AddComponent<MeshFilter>().sharedMesh=mesh;
                wood=t.AddComponent<MeshRenderer>();
                oak=new Material(Resources.Load<Shader>("Driftwood"));
                wood.sharedMaterial=oak;
            }
            wood.enabled=true;
            if(changed) Build(hits,stage);
            if(leanDegrees==0)
            {
                if(!changed) mesh.vertices=rest;
                return;
            }
            var turn=Quaternion.AngleAxis(leanDegrees,Vector3.back);
            var pivot=Centre(Hinge);
            for(int i=0;i<rest.Length;i++)
                moved[i]=slice>FleetWater.Player(1) || rest[i].y>Hinge ? pivot+turn*(rest[i]-pivot) : rest[i];
            mesh.vertices=moved;
            mesh.RecalculateBounds();
        }

        void Build(int hits,int stage)
        {
            const int sides=24;
            const float step=2*Mathf.PI/sides;
            var points=new List<Vector3>();
            var dye=new List<Color32>();
            var uv=new List<Vector2>();
            var faces=new List<int>();
            Color32 dark=new(31,13,8,0), bark=new(132,66,33,0), raw=new(235,164,79,0),
                pale=new(255,206,126,0), iron=new(51,48,44,0), hemp=new(190,145,87,0);

            void Point(Vector3 p,Color32 colour)
            {
                points.Add(p);
                dye.Add(colour);
                uv.Add(new Vector2(.5f+.44f*p.x,p.y));
            }
            void Face(int a,int b,int c)
            {
                faces.Add(a); faces.Add(b); faces.Add(c);
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 low,Color32 high)
            {
                int k=points.Count;
                Point(a,low); Point(b,low); Point(c,high); Point(d,high);
                Face(k,k+1,k+2); Face(k,k+2,k+3);
            }
            void Ring(float y,float height,float projection,Color32 tint)
            {
                for(int j=0;j<sides;j++)
                {
                    float a=j*step,b=(j+1)*step;
                    var p=Surface(y,a,projection);
                    var q=Surface(y,b,projection);
                    var r=Surface(y+height,b,projection);
                    var s=Surface(y+height,a,projection);
                    Quad(Surface(y-.013f,a),Surface(y-.013f,b),q,p,dark,tint);
                    Quad(p,q,r,s,tint,tint);
                    Quad(s,r,Surface(y+height+.013f,b),Surface(y+height+.013f,a),tint,bark);
                }
            }

            if(hits<4)
            {
                // Each stroke lengthens existing cracks and opens new ones.
                // Three connected strips give a charred bed, a sunlit peeled
                // lip and the sloping edge where that lip meets sound wood.
                for(int j=0;j<3+3*hits;j++)
                {
                    float seed=j*13.76f+index;
                    float a=j*2.4f;
                    float y=Hinge+.22f*Mathf.Sin(seed)+(j>6 ? .84f : 0);
                    float length=(.26f+.22f*hits)*(1+.31f*Mathf.Cos(seed));
                    float width=.045f+.03f*hits;
                    for(int s=0;s<=8;s++)
                    {
                        float t=(s-4)*.25f;
                        float h=y+t*length;
                        float w=width*(1-t*t)*(.95f+.21f*Mathf.Sin(seed+s*3));
                        float b=a+.12f*t+.074f*Mathf.Sin(4.3f*s+seed);
                        int k=points.Count;
                        Point(Surface(h,b-1.6f*w,.006f),bark);
                        Point(Surface(h,b-w,.013f),dark);
                        Point(Surface(h,b+.29f*w,.018f),dark);
                        Point(Surface(h,b+.54f*w,.02f+.18f*w),pale);
                        Point(Surface(h,b+1.54f*w,.008f),bark);
                        if(s==0) continue;
                        for(int l=k;l<k+4;l++)
                        {
                            Face(l-5,l-4,l);
                            Face(l,l-4,l+1);
                        }
                    }
                }
            }
            else
            {
                // A continuous ragged rim surrounds darker recessed heartwood.
                // Replacement lengths have square ends and lashed scarf joints.
                float segment=(line.Head.y-Hinge)/3;
                float height=Hinge+segment*stage;
                float Rim(int j) => stage>0 ? height : height+Splinter(j*step);
                for(int j=0;j<sides;j++)
                {
                    float a=j*step,b=(j+1)*step;
                    float u=Rim(j),v=Rim(j+1);
                    Color32 timber=Color32.Lerp(bark,raw,.18f+.13f*Mathf.Sin(j*13.9f));
                    float lo=0;
                    for(int section=0;section<=stage;section++)
                    {
                        float y=section==stage ? u : Hinge+segment*section;
                        float z=section==stage ? v : y;
                        Quad(Surface(lo,a),Surface(lo,b),Surface(z,b),Surface(y,a),bark,timber);
                        lo=y;
                        timber=Color32.Lerp(timber,raw,.37f);
                    }
                    float floor=stage==0 ? Hinge-.41f : height;
                    float cut=stage==0 ? .22f : 0;
                    Vector3 p=Surface(u,a),q=Surface(v,b);
                    Vector3 r=Surface(v-cut,b,-Radius(v)*.45f),s=Surface(u-cut,a,-Radius(u)*.45f);
                    Quad(p,q,r,s,j%3==0 ? pale : raw,bark);
                    int k=points.Count;
                    Point(r,raw); Point(s,timber); Point(Centre(floor),stage==0 ? dark : bark);
                    Face(k,k+1,k+2);
                }
                Ring(line.Deck+.08f,.17f,.057f,iron);
                for(int j=0;j<4;j++) Ring(line.Deck+.89f+j*.042f,.031f,.024f,hemp);
                for(int section=0;section<stage;section++)
                {
                    float y=Hinge+segment*section;
                    for(int j=0;j<8;j++)
                    {
                        float a=j*step*3+.28f*section,b=a+.50f;
                        float lo=y-.61f,hi=y+.65f+.12f*Mathf.Cos(j*4);
                        var p=Surface(lo,a,.045f); var q=Surface(lo,b,.045f);
                        var r=Surface(hi,b,.045f); var s=Surface(hi,a,.045f);
                        Quad(p,q,r,s,bark,raw);
                        Quad(Surface(lo,a),p,s,Surface(hi,a),dark,bark);
                        Quad(q,Surface(lo,b),Surface(hi,b),r,dark,bark);
                        Quad(s,r,Surface(hi,b),Surface(hi,a),raw,pale);
                    }
                    Ring(y-.47f,.095f,.06f,iron);
                    Ring(y+.4f,.095f,.06f,iron);
                    for(int j=0;j<5;j++) Ring(y-.1f+j*.043f,.032f,.066f,hemp);
                }
            }
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(dye);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(faces,0);
            if(hits<4)
            {
                rest=points.ToArray();
                moved=new Vector3[rest.Length];
            }
        }

        internal void Close()
        {
            if(wood) Object.Destroy(wood.gameObject);
            if(mesh) Object.Destroy(mesh);
            if(oak) Object.Destroy(oak);
        }
    }
}
