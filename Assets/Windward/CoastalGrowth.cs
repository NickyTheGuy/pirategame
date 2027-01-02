using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame
{
    internal sealed partial class WindwardMap
    {
        // Windward VII is sampled at 16 metres. Scatter on the same two
        // triangles as the coast, so even a tree on a bank meets the sand.
        // The foliage and its diffuse ground shadows never enter Floor().
        const int ShadeSize=256;
        const float Spacing=East/(Width-1), TileMetres=Patch*Spacing;
        GameObject trees;
        Material foliage;
        Texture2DArray shade;

        internal sealed class Grove
        {
            internal readonly byte[] Shadow=new byte[ShadeSize*ShadeSize];
            internal readonly List<Vector3> Points=new(), Tex=new();
            internal readonly List<Color32> Light=new();
            internal readonly List<int> Faces=new();
            uint seed;

            float Pick(float a,float b)
            {
                seed^=seed<<13;
                seed^=seed>>17;
                seed^=seed<<5;
                return a+(b-a)*(seed&65535)/65535f;
            }

            static Vector3 Windward(float a)=>new(Mathf.Cos(a),0,Mathf.Sin(a));

            void Strip(Vector3 centre,Vector3 half,float v,int layer,Color tint,float sway)
            {
                int n=Points.Count;
                if(v>0)
                {
                    Faces.Add(n-2); Faces.Add(n-1); Faces.Add(n);
                    Faces.Add(n); Faces.Add(n-1); Faces.Add(n+1);
                }
                Points.Add(centre-half); Points.Add(centre+half);
                Tex.Add(new(0,v,layer)); Tex.Add(new(1,v,layer));
                tint.a=sway;
                Light.Add(tint); Light.Add(tint);
            }

            void Palm(Vector3 root,float height)
            {
                float a=Pick(0,6.28f);
                var bend=Windward(a)*Pick(.08f,.39f);
                float girth=.085f+.012f*height;
                float phase=Pick(0,6.28f);
                root.y-=.58f;
                var crown=root+height*(Vector3.up+bend);
                // Crossing curved bark strips taper to the head. Split the
                // fronds around the same point, with old leaves hanging low.
                for(int side=0;side<2;side++)
                {
                    var span=Windward(a+side*1.57f);
                    for(int k=0;k<=4;k++)
                    {
                        float t=k*.25f;
                        var p=root+height*(Vector3.up*t+bend*(t*(1.72f-.72f*t)));
                        Strip(p,span*girth*(1.34f-.54f*t),t,5,Color.white*(.64f+.24f*t),.17f*t);
                    }
                }
                for(int j=0;j<11;j++)
                {
                    var forward=Windward(j*2.4f+phase+Pick(-.23f,.23f));
                    var side=Vector3.Cross(forward,Vector3.up);
                    float length=(.62f+.39f*height)*Pick(.76f,1.1f);
                    float rise=1.51f-.118f*j+Pick(-.21f,.21f);
                    float curl=Pick(.85f,1.21f);
                    float light=Pick(.59f,.99f)*(1-.034f*j);
                    var tint=new Color(.79f+.016f*j,.92f-.019f*j,.67f)*light;
                    for(int k=0;k<=3;k++)
                    {
                        float t=k/3f;
                        var p=crown+length*t*(forward+Vector3.up*(rise-curl*t));
                        var width=(side+Vector3.up*(.49f*Mathf.Sin(phase+j+t)))*(.218f*length);
                        Strip(p,width,t,4,tint*(.69f+.3f*t),.17f+.83f*t);
                    }
                }
            }

            void Broadleaf(Vector3 root,float h,bool scrub)
            {
                float angle=Pick(0,6.28f), r=h*(scrub ? Pick(.66f,1.28f) : Pick(.44f,.84f));
                int layer=(scrub ? 2 : 0)+(Pick(0,1)<.5f ? 0 : 1);
                float season=Pick(.13f,.87f);
                Color sun=Color.Lerp(new(.31f,.69f,.91f),new(1,.89f,.38f),season)*Pick(.68f,1.15f);
                root.y-=scrub ? .59f : .73f;
                for(int i=0;i<3;i++)
                {
                    var span=Windward(angle+1.0472f*i);
                    float size=h*Pick(.81f,1.12f);
                    var lean=Vector3.Cross(Vector3.up,span)*(.52f*r*(i%2==0?1:-1));
                    var tip=root+Vector3.up*size+lean;
                    Strip(root,span*r,0,layer,sun*.41f,0);
                    Strip(tip,span*r,1,layer,sun,.38f);
                }
            }

            // Store soft contact and crown shadows once, at four metres per
            // texel. Extend into any adjacent chart tiles the shadow touches.
            static void Shade(Dictionary<Vector2Int,Grove> all,Vector3 p,float radius,float power)
            {
                float scale=ShadeSize/TileMetres;
                float x=p.x*scale-.5f,z=p.z*scale-.5f;
                radius*=scale;
                for(int j=(int)(z-radius);j<=z+radius;j++)
                for(int i=(int)(x-radius);i<=x+radius;i++)
                {
                    float f=1-((x-i)*(x-i)+(z-j)*(z-j))/(radius*radius);
                    if(f<=0 || !all.TryGetValue(new(i/ShadeSize,j/ShadeSize),out var tile)) continue;
                    int pixel=(j%ShadeSize)*ShadeSize+i%ShadeSize;
                    tile.Shadow[pixel]+=(byte)((255-tile.Shadow[pixel])*power*f*f);
                }
            }

            internal void Grow(Dictionary<Vector2Int,Grove> all,int x,int z,Vector3[] points)
            {
                seed=unchecked(17+(uint)x*811u+(uint)z*127357u);
                int w=Mathf.Min(Patch+1,Width-x);
                for(int n=w+1;n<points.Length;n++)
                {
                    if(n%w==0) continue;
                    var a=points[n-w-1]; var b=points[n-1];
                    var c=points[n]; var d=points[n-w];
                    if(a.y<.7f || c.y<.7f) continue;
                    float slope=(Mathf.Abs(a.y-c.y)+Mathf.Abs(b.y-d.y))/32;
                    if(slope>.62f) continue;
                    float green=.5f+.19f*Mathf.Sin(.039f*a.x+.023f*a.z)
                        +.18f*Mathf.Sin(.081f*a.z-.044f*a.x)+.13f*Mathf.Sin(.17f*a.x+.12f*a.z);
                    // Keep open runs of beach and patches of exposed limestone.
                    if(green<.16f || slope>.21f+green*.39f) continue;
                    int count=1+(green>.39f?1:0)+(green>.61f?1:0);
                    for(int k=0;k<count;k++)
                    {
                        float u=Pick(.02f,.98f),v=Pick(.02f,.98f);
                        Vector3 p=a+(c-a)*Mathf.Min(u,v)+(v>u ? (b-a)*(v-u) : (d-a)*(u-v));
                        if(p.y<1.31f || p.y>126+green*21) continue;
                        bool beach=p.y<4.6f+5*green;
                        bool palm=beach && Pick(0,1)<.163f && slope<.24f;
                        bool shrub=beach || k>1 || Pick(0,1)<.19f;
                        if(!palm && p.y<2.9f+Pick(0,1.42f)) continue;
                        float h=palm ? Pick(7.4f,17.2f) : shrub ? Pick(1.7f,5.61f) : Pick(8.4f,18.3f);
                        if(palm)
                        {
                            Palm(p,h);
                            if(green>.49f) Broadleaf(p,Pick(1.64f,3.8f),true);
                        }
                        else Broadleaf(p,h,shrub);
                        Shade(all,p,palm ? 4.9f : h*.71f+3,.81f);
                        Shade(all,p-new Vector3(.48f,0,.3f)*h,palm ? h*.42f+2:h*.67f+2,.69f);
                    }
                }
            }
        }

        static void GrowCoast(Banks banks)
        {
            var map=new Dictionary<Vector2Int,Grove>();
            foreach(var p in banks.Patches)
            {
                var tile=new Grove();
                map.Add(new(p.x/Patch,p.z/Patch),tile);
                banks.Trees.Add(tile);
            }
            for(int i=0;i<banks.Patches.Count;i++)
            {
                var p=banks.Patches[i];
                banks.Trees[i].Grow(map,p.x,p.z,p.vertices);
            }
        }

        void PlantCoast(Banks banks)
        {
            trees=new GameObject("Sea grapes and coconut groves");
            trees.transform.SetParent(land,false);
            foliage=new Material(Resources.Load<Shader>("WindwardGrove"));
            foliage.SetTexture("_Canopy",Resources.Load<Texture2DArray>("Canopy"));
            shade=new Texture2DArray(ShadeSize,ShadeSize,banks.Trees.Count,TextureFormat.R8,true,true)
                {wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            for(int i=0;i<banks.Trees.Count;i++)
            {
                var tile=banks.Trees[i];
                shade.SetPixelData(tile.Shadow,0,i);
                if(tile.Points.Count==0) continue;
                var m=new Mesh {name="Grove "+i};
                if(tile.Points.Count>65535)m.indexFormat=IndexFormat.UInt32;
                m.SetVertices(tile.Points);
                m.SetUVs(0,tile.Tex);
                m.SetColors(tile.Light);
                m.SetTriangles(tile.Faces,0);
                m.UploadMeshData(true);
                meshes.Add(m);
                var patch=new GameObject(m.name);
                patch.transform.SetParent(trees.transform,false);
                patch.AddComponent<MeshFilter>().sharedMesh=m;
                var renderer=patch.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=foliage;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                renderer.lightProbeUsage=LightProbeUsage.Off;
                renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                var range=patch.AddComponent<LODGroup>();
                range.SetLODs(new[]{new LOD(.035f,new Renderer[]{renderer})});
                range.localReferencePoint=m.bounds.center;
                range.size=254;
            }
            shade.Apply(true,true);
            coast.SetTexture("_Shade",shade);
            banks.Trees.Clear();
        }
    }
}
