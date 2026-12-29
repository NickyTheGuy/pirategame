Shader "PirateGame/Flintlock"
{
    Properties
    {
        _Grain("Stock",2D)="white"{}
        _Hands("Hands",2D)="white"{}
        _HandSkin("Player skin",2D)="white"{}
        _Weave("Sleeves",2D)="white"{}
        _InHand("First person",Float)=0
        [HideInInspector] _Blade("Cutlass or sabre",Float)=0
        [HideInInspector] _HandDepthBias("First person depth bias",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+5" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "../../Shipwright/HandSkin.hlsl"
            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            TEXTURE2D(_Hands);
            SAMPLER(sampler_Hands);
            TEXTURE2D(_Weave);
            SAMPLER(sampler_Weave);
            CBUFFER_START(UnityPerMaterial)
            float _InHand, _HandDepthBias, _Blade;
            float3 _Pivot;
            float4 _Pull;
            float4 _PanLight, _MuzzleLight;
            float4 _Wrist, _Forearm, _Elbow, _CuffRotation;
            float4 _SkinAxis, _SkinRotation;
            float4 _RodCentre, _RodAxis, _UpperRotation;
            float3 _Pose;
            CBUFFER_END
            struct Output { float4 clip:SV_POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; float3 normal:TEXCOORD1; float3 eye:TEXCOORD2; };
            float3 Turn(float3 v,float4 q)
            {
                float3 t=2*cross(q.xyz,v);
                return v+q.w*t+cross(q.xyz,t);
            }
            Output Vert(float3 pos:POSITION,float3 normal:NORMAL,float4 color:COLOR,float2 uv:TEXCOORD0,float4 weight:TEXCOORD1,
                float3 reach:TEXCOORD2,float3 reachN:TEXCOORD3,float3 pinch:TEXCOORD4,float3 pinchN:TEXCOORD5,
                float3 grip:TEXCOORD6,float3 gripN:TEXCOORD7)
            {
                Output o;
                pos+=reach*_Pose.x+pinch*_Pose.y+grip*_Pose.z;
                normal+=(reachN-normal)*_Pose.x+(pinchN-normal)*_Pose.y+(gripN-normal)*_Pose.z;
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
                    // A tapered wrist and a little exposed skin before the linen.
                    float3 radial=d-axis*along;
                    float3 fit=d+_Wrist.w*(axis*(cloth*.026)-radial*(.16+.067*cloth));
                    // Blend rotations, not endpoints. A straight lerp of the
                    // positions pinches the wrist as the forearm turns over.
                    rotation*=rotation.w<0 ? -1 : 1;
                    float4 wristTurn=normalize(lerp(float4(0,0,0,1),rotation,weight.y));
                    p=_Wrist.xyz+Turn(lerp(d,fit,weight.y),wristTurn);
                    n=Turn(n,wristTurn);
                    if(cloth>.5 && along>.14)
                    {
                        // The extended close sleeve has rings on both sides
                        // of the elbow. Bend the upper section to the shoulder.
                        float3 forearmDir=Turn(axis,rotation);
                        float lengthToJoint=distance(_Elbow.xyz,_Wrist.xyz);
                        float past=along-_Elbow.w;
                        // Round the elbow with a quadratic arc between the
                        // straight portions. Rotate the cross section along
                        // the tangent so flexion preserves sleeve volume.
                        float span=.113;
                        float bend=saturate(.5+.5*past/span)*_InHand;
                        float height=lerp(.166,lengthToJoint,(along-.14)/(_Elbow.w-.14));
                        float upper=(span*bend*bend+max(0,past-span))*_InHand;
                        float3 tangent=Turn(forearmDir,_UpperRotation);
                        float3 pivot=_Wrist.xyz+forearmDir*(height-upper)+tangent*(upper*1.22);
                        float4 twist=normalize(lerp(float4(0,0,0,1),_UpperRotation,bend));
                        float3 fold=Turn(Turn(radial*.773,rotation),twist);
                        float3 bent=pivot+fold;
                        p=lerp(p,bent,_Wrist.w);
                        n=lerp(n,Turn(n,twist),_Wrist.w);
                        // Small linen gathers where the forearm bends.
                        float crease=along*126+dot(radial,float3(19,24,16));
                        float bunch=saturate(1-abs(past)*7.5)*_Wrist.w;
                        n+=forearmDir*(.135*bunch*sin(crease));
                        color.rgb*=1-bunch*(.06+.06*cos(crease));
                    }
                }
                o.normal=n;
                o.eye=GetCameraPositionWS()-p;
                o.color=color;
                float3 pan=p-_PanLight.xyz, muzzle=p-_MuzzleLight.xyz;
                float light=_PanLight.w*saturate(1-dot(pan,pan)*38)
                    +_MuzzleLight.w*saturate(1-dot(muzzle,muzzle)*6);
                o.color.rgb+=float3(1,.37,.07)*light;
                // UV1 carries the texture coordinates for the gun hand and sleeve.
                o.uv=(color.a>.14 && color.a<.2) || (color.a>.06 && color.a<.10) ? weight.zw : uv;
                // The armoury bakes separate steel and honed facets. These
                // don't use the stock map, so carry their distance and polish.
                if(_Blade>0 && color.a>.78)
                    o.uv=float2(abs(pos.x),smoothstep(.58,.70,color.g));
                o.clip=TransformWorldToHClip(p);
                // Reserve a shallow depth range for the player's own hand near walls.
                #if UNITY_REVERSED_Z
                o.clip.z=lerp(o.clip.z,o.clip.w,_HandDepthBias);
                #else
                o.clip.z=lerp(o.clip.z,UNITY_NEAR_CLIP_VALUE*o.clip.w,_HandDepthBias);
                #endif
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                half3 n=normalize(i.normal),v=normalize(i.eye),r=reflect(-v,n);
                Light sun=GetMainLight();
                half metal=step(.78,i.color.a);
                half wood=step(.25,i.color.a)-metal;
                half3 paint=i.color.rgb*lerp(1,SAMPLE_TEXTURE2D(_Grain,sampler_Grain,i.uv).rgb,wood);
                if(i.color.a>.14 && i.color.a<.2)
                {
                    half3 skin=SAMPLE_TEXTURE2D(_Hands,sampler_Hands,i.uv).rgb;
                    paint=HandAlbedo(skin)*clamp(paint.r/.58,.55,1.05);
                }
                else if(i.color.a>.06 && i.color.a<.10)
                {
                    float2 cell=i.color.a<.084 ? float2(0,0) : float2(3,0);
                    paint*=SAMPLE_TEXTURE2D(_Weave,sampler_Weave,(cell+i.uv)*.25).rgb*1.32;
                }
                half light=saturate(dot(n,sun.direction)*.62+.38);
                half3 sky=lerp(half3(.35,.24,.16),half3(.48,.67,.87),saturate(r.y+.45));
                half rim=pow(1-saturate(dot(n,v)),4);
                half band=exp2(-32*(r.y-.35)*(r.y-.35));
                half spec=pow(saturate(dot(r,sun.direction)),36);
                half3 ambient=lerp(half3(.18,.13,.11),half3(.39,.45,.55),n.y*.5+.5);
                half3 diffuse=paint*(ambient+sun.color*(.53*light));
                half3 reflectance=sky+half3(1,.9,.75)*(band*1.3+spec*2);
                half3 c=lerp(diffuse,.32*diffuse+paint*reflectance,metal);
                c+=wood*(spec*.15+.016*band)+(.022+.10*metal+.03*wood)*rim;
                if(_Blade>0 && metal>0 && i.uv.x>.059 && paint.b>=paint.r*.86 && paint.g>.21)
                {
                    // Keep the flat cool against timber. A short reflection
                    // travels along the bevel as the wrist rolls in the sun.
                    half glint=saturate(1-abs(r.y+.93*i.uv.x-.67)*4.2);
                    half3 flat=c*half3(.39,.52,.67)+half3(.024,.044,.064);
                    half3 edge=half3(.66,.82,.97)+.30*c+glint*glint*half3(.94,.82,.61);
                    c=lerp(flat,edge,i.uv.y);
                }
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
