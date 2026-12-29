// A thin film left by the last crest, in metres on the actual planking.
// Both the imported hulls and the fitted fleet use the same ship table.
#ifndef PIRATEGAME_WET_WOOD
#define PIRATEGAME_WET_WOOD
#include "HullContact.hlsl"

half3 WetWood(half3 paint,float3 world,float3 n,float3 eye,float detail,half light)
{
    float range2=dot(eye,eye);
    if(range2>108*108) return paint;
    uint link=ShipsAt(world);
    float4 p=float4(world,1);
    UNITY_LOOP while(link>=4096)
    {
        float3 item=HullData(link).xyz;
        link=(uint)item.y;
        if(item.z==0) continue;
        uint record=(uint)item.x;
        float4 up=HullData(record+1);
        float y=dot(up,p);
        if(y>.87 || y< -9 || abs(dot(n,up.xyz))>.9) continue;
        float4 hull=HullData(record+3);
        float z=dot(HullData(record+2),p);
        float4 side=HullData(record);
        float x=dot(side,p);
        if(abs(z)>hull.y*.54 || abs(x)>.5*hull.z+.52) continue;
        if(dot(side.xyz,n)*sign(x)<-.06) continue;
        float width=PlankingAt(hull.x,z,y);
        if(width<=0 || abs(abs(x)-width)>.37) continue;

        uint row=(uint)item.z;
        float4 meta=HullData(row);
        float k=clamp(z*meta.x+meta.y,0,meta.z-.0001);
        uint first=row+1+(uint)k;
        float4 h=lerp(HullData(first),HullData(first+1),frac(k));
        float2 lines=x<0 ? h.xz : h.yw;
        if(y>lines.y+.27) return paint;
        float time=meta.w;
        float u=z+.46*abs(x);
        float close=1-smoothstep(.022,.088,detail);
        // Broken rivulets track the grain. Their tips move down with
        // gravity while the upper edge remains fixed to the planks.
        float r=sin(9.23*u+.57*y);
        float strand=sin(43.7*u+1.49*r+.23*y);
        float fleck=sin(21.8*y+6.43*time+2.87*r);
        float streak=smoothstep(.51,.996,.84*strand+.24*fleck)*close;
        float high=lines.y+.048*r+.14*streak+.019*strand;
        float damp=1-smoothstep(-.23,.10, y-high);
        float washed=1-smoothstep(-.17,.16,y-lines.x+.027*r);
        float film=damp*(.49+.22*washed+.19*streak+.07*fleck*close);
        float edge=1-smoothstep(.009,.065,abs(y-high+.061));
        half3 view=eye*rsqrt(max(.000001,range2));
        float3 normal=normalize(n+up.xyz*(.031*r+.051*fleck*close)+side.xyz*(.023*strand));
        half3 ray=reflect(-view,normal);
        half gloss=Pow4(1-saturate(dot(n,view)));
        float strip=1-smoothstep(.02,.49,abs(ray.y-.21));
        half catchLight=pow(saturate(dot(ray,_MainLightPosition.xyz)),91)*light;
        half3 reflected=lerp(half3(.012,.079,.072),half3(.125,.228,.264),strip);
        half3 coat=paint*half3(.65,.712,.745)+reflected*(.21+.51*gloss+.48*streak);
        coat+=half3(.53,.69,.715)*(.096*edge+.125*streak)+catchLight*half3(.93,.86,.7);
        float fade=1-smoothstep(78*78,108*108,range2);
        return lerp(paint,coat,saturate(film*fade));
    }
    return paint;
}
#endif
