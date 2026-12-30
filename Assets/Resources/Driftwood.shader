Shader "PirateGame/Driftwood"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Off
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "LocalLift.hlsl"
        float4 _Patch;
        float4x4 _DriftFrame;
        // Alpha is the hull-free board number. Timber is rigid between
        // two water samples, while cloth and hemp use their own height.
        float4 _Floats[176];
        float Flotation(float2 p,uint id)
        {
            if(id==255)return LocalLift(.5+(p-_Patch.xy)*_Patch.z);
            float4 plank=_Floats[min(175u,id-1u)];
            float2 mid=.5+(plank.xy-_Patch.xy)*_Patch.z;
            float2 reach=plank.zw*_Patch.z;
            float s=dot(p-plank.xy,plank.zw)/max(.0001,dot(plank.zw,plank.zw));
            return lerp(LocalLift(mid-reach),LocalLift(mid+reach),.5+.5*clamp(s,-1.22,1.22));
        }
        struct Fragment { float4 clip : SV_POSITION; float3 world:TEXCOORD0; float2 tex:TEXCOORD1; half3 dye:COLOR; };
        Fragment Place(float3 p:POSITION, float2 uv:TEXCOORD0, half4 col:COLOR)
        {
            Fragment f;
            f.world=TransformObjectToWorld(p);
            uint id=(uint)round(col.a*255);
            if(id>0 && _Patch.z>0)
            {
                float2 sea=mul(_DriftFrame,float4(f.world,1)).xz;
                f.world+=_DriftFrame[1].xyz*Flotation(sea,id);
            }
            f.clip=TransformWorldToHClip(f.world);
            f.dye=col.rgb;
            f.tex=uv;
            return f;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Place
            #pragma fragment Shade
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Volley.hlsl"
            TEXTURE2D(_Brightwork);
            SAMPLER(sampler_Brightwork);
            half4 Shade(Fragment f) : SV_Target
            {
                float3 n=normalize(cross(ddy(f.world),ddx(f.world)));
                if(dot(n,_WorldSpaceCameraPos-f.world)<0) n=-n;
                Light sun=GetMainLight(TransformWorldToShadowCoord(f.world));
                sun.shadowAttenuation*=PowderSun(f.world);
                half3 dye=f.dye;
                #ifndef UNITY_COLORSPACE_GAMMA
                    dye=SRGBToLinear(dye);
                #endif
                half4 grain=SAMPLE_TEXTURE2D(_Brightwork,sampler_Brightwork,f.tex*float2(.38,.19));
                half end=smoothstep(.29,.48,abs(f.tex.x-.5)+.18*(grain.g-.5));
                dye=lerp(dye,half3(.82,.422,.151),end*.72);
                dye*=.67+.65*grain.x;
                half3 c=dye*(half3(.24,.31,.41)+sun.color*sun.shadowAttenuation*saturate(dot(n,sun.direction)));
                return half4(c+DeckSpill(f.world,n,dye),1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            Offset 1, 2
            HLSLPROGRAM
            #pragma vertex Place
            #pragma fragment Depth
            half4 Depth(Fragment f):SV_Target {return 0;}
            ENDHLSL
        }
    }
}
