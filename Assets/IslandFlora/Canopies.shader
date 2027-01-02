Shader "Pirate Game/Distant Canopies"
{
 Properties { _MainTex("Canopy atlas",2D)="white"{} }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
  Pass
  {
   Cull Off
   HLSLPROGRAM
   #pragma target 3.5
   #pragma vertex Vert
   #pragma fragment Frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #define WINDWARD_CARD
   #include "PlantTransition.hlsl"
   TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
   float _Survey;
   struct V
   {
     float4 pos:SV_POSITION;
     float4 uv:TEXCOORD0;
     float4 fade:TEXCOORD1;
   };
   float2 AtlasUV(float2 uv,float index)
   {
     return (uv+float2(fmod(index,4),floor(index*.25)))*float2(.25,.5);
   }
   V Vert(float3 p:POSITION,float3 uv:TEXCOORD0,float4 offset:TEXCOORD1)
   {
     V o;
     float3 anchor=TransformObjectToWorld(p);
     float3 view=_WorldSpaceCameraPos-anchor;
     float d=length(view);
     float3 up=TransformObjectToWorldDir(float3(0,1,0));
     float3 right=normalize(cross(view,up)+float3(.0001,0,0));
     float3 vertical=normalize(lerp(up,normalize(cross(right,view)),saturate(dot(normalize(view),up))));
     float3 bearing=TransformWorldToObjectDir(-view);
     float angle=frac(uv.z-atan2(bearing.x,bearing.z)/6.2831853)*8;
     float index=floor(angle);
     o.uv=float4(AtlasUV(uv.xy,index),AtlasUV(uv.xy,fmod(index+1,8)));
     bool herb=offset.w<0;
     float farLimit=herb?-offset.w:6200;
     float weight=CardWeight(d,offset.z)*(1-smoothstep(herb?.66:.83,1,d/farLimit));
     // Never shrink a plant to change its representation.
     float3 world=anchor+right*offset.x+vertical*offset.y;
     o.pos=TransformWorldToHClip(world);
     if(weight<=0)o.pos=float4(0,0,-2,1);
     o.fade=float4(weight,smoothstep(.04,.96,frac(angle)),
        lerp(smoothstep(300,8200,d),smoothstep(1600,34000,d),_Survey),d);
     return o;
   }
   half4 Frag(V i):SV_Target
   {
     clip(i.fade.x-PlantNoise(i.pos.xy)-.00001);
     half4 a=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv.xy);
     half4 b=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv.zw);
     float t=i.fade.y;
     float coverage=lerp(a.a,b.a,t);
     float edge=PlantNoise(i.pos.yx+float2(31,7));
     clip(coverage-(.34+.12*(edge-.5)));
     // Daylight is baked once. Resolve premultiplied colour after filtering
     // across both mip levels and view angles to keep leaf edges bright.
     half3 col=lerp(a.rgb,b.rgb,t)/max(.01,coverage);
     return half4(lerp(col,float3(.72,.89,.91),i.fade.z),1);
   }
   ENDHLSL
  }
 }
}
