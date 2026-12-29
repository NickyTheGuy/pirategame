using System;
using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // The litres always come from HullDamage. This small deck-space field
    // only remembers where each stream has landed, even out of camera view.
    internal sealed class BilgePools
    {
        const int Width=64, Height=192;
        struct Source
        {
            internal Vector2 centre,jet,stream;
            internal float weight,hit,flow;
        }
        readonly List<Source> pools=new();
        readonly Color32[] pixels=new Color32[Width*Height];
        readonly Texture2D map;
        float last=-1,clock,step,span,beam;
        internal BilgePools(Material material)
        {
            map=new Texture2D(Width,Height,TextureFormat.RGBA32,false,true)
                {name="Bilge footprints",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            material.SetTexture("_Pools",map);
        }

        internal void Empty()
        {
            pools.Clear();
            last=-1;
        }

        internal void Begin(float time,float dt,float breadth,float length)
        {
            clock=time;
            step=Mathf.Clamp(dt,0,.1f);
            beam=breadth;
            span=length;
        }

        internal void Feed(int index,Vector3 point,float flow,Vector2 stream)
        {
            while(pools.Count<=index) pools.Add(default);
            var source=pools[index];
            source.jet=new Vector2(point.x,point.z);
            if(source.weight==0 || (source.jet-source.centre).sqrMagnitude>2.25f)
                source.centre=source.jet;
            else source.centre=Vector2.Lerp(source.centre,source.jet,step*3);
            source.weight=Mathf.Min(12,Mathf.Max(.025f,source.weight+step*flow));
            source.hit=clock;
            source.flow=flow;
            source.stream=stream;
            pools[index]=source;
        }

        internal void Paint(float fraction,Vector2 fall)
        {
            // The shader animates the ripples every frame. Update only the
            // slower footprint here, with no work once the hold is dry.
            if(last>=0 && clock>=last && clock-last<.032f) return;
            last=clock;
            Array.Clear(pixels,0,pixels.Length);
            float sum=0;
            for(int i=0;i<pools.Count;i++) sum+=pools[i].weight;
            if(sum==0)
            {
                // A sailor can join a patched, partly flooded ship.
                Spread(default,default,fraction,0,fall);
            }
            else
            {
                for(int i=0;i<pools.Count;i++)
                {
                    var s=pools[i];
                    if(s.weight<=0) continue;
                    float flow=s.flow*Mathf.Clamp01(1-(clock-s.hit)*2.25f);
                    Spread(s.centre,s.jet,fraction*(s.weight/sum),flow,fall,s.stream);
                }
            }
            map.SetPixelData(pixels,0);
            map.Apply(false,false);
        }

        void Spread(Vector2 centre,Vector2 jet,float share,float flow,Vector2 fall,Vector2 stream=default)
        {
            // Puddles spread preferentially along the run of the boards.
            float r=.44f+3.46f*Mathf.Sqrt(Mathf.Min(1,share*8));
            centre+=Vector2.ClampMagnitude(fall*3.2f,.32f)*r;
            float u=Width/beam,v=Height/span;
            float x=centre.x*u+Width*.5f-.5f, y=centre.y*v+Height*.5f-.5f;
            float rx=r*u,ry=1.55f*r*v;
            float sx=1/rx,sy=1/ry;
            // Below the surface the jet carries air inward along a short
            // streak. Record the swept area in the unused alpha channel.
            float len2=stream.sqrMagnitude;
            float inv=len2>.0001f ? 1/len2 : 0;
            float reach=Mathf.Max(inv>0 ? 3.4f : 1.45f,r*1.96f);
            int x0=Mathf.Max(0,Mathf.FloorToInt(x-u*reach)),x1=Mathf.Min(Width-1,Mathf.CeilToInt(x+u*reach));
            int y0=Mathf.Max(0,Mathf.FloorToInt(y-v*reach)),y1=Mathf.Min(Height-1,Mathf.CeilToInt(y+v*reach));
            for(int i=y0;i<=y1;i++)
            {
                float dz=(i-y)*sy;
                float off=(i+.5f-Height*.5f)/v-jet.y;
                for(int j=x0;j<=x1;j++)
                {
                    float dx=(j-x)*sx;
                    ref var p=ref pixels[i*Width+j];
                    float wet=1-(dx*dx+dz*dz);
                    if(wet>0) p.r=(byte)Mathf.Max(p.r,Mathf.RoundToInt(wet*255));
                    if(flow<=0) continue;
                    float side=(j+.5f-Width*.5f)/u-jet.x;
                    if(inv>0)
                    {
                        float t=Mathf.Clamp01((side*stream.x+off*stream.y)*inv);
                        float a=side-t*stream.x,b=off-t*stream.y;
                        float foam=flow*(1-t*.69f)*(1-(a*a+b*b)/(t*.18f+.104f));
                        if(foam>0)
                        {
                            p.a=(byte)Mathf.Max(p.a,Mathf.RoundToInt(255*foam));
                            p.r=(byte)Mathf.Max(p.r,Mathf.RoundToInt(255*Mathf.Min(1,foam*2.5f)));
                        }
                    }
                    float d2=off*off+side*side;
                    if(d2>=1.44f) continue;
                    float distance=Mathf.Sqrt(d2)/1.2f;
                    float intensity=flow*(1-distance);
                    if(intensity*255<=p.b) continue;
                    p.g=(byte)Mathf.RoundToInt(distance*255);
                    p.b=(byte)Mathf.RoundToInt(intensity*255);
                    // Keep spray landing on wet wood when a jet changes
                    // direction faster than the pooled water can follow.
                    p.r=(byte)Mathf.Max(p.r,Mathf.RoundToInt(255*Mathf.Max(0,1-2.3f*distance)));
                }
            }
        }

        internal void Close() => UnityEngine.Object.Destroy(map);
    }
}
