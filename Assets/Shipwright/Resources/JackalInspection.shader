Shader "Hidden/Shipwright/Jackal"
{
    Properties { _MainTex ("Grain", 2D) = "white" {} }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite On ZTest LEqual
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            #include "TrialCloth.hlsl"
            #include "Sailmaker.hlsl"
            float4x4 _ShipVP;
            float3 _LightDir;
            float4 _Paint;
            float _Cut, _Saddlery, _Canvas;
            sampler2D _MainTex;
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 world : TEXCOORD2;
                half4 cloth : TEXCOORD3;
                half4 finish : COLOR;
            };
            Output Vert(appdata_base v,half4 cloth : TEXCOORD3,half4 finish : COLOR)
            {
                Output o;
                float4 p = mul(unity_ObjectToWorld,v.vertex);
                o.pos = mul(_ShipVP,p);
                o.world = p.xyz;
                o.uv = v.texcoord.xy;
                o.cloth=cloth;
                o.finish=finish;
                o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }
            float4 Frag(Output i) : SV_Target
            {
                if (_Cut>.5)
                {
                    clip(2.32-abs(i.world.x+2.965));
                    clip(-.11-i.world.y);
                    clip(.07-i.world.z);
                    clip(i.world.y+2.49);
                }
                float3 n=normalize(i.normal);
                float3 grain=tex2D(_MainTex,i.uv).rgb;
                if(_Paint.a<.5) grain=.67+.92*dot(grain,float3(.2126,.7152,.0722));
                half3 col=grain*_Paint.rgb;
                if(_Canvas>.5) Sailmaker(i.uv,_Paint.rgb,i.world,col,n);
                float key=saturate(dot(n,_LightDir));
                float rim=saturate(dot(n,normalize(float3(.4,.55,-.8))));
                float3 light=float3(.48,.51,.56)+float3(.84,.79,.67)*key+.22*rim+.08*n.y;
                if(_Saddlery>.5)
                {
                    float metal=step(.78,i.finish.a);
                    float wood=step(.25,i.finish.a)-metal;
                    float3 paint=i.finish.rgb*lerp(1,col,wood);
                    return float4(paint*(light+metal*(.35+.7*pow(key,8))),1);
                }
                return float4(TrialColour(col,i.cloth)*light,1);
            }
            ENDHLSL
        }
    }
}
