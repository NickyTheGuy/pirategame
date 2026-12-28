Shader "Hidden/PirateGame/DeveloperFrame"
{
    Properties { _MainTex ("White", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Frame; // width, height, header height and point scale, in pixels
            float _Padding;

            float edge(float2 p, float2 halfSize, float r)
            {
                float2 q = abs(p) - halfSize + r;
                return length(max(q,0)) + min(max(q.x,q.y),0) - r;
            }

            half4 frag(v2f_img i) : SV_Target
            {
                float2 size = _Frame.xy, halfSize = size*.5;
                float s = _Frame.w, r = 8*s;
                float2 p = float2(i.uv.x,1-i.uv.y)*(size+2*_Padding)-_Padding;
                float2 centre = p-halfSize;
                float d = edge(centre,halfSize,r);
                float outside = max(0,edge(centre-float2(0,3*s),halfSize,r));
                float shadow = .28*exp2(-.061*outside*outside/(s*s));

                // A single silhouette for the glass and its two-pixel return.
                // Both sides meet the foot of the title bar at the same tint.
                float h = _Frame.z;
                float rim = 1-saturate(min(-d,p.y-h+2)-1.5);
                float y = saturate(p.y/h);
                float gloss = .032 + .042*(1-y) + .065*pow(1-y,4);
                gloss += .034*(1-smoothstep(.49,.52,y));
                float catchLight = (1-smoothstep(.3,1.35,-d))*(1-smoothstep(0,r,p.y));
                float light = gloss*rim + .18*catchLight;
                float coverage = saturate(.5-d);
                // A tight contact shadow inside the rim, just under the glass.
                float inset = .23*(1-rim)*exp2(-1.55*max(p.y-h,0)/s);
                float alpha = .84 + .16*(light+inset);
                return half4(coverage*light.xxx,coverage*alpha+(1-coverage)*shadow);
            }
            ENDCG
        }
    }
}
