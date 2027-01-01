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
        Material oak;
        float last = float.NegativeInfinity, angle, startAngle;

        sealed class Spar
        {
            internal Transform frame;
            internal Vector3 pivot;
            internal int hits = -1;
            internal float changed;
            internal Mesh split;
            internal Renderer fibres;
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
                spars = new[] { new Spar {frame=Child(frame,"Grain"),pivot=Vector3.up*Hinge} };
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
            }
        }

        internal void Show(MastState state,float seaTime)
        {
            bool continuous = seaTime>=last && seaTime-last<.5f;
            last=seaTime;
            bool broken=false;
            for(int i=0;i<spars.Length;i++)
            {
                var spar=spars[i];
                int hits=state.Hits(i);
                bool changed=hits!=spar.hits;
                if(changed)
                {
                    // A fresh snapshot of an old wreck skips the falling motion.
                    spar.changed=seaTime;
                    spar.hits=hits;
                    if(hits!=0 && !spar.split && (jackal!=null || hits==1)) Split(spar,i);
                    if(spar.fibres) spar.fibres.enabled=hits!=0;
                }
                if(!continuous) spar.changed=float.NegativeInfinity;
                float dt=Mathf.Max(0,seaTime-spar.changed);
                if(jackal!=null)
                {
                    if(changed) startAngle=angle;
                    float target=state.Lean(i);
                    if(angle==target) continue;
                    angle=Mathf.SmoothStep(startAngle,target,dt/.4f);
                    foreach(var part in jackal) part.Lean(angle);
                    var turn=Quaternion.AngleAxis(angle,Vector3.back);
                    spar.frame.SetLocalPositionAndRotation(spar.pivot-turn*spar.pivot,turn);
                    continue;
                }
                if(hits<2)
                {
                    if(!changed) continue;
                    spar.frame.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
                    spar.frame.gameObject.SetActive(true);
                    continue;
                }

                broken=true;
                // First rotate around the split. The heel then tears free,
                // slides over the rail and sinks below the local sea surface.
                if(dt>=3.2f)
                {
                    if(spar.frame.gameObject.activeSelf) spar.frame.gameObject.SetActive(false);
                    continue;
                }
                float t=Mathf.Clamp01(dt/1.8f);
                float loose=Mathf.Max(0,dt-1.44f);
                var fall=Quaternion.AngleAxis(90*t*(.17f+.83f*t)+17*Mathf.Min(loose,1),Vector3.back);
                var drift=new Vector3(4.7f*loose,-4.905f*loose*loose,0);
                spar.frame.SetLocalPositionAndRotation(spar.pivot-fall*spar.pivot+drift,fall);
            }
            if(stays && stays.gameObject.activeSelf==broken) stays.gameObject.SetActive(!broken);
        }

        // The mast step and shroud feet never leave the deck. Only these
        // few meshes need a bend. Sails, flag and spars keep their own poses.
        sealed class JackalPart
        {
            readonly Transform part;
            readonly Vector3 at,pivot,up,axis;
            readonly Quaternion rest;
            readonly MeshFilter filter;
            Mesh original,bent;
            Vector3[] points,moved;

            internal JackalPart(Transform t,bool fixedFoot)
            {
                part=t;
                at=t.localPosition;
                rest=t.localRotation;
                if(fixedFoot) filter=t.GetComponent<MeshFilter>();
                var space=filter ? t : t.parent;
                pivot=space.InverseTransformPoint(Vector3.up*Hinge);
                up=space.InverseTransformVector(Vector3.up);
                axis=Vector3.Cross(up,space.InverseTransformVector(Vector3.right)).normalized;
            }

            internal void Lean(float angle)
            {
                var turn=Quaternion.AngleAxis(angle,axis);
                if(!filter)
                {
                    part.SetLocalPositionAndRotation(pivot+turn*(at-pivot),turn*rest);
                    return;
                }
                if(!bent)
                {
                    original=filter.sharedMesh;
                    bent=Object.Instantiate(original);
                    points=original.vertices;
                    moved=new Vector3[points.Length];
                }
                if(angle==0) { filter.sharedMesh=original; return; }
                for(int j=0;j<points.Length;j++)
                {
                    Vector3 d=points[j]-pivot;
                    moved[j]=Vector3.Dot(d,up)>0 ? pivot+turn*d : points[j];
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

        // Tapered raw fibres around an uneven dark split at the hinge.
        // Seed from the sector so every observer sees the same silhouette.
        void Split(Spar spar,int mast)
        {
            int count=jackal!=null ? 18 : 20;
            float radius=jackal!=null ? .231f : .294f;
            float rake=jackal!=null ? 0 : mast==0 ? .036f : .022f;
            var points=new List<Vector3>();
            var dye=new List<Color32>();
            var triangles=new List<int>();
            var uv=new List<Vector2>();
            var split=new Color32(39,19,8,0);
            var bark=new Color32(146,75,31,0);
            var fibre=new Color32(243,177,99,0);
            for(int j=0;j<count;j++)
            {
                float phase=j*Mathf.PI*2/count;
                float seed=Mathf.Sin(phase*7+mast);
                float seam=.11f*Mathf.Sin(phase*3)+.05f*seed;
                var n=new Vector3(Mathf.Sin(phase),0,Mathf.Cos(phase));
                var side=Vector3.Cross(n,Vector3.up)*radius*(Mathf.PI/count);
                var up=new Vector3(0,1,-rake);
                var centre=spar.pivot+n*radius+up*seam;
                int k=points.Count;
                Point(centre-up*(.37f+.17f*seed)+side*.48f,bark);
                Point(centre-side-up*.055f,split);
                Point(centre+side-up*.025f,split);
                Point(centre+up*.06f+n*.028f,fibre);
                Point(centre+up*(.31f-.19f*seed)+side*.63f,bark);
                triangles.AddRange(new[]{k,k+1,k+2,k+1,k+2,k+3,k+1,k+3,k+4,k+2,k+3,k+4});
            }
            void Point(Vector3 p,Color32 color)
            {
                points.Add(p);
                dye.Add(color);
                uv.Add(new Vector2(.5f,p.y));
            }
            var mesh=spar.split=new Mesh {name="Split oak"};
            mesh.SetVertices(points);
            mesh.SetColors(dye);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            var wood=Child(spar.frame,"Broken grain").gameObject;
            wood.AddComponent<MeshFilter>().sharedMesh=mesh;
            spar.fibres=wood.AddComponent<MeshRenderer>();
            if(!oak) oak=new Material(Resources.Load<Shader>("Driftwood"));
            spar.fibres.sharedMaterial=oak;
        }

        internal void Close()
        {
            if(jackal!=null) foreach(var part in jackal) part.Close();
            foreach(var spar in spars) if(spar.split) Object.Destroy(spar.split);
            if(oak) Object.Destroy(oak);
        }
    }
}
