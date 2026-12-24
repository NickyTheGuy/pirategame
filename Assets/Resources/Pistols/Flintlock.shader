Shader "PirateGame/Flintlock"
{
    Properties { _Grain("Stock",2D)="white"{} _InHand("First person",Float)=0 }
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
            TEXTURE2D(_Grain);
            SAMPLER(sampler_Grain);
            CBUFFER_START(UnityPerMaterial)
            float _InHand;
            CBUFFER_END
            struct Output { float4 clip:SV_POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; float3 normal:TEXCOORD1; float3 eye:TEXCOORD2; };
            Output Vert(float3 pos:POSITION,float3 normal:NORMAL,float4 color:COLOR,float2 uv:TEXCOORD0)
            {
                Output o;
                float3 p=TransformObjectToWorld(pos);
                o.normal=TransformObjectToWorldNormal(normal);
                o.eye=GetCameraPositionWS()-p;
                o.color=color;
                o.uv=uv;
                o.clip=TransformWorldToHClip(p);
                // Reserve a shallow depth range for the player's own hand near walls.
                #if UNITY_REVERSED_Z
                o.clip.z=lerp(o.clip.z,o.clip.w,.59*_InHand);
                #else
                o.clip.z=lerp(o.clip.z,UNITY_NEAR_CLIP_VALUE*o.clip.w,.59*_InHand);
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
                return half4(c,1);
            }
            ENDHLSL
        }
    }
}
