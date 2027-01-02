Shader "PirateGame/FracturedOak"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Off
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        struct Fragment
        {
            float4 clip : SV_POSITION;
            float3 world : TEXCOORD0;
            float3 wood : TEXCOORD1;
            half4 tint : COLOR;
        };
        Fragment Place(float3 p:POSITION, float3 wood:TEXCOORD0, half4 col:COLOR)
        {
            Fragment f;
            f.world=TransformObjectToWorld(p);
            f.clip=TransformWorldToHClip(f.world);
            f.wood=wood;
            f.tint=col;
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
            #include "Daylight.hlsl"

            half4 Shade(Fragment f) : SV_Target
            {
                float3 eye=normalize(_WorldSpaceCameraPos-f.world);
                float3 n=normalize(cross(ddy(f.world),ddx(f.world)));
                if(dot(n,eye)<0) n=-n;
                float3 p=f.wood;
                float3 facet=abs(normalize(cross(ddy(p),ddx(p))));
                float detail=max(length(ddx(p)),length(ddy(p)));
                // Project down both sides of a fibre and blend on the diagonal.
                // The same growth rings meet those fibres on the broken ends.
                float2 shift=.017*sin(7*p.y+float2(3,5))+.004*sin(24*p.y+float2(6,1));
                float2 offset=p.xz+shift;
                half4 a=TimberFibre(float2(p.y*.83,offset.x*4.2),float2(.11,.27),detail);
                half4 b=TimberFibre(float2(p.y*.83,offset.y*4.2),float2(.43,.64),detail);
                half4 fibre=lerp(a,b,smoothstep(-.45,.45,facet.x-facet.z));
                float radius=length(offset*float2(.97,1.04)+float2(.025,-.013));
                float ring=radius*69+.13*sin(57*p.x+24*p.z)+.075*fibre.g;
                float latewood=pow(saturate(.5+.5*cos(6.283185*ring)),4);
                float ridge=(1-smoothstep(.15,.75,fwidth(ring)))*(.19-latewood);
                float cut=smoothstep(.24,.93,facet.y);
                float tooth=dot(offset,float2(891,733))+3*fibre.r;
                float veins=sin(tooth)*(1-smoothstep(1.1,3.14,fwidth(tooth)));
                float relief=(1-f.tint.a)*(.94*fibre.r+.48*fibre.g+
                    lerp(.14,.52,cut)*ridge+.14*veins*(1-cut));
                half3 dye=f.tint.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                    dye=SRGBToLinear(dye);
                #endif
                dye*=clamp(1+relief,.48,1.6);
                float3 across=TransformObjectToWorldDir(float3(.68,0,.73));
                n=normalize(n+across*(1-f.tint.a)*(.46*fibre.b+.07*veins));
                Light sun=GetMainLight(TransformWorldToShadowCoord(f.world));
                sun.shadowAttenuation*=PowderSun(f.world);
                half3 sky=half3(.40,.39,.39)+.08*n.y;
                half3 light=sky+sun.color*sun.shadowAttenuation*saturate(dot(n,sun.direction));
                return half4(dye*light+DeckSpill(f.world,n,dye),1);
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
            half4 Depth(Fragment f):SV_Target { return 0; }
            ENDHLSL
        }
    }
}
