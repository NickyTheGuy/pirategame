using System;
using System.IO;
using System.Threading.Tasks;
using UnityEditor.AssetImporters;
using UnityEngine;
using static System.MathF;

namespace PirateGame
{
    // Original, seeded sea grape, hardwood and coconut foliage. The chart
    // stores no images. Only the baked leaves are needed in a player.
    [ScriptedImporter(2,"thicket")]
    sealed class CanopyImporter : ScriptedImporter
    {
        const int Size=512,Count=6;
        public override void OnImportAsset(AssetImportContext ctx)
        {
            int seed=int.Parse(File.ReadAllText(ctx.assetPath));
            var atlas=new Texture2DArray(Size,Size,Count,TextureFormat.RGBA32,true,true)
                {name="Windward canopy",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=2};
            var layers=new byte[Count][];
            Parallel.For(0,Count,i=>layers[i]=Bake(i,seed+i*449));
            for(int i=0;i<Count;i++) atlas.SetPixelData(layers[i],0,i);
            atlas.Apply(true,true);
            ctx.AddObjectToAsset("Canopy",atlas);
            ctx.SetMainObject(atlas);
        }

        // Channels hold square roots of the leaf radiance, on transparent
        // black. Recover the colour after filtering to keep fine stems alive.
        internal static byte[] Bake(int layer,int seed)
        {
            var random=new System.Random(seed);
            var pixels=new byte[4*Size*Size];
            float Pick(float lo,float hi)=>lo+(hi-lo)*(float)random.NextDouble();
            static byte Encode(float x)=>(byte)Math.Clamp((int)(255*x),0,255);
            void Mark(int x,int y,float r,float g,float b)
            {
                if(x<0 || x>=Size || y<0 || y>=Size) return;
                int j=(x+y*Size)*4;
                pixels[j]=Encode(r);
                pixels[j+1]=Encode(g);
                pixels[j+2]=Encode(b);
                pixels[j+3]=255;
            }
            // Paint in order, with overlapping pointed strokes. The shadow
            // side of a blade stays darker than the side facing the sun.
            void Stroke(float x,float y,float dx,float dy,float w,float r,float g,float b,bool stem=false)
            {
                float radius=Sqrt(dx*dx+dy*dy);
                if(radius<.001f)return;
                float a=-dy/radius, c=dx/radius;
                int steps=(int)Ceiling(radius*1.4f);
                for(int k=0;k<=steps;k++)
                {
                    float t=k/(float)steps;
                    float size=w*(stem ? (1-.52f*t) : (.085f+4*t*(1-t)));
                    for(float u=-size;u<=size;u+=.84f)
                    {
                        float shade=stem ? .87f+.19f*u/size : (u>0 ? .91f : 1.08f)*(.84f+.23f*t);
                        Mark((int)(x+t*dx+a*u),(int)(y+t*dy+c*u),r*shade,g*shade,b*shade);
                    }
                }
            }
            if(layer<4)
            {
                float shrub=layer<2?0:1;
                float bend=Pick(-34,34);
                float baseY=155-102*shrub;
                Stroke(256,0,bend,301,7,.33f,.23f,.124f,true);
                for(int i=0;i<31;i++)
                {
                    float u=Pick(-1,1);
                    float x=256+bend*.55f+159*u;
                    float y=Pick(baseY+52,405-85*u*u);
                    float sy=Pick(55-40*shrub,baseY+23);
                    Stroke(256+bend*sy/301,sy,x-256-bend*sy/301,y-sy,Pick(2,5),.27f,.20f,.113f,true);
                }
                for(int i=0;i<159;i++)
                {
                    // Clustered, uneven crown, shaded from within. Each
                    // branch carries a few hundred independent leaf strokes.
                    float theta=i*2.4f;
                    float radius=Sqrt(Pick(0,1));
                    float u=radius*Cos(theta), v=radius*Sin(theta);
                    float centre=(baseY+421)*.5f;
                    float x=256+u*(layer==1?135:171)+Pick(-19,19);
                    float exposure=layer==0 ? -36*u : layer==1 ? 33*Cos(u*4.7f) : 22*Sin(u*8+layer);
                    float y=centre+v*(406-baseY)*.5f+Pick(-21,21)+exposure;
                    float size=Pick(23,59);
                    float tint=Pick(.58f,1.17f)*(.89f+.34f*v-.14f*u);
                    if(i<75)tint*=.54f;
                    float sun=Pick(.37f,.76f);
                    for(int j=0;j<435;j++)
                    {
                        float b=j*2.4f, h=Sqrt(Pick(0,1));
                        float m=h*Cos(b), n=h*Sin(b);
                        float px=x+size*m, py=y+size*(.88f+.16f*shrub)*n;
                        float a=Pick(-1.77f,1.77f)+m;
                        float l=Pick(3,11)+shrub*2.2f;
                        float light=Pick(.21f,.6f)*tint*(.93f+.58f*n-.24f*m)*(1-.34f*h);
                        Stroke(px,py,Sin(a)*l,Cos(a)*l,Pick(1.2f,3.41f),light*sun,light,light*.31f+.047f);
                    }
                }
            }
            else if(layer==4)
            {
                for(int sign=-1;sign<=1;sign+=2)
                for(int j=0;j<72;j++)
                {
                    float t=(j+1)/76f;
                    float x=256+7*Sin(t*3);
                    float span=sign*Pick(176,237)*Pow(Sin(t*PI),.68f);
                    float reach=Min(Pick(27,95),(1-t)*497);
                    if(Pick(0,1)<.093f)span*=Pick(.21f,.71f);
                    float light=Pick(.29f,.64f)*(.74f+.44f*t);
                    Stroke(x,t*505,span*.68f,reach*.36f,Pick(4,8),.58f*light,light,.184f*light);
                    Stroke(x+span*.59f,t*505+reach*.31f,span*.41f,reach*.69f,Pick(4,7),.63f*light,light,.19f*light);
                }
                Stroke(256,0,4,511,9,.56f,.62f,.17f,true);
            }
            else
            {
                for(int y=0;y<Size;y++)for(int x=0;x<Size;x++)
                {
                    float ring=y*.095f+.16f*Sin(x*.061f)+.15f*Cos(y*.17f+x*.053f);
                    float cut=ring-Floor(ring);
                    float q=(cut<.22f ? .33f : 1)*(.72f+.21f*Sin(cut*PI))*Pick(.68f,1.31f);
                    Mark(x,y,.47f*q,.346f*q,.226f*q);
                }
            }
            return pixels;
        }
    }
}
