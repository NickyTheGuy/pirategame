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
        readonly float length,radius,taper,step;
        readonly bool jackal;
        internal readonly Material Oak;
        internal readonly float Base;
        Mesh fittings;
        MeshRenderer foot;

        internal ClassicSkin(MeshFilter shaft,Transform deck)
        {
            this.deck=deck;
            source=shaft.sharedMesh;
            paints=shaft.GetComponent<MeshRenderer>().sharedMaterials;
            toDeck=deck.worldToLocalMatrix*shaft.transform.localToWorldMatrix;
            jackal=shaft.name=="Mast";
            step=2*Mathf.PI/(jackal ? 18 : 16);
            int oak=System.Array.FindIndex(paints,m=>m.name=="Oak");
            if(oak<0) oak=jackal ? 0 : 2;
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
                else if(!jackal || p.y<3) // Jackal also uses Oak on the topmast.
                {
                    if(last<0) { last=i; high=new Bounds(p,Vector3.zero); }
                    high.Encapsulate(p);
                }
            }
            Base=low.min.y;
            heel=low.center;
            length=(high.center-heel).magnitude;
            axis=(high.center-heel)/length;
            across=Vector3.Cross(Vector3.right,axis);
            radius=low.extents.z/axis.y;
            taper=(high.extents.z/axis.y-radius)/length;
            anchor=toDeck.MultiplyPoint3x4(points[first]);
            grain=source.uv[first];
        }

        internal void Sample(float y,float angle,out Vector3 point,out Vector2 uv,out Color32 ink)
        {
            // Intersect a horizontal ray with one flat face of the raked
            // polygon. Continue the Jackal's gentler taper above the boom.
            var ray=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
            float h=(y-heel.y)/axis.y;
            float r=radius+taper*h;
            if(jackal && h>length) r=.22f-(h-length)*(.055f/8.06f);
            float z=Vector3.Dot(ray,across);
            float a=(Mathf.Floor(Mathf.Atan2(ray.x,z)/step)+.5f)*step;
            float width=(ray.x*Mathf.Sin(a)+z*Mathf.Cos(a))/Mathf.Cos(.5f*step);
            point=heel+axis*h+ray*(r/(width-taper*Vector3.Dot(ray,axis)));

            // Both FBXs project the grain along and diagonally across the
            // wood. Keep its original phase, including negative UVs.
            var d=point-anchor;
            uv=grain+new Vector2(Vector3.Dot(d,axis)/3.2f,(d.x-Vector3.Dot(d,across))/.94f);
            ink=new Color32(255,255,255,255);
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
