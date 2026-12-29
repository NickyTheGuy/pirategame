Shader "PirateGame/WatchCloth"
{
    Properties
    {
        [MainTexture] _BaseMap("Fabric",2D)="white"{}
        [MainColor] _BaseColor("Colour",Color)=(1,1,1,1)
        [Normal] _BumpMap("Fold normals",2D)="bump"{}
        _BumpScale("Folds",Float)=1
        _MetallicGlossMap("Fittings",2D)="white"{}
        _Metallic("Metallic",Float)=0
        _Smoothness("Smoothness",Range(0,1))=.25
        _OcclusionMap("Occlusion",2D)="white"{}
        _OcclusionStrength("Occlusion strength",Float)=1
        [HideInInspector] _Cull("Cull",Float)=0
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
            Name "Watch"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment Paint
            #pragma multi_compile_local _ _NAVAL_WOOL _CREW_LINEN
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
            #if defined(_NAVAL_WOOL) || defined(_CREW_LINEN)
                #define _NORMALMAP 1
                #define _METALLICSPECGLOSSMAP 1
            #endif
            #if defined(_CREW_LINEN)
                #define _OCCLUSIONMAP 1
            #endif
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            #include "../../Resources/Volley.hlsl"

            // Leave authored normals, skin, uniform colours and metal masks
            // intact. Add close weave, side-light and reflected deck light.
            void Paint(Varyings i, out half4 colour : SV_Target0)
            {
                LitPassFragment(i,colour);
                float3 toEye=GetCameraPositionWS()-i.positionWS;
                half close=saturate(1-dot(toEye,toEye)/189);
                half3 n=normalize(i.normalWS);
                half3 v=normalize(toEye);
                half3 light=_MainLightPosition.xyz;
                half facing=abs(dot(n,v));
                half wrap=saturate(.33h+.67h*dot(n,light));
                half rim=(1-facing)*(1-facing);
                half3 c=colour.rgb;
                half value=dot(c,half3(.238,.676,.086));
                half3 bounce=lerp(half3(.079,.034,.013),half3(.012,.041,.072),saturate(n.y+.61h));
                #if defined(_NAVAL_WOOL) || defined(_CREW_LINEN)
                    // Independent warp and weft fall away as their threads
                    // become smaller than a pixel.
                    float2 p=i.uv*float2(1841,2213);
                    float2 mask=saturate(1-fwidth(p)*2.2);
                    float2 threads=sin(p*6.283185+sin(p.yx*.45)*.7)*mask;
                    half nap=1+.058h*threads.x+.049h*threads.y;
                    c=lerp(value.xxx,c,1.065h)*nap;
                    c+=rim*wrap*(.22h*c+half3(.038,.026,.014));
                    c+=bounce*(.13h+.58h*c);
                #else
                    // A little light passes through the thin side of an
                    // ear, nose or cheek. Keep the shadow side legible.
                    half along=saturate(-dot(v,light));
                    half scatter=along*rim*saturate(.65h+.46h*dot(n,light));
                    c+=scatter*(c+.05h)*half3(.64,.19,.086);
                    c+=bounce*(.13h+.67h*c);
                    c+=rim*wrap*half3(.041,.036,.027);
                #endif
                colour.rgb=lerp(colour.rgb,max(0,c),close);
                half veil=1-PowderSun(i.positionWS);
                colour.rgb*=1-veil*(.13h+.63h*saturate(dot(n,light)));
                colour.rgb+=DeckSpill(i.positionWS,n,colour.rgb);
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
