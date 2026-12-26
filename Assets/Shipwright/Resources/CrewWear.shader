Shader "PirateGame/CrewWear"
{
    Properties
    {
        [MainTexture] _BaseMap("Fabric",2D)="white"{}
        [MainColor] _BaseColor("Colour",Color)=(1,1,1,1)
        _Smoothness("Smoothness",Range(0,1))=.22
        [HideInInspector] _Metallic("Metallic",Float)=0
        [HideInInspector] _Cull("Cull",Float)=2
        [HideInInspector] _ZWrite("Write depth",Float)=1
        [HideInInspector] _AlphaToMask("Alpha coverage",Float)=0
        [HideInInspector] _Surface("Surface",Float)=0
        [HideInInspector] _Cutoff("Cutoff",Float)=.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Crew"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex CrewVertex
            #pragma fragment CrewFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _EXPOSURE
            #pragma multi_compile_fragment _FOG_ANALYTIC _FOG_VOLUMETRIC
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            // Keep the same URP surface, lights and shadowing. The contact
            // term comes with the skinned vertices, with no extra texture.
            void CrewVertex(Attributes vertex, half4 shade : COLOR,
                            out Varyings data, out half contact : TEXCOORD8)
            {
                data=LitPassVertex(vertex);
                contact=lerp(shade.r,1.0h,saturate((data.positionCS.w-12.0h)*.08h));
            }

            void CrewFragment(Varyings data, half contact : TEXCOORD8, out half4 colour : SV_Target0)
            {
                LitPassFragment(data,colour);
                colour.rgb*=contact;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
        UsePass "Universal Render Pipeline/Lit/MotionVectors"
    }
    Fallback "Universal Render Pipeline/Lit"
}
