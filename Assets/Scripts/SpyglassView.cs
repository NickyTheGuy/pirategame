using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace PirateGame
{
    // One reversible motion. Once the eyecup is square to the camera its
    // projected opening becomes the aperture of the full-screen lens.
    internal sealed class SpyglassView : ScriptableRenderPass
    {
        internal const float RaiseSeconds=.72f, LowerSeconds=.64f;
        const float Lead=.12f, Aligned=.60f, AtEye=.74f;
        const float FieldOfView=27, CentreScale=.82f;
        readonly Camera eyes;
        readonly UniversalAdditionalCameraData cameraData;
        CameraOverrideOption previousColour;
        readonly Transform grip;
        readonly Material paint, lens;
        readonly Mesh instrument;
        float progress, walkFov;
        internal bool Active => progress>0;
        internal bool AtFullZoom => progress>=1;
        internal bool InFrame => grip.gameObject.activeSelf;

        internal SpyglassView(Camera camera,int face)
        {
            eyes=camera;
            cameraData=camera.GetUniversalAdditionalCameraData();
            grip=new GameObject("Spyglass").transform;
            grip.SetParent(camera.transform,false);
            grip.gameObject.SetActive(false);
            // Draw the instrument after the scene copy, including its hand.
            // Otherwise both would appear in their own refracted image.
            paint=FirearmView.HandMaterial(face,true);
            paint.renderQueue=(int)RenderQueue.Transparent+5;
            FirearmView.Mount("Cutlasses/Grip",grip,paint);
            instrument=SpyglassModel.Build();
            grip.gameObject.AddComponent<MeshFilter>().sharedMesh=instrument;
            var barrel=grip.gameObject.AddComponent<MeshRenderer>();
            lens=new Material(Resources.Load<Shader>("Spyglass"));
            barrel.sharedMaterials=new[] { paint,lens };
            barrel.shadowCastingMode=ShadowCastingMode.Off;
            barrel.receiveShadows=false;
            // The reflection camera excludes the UI layer.
            foreach(var part in grip.GetComponentsInChildren<MeshRenderer>(true))
                part.gameObject.layer=LayerMask.NameToLayer("UI");

            // Apply black after bloom so bright rigging cannot bleed beyond the rim.
            renderPassEvent=RenderPassEvent.AfterRenderingPostProcessing;
            requiresIntermediateTexture=true;
        }

        static float Ease(float t,float start,float end) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));

        internal void Move(bool held,float dt)
        {
            if(!Active)
            {
                if(!held || dt<=0) return;
                walkFov=eyes.fieldOfView;
                previousColour=cameraData.requiresColorOption;
            }
            if(held && AtFullZoom) return;
            if(!held && dt>=progress*LowerSeconds) { Lower(); return; }
            progress=Mathf.MoveTowards(progress,held ? 1 : 0,dt/(held ? RaiseSeconds : LowerSeconds));

            // The edges start closing before the hand lifts. Reversing this
            // same clock keeps the final part of the fade after it drops.
            float travel=Mathf.InverseLerp(Lead,1,progress);
            float fade=Ease(progress,0,Mathf.Lerp(Lead,1,AtEye));
            // Leave enough scene outside the old 27-degree view to bend the
            // perimeter without stretching a row of pixels across the rim.
            float halfAngle=Mathf.Tan(FieldOfView*Mathf.Deg2Rad*.5f)/CentreScale;
            eyes.fieldOfView=Mathf.Lerp(walkFov,2*Mathf.Atan(halfAngle)*Mathf.Rad2Deg,Ease(travel,.53f,.98f));

            SetModel(travel>0 && travel<=AtEye);
            float align=Ease(travel,.18f,Aligned);
            float approach=Mathf.InverseLerp(Aligned,AtEye,travel);
            float distance=Mathf.Lerp(.36f,.26f,Ease(travel,0,Aligned))-.06f*approach;
            if(grip.gameObject.activeSelf)
            {
                float side=Mathf.Min(1,eyes.aspect/1.35f);
                var palm=new Vector3(.29f*side*(1-align),
                    -.55f*(1-Ease(travel,-.10f,.52f)),distance);
                grip.SetLocalPositionAndRotation(palm,
                    Quaternion.Euler(-22*(1-align),-48*side*(1-align),Mathf.Lerp(-118,-133,align)));
            }

            float opening=SpyglassModel.Aperture/((distance-SpyglassModel.EyeOffset)*2*Mathf.Tan(eyes.fieldOfView*.5f*Mathf.Deg2Rad));
            float reveal=Ease(travel,AtEye,1);
            float cover=Ease(travel,Aligned,AtEye);
            lens.SetFloat("_Fade",fade);
            lens.SetVector("_Aperture",new Vector4(opening,cover,reveal,CentreScale));
        }

        void SetModel(bool visible)
        {
            if(!grip || grip.gameObject.activeSelf==visible) return;
            grip.gameObject.SetActive(visible);
            if(cameraData) cameraData.requiresColorOption=visible ? CameraOverrideOption.On : previousColour;
        }

        internal void Lower()
        {
            if(!Active) return;
            progress=0;
            if(eyes) eyes.fieldOfView=walkFov;
            SetModel(false);
        }

        public override void RecordRenderGraph(RenderGraph graph,ContextContainer context)
        {
            var resources=context.Get<UniversalResourceData>();
            if(resources.isActiveTargetBackBuffer) return;
            var source=resources.activeColorTexture;
            var desc=graph.GetTextureDesc(source);
            desc.name="Spyglass";
            desc.clearBuffer=false;
            desc.msaaSamples=MSAASamples.None;
            var result=graph.CreateTexture(desc);
            graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source,result,lens,1),passName:"Spyglass lens");
            resources.cameraColor=result;
        }

        internal void Dispose()
        {
            Lower();
            if(grip) Object.Destroy(grip.gameObject);
            Object.Destroy(instrument);
            Object.Destroy(paint);
            Object.Destroy(lens);
        }
    }
}
