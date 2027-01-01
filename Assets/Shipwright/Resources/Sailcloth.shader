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
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "SailMotion.hlsl"
        float4 _CanvasWind;
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            float4 _Belly;
            float _Spread;
        CBUFFER_END

        float3 CanvasPoint(float3 vertex, float3 uv)
        {
            float3 p=TransformObjectToWorld(vertex);
            float2 inside=saturate(uv.xy*(1-uv.xy)*4);
            float pull=inside.x*inside.y;
            float phase=_CanvasWind.x*(1.64+1.3*_CanvasWind.y)+uv.y*5.1+.27*vertex.z;
            float wave=.083*sin(phase)+.029*sin(phase*2.47+uv.x*13.2);
            float fray=uv.z*sin(phase*3.67+uv.x*17+uv.y*10);
            float3 air=float3(_CanvasWind.z,0,_CanvasWind.w);
            if(_Spread>0)
            {
                p+=FillPanel(uv.xy,_Belly,_Spread,_CanvasWind.x*2.56+_Belly.z*4);
                fray*=_Spread;
            }
            else p+=pull*(.36+_CanvasWind.y)*wave*(.73*air+float3(.15,0,.65));
            p+=saturate(3*pull)*fray*(.086*air+float3(.043,-.039,.051));
            return p;
        }

        float4 Outline(float3 vertex:POSITION,float3 uv:TEXCOORD0):SV_POSITION
        {
            return TransformWorldToHClip(CanvasPoint(vertex,uv));
        }
        half4 Depth():SV_Target {return 0;}
        ENDHLSL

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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Daylight.hlsl"
            #include "Sailmaker.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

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
                o.world = CanvasPoint(vertex,uv);
                o.normal = TransformObjectToWorldNormal(normal);
                o.uv = uv;
                o.clip = TransformWorldToHClip(o.world);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 grain = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv.xy).rgb;
                half3 pigment = CanvasDye(grain,_BaseColor.rgb,_Spread>0);
                half fibre = sin(451*i.uv.y+6.1*i.uv.x)*sin(682*i.uv.x);
                pigment *= 1 - half3(.68h,.81h,.90h)*i.uv.z;
                pigment += half3(.125h,.079h,.025h)*saturate(1.8h*fibre-.17h)*i.uv.z;
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                sun.shadowAttenuation*=PowderSun(i.world);
                float3 eye = _WorldSpaceCameraPos - i.world;
                float3 n = normalize(i.normal);
                float3 facing=cross(ddy(i.world),ddx(i.world));
                facing*=rsqrt(max(dot(facing,facing),1e-14));
                n=normalize(lerp(n,dot(n,facing)<0 ? -facing : facing,.36+.54*i.uv.z));
                Sailmaker(i.uv.xy,_BaseColor.rgb,i.world,pigment,n);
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
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            Offset 1, 2
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex Outline
            #pragma fragment Depth
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Outline
            #pragma fragment Depth
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/MotionVectors"
    }
}
