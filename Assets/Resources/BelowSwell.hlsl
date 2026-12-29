#ifndef PIRATE_GAME_BELOW_SWELL
#define PIRATE_GAME_BELOW_SWELL
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "SeaMesh.hlsl"

TEXTURE2D_X(_AirScene);
TEXTURE2D_X_FLOAT(_AirDepth);
float4 _GridX,_GridZ,_SeaEye;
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
        float y=SeaVertex(at,at.xz+_Voyage.xy,length(at.xz),swell,water);
        float4 row=y*float4(x==0,x==1,x==2,x==3);
        o.heights[0]+=z==0 ? row : 0;
        o.heights[1]+=z==1 ? row : 0;
        o.heights[2]+=z==2 ? row : 0;
        o.heights[3]+=z==3 ? row : 0;
    }
    return o;
}

half4 ThroughWater(Lens lens) : SV_Target
{
    float3 p=_SeaEye.xyz+lens.ray;
    int x=(p.x>=_GridX.y)+(p.x>=_GridX.z);
    int z=(p.z>=_GridZ.y)+(p.z>=_GridZ.z);
    float2 lo=float2(_GridX[x],_GridZ[z]);
    float2 hi=float2(_GridX[x+1],_GridZ[z+1]);
    float2 f=saturate((p.xz-lo)/(hi-lo));
    float4 a=lens.heights[z],b=lens.heights[z+1];
    // Match DeckView's triangle split, including the diagonal.
    float y=a[x]*(1-max(f.x,f.y))+b[x+1]*min(f.x,f.y)
            +a[x+1]*max(0,f.x-f.y)+b[x]*max(0,f.y-f.x);
    float cover=y-p.y;
    float edge=max(.00015,fwidth(cover));
    float2 uv=lens.uv;
    half4 scene=SAMPLE_TEXTURE2D_X_LOD(_AirScene,sampler_PointClamp,uv,0);
    UNITY_BRANCH if(cover< -edge) return scene;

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
    float3 amber=exp2(-float3(.35,.127,.106)*metres);
    float3 scatter=lerp(float3(.002,.046,.104),float3(.009,.294,.376),through);
    float3 sky=lerp(float3(.002,.021,.046),scatter,reach);

    // Soft beams follow the angle of the sun across the waves. Project
    // through the eye and along the ray so they stay fixed as we turn.
    float2 centre=_Voyage.xy+p.xz;
    float2 field=centre+(dir.xz-light.xz*dir.y/light.y)*7;
    float haze=SeaSimplex(.244*field+_Voyage.z*float2(.021,.083),0x8a58c613u).x;
    float beam=.43+.57*smoothstep(-.27,.62,haze);
    sky+=reach*beam*(nearSun+.16*through)*float3(.149,.392,.432);
    float3 wet=scene.rgb*amber+sky*(1-amber);
    // Thin meniscus when the surface passes the viewer, fading over a
    // few millimetres. Leave the sky and HUD above it untouched.
    float rim=1-smoothstep(.0001,.0018,abs(cover));
    wet=lerp(wet,wet*.43+float3(.008,.089,.096),rim);
    return half4(lerp(scene.rgb,wet,smoothstep(-edge,edge,cover)),scene.a);
}
#endif
