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
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "SeaNoise.hlsl"
            TEXTURE2D(_Clouds);
            SAMPLER(sampler_Clouds);
            float4 _CloudOrigin; // deck origin minus drift, negative drift
            static const float CloudHeight = 365;
            static const float CloudPeriod = 2200;
            float4 _Waves[4], _WindBands[5], _Voyage, _Patch;
            float4 _SeaState; // swell, displacement detail, fine normals, strength
            float4 _Air;      // downwind XZ, gale excess, cap coverage
            TEXTURE2D(_Wash);
            SAMPLER(sampler_Wash);
            TEXTURE2D(_Mirror);
            SAMPLER(sampler_Mirror);
            float4x4 _MirrorVP;
            float4x4 _ToSea;
            float _Reflect, _Foundering, _Archipelago, _Survey, _TitleSea;
            TEXTURE2D(_Sounding);
            SAMPLER(sampler_Sounding);
            float4 _ChartBasis;
            TEXTURE2D(_Trail);
            SAMPLER(sampler_Trail);
            float4 _TracePatch;
            float4 _HoldBounds, _ProfileStep;
            float _Boarded;
            float4x4 _ToPrize;
            float4 _PrizeBounds, _PrizeWidths_TexelSize;
            TEXTURE2D(_PrizeWidths);
            TEXTURE2D(_HoldWidths);
            SAMPLER(sampler_HoldWidths);
            float2 Swirl(float2 p, float t)
            {
                float2 origin = p - t*float2(.27,-.19);
                float bend = SeaBand(origin,float2(.097,-.131),.86,float2(.19*t,2.68),0x1b435913u).x;
                float twist = SeaSimplex(origin*.103 + .36*bend + float2(-.061,.094)*t,0x76b4b073u).x;
                return float2(bend,twist);
            }

            // The local solver follows the ship. Fade its contribution over
            // the outer 32 metres, before any side of the square simulation ends.
            float patchWeight(float2 uv)
            {
                return 1-smoothstep(.24,.49,length(uv-.5));
            }

            struct Varyings
            {
                float4 clipPos : SV_POSITION;
                float3 ray : TEXCOORD0;
                float3 sea : TEXCOORD1;
                float3 swell : TEXCOORD2;
                float3 current : TEXCOORD3;
                float2 swirl : TEXCOORD4;
            };
            Varyings Vert(float3 pos : POSITION)
            {
                Varyings o;
                o.swell = 0;
                o.sea = 0;
                o.current = 0;
                o.swirl = 0;
                #if defined(JACKAL_WATER)
                {
                    // Extend only the outermost row. Preserve the original near-ship wave grid.
                    if (_Archipelago > .5)
                        pos.xz += sign(pos.xz)*step(320.0,abs(pos.xz))*lerp(9400.0,39000.0,_Survey);
                    float2 xz = pos.xz + _Voyage.xy;
                    // Nearby vertices are 20 cm apart. Interpolate only the
                    // multi-metre flow here, keeping short wave normals per pixel.
                    float radius = length(pos.xz);
                    // Past 34 m these are evaluated per pixel instead. Keep
                    // one extra row for the transition at the grid boundary.
                    UNITY_BRANCH if (radius < 36)
                    {
                        o.current = SeaCurrent(xz,_Voyage.z);
                        o.swirl = Swirl(xz,_Voyage.z);
                    }
                    float rise = 0;
                    [unroll] for (int i=0; i<4; i++)
                    {
                        float4 w = _Waves[i];
                        w.w *= _SeaState.x;
                        float s,c;
                        sincos(dot(w.xy,xz) + w.z*_Voyage.z,s,c);
                        rise += w.w*s;
                        o.swell.xy += w.xy*(w.w*c);
                        o.swell.z += w.w*s*length(w.xy)*.48;
                    }
                    // The same domain warp as Ocean.Height. Apply its chain rule
                    // to the slopes so the highlights stay attached to the lips.
                    float2 bend = float2(1.21,-.86);
                    float3 h = 0;
                    [unroll] for (int j=0; j<5; j++)
                    {
                        float reach = 138 - j*25;
                        UNITY_BRANCH if (radius >= reach) continue;
                        float4 band = _WindBands[j];
                        float2 drift = float2(_Voyage.z*band.z + 3.73*j,8.13*j+.49);
                        uint seed = (uint)(j+1)*0x9e3779b9u;
                        float3 layer = WindProfile(SeaBand(xz + bend*h.x,band.xy,.58,drift,seed),j)*band.w;
                        layer *= 1-smoothstep(reach*.57,reach,radius);
                        layer.yz += h.yz*dot(layer.yz,bend);
                        h += layer;
                        o.swell.z += _SeaState.y * layer.x * length(band.xy) * 2.35;
                    }
                    // Scale after the domain warp so a gust does not move
                    // existing crests sideways. Match Ocean.Height.
                    rise += _SeaState.y * (h.x + .63*h.x*h.x - .031);
                    o.swell.xy += _SeaState.y * h.yz*(1 + 1.26*h.x);
                    o.swell.z += _SeaState.y * .26*h.x;
                    float2 uv = .5 + (xz - _Patch.xy) * _Patch.z;
                    float lift = SAMPLE_TEXTURE2D_LOD(_Wash,sampler_Wash,uv,0).x;
                    // Keep the far survey mesh planar. A crest on the final dense row
                    // otherwise turns into a kilometre-long ridge at altitude.
                    float relief = 1 - _Survey * smoothstep(110,250,radius);
                    lift *= patchWeight(uv) * rsqrt(1+lift*lift/(.24*.24));
                    pos.y = _Voyage.w + relief * (rise + lift);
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

            float3 DaySky(float3 d, float sun, float3 haze)
            {
                float elevation = saturate(d.y);
                float3 eye = mul((float3x3)_ToSea,_WorldSpaceCameraPos);
                float2 origin = (_CloudOrigin.xy + eye.xz) / CloudPeriod;
                // Bend the apparent layers into the haze. No singularity or
                // rapidly repeating pattern where the ray meets the horizon.
                float2 ray = d.xz * (CloudHeight / CloudPeriod) / sqrt(elevation*elevation+.009);
                float2 uv = origin + ray;
                float3 bank = SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv).rgb;
                float3 tower = SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv + ray*.24).rgb;
                float3 veil = SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,
                    origin*.63 + ray*float2(.63,1.22) + .31).rgb;
                float3 sky = lerp(float3(.073,.46,.85),float3(.009,.135,.44),smoothstep(.04,.86,elevation));
                float glow = pow(sun,12);
                sky += float3(.92,.63,.32)*(.48*glow+.62*pow(sun,100));
                sky = lerp(sky,float3(.87,.92,1),.30*smoothstep(.46,.76,veil.r+.19*veil.b));

                // A finer octave breaks up the belly of a large bank. Shape
                // the sunward edges using the baked thickness toward the sun.
                float3 detail = SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv*3.6).rgb;
                float mass = bank.r + .075*(bank.b-.5) + .095*(detail.r-.5);
                float base = smoothstep(.43,.63,mass);
                float top = smoothstep(.55,.75,tower.r+.07*(tower.b-.5));
                float shade = .53*bank.g + .27*mass + .20*detail.g;
                float silver = saturate(1.25 - 1.21*shade + .23*(bank.b-.5) + .31*(detail.r-detail.g));
                float3 cloud = lerp(float3(.22,.33,.55),float3(1.36,1.28,1.19),silver*silver);
                float3 cap = lerp(float3(.57,.69,.90),float3(1.69,1.54,1.30),
                                  saturate(1.36 - 1.29*tower.g + .34*(tower.b-.5)));
                sky = lerp(lerp(sky,cap,top),cloud,base);
                sky += float3(1,.78,.44) * (glow*.30 + 3.3*smoothstep(.99935,.99984,sun)*(1-.8*base));
                return lerp(haze,sky,smoothstep(0,.30,elevation)*.67 + .33*smoothstep(0,.095,elevation));
            }

            // In light air, long low folds carry patches of much shorter ripples.
            // Filter along each train's propagation direction so a grazing view
            // keeps the long creases without sparkling at subpixel wavelengths.
            float2 QuietSlope(float2 p, float t, float2 swirl, float2 dx, float2 dy)
            {
                float2 axis = float2(.81,.25);
                float2 q = p + 1.21*swirl;
                float3 fold = SeaBand(q,axis,.42,float2(1.06*t,4.17),0xc5e9648bu);
                float2 fan = float2(3.19,1.25);
                float2 bent = q + float2(.23,-.36)*fold.x;
                float3 train = SeaBand(bent,fan,.32,float2(2.25*t,.37),0x13e87ca1u);
                float2 oblique = float2(5.17,-2.34);
                float3 scale = SeaBand(p + .39*swirl + float2(-.041,.023)*train.x,
                    oblique,.69,float2(3.31*t,4.81),0xd62b53f5u);
                float2 span = abs(dx) + abs(dy);
                float patchiness = smoothstep(-.42,.36,swirl.x + .54*fold.x);
                float2 slope = fold.yz*.077*(1-smoothstep(.33,1.95,dot(span,axis)));
                slope += train.yz*(.008+.010*patchiness)*(1-smoothstep(.25,1.19,dot(span,fan)));
                slope += scale.yz*(.005+.010*patchiness)*(1-smoothstep(.17,.87,dot(span,abs(oblique))));
                // A fine capillary band breaks only the sheltered patches,
                // leaving broad clean water between them.
                float3 capillary = SeaBand(q+.08*float2(train.x,scale.x),float2(11.51,2.78),
                    .24,float2(4.8*t,7.61),0xef217bc9u);
                slope += .0027*capillary.yz*(1-.57*patchiness)*(1-smoothstep(.016,.071,length(span)));
                return slope;
            }

            // Sample in sea metres per pixel rather than interpolating vertex normals
            // and whitecaps across the sparse horizon mesh.
            float3 Offshore(float2 p, float depth, float footprint, float3 d, float3 light)
            {
                float bank = SeaPerlin(p*.0017,0xa41172u).x;
                float eddy = SeaPerlin(p*.009+bank,0x331bd7u).x;
                float3 sea = float3(.009,.100,.175)*(1+.22*bank+.09*eddy);
                float3 shelf = lerp(float3(.032,.48,.46),float3(.012,.23,.32),smoothstep(4,28,depth));
                sea = lerp(shelf,sea,smoothstep(17,50,depth));
                sea = lerp(sea,float3(.24,.72,.59),.67*(1-smoothstep(0,7,depth)));
                float2 uv = p*.035 + eddy*.21;
                float3 wind = SeaPerlin(uv,0x29f21u);
                float3 ripple = SeaPerlin(uv*4.9,0xf34e7u);
                float2 slope = wind.yz*.048*(1-smoothstep(5,15,footprint))
                             + ripple.yz*.026*(1-smoothstep(.8,3,footprint));
                slope *= max(.65,_SeaState.z);
                float3 n = normalize(float3(-slope.x,1,-slope.y));
                float glint = saturate(dot(reflect(d,n),light));
                sea *= 1+.49*dot(n.xz,light.xz)+.09*eddy;
                float quiet = 1-smoothstep(0,.47,_SeaState.w);
                float horizon = 1-smoothstep(0,.33,abs(d.y));
                sea = lerp(sea,float3(.72,.89,.91),quiet*horizon*(.48+.23*wind.x+.14*ripple.x));
                sea += float3(1,.94,.76)*(.06*pow(glint,28)+.31*pow(glint,210));
                return sea;
            }

            float2 WakeAt(float2 p)
            {
                float2 delta = (p-_TracePatch.xy)*_TracePatch.z;
                float span = dot(delta,delta);
                float2 track = 0;
                UNITY_BRANCH if (_TracePatch.z>0 && span<.245)
                    track = SAMPLE_TEXTURE2D_LOD(_Trail,sampler_Trail,.5+delta,0).xy
                          * (1-smoothstep(.15,.245,span));
                return track;
            }

            float3 OldWake(float3 sea, float2 p, float t, float footprint, float2 track)
            {
                UNITY_BRANCH if (max(track.x,track.y)>=.004)
                {
                    float2 q = p - t*float2(.27,-.19);
                    float3 eddy = SeaSimplex(q*.29,0x175a589bu);
                    float2 twist = float2(-eddy.z,eddy.y);
                    float film = SeaBand(q+.14*twist,float2(.87,-1.15),.41,
                        float2(1.2,8.3),0xa1b580dfu).x;
                    float grit = SeaPerlin(q*4.53 + eddy.x,0x67a1c903u).x;
                    float fine = 1-smoothstep(.13,.53,footprint);
                    float fibre = film + .4*eddy.x + .41*fine*grit;
                    float flecks = smoothstep(.18,.48,fibre+track.x*.36);
                    float lace = 1-smoothstep(.015,.13,abs(fibre));
                    float bubbles = track.x * (.06 + fine*(.36*lace+.74*flecks));
                    float sheen = smoothstep(.004,.44,track.x)*(.23+.15*eddy.x+.19*film);
                    // The centre is mostly clear water with filaments caught
                    // on small, rotating eddies shed by the keel and rudder.
                    float swirl = smoothstep(.02,.55,track.y);
                    bubbles += swirl*fine*(.074*lace+.25*smoothstep(.31,.57,fibre));
                    sea = lerp(sea,float3(.035,.46,.52),sheen+.026*swirl);
                    sea = lerp(sea,float3(.81,.96,.98),saturate(bubbles));
                }
                return sea;
            }

            // At the title, trace the moving water itself before lighting adds
            // subpixel glints. The projected gradient sets the nib width.
            float traceWave(float height, float width)
            {
                float pixel = max(.0001,length(float2(ddx(height),ddy(height))));
                return (1-smoothstep(.12,width+.58,abs(height)/pixel)) * (1-smoothstep(.09,.28,pixel));
            }

            float drawWaves(Varyings input, float dist)
            {
                float2 p = input.sea.xy;
                float t = _Voyage.z;
                float longWave = input.swell.z + .055*input.sea.z;
                float wind = SeaBand(p + input.swirl*.24,float2(.41,.21),.28,float2(.60*t,3.1),0x9221607u).x;
                float chop = SeaBand(p,float2(.85,.38),.32,float2(.9*t,.18*t),0x129ce53u).x;
                float stroke = dot(input.swell.xy,float2(.83,.42)) + .15*wind;
                float pressure = smoothstep(-.14,.20,longWave+.42*wind);
                float lip = traceWave(stroke+.04,1.35)*(.25+.60*pressure);
                float wash = smoothstep(-.03,.31,stroke);
                float crest = traceWave(longWave-.15+.23*wind,1.05)*smoothstep(-.17,.13,wind);
                float ripple = traceWave(wind+.26*longWave+.25*chop,.88);
                float rippleEdge = traceWave(wind+.22*longWave+.17*chop-.095, .77);
                float ink = lip + .76*crest + .60*ripple*(.41+.59*wash) + .075*wash
                          + .35*rippleEdge*pressure;
                float offshore = traceWave(SeaBand(p,float2(.09,.046),.23,float2(.19*t,1.5),0x681224fu).x,.84);
                return lerp(ink, .045+.43*offshore, smoothstep(50,115,dist));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 d = normalize(mul((float3x3)_ToSea,input.ray));
                float3 haze = float3(.68,.86,.91);
                float3 light = normalize(mul((float3x3)_ToSea,_MainLightPosition.xyz));
                float sun = saturate(dot(d,light));
                #if !defined(JACKAL_WATER)
                {
                    return half4(DaySky(d,sun,haze),1);
                }

                #else
                float3 local = _WorldSpaceCameraPos + input.ray;
                // The second hull moves independently through the entire fight.
                if (_Boarded > .5)
                {
                    float3 prize = mul(_ToPrize,float4(local,1)).xyz;
                    if (_Boarded > 1.5 && prize.y >= _PrizeBounds.z && abs(prize.z)<_PrizeBounds.y)
                    {
                        float2 uv = float2(.5+prize.z/(_PrizeBounds.y*2),saturate(prize.y/_PrizeBounds.z));
                        uv = uv*(1-_PrizeWidths_TexelSize.xy)+.5*_PrizeWidths_TexelSize.xy;
                        float wide = SAMPLE_TEXTURE2D_LOD(_PrizeWidths,sampler_HoldWidths,uv,0).r;
                        if (abs(prize.x)<wide) { discard; return 0; }
                    }
                    else if (_Boarded < 1.5 && abs(prize.x)<1.75 && prize.z> -4.5 && prize.z<2.9 && prize.y> -2.47)
                        { discard; return 0; }
                }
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
                        // End this lane before any derivatives or light loops.
                        // A conditional clip followed by those operations left
                        // black water-shaped holes over the deck on Metal.
                        if (gap < 0)
                        {
                            discard;
                            return 0;
                        }
                        contact = 1 - smoothstep(0,.85,gap);
                    }
                }
                float dist = length(input.ray);
                // Blue identifies water to the paper pass, green carries the
                // amount of unmarked paper between crests.
                UNITY_BRANCH if (_TitleSea > .5)
                    return half4(.001,1-saturate(drawWaves(input,dist)),1,1);
                float2 p = input.sea.xy;
                float t = _Voyage.z;
                // The last strip spans kilometres in the archipelago. Finish
                // the transition before a single triangle stretches a crest
                // into a long, straight stripe all the way to the horizon.
                float farMix = smoothstep(105,205,dist);
                float footprint = max(length(ddx(p)),length(ddy(p)));
                float3 offshore = 0;
                float fog = _Survey>.5 ? smoothstep(3200,36500,dist) : smoothstep(180,7300,dist);
                float2 basis = _ChartBasis.zw;
                float2 location = _ChartBasis.xy + float2(dot(basis,p),dot(float2(-basis.y,basis.x),p));
                float2 chartUV = location / float2(48000,32000);
                float2 track = WakeAt(p);
                // Project the same bank along the sun direction. A wider
                // footprint softens the penumbra and suppresses horizon shimmer.
                float2 sunUV = (p + _CloudOrigin.zw + light.xz*(CloudHeight/max(.2,light.y))) / CloudPeriod;
                float cover = SAMPLE_TEXTURE2D_LOD(_Clouds,sampler_Clouds,sunUV,
                                                   max(2.6,log2(max(1,footprint*.24)))).r;
                float sunlight = 1 - .36*smoothstep(.43,.68,cover);
                if (_Archipelago < .5) fog = smoothstep(105,265,dist);
                float depth = 51;
                if (_Archipelago>.5)
                    depth = SAMPLE_TEXTURE2D(_Sounding,sampler_Sounding,float2(chartUV.x,1-chartUV.y)).r * 51;
                UNITY_BRANCH if (farMix>0)
                {
                    offshore = Offshore(p,depth,footprint,d,light)*sunlight;
                    if (farMix>=1) return half4(lerp(OldWake(offshore,p,t,footprint,track),haze,fog),1);
                }
                float2 uv = .5 + (p - _Patch.xy) * _Patch.z;
                float influence = patchWeight(uv) * step(.00001,_Patch.z);
                float4 wash = 0;
                float2 tilt = 0;
                UNITY_BRANCH if (influence > 0)
                {
                    wash = SAMPLE_TEXTURE2D_LOD(_Wash,sampler_Wash,uv,0);
                    float compression = rsqrt(1+wash.x*wash.x/(.24*.24));
                    wash *= influence;
                    float2 dx = float2(_Patch.w,0);
                    tilt = float2(
                        SAMPLE_TEXTURE2D_LOD(_Wash,sampler_Wash,uv+dx,0).r - SAMPLE_TEXTURE2D_LOD(_Wash,sampler_Wash,uv-dx,0).r,
                        SAMPLE_TEXTURE2D_LOD(_Wash,sampler_Wash,uv+dx.yx,0).r - SAMPLE_TEXTURE2D_LOD(_Wash,sampler_Wash,uv-dx.yx,0).r);
                    // Differentiate the smooth height limit too.
                    tilt *= .5 * _Patch.z / max(_Patch.w,.0001);
                    tilt *= influence * compression * compression * compression;
                }

                float3 current = input.current;
                float2 swirl = input.swirl;
                float radius = length(p - _Voyage.xy);
                // The outer mesh is too coarse for the eddies. Crossfade
                // to evaluating them directly before the spacing widens.
                UNITY_BRANCH if (radius > 25)
                {
                    float weight = smoothstep(25,34,radius);
                    current = lerp(current,SeaCurrent(p,t),weight);
                    swirl = lerp(swirl,Swirl(p,t),weight);
                }
                // Filter the shortest waves with distance. Keep the longer
                // bands in the pixel shader beyond the fine part of the mesh.
                float pixel = sqrt(length(ddx(p))*length(ddy(p)));
                // Broad eddies refract the short wave trains. Carry the whole
                // patch over the swell without locking it to a texture axis.
                float2 driftOrigin = p - t*float2(.27,-.19);
                float2 bent = p + 1.86*swirl - .19*input.swell.xy - .16*current.xy;

                // The wind rolls sharpen on the leading side. Transverse
                // eddies reshape their lips on a triangular noise lattice.
                float3 roll = SeaBand(bent,float2(.31,.49),.51,float2(1.14*t,3.61),0x6a5fca17u);
                roll.yz *= 1 + 1.19*roll.x;
                float3 crossSea = SeaSimplex(bent*.53 + float2(-.29,.89)*t + roll.x*.19,0xfa913fe5u);
                float3 wavelet = SeaBand(bent+.13*crossSea.x,float2(1.48,1.79),.43,float2(2.21*t,2.87),0x05b173edu);
                float2 warped = bent + wavelet.x * float2(-.09,.14) + .071*crossSea.x;
                // Short wind chop and the finest glints have independent
                // directions, phases and envelopes.
                float3 chop = SeaSimplex(warped*2.18 + float2(-.84,1.37)*t,0x3810c19bu);
                float3 grain = 0;
                UNITY_BRANCH if (pixel < .09)
                    grain = SeaBand(warped+.025*chop.x,float2(7.12,6.39),.62,float2(4.56*t,1.2),0xc57bef49u);
                wavelet *= 1 - smoothstep(.13,.38,pixel);
                chop *= 1 - smoothstep(.066,.19,pixel);
                grain *= 1 - smoothstep(.019,.09,pixel);
                float distant = smoothstep(21,68,dist);
                float2 mid = roll.yz*(.139+.117*distant) + crossSea.yz*(.059+.009*distant);
                mid *= 1-.56*smoothstep(.24,1.2,pixel);
                float2 small = wavelet.yz*(.082+.094*wavelet.x) + chop.yz*.041 + grain.yz*(.011+.006*current.z);
                // Protect the texture in the wake even in flat water.
                float detail = max(_SeaState.z, saturate(wash.w + .55*wash.z));
                // Lighting belongs to the same sea under and outside the wake.
                // Only the small wave normals respond to local turbulence.
                float quiet = 1-smoothstep(0,.47,_SeaState.w);
                float disturbed = smoothstep(0,.79,wash.w + .48*wash.z);
                float2 textureSlope = detail * (mid + small*(1 + .5*wash.w + .79*current.z));
                float2 dxSea = ddx(p), dySea = ddy(p);
                UNITY_BRANCH if (quiet > 0)
                    textureSlope = lerp(textureSlope,QuietSlope(p,t,swirl,dxSea,dySea)
                        + (.012*crossSea.yz + .013*chop.yz)*(1-smoothstep(.085,.34,pixel)),quiet*(1-.85*disturbed));
                float2 slope = input.swell.xy + clamp(tilt,-.55,.55) + textureSlope;
                float ridges = input.swell.z + detail*(.36*roll.x + .39*crossSea.x + .32*wavelet.x);
                float3 n = normalize(float3(-slope.x,1,-slope.y));
                float3 ray = reflect(d,n);
                float facing = saturate(-dot(n,d));
                // Damp short ripples in the track while leaving the swell intact.
                UNITY_BRANCH if (track.y>.01)
                {
                    float calm = smoothstep(.01,.62,track.y);
                    float2 spin = float2(-crossSea.z,crossSea.y);
                    float2 glass = input.swell.xy + .026*spin;
                    n = normalize(float3(-lerp(slope.x,glass.x,.79*calm),1,-lerp(slope.y,glass.y,.79*calm)));
                    ray = reflect(d,n);
                    facing = saturate(-dot(n,d));
                }
                // A downward ray meets the next wave face. Only upward rays
                // see the bright sliver of sky just above the horizon.
                float blur = smoothstep(18,84,dist);
                float openSky = smoothstep(-.07-.17*blur,.105+.14*blur,ray.y);
                float sheen = (.035 + .965*pow(1-facing,5)) * openSky;
                float shadow = MainLightRealtimeShadow(TransformWorldToShadowCoord(local));
                shadow = lerp(shadow,1,GetMainLightShadowFade(local)) * sunlight;
                float lit = dot(n,light) - light.y;
                float face = smoothstep(-.36,.31,lit);
                float scatter = saturate(.26 + .052*input.sea.z + .38*ridges
                                       + .16*lit + .085*chop.x);
                float3 sea = lerp(float3(.002,.042,.085),float3(.005,.389,.378),scatter);
                sea += float3(.007,.211,.119)*smoothstep(.44,.91,scatter);
                sea *= lerp(float3(.29,.34,.46),float3(1,1.13,1.12),face);
                sea *= lerp(float3(.29,.43,.55),1,shadow);
                float3 sky = lerp(haze, float3(.055,.34,.66),smoothstep(.08,.5,ray.y));
                float4 clipMirror = mul(_MirrorVP,float4(local,1));
                float2 mirrorUV = .5 + .5*clipMirror.xy/max(.01,clipMirror.w);
                float3 ripple = mul(float3(-slope.x,0,-slope.y),(float3x3)_ToSea);
                float2 screenSlope = mul((float3x3)UNITY_MATRIX_V,ripple).xy;
                mirrorUV += float2(-screenSlope.x,screenSlope.y)*float2(.095,.235);
                float2 border = min(mirrorUV,1-mirrorUV);
                // Filter the projected footprint. A sharp one-pixel rope or gold
                // stripe would otherwise flicker across several moving crests.
                float4 ship = SAMPLE_TEXTURE2D_BIAS(_Mirror,sampler_Mirror,mirrorUV,.65);
                float3 subdued = lerp(ship.rgb, dot(ship.rgb,float3(.21,.72,.07))*float3(.68,.94,1),.52);
                float visible = _Reflect * smoothstep(0,.025,min(border.x,border.y)) * step(.01,clipMirror.w)
                              * (1-smoothstep(68,115,dist));
                // Keep the turquoise body visible, even from the low gun sight.
                // The ship replaces a little skylight near grazing incidence.
                // With little white water, the alternating view of horizon and
                // sky on successive slopes is the main source of contrast.
                float horizon = 1-smoothstep(.0,.41,ray.y);
                float rimLight = smoothstep(-.21,-.005,ray.y);
                float calmSky = (.13 + .55*horizon*rimLight) * pow(1-facing,2.1);
                // Where many wavelets fit into a pixel, their mean reflection
                // still varies across the larger moving folds.
                float glimmer = dot(roll.yz*.44 + crossSea.yz*.084 + input.swell.xy,d.xz);
                float reach = 1-smoothstep(.26,.95,pixel);
                float scatteredSky = saturate(.48 + reach*glimmer - .14*swirl.x);
                calmSky = lerp(calmSky,scatteredSky,smoothstep(.10,.42,pixel));
                float exposure = lerp(.24*sheen,calmSky,quiet);
                sea *= 1-quiet*(.38+.23*smoothstep(.17,.53,facing));
                sea = lerp(sea, sky, exposure * (1 - .32 * visible * ship.a));
                sea += (subdued - ship.a * sea) * visible * (.075 + .125 * sheen);
                // Bright points form where a small facet catches the sun.
                float glint = saturate(dot(ray,light));
                // Only the illuminated face catches light. A band around a
                // fixed reflection angle would draw two outlines per ripple.
                float tips = smoothstep(.045,.51,ridges+.23*chop.x);
                float sparkle = smoothstep(.19,.51,grain.x + .38*chop.x + .22*wavelet.x);
                float facet = smoothstep(.023,.32,lit) * tips;
                float silver = facet*(.27+.24*face) * (1-.53*distant);
                float flicker = sparkle * facet * (1.1 + current.z);
                sea += shadow * float3(1,.94,.81) * (.075*pow(glint,63)+(3.8-2.85*quiet)*pow(glint,810)+1.68*flicker);
                sea += shadow * float3(.68,.88,1) * silver;

                // Foam stretches into ribbons along the current. Use narrower
                // contours between the broken caps to leave holes of blue water.
                float2 flow = driftOrigin - .44*current.xy + .55*swirl;
                float3 drift = SeaBand(flow,float2(.37,.73),.49,float2(7.2,9.6),0x19f37bcdu);
                float2 frothUV = flow + drift.yz*float2(.17,-.26) - .12*current.xy;
                float3 froth = SeaSimplex(frothUV*1.24,0x4ea37dbbu);
                float speck = SeaPerlin(flow*7.81+froth.x*1.17+drift.x,0x2561c59fu).x * (1-smoothstep(.04,.17,pixel));
                float fibre = drift.x + .34*froth.x + .21*speck + .066*grain.x;
                float w = min(.14,.32*fwidth(fibre));
                float net = 1 - smoothstep(.009,.051+w,abs(fibre));
                float lace = .83*drift.x + .45*froth.x + .43*speck + .18*chop.x;
                float crest = smoothstep(.39,.74,ridges + .16*chop.x);
                float rim = (1-quiet)*smoothstep(.12,.42,wavelet.x) * smoothstep(.06,.42,ridges);
                sea += float3(.051,.121,.128) * rim * shadow;
                float rapid = current.z * smoothstep(-.26,.36,wavelet.x + .66*chop.x + .35*drift.x);
                float curl = smoothstep(.045,.195,wash.x)*smoothstep(.02,.36,wash.y);
                float wake = (.63*wash.z + .14*wash.w + .33*curl)
                           * (1-.69*smoothstep(14,54,radius));
                // Aeration under the keel survives a lull. At the high end
                // only exposed crests feed foam combed along the wind.
                float spindrift = 0;
                UNITY_BRANCH if (_Air.z > 0)
                {
                    float2 crosswind = float2(-_Air.y, _Air.x);
                    float2 stream = float2(dot(p,_Air.xy)*.13 - t*.68, dot(p,crosswind)*1.8);
                    float streak = SeaPerlin(stream + swirl*.73 + .23*drift.x,0xe125b321u).x;
                    spindrift = _Air.z * smoothstep(.08,.48,streak + .19*speck)
                               * smoothstep(.08,.56,ridges + .26*roll.x) * (1-distant*.75);
                }
                float caps = _Air.w * ((.69 + .18*_Air.z)*crest + .61*rapid) + .72*spindrift;
                float aerated = saturate(wake + .21*contact + caps);
                float white = smoothstep(.55,.71,aerated + lace*sqrt(aerated));
                // The nine bubble sites only contribute to visible foam.
                // Keep screen derivatives outside this conditional.
                float threads = 0;
                UNITY_BRANCH if (aerated > .11 && distant < 1)
                {
                    float film = FoamFilm(frothUV*2.55+.26*froth.x+.16*speck);
                    float bubbles = 1 - smoothstep(.018,.105+w,film);
                    threads = (.64*net + .3*bubbles) * smoothstep(.11,.61,aerated) * (1-distant);
                }
                white = saturate(threads + white * (.79+.36*speck));
                // The pale bubble trails outlive the turquoise upwelling.
                // Blend into the local sky and water, including in shadow.
                float pigment = saturate(.21*contact + caps + wake*(.10+.78*smoothstep(.02,.76,wake)));
                sea = lerp(sea,float3(.035,.585,.505),pigment*.62);
                // Entrained bubbles scatter indirect light even in the sail's shadow.
                float3 foamTint = lerp(float3(.48,.68,.73),float3(.92,1,.98),shadow);
                sea = lerp(sea,foamTint * (.82+.29*speck+.15*face),white);
                // Local point lights, including gun flashes, have a soft pool
                // on bubbles and a much tighter reflection on exposed water.
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = local;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.clipPos);
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light lamp = GetAdditionalLight(lightIndex,local);
                        float3 source = mul((float3x3)_ToSea,lamp.direction);
                        float diffuse = saturate(dot(n,source));
                        float highlight = pow(saturate(dot(ray,source)),94);
                        float3 energy = lamp.color * lamp.distanceAttenuation * lamp.shadowAttenuation;
                        sea += energy * diffuse * (.025 + .16*white + .88*highlight*(1-white));
                    LIGHT_LOOP_END
                #endif
                sea = lerp(sea,float3(.024,.16,.248),smoothstep(54,173,dist)*.67*(1-quiet));
                if (_Archipelago > .5)
                {

                    sea = lerp(sea,float3(.05,.59,.53),.55*(1-smoothstep(2,20,depth)));
                }
                sea = OldWake(lerp(sea,offshore,farMix),p,t,footprint,track);
                return half4(lerp(sea,haze,fog),1);
                #endif
            }
            ENDHLSL
        }
    }
}
