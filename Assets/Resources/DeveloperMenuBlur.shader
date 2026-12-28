Shader "Hidden/PirateGame/DeveloperMenuBlur"
{
    Properties { _MainTex ("Backdrop", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;

            half4 frag(v2f_img input) : SV_Target
            {
                // Gaussian with sigma 2 screen pixels. Pair neighbouring taps
                // in the bilinear sampler, clipping the tails at two sigma.
                const float offset[5] = {-3.2942, -1.4073, 0, 1.4073, 3.2942};
                const float weight[5] = {.09391, .30401, .20416, .30401, .09391};
                half3 rgb = 0;
                [unroll] for (int y=0; y<5; ++y)
                [unroll] for (int x=0; x<5; ++x)
                {
                    float2 d = float2(offset[x],offset[y]) * _MainTex_TexelSize.xy;
                    rgb += tex2D(_MainTex, input.uv+d).rgb * (weight[x]*weight[y]);
                }
                // Composite 80% black in display space so the bright controls
                // behind the popup contribute at most 20% of display white.
                const half opacity = .80h;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    return half4(rgb*(1-opacity), 1);
                #else
                    return half4(GammaToLinearSpace(LinearToGammaSpace(rgb)*(1-opacity)), 1);
                #endif
            }
            ENDCG
        }
    }
}
