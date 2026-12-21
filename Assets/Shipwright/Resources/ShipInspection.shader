Shader "Hidden/Shipwright/Inspection"
{
    SubShader
    {
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            float4x4 _ShipVP;
            struct Output
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR0;
            };
            Output Vert(float4 position : POSITION, float4 color : COLOR)
            {
                Output o;
                o.pos = mul(_ShipVP,position);
                #ifndef UNITY_COLORSPACE_GAMMA
                    color.rgb = GammaToLinearSpace(color.rgb);
                #endif
                o.color = color;
                return o;
            }
            float4 Frag(Output i) : SV_Target { return i.color; }
            ENDHLSL
        }
    }
}
