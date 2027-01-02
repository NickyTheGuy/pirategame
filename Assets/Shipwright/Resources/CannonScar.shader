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
            #include "HullGrain.hlsl"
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
                float2 grain=_Bore.zw;
                float seed=43*grain.x+91*grain.y;
                float d=(length(p/_Bore.xy)-1)*_Bore.y;
                float fibre=splinter(floor(p*float2(8,158))+seed);
                float chip=splinter(floor(p*float2(51,87))-seed);
                float strand=splinter(float2(floor(p.y*(43+31*grain.y)),seed+sign(p.x)));
                float edge=d+(.036+.061*grain.x)*(strand-.5)+(.022+.039*grain.y)*(chip-.5);
                float2 split=HullSplit(p,_Bore.x,grain,2*fibre-1)*smoothstep(-.02,.042,d);
                float light=saturate(.52*fibre+.58*chip+.31*strand-.19);
                float3 oak=lerp(float3(.085,.032,.012),float3(.93,.57,.23),light);
                float raw=smoothstep(.003,.037,edge)*(1-smoothstep(.032,.101,edge));
                float shade=(1-smoothstep(.047,.226,edge))*.51;
                float alpha=max(shade,(.73+.27*chip)*(1-smoothstep(.036,.117,edge)));
                alpha=max(alpha,max(split.x,split.y));
                alpha*=1-smoothstep(.36,.49,max(abs(box.x),abs(box.y)));
                clip(alpha-.01);
                float3 stain=lerp(float3(.017,.006,.002),oak,raw);
                stain=lerp(stain,float3(.94,.55,.21),split.y);
                return half4(stain*(1-.93*split.x),alpha);
            }
            ENDHLSL
        }
    }
}
