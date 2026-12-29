using System;
using System.IO;
using System.Threading.Tasks;
using UnityEditor.AssetImporters;
using UnityEngine;
using static System.MathF;

namespace PirateGame
{
    // Integrate turbulent puffs once at import. Each card carries the light
    // reaching it from above and both sides, and the plume's optical depth.
    // The player shades it from the current sun with one filtered sample.
    [ScriptedImporter(1,"powder")]
    sealed class PowderImporter : ScriptedImporter
    {
        const int Size=256, Count=6, Depth=72, Area=Size*Size;

        public override void OnImportAsset(AssetImportContext ctx)
        {
            int seed=int.Parse(File.ReadAllText(ctx.assetPath));
            var array=new Texture2DArray(Size,Size,Count,TextureFormat.RGBA32,true,true)
                { name="Powder and brine", filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp };
            var result=new byte[Count][];
            Parallel.For(0,Count,i=>result[i]=Bake(seed+937*i));
            for(int i=0;i<Count;i++) array.SetPixelData(result[i],0,i);
            array.Apply(true,true);
            ctx.AddObjectToAsset("GunSmoke",array);
            ctx.SetMainObject(array);
        }

        internal static byte[] Bake(int seed)
        {
            var random=new System.Random(seed);
            float Next() => (float)random.NextDouble();
            var field=new float[Area*Depth];

            // Bubbles roll out of a common core. Fade every outer lobe to
            // zero before the square bounds, including after erosion.
            void Bubble(float x,float y,float z,float r)
            {
                int xmin=Math.Max(0,(int)((x-r+1)*Size*.5f));
                int xmax=Math.Min(Size-1,(int)((x+r+1)*Size*.5f));
                int ymin=Math.Max(0,(int)((y-r+1)*Size*.5f));
                int ymax=Math.Min(Size-1,(int)((y+r+1)*Size*.5f));
                for(int k=0;k<Depth;k++)
                {
                    float w=((k+.5f)*2/Depth-1-z)/r;
                    if(Abs(w)>=1)continue;
                    for(int j=ymin;j<=ymax;j++)
                    {
                        float v=((j+.5f)*2/Size-1-y)/r;
                        float h=1-v*v-w*w;
                        if(h<=0)continue;
                        int row=j*Size+k*Area;
                        for(int i=xmin;i<=xmax;i++)
                        {
                            float u=((i+.5f)*2/Size-1-x)/r;
                            field[row+i]=Max(field[row+i],h-u*u);
                        }
                    }
                }
            }
            Bubble(0,0,0,.68f);
            for(int k=0;k<17;k++)
            {
                float z=Next()*1.05f-.51f;
                float a=k*2.4f+.57f*Next();
                float r=.18f+.29f*Next(), d=(.88f-r)*(.81f+.24f*Next());
                float x=Cos(a)*d, y=Sin(a)*d;
                Bubble(x,y,z,r);
                for(int j=0;j<12;j++)
                {
                    float angle=2*PI*Next();
                    float t=r*(.54f+.47f*Next());
                    Bubble(x+t*Cos(angle),y+t*Sin(angle),z+.47f*r*(2*Next()-1),r*(.21f+.26f*Next()));
                }
            }

            var table=new byte[64*64*64];
            random.NextBytes(table);
            float N(float x,float y,float z)=>HorizonClouds.Noise(table,x,y,z);
            var opacity=new float[Area];
            var overhead=new float[Area];
            var left=new float[Area];
            var right=new float[Area];
            var sky=new float[Size];
            for(int k=0;k<Depth;k++)
            {
                int layer=k*Area;
                Array.Fill(sky,1f);
                for(int j=Size-1;j>=0;j--)
                {
                    float transmission=1;
                    for(int i=0,p=j*Size;i<Size;i++,p++)
                    {
                        float shell=field[layer+p];
                        if(shell<=0)continue;
                        float x=i*.037f, y=j*.037f, z=k*.107f;
                        float curl=N(x*.67f,y*.67f,z*.67f);
                        x+=1.48f*curl;
                        y-=.81f*curl;
                        float turbulence=.47f*curl+.46f*N(x+4,y+4,z)
                            +.35f*N(x*2.12f+8,y*2.12f+8,z*2)
                            +.21f*N(x*5.1f+10,y*5.1f+10,z*4.1f)
                            +.14f*N(x*11+16,y*11+16,z*9);
                        float dx=(i+.5f)/Size-.5f, dy=(j+.5f)/Size-.5f;
                        float border=Math.Clamp((.246f-dx*dx-dy*dy)*13,0,1);
                        float density=Math.Clamp(.94f*shell-.345f+turbulence,0,.63f)*border;
                        float lit=density*.071f;
                        float alpha=(1-opacity[p])*density*.208f;
                        overhead[p]+=sky[i]*alpha;
                        left[p]+=transmission*alpha;
                        opacity[p]+=alpha;
                        sky[i]*=1-lit;
                        transmission*=1-lit;
                        field[layer+p]=density;
                    }
                    transmission=1;
                    for(int i=Size-1,p=j*Size+i;i>=0;i--,p--)
                    {
                        float density=field[layer+p];
                        if(density<=0) continue;
                        float through=density*.208f;
                        right[p]+=transmission*(1-opacity[p])*through/(1-through);
                        transmission*=1-density*.071f;
                    }
                }
            }
            var result=new byte[Area*4];
            for(int i=0;i<Area;i++)
            {
                result[i*4]=(byte)(255*overhead[i]);
                result[i*4+1]=(byte)(255*left[i]);
                result[i*4+2]=(byte)(255*right[i]);
                result[i*4+3]=(byte)(255*opacity[i]);
            }
            return result;
        }
    }
}
