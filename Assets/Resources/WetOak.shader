Shader "PirateGame/Wet Oak"
{
    Properties
    {
        [MainTexture] _BaseMap ("Pigment", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        [Normal] _BumpMap ("Grain", 2D) = "bump" {}
        _BumpScale ("Relief", Float) = 1
        _Metallic ("Metallic", Float) = 0
        _Smoothness ("Polish", Float) = .265
        _SmoothnessTextureChannel ("Polish source", Float) = 0
        _Cull ("Cull", Float) = 2
        _AlphaToMask ("Alpha to coverage", Float) = 0
        _Cutoff ("Cutoff", Float) = .5
        _Blend ("Blend", Float) = 0
        _Surface ("Surface", Float) = 0
        _ZWrite ("Write Depth", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment Oak
            #pragma multi_compile_local _ _NORMALMAP
            #pragma multi_compile_local_fragment _ _DECK_TIMBER
            #pragma multi_compile_local_fragment _ _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "WetWood.hlsl"
            #include "PowderSun.hlsl"

            // Keep the original normal maps, light probes, sun and hold lanterns.
            // Only the weather deck has a single UV chart for the whole ship.
            half4 Oak(Varyings v) : SV_Target
            {
                float3 p=v.positionWS;
                float span=max(length(ddx(p)),length(ddy(p)));
                half tone=1;
                #if defined(_NORMALMAP) && defined(REQUIRES_WORLD_SPACE_TANGENT_INTERPOLATOR)
                if(_Metallic<.1h)
                {
                    float2 cut=v.uv*float2(1.71,1.43);
                    float2 origin=float2(.31,.14);
                    #if defined(_DECK_TIMBER) && defined(_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A)
                        // Match ShipFinishImporter.Weather including its staggered ends.
                        float2 board=float2(20*v.uv.y,6*(v.uv.x-.5));
                        float lane=floor(board.y/.205);
                        float3 stock=PlankStock(float2(lane,(board.x+lane*1.11)/4.08),19);
                        cut=board*float2(.47,1.38);
                        origin=stock.xy;
                        tone+=(stock.z-.5)*.13*(1-smoothstep(.014,.06,span));
                    #endif
                    half4 fibre=TimberFibre(cut,origin,span);
                    tone+=.41h*fibre.r+.16h*fibre.g;
                    half2 slope=fibre.ba*half2(.065,.104);
                    #if defined(_DECK_TIMBER) && defined(_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A)
                        slope=slope.yx;
                    #endif
                    half3 across=v.tangentWS.w*cross(v.normalWS,v.tangentWS.xyz);
                    v.normalWS=normalize(v.normalWS+v.tangentWS.xyz*slope.x+across*slope.y);
                }
                #endif
                half4 colour;
                LitPassFragment(v,colour);
                colour.rgb*=tone;
                #ifndef _DECK_TIMBER
                float3 eye=_WorldSpaceCameraPos-p;
                half light=GetMainLight(TransformWorldToShadowCoord(p)).shadowAttenuation;
                half sun=PowderSun(p);
                half3 n=normalize(v.normalWS);
                colour.rgb*=1-(1-sun)*light*(.12h+.64h*saturate(dot(n,_MainLightPosition.xyz)));
                colour.rgb=WetWood(colour.rgb,p,n,eye,span,light*sun);
                #endif
                return colour;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
