Shader "Pirate Game/Hardwood"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [NoScaleOffset] _BarkDetail("Bark slopes, tone, lichen", 2D) = "gray" {}
        [Normal] _BumpMap("Tangent normals", 2D) = "bump" {}
        _Roughness("Linear roughness", 2D) = "white" {}
        [HideInInspector] _RootGrade("Base gradient", Vector) = (0,0,0,0)
        [HideInInspector] _PlantRange("Card distance", Float) = 0
        [HideInInspector] _WindDelay("Gust phase", Float) = 0

        _LeafTint("Leaf tint", Color) = (1,1,1,1)
        _WindStrength("Trade wind", Range(0,1.5)) = 1
        _Transmission("Blade transmission", Range(0,1)) = 0.54
        [HideInInspector] _Cull("Cull", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Transmission;
        float _WindStrength;
        float _WindDelay;
        float _PlantRange;
        float4 _RootGrade;
        float4 _LeafTint;

        CBUFFER_END
        #include "../IslandFlora/PlantTransition.hlsl"
        float3 Bend(float3 p,float2 uv,out float lean)
        {
            float3 world=TransformObjectToWorld(p);
            float h=max(0,world.y-UNITY_MATRIX_M._m13);
            // Fit the buried rim to the local terrain plane. All passes bend identically.
            world.y+=(dot(p,_RootGrade.xyz)+_RootGrade.w)*(1-smoothstep(.04,1.25,h));
            float t=_Time.y+_WindDelay+.1*UNITY_MATRIX_M._m03+.06*UNITY_MATRIX_M._m23;
            float gust=.63+.24*sin(t*1.53)+.13*sin(t*2.74+.8);
            float phase=dot(mul((float3x3)unity_ObjectToWorld,p).xz,float2(9,13));
            float flex=smoothstep(.45,5.8,h);
            lean=_WindStrength*flex*gust*(.013+.004*sin(1.8*t+phase*.07-h*.5)+.0015*sin(4.2*t+phase*.39));
            float blade=1-step(.5,uv.y);
            float tip=blade*smoothstep(.03,.98,frac(uv.y*4));
            float flutter=(sin(5.2*t+phase*.28)+.42*sin(8.7*t-phase*.12))*tip*gust*flex*_WindStrength;
            return world+float3(-.752,-.38*lean,-.659)*lean*h+float3(-.008,.026,.006)*flutter;
        }
        float4 DepthVert(float3 p:POSITION,float2 uv:TEXCOORD0):SV_POSITION
        {
            float lean;
            return TransformWorldToHClip(Bend(p,uv,lean));
        }
        float3 _LightDirection;
        float4 ShadowVert(float3 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0):SV_POSITION
        {
            float lean;
            float3 world=Bend(p,uv,lean);
            float3 normal=TransformObjectToWorldNormal(n);
            normal*=dot(normal,_LightDirection)<0 ? -1 : 1;
            return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world,normal,_LightDirection)));
        }
        half4 Empty(float4 pos:SV_POSITION):SV_Target { FadePlant(pos); return 0; }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BarkDetail); SAMPLER(sampler_BarkDetail);
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_Roughness); SAMPLER(sampler_Roughness);

            struct Varyings
            {
                float4 clip:SV_POSITION;
                float2 uv:TEXCOORD0;
                float3 world:TEXCOORD1;
                half3 n:TEXCOORD2;
                half4 t:TEXCOORD3;
                float3 local:TEXCOORD4;

            };
            Varyings Vert(float3 p:POSITION, float3 n:NORMAL, float4 t:TANGENT, float2 uv:TEXCOORD0)
            {
                Varyings o;
                float lean;
                o.world=Bend(p,uv,lean);
                o.clip=TransformWorldToHClip(o.world);
                o.uv=uv;

                o.local=p*float3(length(UNITY_MATRIX_M._m00_m10_m20),length(UNITY_MATRIX_M._m01_m11_m21),length(UNITY_MATRIX_M._m02_m12_m22));
                o.n=TransformObjectToWorldNormal(n);
                o.n=normalize(o.n+cross(float3(-.659,0,.752),o.n)*lean);
                o.t=half4(TransformObjectToWorldDir(t.xyz),t.w*GetOddNegativeScale());
                return o;
            }
            // Mesh-local Z follows the stem. Derive the footprint before wrapping
            // the angle, avoiding a blurred line where atan2 changes sign.
            half4 Grain(float2 pos,float2 dx,float2 dy,float turns,float scale)
            {
                float2 repeat=float2(turns,scale);
                return SAMPLE_TEXTURE2D_GRAD(_BarkDetail,sampler_BarkDetail,pos*repeat,dx*repeat,dy*repeat);
            }
            half4 Frag(Varyings i, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                FadePlant(i.clip);
                float2 uv=i.uv;
                half tile=floor(uv.x*4)+4*floor(uv.y*4);
                half blade=1-step(7.5,tile);
                half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
                half rough=SAMPLE_TEXTURE2D(_Roughness,sampler_Roughness,uv).r;
                half3 map=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv));
                half3 N=normalize(i.n), T=normalize(i.t.xyz);
                half3 B=cross(N,T)*i.t.w;
                float dist=distance(i.world,_WorldSpaceCameraPos);
                float strength=(1-blade)*(1-smoothstep(4,12,dist));
                float seam=1-smoothstep(.007,.036,min(uv.x,1-uv.x));
                map.xy*=1-strength*seam;
                N=normalize(T*map.x+B*map.y+N*map.z*IS_FRONT_VFACE(face,1,-1)+half3(0,.042*blade,0));
                float3 p=i.local;
                float3 px=ddx(p),py=ddy(p);
                if(strength>0)
                {
                    float radius=max(.015,length(p.xy));
                    float2 outward=p.xy/radius;
                    float2 across=float2(-outward.y,outward.x);
                    float2 coord=float2(atan2(p.y,p.x)*.15915494,p.z-radius);
                    float3 du=float3(across*(.15915494/radius),0);
                    float3 dv=float3(-outward,1);
                    float2 dx=float2(dot(du,px),dot(dv,px));
                    float2 dy=float2(dot(du,py),dot(dv,py));
                    half4 coarse=Grain(coord,dx,dy,2,.86);
                    half4 fine=Grain(coord+float2(.27,.41),dx,dy,5,1.63);
                    half4 bark=lerp(coarse,fine,.18+.64*smoothstep(.32,1.16,radius));
                    half tone=clamp((bark.b-.485)*2.17,-.86,1.02);
                    half3 colour=lerp(base,half3(.169,.116,.081),max(seam,.28));
                    colour*=1+tone;
                    colour+=half3(.14,.108,.071)*smoothstep(.68,.98,fine.b);
                    colour+=half3(.076,.098,.063)*bark.a;
                    base=lerp(base,colour,strength);
                    rough=lerp(rough,saturate(.79-.24*tone+.16*bark.a),strength);
                    float2 slope=(bark.rg-.5)*2.35;
                    // Rotate slopes without applying the FBX centimetre-to-metre scale.
                    float3 localSlope=float3(across,0)*slope.x+dv*slope.y;
                    float3 grad=TransformObjectToWorldDir(localSlope)*length(localSlope);
                    N=normalize(N+strength*(grad-N*dot(grad,N)));
                }
                half underside=IS_FRONT_VFACE(face,0,1)*blade;
                base*=lerp(half3(1,1,1),half3(1.17,1.12,1.07),underside);
                rough=saturate(rough+.115*underside);
                half3 V=GetWorldSpaceNormalizeViewDir(i.world);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                base*=lerp(half3(1,1,1),_LeafTint.rgb,blade);
                half ao=lerp(1,.76+.24*smoothstep(0,.55,frac(uv.y*4)),blade);
                // Darken sheltered surfaces and vary the foliage at twig scale.
                half tip=saturate(frac(uv.y*4));
                half sunward=saturate(.42+.085*i.local.y);
                half variation=.5+.5*sin(dot(i.local,float3(2.15,3.61,1.27)));
                base*=lerp(lerp(half3(.51,.57,.41),half3(1,1,1),smoothstep(0,.73,i.local.z)),
                    lerp(half3(.77,.83,.78),half3(1.12,1.06,.94),sunward*.63+variation*.37),blade);
                half back=saturate(dot(-N,sun.direction));
                half scatter=.45+.55*pow(saturate(dot(-V,sun.direction)),4);
                half thin=blade*lerp(.48,1,tip)*lerp(1,.65,rough);
                half3 glow=base*half3(1.55,1.18,.52)*thin*_Transmission*scatter*back;
                InputData data=(InputData)0;
                data.positionWS=i.world;
                data.normalWS=N;
                data.viewDirectionWS=V;
                data.shadowCoord=TransformWorldToShadowCoord(i.world);
                data.bakedGI=SampleSH(N)*lerp(.62,.94,saturate(N.y*.5+.5));
                data.shadowMask=half4(1,1,1,1);
                data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=base;
                surface.alpha=1;
                surface.smoothness=1-rough;
                surface.occlusion=ao;
                surface.emission=glow*sun.color*sun.shadowAttenuation*ao;
                return UniversalFragmentPBR(data,surface);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma vertex ShadowVert
            #pragma fragment Empty
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma vertex DepthVert
            #pragma fragment Empty
            ENDHLSL
        }
    }
}
