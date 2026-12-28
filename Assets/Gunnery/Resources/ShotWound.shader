Shader "PirateGame/ShotWound"
{
    Properties
    {
        _Seed ("Stain variation", Float) = 0
        _HitAt ("Impact time", Float) = 0
        _Stroke ("Blade angle", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-30" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Offset -1, -1 Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Seed;
                float _HitAt;
                float _Stroke;
            CBUFFER_END
            struct Varyings { float4 clipPosition:SV_POSITION; float3 p:TEXCOORD0; };
            Varyings Vert(float3 p:POSITION,float3 uv:TEXCOORD0)
            {
                Varyings o;
                o.clipPosition=TransformObjectToHClip(p);
                o.p=uv;
                return o;
            }
            float hash(float2 p)
            {
                float3 q=frac(p.xyx*float3(.1031,.103,.0973));
                q+=dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            float noise(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                    lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            // A thread of blood follows the weave. Its rounded leading bead
            // moves down the garment, then stops and darkens with the stain.
            float Run(float2 p,float age,float seed,float lengthCm,float weave)
            {
                float front=lengthCm*smoothstep(0,1.48,age);
                float dx=p.x+.21*sin(p.y*.67+seed)+.07*p.y*sin(seed);
                float bead=1-smoothstep(.24,.53,length(float2(dx,p.y+front)));
                float stream=(1-smoothstep(.11,.36,abs(dx)+weave*.09))*step(-front,p.y)*step(p.y,0);
                return max(bead,stream)*smoothstep(0,.13,age);
            }
            half4 Blade(float2 p,float age,float weave,float blot,float depth,float2 offset)
            {
                bool jab=_Stroke==90;
                float angle=radians(jab ? 58 : _Stroke);
                float2 axis=float2(cos(angle),sin(angle));
                float2 q=float2(dot(p,axis),dot(p,float2(-axis.y,axis.x)));
                float span=(jab ? 2.1 : 13.6)*lerp(.75,1,smoothstep(0,.066,age));
                float endFade=saturate(1-abs(q.x)/span);
                float slit=abs(q.y+.46*(blot-.5)+.12*(weave-.5));
                float width=(jab ? .81 : .58)*sqrt(endFade);
                float seam=(1-smoothstep(width,width+.22,slit))*smoothstep(0,.1,endFade);
                float wet=Run(p,age-.045,_Seed,19,weave);
                if(!jab)
                {
                    wet=max(wet,Run(p-axis*6.5,age-.23,_Seed+2,9,weave));
                    wet=max(wet,Run(p+axis*5,age-.41,_Seed+4,12,weave));
                }
                float spread=lerp(.23,1,smoothstep(0,1.1,age));
                float edge=length(float2(max(abs(q.x)-span*.73,0),q.y))+
                    (blot-.5)*3.4+(weave-.5)*.84;
                float soak=1-smoothstep(1.7*spread,4.7*spread,edge);
                float2 cell=p*.86+offset;
                float fleck=step(.84,hash(floor(cell)))*(1-smoothstep(.035,.19,length(frac(cell)-.5)))
                    *(1-smoothstep(3,9,edge));
                float alpha=max(max(.83*soak,wet),max(.92*fleck,seam))*(1-smoothstep(.078,.123,depth));
                clip(alpha-.015);
                float fresh=1-smoothstep(1.7,6,age);
                float3 col=lerp(float3(.048,.001,.003),float3(.31,.004,.007),blot);
                col=lerp(col,float3(.42,.008,.012)*(.54+.46*fresh),max(seam,wet)*(.74+.26*weave));
                col=lerp(col,float3(.05,.0008,.002),seam*(1-smoothstep(0,.32,slit)));
                col+=float3(.24,.045,.032)*fresh*wet*smoothstep(.54,.81,weave);
                return half4(col,alpha);
            }
            half4 Frag(Varyings i):SV_Target
            {
                // Coordinates in centimetres on the moving cloth.
                float age=_Time.y-_HitAt;
                clip(age);
                float2 p=i.p.xy*100;
                float depth=abs(i.p.z);
                clip(min(13.5-depth*100,(_Stroke!=0 ? 21 : 12)-abs(p.x)));
                float2 offset=float2(_Seed,_Seed*.51);
                float weave=noise(p*3.8+offset);
                float blot=noise(p*.46+offset)*.72+noise(p*1.46-offset)*.28;
                if(_Stroke!=0) return Blade(p,age,weave,blot,depth,offset);
                float2 q=p+float2(0,1.35);
                float edge=length(q*float2(1,.84))+(blot-.5)*5.4+(weave-.5)*1.12;
                float spread=lerp(.3,1,smoothstep(0,.62,age));
                float soak=1-smoothstep(4.6*spread,7.75*spread,edge);
                float run=abs(p.x+.27*sin(p.y*.57+_Seed)+.17*p.y);
                float drip=(1-smoothstep(.18,.55,run+weave*.22))*smoothstep(-17,-12,p.y)*step(p.y,0)
                    *smoothstep(-.15,.08,age+p.y*.062);
                float2 cell=p*.93+offset;
                float speck=hash(floor(cell));
                float2 speckCentre=.22+.56*float2(hash(floor(cell)+9),hash(floor(cell)-7));
                float drop=(1-smoothstep(.03,.12+.17*speck,length(frac(cell)-speckCentre)))*step(.73,speck)
                    *(1-smoothstep(7,11,length(q)));
                float r=length(p)+.34*(weave-.5)+.52*(blot-.5);
                float split=1-smoothstep(1.12,1.42,r);
                float hole=1-smoothstep(.68,1.04,r);
                float alpha=max(max(soak*.96,drip*.96),max(drop*.9,split))*(1-smoothstep(.096,.135,depth));
                clip(alpha-.014);
                float3 stain=lerp(float3(.045,.0006,.002),float3(.235,.003,.006),blot*.68+weave*.32);
                stain*=1-.52*soak;
                float3 rim=lerp(float3(.06,.008,.004),float3(.26,.075,.025),weave);
                float3 col=lerp(stain,rim,split*.65);
                col=lerp(col,float3(.002,.0004,.0009),hole);
                return half4(col,alpha);
            }
            ENDHLSL
        }
    }
}
