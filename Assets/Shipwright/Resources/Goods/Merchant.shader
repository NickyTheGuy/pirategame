Shader "Pirate Game/Merchant"
{
    Properties
    {
        [MainTexture] _BaseMap("Goods atlas", 2D) = "white" {}
        [HideInInspector] _BottleLip("Bottle lip", Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            float4 _BottleLip;

            // UV sets carry the studio finish and per-face dyes from GoodsModels.
            struct Input
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float2 finish : TEXCOORD1;
                float2 rg : TEXCOORD2;
                float2 blueGem : TEXCOORD3;
            };
            struct Surface
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
                float4 atlasFinish : TEXCOORD1;
                float4 tintGem : TEXCOORD2;
                float3 studioPos : TEXCOORD3;
            };
            Surface Vert(Input v)
            {
                Surface s;
                s.position=TransformObjectToHClip(v.vertex.xyz);
                s.normal=TransformObjectToWorldNormal(v.normal);
                s.studioPos=TransformObjectToWorld(v.vertex.xyz);
                s.atlasFinish=float4(v.uv,v.finish);
                s.tintGem=float4(v.rg,v.blueGem);
                return s;
            }

            // The cut stones show their pavilion through the polished crown.
            // Render the actual rear facets first, then lay the reflections over them.
            half4 Pavilion(Surface s) : SV_Target
            {
                float3 n=normalize(s.normal);
                float3 r=reflect(float3(0,0,1),n);
                float fire=saturate(dot(r,normalize(float3(.45,-.84,.22))));
                float sparkle=pow(saturate(dot(r,normalize(float3(-.38,.46,.5)))),9);
                float3 tint=pow(saturate(s.tintGem.rgb),1.28);
                return half4(tint*(.09+fire*fire*1.5+sparkle*.88)+.23*pow(sparkle,3),1);
            }

            half4 Frag(Surface s) : SV_Target
            {
                // Only the in-hand bottle supplies a world plane at the rim.
                clip(-dot(_BottleLip,float4(s.studioPos,1)));
                float3 albedo=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,s.atlasFinish.xy).rgb*s.tintGem.rgb;
                float roughness=s.atlasFinish.z, metal=s.atlasFinish.w;

                // Fixed inspection lights. The preview camera always looks down +Z.
                float3 n=normalize(s.normal);
                float3 r=reflect(float3(0,0,1),n);
                float3 key=normalize(float3(-.72,.94,-.76));
                float3 edge=normalize(float3(.65,.7,.37));
                float3 light=.27+.15*n.y+1.04*saturate(dot(n,key))*float3(1,.91,.8)
                    +.49*saturate(dot(n,edge))*float3(.67,.84,1);
                float3 color=albedo*light;
                float glint=pow(saturate(dot(r,key)),2.2/max(.01,roughness*roughness));
                float rim=pow(saturate(dot(r,edge)),13);
                float reflection=(1-smoothstep(.03,.09+roughness*.3,abs(r.x+.55)))*saturate(.66-r.z);
                float3 spec=lerp(.045,albedo,metal);
                color+=spec*(1-roughness)*(glint*6+rim*3+reflection*1.26);
                color+=pow(saturate(1+n.z),4)*(.19+.16*n.y)*(1-roughness);

                // Light scattered by adjacent sugar crystals fills their dark faces.
                if(s.tintGem.a<0) color=lerp(albedo,color,.43);
                if(s.tintGem.a>.5)
                {
                    // Long studio lights sweep across the facets as the stone turns.
                    float3 ray=normalize(r+.16*s.studioPos);
                    float softbox=(1-smoothstep(.08,.18,abs(ray.x+.7*ray.y+.46))) * saturate(-ray.z*3+.3);
                    float flash=pow(saturate(dot(ray,normalize(float3(.76,.5,.03)))),9);
                    float shine=saturate(softbox*.9+flash*.86+glint+rim*.3);
                    float3 crystal=pow(saturate(albedo),1.26);
                    color=crystal*(.23+.48*ray.y+.37*ray.x+.56*abs(ray.x)+.24*s.studioPos.y);
                    color=lerp(max(color,0),.9+.28*crystal,shine);
                    return half4(color,saturate(.48+.48*shine+.13*s.studioPos.y));
                }
                return half4(color,1);
            }
        ENDHLSL
        Pass
        {
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
        Pass
        {
            Cull Front
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Pavilion
            ENDHLSL
        }
    }
}
