Shader "Windward/Title shore"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Leaf { float4 clip:SV_POSITION; half value:TEXCOORD0; };
            Leaf Vert(float3 p:POSITION, float4 tint:COLOR)
            {
                Leaf o;
                float breeze = sin(p.x*.48 + p.z*.36 + _Time.y*2.2);
                p.x += .21*breeze*tint.g;
                p.y += .17*sin(breeze + _Time.y*1.7)*tint.g;
                o.clip = TransformObjectToHClip(p);
                o.value = tint.r;
                return o;
            }
            half4 Frag(Leaf i):SV_Target { return half4(i.value.xxx,1); }
            ENDHLSL
        }
    }
}
