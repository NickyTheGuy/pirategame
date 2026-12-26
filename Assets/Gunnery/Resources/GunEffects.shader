Shader "PirateGame/GunEffects"
{
    Properties { [HideInInspector] _Compare ("Depth test", Float) = 4 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZTest [_Compare] Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Output { float4 pos:SV_POSITION; float4 tint:COLOR; float3 uv:TEXCOORD0; float y:TEXCOORD1; };
            Output Vert(float3 p:POSITION,float4 tint:COLOR,float3 uv:TEXCOORD0)
            {
                Output o;
                float3 world=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(world);
                o.y=world.y;
                o.tint=tint;
                o.uv=uv;
                return o;
            }
            float hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.103,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                    lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            half4 Frag(Output i):SV_Target
            {
                float2 p=i.uv.xy;
                float d=dot(p,p);
                float mode=i.uv.z;
                float4 c=i.tint;
                if(mode<.5) c.a*=pow(saturate(1-d),3);
                else if(mode<1.5)
                {
                    float2 q=p*3+float2(0,-_Time.y*1.7);
                    float n=.62*noise(q)+.26*noise(q*2.7)+.12*noise(q*6.4);
                    c.a*=1-smoothstep(.02,1,d+.65*(.55-n));
                    c.rgb*=.7+.65*n;
                }
                else if(mode<2.5) c.a*=1-smoothstep(.5,1,d);
                else if(mode<3.5) c.a*=1-smoothstep(.78,1,max(abs(p.x+.14*p.y),abs(p.y)));
                else
                {
                    // Narrow streaks open into white, broken edges towards the lip.
                    float height=saturate(p.y*.5+.5);
                    float2 flow=float2(p.x*4,p.y*3.4-_Time.y*3);
                    float grain=.62*noise(flow)+.38*noise(flow*2.8);
                    float rim=abs(p.x)+.48*height+.66*(.5-grain);
                    c.a*=(1-smoothstep(.56,1,rim))*(1-smoothstep(.68,1,p.y+.34*(.5-grain)));
                    c.a*=smoothstep(.14,.56,grain+.19*(1-height));
                    c.rgb=lerp(c.rgb,float3(.91,1.06,1.12),saturate(height*.41+rim*.24+grain*.32));
                    c.rgb*=.64+.63*grain;
                }
                return c;
            }
            ENDHLSL
        }
    }
}
