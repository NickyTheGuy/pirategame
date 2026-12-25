Shader "PirateGame/ShotWound"
{
    Properties
    {
        _Seed ("Stain variation", Float) = 0
        _HitAt ("Impact time", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-30" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Offset -1, -1 Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Seed;
                float _HitAt;
            CBUFFER_END
            struct Varyings { float4 clipPosition:SV_POSITION; float3 p:TEXCOORD0; };
            Varyings Vert(float3 p:POSITION,float3 uv:TEXCOORD0)
            {
                Varyings o;
                o.clipPosition=TransformObjectToHClip(p);
                o.p=uv;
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
            half4 Frag(Varyings i):SV_Target
            {
                // Coordinates in centimetres on the moving cloth.
                float age=_Time.y-_HitAt;
                clip(age);
                float2 p=i.p.xy*100;
                float depth=abs(i.p.z);
                clip(min(13.5-depth*100,12-abs(p.x)));
                float2 offset=float2(_Seed,_Seed*.51);
                float weave=noise(p*3.8+offset);
                float blot=noise(p*.46+offset)*.72+noise(p*1.46-offset)*.28;
                float2 q=p+float2(0,1.35);
                float edge=length(q*float2(1,.84))+(blot-.5)*5.4+(weave-.5)*1.12;
                float spread=lerp(.3,1,smoothstep(0,.62,age));
                float soak=1-smoothstep(4.6*spread,7.75*spread,edge);
                float run=abs(p.x+.27*sin(p.y*.57+_Seed)+.17*p.y);
                float drip=(1-smoothstep(.18,.55,run+weave*.22))*smoothstep(-17,-12,p.y)*step(p.y,0)
                    *smoothstep(-.15,.08,age+p.y*.062);
                float2 cell=p*.93+offset;
                float speck=hash(floor(cell));
                float2 speckCentre=.22+.56*float2(hash(floor(cell)+9),hash(floor(cell)-7));
                float drop=(1-smoothstep(.03,.12+.17*speck,length(frac(cell)-speckCentre)))*step(.73,speck)
                    *(1-smoothstep(7,11,length(q)));
                float r=length(p)+.34*(weave-.5)+.52*(blot-.5);
                float split=1-smoothstep(1.12,1.42,r);
                float hole=1-smoothstep(.68,1.04,r);
                float alpha=max(max(soak*.96,drip*.96),max(drop*.9,split))*(1-smoothstep(.096,.135,depth));
                clip(alpha-.014);
                float3 stain=lerp(float3(.045,.0006,.002),float3(.235,.003,.006),blot*.68+weave*.32);
                stain*=1-.52*soak;
                float3 rim=lerp(float3(.06,.008,.004),float3(.26,.075,.025),weave);
                float3 col=lerp(stain,rim,split*.65);
                col=lerp(col,float3(.002,.0004,.0009),hole);
                return half4(col,alpha);
            }
            ENDHLSL
        }
    }
}
