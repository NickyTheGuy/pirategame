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
        #include "../FleetRig.hlsl"
        struct Vertex { float3 p : POSITION; half4 tint : COLOR; float2 uv : TEXCOORD0; float4 tag : TEXCOORD1; };
        struct Frag {
            float4 p : SV_POSITION;
            float3 world : TEXCOORD0;
            float3 uv : TEXCOORD1;
            half4 tint : COLOR;
            float3 rest : TEXCOORD3;
            half3 curve : TEXCOORD4;
        };
        Frag Transform(Vertex v)
        {
            Frag f;
            f.rest=v.p;
            f.curve=CarvedDirection(v.tag);
            // Static strands carry a spare green byte. Animated canvas
            // and ensigns have their own high part numbers.
            float weld = (v.tag.y>.5 || v.tag.x>.58) ? 0 : _Distant;
            float layer=round(v.tint.a * 255) - 1;
            float3 local = RigVertex(lerp(v.p, round(v.p * 4) * .25, weld),v.tag,v.uv,layer);
            f.world = TransformObjectToWorld(local);
            f.p = TransformWorldToHClip(f.world);
            f.uv = float3(v.uv,layer);
            float part=round(v.tag.x*255);
            // Encode the barrel group without a further interpolator.
            if(part>0 && part<=100 && round(v.tag.y*255)==1) part+=.25;
            f.tint = half4(v.tint.rgb,part);
            return f;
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
            #define FLEET_CANVAS
            #include "../Daylight.hlsl"
            #include "../Sailmaker.hlsl"
            TEXTURE2D_ARRAY(_Cloth);
            SAMPLER(sampler_Cloth);
            half4 Paint(Frag f) : SV_Target
            {
                float3 n = TimberNormal(f.world,f.curve);
                float3 eye = _WorldSpaceCameraPos - f.world;
                n *= dot(eye,n)<0 ? -1 : 1;
                half3 pigment = f.tint.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                pigment = SRGBToLinear(pigment);
                #endif
                half3 grain = SAMPLE_TEXTURE2D_ARRAY(_Cloth,sampler_Cloth,f.uv.xy,max(fmod(f.uv.z+1,64)-1,0)).rgb;
                if (f.uv.z >= 0) pigment *= grain;
                FleetCanvas(pigment,f.uv,f.rest,f.tint.a);
                bool stump=abs(f.tint.a-147)<.5;
                if(!stump) MastSplit(pigment,f.rest);
                UNITY_BRANCH if (_StrikeCount>0 && f.tint.a<.5 && f.uv.z<63 && f.rest.y<_HullPlan.z+8)
                    pigment = StrikeWood(pigment,f.rest,true);
                UNITY_BRANCH if (f.tint.a>=1 && f.tint.a<101 && frac(f.tint.a)>.125 && frac(f.tint.a)<.375 && dot(eye,eye)<36*36)
                    TurnedIron(f.world,(int)f.tint.a-1,n,pigment);
                UNITY_BRANCH if(f.uv.z>=63 && _Distant<.5)
                    Sailmaker(f.uv.xy,f.uv.z>=127 ? _ForeCloth.rgb : _MainCloth.rgb,f.world,pigment,n);
                Light sun = GetMainLight(TransformWorldToShadowCoord(f.world));
                return half4(FleetDaylight(pigment,f.uv.z,f.uv.xy,f.rest,n,eye,sun,_HullPlan,stump ? 0 : f.tint.a),1);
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
            half4 Depth(Frag f) : SV_Target
            {
                UNITY_BRANCH if (_StrikeCount>0 && f.tint.a<.5 && f.uv.z<63 && f.rest.y<_HullPlan.z+8)
                    StrikeWood(1,f.rest,false);
                return RigCloth(f.uv.z,f.rest,f.uv.xy,f.tint.a);
            }
            ENDHLSL
        }
    }
}
