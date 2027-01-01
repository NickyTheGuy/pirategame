using System.Collections.Generic;
using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    // Thin, decorative surfaces only. Coordinates are in the ship's metre frame.
    // RoomFittings supplies the finished room meshes in the same import.
    sealed class ShipInlays
    {
        enum Ink { Pitch, Walnut, Copper, Brass, Gold, Bone, Red, Blue }
        static readonly string[] Palette = {
            "231925","553026","99502B","D48734","FFCE73","FFE9B0","AC231D","123450"
        };
        static readonly Vector3 X=Vector3.right, Y=Vector3.up, Z=Vector3.forward;
        const float Turn=2*PI;
        readonly List<Vector3> points=new();
        readonly List<Vector2> uv=new();
        readonly List<int> faces=new();
        Vector3 right=X, top=Z, normal=Y;

        internal static Material Bake(AssetImportContext ctx,Material source)
        {
            var swatches=new Texture2D(Palette.Length,1,TextureFormat.RGBA32,false)
                {name="Inlay palette",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            for(int i=0;i<Palette.Length;i++)
            {
                ColorUtility.TryParseHtmlString("#"+Palette[i],out var color);
                swatches.SetPixel(i,0,color);
            }
            swatches.Apply(false,true);
            ctx.AddObjectToAsset(swatches.name,swatches);
            var material=new Material(source) { name="Inlay", mainTexture=swatches };
            material.SetFloat("_Smoothness",.32f);
            material.SetFloat("_Metallic",.18f);
            ctx.AddObjectToAsset(material.name,material);

            var art=new ShipInlays();
            art.Deck(false);
            art.Save(ctx,"Jackal");
            art.Deck(true);
            art.Save(ctx,"Patrol");
            RoomFittings.Bake(ctx,source);
            return material;
        }

        void Save(AssetImportContext ctx,string name)
        {
            var mesh=new Mesh {name=name};
            mesh.SetVertices(points);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            ctx.AddObjectToAsset(name,mesh);
            points.Clear(); uv.Clear(); faces.Clear();
        }

        void Tri(Vector3 a,Vector3 b,Vector3 c,Ink ink)
        {
            int first=points.Count;
            points.Add(a); points.Add(b); points.Add(c);
            var swatch=new Vector2(((int)ink+.5f)/Palette.Length,.5f);
            uv.Add(swatch); uv.Add(swatch); uv.Add(swatch);
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)<0)
            { faces.Add(first); faces.Add(first+2); faces.Add(first+1); }
            else { faces.Add(first); faces.Add(first+1); faces.Add(first+2); }
        }

        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Ink ink)
        {
            Tri(a,b,c,ink); Tri(a,c,d,ink);
        }

        void Strip(Vector3 a,Vector3 b,float width,Ink ink)
        {
            var w=Vector3.Cross(normal,b-a).normalized*(width*.5f);
            Quad(a-w,b-w,b+w,a+w,ink);
        }

        Vector3 Radial(float a) => right*Sin(a)+top*Cos(a);

        void Ring(Vector3 p,float radius,float inner,Ink ink,int n=24,float bevel=0)
        {
            Vector3 a=top;
            for(int i=1;i<=n;i++)
            {
                Vector3 b=Radial(Turn*i/n);
                var q=p+normal*bevel;
                if (inner<=0) Tri(p+a*radius,p+b*radius,q,ink);
                else Quad(p+a*radius,p+b*radius,q+b*inner,q+a*inner,ink);
                a=b;
            }
        }

        void Rose(Vector3 p,float scale,Ink dark)
        {
            Vector3 At(float depth) => p+normal*(depth*scale);
            Ring(p,scale,0,dark,64);
            Ring(At(.002f),scale*.985f,scale*.953f,Ink.Brass,64);
            Ring(At(.003f),scale*.832f,scale*.822f,Ink.Gold,64);
            Ring(At(.004f),scale*.456f,scale*.425f,Ink.Copper,48);
            int ticks=scale<.3f ? 32 : 64;
            for(int j=0;j<ticks;j++)
            {
                var d=Radial(Turn*j/ticks);
                Strip(At(.006f)+d*(j%4==0 ? .837f : .883f)*scale,
                    At(.006f)+d*.939f*scale,(ticks==32 ? .025f : .014f)*scale,Ink.Bone);
            }
            for(int j=0;j<8;j++)
            {
                float a=Turn*j/8;
                var d=Radial(a);
                var w=Radial(a+PI/2);
                var tip=At(.01f)+d*scale*(j%2==0 ? .81f : .55f);
                var root=At(.018f);
                var neck=At(.012f)+d*.24f*scale;
                Tri(root,neck-w*.098f*scale,tip,j==0 ? Ink.Red : Ink.Brass);
                Tri(root,tip,neck+w*.098f*scale,j%2==0 ? Ink.Bone : Ink.Gold);
            }
            Ring(At(.02f),.095f*scale,0,Ink.Gold,16,.022f*scale);
        }

        void Deck(bool patrol)
        {
            right=X; top=Z; normal=Y;
            float hatch=patrol ? .39f : 1.96f;
            var dark=patrol ? Ink.Blue : Ink.Walnut;
            // Brass compass card on the binnacle and flush marquetry underfoot.
            Rose(new(0,1.51f,-8.585f),.149f,Ink.Blue);
            float compass=patrol ? -2.18f : -3.19f;
            Rose(new(0,.004f,compass),.714f,dark);
            for(int side=-1;side<=1;side+=2)
            {
                // Corner straps and brass nails along the two raised hatch rails.
                for(int j=-1;j<=1;j+=2)
                {
                    float rail=patrol ? .884f : .884f-DeckLayout.HatchInset;
                    var a=new Vector3(rail*side,.171f,hatch+1.105f*j);
                    Strip(a,a-.32f*side*X,.104f,dark);
                    Strip(a,a-.32f*j*Z,.104f,dark);
                    foreach(var v in new[]{X*side,Z*j})
                    {
                        Strip(a+.002f*Y,a+.002f*Y-v*.315f,.061f,Ink.Brass);
                        Ring(a+.004f*Y-v*.264f,.019f,0,Ink.Gold,8,.009f);
                    }
                }
                // Paired trenails and narrow caulking at plank end joints.
                for (int lane=0;lane<7;lane++)
                for (int run=0;run<3;run++)
                {
                    float z=-6.64f+4.13f*run+((lane*7+run*3)%11)*.27f;
                    if (Abs(z-hatch)<1.26f && lane<5 || Abs(z)<.56f && lane<3) continue;
                    float x=side*(lane+.5f)*.205f;
                    if (Abs(x)<.8f && Abs(z-compass)<.8f) continue;
                    var p=new Vector3(x,.003f,z);
                    Strip(p-X*.095f,p+X*.095f,.009f,Ink.Walnut);
                    Ring(p+Z*.044f+X*.044f,.012f,0,Ink.Walnut,7);
                    Ring(p-Z*.044f-X*.044f,.012f,0,Ink.Walnut,7);
                }
                if (patrol)
                {
                    // Small brass-rimmed vents between the existing gilded stars.
                    normal=side*X; right=Z; top=Y;
                    foreach (float z in new[]{-4.42f,-3.55f,.75f,4.76f})
                    {
                        float Width(float t) => t<-.75f ? 3.08f-1.21f*Pow((-.75f-t)/9.75f,1.94f)
                            : 3.08f-2.95f*(.26f*Pow((t+.75f)/11.25f,2)+.74f*Pow((t+.75f)/11.25f,2.8f));
                        float slope=(Width(z+.05f)-Width(z-.05f))*10;
                        right=(Z+X*(side*slope)).normalized;
                        var p=new Vector3(side*(Width(z)+.009f),.36f,z);
                        Ring(p,.174f,.133f,Ink.Brass,20,.024f);
                        Ring(p+normal*.015f,.148f,0,Ink.Pitch,20);
                        Ring(p+normal*.025f,.134f,.113f,Ink.Gold,20);
                        for(int bar=-1;bar<=1;bar++)
                        {
                            var q=p+normal*.021f+Y*(bar*.053f);
                            Strip(q-right*.112f,q+right*.112f,.014f,Ink.Copper);
                        }
                    }
                    right=X; top=Z; normal=Y;
                }
            }
        }
    }
}
