using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        bool exhibitBow;

        internal Mesh EndMesh(string key,bool inspection=false)
        {
            var mesh=new Mesh { name=key+" carved ends", indexFormat=IndexFormat.UInt32 };
            if(inspection)
            {
                // JackalInspection uses ordinary normals and the saddlery
                // vertex colours instead of the dock's packed rig channel.
                bool linear=QualitySettings.activeColorSpace==ColorSpace.Linear;
                var p=new Vector3[vertices.Count];
                var c=new Color32[p.Length];
                for(int i=0;i<p.Length;i++)
                {
                    p[i]=vertices[i].p;
                    c[i]=vertices[i].colour;
                    if(linear) c[i]=((Color)c[i]).linear;
                    if(vertices[i].uv==0x4500) c[i].a=255;
                }
                mesh.vertices=p;
                mesh.colors32=c;
            }
            else
            {
                mesh.SetVertexBufferParams(vertices.Count,
                    new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
                    new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float16,2),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord1,VertexAttributeFormat.UNorm8,4,1));
                mesh.SetVertexBufferData(vertices,0,0,vertices.Count);
                mesh.SetVertexBufferData(normals,0,0,normals.Count,1);
            }
            mesh.SetTriangles(indices,0);
            if(inspection) mesh.RecalculateNormals();
            return mesh;
        }

        // The individual Figurehead objects in Freebooters/Devices.py.
        // Leave their welded vertices in place so every rig, sail and damage
        // binding keeps its index. Only omit faces in the near draw. The two
        // serpents in Warpaint.py still use their original central jewel.
        internal void OriginalHead(int near,out int first,out int remove)
        {
            first=remove=0;
            if(fleet!='P' || tier is 1 or 8) return;
            (int start,int faces,int total)=tier switch {
                2=>(167346,8460,176350),
                3=>(205358,1340,207642),
                4=>(220350,3284,229210),
                5=>(293442,8460,311294),
                6=>(305778,2096,328102),
                7=>(329150,1340,359330),
                9=>(546284,12346,627196),
                _=>throw new System.IO.InvalidDataException("Unknown pirate bow")
            };
            if(near!=3*total) throw new System.IO.InvalidDataException("Recheck Figurehead span in BakeDock for P"+tier);
            first=start*3;
            remove=faces*3;
        }

        // PG-Test checks continuous triangle faces, including between the
        // vertex samples. A plane normal to the gap from the rope to the
        // centre of a face gives a conservative separation for that face.
        // Check all seven runs, both hands and both stays where fitted.
        internal float FigureAir()
        {
            var gear=BowLeads(fleet,tier,exhibitBow || rise!=0);
            float gap=float.PositiveInfinity;
            if(fleet=='P' && tier==1)
            {
                Check(new(1.48443f,1.073f,6.197f),new(.079f,2.958f,12.998f),.028f,.04f);
                Check(new(.133f,-.702f,8.385f),new(.054f,2.826f,12.842f),.034f,.04f);
            }
            else if(gear.plate!=default)
            {
                bool brig=fleet=='B' && tier<=3 && !exhibitBow;
                Check(gear.plate,gear.collar,.056f,brig ? .033f : .035f);
                if(gear.eye!=default) Check(gear.eye,gear.band,.043f,brig ? .083f : .035f);
            }
            return gap;

            void Check(Vector3 a,Vector3 b,float radius,float sag)
            {
                for(int k=-1;k<=1;k+=2)
                {
                    var last=a;
                    last.x*=k;
                    for(int j=1;j<=7;j++)
                    {
                        float u=j/7f;
                        var end=Vector3.Lerp(a,b,u)-Y*(sag*Mathf.Sin(Mathf.PI*u));
                        end.x*=k;
                        var d=end-last;
                        float scale=1/d.sqrMagnitude;
                        for(int i=headStart;i<headStart+3*headTriangles;i+=3)
                        {
                            var x=vertices[indices[i]].p-last;
                            var y=vertices[indices[i+1]].p-last;
                            var z=vertices[indices[i+2]].p-last;
                            var centre=(x+y+z)/3;
                            var n=(centre-d*Mathf.Clamp01(Vector3.Dot(centre,d)*scale)).normalized;
                            float low=Mathf.Min(Vector3.Dot(x,n),Mathf.Min(Vector3.Dot(y,n),Vector3.Dot(z,n)));
                            gap=Mathf.Min(gap,low-Mathf.Max(0,Vector3.Dot(d,n))-radius);
                        }
                        last=end;
                    }
                }
            }
        }

        void Figurehead()
        {
            var tool=new Figure(this);
            if(fleet=='P') tool.Privateer();
            else tool.Naval();
        }

        // Points on the sculptor's bench are (across, forward, up). The
        // socket is in metres above the waist, as on the original stem.
        sealed partial class Figure
        {
            readonly DeckCarving mesh;
            readonly int t;
            readonly Color32 field;
            static readonly Color32 Ebony=new(30,21,23,0), Gilt=new(255,210,113,0),
                Cream=new(255,235,184,0), Russet=new(155,64,29,0), Ruby=new(190,28,45,0),
                Jade=new(10,100,91,0), Ink=new(29,50,73,0), Azure=new(56,126,136,0);
            Vector3 seat;
            float size=1;
            internal Figure(DeckCarving mesh)
            {
                this.mesh=mesh;
                t=mesh.tier;
                field=mesh.paint;
            }

            static Vector3 F(float across,float forward,float up)=>new(across,up,forward);
            Vector3 World(Vector3 p)=>seat+p*size;
            uint Finish(Color32 c)=>c.Equals(Gilt) ? 0x4500u : c.Equals(Ruby) || c.Equals(Jade) ||
                c.Equals(Azure) ? 0x4400u : c.Equals(Cream) || c.Equals(Ink) || c.Equals(Ebony) ?
                0x4600u : mesh.Surface(c,Z);

            // Elliptical lobes. Single vertices at the poles avoid collapsed
            // faces. Inverse radii give the normal of the scaled surface.
            void Oval(Vector3 p,float w,float d,float h,Color32 c,int n=18,float tilt=0)
            {
                var q=Quaternion.AngleAxis(tilt,X);
                uint uv=Finish(c);
                int a=mesh.vertices.Count, levels=n/2;
                mesh.Point(World(p-q*Y*h),c,uv,q*-Y);
                for(int i=1;i<levels;i++)
                {
                    float v=PI*(i/(float)levels-.5f);
                    for(int j=0;j<n;j++)
                    {
                        float r=2*PI*j/n;
                        float x=Cos(v)*Cos(r),y=Sin(v),z=Cos(v)*Sin(r);
                        mesh.Point(World(p+q*F(x*w,z*d,y*h)),c,uv,q*F(x/w,z/d,y/h).normalized);
                    }
                    if(i>1) mesh.Strip(a+1+(i-2)*n,n);
                }
                int end=mesh.vertices.Count;
                mesh.Point(World(p+q*Y*h),c,uv,q*Y);
                for(int j=0;j<n;j++)
                {
                    int k=(j+1)%n;
                    mesh.Tri(a,a+1+k,a+1+j);
                    mesh.Tri(end,end-n+j,end-n+k);
                }
            }

            static Vector3 Cubic(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float u)
            {
                float v=1-u;
                return a*(v*v*v)+b*(3*v*v*u)+c*(3*v*u*u)+d*(u*u*u);
            }

            // A curved gouge cut with a full elliptical section. Transport
            // the section along the spine to avoid twists near a vertical tip.
            void Carve(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outwards,
                float width,float depth,Color32 tint,float root=1,float end=.045f,int steps=12,int sides=10)
            {
                uint uv=Finish(tint);
                int first=mesh.vertices.Count;
                Vector3 across=default;
                for(int i=0;i<=steps;i++)
                {
                    float u=i/(float)steps,v=1-u;
                    var p=Cubic(a,b,c,d,u);
                    var dir=((b-a)*(v*v)+(c-b)*(2*v*u)+(d-c)*(u*u)).normalized;
                    if(i==0) across=Vector3.Cross(outwards,dir);
                    across=Vector3.ProjectOnPlane(across,dir).normalized;
                    if(across.sqrMagnitude<.5f) across=Vector3.Cross(Abs(dir.y)<.95f ? Y : X,dir).normalized;
                    var normal=Vector3.Cross(dir,across);
                    float r=Lerp(root,end,u)+(1-(root+end)*.5f)*Sin(PI*u);
                    for(int j=0;j<sides;j++)
                    {
                        float angle=2*PI*j/sides;
                        var x=across*Cos(angle);
                        var y=normal*Sin(angle);
                        mesh.Point(World(p+(x*width+y*depth)*r),tint,uv,(x*depth+y*width).normalized);
                    }
                    if(i>0) mesh.Strip(first+(i-1)*sides,sides);
                }
                mesh.Cap(first,sides);
                mesh.Cap(first+steps*sides,sides);
            }

            void Stroke(Vector3 a,Vector3 b,Vector3 c,float r,Color32 colour,float end=.14f)=>
                Carve(a,LerpPoint(a,b),LerpPoint(c,b),c,X,r,r,colour,1,end,9,8);

            static Vector3 LerpPoint(Vector3 a,Vector3 b)=>(a+2*b)/3;

            void Plume(Vector3 p,Vector3 v,Vector3 face,float w,Color32 c,Color32 spine,float bend=.13f)
            {
                var n=Vector3.ProjectOnPlane(face,v).normalized;
                var a=p+v*.29f+n*bend;
                var b=p+v*.74f+n*bend;
                Carve(p,a,b,p+v,n,w,w*.44f,c,.37f,.035f);
                var lift=n*(w*.405f);
                Carve(p+lift*.31f,a+lift*1.22f,b+lift*.88f,p+v+lift*.025f,n,
                    w*.125f,w*.115f,spine,.51f,.06f,10,7);
            }

            void Eye(Vector3 p,Vector3 face,float r,Color32 rim,Color32 iris)
            {
                var n=face.normalized;
                Oval(p,r,r,r,rim,16);
                Oval(p+n*(r*.425f),r*.758f,r*.758f,r*.758f,iris,16);
                Oval(p+n*(r*.92f),r*.386f,r*.386f,r*.427f,Ebony,12);
                Oval(p+(n*1.23f+Y*.205f-Z*.09f)*r,r*.134f,r*.134f,r*.134f,Cream,10);
            }
        }
    }
}
