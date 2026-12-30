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
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../../Resources/Volley.hlsl"
            #include "../../Resources/HullContact.hlsl"
            TEXTURE2D_ARRAY(_GunSmoke);
            SAMPLER(sampler_GunSmoke);
            float4 _CanvasWind;
            struct Output { float4 pos:SV_POSITION; float4 tint:COLOR; float3 uv:TEXCOORD0; float3 world:TEXCOORD1; half3 sunlight:TEXCOORD2; };
            Output Vert(float3 p:POSITION,float4 tint:COLOR,float3 uv:TEXCOORD0)
            {
                Output o;
                float3 world=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(world);
                o.world=world;
                o.tint=tint;
                // A following gun lights the hanging powder from its side.
                // Evaluate at the card corners, never per smoke fragment.
                float mode=uv.z>31.5 ? uv.z-32 : uv.z;
                o.sunlight=0;
                UNITY_BRANCH if(mode>7.5 && mode<13.5)
                {
                    float s=(mode-round(mode))*(1/.375);
                    float c=sqrt(saturate(1-s*s));
                    half3 sun=mul((float3x3)UNITY_MATRIX_V,_MainLightPosition.xyz);
                    o.sunlight=half3(c*sun.x+s*sun.y,c*sun.y-s*sun.x,sun.z);
                    // Shadow neighbouring folds before adding hot flashes.
                    half veil=1-PowderSun(world+_MainLightPosition.xyz*.77);
                    o.tint.rgb*=1-half3(.48,.41,.32)*veil;
                }
                UNITY_BRANCH if(mode>7.5 && mode<13.5 && _VolleyCount>0)
                {
                    float energy=0;
                    UNITY_LOOP for(int k=0;k<(int)_VolleyCount;k++)
                    {
                        float4 lamp=PortLight(k);
                        float3 delta=world-lamp.xyz;
                        float radius=saturate(1-dot(delta,delta)*.039);
                        energy+=lamp.w*radius*radius;
                    }
                    o.tint.rgb+=half3(1.63h,.399h,.037h)*min(1.44,energy);
                }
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
                UNITY_BRANCH if(mode>31.5)
                {
                    if(BelowDeck(i.world)) discard;
                    mode-=32;
                }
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
                else if(mode>17.5)
                {
                    float grain=noise(p*float2(9.51,1.36));
                    float scar=smoothstep(.57,.79,abs(p.x)+.29*grain+.17*p.y);
                    c.rgb*=.57+.73*grain;
                    c.rgb+=float3(.38,.25,.105)*scar;
                }
                else if(mode>16.5)
                {
                    float threads=noise(p*float2(15.3,3.41));
                    float cut=abs(p.y+.34*(threads-.5))+.12*noise(p*2.46);
                    c.a*=1-smoothstep(.8,1,cut);
                    c.rgb*=.74+.51*threads;
                }
                else if(mode>15.5)
                {
                    // A thin translucent cavity wall turning to opaque
                    // bubbles at the crest and torn edges of the sheet.
                    float2 q=p*float2(2.36,3.2)-float2(0,_CanvasWind.x*1.85);
                    float curl=noise(q);
                    float bubbles=noise(q*3.24+curl);
                    float grit=noise(q*9.45+bubbles);
                    float lace=1-smoothstep(.045,.157,abs(bubbles+.14*grit-.59));
                    float broken=.46*curl+.38*bubbles+.16*grit;
                    float foam=smoothstep(.44,.82,broken+.32*p.y+.17*lace);
                    c.rgb=lerp(c.rgb,float3(.89,1.09,1.15),foam)*(.67+.71*grit);
                    c.a*=smoothstep(.17,.64,broken+.13*(1-p.y))
                        *(1-smoothstep(.62,1,p.y+.83*(.51-broken)))*(.48+.52*foam);
                }
                else if(mode>14.5)
                {
                    // Motion of the iron during the open shutter.
                    c.a *= smoothstep(-1,.79,p.y)*(1-smoothstep(.51,1,abs(p.x)));
                }
                else if(mode>13.5)
                {
                    float2 gas=float2(p.x*2.73,p.y*3.64-_CanvasWind.x*15.2);
                    float tongues=noise(gas)*.58+noise(gas*2.63)*.42;
                    float lengthwise=saturate(.5+.5*p.y);
                    float flame=abs(p.x)+.83*lengthwise-.95*(tongues-.5);
                    c.a *= (1-smoothstep(.52,1,flame))*smoothstep(-1,-.6,p.y)
                        *(1-smoothstep(.36,1,p.y+.4*(.5-tongues)));
                    c.rgb *= lerp(float3(1.2,1.39,1.16),float3(.85,.37,.09),lengthwise);
                }
                else if(mode>7.5)
                {
                    // Pre-integrated thickness, overhead and opposing side
                    // light. The small eddies turn independently of the expanding
                    // billows, and follow voyage time while paused.
                    float2 drift=float2(3.7*round(mode)+.29*_CanvasWind.x,-.52*_CanvasWind.x);
                    float2 twist=float2(noise(p*3.71+drift),noise(p.yx*4.19-drift.yx))-.5;
                    float2 uv=.5+.5*p+.10*twist*saturate(1-d);
                    half4 mass=SAMPLE_TEXTURE2D_ARRAY(_GunSmoke,sampler_GunSmoke,uv,round(mode)-8);
                    half3 sun=i.sunlight;
                    half3 light=mass.rgb/max(.004h,mass.a);
                    half side=lerp(light.g,light.b,.5h+.5h*sun.x);
                    half lum=lerp(side,light.r,.39h+.47h*saturate(sun.y));
                    half lining=saturate(-sun.z)*(1-mass.a);
                    c.rgb*=half3(.21,.265,.354)+half3(1.12,1.02,.89)*(.13h*sun.z+.98h*lum+.32h*lining);
                    c.a*=mass.a;
                }
                else if(mode<4.5 || mode>6.5)
                {
                    // Narrow streaks open into white, broken edges towards the lip.
                    float height=saturate(p.y*.5+.5);
                    float2 flow=float2(p.x*4,p.y*3.4-_Time.y*3);
                    float grain=.62*noise(flow)+.38*noise(flow*2.8);
                    float rim=abs(p.x)+.48*height+.66*(.5-grain);
                    c.a*=(1-smoothstep(.56,1,rim))*(1-smoothstep(.68,1,p.y+.34*(.5-grain)));
                    c.a*=smoothstep(.14,.56,grain+.19*(1-height));
                    c.rgb=lerp(c.rgb,float3(.91,1.06,1.12),saturate(height*.41+rim*.24+grain*.32));
                    // Free spray is tapered at both ends. The cannon jet
                    // keeps its base where it meets the water.
                    if(mode>6.5) c.a*=smoothstep(-1,-.32,p.y+.25*(grain-.5));
                    c.rgb*=.64+.63*grain;
                }
                else if (mode<5.5)
                {
                    // The outer edge of the bow sheet fragments as it rolls out.
                    float2 q = float2(p.x-.68*p.y,p.y*3.2);
                    float curl = noise(q+float2(.72*p.y,p.y*p.y));
                    float froth = noise(q*float2(4.3,3.2)+1.31*curl);
                    float holes = noise(q*float2(13.1,11.2)+froth*1.08);
                    float mist = noise(q*float2(37.8,22.3)+holes);
                    float film = .33*curl+.27*froth+.25*holes+.15*mist;
                    float lip = p.y+1.17*(.5-film);
                    float lace = 1-smoothstep(.017,.084,abs(froth+.19*mist-.58));
                    float breaking = smoothstep(.41,.63,film+.09*p.y+.12*(holes-.5));
                    c.a *= (1-smoothstep(.51,.96,lip))*smoothstep(.17,.61,film+.19*(1-p.y));
                    c.a *= smoothstep(.01,.18,p.y)*(.29+.56*breaking+.14*lace);
                    c.rgb = lerp(c.rgb,float3(.87,1,1.08),saturate(breaking+.39*lace))*(.64+.58*mist);
                }
                else
                {
                    // Wet planks remain visible under a thinning rim of bubbles.
                    float broken = noise(p*3.3);
                    float film = noise(p*11+broken);
                    float rim = length(p)+.41*(broken-.5)+.18*(film-.5);
                    float froth = smoothstep(.37,.77,rim)*smoothstep(.26,.65,film);
                    c.rgb = lerp(float3(.025,.18,.21),float3(.85,1,1),froth);
                    c.a *= (.36+.61*froth)*(1-smoothstep(.77,.96,rim))*(1-smoothstep(.85,1,d));
                }
                return c;
            }
            ENDHLSL
        }
    }
}
