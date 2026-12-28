using UnityEngine;

namespace PirateGame
{
    // Rasterise the same physical planking that stops a cannonball. In each
    // longitudinal section the outer face encloses the hold, not a fixed box.
    internal static class FleetWater
    {
        const int Columns=256,Rows=96;
        internal static Texture2D Shell(Mesh hull,float length,float bottom)
        {
            var profile=new Vector4[Columns*Rows];
            var v=hull.vertices;
            var tris=hull.triangles;
            for(int i=0;i<v.Length;i++)
                v[i]=new Vector3((v[i].z/length+.5f)*(Columns-1),v[i].y/bottom*(Rows-1),v[i].x);
            for(int i=0;i<tris.Length;i+=3)
            {
                var a=v[tris[i]];
                var b=v[tris[i+1]];
                var c=v[tris[i+2]];
                if(a.z<=0 && b.z<=0 && c.z<=0)continue;
                int left=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.x,Mathf.Min(b.x,c.x))));
                int right=Mathf.Min(Columns-1,Mathf.FloorToInt(Mathf.Max(a.x,Mathf.Max(b.x,c.x))));
                int top=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.y,Mathf.Min(b.y,c.y))));
                int low=Mathf.Min(Rows-1,Mathf.FloorToInt(Mathf.Max(a.y,Mathf.Max(b.y,c.y))));
                b-=a;c-=a;
                float area=b.x*c.y-b.y*c.x;
                if(Mathf.Abs(area)<.00001f)continue;
                for(int y=top;y<=low;y++)
                for(int x=left;x<=right;x++)
                {
                    float u=((x-a.x)*c.y-(y-a.y)*c.x)/area;
                    float w=((y-a.y)*b.x-(x-a.x)*b.y)/area;
                    if(u<-.0001f || w<-.0001f || u+w>1.0001f)continue;
                    ref var p=ref profile[y*Columns+x];
                    p.x=Mathf.Max(p.x,a.z+b.z*u+c.z*w);
                }
            }
            for(int x=0;x<Columns;x++)
            {
                // Interpolate past gunports and the seams between plank courses.
                int previous=-1;
                for(int y=0;y<Rows;y++)
                {
                    ref var p=ref profile[y*Columns+x];
                    if(p.x<=.14f)continue;
                    float from=previous<0 ? p.x : profile[previous*Columns+x].x;
                    for(int k=previous+1;k<y;k++)
                        profile[k*Columns+x].x=Mathf.Lerp(from,p.x,(k-previous)/(float)(y-previous));
                    previous=y;
                }
            }
            for(int i=0;i<profile.Length;i++)
            {
                profile[i].x=Mathf.Max(0,profile[i].x-.035f);
                profile[i].y=-length*.5f+.03f;
                profile[i].z=length*.5f-.03f;
            }
            var map=new Texture2D(Columns,Rows,TextureFormat.RGBAFloat,false,true){
                name=hull.name+" water exclusion",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            map.SetPixelData(profile,0);
            map.Apply(false,true);
            return map;
        }
        internal static void Bind(Material sea,Texture2D texture,string widths,string bounds,float length,float bottom)
        {
            sea.SetTexture(widths,texture);
            sea.SetVector(bounds,new Vector4(-length*.5f,length*.5f,bottom,0));
        }
    }
}
