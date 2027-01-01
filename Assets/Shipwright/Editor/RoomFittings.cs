using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.AssetImporters;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    // Everything in a bay, including the hardware and fabric, shares one
    // atlas and one mesh. Work in socket-local metres facing the aisle (+X).
    sealed partial class RoomFittings
    {
        const int Oak=0, Honey=1, Walnut=2, Pine=3, Red=4, Green=5, Teal=6, Indigo=7,
            Ash=8, Black=9, Mahogany=10, White=11,
            Iron=12, Steel=13, Copper=14, Brass=15, Gold=16, Pewter=17,
            Jade=18, Ruby=19, Blue=20, China=21, Ivory=22, Pitch=23,
            Canvas=24, Linen=25, Sail=26, Hemp=27, Leather=28, Bread=29, Ember=30, Ocher=31;
        static readonly string[] Pigments={
            "A75B30","D9944F","623324","D9AA77","A5342B","256358","208586","223C55",
            "B88755","39252A","7C3525","E6D6AA",
            "393A42","94A2A0","BD6038","D99642","F2C169","B4BAB4",
            "128473","942C34","276889","D7E5D0","F7E1B4","231B20",
            "C3A478","F1DEB9","268282","D3A265","8B432B","DA8737","FF9635","D4A052"
        };
        static readonly Vector3 X=Vector3.right,Y=Vector3.up,Z=Vector3.forward;
        static readonly Vector3 Socket=new(-1.216f,-2.32f,-2.965f);
        const float Tau=PI*2;
        const int Width=2048, Height=2048;
        readonly List<Vector3> vertices=new(),normals=new();
        readonly List<Vector2> uv=new();
        readonly List<int> indices=new();

        internal static void Bake(AssetImportContext ctx,Material source)
        {
            Atlas(ctx,source);
            var kit=new RoomFittings();
            kit.Workshop(); kit.Save(ctx,"Workshop");
            kit.Pumps(); kit.Save(ctx,"Pumps");
            kit.Infirmary(); kit.Save(ctx,"Infirmary");
            kit.Galley(); kit.Save(ctx,"Galley");
            kit.Magazine(); kit.Save(ctx,"Magazine");
            kit.Hold(); kit.Save(ctx,"Hold");
        }

        void Save(AssetImportContext ctx,string name)
        {
            var mesh=new Mesh { name=name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateTangents();
            var min=mesh.bounds.min-Socket;
            var max=mesh.bounds.max-Socket;
            if(min.x<-.48f || max.x>.445f || min.y<-.003f || max.y>2.011f ||
                min.z< -1.186f || max.z>1.186f)
                throw new System.IO.InvalidDataException($"{name} fitting out of socket {min:F3} to {max:F3}");
            ctx.AddObjectToAsset(name,mesh);
            vertices.Clear(); normals.Clear(); uv.Clear(); indices.Clear();
        }

        // Leave sixteen texels around each swatch and stop before the mip
        // chain can mix the colours of neighbouring materials.
        static void Atlas(AssetImportContext ctx,Material source)
        {
            var colours=new Color32[Width*Height];
            var bump=new Color32[Width*Height];
            var noise=new System.Random(5367);
            for(int m=0;m<Pigments.Length;m++)
            {
                ColorUtility.TryParseHtmlString("#"+Pigments[m],out var paint);
                bool wood=m<Iron, metal=m>=Iron && m<=Pewter, cloth=m>=Canvas && m<=Hemp;
                float sheen=metal ? .85f : m>=Jade && m<=China ? .95f : wood ? .39f : .24f;
                for(int y=0;y<256;y++)
                for(int x=0;x<512;x++)
                {
                    int j=(m/4*256+y)*Width+(m%4)*512+x;
                    float a=(float)noise.NextDouble()-.5f;
                    float field=PerlinNoise(x*.022f+m*8,y*.035f)-.5f;
                    float fibre=y+field*5+2*Sin(x*.019f+y*.052f);
                    float vein=PerlinNoise(x*.011f,fibre*.29f)-.5f;
                    float thread=Sin(x*1.61f)*Cos(y*1.59f);
                    float fleck=wood ? vein*.42f+a*.092f+.031f*Sin(fibre*2.71f) :
                        cloth ? thread*.106f+a*.095f : a*(metal ? .135f : .053f);
                    float worn=1+field*(metal ? .32f : .20f)+fleck;
                    var c=paint*worn;
                    c.a=Clamp01(sheen+fleck);
                    colours[j]=c;
                    float relief=cloth ? .14f : wood ? .095f : .028f;
                    bump[j]=new Color(.5f+relief*(cloth ? Sin(x*1.61f) : a*.48f),
                        .5f+relief*(cloth ? Cos(y*1.59f) : vein+Sin(fibre*2.71f)*.54f),1,1);
                }
            }
            Texture2D Map(Color32[] bytes,bool normal)
            {
                var texture=new Texture2D(Width,Height,TextureFormat.RGBA32,5,normal)
                    { name=normal ? "Bay relief" : "Bay stains",filterMode=FilterMode.Trilinear,anisoLevel=4 };
                texture.SetPixels32(bytes);
                texture.Apply();
                EditorUtility.CompressTexture(texture,normal ? TextureFormat.BC5 : TextureFormat.DXT5,85);
                texture.Apply(false,true);
                ctx.AddObjectToAsset(texture.name,texture);
                return texture;
            }
            var material=new Material(source) {name="Fittings",mainTexture=Map(colours,false)};
            material.EnableKeyword("_NORMALMAP");
            material.SetTexture("_BumpMap",Map(bump,true));
            material.SetFloat("_SmoothnessTextureChannel",1);
            material.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            material.SetFloat("_Smoothness",.84f);
            ctx.AddObjectToAsset(material.name,material);
        }

        static Vector3 P(float x,float y,float z)=>new(x,y,z);
        void Point(Vector3 p,Vector3 normal,int colour,float u,float v)
        {
            vertices.Add(p+Socket);
            normals.Add(normal);
            uv.Add(new Vector2((colour%4*512+16+480*u)/Width,(colour/4*256+16+224*v)/Height));
        }
        void Tri(int a,int b,int c) { indices.Add(a);indices.Add(b);indices.Add(c); }
        void Strip(int index,int sides)
        {
            for(int i=0;i<sides;i++)
            {
                int a=index+i,b=a+1,c=a+sides+1;
                Tri(a,b,c); Tri(c,b,c+1);
            }
        }

        // Chamfer all twelve arrises and return the stained end grain around
        // each corner. The long UV axis follows each individual piece of stock.
        void Box(Vector3 p,float w,float h,float l,int c,float r=.008f)
        {
            if(l>=h && l>=w) Beam(p-Z*(l*.5f),p+Z*(l*.5f),w,h,c,r);
            else if(h>=w) Beam(p-Y*(h*.5f),p+Y*(h*.5f),w,l,c,r);
            else Beam(p-X*(w*.5f),p+X*(w*.5f),l,h,c,r);
        }

        void Beam(Vector3 start,Vector3 end,float width,float depth,int c,float bevel=.007f)
        {
            var axis=(end-start).normalized;
            var u=Vector3.ProjectOnPlane(Abs(axis.x)>.95f ? Z : X,axis).normalized;
            var v=Vector3.Cross(axis,u);
            float length=(end-start).magnitude;
            float r=Min(bevel,Min(length,Min(width,depth))*.27f);
            float w=width*.5f,h=depth*.5f;
            float phase=Repeat(start.x*7+start.z*3+start.y*6,1);
            float gap=Min(length*.43f+.19f,.98f);
            int first=vertices.Count;
            for(int ring=0;ring<4;ring++)
            {
                bool cap=ring==0 || ring==3;
                float inset=cap ? r*.85f : 0;
                float a=w-inset,b=h-inset,corner=r-inset;
                float d=ring==0 ? 0 : ring==1 ? r : ring==2 ? length-r : length;
                var p=start+axis*d;
                for(int j=0;j<=8;j++)
                {
                    int k=j%8;
                    float x=k is 1 or 2 or 5 or 6 ? a-corner : a;
                    float y=k is 1 or 2 or 5 or 6 ? b : b-corner;
                    int sx=k is >=2 and <=5 ? -1 : 1,sy=k is >=4 and <=7 ? -1 : 1;
                    var normal=k is 1 or 2 or 5 or 6 ? sy*v : sx*u;
                    if(cap) normal=(normal+axis*(ring==0 ? -2.4f : 2.4f)).normalized;
                    Point(p+u*(x*sx)+v*(y*sy),normal,c,(1-gap)*phase+d/length*gap,
                        .5f+(sx*x+sy*y)*.36f/(a+b));
                }
                if(ring>0) Strip(first+9*(ring-1),8);
            }
            // The end faces need their own flat normals and UVs for the
            // normal map, separate from the sloping return of the bevel.
            for(int e=0;e<2;e++)
            {
                int f=vertices.Count;
                var centre=e==0 ? start : end;
                for(int j=0;j<8;j++)
                {
                    var point=vertices[first+27*e+j]-Socket;
                    Point(point,e==0 ? -axis : axis,c,.5f+.46f*Vector3.Dot(point-centre,u)/w,
                        .5f+.46f*Vector3.Dot(point-centre,v)/h);
                }
                for(int j=1;j<7;j++)
                    if(e==0) Tri(f,f+j+1,f+j);
                    else Tri(f,f+j,f+j+1);
            }
        }

        // A turner's profile measured from the foot along any axis.
        void Turn(Vector3 foot,Vector3 axis,int c,int n,params (float h,float r)[] profile)
        {
            var u=Vector3.Cross(axis,Abs(axis.y)>.94f ? X : Y).normalized;
            var v=Vector3.Cross(axis,u);
            for(int i=0;i<profile.Length-1;i++)
            {
                var (a,r)=profile[i];
                var (b,s)=profile[i+1];
                int first=vertices.Count;
                for(int j=0;j<2;j++)
                for(int k=0;k<=n;k++)
                {
                    float t=(float)k/n;
                    var d=u*Cos(t*Tau)+v*Sin(t*Tau);
                    var normal=(d*(b-a)+axis*(r-s)).normalized;
                    Point(foot+axis*(j==0 ? a : b)+d*(j==0 ? r : s),normal,c,
                        (i+j)/(float)(profile.Length-1),t);
                }
                Strip(first,n);
            }
            for(int e=0;e<2;e++)
            {
                var (h,r)=profile[e==0 ? 0 : profile.Length-1];
                int f=vertices.Count;
                for(int j=0;j<n;j++)
                {
                    float a=Tau*j/n;
                    Point(foot+h*axis+r*(u*Cos(a)+v*Sin(a)),axis*(e==0 ? -1 : 1),c,
                        .5f+.48f*Cos(a),.5f+.48f*Sin(a));
                }
                for(int j=1;j<n-1;j++)
                    if(e==0) Tri(f,f+j+1,f+j); else Tri(f,f+j,f+j+1);
            }
        }
        void Rod(Vector3 a,Vector3 b,float r,int c,int sides=12)
        {
            var d=b-a;
            Turn(a,d.normalized,c,sides,(0,r),(d.magnitude,r));
        }
        void Stud(Vector3 p,float r=.018f,int c=Brass)
        {
            Turn(p,X,c,10,(0,r),(.31f*r,r),(.62f*r,.78f*r),(.79f*r,.42f*r));
        }

        void Loop(Vector3 p,Vector3 axis,float radius,float r,int c,int n=20,int sides=7)
        {
            var u=Vector3.Cross(axis,Abs(axis.y)>.94f ? X : Y).normalized;
            var v=Vector3.Cross(axis,u);
            for(int i=0;i<=n;i++)
            {
                float t=(float)i/n;
                var d=u*Cos(t*Tau)+v*Sin(t*Tau);
                int start=vertices.Count;
                for(int j=0;j<=sides;j++)
                {
                    float a=Tau*j/sides;
                    var normal=d*Cos(a)-axis*Sin(a);
                    Point(p+d*radius+normal*r,normal,c,t,(float)j/sides);
                }
                if(i>0) Strip(start-sides-1,sides);
            }
        }
    }
}
