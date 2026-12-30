Shader "Windward/Grove"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D_ARRAY(_Canopy);
            SAMPLER(sampler_Canopy);
            float4 _CanvasWind;
            struct Varying
            {
                float4 clip:SV_POSITION;
                float3 uv:TEXCOORD0;
                half3 tint:COLOR;
                half3 fade:TEXCOORD1;
            };
            Varying Vert(float3 p:POSITION,float3 uv:TEXCOORD0,float4 tint:COLOR)
            {
                Varying o;
                float3 w=TransformObjectToWorld(p);
                float d=distance(_WorldSpaceCameraPos,w);
                // World wind expressed on the rotated chart. Frond tips
                // respond more quickly than a trunk or broadleaf crown.
                float phase=dot(p.xz,float2(.31,.27))+_CanvasWind.x*2.3;
                float movement=tint.w*(.036+.31*_CanvasWind.y)*(sin(phase)+.24*sin(phase*2.45));
                p.xz+=float2(.208*_CanvasWind.z-.978*_CanvasWind.w,.978*_CanvasWind.z+.208*_CanvasWind.w)*movement;
                o.clip=TransformObjectToHClip(p);
                o.uv=uv;
                o.tint=tint.rgb;
                float fog=.16*smoothstep(160,1460,d);
                o.fade=half3(lerp(fog,1,smoothstep(600,7300,d)),smoothstep(1600,3250,d),smoothstep(240,1140,d));
                return o;
            }
            half4 Frag(Varying i):SV_Target
            {
                half4 leaf=SAMPLE_TEXTURE2D_ARRAY(_Canopy,sampler_Canopy,i.uv.xy,round(i.uv.z));
                half atSea=lerp(.46h,.24h,i.fade.z);
                clip(leaf.a-lerp(atSea,1.01h,i.fade.y));
                half3 base=leaf.rgb/max(.14h,leaf.a);
                half3 c=base*base*i.tint*1.92h;
                c+=half3(.004,.009,.011)*i.tint;
                return half4(lerp(c,half3(.58,.828,.988),i.fade.x),1);
            }
            ENDHLSL
        }
    }
}
