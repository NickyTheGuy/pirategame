Shader "PirateGame/Sailcloth"
{
    Properties
    {
        [MainTexture] _BaseMap ("Canvas", 2D) = "white" {}
        [MainColor] _BaseColor ("Dye", Color) = (1,1,1,1)
        [HideInInspector] _Cull ("Cull", Float) = 2
        [HideInInspector] _ZWrite ("Depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Daylight.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END

            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 uv : TEXCOORD2;
            };

            Varyings Vert(float3 vertex : POSITION, float3 normal : NORMAL, float3 uv : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(vertex);
                o.normal = TransformObjectToWorldNormal(normal);
                o.uv = uv;
                o.clip = TransformWorldToHClip(o.world);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 pigment = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv.xy).rgb * _BaseColor.rgb;
                half fibre = sin(451*i.uv.y+6.1*i.uv.x)*sin(682*i.uv.x);
                pigment *= 1 - half3(.68h,.81h,.90h)*i.uv.z;
                pigment += half3(.125h,.079h,.025h)*saturate(1.8h*fibre-.17h)*i.uv.z;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                float3 eye = _WorldSpaceCameraPos - i.world;
                float3 n = normalize(i.normal);
                half3 colour = LitCanvas(pigment,n,normalize(eye),sun,i.uv.xy);
                // Keep local muzzle flashes on both faces of the linen.
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.world;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clip);
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light lamp = GetAdditionalLight(lightIndex,i.world);
                        half facing = dot(n,lamp.direction);
                        half diffuse = max(facing,-.40h*facing);
                        colour += pigment * lamp.color * (diffuse * lamp.distanceAttenuation * .318h);
                    LIGHT_LOOP_END
                #endif
                return half4(colour,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/MotionVectors"
    }
}
