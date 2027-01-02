Shader "Windward/Shore fragments"
{
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass
  {
   Cull Off
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   float4 _NearBed;
   struct V {float4 clip:SV_POSITION;float3 world:TEXCOORD0;float3 n:TEXCOORD1;float3 c:TEXCOORD2;float3 p:TEXCOORD3;float3 wood:TEXCOORD4;};
   V Vert(float3 p:POSITION,float3 n:NORMAL,float4 c:COLOR,float3 wood:TEXCOORD0)
   {
    V o;
    o.wood=wood;o.p=p;o.world=TransformObjectToWorld(p);o.clip=TransformWorldToHClip(o.world);
    o.c=c.rgb;o.n=n;return o;
   }
   half4 Frag(V i):SV_Target
   {
    float fade=smoothstep(.64,1,distance(i.p.xz,_NearBed.xy)/max(.01,_NearBed.z));
    float noise=frac(52.9829189*frac(dot(floor(i.clip.xy),float2(.06711056,.00583715))));
    clip(noise-fade);
    float3 n=normalize(i.n);
    float gloss=pow(saturate(dot(n,normalize(float3(.5,1,.35)))),12);
    float3 q=frac(floor(i.p*205)*.1031);
    q+=dot(q,q.yzx+33.33);
    float grain=frac((q.x+q.y)*q.z)-.5;
    float dist=distance(_WorldSpaceCameraPos,i.world);
    float shadow=MainLightRealtimeShadow(TransformWorldToShadowCoord(i.world));
    float sun=saturate(dot(n,normalize(float3(.72,.81,.38))));
    float3 rgb=i.c*(.33+.89*sun)*(1+.31*grain*(1-smoothstep(1,5,dist)))+.026*gloss;
    if(i.wood.z<-.5)
    {
     float ringPhase=i.wood.x*216+.8*sin(i.wood.y*24)+.25*grain;
     float rings=sin(ringPhase)*(1-smoothstep(.65,2.6,fwidth(ringPhase)));
     float3 V=GetWorldSpaceNormalizeViewDir(i.world);
     float sheen=pow(saturate(dot(n,normalize(V+float3(.59,.69,.35)))),24);
     rgb=rgb*(1+.094*rings)+float3(.14,.12,.095)*sheen;
    }
    return half4(rgb*lerp(float3(.39,.48,.62),1,shadow),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 }
}
