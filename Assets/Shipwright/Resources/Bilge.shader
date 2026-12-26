Shader "PirateGame/Bilge"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Ripples);
            SAMPLER(sampler_Ripples);
            CBUFFER_START(UnityPerMaterial)
                float4 _Water; // mean level, amplitude, animation clock, surface drift
            CBUFFER_END

            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float wall : TEXCOORD2;
            };

            // Same cross section as HoldWater.HalfBeam and StationAt. Land inside the
            // 105 mm planks and 124 mm end caps, even on the high side of a ripple.
            float2 Section(float3 grid, float2 loft, float height, out float width)
            {
                float depth = saturate(-height * grid.y);
                width = max(0, loft.x * (1 - .97 * pow(depth, 3.15)) + .06 * sin(PI * depth) - .0525);
                float z = grid.z + loft.y * pow(depth, 1.7);
                if (grid.z <= -10.5) z += .05;
                if (grid.z >= 8.5) z -= .05;
                return float2(grid.x * width, z);
            }

            Varyings Vert(float3 grid : POSITION, float2 loft : TEXCOORD0)
            {
                float width;
                float2 xz = Section(grid, loft, _Water.x, width);
                float2 phase = float2(dot(xz, float2(3.2,2)), dot(xz, float2(2.6,-4))) + _Water.z * float2(2,3);
                float2 s, c;
                sincos(phase, s, c);
                float height = _Water.x + _Water.y * (.61*s.x + .39*c.y);
                float2 slope = _Water.y * (.61*c.x*float2(3.2,2) - .39*s.y*float2(2.6,-4));
                xz = Section(grid, loft, height, width);
                Varyings o;
                o.world = TransformObjectToWorld(float3(xz.x, height, xz.y));
                o.clipPos = TransformWorldToHClip(o.world);
                o.normal = float3(-slope.x, 1, -slope.y);
                o.wall = width - abs(xz.x);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.world.xz;
                float2 drift = float2(_Water.z * .035, _Water.w);
                half3 a = SAMPLE_TEXTURE2D(_Ripples, sampler_Ripples, p * .31 + drift).rgb;
                half3 b = SAMPLE_TEXTURE2D(_Ripples, sampler_Ripples, p.yx * float2(.49,-.43) - drift.yx).rgb;
                half3 n = normalize(input.normal + float3(a.g-.2, 0, b.g-.2)*.25);
                half3 view = GetWorldSpaceNormalizeViewDir(input.world);
                half fresnel = Pow4(1 - saturate(dot(view,n)));
                half3 water = half3(.006,.049,.081) + .43*a + .18*b;
                water *= 1 + 1.4*n.x - .65*n.z;
                water = lerp(water, half3(.21,.41,.55), .81*fresnel);
                half edge = 1 - smoothstep(.04,.34,input.wall);
                water *= 1 - .46*edge;
                water += half3(.085,.21,.25)*edge*smoothstep(.28,.55,a.g+b.g*.4);
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.world;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.clipPos);
                    half3 reflection = reflect(-view,n);
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light lamp = GetAdditionalLight(lightIndex,input.world);
                        half sparkle = pow(saturate(dot(reflection, lamp.direction)), 158);
                        half3 light = lamp.color * min(lamp.distanceAttenuation, 2.0);
                        water += light * (.32*water*saturate(dot(n,lamp.direction)) + .74*sparkle);
                    LIGHT_LOOP_END
                #endif
                return half4(water,1);
            }
            ENDHLSL
        }
    }
}
