Shader "Pirate Game/Coastal Palm"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [Normal] _BumpMap("Tangent normals", 2D) = "bump" {}
        _Roughness("Linear roughness", 2D) = "white" {}
        [HideInInspector] _PlantRange("Card distance", Float) = 0
        [HideInInspector] _WindDelay("Gust phase", Float) = 0
        [HideInInspector] _CrownHeight("Crown height", Float) = 7.4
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
        float _CrownHeight;
        CBUFFER_END
        #include "../IslandFlora/PlantTransition.hlsl"
        // The broadest Ocean.Wind band advances toward negative X and Z in sea space.
        float3 Bend(float3 p, float2 frond, float2 blade, out float lean)
        {
            float3 world=TransformObjectToWorld(p);
            float3 delta=mul((float3x3)unity_ObjectToWorld,p);
            float h=saturate(length(delta)/_CrownHeight);
            if(frond.x>0) h=1;
            float t=_Time.y+_WindDelay;
            float a=frond.y*6.283185;
            float s=frond.x;
            float u=blade.x;
            float arrival=t+.17*dot(delta.xz,float2(.752,.659));
            float gust=.64+.24*sin(arrival*1.53)+.13*sin(arrival*2.74+.8);
            float rocking=.096+.055*sin(t*1.53-.45)+.029*sin(t*2.74);
            float phase=arrival*3.8+a-1.8*s;
            float swing=s*s*(.27*gust+.115*sin(phase)+.052*sin(6.1*arrival+a));
            float ripple=blade.y*6.283185-2.4*u;
            float flutter=u*u*gust*(.10*sin(12.7*arrival+ripple)+.04*sin(20.3*arrival+ripple*2));
            float heave=s*s*(.18*sin(phase+.7)+.12*gust*sin(a)+.054*sin(7.1*arrival-2*a));
            lean=_WindStrength*(.023*h+swing*.31+flutter*2.7);
            float3 drift=float3(-.752,0,-.659)*(h*h*rocking+swing+.13*u*u*gust+flutter);
            drift.y=heave+flutter;
            return world+_WindStrength*drift;
        }
        float4 DepthVert(float3 p:POSITION,float2 f:TEXCOORD1,float2 b:TEXCOORD2):SV_POSITION
        {
            float lean;
            return TransformWorldToHClip(Bend(p,f,b,lean));
        }
        float3 _LightDirection;
        float4 ShadowVert(float3 p:POSITION,float3 n:NORMAL,float2 f:TEXCOORD1,float2 b:TEXCOORD2):SV_POSITION
        {
            float lean;
            float3 world=Bend(p,f,b,lean);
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
                float crownTag:TEXCOORD5;
            };
            Varyings Vert(float3 p:POSITION, float3 n:NORMAL, float4 t:TANGENT, float2 uv:TEXCOORD0, float2 f:TEXCOORD1, float2 b:TEXCOORD2)
            {
                Varyings o;
                float lean;
                o.world=Bend(p,f,b,lean);
                o.clip=TransformWorldToHClip(o.world);
                o.uv=uv;
                o.crownTag=-b.y;
                o.local=p*float3(length(UNITY_MATRIX_M._m00_m10_m20),length(UNITY_MATRIX_M._m01_m11_m21),length(UNITY_MATRIX_M._m02_m12_m22));
                o.n=TransformObjectToWorldNormal(n);
                o.n=normalize(o.n+cross(float3(-.659,0,.752),o.n)*lean);
                o.t=half4(TransformObjectToWorldDir(t.xyz),t.w*GetOddNegativeScale());
                return o;
            }
            half4 Frag(Varyings i, FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target
            {
                FadePlant(i.clip);
                float2 uv=i.uv;
                half blade=step(.5,uv.x)*(1-step(.875,uv.x));
                half bark=1-step(.5,uv.x);
                half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
                half rough=SAMPLE_TEXTURE2D(_Roughness,sampler_Roughness,uv).r;
                rough=lerp(rough,.82,step(.9375,uv.x));
                // Negative blade phases mark static crown details. Ordinary leaves use [0,1].
                if(i.crownTag>2)
                {
                    half straw=saturate(i.crownTag-2);
                    base=lerp(half3(.27,.124,.039),half3(.82,.57,.26),straw)*(.63+.98*base.r);
                }
                else if(i.crownTag>0)
                {
                    half age=i.crownTag;
                    half3 green=half3(.34,.72,.55);
                    half3 gold=half3(1.88,1.03,.84);
                    base*=lerp(green,gold,age);
                    float longitude=(uv.x-.90625)*109.27;
                    half streak=sin(longitude*6+uv.y*2+age*24)*.04;
                    half scar=smoothstep(.91,1,cos(longitude*3+age*21+uv.y*3));
                    base*=1+streak-.22*scar*smoothstep(.44,.97,uv.y);
                    base=lerp(half3(.096,.042,.012),base,smoothstep(.018,.043+age*.025,uv.y+.008*streak));
                    rough=.41+.18*age;
                }
                half3 map=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv));
                half3 N=normalize(i.n), T=normalize(i.t.xyz);
                half3 B=cross(N,T)*i.t.w;
                N=normalize(T*map.x+B*map.y+N*map.z*IS_FRONT_VFACE(face,1,-1));
                half3 V=GetWorldSpaceNormalizeViewDir(i.world);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                float height=length(i.local);
                half root=1-smoothstep(.04,.85,height);
                half exposure=lerp(.48,1,smoothstep(0,.65,uv.y));
                half ao=lerp(1,exposure,blade)*(1-.42*root);
                base*=lerp(half3(1,1,1),half3(.41,.39,.28),root*bark);
                base*=lerp(1,.82+.18*exposure,blade);
                base*=1+.085*sin(height*4.7+i.local.x*3)*bark;
                half back=saturate(dot(-N,sun.direction));
                half scatter=.45+.55*pow(saturate(dot(-V,sun.direction)),4);
                half thin=blade*(1-.5*step(.8125,uv.x));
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
