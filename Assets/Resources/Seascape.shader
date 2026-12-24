Shader "PirateGame/Seascape"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Background" }
        Pass
        {
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ JACKAL_WATER
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 _Waves[4], _Voyage, _Patch;
            TEXTURE2D(_Wash);
            SAMPLER(sampler_Wash);
            TEXTURE2D(_Wind);
            SAMPLER(sampler_Wind);
            TEXTURE2D(_Mirror);
            SAMPLER(sampler_Mirror);
            float4x4 _MirrorVP;
            float4x4 _ToSea;
            float _Reflect, _Foundering;
            float4 _HoldBounds, _ProfileStep;
            TEXTURE2D(_HoldWidths);
            SAMPLER(sampler_HoldWidths);
            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 ray : TEXCOORD0;
                float3 sea : TEXCOORD1;
                float3 swell : TEXCOORD2;
            };
            Varyings Vert(float3 pos : POSITION)
            {
                Varyings o;
                o.swell = 0;
                o.sea = 0;
                #if defined(JACKAL_WATER)
                {
                    float2 xz = pos.xz + _Voyage.xy;
                    float rise = 0;
                    [unroll] for (int i=0; i<4; i++)
                    {
                        float4 w = _Waves[i];
                        float phase = dot(w.xy,xz) + w.z * _Voyage.z;
                        rise += w.w * sin(phase);
                        o.swell.xy += w.xy * (w.w * cos(phase));
                        o.swell.z += w.w * length(w.xy) * sin(phase);
                    }
                    float2 uv = .5 + (xz - _Patch.xy) * _Patch.z;
                    float lift = SAMPLE_TEXTURE2D_LOD(_Wash,sampler_Wash,uv,0).x;
                    pos.y = _Voyage.w + rise + clamp(lift,-.24,.24);
                    o.sea = float3(xz, rise);
                }
                #endif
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

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(mul((float3x3)_ToSea,input.ray));
                float3 haze = float3(.72,.89,.91);
                float3 light = normalize(mul((float3x3)_ToSea,_MainLightPosition.xyz));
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
                float contact = 0;
                // Clip the sea only inside the hold, independent of the observer.
                // The damage system draws its own water there when a breach leaks.
                if (_Foundering < .08 && local.z >= _HoldBounds.x && local.z <= _HoldBounds.y && local.y >= _HoldBounds.z)
                {
                    float2 uv = float2((local.z-_HoldBounds.x)/(_HoldBounds.y-_HoldBounds.x),
                                       saturate(local.y/_HoldBounds.z));
                    uv = uv * (1 - _ProfileStep.xy) + .5 * _ProfileStep.xy;
                    float3 shell = SAMPLE_TEXTURE2D_LOD(_HoldWidths,sampler_HoldWidths,uv,0).rgb;
                    if (local.z > shell.y && local.z < shell.z)
                    {
                        float gap = abs(local.x) - shell.x;
                        clip(gap);
                        contact = 1 - smoothstep(0,.85,gap);
                    }
                }
                float dist = length(input.ray);
                float2 p = input.sea.xy;
                float t = _Voyage.z;
                float2 uv = .5 + (p - _Patch.xy) * _Patch.z;
                float4 wash = SAMPLE_TEXTURE2D_LOD(_Wash,sampler_Wash,uv,0);
                float2 dx = float2(_Patch.w,0);
                float2 tilt = float2(
                    SAMPLE_TEXTURE2D_LOD(_Wash,sampler_Wash,uv+dx,0).r - SAMPLE_TEXTURE2D_LOD(_Wash,sampler_Wash,uv-dx,0).r,
                    SAMPLE_TEXTURE2D_LOD(_Wash,sampler_Wash,uv+dx.yx,0).r - SAMPLE_TEXTURE2D_LOD(_Wash,sampler_Wash,uv-dx.yx,0).r);
                tilt *= .5 * _Patch.z / max(_Patch.w,.0001);

                // Crossing short waves travel at different phase speeds. Warp
                // them with the longer crests and let mipmaps quiet the horizon.
                float2 flow = p - t*float2(.27,-.19);
                float4 longWave = SAMPLE_TEXTURE2D(_Wind,sampler_Wind,(p + t*float2(.83,1.85))*.019);
                float2 bent = p + .13*longWave.xy - .34*input.swell.xy;
                float4 chop = SAMPLE_TEXTURE2D(_Wind,sampler_Wind,(bent + t*float2(-.46,1.06))*.066);
                float4 grain = SAMPLE_TEXTURE2D(_Wind,sampler_Wind,(bent + t*float2(.41,.38))*.24);
                float2 small = longWave.xy*.065 + chop.xy*.046 + grain.xy*.029;
                float2 slope = input.swell.xy + clamp(tilt,-.55,.55) + small*(1 + .65*wash.w);
                float3 n = normalize(float3(-slope.x,1,-slope.y));
                float3 ray = reflect(d,n);
                float facing = saturate(-dot(n,d));
                float sheen = .035 + .965*pow(1-facing,5);
                float shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(local));
                shadow = lerp(shadow,1,GetMainLightShadowFade(local));
                float scatter = saturate(.34 + .155*input.sea.z + .52*input.swell.z
                                       + .41*(dot(n,light)-light.y) + .034*longWave.z);
                float3 sea = lerp(float3(.003,.033,.088),float3(.008,.235,.288),scatter);
                sea += float3(.006,.16,.112)*smoothstep(.53,1,scatter);
                sea *= lerp(float3(.29,.43,.55),1,shadow);
                float3 sky = lerp(haze, float3(.055,.34,.66),smoothstep(-.08,.64,ray.y));
                float4 clipMirror = mul(_MirrorVP,float4(local,1));
                float2 mirrorUV = .5 + .5*clipMirror.xy/max(.01,clipMirror.w);
                float3 ripple = mul(float3(-slope.x,0,-slope.y),(float3x3)_ToSea);
                float2 screenSlope = mul((float3x3)UNITY_MATRIX_V,ripple).xy;
                mirrorUV += float2(-screenSlope.x,screenSlope.y)*float2(.072,.19);
                float2 border = min(mirrorUV,1-mirrorUV);
                float4 ship = SAMPLE_TEXTURE2D_LOD(_Mirror,sampler_Mirror,mirrorUV,0);
                float visible = _Reflect * smoothstep(0,.025,min(border.x,border.y)) * step(.01,clipMirror.w)
                              * (1-smoothstep(68,115,dist)) * ship.a;
                float3 reflected = lerp(sky,ship.rgb,visible);
                sea = lerp(sea,reflected,saturate(sheen*.69 + visible*.34));
                float glint = saturate(dot(ray,light));
                sea += shadow * float3(1,.87,.59) * (.18*pow(glint,32)+2.4*pow(glint,420));

                // Foam forms at compressed crests. Trail density survives the
                // passage of the hull and breaks into drifting streaks and flecks.
                float4 drift = SAMPLE_TEXTURE2D(_Wind,sampler_Wind,(flow+.12*longWave.xy)*.038);
                float4 froth = SAMPLE_TEXTURE2D(_Wind,sampler_Wind,(flow+.095*drift.xy)*.21);
                float lace = .22*drift.z + .18*froth.z + .13*froth.w + .08*grain.w;
                float crest = smoothstep(.236,.412,input.swell.z + .031*longWave.z + .016*chop.z);
                float aerated = saturate(wash.z + .28*wash.w + .34*contact + .74*crest);
                float white = smoothstep(.38,.93,aerated + lace*sqrt(aerated));
                sea = lerp(sea,float3(.055,.46,.45),aerated*.54);
                float3 bubbles = lerp(float3(.24,.48,.59),float3(.86,.98,.96),shadow);
                sea = lerp(sea,bubbles * (.9+.1*froth.w),white);
                sea = lerp(sea,float3(.042,.18,.29),smoothstep(65,200,dist)*.58);
                return half4(lerp(sea,haze,smoothstep(105,265,dist)),1);
                #endif
            }
            ENDHLSL
        }
    }
}
