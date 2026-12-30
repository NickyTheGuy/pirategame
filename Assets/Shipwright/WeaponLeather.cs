using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Cross sections in millimetres along each weapon's authored +Z axis.
    // One shared mesh per fitting. The three finishes share a blade curve,
    // stock and lock. The pistol muzzle is left open for differing lengths.
    internal static class WeaponLeather
    {
        internal enum Fit { Scabbard, Holster, Sling, Keeper }
        static readonly Mesh[] shapes=new Mesh[4];
        static Material leather,brass;

        internal static Transform Make(Fit fit,Transform parent)
        {
            if(!leather)
            {
                var lit=Resources.Load<Material>("DeckPaint");
                leather=new Material(lit) {name="Oiled leather",color=new Color(.34f,.16f,.074f)};
                leather.mainTexture=Resources.Load<Texture>("JackalPaint/Teak");
                leather.SetFloat("_Smoothness",.31f);
                brass=new Material(lit) {name="Aged brass",color=new Color(.71f,.47f,.21f)};
                brass.mainTexture=Texture2D.whiteTexture;
                brass.SetFloat("_Metallic",.48f);
                brass.SetFloat("_Smoothness",.54f);
            }
            var piece=new GameObject(fit.ToString(),typeof(MeshFilter),typeof(MeshRenderer));
            piece.transform.SetParent(parent,false);
            ref var mesh=ref shapes[(int)fit];
            if(!mesh) mesh=Cut(fit);
            piece.GetComponent<MeshFilter>().sharedMesh=mesh;
            piece.GetComponent<MeshRenderer>().sharedMaterials=new[]{leather,brass};
            return piece.transform;
        }

        static Mesh Cut(Fit fit)
        {
            const int sides=16;
            var points=new List<Vector3>();
            var uv=new List<Vector2>();
            var hide=new List<int>();
            var trim=new List<int>();
            void Ring(float z,float y,float rx,float ry,bool start=false,bool metal=false)
            {
                int first=points.Count;
                for(int j=0;j<sides;j++)
                {
                    float a=j*2*Mathf.PI/sides;
                    points.Add(.001f*new Vector3(rx*Mathf.Cos(a),y+ry*Mathf.Sin(a),z));
                    uv.Add(new Vector2(.5f+.47f*Mathf.Cos(a),z/310));
                    if(start) continue;
                    int p=first+j,q=first+(j+1)%sides;
                    var surface=metal ? trim : hide;
                    surface.Add(p-sides);surface.Add(q-sides);surface.Add(p);
                    surface.Add(p);surface.Add(q-sides);surface.Add(q);
                }
            }
            if(fit==Fit.Scabbard)
            {
                Ring(80,0,9,30,true);
                Ring(80,0,16,37,metal:true);
                Ring(95,0,16,37,metal:true);
                Ring(98,0,13,34);
                Ring(132,0,13,34);
                Ring(137,0,16,37);
                Ring(160,0,16,37);
                Ring(165,0,13,34);
                Ring(275,1,12,33);
                Ring(432,6,12,32);
                Ring(533,12,11,32);
                Ring(631,24,10,30);
                Ring(671,32,10,27);
                Ring(674,33,12,29,metal:true);
                Ring(706,42,10,23,metal:true);
                Ring(730,51,5,12,metal:true);
                Ring(735,53,0,0,metal:true);
            }
            else if(fit==Fit.Holster)
            {
                Ring(141,66,31,36,true);
                Ring(141,66,39,46);
                Ring(153,66,39,46);
                Ring(159,66,35,42);
                Ring(193,66,34,41);
                Ring(196,66,37,44,metal:true);
                Ring(206,66,37,44,metal:true);
                Ring(210,66,33,40);
                Ring(294,66,28,34);
                Ring(298,66,31,37,metal:true);
                Ring(306,66,31,37,metal:true);
                Ring(306,66,27,33,metal:true);
            }
            else if(fit==Fit.Keeper)
            {
                // Shoulder tab, +Z between the two swivels. A shallow
                // belly leaves the leather supple as it takes the weight.
                Ring(0,0,12,3,true);
                Ring(67,-3,15,4);
                Ring(104,-5,15,4,metal:true);
                Ring(171,-8,13,3);
                Ring(503,-12,13,3);
                Ring(814,-6,13,3);
                Ring(976,-1,15,4);
                Ring(1000,0,14,3);
            }
            else
            {
                // Swivels wrap the wood and run inward to the shoulder belt.
                foreach(int z in new[]{-86,498})
                {
                    float centre=z<0 ? 10 : 34;
                    float depth=z<0 ? 81 : 57;
                    Ring(z-24,centre,25,depth-5,true);
                    Ring(z-21,centre,31,depth);
                    Ring(z-15,centre,31,depth,metal:true);
                    Ring(z+16,centre,31,depth);
                    Ring(z+21,centre,31,depth,metal:true);
                    Ring(z+23,centre,25,depth-5);
                }
                Ring(-68,-68,14,4,true);
                Ring(130,-61,15,4);
                Ring(368,-40,15,4);
                Ring(481,-22,14,4);
            }
            var mesh=new Mesh {name=fit.ToString(),subMeshCount=2};
            mesh.SetVertices(points);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(hide,0);
            mesh.SetTriangles(trim,1);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
