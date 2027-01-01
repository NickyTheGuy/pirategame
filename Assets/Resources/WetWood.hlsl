// A thin film left by the last crest, in metres on the actual planking.
// Both the imported hulls and the fitted fleet use the same ship table.
#ifndef PIRATEGAME_WET_WOOD
#define PIRATEGAME_WET_WOOD
#include "HullContact.hlsl"

TEXTURE2D(_Brightwork);
SAMPLER(sampler_Brightwork);

// A different cut of the stock at each plank end. The fitted decks and
// the Jackal use their own seam positions, in ship space even when turning.
float3 PlankStock(float2 plank,float profile)
{
    float3 seed=frac(float3(floor(plank),profile)*float3(.1031,.1317,.0973));
    seed+=dot(seed,seed.yzx+33.33);
    return frac((seed.xxy+seed.yzz)*seed.zyx);
}

// A second cut of the existing mipmapped timber. Keep the random origin
// out of the gradients so a butt joint doesn't blur the adjacent fibres.
// Return zero-centred grain, wear and the two relief slopes.
half4 TimberFibre(float2 uv,float2 offset,float footprint)
{
    float2 dx=ddx(uv),dy=ddy(uv);
    half4 relief=0;
    UNITY_BRANCH if(footprint<.026)
    {
        half4 stock=SAMPLE_TEXTURE2D_GRAD(_Brightwork,sampler_Brightwork,uv+offset,dx,dy);
        relief=(stock-half4(.43,.5,.5,.5))*(1-smoothstep(.006,.026,footprint));
    }
    return relief;
}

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
        float close=1-smoothstep(.011,.044,detail);
        float u=z+.36*abs(x);
        float bank=sin(5.71*u+.29*y+.73*sin(13.11*u));
        float grain=sin(26.83*u+.75*y+2.1*bank);

        // Each trickle follows a fixed track on its board. Give the
        // drops different spacing, widths and speeds. Fade into the
        // solid film below the crest instead of tiling down the keel.
        float cell=11.6*u+.093*grain+.041*sin(9.7*y+bank*5);
        float3 rnd=frac(floor(cell)*float3(.1031,.1231,.1547));
        rnd+=dot(rnd,rnd.yzx+33.33);
        rnd=frac((rnd.xxy+rnd.yzz)*rnd.zyx);
        float trail=abs(frac(cell)-.24-.52*rnd.x);
        float radius=.024+.081*rnd.y;
        float flow=frac(.58*y+rnd.z+(.23+.32*rnd.x)*meta.w);
        float tip=smoothstep(0,.018,flow)*(1-smoothstep(.02,.32,flow));
        float spread=.043+detail*6;
        float streak=1-smoothstep(radius*.2,radius+spread,trail);
        streak*=close*tip*smoothstep(.18,.67,rnd.y);
        float high=lines.y+.039*bank+.12*streak+.011*grain;
        float damp=1-smoothstep(-.29,.12,y-high);
        float washed=1-smoothstep(-.17,.16,y-lines.x+.027*bank);
        float film=damp*(.51+.23*washed+.24*streak+.038*grain*close);
        float edge=1-smoothstep(.009,.083,abs(y-high+.061));
        float exposed=smoothstep(-.34,.10,y-lines.x);
        half3 view=eye*rsqrt(max(.000001,range2));
        float3 normal=normalize(n+up.xyz*(.031*bank+.051*grain*close)+side.xyz*(.064*streak));
        half3 ray=reflect(-view,normal);
        half gloss=Pow4(1-saturate(dot(n,view)));
        float strip=1-smoothstep(.02,.49,abs(ray.y-.21));
        half catchLight=pow(saturate(dot(ray,_MainLightPosition.xyz)),91)*light;
        half3 reflected=lerp(half3(.012,.079,.072),half3(.125,.228,.264),strip);
        half3 coat=paint*half3(.54,.615,.652)+reflected*(.119+.45*gloss);
        coat+=half3(.53,.69,.715)*(.069*edge+.16*streak)*exposed+catchLight*half3(.93,.86,.7);
        float fade=1-smoothstep(78*78,108*108,range2);
        return lerp(paint,coat,saturate(film*fade));
    }
    return paint;
}
#endif
