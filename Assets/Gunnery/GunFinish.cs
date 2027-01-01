using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Gunnery
{
    // Added metalwork in DeckCannon's unscaled stock coordinates. Use strips
    // of the original iron atlas, including the matching gloss and normal
    // data. The lathe never changes the bore, the mouth or a contact point.
    internal sealed class GunFinish
    {
        const float Black=.49f, Steel=.85f, Bright=.635f;
        readonly List<Vector3> p=new(), normals=new();
        readonly List<Vector4> tangents=new();
        readonly List<Vector2> uv=new();
        readonly List<int> faces=new();

        // Revolve a section from left to right, returning its edges into
        // the casting. Keep the circle smooth across the atlas seam.
        void Turn(Vector3 origin,Vector3 axis,int sides,float strip,params Vector2[] profile)
        {
            var u=Vector3.Cross(axis,Abs(axis.y)>.94f ? Vector3.forward : Vector3.up).normalized;
            var v=Vector3.Cross(axis,u);
            for(int j=0;j<profile.Length;j++)
            {
                var section=profile[j];
                var tangent=(profile[Min(j+1,profile.Length-1)]-profile[Max(j-1,0)]).normalized;
                for(int i=0;i<=sides;i++)
                {
                    float a=(2*PI/sides)*i;
                    var outwards=u*Cos(a)+v*Sin(a);
                    var normal=outwards*tangent.x-axis*tangent.y;
                    var across=outwards*tangent.y+axis*tangent.x;
                    p.Add(origin+axis*section.x+outwards*section.y);
                    normals.Add(normal);
                    tangents.Add(new Vector4(across.x,across.y,across.z,-1));
                    uv.Add(new Vector2(strip+.014f*((float)j/(profile.Length-1)-.5f),.805f+.112f*i/sides));
                    if(i==0 || j==0) continue;
                    int b=p.Count-1, a0=b-sides-2;
                    faces.Add(a0); faces.Add(a0+1); faces.Add(b);
                    faces.Add(a0); faces.Add(b); faces.Add(b-1);
                }
            }
        }

        void Stud(Vector3 p,Vector3 axis,float r)
        {
            Turn(p,axis,8,Bright,new(-.22f*r,r),new(.22f*r,r),new(.53f*r,.7f*r),new(.57f*r,0));
        }

        internal void Trucks()
        {
            // Thin shrunk tyres match the 28-sided wooden trucks. Peg heads
            // sit between the spokes of each cross, clear of the axle screws.
            for(int side=-1;side<=1;side+=2)
            {
                var axis=side*Vector3.right;
                var hub=axis*(side<0 ? 1.234f : 1.223f);
                Turn(hub,axis,28,Steel,new(-.114f,.652f),new(-.097f,.676f),
                    new(.097f,.676f),new(.114f,.652f));
                Turn(hub,axis,20,Bright,new(.334f,.277f),new(.342f,.296f),
                    new(.362f,.296f),new(.373f,.277f));
                for(int i=0;i<4;i++)
                {
                    float a=i*PI*.5f;
                    var pin=hub+axis*.146f+.493f*(Vector3.up*Cos(a)+Vector3.forward*Sin(a));
                    Stud(pin,axis,.036f);
                }
            }
        }

        internal void Cheeks()
        {
            // Washer and square-shouldered pin at the ends of the iron
            // trunnion. The two through-bolts sit on the solid oak cheeks.
            for(int side=-1;side<=1;side+=2)
            {
                var axis=Vector3.right*side;
                var cheek=axis*(side<0 ? 1.040f : 1.035f);
                var pin=cheek+new Vector3(0,2.158f,-2.67f);
                Turn(pin,axis,20,Steel,new(-.037f,.173f),new(.019f,.214f),
                    new(.052f,.209f),new(.058f,.162f));
                Stud(pin+.061f*axis,axis,.094f);
                for(int j=0;j<2;j++)
                {
                    var bolt=cheek+(j==0 ? new Vector3(0,1.566f,-1.332f) : new Vector3(0,1.45f,-2.661f));
                    Turn(bolt,axis,12,Black,new(-.021f,.107f),new(.014f,.10f),new(.023f,.042f));
                    Stud(bolt+.017f*axis,axis,.064f);
                }
            }
        }

        internal void Barrel(bool swivel,bool carronade)
        {
            // Measured along the casting, which rises slightly faster than
            // the nominal rest angle. The tapered chase runs to station 3.73.
            var origin=new Vector3(-.004f,2.174f,-2.667f);
            var axis=new Vector3(-.0026f,.212f,-.97727f).normalized;
            var up=Vector3.Cross(axis,Vector3.left).normalized;
            void Band(float station,float radius,float wide,float lift,float finish)
            {
                Turn(origin+axis*station,axis,32,finish,new(-wide,radius-.022f),
                    new(-wide*.83f,radius+.005f),new(-wide*.48f,radius+lift),
                    new(wide*.48f,radius+lift),new(wide*.83f,radius+.005f),new(wide,radius-.022f));
            }
            // Keep the vent on the top of the breech, ahead of the base ring.
            var vent=origin-1.724f*axis+.619f*up;
            Turn(vent,up,16,Steel,new(-.039f,.133f),new(.019f,.126f),new(.053f,.093f),
                new(.054f,.048f),new(.033f,.039f));
            Turn(vent,up,12,Black,new(.048f,.044f),new(.022f,.044f),new(.022f,0));
            Band(-2.228f,.669f,.045f,.022f,Bright);
            if(swivel)
            {
                // Light forging, narrow bright astragals and a plain chase.
                Band(-.92f,.59f,.044f,.026f,Steel);
                Band(2.439f,.469f,.038f,.026f,Bright);
                Band(3.217f,.506f,.062f,.019f,Bright);
            }
            else if(carronade)
            {
                // Broad reinforcing hoops and a row of chased bosses.
                Band(-.943f,.594f,.169f,.058f,Steel);
                Band(1.107f,.515f,.152f,.055f,Steel);
                Band(2.277f,.483f,.16f,.065f,Black);
                Band(3.047f,.481f,.135f,.064f,Bright);
                for(int j=-4;j<=4;j++)
                {
                    float a=j*.31f;
                    var radial=up*Cos(a)+Vector3.right*Sin(a);
                    Stud(origin-.943f*axis+.649f*radial,radial,.048f);
                }
            }
            else
            {
                // Paired fillets on the long gun, with a narrow moulded lip.
                for(int side=-1;side<=1;side+=2)
                {
                    Band(-.976f+side*.068f,.596f,.041f,.025f,Bright);
                    Band(2.317f+side*.072f,.476f,.045f,.027f,Bright);
                }
                Band(3.256f,.515f,.051f,.026f,Steel);
            }
        }

        internal Mesh Make()
        {
            var mesh=new Mesh { name="Foundry work" };
            mesh.SetVertices(p);
            mesh.SetNormals(normals);
            mesh.SetTangents(tangents);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(faces,0);
            return mesh;
        }
    }
}
