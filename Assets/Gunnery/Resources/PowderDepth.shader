Shader "Hidden/PirateGame/Powder depth"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One One
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Place
            #pragma fragment Density
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Cloud { float4 centre, span, layers; };
            StructuredBuffer<Cloud> _Rolls;
            TEXTURE2D_ARRAY(_GunSmoke);
            SAMPLER(sampler_GunSmoke);
            struct Output { float4 clip:SV_POSITION; float3 uv:TEXCOORD0; half4 depth:TEXCOORD1; };

            Output Place(uint corner:SV_VertexID,uint index:SV_InstanceID)
            {
                Cloud puff=_Rolls[index];
                float2 uv=float2(corner==1 || corner==2 || corner==4,
                    corner==2 || corner==4 || corner==5);
                float2 p=2*uv-1;
                float2 centre=puff.centre.xy+p.x*puff.span.xy+p.y*puff.span.zw;
                Output o;
                o.clip=float4(centre*2-1,.5,1);
                #if UNITY_UV_STARTS_AT_TOP
                    o.clip.y=-o.clip.y;
                #endif
                o.uv=float3(uv,puff.centre.z);
                o.depth=puff.layers;
                return o;
            }

            half4 Density(Output i):SV_Target
            {
                half mass=SAMPLE_TEXTURE2D_ARRAY(_GunSmoke,sampler_GunSmoke,i.uv.xy,i.uv.z).a;
                return i.depth*mass;
            }
            ENDHLSL
        }
    }
}
