Shader "PirateGame/CrewWear"
{
    Properties
    {
        [HideInInspector] _Worn("Trial garments",Vector)=(0,0,0,0)
        [HideInInspector] _Lids("Closed eyelids",Range(0,1))=0
        [HideInInspector] _HandSkin("Player skin",2D)="white"{}
        [HideInInspector] _MatchHands("Use player skin",Float)=0
        [HideInInspector] _SleeveUV("Sleeve cloth",Vector)=(0,0,0,0)
        [HideInInspector] _CuffUV("Turnback",Vector)=(0,0,0,0)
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

            #include "TrialCloth.hlsl"
            #include "../HandSkin.hlsl"
            #include "../../Resources/Volley.hlsl"
            // Keep the same URP surface, lights and shadowing. The contact
            // term comes with the skinned vertices, with no extra texture.
            float4 _SleeveUV, _CuffUV;
            void CrewVertex(Attributes vertex, half4 shade : COLOR, half4 region : TEXCOORD3,
                            out Varyings data, out half contact : TEXCOORD8, out half4 cloth : TEXCOORD9)
            {
                data=LitPassVertex(vertex);
                if(_SleeveUV.z>0)
                {
                    float4 swatch=frac(data.uv.x)>.75 ? _CuffUV : _SleeveUV;
                    data.uv=swatch.xy+frac(data.uv*4)*swatch.zw;
                }
                cloth=region;
                contact=lerp(shade.r,1.0h,saturate((data.positionCS.w-12.0h)*.08h));
            }

            float _Lids;
            float _MatchHands;
            void CrewFragment(Varyings data, half contact : TEXCOORD8, half4 cloth : TEXCOORD9, out half4 colour : SV_Target0)
            {
                // The nine portraits share the same eye line on the 3x3
                // skin atlas. Fold the skin above each eye down to a curved
                // lash line, leaving brows, sockets and spectacles in place.
                if (_Lids>0)
                {
                    float2 pixel=(frac(data.uv*3)-float2(.5,.706))*682.67;
                    float x=(abs(pixel.x)-91)/52;
                    float lid=-11+7*x*x;
                    float edge=lerp(21,lid,_Lids);
                    float mask=(1-smoothstep(.8,1.08,abs(x))) *
                        (1-smoothstep(14,24,pixel.y)) * smoothstep(edge-4,edge+2,pixel.y);
                    data.uv.y+=mask*(23-pixel.y)*.00041;
                    float seam=(1-smoothstep(1,4,abs(pixel.y-edge)))*(1-smoothstep(.72,1,abs(x)));
                    contact*=1-.78*seam*_Lids;
                }
                LitPassFragment(data,colour);
                if(_MatchHands>0)
                {
                    half3 detail=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,data.uv).rgb;
                    colour.rgb*=HandAlbedo(detail)/max(.015h,detail*_BaseColor.rgb);
                }
                colour.rgb=TrialColour(colour.rgb,cloth)*contact;
                colour.rgb+=DeckSpill(data.positionWS,normalize(data.normalWS),colour.rgb);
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
