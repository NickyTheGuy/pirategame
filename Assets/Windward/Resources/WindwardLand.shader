Shader "Windward/Island"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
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
            TEXTURE2D(_Grass); SAMPLER(sampler_Grass);
            TEXTURE2D(_Rock); SAMPLER(sampler_Rock);
            TEXTURE2D(_Dirt); SAMPLER(sampler_Dirt);
            TEXTURE2D(_Sand); SAMPLER(sampler_Sand);
            float _Survey;

            // Stable chart coordinates keep the patterns attached as the deck moves.
            float field(float2 p)
            {
                float2 v=floor(p),f=frac(p);
                f=f*f*(3-2*f);
                uint4 h=(asuint(int4(v.x,v.x+1,v.x,v.x+1))*0x8da6b343u) ^ (asuint(int4(v.y,v.y,v.y+1,v.y+1))*0xd8163841u);
                h ^= h >> 16; h *= 0x7feb352du; h ^= h >> 15; float4 q=float4(h & 65535u)/65535.0;
                return lerp(lerp(q.x,q.y,f.x),lerp(q.z,q.w,f.x),f.y);
            }
            half4 Frag(Varying i):SV_Target
            {
                float3 n=normalize(i.normal);
                float2 p=i.p.xz;
                float d=distance(_WorldSpaceCameraPos,i.world);
                float height=i.p.y;
                float steep=length(n.xz);
                float broad=field(p*.0047);
                float patch=field(p*.016+2*broad);
                float2 rotated=float2(.8*p.x-.6*p.y,.6*p.x+.8*p.y);
                float pixel=max(length(ddx(p)),length(ddy(p)));
                float detail=lerp(field(rotated*.113),.5,smoothstep(2,8,pixel));
                float mottling=.47*broad+.34*patch+.19*detail;
                // Two non-aligned sample scales break up obvious repeats on shallow slopes.
                float2 warp=float2(field(p*.075),field(rotated*.083));
                float2 uv=p+1.8*warp+.15*field(rotated*.44);
                float2 uv2=rotated-1.25*warp;
                float variation=smoothstep(.25,.75,field(uv2*.17));
                float3 sand=lerp(SAMPLE_TEXTURE2D(_Sand,sampler_Sand,uv/5).rgb,
                    SAMPLE_TEXTURE2D(_Sand,sampler_Sand,uv2/2.7).rgb,variation);
                float3 grass=lerp(SAMPLE_TEXTURE2D(_Grass,sampler_Grass,uv/4).rgb,
                    SAMPLE_TEXTURE2D(_Grass,sampler_Grass,uv2/6.9).rgb,variation);
                float3 soil=lerp(SAMPLE_TEXTURE2D(_Dirt,sampler_Dirt,uv/4.8).rgb,
                    SAMPLE_TEXTURE2D(_Dirt,sampler_Dirt,uv2/7.7).rgb,variation);
                float flecks=(field(uv2*2.7)-.5)*(1-smoothstep(20,120,d));
                sand*=.88+.23*detail+.09*flecks;
                grass*=.97+.36*(field(rotated*.52)-.5)*(1-smoothstep(.45,2,pixel))+.26*flecks;
                // Project limestone along three axes to avoid stretching on cliffs.
                float3 w=n*n; w*=w; w/=max(.001,w.x+w.y+w.z);
                float3 r=(i.p+float3(warp.x,detail,warp.y)*1.8)/12;
                float3 rock=w.x*SAMPLE_TEXTURE2D(_Rock,sampler_Rock,r.zy).rgb
                           +w.y*SAMPLE_TEXTURE2D(_Rock,sampler_Rock,r.xz).rgb
                           +w.z*SAMPLE_TEXTURE2D(_Rock,sampler_Rock,r.xy).rgb;
                float wet=1-smoothstep(.35,2.3,height+.55*detail);
                sand*=lerp(float3(1.06,1.03,.98),float3(.52,.56,.61),wet);
                float dry=smoothstep(.32,.82,mottling);
                grass*=lerp(float3(.39,.76,.66),float3(1.46,1.21,.79),dry);
                float grain=(field(uv2*.63)*.10+.14*flecks)*(1-smoothstep(80,350,d));
                float dirt=smoothstep(.58,.83,.66*patch+.34*detail+.41*steep+grain);
                float beach=1-smoothstep(2.2,5.7,height+4*(mottling-.5)+2.5*steep);
                float exposed=smoothstep(.20,.46,steep+.27*(patch-.5)+.17*(detail-.5)+grain);
                float3 ground=lerp(grass,soil,dirt);
                ground=lerp(ground,sand,beach);
                ground=lerp(ground,rock*(.68+.68*mottling),exposed);
                float sun=saturate(dot(n,normalize(float3(.72,.81,.38))));
                ground*=(.40+.85*sun)*(.75+.50*mottling);
                float fog=lerp(smoothstep(300,8200,d),smoothstep(1600,34000,d),_Survey);
                return half4(lerp(ground,float3(.72,.89,.91),fog),1);
            }
            ENDHLSL
        }
    }
}