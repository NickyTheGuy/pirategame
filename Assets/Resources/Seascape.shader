Shader "PirateGame/Seascape"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" }
        Pass
        {
            Cull Front ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 clipPos : SV_POSITION; float3 ray : TEXCOORD0; };
            Varyings Vert(float3 pos : POSITION)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(pos);
                o.clipPos = TransformWorldToHClip(p);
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

            float4 _Voyage;
            float _Speed;
            float2 seaFrame(float2 p)
            {
                return p * _Voyage.w + float2(p.y,-p.x) * _Voyage.z;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.ray);
                float2 localRay = d.xz;
                d.xz = seaFrame(d.xz);
                float t = _Time.y;
                float3 haze = float3(.72,.89,.91);
                float sun = saturate(dot(d, normalize(float3(.77,.35,.6))));
                if (d.y > 0)
                {
                    float3 sky = lerp(haze, float3(.045,.39,.78), saturate(pow(abs(d.y),.58)*1.4));
                    float2 uv = d.xz / (d.y+.045) + t*.01;
                    float cloud = noise(uv*.7) + .42*noise(uv*1.9) + .18*noise(uv*4.8);
                    sky = lerp(sky, float3(1,.96,.84), smoothstep(.88,1.06,cloud)*smoothstep(.01,.15,d.y));
                    sky += float3(1,.78,.42)*(pow(sun,32)*.53+smoothstep(.9987,.999,sun)*3);
                    return half4(sky,1);
                }
                // Intersect the view ray with a flat sea 1.4 metres below deck.
                float dist = (_WorldSpaceCameraPos.y+1.4)/max(.001,-d.y);
                float2 deck = _WorldSpaceCameraPos.xz + localRay*dist;
                float2 p = _Voyage.xy + seaFrame(deck);
                float wave = noise(p*.28 + t*.17);
                float ripple = noise(p*float2(1.1,3.8)+wave*3-t*.65);
                float swell = wave*.6 + ripple*.4;
                float3 sea = lerp(float3(.005,.083,.20),float3(.012,.54,.55),saturate(swell*1.35-.32-d.y*.48));
                sea += float3(.35,.65,.64)*smoothstep(.76,.83,swell);
                sea += float3(1,.94,.63)*pow(sun,8)*smoothstep(.64,.77,ripple)*2;
                float aft = max(0, 5-deck.y);
                float edge = abs(abs(deck.x) - (1.4 + aft*.17));
                float wake = (1-smoothstep(.1, .65+aft*.065,edge)) * smoothstep(0,5,aft);
                wake += (1-smoothstep(1,3.2,abs(deck.x))) * smoothstep(13,17,aft);
                sea = lerp(sea,float3(.79,.99,.94),saturate(wake*_Speed*1.6)
                    * (1-smoothstep(15,48,aft)) * smoothstep(.27,.72,swell));
                sea = lerp(sea, float3(.045,.21,.34), smoothstep(24,120,dist));
                return half4(lerp(sea,haze,smoothstep(160,900,dist)*.73),1);
            }
            ENDHLSL
        }
    }
}