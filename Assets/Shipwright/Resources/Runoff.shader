Shader "PirateGame/Runoff"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-60" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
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

            struct Stream
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float4 flow : TEXCOORD2;
            };

            Stream Vert(float3 pos:POSITION, float3 normal:NORMAL, float4 flow:TEXCOORD0)
            {
                Stream o;
                o.world=TransformObjectToWorld(pos);
                o.clipPos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal);
                o.flow=flow;
                return o;
            }

            half4 Frag(Stream s) : SV_Target
            {
                // Radial coordinates close over the seam. The clock at each
                // ring is the time that parcel left the plank, in seconds.
                float2 radial=s.flow.xz;
                float advect=s.flow.y;
                float2 q=radial*float2(.37,.31)+float2(advect*.105,-advect*.71);
                half a=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,q).g;
                half b=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,
                    radial.yx*float2(1.43,.74)+float2(advect*.23,advect*1.67)).g;
                half c=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,
                    radial*float2(2.3,1.52)+float2(.88*advect,4.1*advect)).g;
                half3 n=SafeNormalize(s.normal+half3(.67*(a-.17),.61*(c-.19),.83*(b-.2)));
                half3 view=GetWorldSpaceNormalizeViewDir(s.world);
                half fresnel=Pow4(1-saturate(dot(n,view)));
                half3 r=reflect(-view,n);

                // Warm light from the beams, narrow daylight from the hatch.
                // Keep the centre clear without copying the camera colour.
                half glint=smoothstep(.41,.96,r.y+.24*(c-b));
                half streak=smoothstep(.56,.94,.9*a+.68*b+.43*c);
                half air=saturate(-s.flow.w);
                half bubbles=saturate(air+(.28+.53*saturate(s.flow.w))*streak);
                half3 water=lerp(half3(.024,.098,.104),half3(.132,.32,.328),saturate(.78*b+.62*c));
                half3 reflected=lerp(half3(.086,.117,.112),half3(.41,.683,.771),glint);
                water=lerp(water,reflected,saturate(.85*fresnel+.38*glint));
                water=lerp(water,half3(.371,.628,.666),bubbles);
                half alpha=saturate(.243+.34*a+.24*b+.43*glint+.48*fresnel+.73*bubbles);
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS=s.world;
                    inputData.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(s.clipPos);
                    uint lightCount=GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light lamp=GetAdditionalLight(lightIndex,s.world);
                        half spec=pow(saturate(dot(r,lamp.direction)),96);
                        half3 light=lamp.color*min(lamp.distanceAttenuation,2.0);
                        water+=light*(.14*water*saturate(dot(n,lamp.direction))+.71*spec);
                    LIGHT_LOOP_END
                #endif
                return half4(water,alpha);
            }
            ENDHLSL
        }
    }
}
