using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // One reusable mesh per active breach, textured with the bilge water. Start
    // between the two faces of the plank and follow gravity to the live surface.
    internal sealed class LeakJet
    {
        const int Sides = 16, Rings = 19;
        readonly List<Vector3> vertices = new(600);
        readonly List<Vector2> uv = new(600);
        readonly List<int> body = new(1800), foam = new(900);
        readonly Mesh mesh = new() { name="Water through broken planks" };
        readonly Transform origin;

        internal LeakJet(Transform source, Material water, Material froth)
        {
            origin = source;
            mesh.MarkDynamic();
            source.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = source.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[]{water,froth};
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void Tri(List<int> faces,int a,int b,int c)
        {
            faces.Add(a); faces.Add(b); faces.Add(c);
        }

        void Drop(Vector3 p,Vector3 along,float width)
        {
            int i=vertices.Count;
            var cross=Vector3.Cross(along,Vector3.forward).normalized*width;
            vertices.Add(p-along);
            vertices.Add(p+cross);
            vertices.Add(p+Vector3.forward*width);
            vertices.Add(p-cross);
            vertices.Add(p+along);
            for(int j=0;j<5;j++) uv.Add(Vector2.zero);
            for(int j=0;j<3;j++)
            {
                int a=i+j+1,b=i+(j+1)%3+1;
                Tri(foam,i,a,b); Tri(foam,i+4,b,a);
            }
        }

        internal void Draw(float time,float severity,float level,float fill,float opening)
        {
            vertices.Clear(); uv.Clear(); body.Clear(); foam.Clear();
            // The mouth spans the wet portion only. Its centre rises from the bottom lip.
            var start=origin.position-origin.up*(opening*(1-fill));
            float lift=.32f*Mathf.Min(1,severity);
            float drop=Mathf.Max(0,start.y-level);
            float duration=drop>0 ? (lift+Mathf.Sqrt(lift*lift+19.62f*drop))/9.81f : 0;
            var velocity=Vector3.ProjectOnPlane(origin.forward,Vector3.up).normalized*(2.32f*severity)+Vector3.up*lift;
            Vector3 Path(float t) => start+velocity*t-Vector3.up*(4.905f*t*t);
            var toLocal=origin.worldToLocalMatrix;
            for (int j=0;j<Rings;j++)
            {
                float f=Mathf.Max(0,(j-2f)/(Rings-3));
                float t=f*duration;
                var centre=toLocal.MultiplyPoint3x4(Path(t));
                var axis=toLocal.MultiplyVector(velocity-Vector3.up*(9.81f*t)).normalized;
                var up=Vector3.Cross(axis,Vector3.right).normalized;
                if (j<2) { centre.z=j==0 ? -.098f : -.071f; up=Vector3.up; }
                for (int i=0;i<Sides;i++)
                {
                    float a=2*Mathf.PI*i/Sides+.54f*f;
                    float wave=1+.12f*Mathf.Sin(3*a+21*t-time*9)+.075f*Mathf.Sin(5*a+46*t-time*16);
                    float radius=(.067f-.026f*f)*severity*wave;
                    float x=j==0 ? opening*1.45f*Mathf.Sqrt(fill) : j==1 ? .108f*severity*wave : radius*1.35f;
                    float y=j==0 ? opening*fill : Mathf.Min(opening*fill, j==1 ? .089f*severity*wave : radius);
                    vertices.Add(centre+up*(y*Mathf.Sin(a))+Vector3.right*(x*Mathf.Cos(a)));
                    uv.Add(new Vector2(i*2f/Sides,t*1.34f-time*.86f));
                    if (j==0) continue;
                    int k=(j-1)*Sides+i,l=(j-1)*Sides+(i+1)%Sides;
                    var faces=i%5==2 && j>1 && Mathf.Sin(a+27*t-time*11)>.42f ? foam : body;
                    Tri(faces,k,l,l+Sides); Tri(faces,k,l+Sides,k+Sides);
                }
            }
            var splash=Path(duration);
            splash.y=level+.012f;
            for(int i=0;i<42;i++)
            {
                float f=Mathf.Repeat(time*(3.35f+i%4*.4f)+.381f*i,1);
                var outwards=new Vector3(Mathf.Cos(i*2.4f),0,Mathf.Sin(i*2.4f));
                bool falling=i%3==0 && duration>0;
                var p=falling ? Path(f*duration)+outwards*(.056f+.085f*f)+Vector3.down*(f*f*.08f)
                    : splash+outwards*(f*.215f*severity)+Vector3.up*(i%2==0 ? .28f*f*(1-f) : 0);
                if (p.y<level) continue;
                var v=falling ? velocity-Vector3.up*(9.81f*duration*f) : outwards+Vector3.up*(1-2*f);
                float r=(falling ? .009f : .021f)*(1-.75f*f)*Mathf.Min(1,severity);
                Drop(toLocal.MultiplyPoint3x4(p),toLocal.MultiplyVector(v).normalized*r*1.22f,r);
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.subMeshCount=2;
            mesh.SetTriangles(body,0,false);
            mesh.SetTriangles(foam,1,false);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        internal void Close() => Object.Destroy(mesh);
    }
}
