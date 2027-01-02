Shader "PirateGame/FlintlockImpact"
{
    Properties
    {
        _Strike ("Seed, radius, material, barrel", Vector) = (0,0.011,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-40" "RenderType"="Transparent" }
        Pass
        {
            // Test the near side of the volume against the live depth buffer.
            // First-person weapons write depth even when absent from the prepass.
            Cull Back ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Strike;
            CBUFFER_END
            struct Varyings { float4 pixel:SV_POSITION; float3 boxPosition:TEXCOORD0; };
            Varyings Vert(float3 p:POSITION)
            {
                Varyings o;
                // Deck stores and rigged canvas can be missing from the depth
                // prepass. Their collision faces use the actual model vertices.
                if(_Strike.w<0)p.z=.035;
                o.boxPosition=p;
                o.pixel=TransformObjectToHClip(p);
                return o;
            }

            float hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.103,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }

            half4 Frag(Varyings input):SV_Target
            {
                // Project only onto visible geometry inside the small volume.
                // The edge follows rails, plank seams and rounded spars.
                float2 uv=GetNormalizedScreenSpaceUV(input.pixel.xy);
                float depth=SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
                #endif
                float3 world=ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP);
                float3 local=_Strike.w<0 ? input.boxPosition : TransformWorldToObject(world);
                float3 centre=TransformObjectToWorld(float3(0,0,0));
                float3 normal=TransformObjectToWorldDir(float3(0,0,1));
                float3 eye=GetCameraPositionWS()-centre;
                // Keep a freshly struck plank legible across the gap between decks.
                float radius=_Strike.y*clamp(length(eye)*.075,1,3.1);
                float2 p=local.xy*(.32/radius);
                float seed=_Strike.x;
                bool iron=_Strike.z==1, canvas=_Strike.z==2;
                float r=length(p);
                float aa=clamp(fwidth(r)*.55,.045,.64);
                clip(.5-max(max(abs(local.x),abs(local.y)),abs(local.z)));
                clip(dot(normal,eye));
                if(_Strike.w>0)clip(.14-local.z);

                float2 axis=float2(cos(seed),sin(seed));
                float2 q=float2(dot(axis,p),dot(float2(-axis.y,axis.x),p));
                float speck=hash(floor(q*11)+seed);
                float grain=hash(floor(p*float2(9,1.35))+seed);
                float fibre=hash(float2(floor(p.x*15),seed));
                float rough=canvas ? .15 : iron ? .045 : .12;
                float skew=(iron ? .06 : .17)*sin(3.73*seed);
                float rim=length(q*float2(1+skew,1-skew))+rough*(speck+grain-1)+.055*sin(7*q.x+seed)*sin(q.y*5);
                float edge=iron ? 1.25 : 1.44+rough*(grain-.5)*2;
                float pit=1-smoothstep(.91-aa,.97+aa,rim);
                float chip=1-smoothstep(edge-aa,edge+aa,rim);
                float light=saturate(.47+p.y*.37-.18*p.x);
                float3 lip;
                float3 core=float3(.009,.004,.0025);
                if(iron)
                {
                    lip=lerp(float3(.083,.067,.05),float3(.59,.54,.43),light);
                    core=lerp(float3(.012,.011,.013),float3(.095,.078,.063),saturate(.42-p.y*.7));
                }
                else if(canvas)
                {
                    // A broken warp and weft leave short ragged threads.
                    float warp=min(abs(p.x),abs(p.y));
                    chip=max(chip,(1-smoothstep(.03,.21,warp))*(1-smoothstep(1.1,2.44,r+speck*.55)));
                    lip=float3(.94,.78,.51)*(.57+.58*speck);
                    core=float3(.023,.018,.012);
                }
                else
                {
                    // Torn fibres run along the grain past the crushed rim.
                    float split=abs(p.x+.09*sin(seed+p.y*2));
                    float sliver=abs(p.y)*(1+.23*sign(p.y)*sin(seed))+
                        1.65*split-fibre*(1.38+.43*cos(3*seed));
                    chip=max(chip,(1-smoothstep(1.33,2.19,sliver))*(1-smoothstep(.12,.91,split)));
                    float torn=saturate(.57*grain+.47*fibre+.31*light-.15);
                    lip=lerp(float3(.079,.026,.008),float3(.85,.51,.21),torn);
                    lip*=lerp(.41,1,smoothstep(.87,1.35,rim));
                    core=lerp(float3(.019,.007,.003),float3(.083,.029,.009),
                        saturate(.39*grain+.31*speck+.45*light));
                }
                float shade=1-smoothstep(1.1,2.22,rim);
                float alpha=max(chip,.51*shade);
                clip(alpha-.015);
                float3 paint=lerp(float3(.026,.013,.006),lip,chip);
                return half4(lerp(paint,core,pit),alpha);
            }
            ENDHLSL
        }
    }
}
