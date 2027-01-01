Shader "PirateGame/CannonScar"
{
    Properties { _Bore ("Radii and grain", Vector) = (.185,.148,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-42" "RenderType"="Transparent" }
        Pass
        {
            Cull Back ZWrite Off ZTest LEqual Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Bore;
            CBUFFER_END

            float4 Vert(float3 p:POSITION) : SV_POSITION { return TransformObjectToHClip(p); }

            float splinter(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.103,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }

            half4 Frag(float4 pixel:SV_POSITION):SV_Target
            {
                float2 uv=GetNormalizedScreenSpaceUV(pixel.xy);
                float depth=SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                    depth=lerp(UNITY_NEAR_CLIP_VALUE,1,depth);
                #endif
                float3 world=ComputeWorldSpacePosition(uv,depth,UNITY_MATRIX_I_VP);
                float3 box=TransformWorldToObject(world);
                clip(.5-max(max(abs(box.x),abs(box.y)),abs(box.z)));
                clip(dot(GetCameraPositionWS()-world,TransformObjectToWorldDir(float3(0,0,1))));
                float2 p=box.xy*(2*_Bore.xy+float2(1.34,.62));
                float seed=_Bore.z*6.31;
                float d=(length(p/_Bore.xy)-1)*_Bore.y;
                float fibre=splinter(floor(p*float2(8,158))+seed);
                float chip=splinter(floor(p*float2(51,87))-seed);
                float strand=splinter(float2(floor(p.y*63),seed+sign(p.x)));
                float edge=d+.056*(strand-.5)+.036*(chip-.5);
                float crack=abs(p.y+.016*sin(7*p.x+seed))+.185*max(0,abs(p.x)-_Bore.x);
                float tear=min(edge,crack+.07*(.65-fibre));
                float light=saturate(.52*fibre+.58*chip+.31*strand-.19);
                float3 oak=lerp(float3(.085,.032,.012),float3(.93,.57,.23),light);
                float raw=smoothstep(.003,.037,edge)*(1-smoothstep(.032,.101,tear));
                float shade=(1-smoothstep(.047,.226,edge))*.51;
                float alpha=max(shade,(.73+.27*chip)*(1-smoothstep(.036,.117,tear)));
                alpha*=1-smoothstep(.36,.49,max(abs(box.x),abs(box.y)));
                clip(alpha-.01);
                return half4(lerp(float3(.017,.006,.002),oak,raw),alpha);
            }
            ENDHLSL
        }
    }
}
