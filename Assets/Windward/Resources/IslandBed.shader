Shader "Windward/IslandBed"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+80" }
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local_fragment _ SHORE_GRASS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Swash.hlsl"
            float4 _CanvasWind;
            float4 _NearBed;
            struct Varying { float4 fine:TEXCOORD3; float4 clip:SV_POSITION; float3 p:TEXCOORD0; float3 normal:TEXCOORD1; float3 world:TEXCOORD2; };
            Varying Vert(float3 p:POSITION,float3 n:NORMAL,float2 fine:TEXCOORD2,float3 baseNormal:TEXCOORD1,float4 contact:COLOR)
            {
                Varying o;
                o.fine=float4(fine,contact.r,fine.x);
                float radial=distance(p.xz,_NearBed.xy);
                // Spread the transition over an irregular contour. Reach zero
                // before the replacement mesh ends, even on a moving tile.
                float contour=.045*sin(p.x*.91+p.z*.37)+.035*sin(p.z*1.17-p.x*.42);
                float blend=fine.x*(1-smoothstep(.42+contour,.906+contour,radial/max(.01,_NearBed.z)));
                p.y-=fine.y*(1-blend);
                o.fine.x=blend;
                o.fine.y*=blend;
                o.fine.z=lerp(1,contact.r,blend);
                if(fine.x>.5)n=lerp(baseNormal,n,blend);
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
            TEXTURE2D(_ForestCover); SAMPLER(sampler_ForestCover);
            float _HasCanopy;
            float _Survey;
            #ifdef SHORE_GRASS
            TEXTURE2D(_RootMask); SAMPLER(sampler_RootMask);
            TEXTURE2D(_Thatch); SAMPLER(sampler_Thatch);
            TEXTURE2D(_Understory); SAMPLER(sampler_Understory);
            float4 _RootBounds;
            #endif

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
                float radial=distance(i.p.xz,_NearBed.xy);
                if(i.fine.w<.5)clip(radial-_NearBed.z+.035);
                else clip(_NearBed.z-radial);
                float3 n=normalize(i.normal);
                float2 p=i.p.xz;
                float d=distance(_WorldSpaceCameraPos,i.world);
                float height=i.p.y;
                float steep=length(n.xz)*(1-.56*i.fine.x);
                float broad=field(p*.0047);
                float patch=field(p*.016+2*broad);
                float2 rotated=float2(.8*p.x-.6*p.y,.6*p.x+.8*p.y);
                float2 footprint=float2(length(ddx(p)),length(ddy(p)));
                float pixel=lerp(min(footprint.x,footprint.y),max(footprint.x,footprint.y),.54);
                float detail=lerp(field(rotated*.113),.5,smoothstep(2,8,pixel));
                float mottling=.47*broad+.34*patch+.19*detail;
                // Distort the two projections independently at ground level.
                float2 warp=float2(field(p*.075),field(rotated*.083));
                float2 uv=p+1.8*warp+.15*field(rotated*.44);
                float2 uv2=rotated-1.25*warp;
                float local=1-smoothstep(45,190,d);
                float2 ripple=float2(field(rotated*.89),field(p*.71))-.5;
                uv+=(.32*ripple+.68*(field(p*.31)-.5));
                uv2+=(.24*ripple.yx-.61*(field(rotated*.39)-.5));
                float variation=.12+.76*smoothstep(.21,.79,field(uv2*.37));
                // Keep the mean colour only. Build sediment in chart metres without a ripple tile.
                float3 sand=SAMPLE_TEXTURE2D_LOD(_Sand,sampler_Sand,float2(.5,.5),12).rgb;
                float drift=field(float2(rotated.x*.61,rotated.y*1.62)+warp*3+ripple*.32);
                float grit=(field(rotated*14.7)-.5)*(1-smoothstep(.019,.085,pixel));
                float fines=(field(p*73.1)-.5)*(1-smoothstep(.004,.022,pixel));
                float fragments=field(rotated*31.9);
                float chips=(smoothstep(.81,.98,fragments)-smoothstep(.82,.99,1-fragments))
                    *(1-smoothstep(.011,.045,pixel));
                float pocket=saturate(.5+.74*(drift-.5)+.56*(variation-.5));
                sand*=lerp(float3(.80,.72,.61),float3(1.14,1.14,1.2),pocket);
                sand*=1+.24*grit+.49*fines+chips*(.22+.54*(1-pocket));
                float3 grass=lerp(SAMPLE_TEXTURE2D(_Grass,sampler_Grass,uv/4).rgb,
                    SAMPLE_TEXTURE2D(_Grass,sampler_Grass,uv2/6.9).rgb,variation);
                float3 soil=lerp(SAMPLE_TEXTURE2D(_Dirt,sampler_Dirt,uv/4.8).rgb,
                    SAMPLE_TEXTURE2D(_Dirt,sampler_Dirt,uv2/7.7).rgb,variation);
                float flecks=(field(uv2*2.7)-.5)*(1-smoothstep(20,120,d));
                // Replace subpixel relief with overlapping, world-locked scales
                // of wind-scoured sediment on both meshes, including the flats.
                float aggregate=(field(rotated*5.2+warp)-.5)*(1-smoothstep(.045,.22,pixel));
                float scour=(field(p*2.15+warp*1.7)-.5)*(1-smoothstep(.11,.52,pixel));
                float smallGrain=(field(rotated*9.3+warp)-.5)*(1-smoothstep(.035,.105,pixel));
                float sediment=(.16*smallGrain+.23*aggregate+.18*scour+.14*(drift-.5))*(1-.52*i.fine.x);
                sand*=.88+.23*detail+.09*flecks+sediment;
                grass*=.97+.36*(field(rotated*.52)-.5)*(1-smoothstep(.45,2,pixel))+.26*flecks;
                // Project limestone along three axes to avoid stretching on cliffs.
                float3 w=n*n; w*=w; w/=max(.001,w.x+w.y+w.z);
                float3 r=(i.p+float3(warp.x,detail,warp.y)*1.8)/12;
                float3 rock=w.x*SAMPLE_TEXTURE2D(_Rock,sampler_Rock,r.zy).rgb
                           +w.y*SAMPLE_TEXTURE2D(_Rock,sampler_Rock,r.xz).rgb
                           +w.z*SAMPLE_TEXTURE2D(_Rock,sampler_Rock,r.xy).rgb;
                float wet=1-smoothstep(.18,1.09,height+.31*(detail-.5));
                sand*=float3(1.22,1.15,1.07)*lerp(float3(1.06,1.03,.98),float3(.52,.56,.61),wet);
                float dry=smoothstep(.32,.82,mottling);
                grass*=lerp(float3(.39,.76,.66),float3(1.46,1.21,.79),dry);
                float grain=(field(uv2*.63)*.10+.14*flecks)*(1-smoothstep(80,350,d));
                float dirt=smoothstep(.58,.83,.66*patch+.34*detail+.41*steep+grain);
                float beach=1-smoothstep(2.2,5.7,height+4*(mottling-.5)+2.5*steep);
                float exposed=smoothstep(.20,.46,steep+.27*(patch-.5)+.17*(detail-.5)+grain);
                float3 ground=lerp(grass,soil,dirt);
                float coverUV=SAMPLE_TEXTURE2D(_ForestCover,sampler_ForestCover,(p/16+.5)/float2(3001,2001)).r*_HasCanopy;
                float humus=smoothstep(.08,.82,coverUV+.33*(detail-.5))*saturate(coverUV*6);
                float duff=smoothstep(.22,.78,.55*field(uv*.59)+.29*field(uv2*1.61)+.16*detail+flecks*.35);
                float3 bed=lerp(grass*float3(.56,.47,.32),soil*float3(.85,.68,.5),duff);
                ground=lerp(ground,bed,humus);
                ground*=1+local*(.22*(duff-.5)+.19*flecks);
                // Windblown sand persists in pockets between humus and exposed mineral soil.
                float edge=4*beach*(1-beach);
                float wash=local*(.38*(drift-.5)+.46*flecks+.21*grit+.12*fines);
                float sandCover=saturate(beach+edge*(wash-.37*humus-.18*duff));
                float fringe=4*sandCover*(1-sandCover);
                float3 loam=lerp(soil*float3(.81,.68,.53),sand*.72,saturate(pocket+wash));
                ground=lerp(lerp(ground,sand,sandCover),loam,fringe*.72);
                ground*=1+(.29*grit+.38*fines+.31*chips+.52*sediment)*(1-sandCover);
                ground*=1-.17*humus*duff;
                ground*=1-.31*humus;
                ground=lerp(ground,rock*(.68+.68*mottling),exposed);
                #ifdef SHORE_GRASS
                float2 maskUV=(p-_RootBounds.xy)*_RootBounds.zw;
                float2 roots=SAMPLE_TEXTURE2D(_RootMask,sampler_RootMask,maskUV).rg;
                float2 litterUV=uv2+.13*ripple;
                float3 straw=SAMPLE_TEXTURE2D(_Thatch,sampler_Thatch,litterUV*.88).rgb;
                float3 mat=SAMPLE_TEXTURE2D(_Understory,sampler_Understory,uv*1.27).rgb;
                float breakup=field(rotated*8.3)*.33+field(p*22.1)*.19;
                float cover=smoothstep(.07,.92,roots.r*(.67+breakup*1.6));
                float3 litter=lerp(mat,straw,saturate(roots.g+.18+.36*detail));
                ground=lerp(ground,litter,.83*cover)*(1-.25*roots.r);
                #endif
                ground*=(1+clamp(i.fine.y*4,-.25,.1))*i.fine.z;
                if(pixel<.007)ground*=1+.35*(field(p*213)-.5)*(1-smoothstep(.0018,.007,pixel));
                float sun=saturate(dot(n,normalize(float3(.72,.81,.38))));
                ground*=(.40+.85*sun)*(.75+.50*mottling);
                if (d < 60)
                {
                    float shade=MainLightRealtimeShadow(TransformWorldToShadowCoord(i.world));
                    ground*=lerp(float3(.39,.48,.62),1,lerp(shade,1,smoothstep(40,60,d)));
                }
                if(height<1)ground=Swash(ground,p,-height,_CanvasWind.x,pixel);
                float fog=lerp(smoothstep(300,8200,d),smoothstep(1600,34000,d),_Survey);
                return half4(lerp(ground,float3(.72,.89,.91),fog),1);
            }
            ENDHLSL
        }
    }
}
