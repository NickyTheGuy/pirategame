#ifndef PIRATE_GAME_BELOW_SWELL
#define PIRATE_GAME_BELOW_SWELL
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "SeaMesh.hlsl"
#include "SeaGrid.hlsl"

TEXTURE2D_X(_AirScene);
TEXTURE2D_X_FLOAT(_AirDepth);
float4 _GridX,_GridZ,_SeaEye,_LensNode;
float4x4 _ToSea;

struct Lens
{
    float4 clip : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 ray : TEXCOORD1;
    nointerpolation float4 heights[4] : TEXCOORD2;
};

Lens AcrossWave(uint id : SV_VertexID)
{
    Lens o=(Lens)0;
    o.clip=GetFullScreenTriangleVertexPosition(id,UNITY_NEAR_CLIP_VALUE);
    o.uv=GetFullScreenTriangleTexCoord(id);
    float4 proj=mul(UNITY_MATRIX_I_P,o.clip);
    float3 ray=mul((float3x3)UNITY_MATRIX_I_V,proj.xyz/proj.w);
    o.ray=mul((float3x3)_ToSea,ray);
    // The near plane can straddle a crest. Sample its neighbouring grid
    // vertices three times per frame, never per pixel or via GPU readback.
    // Write to fixed outputs. FXC cannot dynamically index vertex
    // exports and would otherwise expand all 16 wave evaluations.
    UNITY_LOOP for(int i=0;i<16;i++)
    {
        int x=i&3, z=i>>2;
        float3 at=float3(_GridX[x],0,_GridZ[z]);
        float3 swell=0,water;
        float y;
        UNITY_BRANCH if(_SeaRadius>0)
            y=NodeHeight(int2(_LensNode.xy)+int2(x,z));
        else y=SeaVertex(at,at.xz+_Voyage.xy,length(at.xz),swell,water);
        float4 row=y*float4(x==0,x==1,x==2,x==3);
        o.heights[0]+=z==0 ? row : 0;
        o.heights[1]+=z==1 ? row : 0;
        o.heights[2]+=z==2 ? row : 0;
        o.heights[3]+=z==3 ? row : 0;
    }
    return o;
}

// Fragments of plankton stay anchored in a slowly moving volume. The
// separation of the three layers gives them parallax on a low pass.
float Motes(float3 eye,float3 dir,float mid,float span,float limit,uint seed)
{
    float3 p=(eye+dir*mid)/span;
    int3 cell=(int3)floor(p);
    uint bead=seed^(asuint(cell.y)*0x915abc2fu);
    float2 scatter=SeaGradient(cell.xz,bead);
    float2 lift=SeaGradient(cell.zx,bead^0x2d63acefu);
    float3 offset=frac(p)-.5-.29*float3(scatter.x,lift.x,scatter.y);
    float along=dot(offset,dir);
    float3 delta=offset-along*dir;
    float life=1-smoothstep(.07,.19,abs(along));
    float range=mid-span*along;
    float radius=.00085*range+.0016;
    float halo=exp2(-dot(delta,delta)*(span*span)/(radius*radius));
    return halo*life*smoothstep(range,range+.14,limit)*(.7+.44*lift.y);
}

half4 ThroughWater(Lens lens) : SV_Target
{
    float3 p=_SeaEye.xyz+lens.ray;
    int x=(p.x>=_GridX.y)+(p.x>=_GridX.z);
    int z=(p.z>=_GridZ.y)+(p.z>=_GridZ.z);
    float2 lo=float2(_GridX[x],_GridZ[z]);
    float2 hi=float2(_GridX[x+1],_GridZ[z+1]);
    float2 f=saturate((p.xz-lo)/(hi-lo));
#if defined(SHADER_API_METAL)
    // Unity's Metal translator emits an undeclared input for heights[z+1].
    // Use fixed input slots for the three possible pairs of wave rows.
    float4 a=z==0 ? lens.heights[0] : (z==1 ? lens.heights[1] : lens.heights[2]);
    float4 b=z==0 ? lens.heights[1] : (z==1 ? lens.heights[2] : lens.heights[3]);
#else
    float4 a=lens.heights[z],b=lens.heights[z+1];
#endif
    // Match DeckView's triangle split, including the diagonal.
    float y=a[x]*(1-max(f.x,f.y))+b[x+1]*min(f.x,f.y)
            +a[x+1]*max(0,f.x-f.y)+b[x]*max(0,f.y-f.x);
    float cover=y-p.y;
    float edge=max(.00015,fwidth(cover));
    float2 uv=lens.uv;
    half4 scene=SAMPLE_TEXTURE2D_X_LOD(_AirScene,sampler_PointClamp,uv,0);
    UNITY_BRANCH if(cover< -edge) return scene;
    // The eye can be outside a gunport while the near plane crosses the
    // dry interior. Use the same inverse hull pose as the ocean and spray.
    UNITY_BRANCH if(BelowDeck(TransformObjectToWorld(p))) return scene;

    float depth=SAMPLE_TEXTURE2D_X_LOD(_AirDepth,sampler_PointClamp,uv,0).r;
    float range=length(lens.ray)/_ProjectionParams.y;
    float metres=min(110,range*LinearEyeDepth(depth,_ZBufferParams));
    float3 dir=normalize(lens.ray);
    float3 light=normalize(mul((float3x3)_ToSea,_MainLightPosition.xyz));
    float sun=saturate(dot(dir,light));
    float down=max(0,_Voyage.w-_SeaEye.y);
    float reach=exp2(-.121*down);
    float nearSun=pow(sun,18);
    float through=smoothstep(-.64,.86,dir.y);
    float3 travel=exp2(-float3(.286,.112,.089)*metres);
    float3 scatter=lerp(float3(.002,.046,.104),float3(.009,.294,.376),through);
    float3 sky=lerp(float3(.002,.021,.046),scatter,reach);

    // Soft beams follow the angle of the sun across the waves. Project
    // through the eye and along the ray so they stay fixed as we turn.
    float3 origin=_SeaEye.xyz+float3(_Voyage.x,0,_Voyage.y);
    float2 incline=light.xz/max(.23,light.y);
    float2 path=dir.xz-incline*dir.y;
    float2 centre=origin.xz+incline*(_Voyage.w-origin.y);
    float2 field=centre+path*7;
    float haze=SeaSimplex(.244*field+_Voyage.z*float2(.021,.083),0x8a58c613u).x;
    float beam=.43+.57*smoothstep(-.27,.62,haze);
    float bands=SeaSimplex(.92*field+_Voyage.z*float2(-.027,.055),0x53b174d1u).x;
    beam*=.88+.33*bands;
    sky+=reach*beam*(nearSun+.31*through)*float3(.149,.392,.432);

    // Focus passing lines of light on the submerged wood, not the sky.
    float3 wet=scene.rgb*travel+sky*(1-travel);
    float sub=_Voyage.w-(origin.y+metres*dir.y);
    UNITY_BRANCH if(metres<32 && sub>0)
    {
        float2 focus=centre+metres*path;
        float3 a=SeaSimplex(.736*focus+_Voyage.z*float2(.17,-.08),0x7d62465fu);
        float3 b=SeaSimplex(1.23*focus-.06*a.yz+_Voyage.z*float2(-.09,.14),0x114dd227u);
        float lensing=1-smoothstep(.007,.131,abs(a.x+.43*b.x));
        lensing+=.48*(1-smoothstep(.015,.17,abs(b.x-.61*a.x)));
        float intensity=exp2(-.137*sub)*smoothstep(0,.63,sub)*(1-smoothstep(21,32,metres));
        wet+=travel*intensity*lensing*(scene.rgb*.40+float3(.009,.043,.048));
    }
    float3 drift=origin-float3(.054,.027,-.046)*_Voyage.z;
    float flecks=Motes(drift,dir,.96,.17,metres,0xc5b23167u)
                +Motes(drift,dir,2.42,.22,metres,0x72cb5439u)
                +Motes(drift,dir,4.78,.38,metres,0x85931e2au);
    wet+=flecks*reach*(.37+.68*beam)*float3(.081,.19,.203);
    // Thin meniscus when the surface passes the viewer, fading over a
    // few millimetres. Leave the sky and HUD above it untouched.
    float rim=1-smoothstep(.0001,.0018,abs(cover));
    wet=lerp(wet,wet*.43+float3(.008,.089,.096),rim);
    return half4(lerp(scene.rgb,wet,smoothstep(-edge,edge,cover)),scene.a);
}
#endif
