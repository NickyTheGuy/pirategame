using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Bind the imported stock before either a lean or a fall changes it.
    internal sealed class ClassicSkin
    {
        readonly Transform deck;
        readonly Mesh source;
        readonly Material[] paints;
        readonly Matrix4x4 toDeck;
        readonly Vector3 heel,axis,across,anchor;
        readonly Vector2 grain;
        readonly float step;
        readonly Vector2[] profile;
        internal readonly bool Jackal;
        internal const float Shoulder=2.6f;
        internal readonly Material Oak;
        internal readonly float Base;
        internal float Top => heel.y+profile[^1].x*axis.y;
        Mesh fittings;
        MeshRenderer foot;

        internal ClassicSkin(MeshFilter shaft,Transform deck)
        {
            this.deck=deck;
            source=shaft.sharedMesh;
            paints=shaft.GetComponent<MeshRenderer>().sharedMaterials;
            toDeck=deck.worldToLocalMatrix*shaft.transform.localToWorldMatrix;
            Jackal=shaft.name=="Mast";
            step=2*Mathf.PI/(Jackal ? 18 : 16);
            int oak=System.Array.FindIndex(paints,m=>m.name=="Oak");
            if(oak<0) oak=Jackal ? 0 : 2;
            Oak=paints[oak];

            // Each end of the lower oak shaft is a single tilted ring.
            // Take their centres from the bounds, independent of UV splits.
            var points=source.vertices;
            Bounds low=default,high=default;
            int first=-1,last=-1;
            foreach(int i in source.GetTriangles(oak))
            {
                var p=toDeck.MultiplyPoint3x4(points[i]);
                if(p.y<1)
                {
                    if(first<0) { first=i; low=new Bounds(p,Vector3.zero); }
                    low.Encapsulate(p);
                }
                else if(!Jackal || p.y<3) // Jackal also uses Oak on the topmast.
                {
                    if(last<0) { last=i; high=new Bounds(p,Vector3.zero); }
                    high.Encapsulate(p);
                }
            }
            Base=low.min.y;
            heel=low.center;
            float length=(high.center-heel).magnitude;
            axis=(high.center-heel)/length;
            across=Vector3.Cross(Vector3.right,axis);
            // Distances along the stock from the heel of the oak. The brigs
            // share the same shoulders but have different topmast lengths.
            if(Jackal)
            {
                profile=new Vector2[] {
                    new(0,.254f), new(length,.22f), new(10.66f-heel.y,.165f),
                    new(11.023f-heel.y,.184f), new(11.23f-heel.y,.129f),
                    new(15.794f-heel.y,.095f), new(15.875f-heel.y,.138f), new(15.99f-heel.y,.036f)
                };
            }
            else
            {
                int honey=System.Array.FindIndex(paints,m=>m.name=="Honey");
                float top=0;
                foreach(int i in source.GetTriangles(honey<0 ? 4 : honey))
                    top=Mathf.Max(top,Vector3.Dot(toDeck.MultiplyPoint3x4(points[i])-heel,axis));
                profile=new Vector2[] {
                    new(-.35f,.368f), new(-.06f,.347f), new(0,.31f), new(length,.19f),
                    new(length+1.03f,.167f), new(top,.081f), new(top+.31f,.078f)
                };
            }
            anchor=toDeck.MultiplyPoint3x4(points[first]);
            grain=source.uv[first];
        }

        internal void Sample(float y,float angle,out Vector3 point,out Vector2 uv,out Color32 ink,
            bool rebuild=false)
        {
            // Intersect the horizontal ray with the actual flat face. On
            // raked spars the axial height also changes along this ray.
            var ray=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
            float h=((Jackal ? Mathf.Min(y,Top) : y)-heel.y)/axis.y;
            float z=Vector3.Dot(ray,across);
            float a=(Mathf.Floor(Mathf.Atan2(ray.x,z)/step)+.5f)*step;
            float width=(ray.x*Mathf.Sin(a)+z*Mathf.Cos(a))/Mathf.Cos(.5f*step);
            float slope=Vector3.Dot(ray,axis);
            int i=1;
            if(rebuild) i=Jackal ? (y>Shoulder ? 2 : 1) : 3;
            else while(i<profile.Length-1 && h+slope*profile[i].y/width>profile[i].x) i++;
            var lo=profile[i-1];
            var hi=profile[i];
            float taper=(hi.y-lo.y)/(hi.x-lo.x);
            float r=lo.y+taper*(h-lo.x);
            point=heel+axis*h+ray*(r/(width-taper*slope));

            // Both FBXs project the grain along and diagonally across the
            // wood. Keep its original phase, including negative UVs.
            var d=point-anchor;
            uv=grain+new Vector2(Vector3.Dot(d,axis)/3.2f,(d.x-Vector3.Dot(d,across))/.94f);
            ink=new Color32(255,255,255,255);
        }

        // The Jackal bends at the existing vertex rings. Between the step
        // and the boom only the top edge of this one long strip rotates.
        internal Vector3 Lean(Vector3 p,Quaternion turn)
        {
            var pivot=Vector3.up*MastState.Hinge;
            if(p.y>=Shoulder) return pivot+turn*(p-pivot);
            float t=Mathf.InverseLerp(heel.y,Shoulder,p.y);
            float x=p.x*.22f/Mathf.Lerp(.254f,.22f,t);
            var edge=new Vector3(x,Shoulder-MastState.Hinge,0);
            return p+t*(turn*edge-edge);
        }

        // Carry the original end cap to the split and reuse the first shaft
        // ring. At the two tallest teeth the split crosses into the teak.
        internal Mesh Sever(MastTimber wood)
        {
            var mesh=Object.Instantiate(source);
            var points=source.vertices;
            var uv=source.uv;
            var local=toDeck.inverse;
            var rest=source.vertices;
            for(int i=0;i<rest.Length;i++) rest[i]=toDeck.MultiplyPoint3x4(rest[i]);

            void Move(int i)
            {
                var p=rest[i];
                if(p.y>Shoulder+.001f) return;
                var radial=p-heel-axis*((p.y-heel.y)/axis.y);
                float a=Mathf.Atan2(radial.x,radial.z);
                float cut=MastState.Hinge+wood.Splinter(a);
                if(p.y>=cut) return;
                Sample(cut,a,out var point,out uv[i],out _);
                points[i]=local.MultiplyPoint3x4(point);
            }

            // Leave the lower fittings on the deck. The brig's painted
            // heel also contains the end cap, originally at y=0.
            for(int i=0;i<paints.Length;i++)
            {
                string paint=paints[i].name;
                bool body=paints[i]==Oak || Jackal && paint=="Teak";
                bool trim=paint is "Indigo" or "Braid" or "Brass" or "Cord";
                if(!body && !trim) continue;
                var indices=source.GetTriangles(i);
                var kept=trim ? new List<int>(indices.Length) : null;
                for(int j=0;j<indices.Length;j+=3)
                {
                    int a=indices[j],b=indices[j+1],c=indices[j+2];
                    if(trim)
                    {
                        float top=Mathf.Max(rest[a].y,Mathf.Max(rest[b].y,rest[c].y));
                        if(top<MastState.Hinge && !(paint=="Indigo" && top<.05f)) continue;
                        kept.Add(a); kept.Add(b); kept.Add(c);
                    }
                    if(body || paint=="Indigo") { Move(a); Move(b); Move(c); }
                }
                if(trim) mesh.SetTriangles(kept,i,false);
            }
            mesh.vertices=points;
            mesh.uv=uv;
            mesh.RecalculateBounds();
            return mesh;
        }

        internal void ShowFoot(bool show)
        {
            if(show && !foot) BuildFoot();
            if(foot) foot.enabled=show;
        }

        void BuildFoot()
        {
            var points=source.vertices;
            var normals=source.normals;
            var tangents=source.tangents;
            var uv=source.uv;
            var map=new Dictionary<int,int>();
            var vertices=new List<Vector3>();
            var directions=new List<Vector3>();
            var tex=new List<Vector2>();
            var along=new List<Vector4>();
            var bands=new List<Material>();
            var parts=new List<List<int>>();
            var normal=toDeck.inverse.transpose;
            bool reverse=toDeck.determinant<0;

            int Corner(int i)
            {
                if(map.TryGetValue(i,out int k)) return k;
                map[i]=k=vertices.Count;
                vertices.Add(toDeck.MultiplyPoint3x4(points[i]));
                directions.Add(normal.MultiplyVector(normals[i]).normalized);
                tex.Add(uv[i]);
                if(tangents.Length!=0)
                {
                    var tangent=tangents[i];
                    var a=toDeck.MultiplyVector(tangent).normalized;
                    along.Add(new Vector4(a.x,a.y,a.z,reverse ? -tangent.w : tangent.w));
                }
                return k;
            }

            // Each hoop is a separate island entirely above or below the cut.
            for(int i=0;i<paints.Length;i++)
            {
                if(paints[i].name is not ("Indigo" or "Braid" or "Brass" or "Cord")) continue;
                var indices=source.GetTriangles(i);
                var band=new List<int>();
                for(int j=0;j<indices.Length;j+=3)
                {
                    if(toDeck.MultiplyPoint3x4(points[indices[j]]).y>=MastState.Hinge) continue;
                    band.Add(Corner(indices[j]));
                    band.Add(Corner(indices[j+(reverse ? 2 : 1)]));
                    band.Add(Corner(indices[j+(reverse ? 1 : 2)]));
                }
                if(band.Count==0) continue;
                parts.Add(band);
                bands.Add(paints[i]);
            }
            fittings=new Mesh {name="Mast foot",subMeshCount=parts.Count};
            fittings.SetVertices(vertices);
            fittings.SetNormals(directions);
            fittings.SetUVs(0,tex);
            for(int i=0;i<parts.Count;i++) fittings.SetTriangles(parts[i],i);
            if(along.Count>0) fittings.SetTangents(along);
            else fittings.RecalculateTangents();
            var t=new GameObject("Mast foot");
            t.transform.SetParent(deck,false);
            t.AddComponent<MeshFilter>().sharedMesh=fittings;
            foot=t.AddComponent<MeshRenderer>();
            foot.sharedMaterials=bands.ToArray();
        }

        internal void Close()
        {
            if(foot) Object.Destroy(foot.gameObject);
            if(fittings) Object.Destroy(fittings);
        }
    }
}