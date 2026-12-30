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
            float lift=0;
            if(id==255)
                lift=LocalLift(.5+(p-_Patch.xy)*_Patch.z);
            else
            {
                float4 plank=_Floats[min(175u,id-1u)];
                float2 mid=.5+(plank.xy-_Patch.xy)*_Patch.z;
                float2 reach=plank.zw*_Patch.z;
                float s=dot(p-plank.xy,plank.zw)/max(.0001,dot(plank.zw,plank.zw));
                lift=lerp(LocalLift(mid-reach),LocalLift(mid+reach),.5+.5*clamp(s,-1.22,1.22));
            }
            return lift;
        }
        struct Fragment { float4 clip : SV_POSITION; float3 world:TEXCOORD0; float2 tex:TEXCOORD1; half3 dye:COLOR; half wet:TEXCOORD2; };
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
            f.wet=id>0 && _Patch.z>0 ? 1 : 0;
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
            #include "Assets/Shipwright/Resources/Daylight.hlsl"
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
                float3 eye=normalize(_WorldSpaceCameraPos-f.world);
                // The same linen and seam spacing as the sail. Water
                // darkens the weave and settles into its low folds.
                if(f.tex.x>1.5)
                {
                    float2 panel=f.tex-float2(2,0);
                    half4 cloth=SAMPLE_TEXTURE2D(_Brightwork,sampler_Brightwork,panel*float2(3,5));
                    float damp=saturate(.35+.9*panel.y+.73*(cloth.g-.5));
                    half3 tint=dye*lerp(half3(.79,.73,.65),half3(.33,.38,.38),damp);
                    half3 linen=LitCanvas(tint,n,eye,sun,panel);
                    half wetGlint=pow(saturate(dot(reflect(-eye,n),sun.direction)),54);
                    linen+=half3(.072,.135,.16)*damp*pow(1-saturate(dot(n,eye)),3);
                    linen+=sun.color*sun.shadowAttenuation*(.11*wetGlint*damp);
                    return half4(linen+DeckSpill(f.world,n,tint),1);
                }
                half4 grain=SAMPLE_TEXTURE2D(_Brightwork,sampler_Brightwork,f.tex*float2(.38,.19));
                half end=smoothstep(.29,.48,abs(f.tex.x-.5)+.18*(grain.g-.5));
                dye=lerp(dye,half3(.82,.422,.151),end*.72);
                dye*=.67+.65*grain.x;
                half3 c=dye*(half3(.24,.31,.41)+sun.color*sun.shadowAttenuation*saturate(dot(n,sun.direction)));
                if(f.wet>.5)
                {
                    half shine=pow(saturate(dot(reflect(-eye,n),sun.direction)),37);
                    c*=half3(.59,.62,.66);
                    c+=sun.color*sun.shadowAttenuation*shine*(.034+.14*grain.g);
                    c+=half3(.031,.085,.099)*pow(1-saturate(dot(n,eye)),3);
                }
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
