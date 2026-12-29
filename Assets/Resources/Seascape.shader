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
            #include "Volley.hlsl"
            TEXTURE2D(_Clouds);
            SAMPLER(sampler_Clouds);
            TEXTURE2D(_Cumulus);
            SAMPLER(sampler_Cumulus);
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
            float _Reflect, _Archipelago, _Survey, _TitleSea;
            #include "../Windward/Resources/Swash.hlsl"
            TEXTURE2D(_Sounding);
            SAMPLER(sampler_Sounding);
            float4 _ChartBasis;
            TEXTURE2D(_Trail);
            SAMPLER(sampler_Trail);
            float4 _TracePatch;
            TEXTURE2D(_HullGrid);
            TEXTURE2D_ARRAY(_Planking);
            float4 _HullCells;
            SAMPLER(sampler_Planking);

            float4 HullData(uint i)
            {
                return LOAD_TEXTURE2D(_HullGrid,uint2(i&63,i>>6));
            }

            // x = rolling foam, y = shoulder lift, z = contact shadow,
            // w = fast breaking sheet. A negative x is inside intact timber.
            float4 HullContact(float3 surfaceWS, bool liftOnly)
            {
                float2 grid = (surfaceWS.xz-_HullCells.xy)*_HullCells.z + _HullCells.w;
                if (_HullCells.z<=0 || any(grid<0) || any(grid>=64)) return 0;
                uint link = (uint)LOAD_TEXTURE2D(_HullGrid,int2(grid)).r;
                float4 result = 0;
                UNITY_LOOP while (link>=4096)
                {
                    float2 item = HullData(link).rg;
                    uint record = (uint)item.x;
                    link = (uint)item.y;
                    float4 ship = HullData(record+3);
                    float4 p = float4(surfaceWS,1);
                    float z = dot(HullData(record+2),p);
                    float beam = dot(HullData(record),p);
                    float x = abs(beam);
                    if (abs(z)>.5*ship.y+2 || x>.5*ship.z+4) continue;
                    float y = dot(HullData(record+1),p);
                    // Above the waist keep the highest continuous course.
                    float2 uv = saturate(float2(.5+z/60,-y/14));
                    uv = (uv*float2(511,127)+.5)/float2(512,128);
                    float width = SAMPLE_TEXTURE2D_ARRAY_LOD(_Planking,sampler_Planking,uv,ship.x,0).r;
                    if (width<=0) continue;
                    float gap = x-width;
                    if (gap<0 && !liftOnly) return float4(-1,0,0,0);
                    if (gap>3.8 || gap<-.7) continue;
                    // Build a travelling ridge just outside the real hull.
                    // At rest there is wet contact but no propulsive wash.
                    float speed = saturate(ship.w/8);
                    float station = z/ship.y;
                    float bow = smoothstep(.04,.39,station);
                    float drive = speed*(.29+.71*speed);
                    // Keep the phase continuous as a ship changes speed.
                    float wave = sin(z*1.83+_Voyage.z*4.24+.51*beam);
                    float pulse = sin(z*2.71+_Voyage.z*6.6-1.6*gap+beam);
                    float side = (.24+.17*speed+.11*wave)+max(0,.37-station)*speed*1.45;
                    float lateral = (gap-side)/(.29+speed*(.32+.43*bow));
                    float sheet = exp2(-1.46*lateral*lateral)*(.81+.19*wave);
                    float edge = 1-smoothstep(.04,.71+.76*speed,gap);
                    float pressure = drive*bow*sheet*(.87+.13*pulse);
                    float hollow = exp2(-3.2*(gap-1.53)*(gap-1.53));
                    float lift = pressure*(.32+.013*ship.z)+drive*(.096*edge-.112*hollow);
                    lift += .037*(1-drive)*edge*pulse;
                    result.y += lift;
                    result.z = max(result.z,edge);
                    result.x = max(result.x,edge*(.24+.26*speed)+sheet*(.095+.34*speed)*(.53+.47*bow));
                    result.w = max(result.w,pressure);
                }
                return result;
            }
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
                    float shoulder = 0;
                    UNITY_BRANCH if (radius < 105 && _Survey<.5)
                    {
                        shoulder = HullContact(TransformObjectToWorld(pos),true).y*(1-smoothstep(65,105,radius));
                        pos.y += shoulder;
                    }
                    o.sea = float3(xz, rise+shoulder);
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
                float3 sky = lerp(float3(.038,.393,.89),float3(.005,.092,.37),smoothstep(.03,.85,elevation));
                float glow = pow(sun,12);
                sky += float3(1,.74,.42)*(.42*glow+.58*pow(sun,100));
                sky = lerp(sky,float3(.87,.92,1),.18*smoothstep(.46,.79,veil.r+.19*veil.b));

                // A finer octave breaks up the belly of a large bank. Shape
                // the sunward edges using the baked thickness toward the sun.
                float3 detail = SAMPLE_TEXTURE2D(_Clouds,sampler_Clouds,uv*3.6).rgb;
                float mass = bank.r + .075*(bank.b-.5) + .095*(detail.r-.5);
                float base = smoothstep(.51,.70,mass);
                float top = smoothstep(.62,.80,tower.r+.07*(tower.b-.5));
                float shade = .53*bank.g + .27*mass + .20*detail.g;
                float silver = saturate(1.25 - 1.21*shade + .23*(bank.b-.5) + .31*(detail.r-detail.g));
                float3 cloud = lerp(float3(.23,.365,.63),float3(1.74,1.64,1.47),silver);
                float3 cap = lerp(float3(.55,.69,.91),float3(1.86,1.72,1.47),
                                  saturate(1.36 - 1.29*tower.g + .34*(tower.b-.5)));
                float high = smoothstep(.085,.39,elevation);
                sky = lerp(lerp(sky,cap,top*high),cloud,base*high);
                sky = lerp(haze,sky,.64*smoothstep(0,.27,elevation)+.36*smoothstep(0,.074,elevation));

                // Low sunlit towers are cylindrical, not projected onto the
                // upper cloud plane. Explicit mip selection avoids a seam at
                // the azimuth wrap. Advect only the soft fringe at this range.
                float pixel = max(length(ddx(d)),length(ddy(d)));
                UNITY_BRANCH if (elevation < .56)
                {
                    float2 belt = float2(atan2(d.x,d.z)*.15915494,asin(elevation)*1.6976527);
                    belt += (detail.rb-.5)*float2(.0018,.019);
                    float2 cl = SAMPLE_TEXTURE2D_LOD(_Cumulus,sampler_Cumulus,belt,
                        max(0,log2(max(.001,pixel*652)))).rg;
                    float3 lit = float3(.19,.318,.55)*cl.r
                               + float3(1.21,1.058,.858)*cl.g*cl.g/max(.001,cl.r);
                    float visibility = smoothstep(.003,.094,elevation)*(1-smoothstep(.49,.56,elevation));
                    sky += visibility*(lit+.29*cl.r*glow-sky*cl.r);
                }
                sky += float3(1,.81,.51) * (glow*.26 + 5.2*smoothstep(.99956,.9999,sun)*(1-.9*base));
                return sky;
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

            // The same bathymetry drives the close water and distant reefs.
            // Absorption leaves the sand visible longer through the troughs.
            float3 Reef(float3 water, float depth, float sun, float variation)
            {
                float shelf = 1-smoothstep(4,34,depth);
                float sand = 1-smoothstep(.4,10,depth);
                float3 floorLight = lerp(float3(.013,.51,.435),float3(.26,.89,.65),sand);
                float3 body = water*float3(.72,.77,.54)+floorLight*(.69+.25*variation)*sun;
                return lerp(water,body,shelf);
            }

            // Sample in sea metres per pixel rather than interpolating vertex normals
            // and whitecaps across the sparse horizon mesh.
            float3 Offshore(float2 p, float depth, float footprint, float3 d, float3 light)
            {
                float bank = SeaPerlin(p*.0017,0xa41172u).x;
                float eddy = SeaPerlin(p*.009+bank,0x331bd7u).x;
                float2 uv = p*float2(.041,.061) + eddy*.31;
                float3 wind = SeaPerlin(uv-_Voyage.z*float2(.093,.038),0x29f21u);
                float3 ripple = SeaPerlin(uv*4.9+.39*wind.x-_Voyage.z*float2(.24,.37),0xf34e7u);
                float detail = 1-smoothstep(3,17,footprint);
                float2 slope = wind.yz*.112*detail + ripple.yz*.052*(1-smoothstep(.67,4,footprint));
                slope *= max(.65,_SeaState.z);
                float3 n = normalize(float3(-slope.x,1,-slope.y));
                float3 ray = reflect(d,n);
                float glint = saturate(dot(ray,light));
                float body = saturate(.30+.35*bank+.32*eddy+detail*(.56*wind.x+.22*ripple.x));
                float3 sea = lerp(float3(.003,.041,.138),float3(.01,.241,.345),body);
                sea = Reef(sea,depth,1,bank+eddy);
                sea *= 1+1.34*dot(n.xz,light.xz);
                float quiet = 1-smoothstep(0,.47,_SeaState.w);
                float horizon = 1-smoothstep(0,.33,abs(d.y));
                float film = horizon*(.07+.17*smoothstep(-.11,.29,ray.y)+.41*quiet);
                sea = lerp(sea,float3(.23,.515,.74),film*(.83+.35*wind.x+.3*ripple.x));
                float caps = smoothstep(.36,.67,wind.x+.48*ripple.x)*detail*_Air.w;
                sea += float3(.57,.83,.9)*caps;
                sea += float3(1,.94,.76)*(.078*pow(glint,28)+.63*pow(glint,210));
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
                    float bubbles = track.x * (.13 + fine*(.53*lace+.96*flecks));
                    float sheen = smoothstep(.004,.44,track.x)*(.32+.17*eddy.x+.21*film);
                    // The centre is mostly clear water with filaments caught
                    // on small, rotating eddies shed by the keel and rudder.
                    float swirl = smoothstep(.02,.55,track.y);
                    bubbles += swirl*fine*(.095*lace+.28*smoothstep(.31,.57,fibre));
                    sea = lerp(sea,float3(.022,.58,.53),sheen+.032*swirl);
                    sea = lerp(sea,float3(.89,1.09,1.06),saturate(bubbles));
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
                float3 haze = float3(.58,.828,.988);
                float3 light = normalize(mul((float3x3)_ToSea,_MainLightPosition.xyz));
                float sun = saturate(dot(d,light));
                #if !defined(JACKAL_WATER)
                {
                    return half4(DaySky(d,sun,haze),1);
                }

                #else
                float3 local = _WorldSpaceCameraPos + input.ray;
                // End this lane before derivatives and light loops on Metal.
                // Breaches and bilge water have their own independent draw.
                float4 hull = HullContact(local,false);
                if (hull.x<0) { discard; return 0; }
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
                float farMix = smoothstep(81,225,dist);
                float footprint = max(length(ddx(p)),length(ddy(p)));
                float3 offshore = 0;
                float fog = _Survey>.5 ? smoothstep(3200,36500,dist) : smoothstep(180,7300,dist);
                float2 basis = _ChartBasis.zw;
                float2 location = _ChartBasis.xy + float2(dot(basis,p),dot(float2(-basis.y,basis.x),p));
                float2 chartUV = (location/16+.5) / float2(3001,2001);
                float2 track = WakeAt(p);
                // Project the same bank along the sun direction. A wider
                // footprint softens the penumbra and suppresses horizon shimmer.
                float2 sunUV = (p + _CloudOrigin.zw + light.xz*(CloudHeight/max(.2,light.y))) / CloudPeriod;
                float cover = SAMPLE_TEXTURE2D_LOD(_Clouds,sampler_Clouds,sunUV,
                                                   max(2.6,log2(max(1,footprint*.24)))).r;
                float sunlight = 1 - .31*smoothstep(.50,.72,cover);
                if (_Archipelago < .5) fog = smoothstep(105,265,dist);
                float depth = 51;
                if (_Archipelago>.5)
                    depth = SAMPLE_TEXTURE2D(_Sounding,sampler_Sounding,float2(chartUV.x,1-chartUV.y)).r * 51 - 5;
                UNITY_BRANCH if (farMix>0)
                {
                    offshore = Offshore(p,depth,footprint,d,light)*sunlight;
                    offshore = lerp(offshore,float3(.79,.99,1),saturate(hull.x*hull.x*.87));
                    if (farMix>=1)
                    {
                        offshore=Swash(offshore,location,depth,t,footprint);
                        return half4(lerp(OldWake(offshore,p,t,footprint,track),haze,fog),1);
                    }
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
                // Recover the sloping faces of the pushed-up sheet in sea
                // coordinates. Retain short chop on top of the displaced mesh.
                float3 surface = float3(p.x,input.sea.z,p.y);
                float3 sheetN = cross(ddy(surface),ddx(surface));
                float2 actual = -sheetN.xz*sign(sheetN.y)/max(.000001,abs(sheetN.y));
                slope += saturate(3.5*hull.w)*clamp(actual-input.swell.xy,-.68,.68);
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
                float3 sea = lerp(float3(.001,.030,.118),float3(.003,.297,.413),scatter);
                sea *= lerp(float3(.36,.41,.54),float3(1,1.17,1.10),face);
                sea *= lerp(float3(.32,.47,.62),1,shadow);
                // Backlight through a thin crest, strongest when looking
                // toward the sun. Do not brighten every facet on the ocean.
                float through = smoothstep(.25,.83,scatter+.29*ridges);
                through *= (.53+.71*sun*sun)*(.22+.78*shadow);
                sea += float3(.013,.535,.241)*through;
                float3 sky = lerp(haze, float3(.042,.32,.72),smoothstep(.04,.49,ray.y));
                float4 clipMirror = mul(_MirrorVP,float4(local,1));
                float2 mirrorUV = .5 + .5*clipMirror.xy/max(.01,clipMirror.w);
                float3 ripple = mul(float3(-slope.x,0,-slope.y),(float3x3)_ToSea);
                float2 screenSlope = mul((float3x3)UNITY_MATRIX_V,ripple).xy;
                mirrorUV += float2(-screenSlope.x,screenSlope.y)*float2(.095,.235);
                float2 border = min(mirrorUV,1-mirrorUV);
                // Filter the projected footprint. A sharp one-pixel rope or gold
                // stripe would otherwise flicker across several moving crests.
                float4 ship = SAMPLE_TEXTURE2D_BIAS(_Mirror,sampler_Mirror,mirrorUV,.65);
                float3 subdued = lerp(ship.rgb, dot(ship.rgb,float3(.21,.72,.07))*float3(.58,.89,1),.35);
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
                float exposure = lerp(.21*sheen,calmSky,quiet);
                sea *= 1-quiet*(.38+.23*smoothstep(.17,.53,facing));
                sea = lerp(sea, sky, exposure * (1 - .32 * visible * ship.a));
                sea += (subdued - ship.a * sea) * visible * (.098 + .22 * sheen);
                // Bright points form where a small facet catches the sun.
                float glint = saturate(dot(ray,light));
                // Only the illuminated face catches light. A band around a
                // fixed reflection angle would draw two outlines per ripple.
                float tips = smoothstep(.045,.51,ridges+.23*chop.x);
                float sparkle = smoothstep(.19,.51,grain.x + .38*chop.x + .22*wavelet.x);
                float facet = smoothstep(.023,.32,lit) * tips;
                float silver = facet*(.17+.16*face) * (1-.53*distant);
                float flicker = sparkle * facet * (1.1 + current.z);
                sea += shadow * float3(1,.952,.83) * (.063*pow(glint,63)+(4.4-3.1*quiet)*pow(glint,810)+1.32*flicker);
                sea += shadow * float3(.48,.85,1) * silver;
                sea = Reef(sea,depth,shadow,.8*roll.x+.31*chop.x);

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
                float wake = (.83*wash.z + .185*wash.w + .44*curl)
                           * (1-.43*smoothstep(14,57,radius));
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
                float caps = _Air.w * ((.77 + .18*_Air.z)*crest + .64*rapid) + .72*spindrift;
                // Air in a bow wave gathers along the thin breaking lip.
                // Keep clear hollows and streaks of water between the plumes.
                float scour = saturate(.63+.94*lace+.47*froth.x+.39*speck);
                float brush = hull.x*(.51+.41*scour) + hull.w*(.18+.25*speck);
                float aerated = saturate(wake*(1-.40*hull.z) + brush + caps);
                // A broken network of small bubbles shows the blue-green
                // water under the crest, even at full sail.
                float white = smoothstep(.56,.83,aerated + lace*sqrt(aerated));
                // The nine bubble sites only contribute to visible foam.
                // Keep screen derivatives outside this conditional.
                float threads = 0;
                UNITY_BRANCH if (aerated > .11 && distant < 1)
                {
                    float film = FoamFilm(frothUV*2.55+.26*froth.x+.16*speck);
                    float bubbles = 1 - smoothstep(.018,.105+w,film);
                    threads = (.64*net + .3*bubbles) * smoothstep(.11,.61,aerated) * (1-distant);
                }
                white = saturate(threads + white * (.71+.39*speck+.12*froth.x));
                white *= 1-saturate(.89*hull.x)*(1-scour)*.75;
                // The pale bubble trails outlive the turquoise upwelling.
                // Blend into the local sky and water, including in shadow.
                sea *= 1-.39*hull.z;
                float pigment = saturate(.67*hull.x + caps + wake*(.12+.84*smoothstep(.02,.76,wake)));
                sea = lerp(sea,float3(.019,.53,.49),pigment*.57);
                // Entrained bubbles scatter indirect light even in the sail's shadow.
                float3 foamTint = lerp(float3(.47,.68,.81),float3(1.18,1.27,1.18),shadow);
                sea = lerp(sea,foamTint*(.75+.31*speck+.16*face),white);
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
                // Break each warm reflection into a short path of facets.
                // Distance here is to the port, independent of camera range.
                UNITY_BRANCH if (_VolleyCount>0 && dist<164)
                {
                    float flare=0;
                    UNITY_LOOP for (int k=0;k<(int)_VolleyCount;k++)
                    {
                        float4 port=PortLight(k);
                        float3 v=mul((float3x3)_ToSea,port.xyz-local);
                        float d2=dot(v,v);
                        float3 axis=v*rsqrt(max(.04,d2));
                        float crestLight=saturate(dot(ray,axis));
                        float spread=pow(crestLight,15);
                        float flecks=spread*spread*spread;
                        float wash=saturate(1-d2/114);
                        flare+=port.w*wash*wash*saturate(v.y*1.4)*
                              (.041+.084*white+(.39*spread+2.42*flecks)*(1-.83*white));
                    }
                    sea+=float3(1.32,.42,.067)*flare;
                }
                sea = Swash(lerp(sea,offshore,farMix),location,depth,t,footprint);
                sea = OldWake(sea,p,t,footprint,track);
                return half4(lerp(sea,haze,fog),1);
                #endif
            }
            ENDHLSL
        }
    }
}
