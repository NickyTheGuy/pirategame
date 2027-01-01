Shader "PirateGame/Flintlock"
{
    Properties
    {
        _Grain("Stock",2D)="white"{}
        _Hands("Hands",2D)="white"{}
        _HandSkin("Player skin",2D)="white"{}
        _Weave("Sleeves",2D)="white"{}
        [HideInInspector] _SleeveUV("Sleeve cloth",Vector)=(0,0,.25,.25)
        [HideInInspector] _CuffUV("Turnback",Vector)=(.75,0,.25,.25)
        _InHand("First person",Float)=0
        [HideInInspector] _Blade("Cutlass or sabre",Float)=0
        [HideInInspector] _OpenPalm("Compass hand",Float)=0
        [HideInInspector] _PistolSleeve("Long pistol sleeve",Float)=0
        [HideInInspector] _HandDepthBias("First person depth bias",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+5" }
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../Shipwright/HandSkin.hlsl"
            #include "../Volley.hlsl"
            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            TEXTURE2D(_Hands);
            SAMPLER(sampler_Hands);
            TEXTURE2D(_Weave);
            SAMPLER(sampler_Weave);
            CBUFFER_START(UnityPerMaterial)
            float _InHand, _HandDepthBias, _Blade, _PistolSleeve;
            float _OpenPalm;
            float3 _Pivot;
            float4 _Pull;
            float4 _PanLight, _MuzzleLight;
            float4 _Wrist, _Forearm, _Elbow, _CuffRotation;
            float4 _SkinAxis, _SkinRotation;
            float4 _SleeveUV, _CuffUV;
            float4 _RodCentre, _RodAxis, _UpperRotation;
            float4 _Pose;
            CBUFFER_END
            struct Output { float4 clip:SV_POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; float3 normal:TEXCOORD1; float3 eye:TEXCOORD2; float2 grind:TEXCOORD3; };
            float3 Turn(float3 v,float4 q)
            {
                float3 t=2*cross(q.xyz,v);
                return v+q.w*t+cross(q.xyz,t);
            }
            struct Input
            {
                float3 pos:POSITION;
                float3 normal:NORMAL;
                float4 color:COLOR;
                float2 uv:TEXCOORD0;
                float4 weight:TEXCOORD1;
                float4 reach:TEXCOORD2;
                float4 reachN:TEXCOORD3;
                float4 pinch:TEXCOORD4;
                float4 pinchN:TEXCOORD5;
                float4 grip:TEXCOORD6;
                float4 gripN:TEXCOORD7;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            Output Vert(Input i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                Output o;
                float3 pos=i.pos,normal=i.normal;
                float4 weight=i.weight,color=i.color;
                float2 uv=i.uv;
                // The final key releases the stock on the right hand and
                // opens the cradle over the ramrod pipes on the left.
                float3 releaseKey=float3(i.reach.w,i.pinch.w,i.grip.w);
                float3 releaseN=float3(i.reachN.w,i.pinchN.w,i.gripN.w);
                pos+=i.reach.xyz*_Pose.x+i.pinch.xyz*_Pose.y+i.grip.xyz*_Pose.z+releaseKey*_Pose.w;
                normal+=(i.reachN.xyz-normal)*_Pose.x+(i.pinchN.xyz-normal)*_Pose.y
                    +(i.gripN.xyz-normal)*_Pose.z+(releaseN-normal)*_Pose.w;
                float3 p=TransformObjectToWorld(pos);
                float3 n=TransformObjectToWorldNormal(normal);
                if(color.a>.14 && color.a<.2 && weight.x>0 && _Pull.w>0)
                {
                    // Trigger hinge or the cutlass's outer three fingers.
                    float curl=saturate(weight.x*1.28);
                    p=lerp(p,_Pivot+Turn(p-_Pivot,_Pull),curl);
                    n=lerp(n,Turn(n,_Pull),curl);
                }
                // The original contact shadows were baked with the cuff at
                // the wrist and the stock in the palm. Lift them as these
                // surfaces separate, leaving the creases between fingers.
                if(color.a>.1 && color.a<.2)
                {
                    float tool=saturate(_Pose.x+_Pose.y+_Pose.z);
                    float exposed=smoothstep(.14,.81,weight.y)*_Wrist.w;
                    color.rgb=lerp(color.rgb,float3(.58,.266,.125),max(.38*tool+.32*_RodCentre.w,.94*exposed));
                    // The thumb and index guide the slide. The shorter
                    // fingers uncurl progressively and squeeze again.
                    if(_RodCentre.w>0 && _RodAxis.w>0)
                    {
                        float3 d=p-_RodCentre.xyz;
                        float h=dot(_RodAxis.xyz,d);
                        float3 r=d-h*_RodAxis.xyz;
                        float outer=1-smoothstep(-.032,.026,h);
                        float loosen=outer*_RodAxis.w*_RodCentre.w;
                        p+=(r*.27-_RodAxis.xyz*.002)*loosen*(1-smoothstep(.022,.041,length(r)));
                    }
                }
                // The sleeve follows the elbow. Only the wrist rings blend
                // this rotation into the hand. Knuckles stay on the tool.
                if(_Wrist.w>0 && weight.y>0)
                {
                    float3 d=p-_Wrist.xyz;
                    // Both the wool and its metal buttons belong to the cuff.
                    float cloth=color.a>.1 && color.a<.2 ? 0 : 1;
                    float4 rotation=lerp(_SkinRotation,_CuffRotation,cloth);
                    float3 axis=lerp(_SkinAxis.xyz,_Forearm.xyz,cloth);
                    float along=dot(d,axis);
                    float3 radial=d-axis*along;
                    rotation*=rotation.w<0 ? -1 : 1;
                    float3 forearmDir=Turn(axis,rotation);

                    if(cloth<.5)
                    {
                        // Integrate the change of direction from the heel of the
                        // palm to the cuff. Rotating every ring around one point
                        // first bends the palm backwards, then buckles the skin.
                        float span=.032;
                        float bend=saturate(.5+.5*along/span);
                        float arc=span*bend*bend+max(0,along-span);
                        float fade=smoothstep(.06,.48,weight.y);
                        float4 twist=normalize(lerp(float4(0,0,0,1),rotation,bend*fade));
                        float taper=lerp(.08,.01,saturate(_Blade))*smoothstep(-span,span,along);
                        // Only the pistol hand has continuous skin through
                        // the turnback. Taper at the wrist, then blend back
                        // to the original forearm inside the short cuff.
                        taper=lerp(taper,.15*(1-smoothstep(.003,.055,abs(along))),_SkinAxis.w);
                        float3 section=Turn(radial*(1-taper*fade*_Wrist.w),twist);
                        p=_Wrist.xyz+axis*along+(forearmDir-axis)*(arc*fade)+section;
                        n=Turn(n,twist);
                    }
                    else
                    {
                        // Carry the entire turnback on the same tangent as the
                        // last wrist ring. Ease the change in sleeve length out
                        // before the upper arm so the elbow can't double back.
                        float cuff=.013*_Wrist.w*(1-_SkinAxis.w);
                        float radius=1-.165*_Wrist.w*(1-_SkinAxis.w);
                        float lengthToJoint=distance(_Elbow.xyz,_Wrist.xyz);
                        float height=along+cuff+(lengthToJoint-_Elbow.w-cuff)*
                            smoothstep(.122,_Elbow.w,along)*_Wrist.w;
                        float past=height-lerp(_Elbow.w,lengthToJoint,_Wrist.w);
                        float span=.106;
                        float bend=saturate(.5+.5*past/span);
                        float upper=span*bend*bend+max(0,past-span);
                        float4 shoulder=normalize(lerp(float4(0,0,0,1),_UpperRotation,_Wrist.w));
                        float3 tangent=Turn(forearmDir,shoulder);
                        // Only the fabric beyond the elbow needs to reach the
                        // shoulder. Keep the visible forearm and cuff at scale.
                        float lengthScale=lerp(1,max(1,_Forearm.w),_Wrist.w);
                        float3 pivot=_Wrist.xyz+forearmDir*(height-upper)+tangent*upper*lengthScale;
                        float4 twist=normalize(lerp(float4(0,0,0,1),shoulder,bend));
                        p=pivot+Turn(Turn(radial*radius,rotation),twist);
                        n=Turn(Turn(n,rotation),twist);
                        // Small linen gathers where the forearm bends.
                        float crease=along*126+dot(radial,float3(19,24,16));
                        float bunch=saturate(1-abs(past)*7.5)*_Wrist.w;
                        n+=forearmDir*(.135*bunch*sin(crease));
                        color.rgb*=1-bunch*(.06+.06*cos(crease));
                    }
                }
                // Issue weapons run along the X axis in the source file.
                // Naval weapons use the grip frame (Z forward).
                float axial=_Blade>0 ? abs(pos.x) : pos.z;
                o.grind=float2(axial,pos.y+(_Blade>0 ? pos.z : pos.x)*.31);
                // The short pistol cuff surrounds a continuous hand and
                // forearm. Start the cloth 46 mm under its turnback. The
                // hand has no metal pass, so these two varyings are free.
                if(_PistolSleeve>0 && _SkinAxis.w>.5 && color.a>.14 && color.a<.2)
                {
                    float3 axis=normalize(float3(.06,-.10,-1));
                    float3 d=float3(-i.pos.y,i.pos.z,-i.pos.x)-float3(.02837,-.007284,-.106845);
                    float h=dot(d,axis);
                    o.grind=float2(0,(h-.046)*4.6);
                    if(h>.02)
                    {
                        float3 across=normalize(cross(axis,float3(0,1,0)));
                        float angle=dot(normalize(d-axis*h),across);
                        o.grind.x=acos(clamp(angle,-1,1))/PI;
                    }
                }
                o.normal=n;
                o.eye=GetCameraPositionWS()-p;
                o.color=color;
                float3 pan=p-_PanLight.xyz, muzzle=p-_MuzzleLight.xyz;
                float light=_PanLight.w*saturate(1-dot(pan,pan)*38)
                    +_MuzzleLight.w*saturate(1-dot(muzzle,muzzle)*6);
                o.color.rgb+=float3(1,.37,.07)*light;
                // UV1 carries the hand and sleeve. Only the high detail
                // cuffs have the panel stitching laid out separately in UV0.
                o.uv=(color.a>.14 && color.a<.2) || (color.a>.06 && color.a<.10) ? weight.zw : uv;
                if(_InHand>0 && color.a>.084 && color.a<.10) o.uv=uv;
                // The armoury bakes separate steel and honed facets. These
                // don't use the stock map, so carry their distance and polish.
                if(_Blade>0 && color.a>.78)
                    o.uv=float2(abs(pos.x),smoothstep(.58,.70,color.g));
                o.clip=TransformWorldToHClip(p);
                // The compass reuses the cutlass cuff, with its own open hand.
                if(_OpenPalm>0 && color.a>.14 && color.a<.2) o.clip=float4(2,0,0,1);
                // Reserve a shallow depth range for the player's own hand near walls.
                #if UNITY_REVERSED_Z
                o.clip.z=lerp(o.clip.z,o.clip.w,_HandDepthBias);
                #else
                o.clip.z=lerp(o.clip.z,UNITY_NEAR_CLIP_VALUE*o.clip.w,_HandDepthBias);
                #endif
                return o;
            }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma fragment Frag
            float Scuff(float2 p)
            {
                float2 cell=floor(p);
                float3 z=frac(cell.xyx*float3(.1015,.0931,.1731));
                z+=dot(z,z.zyx+13.71);
                return frac((z.x+z.y)*z.z);
            }
            half4 Frag(Output i):SV_Target
            {
                half3 n=normalize(i.normal),v=normalize(i.eye),r=reflect(-v,n);
                float3 world=GetCameraPositionWS()-i.eye;
                // Lit lantern panes carry their own amber glow in the vertex colours.
                if(i.color.a>.225 && i.color.a<.235) return half4(i.color.rgb*1.7,1);
                Light sun=GetMainLight(TransformWorldToShadowCoord(world));
                sun.shadowAttenuation*=PowderSun(world);
                half metal=step(.78,i.color.a);
                half wood=step(.25,i.color.a)-metal;
                half3 paint=i.color.rgb*lerp(1,SAMPLE_TEXTURE2D(_Grain,sampler_Grain,i.uv).rgb,wood);
                if(_OpenPalm>0 && i.color.a>.12 && i.color.a<.14)
                    paint=SAMPLE_TEXTURE2D(_HandSkin,sampler_HandSkin,i.uv).rgb;
                else if(i.color.a>.14 && i.color.a<.2)
                {
                    if(_PistolSleeve>0 && _SkinAxis.w>.5 && i.grind.y>0)
                    {
                        float2 panel=_SleeveUV.xy+saturate(i.grind)*_SleeveUV.zw;
                        paint=SAMPLE_TEXTURE2D(_Weave,sampler_Weave,panel).rgb*clamp(paint.r*1.55,.48,1)*1.32;
                    }
                    else
                    {
                        half3 skin=SAMPLE_TEXTURE2D(_Hands,sampler_Hands,i.uv).rgb;
                        paint=HandAlbedo(skin)*clamp(paint.r/.58,.55,1.05);
                    }
                }
                else if(i.color.a>.06 && i.color.a<.10)
                {
                    float4 swatch=i.color.a<.084 ? _SleeveUV : _CuffUV;
                    paint*=SAMPLE_TEXTURE2D(_Weave,sampler_Weave,swatch.xy+i.uv*swatch.zw).rgb*1.32;
                }
                half ndl=dot(n,sun.direction);
                half light=saturate(ndl*.72h+.28h)*sun.shadowAttenuation;
                half edge=1-saturate(dot(n,v));
                half rim=edge*edge*edge*edge;
                half gleam=saturate(dot(r,sun.direction));
                half3 ambient=lerp(half3(.142,.096,.074),half3(.37,.45,.54),n.y*.5h+.5h);
                half3 diffuse=paint*(ambient+sun.color*(.62h*light));
                half3 c=diffuse+wood*pow(gleam,36)*.16h*light+(.016h+.034h*wood)*rim;
                if(metal>0)
                {
                    // Scratches follow the grinding wheel. Fade subpixel
                    // grooves before they can sparkle at boarding distance.
                    float2 q=i.grind*float2(58,1470);
                    float2 pixel=fwidth(q);
                    float macro=(Scuff(q*float2(.46,.102))-.5)*saturate(1-pixel.y*.073);
                    float polish=(Scuff(q)-.5)*saturate(1-pixel.y*.64);
                    float fine=.6*macro+.4*polish;
                    float h=r.y+.068*fine+.019*sin(i.grind.x*62);
                    half3 sea=lerp(half3(.077,.045,.028),half3(.126,.24,.264),smoothstep(-.75,-.22,h));
                    half3 sky=lerp(half3(1.22,1.17,1.04),half3(.25,.51,.87),smoothstep(.06,.84,h));
                    half3 reflection=lerp(sea,sky,smoothstep(-.06,.096,h));
                    half sunStrip=saturate(1-abs(h-.14)*14);
                    half spec=pow(gleam,86)*sun.shadowAttenuation;
                    half3 sunshine=half3(1.28,1.075,.83)*(sunStrip*sunStrip*.77h+spec*4.21h);
                    half3 alloy=paint*(1+.44*fine);
                    c=alloy*(.113h+reflection*(.68h+.32h*sun.shadowAttenuation)+sunshine)+.13h*diffuse;
                    c+=rim*half3(.32,.36,.42);
                    if(_Blade>0 && i.uv.x>.059 && paint.b>=paint.r*.86 && paint.g>.21)
                    {
                        // A narrow line of daylight runs to the tip, with
                        // the fuller reflecting the deck and the passing sea.
                        half glint=saturate(1-abs(h+.89*i.uv.x-.67)*7.5);
                        half3 flat=.79h*c+half3(.029,.042,.056);
                        half3 bevel=half3(.28,.33,.37)+.78h*c+glint*glint*half3(1.45,1.31,.99);
                        c=lerp(flat,bevel,i.uv.y);
                    }
                }
                c+=DeckSpill(world,n,paint);
                return half4(c,1);
            }
            ENDHLSL
        }

        // The spyglass fade must follow the posed sleeve, including the elbow.
        Pass
        {
            Tags { "LightMode"="SpyglassMask" }
            ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Mask
            half4 Mask(Output input):SV_Target { return 1; }
            ENDHLSL
        }
    }
}
