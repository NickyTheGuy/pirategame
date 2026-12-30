using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    // Bake the wear into the same colour and normal samples as the grain.
    [ScriptedImporter(6,"rigfinish")]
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
            Bake(ctx,paint,new[]{"Deck Oak C68053","Deck Ash DCA875","Deck Honey D8955B"},
                recipe.woodSeed,false,true);
            Cordage(ctx,paint,recipe.woodSeed);
        }

        static void Cordage(AssetImportContext ctx,Material source,int seed)
        {
            const int size=256;
            var fibres=new Color32[size*size];
            for(int i=0;i<fibres.Length;i++)
            {
                float u=(i%size)/(float)size, v=(i/size)/(float)size;
                float turn=2*PI*(u*31+v*11);
                float lay=Cos(turn);
                float fibre=Sin(turn*3+.72f*Sin(v*2*PI)+.33f*Sin(u*2*PI));
                float fleck=Noise(u,v,98,121,seed);
                float value=.735f+.16f*lay+.056f*fibre+.075f*fleck;
                fibres[i]=new Color(value,.794f*value,.55f*value);
            }
            var rope=new Material(source) { name="Cord",color=Color.white,
                mainTexture=Map(ctx,"Hemp",fibres,size,size,false) };
            rope.SetFloat("_Smoothness",.175f);
            ctx.AddObjectToAsset(rope.name,rope);
        }

        // Periodic value noise with independent spacing along and across the cut.
        internal static float Noise(float u,float v,int w,int h,int seed)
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

        internal static float Timber(float u,float v,int seed)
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

        // Match the imported deck in metres, including the two ends of the
        // hatch. No baked shadows under guns, loose stores or the movable plank.
        const float Beam=6, Length=20, Aft=-11;
        internal static Vector2 DeckUV(Vector3 p) => new(p.x/Beam+.5f,(p.z-Aft)/Length);

        static Color Weather(float u,float v,int seed,out float height)
        {
            float x=(u-.5f)*Beam, z=Aft+v*Length, side=Abs(x);
            float lane=x/.205f, board=Floor(lane), across=lane-board;
            float seam=.205f*Min(across,1-across);
            float s=Repeat(v*5.6f+.29f*board,1), t=Repeat(.22f*across+.41f*board,1);
            float grain=Timber(s,t,seed);
            float fleck=Noise(u,v,485,630,seed+7);
            float streak=Noise(u,v,311,62,seed+1);
            float salt=Noise(u,v,65,82,seed+3);
            float patch=Noise(u,v,11,21,seed+4)+.38f*salt;
            float caulk=1-SmoothStep(0,1,InverseLerp(.003f,.013f,seam+.002f*fleck));
            float lip=Exp(-Abs(seam-.016f)*190);
            float run=Exp(-seam*25);
            // Two worn runs pass the mast and meet the gun ports. Keep
            // the sea-facing margin darker and the walked centres dry.
            float path=side-1.13f-.19f*patch-.14f*Sin(z*1.48f);
            float traffic=Exp(-path*path*3.6f);
            float cross=Min(Abs(z+4.65f),Abs(z-4.1f));
            float foot=Clamp01(traffic+.68f*Exp(-cross*cross*2)+.44f*patch+.16f*streak-.29f*run);
            float wet=Clamp01(.38f+.48f*patch+.21f*streak+.48f*run-.6f*foot);
            float rim=Max(0,DeckLayout.WidthAt(z)-.13f-side);
            float step=Max(0,Sqrt(x*x+z*z)-.46f);
            float hatch=Max(0,Max(side-.808f,Abs(z-1.96f)-1.159f));
            float joint=Min(hatch,step);
            // The matching fasteners sit just inside the seams. Round the
            // patch from a head down to the dark ring in the wood.
            float end=Repeat(z+11+board*1.11f,4.08f);
            end=Min(end,4.08f-end);
            float radius=Sqrt((seam-.049f)*(seam-.049f)+(end-.054f)*(end-.054f));
            float head=1-SmoothStep(0,1,InverseLerp(.006f,.012f,radius));
            float ring=1-SmoothStep(0,1,InverseLerp(.009f,.017f,radius));
            float butt=1-SmoothStep(0,1,InverseLerp(.001f,.009f,end));
            float shade=(1-.55f*Exp(-joint*19)-.18f*Exp(-joint*4))*(1-.59f*Exp(-rim*4.5f));
            float split=Clamp01((-streak-.45f)*2.7f)*Clamp01(.43f+salt+fleck);
            height=.75f*grain-.135f*caulk+.044f*lip+.04f*streak-.034f*split
                  -.035f*ring+.089f*head-.13f*butt;
            float value=.825f+1.5f*(grain-.92f)+.061f*streak+.032f*fleck+.054f*salt
                +.088f*lip-.16f*run-.52f*caulk-.17f*split-.13f*wet
                -.52f*ring+.19f*head-.44f*butt;
            var worn=Color.Lerp(new Color(1,.93f,.88f),new Color(1.06f,1.145f,1.25f),foot);
            Color pigment=worn*(Max(.19f,value)*shade);
            pigment.a=Clamp01(.52f+.33f*wet+.19f*streak-.17f*foot-.24f*caulk);
            return pigment;
        }

        static void Bake(AssetImportContext ctx,Material source,string[] stains,int seed,bool metal,bool deck=false)
        {
            int width=deck ? 1024 : metal ? 512 : 2048, height=deck ? 4096 : metal ? 512 : 1024;
            string label=deck ? "Jackal boards" : metal ? "Forged" : "Timber";
            var values=new float[width*height];
            var pixels=new Color32[values.Length];
            for (int y=0,i=0; y<height; y++)
            for (int x=0; x<width; x++,i++)
            {
                float u=x/(float)width,v=y/(float)height;
                if(deck) pixels[i]=Weather(u,v,seed,out values[i]);
                else if(metal)
                {
                    float polish=Noise(u,v,6,7,seed)+.62f*Noise(u,v,24,24,seed);
                    float pits=Noise(u,v,118,96,seed)+.75f*Noise(u,v,400,380,seed);
                    float oxide=Clamp01(.04f+.43f*polish+.78f*pits);
                    float l=values[i]=.87f+.135f*polish+.068f*pits-.13f*oxide;
                    // Discoloured crevices and greener patches in the bronze.
                    pixels[i]=new Color(l-.28f*oxide,l-.068f*oxide,l-.02f*oxide,
                        Clamp01(.85f+.21f*polish+.085f*pits-.46f*oxide));
                }
                else
                {
                    float worn=Noise(u,v,12,38,seed+4)+.56f*Noise(u,v,58,113,seed+3);
                    float split=Clamp01(-.46f-.71f*worn+.21f*Noise(u,v,43,392,seed+17));
                    float salt=Clamp01(.62f*worn+.48f*Noise(u,v,151,117,seed+13));
                    float l=values[i]=.862f+1.84f*(Timber(u,v,seed)-.917f)+.068f*worn-.21f*split;
                    pixels[i]=new Color(l-.035f*salt,l+.026f*salt,l+.097f*salt,1);
                }
            }
            var color=Map(ctx,label,pixels,width,height,false,deck||metal);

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
                int space=entry.LastIndexOf(' ');
                if (!ColorUtility.TryParseHtmlString("#"+entry.Substring(space+1),out var tint))
                    throw new InvalidDataException(entry);
                var material=new Material(source) {name=entry.Substring(0,space),mainTexture=color,color=tint};
                material.EnableKeyword("_NORMALMAP");
                material.SetTexture("_BumpMap",normal);
                material.SetFloat("_BumpScale",1);
                if(deck||metal)
                {
                    material.SetFloat("_SmoothnessTextureChannel",1);
                    material.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                }
                material.SetFloat("_Smoothness",deck ? .85f : !metal ? .265f : material.name=="Iron" ? .49f : .81f);
                material.SetFloat("_Metallic",metal ? .65f : 0);
                ctx.AddObjectToAsset(material.name,material);
            }
        }

        static Texture2D Map(AssetImportContext ctx,string name,Color32[] pixels,int w,int h,bool linear,bool alpha=false)
        {
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,true,linear)
            {name=name, filterMode=FilterMode.Trilinear, anisoLevel=4, wrapMode=TextureWrapMode.Repeat};
            texture.SetPixels32(pixels);
            texture.Apply();
            EditorUtility.CompressTexture(texture,linear ? TextureFormat.BC5 : alpha ? TextureFormat.DXT5 : TextureFormat.DXT1,100);
            texture.Apply(false,true);
            ctx.AddObjectToAsset(name,texture);
            return texture;
        }
    }
}
