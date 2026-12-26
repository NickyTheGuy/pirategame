using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    // Bake once in the editor. The Windows player only samples two shared
    // tileable surface pairs, independent of how many stains are in use.
    [ScriptedImporter(4,"rigfinish")]
    sealed class ShipFinishImporter : ScriptedImporter
    {
        [System.Serializable]
        sealed class Recipe
        {
            public int woodSeed=0, metalSeed=0;
            public string[] woods=null, metals=null;
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            const string source="Assets/Resources/DeckPaint.mat";
            ctx.DependsOnArtifact(source);
            var paint=AssetDatabase.LoadAssetAtPath<Material>(source);
            var recipe=JsonUtility.FromJson<Recipe>(File.ReadAllText(ctx.assetPath));
            var trim=ShipInlays.Bake(ctx,paint);
            ctx.SetMainObject(trim);
            Bake(ctx,paint,recipe.woods,recipe.woodSeed,false);
            Bake(ctx,paint,recipe.metals,recipe.metalSeed,true);
        }

        // Periodic value noise with independent spacing along and across the cut.
        static float Noise(float u,float v,int w,int h,int seed)
        {
            float At(int x,int y)
            {
                uint n=unchecked((uint)(x%w + w*(y%h) + 13331*seed));
                n = (n^(n>>16))*0x7feb352du;
                n = (n^(n>>15))*0x846ca68bu;
                return ((n^(n>>16))&65535)/32767.5f-1;
            }
            float x=(u+2)*w, y=(v+2)*h;
            int a=(int)x,b=(int)y;
            x-=a; y-=b;
            x=x*x*(3-2*x);
            y=y*y*(3-2*y);
            return Lerp(Lerp(At(a,b),At(a+1,b),x),Lerp(At(a,b+1),At(a+1,b+1),x),y);
        }

        static float Timber(float u,float v,int seed)
        {
            float cut=v+.018f*Noise(u,v,4,7,seed)+.003f*Noise(u,v,9,16,seed);
            float knot=0;
            void Burl(float x,float y)
            {
                float a=(u-x)*17,b=(v-y)*30, r=a*a+b*b;
                if (r>5) return;
                float falloff=Exp(-r);
                cut+=.071f*b*falloff;
                knot+=.19f*Exp(-r*12)+.09f*falloff*Cos(21*Sqrt(r));
            }
            Burl(.19f,.72f);
            Burl(.44f,.19f);
            Burl(.78f,.48f);
            float grain=2*PI*(cut*24+.58f*Noise(u,v,3,7,seed+1));
            float line=.5f+.5f*Sin(grain);
            line*=line; line*=line;
            float fibre=Noise(u,cut,9,148,seed+2);
            float value=.919f+.05f*Noise(u,cut,4,24,seed+3)+.027f*fibre
                -.115f*line*line+.023f*Sin(grain+.9f)-knot;
            return value+.018f*Noise(u,cut,45,404,seed+4)+.008f*Noise(u,v,900,490,seed);
        }

        static float Forged(float u,float v,int seed) =>
            .92f+.044f*Noise(u,v,6,7,seed)+.028f*Noise(u,v,24,24,seed)
            +.025f*Noise(u,v,118,96,seed)+.033f*Noise(u,v,400,380,seed);

        static void Bake(AssetImportContext ctx,Material source,string[] stains,int seed,bool metal)
        {
            int width=metal ? 512 : 2048, height=metal ? 512 : 1024;
            string label=metal ? "Forged" : "Timber";
            var values=new float[width*height];
            var pixels=new Color32[values.Length];
            for (int y=0,i=0; y<height; y++)
            for (int x=0; x<width; x++,i++)
            {
                float u=x/(float)width,v=y/(float)height;
                float l=values[i]=metal ? Forged(u,v,seed) : Timber(u,v,seed);
                pixels[i]=new Color(l,l,l,1);
            }
            var color=Map(ctx,label,pixels,width,height,false);

            // A half-resolution relief map softens the high frequencies.
            float Sample(int x,int y)
            {
                int n=((2*y+height)%height)*width+(2*x+width)%width;
                return .25f*(values[n]+values[n+1]+values[n+width]+values[n+width+1]);
            }
            var relief=new Color32[width*height/4];
            for (int y=0,i=0; y<height/2; y++)
            for (int x=0; x<width/2; x++,i++)
            {
                float dx=Sample(x-1,y)-Sample(x+1,y), dy=Sample(x,y-1)-Sample(x,y+1);
                var n=new Vector3(dx,dy,metal ? .68f : .47f).normalized;
                relief[i]=new Color(.5f+.5f*n.x,.5f+.5f*n.y,1,1);
            }
            var normal=Map(ctx,label+" relief",relief,width/2,height/2,true);
            foreach (var entry in stains)
            {
                var pair=entry.Split(' ');
                if (!ColorUtility.TryParseHtmlString("#"+pair[1],out var tint))
                    throw new InvalidDataException(entry);
                var material=new Material(source) {name=pair[0],mainTexture=color,color=tint};
                material.EnableKeyword("_NORMALMAP");
                material.SetTexture("_BumpMap",normal);
                material.SetFloat("_BumpScale",1);
                material.SetFloat("_Smoothness",metal ? .57f : .265f);
                material.SetFloat("_Metallic",metal ? .46f : 0);
                ctx.AddObjectToAsset(material.name,material);
            }
        }

        static Texture2D Map(AssetImportContext ctx,string name,Color32[] pixels,int w,int h,bool linear)
        {
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,true,linear)
            {name=name, filterMode=FilterMode.Trilinear, anisoLevel=4, wrapMode=TextureWrapMode.Repeat};
            texture.SetPixels32(pixels);
            texture.Apply();
            EditorUtility.CompressTexture(texture,linear ? TextureFormat.BC5 : TextureFormat.DXT1,100);
            texture.Apply(false,true);
            ctx.AddObjectToAsset(name,texture);
            return texture;
        }
    }
}
