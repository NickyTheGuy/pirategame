Shader "PirateGame/Bilge"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-80" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Ripples);
            SAMPLER(sampler_Ripples);
            TEXTURE2D(_Pools);
            SAMPLER(sampler_Pools);
            TEXTURE2D_ARRAY(_Planking);
            SAMPLER(sampler_Planking);
            CBUFFER_START(UnityPerMaterial)
                float4 _Water; // mean level, amplitude, animation clock, surface drift
                float4 _Keel;  // beam, length, planking slice (-1 for the Jackal), floor
                float4 _Flow;  // slope in deck coordinates, fill fraction
            CBUFFER_END

            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float wall : TEXCOORD2;
            };

            float Timber(float z,float y)
            {
                float2 uv = saturate(float2(.5+z/60,-y/14));
                uv = (uv*float2(511,127)+.5)/float2(512,128);
                return SAMPLE_TEXTURE2D_ARRAY_LOD(_Planking,sampler_Planking,uv,max(0,_Keel.z),0).r;
            }

            // Same cross section as HoldWater.HalfBeam and StationAt. Land inside the
            // 105 mm planks and 124 mm end caps, even on the high side of a ripple.
            float3 Section(float3 grid, float2 loft, float height)
            {
                float z=grid.z;
                float width=0;
                UNITY_BRANCH if(_Keel.z>=0)
                {
                    z=((z+10.5)/19-.5)*_Keel.y;
                    width=max(0,Timber(z,height)-.042);
                }
                else
                {
                    float depth=saturate(-height*grid.y);
                    width=max(0,loft.x*(1-.97*pow(depth,3.15))+.06*sin(PI*depth)-.0525);
                    z+=loft.y*pow(depth,1.7);
                    if(grid.z<=-10.5) z+=.05;
                    if(grid.z>=8.5) z-=.05;
                }
                return float3(grid.x*width,z,width);
            }

            Varyings Vert(float3 grid : POSITION, float2 loft : TEXCOORD0)
            {
                float2 xz = Section(grid, loft, _Water.x).xy;
                float2 phase = float2(dot(xz, float2(3.2,2)), dot(xz, float2(2.6,-4))) + _Water.z * float2(2,3);
                float2 s, c;
                sincos(phase, s, c);
                float height = _Water.x + dot(_Flow.xy,xz) + _Water.y * (.61*s.x + .39*c.y);
                float2 slope = _Flow.xy + _Water.y * (.61*c.x*float2(3.2,2) - .39*s.y*float2(2.6,-4));
                float3 station=Section(grid,loft,height);
                xz=station.xy;
                Varyings o;
                o.world = TransformObjectToWorld(float3(xz.x, height, xz.y));
                o.clipPos = TransformWorldToHClip(o.world);
                o.normal = float3(-slope.x, 1, -slope.y);
                o.wall = station.z - abs(xz.x);
                return o;
            }

            // Air from a submerged opening catches the light in sliding,
            // expanding crescents. Fade the small cells before they alias.
            float Beads(float2 q,float age,float pixel)
            {
                float2 key=floor(q);
                float3 n=frac(key.xyx*float3(.1373,.1631,.2119));
                n+=dot(n,n.yzx+17.47);
                n=frac((n.xxy+n.yzz)*n.zyx);
                float life=frac(age+n.z);
                float2 c=frac(q)-.5+.42*(n.xy-.5);
                c.x+=.19*(life-.5);
                float radius=(.073+.207*n.y)*(.53+.47*life);
                float rim=length(c)-radius;
                float fleck=1-smoothstep(.014,.059+pixel,abs(rim));
                float width=saturate(.53-.75*(c.x+c.y)/radius);
                return fleck*width*smoothstep(.04,.29,life)*(1-smoothstep(.61,.93,life))*
                    (1-smoothstep(.095,.49,pixel));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.world.xz;
                // Reject the thin triangles spanning a change of rake at a
                // narrow stem. Flooding must not paint the outside of a ship.
                UNITY_BRANCH if(_Keel.z>=0 && input.wall<.46)
                    clip(Timber(p.y,input.world.y)-abs(p.x)-.012);
                float4 contact=SAMPLE_TEXTURE2D(_Pools,sampler_Pools,.5+p/_Keel.xy);
                float pixel=max(length(ddx(p)),length(ddy(p)));
                float2 drift = float2(_Water.z * .035, _Water.w);
                half3 a = SAMPLE_TEXTURE2D(_Ripples, sampler_Ripples, p * .31 + drift).rgb;
                half3 b = SAMPLE_TEXTURE2D(_Ripples, sampler_Ripples, p.yx * float2(.49,-.43) - drift.yx).rgb;
                // Thin leaks run along seams. Erode the advancing edge
                // with the same surface ripples used by the falling jets.
                float flood=smoothstep(.042,.122,_Flow.z);
                float3 plank=SAMPLE_TEXTURE2D(_Ripples,sampler_Ripples,p*float2(.83,.123)).rgb;
                float reach=contact.x+.82*flood-.226+.43*contact.w+clamp(.47*(plank.g-.167)+.18*(a.g-.17),-.17,.19);
                float film=smoothstep(.01,.172,reach);
                clip(film-.016);
                // Broad, broken ripples follow the falling water. Cut the
                // foam back to a few irregular flecks at the impact.
                float wave=contact.y*30-_Water.z*13+1.6*(a.r-b.g)+.89*sin(p.x*6.3+p.y*4.7+_Water.z*2);
                half strike=contact.z*contact.z;
                half ring=sin(wave)*strike*(.48h+.46h*plank.g+.65h*a.g);
                half3 n=normalize(input.normal+float3(.34*(a.g-.18)+.19*ring,0,.32*(b.g-.18)-.16*ring));
                half3 view=GetWorldSpaceNormalizeViewDir(input.world);
                half fresnel=Pow4(1-saturate(dot(view,n)));
                half depth=saturate((input.world.y-_Keel.w)*2.6);
                half edge=1-smoothstep(.04,.32,input.wall);
                half3 water=lerp(half3(.014,.034,.031),half3(.004,.047,.057),depth);
                water+=.105*a+.048*b;
                water*=clamp(.96+1.42*n.x-.72*n.z,.52,1.39);
                // Warm timber above, cooler light through the companionway.
                half3 reflected=lerp(half3(.185,.117,.061),half3(.139,.292,.34),saturate(.57+2.5*n.z));
                water=lerp(water,reflected,.76*fresnel);
                water*=1-.47*edge;
                water+=half3(.029,.079,.081)*edge*smoothstep(.19,.44,a.g+b.g*.4);
                half fizz=strike*strike*smoothstep(.23,.61,.59*a.g+.92*b.g+.09*sin(wave));
                water+=half3(.021,.043,.05)*max(0,ring)+half3(.31,.48,.46)*fizz;
                water+=half3(.171,.204,.163)*film*(1-film)*3.2;
                half alpha=film*saturate(.41+.37*flood+.28*depth+.26*fresnel+.23*strike);
                UNITY_BRANCH if(contact.w>.014)
                {
                    float2 q=p+float2(a.g-.16,b.g-.21)*.075;
                    float bubbles=Beads(q*8.3,_Water.z*1.15,pixel*8.3)+.72*
                        Beads(q.yx*15.7+4.02,_Water.z*1.86,pixel*15.7);
                    float mixAir=saturate(contact.w*(1.18+.37*sin(wave)+.84*b.g));
                    water+=half3(.078,.172,.162)*mixAir*(.47+a.g+b.g);
                    water+=half3(.71,.86,.81)*saturate(bubbles*2.68*mixAir);
                    alpha=saturate(alpha+.56*mixAir);
                }
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.world;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.clipPos);
                    half3 reflection = reflect(-view,n);
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light lamp = GetAdditionalLight(lightIndex,input.world);
                        half sparkle = pow(saturate(dot(reflection, lamp.direction)), 158);
                        half3 light = lamp.color * min(lamp.distanceAttenuation, 2.0);
                        water += light * (.32*water*saturate(dot(n,lamp.direction)) + .74*sparkle);
                    LIGHT_LOOP_END
                #endif
                return half4(water,alpha);
            }
            ENDHLSL
        }
    }
}
