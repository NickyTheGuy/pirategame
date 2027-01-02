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
                    if(t.name=="Mast") spars[0].wood.BindClassic(t.GetComponent<MeshFilter>());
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
            foreach(var spar in spars) spar.wood.BindClassic(spar.shaft);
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
}
