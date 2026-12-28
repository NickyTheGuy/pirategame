Shader "PirateGame/Spyglass"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+6" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        // Projected eyecup radius, cover, reveal, centre sampling scale.
        float4 _Aperture;
        // Glass radius (m), lip width in glass radii and distance to the grip (m).
        float4 _Eyepiece;
        float _Fade;

        // The mask and lens share the same near-plane bias as the painted hand.
        float4 GripClip(float3 view)
        {
            float4 pos=TransformWViewToHClip(view);
            #if UNITY_REVERSED_Z
                pos.z=lerp(pos.z,pos.w,.59);
            #else
                pos.z=lerp(pos.z,UNITY_NEAR_CLIP_VALUE*pos.w,.59);
            #endif
            return pos;
        }

        float3 Brass(float2 dir, float t)
        {
            // A rounded lip, recessed turning and fine outer knurl.
            float light=dot(dir,float2(-.6,-.8));
            float bevel=clamp((t-.50)*3.6,-1,1);
            float glint=exp2(-42*pow(abs(bevel+.69*light),2));
            float sheen=.54+.24*light+.19*cos(6*dir.x+3*dir.y);
            float groove=1-.80*exp2(-1100*(t-.24)*(t-.24));
            float edge=1-.82*exp2(-650*(t-.79)*(t-.79));
            float lathe=.5+.5*cos(168*atan2(dir.y,dir.x));
            float milled=lerp(1,.53+.47*lathe,smoothstep(.8,.86,t));
            float3 metal=lerp(float3(.29,.091,.012),float3(1.25,.71,.132),saturate(sheen));
            metal*=groove*edge*milled;
            metal+=float3(1,.82,.4)*(glint*.88+.52*exp2(-900*(t-.155)*(t-.155)));
            return metal*smoothstep(.0,.11,t)*(1-.68*smoothstep(.91,1,t));
        }

        // Both sides of the handoff use the same ray field. The last ray
        // remains inside the source, even with the dispersion at the rim.
        float2 LensRay(float2 uv,float curve)
        {
            return .5+(uv-.5)*(_Aperture.w+.217*curve);
        }

        float3 Coating(float3 scene,float2 dir,float r,float curve)
        {
            float fresnel=curve*curve;
            float reflection=saturate(dot(dir,float2(-.71,-.71)));
            scene*=1-.46*fresnel;
            scene+=float3(.15,.34,.4)*(fresnel*(.15+.55*reflection));
            scene+=float3(.32,.54,.55)*reflection*exp2(-4000*(r-.964)*(r-.964));
            return scene*(1-.83*smoothstep(.984,1,r));
        }
        ENDHLSL

        // The moving, convex eye lens. Trace the view ray into crown glass
        // and project its intersection with a plane behind the eyepiece.
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex EyeVert
            #pragma fragment EyeFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"

            struct GlassVertex
            {
                float4 clip:SV_POSITION;
                float3 view:TEXCOORD0;
                float2 disc:TEXCOORD1;
                float2 centre:TEXCOORD2;
            };

            GlassVertex EyeVert(float3 position:POSITION)
            {
                GlassVertex o;
                o.view=TransformWorldToView(TransformObjectToWorld(position));
                o.disc=position.xy/_Eyepiece.x;
                float4 origin=ComputeScreenPos(TransformObjectToHClip(float3(0,0,-_Eyepiece.z)));
                o.centre=origin.xy/origin.w;
                o.clip=GripClip(o.view);
                return o;
            }

            // Defocus only the moving lens. A disk of rays follows its projected
            // size, closing down as the eye settles behind the draw tube.
            float3 Defocus(float2 uv,float2 spread)
            {
                float3 sum=SampleSceneColor(uv);
                [unroll] for(int j=1;j<=28;j++)
                {
                    float angle=j*2.39996323;
                    float2 tap=float2(cos(angle),sin(angle))*sqrt(j/28.0);
                    sum+=SampleSceneColor(uv+tap*spread);
                }
                return sum/29;
            }

            half4 EyeFrag(GlassVertex i):SV_Target
            {
                float2 screen=GetNormalizedScreenSpaceUV(i.clip);
                float2 radial=(screen-i.centre)*_ScaledScreenParams.xy;
                float2 dir=radial/max(length(radial),1);
                float r=length(i.disc);
                if(r>1) return half4(Brass(dir,saturate((r-1)/_Eyepiece.y)),1);

                float3 n=TransformWorldToViewDir(TransformObjectToWorldNormal(float3(i.disc*.316,-1)));
                float3 incident=normalize(i.view);
                float3 ray=refract(incident,n,1.0/1.52);
                float4 projected=TransformWViewToHClip(i.view+.048*ray);
                float2 uv=projected.xy/projected.w*.5+.5;
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y=1-uv.y;
                #endif
                float cover=_Aperture.y;
                // Use the projected circle as the eye settles behind the curved glass.
                r=lerp(r,saturate(length(radial)/(_Aperture.x*_ScaledScreenParams.y)),cover);
                float curve=r*r*r*r*r*r;
                float2 radiusUV=.5*_Eyepiece.x*abs(float2(UNITY_MATRIX_P._m00,UNITY_MATRIX_P._m11))/-i.view.z;
                float3 scene=Defocus(lerp(uv,LensRay(screen,curve),cover),radiusUV*.21*(1-cover));

                // Cool transmitted light under a bright crescent of sky. The
                // reflection moves over the curved surface as the wrist turns.
                float3 reflected=reflect(incident,n);
                float3 sky=normalize(float3(-.46,.63,.71));
                float alignment=saturate(dot(reflected,sky));
                float grazing=pow(1-saturate(dot(-incident,n)),3);
                float3 glass=scene*float3(.13,.35,.44)*(1-.74*curve);
                glass+=float3(.018,.074,.10)*(.40+.60*reflected.y+grazing);
                float3 local=TransformWorldToViewDir(TransformObjectToWorldDir(float3(i.disc,0),false));
                float facing=saturate(dot(local.xy,float2(-.6,.8))/max(r,.001));
                float arc=exp2(-340*(r-.795)*(r-.795))*(.32*pow(facing,10)+.68*pow(alignment,19));
                glass+=float3(.62,.92,1)*(.22*pow(alignment,6)+.90*arc);
                glass+=float3(.06,.44,.48)*curve*saturate(-reflected.y+.12);
                glass*=1-.84*smoothstep(.89,1,r);
                return half4(lerp(glass,Coating(scene,dir,r,curve),cover),1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode"="SpyglassComposite" }
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            TEXTURE2D_X(_SpyglassMask);

            float4 Frag(Varyings input) : SV_Target
            {
                float2 uv=input.texcoord;
                float2 size=_BlitTexture_TexelSize.zw;
                float2 offset=(uv-.5)*size;
                float distancePx=length(offset);
                float cover=_Aperture.y, reveal=_Aperture.z;
                // The clear diameter, excluding the metal, is 95% of the short side.
                float opening=_Aperture.x*size.y;
                float radius=lerp(opening,.475*min(size.x,size.y),reveal);
                // Start at the projected width of the actual brass face. As the
                // view opens, ease its thickness down while both edges grow.
                float remaining=1-reveal;
                float width=lerp(radius*.042,opening*_Eyepiece.y,remaining*remaining*remaining);
                float edge=distancePx-radius;
                if(cover>=1 && edge>width+1) return float4(0,0,0,1);

                float2 dir=offset/max(distancePx,1);
                float r=saturate(distancePx/radius);
                float r2=r*r;
                float curve=r2*r2*r2;
                // Before contact the mesh already contains a refracted image.
                float2 ray=reveal>0 ? LensRay(uv,curve) : uv;
                float3 scene=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,ray,0).rgb;
                if(reveal>0 && edge<1)
                {
                    float2 fringe=dir*(curve*1.45)/size;
                    scene.r=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,ray+fringe,0).r;
                    scene.b=SAMPLE_TEXTURE2D_X_LOD(_BlitTexture,sampler_LinearClamp,ray-fringe,0).b;
                    scene=Coating(scene,dir,r,curve);
                }
                // Keep the hand and instrument above the uniform black scrim.
                float held=SAMPLE_TEXTURE2D_X_LOD(_SpyglassMask,sampler_PointClamp,uv,0).r;
                float3 faded=scene*(1-_Fade*(1-held));
                if(cover<=0) return float4(faded,1);
                float3 inside=lerp(faded,scene,cover);
                if(edge<=-.5) return float4(inside,1);
                // While aligned both passes shade the same annulus, including its grooves.
                float3 outside=faded*(1-held*cover);
                if(edge<width+.5)
                    outside+=Brass(dir,saturate(edge/width))*cover*saturate(width+.5-edge);
                scene=lerp(inside,outside,saturate(edge+.5));
                return float4(scene,1);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode"="SpyglassMask" }
            ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex MaskVert
            #pragma fragment MaskFrag

            float4 MaskVert(float3 position:POSITION):SV_POSITION
            {
                return GripClip(TransformWorldToView(TransformObjectToWorld(position)));
            }

            half4 MaskFrag():SV_Target { return 1; }
            ENDHLSL
        }
    }
}
