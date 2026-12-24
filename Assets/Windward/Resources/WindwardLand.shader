Shader "Windward/Island"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varying { float4 clip:SV_POSITION; float3 p:TEXCOORD0; float3 normal:TEXCOORD1; float3 world:TEXCOORD2; };
            Varying Vert(float3 p:POSITION,float3 n:NORMAL)
            {
                Varying o;
                o.world=TransformObjectToWorld(p);
                o.clip=TransformWorldToHClip(o.world);
                o.p=p;
                o.normal=n;
                return o;
            }
            float hash(float2 p)
            {
                float3 q=frac(p.xyx*.1031);
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p)
            {
                float2 i=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            half4 Frag(Varying i):SV_Target
            {
                float3 n=normalize(i.normal);
                float2 p=i.p.xz;
                float d=distance(_WorldSpaceCameraPos,i.world);
                float a=noise(p*.06)*.55+noise(p*.23)*.3+noise(p*.85)*.15;
                float3 leaves=lerp(float3(.019,.083,.037),float3(.21,.36,.083),a);
                float3 cliff=lerp(float3(.11,.081,.058),float3(.44,.39,.31),a);
                float3 land=lerp(leaves,cliff,smoothstep(.15,.48,1-n.y+a*.12));
                float3 sand=float3(.85,.69,.405)*(.7+.45*a);
                float3 col=lerp(sand,land,smoothstep(3,7,i.p.y+3*a));
                col*=.54+.77*saturate(dot(n,normalize(float3(.72,.81,.38))));
                return half4(lerp(col,float3(.72,.89,.91),smoothstep(300,8200,d)),1);
            }
            ENDHLSL
        }
    }
}
