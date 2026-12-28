Shader "PirateGame/Warships"
{
    Properties
    {
        _Cloth ("Cloth and timber", 2DArray) = "" {}
        _Distant ("Weld distant fittings", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Off
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _Distant;
            float4 _MainCloth, _ForeCloth;
            float4 _MainCuts[4], _ForeCuts[4];
        CBUFFER_END
        struct Vertex { float3 p : POSITION; half4 tint : COLOR; float2 uv : TEXCOORD0; };
        struct Frag {
            float4 p : SV_POSITION;
            float3 world : TEXCOORD0;
            float3 uv : TEXCOORD1;
            half3 tint : COLOR;
        };
        Frag Transform(Vertex v)
        {
            Frag f;
            float3 local = lerp(v.p, round(v.p * 4) * .25, _Distant);
            f.world = TransformObjectToWorld(local);
            f.p = TransformWorldToHClip(f.world);
            f.uv = float3(v.uv, round(v.tint.a * 255) - 1);
            f.tint = v.tint.rgb;
            return f;
        }
        half4 Cloth(Frag f)
        {
            if(f.uv.z<63) return 1;
            bool fore=f.uv.z>=127;
            half4 tint=fore ? _ForeCloth : _MainCloth;
            clip(tint.a-.5);
            [unroll] for(int i=0;i<4;i++)
            {
                float4 cut=fore ? _ForeCuts[i] : _MainCuts[i];
                float3 d=TransformWorldToObject(f.world)-cut.xyz;
                clip(dot(d,d)-cut.w);
            }
            return tint;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Transform
            #pragma fragment Paint
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D_ARRAY(_Cloth);
            SAMPLER(sampler_Cloth);
            half4 Paint(Frag f) : SV_Target
            {
                float3 n = normalize(cross(ddy(f.world), ddx(f.world)));
                float3 eye = _WorldSpaceCameraPos - f.world;
                n *= dot(eye,n)<0 ? -1 : 1;
                half3 pigment = f.tint;
                #ifndef UNITY_COLORSPACE_GAMMA
                pigment = SRGBToLinear(pigment);
                #endif
                half3 grain = SAMPLE_TEXTURE2D_ARRAY(_Cloth,sampler_Cloth,f.uv.xy,max(fmod(f.uv.z+1,64)-1,0)).rgb;
                pigment *= Cloth(f).rgb;
                if (f.uv.z >= 0) pigment *= grain;
                Light sun = GetMainLight(TransformWorldToShadowCoord(f.world));
                half3 sky = half3(.35,.39,.44) * (.87 + .32 * n.y);
                half3 direct = sun.color * (.48 * saturate(dot(n,sun.direction)) * sun.shadowAttenuation);
                half3 color = pigment * (sky + direct);
                half haze = .43 * smoothstep(85,740,length(eye));
                return half4(lerp(color,half3(.50,.67,.76),haze),1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            Offset 1, 2
            HLSLPROGRAM
            #pragma vertex Transform
            #pragma fragment Depth
            half4 Depth(Frag f) : SV_Target { return Cloth(f); }
            ENDHLSL
        }
    }
}
