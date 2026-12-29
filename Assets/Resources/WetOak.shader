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

            // Keep the normal maps, sun, shadows and lanterns of the
            // original four imports. Only modify the final damp surface.
            half4 Oak(Varyings v) : SV_Target
            {
                half4 colour;
                LitPassFragment(v,colour);
                float3 p=v.positionWS;
                float3 eye=_WorldSpaceCameraPos-p;
                float span=max(length(ddx(p)),length(ddy(p)));
                half light=GetMainLight(TransformWorldToShadowCoord(p)).shadowAttenuation;
                half sun=PowderSun(p);
                half3 n=normalize(v.normalWS);
                colour.rgb*=1-(1-sun)*light*(.12h+.64h*saturate(dot(n,_MainLightPosition.xyz)));
                colour.rgb=WetWood(colour.rgb,p,n,eye,span,light*sun);
                return colour;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
