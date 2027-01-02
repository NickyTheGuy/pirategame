Shader "Pirate Game/Tropical Shrub"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [Normal] _BumpMap("Tangent normals", 2D) = "bump" {}
        _Roughness("Linear roughness", 2D) = "white" {}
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
        float4 _LeafTint;

        CBUFFER_END
        #include "../IslandFlora/PlantTransition.hlsl"
        float3 Bend(float3 p,out float lean)
        {
            float3 world=TransformObjectToWorld(p);
            float h=max(0,world.y-UNITY_MATRIX_M._m13);
            float t=_Time.y+_WindDelay+.1*UNITY_MATRIX_M._m03+.06*UNITY_MATRIX_M._m23;
            float gust=.63+.24*sin(t*1.53)+.13*sin(t*2.74+.8);
            float phase=dot(mul((float3x3)unity_ObjectToWorld,p).xz,float2(9,13));
            lean=_WindStrength*min(1,h)*gust*(.033+.014*sin(3.2*t+phase*.28-h*2));
            return world+float3(-.752,-.38*lean,-.659)*lean*h;
        }
        float4 DepthVert(float3 p:POSITION):SV_POSITION
        {
            float lean;
            return TransformWorldToHClip(Bend(p,lean));
        }
        float3 _LightDirection;
        float4 ShadowVert(float3 p:POSITION,float3 n:NORMAL):SV_POSITION
        {
            float lean;
            float3 world=Bend(p,lean);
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

            };
            Varyings Vert(float3 p:POSITION, float3 n:NORMAL, float4 t:TANGENT, float2 uv:TEXCOORD0)
            {
                Varyings o;
                float lean;
                o.world=Bend(p,lean);
                o.clip=TransformWorldToHClip(o.world);
                o.uv=uv;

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
                half tile=floor(uv.x*8)+8*floor(frac(uv.y*4)*2);
                half blade=1-step(10.5,tile);
                half3 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
                half rough=SAMPLE_TEXTURE2D(_Roughness,sampler_Roughness,uv).r;
                half3 map=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,uv));
                half3 N=normalize(i.n), T=normalize(i.t.xyz);
                half3 B=cross(N,T)*i.t.w;
                N=normalize(T*map.x+B*map.y+N*map.z*IS_FRONT_VFACE(face,1,-1)+half3(0,.042*blade,0));
                half underside=IS_FRONT_VFACE(face,0,1)*blade;
                base*=lerp(half3(1,1,1),half3(1.17,1.12,1.07),underside);
                rough=saturate(rough+.115*underside);
                half3 V=GetWorldSpaceNormalizeViewDir(i.world);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                base*=lerp(half3(1,1,1),_LeafTint.rgb,blade);
                half ao=lerp(1,.76+.24*smoothstep(0,.55,frac(uv.y*8)),blade);
                half back=saturate(dot(-N,sun.direction));
                half scatter=.45+.55*pow(saturate(dot(-V,sun.direction)),4);
                half thin=(1-step(12.5,tile))*lerp(1,.65,rough);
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
