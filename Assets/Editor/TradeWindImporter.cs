using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame
{
    // Tileable cloud banks. Bake the billows and the light reaching their
    // undersides once, so the sky needs no volume or ray march at runtime.
    [ScriptedImporter(2, "cloudbank")]
    sealed class TradeWindImporter : ScriptedImporter
    {
        const int Size = 512;

        static float Random01(int x, int y, int cells, int seed)
        {
            uint n = unchecked((uint)((x+cells)%cells + cells*((y+cells)%cells) + 131071*seed));
            n = (n ^ (n >> 16)) * 0x7feb352du;
            n = (n ^ (n >> 15)) * 0x846ca68bu;
            return ((n ^ (n >> 16)) & 65535) / 65535f;
        }

        static float Field(float x, float y, int cells, int seed)
        {
            x *= cells;
            y *= cells;
            int i = FloorToInt(x), j = FloorToInt(y);
            x -= i;
            y -= j;
            float u = x*x*(3-2*x), v = y*y*(3-2*y);
            return Lerp(Lerp(Random01(i,j,cells,seed), Random01(i+1,j,cells,seed), u),
                        Lerp(Random01(i,j+1,cells,seed), Random01(i+1,j+1,cells,seed), u), v);
        }

        static float Billow(float x, float y, int cells, int seed)
        {
            x *= cells;
            y *= cells;
            int i = FloorToInt(x), j = FloorToInt(y);
            float nearest = 1;
            for (int v = j-1; v <= j+1; v++)
            for (int u = i-1; u <= i+1; u++)
            {
                float dx = u + Random01(u,v,cells,seed) - x;
                float dy = v + Random01(u,v,cells,seed+1) - y;
                nearest = Min(nearest,dx*dx + dy*dy);
            }
            return 1-Sqrt(nearest);
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            int seed = int.Parse(File.ReadAllText(ctx.assetPath));
            var pixels = new Color[Size*Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float u = x/(float)Size, v = y/(float)Size;
                float grain = Field(u,v,35,seed+4)*.6f + Field(u,v,97,seed+5)*.4f;
                float a = u + .034f*Field(u,v,13,seed+6) + .014f*grain;
                float b = v + .038f*Field(u,v,15,seed+7) - .013f*grain;
                float mass = .46f*Field(a,b,6,seed) + .19f*Field(b,a,11,seed+1)
                           + .21f*Billow(a,b,17,seed+2) + .09f*Billow(b,a,43,seed+8)
                           + .05f*Billow(u,v,103,seed+10);
                pixels[x+y*Size] = new Color(Clamp01((mass-.36f)*2.8f),0,grain,1);
            }
            // The voyage sun is fixed at 38 degrees above the sea, bearing 132.
            // Store a soft occlusion value across three scales along that bearing.
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float Ahead(int dx,int dy) => pixels[(x+dx)%Size+((y+Size-dy)%Size)*Size].r;
                pixels[x+y*Size].g = .42f*Ahead(3,3) + .35f*Ahead(9,8) + .23f*Ahead(22,20);
            }
            var map = new Texture2D(Size,Size,TextureFormat.RGBA32,true,true)
                { name = "TradeWinds", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            map.SetPixels(pixels);
            map.Apply(true,true);
            ctx.AddObjectToAsset("Clouds", map);
            ctx.SetMainObject(map);

            var horizon = new Texture2D(HorizonClouds.Width,HorizonClouds.Height,TextureFormat.RG16,true,true)
                { name = "Cumulus", wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp,
                  filterMode = FilterMode.Trilinear };
            horizon.SetPixelData(HorizonClouds.Bake(seed),0);
            horizon.Apply(true,true);
            ctx.AddObjectToAsset("Cumulus",horizon);
        }
    }
}
