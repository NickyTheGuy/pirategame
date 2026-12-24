Shader "PirateGame/Seascape"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" }
        Pass
        {
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ JACKAL_WATER
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Waves[4], _Voyage;
            float4x4 _ToSea;
            float _Speed, _Foundering, _Archipelago;
            TEXTURE2D(_Sounding);
            SAMPLER(sampler_Sounding);
            float4 _ChartBasis;
            float4 _HoldBounds, _ProfileStep;
            TEXTURE2D(_HoldWidths);
            SAMPLER(sampler_HoldWidths);
            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 ray : TEXCOORD0;
                float3 sea : TEXCOORD1;
                float2 slope : TEXCOORD2;
            };
            Varyings Vert(float3 pos : POSITION)
            {
                Varyings o;
                o.slope = 0;
                o.sea = 0;
                #if defined(JACKAL_WATER)
                {
                    // Extend only the outermost row. Preserve the original near-ship wave grid.
                    if (_Archipelago > .5)
                        pos.xz += sign(pos.xz)*step(320.0,abs(pos.xz))*9400.0;
                    float2 xz = pos.xz + _Voyage.xy;
                    float rise = 0;
                    [unroll] for (int i=0; i<4; i++)
                    {
                        float4 w = _Waves[i];
                        float phase = dot(w.xy,xz) + w.z * _Voyage.z;
                        rise += w.w * sin(phase);
                        o.slope += w.xy * (w.w * cos(phase));
                    }
                    pos.y = _Voyage.w + rise;
                    o.sea = float3(xz, rise);
                }
                #endif
                float3 p = TransformObjectToWorld(pos);
                o.clipPos = TransformWorldToHClip(p);
                #if !defined(JACKAL_WATER)
                if (_Archipelago > .5) o.clipPos.z = UNITY_RAW_FAR_CLIP_VALUE * o.clipPos.w;
                #endif
                o.ray = p - _WorldSpaceCameraPos;
                return o;
            }

            float hash(float2 p)
            {
                float3 q = frac(p.xyx * .1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(mul((float3x3)_ToSea,input.ray));
                float3 haze = float3(.72,.89,.91);
                float3 light = normalize(float3(.77,.35,.6));
                float sun = saturate(dot(d,light));
                #if !defined(JACKAL_WATER)
                {
                    if (d.y <= 0) return half4(haze,1);
                    float3 sky = lerp(haze, float3(.045,.39,.78), saturate(pow(abs(d.y),.58)*1.4));
                    float2 uv = d.xz / (d.y+.045) + _Time.y*.01;
                    float cloud = noise(uv*.7) + .42*noise(uv*1.9) + .18*noise(uv*4.8);
                    sky = lerp(sky, float3(1,.96,.84), smoothstep(.88,1.06,cloud)*smoothstep(.01,.15,d.y));
                    sky += float3(1,.78,.42)*(pow(sun,32)*.53+smoothstep(.9987,.999,sun)*3);
                    return half4(sky,1);
                }

                #else
                float3 local = _WorldSpaceCameraPos + input.ray;
                float2 deck = local.xz;
                // Clip the sea only inside the hold, independent of the observer.
                // The damage system draws its own water there when a breach leaks.
                if (_Foundering < .08 && local.z >= _HoldBounds.x && local.z <= _HoldBounds.y && local.y >= _HoldBounds.z)
                {
                    float2 uv = float2((local.z-_HoldBounds.x)/(_HoldBounds.y-_HoldBounds.x),
                                       saturate(local.y/_HoldBounds.z));
                    uv = uv * (1 - _ProfileStep.xy) + .5 * _ProfileStep.xy;
                    float3 shell = SAMPLE_TEXTURE2D_LOD(_HoldWidths,sampler_HoldWidths,uv,0).rgb;
                    if (local.z > shell.y && local.z < shell.z && abs(local.x) < shell.x) discard;
                }
                float dist = length(input.ray);
                float2 p = input.sea.xy;
                float t = _Voyage.z;
                float wave = noise(p*.28 + t*.17);
                float ripple = noise(p*float2(1.1,3.8)+wave*3-t*.65);
                float mottling = wave*.6 + ripple*.4;
                float3 n = normalize(float3(-input.slope.x,1,-input.slope.y));
                float facing = saturate(dot(n,-d));
                float lit = dot(n,light);
                float tone = saturate(.22 + (lit-.33)*1.65 + input.sea.z*.13 + .5*mottling);
                float3 sea = lerp(float3(.009,.064,.16),float3(.01,.5,.49),tone);
                sea += float3(.1,.27,.29)*smoothstep(.65,.7,tone);
                sea = lerp(sea,float3(.24,.55,.64),.46*pow(1-facing,4));
                sea += float3(1,.94,.63)*pow(saturate(dot(reflect(d,n),light)),22)*smoothstep(.55,.79,ripple);
                float foam = smoothstep(1.55,1.85,input.sea.z + .95*(mottling-.5));
                float aft = max(0, 7-deck.y);
                float edge = abs(abs(deck.x) - (.8+aft*.21));
                float wake = (1-smoothstep(.1, .65+aft*.065,edge)) * smoothstep(0,5,aft);
                wake += (1-smoothstep(1,3.2,abs(deck.x))) * smoothstep(15,19,aft);
                float bow = (1-smoothstep(0,3,abs(deck.y-6))) * (1-smoothstep(1.1,3,abs(deck.x)));
                float crash = bow*smoothstep(-1.6,-.7,local.y);
                foam += saturate((wake+crash*2)*_Speed*1.7)*(1-smoothstep(16,49,aft));
                sea = lerp(sea,float3(.81,.98,.95),saturate(foam)*smoothstep(.28,.64,mottling));
                sea = lerp(sea,float3(.045,.21,.34),smoothstep(50,180,dist)*.68);
                if (_Archipelago > .5)
                {
                    float2 basis = _ChartBasis.zw;
                    float2 location = _ChartBasis.xy + float2(dot(basis,p),dot(float2(-basis.y,basis.x),p));
                    float2 uv = location / float2(24000,16000);
                    float depth = SAMPLE_TEXTURE2D(_Sounding,sampler_Sounding,float2(uv.x,1-uv.y)).r * 51;
                    sea = lerp(sea,float3(.05,.59,.53),.55*(1-smoothstep(2,20,depth)));
                }
                return half4(lerp(sea,haze,(_Archipelago > .5 ? smoothstep(180,7300,dist) : smoothstep(105,265,dist))),1);
                #endif
            }
            ENDHLSL
        }
    }
}
