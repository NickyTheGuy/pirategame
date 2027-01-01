Shader "PirateGame/Glazing"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 view : TEXCOORD0;
            };
            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(p);
                o.view = GetCameraPositionWS() - p;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // Faint green cast head-on, a stronger sky glint at glancing
                // angles. The sea, crew and room behind are already rendered.
                float3 n = normalize(cross(ddx(input.view), ddy(input.view)));
                half3 v = normalize(input.view);
                half edge = 1 - saturate(abs(dot(v,n)));
                half sky = saturate(reflect(-v,n).y * 1.7h + .42h);
                half3 tint = lerp(half3(.058,.174,.168),half3(.49,.77,.83),sky);
                return half4(tint,.085h + edge * edge * .30h);
            }
            ENDHLSL
        }
    }
}
