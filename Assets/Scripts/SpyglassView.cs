using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace PirateGame
{
    // One reversible motion. Once the eyecup is square to the camera its
    // projected opening becomes the aperture of the full-screen lens.
    internal sealed class SpyglassView : ScriptableRenderPass
    {
        internal const float RaiseSeconds=.72f, LowerSeconds=.64f;
        // Fractions of the full motion, then of the hand's travel.
        const float FadeStart=.096f, TurnStart=.12f;
        const float Aligned=.62f, AtEye=.74f;
        const float FieldOfView=27, CentreScale=.82f;
        readonly Camera eyes;
        readonly UniversalAdditionalCameraData cameraData;
        CameraOverrideOption previousColour;
        readonly Transform grip;
        readonly Material paint, lens;
        int coatStyle=-1;
        readonly Mesh instrument;
        readonly MeshFilter hand;
        readonly MeshRenderer sleeve;
        readonly MaterialPropertyBlock arm=new();
        float progress, walkFov;
        internal float Progress => progress;
        internal bool Active => progress>0;
        internal bool AtFullZoom => progress>=1;
        internal bool InFrame => grip.gameObject.activeSelf;
        internal float Fade => Ease(progress,FadeStart,Mathf.Lerp(TurnStart,1,AtEye));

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
            // The cutlass points out past the thumb. Hold the glass the
            // other way round, with thumb and index beside the eyepiece.
            var fist=FirearmView.Mount("Cutlasses/Grip",grip,paint);
            fist.localRotation=Quaternion.AngleAxis(180,Vector3.up)*fist.localRotation;
            hand=fist.Find("Body").GetComponent<MeshFilter>();
            sleeve=hand.GetComponent<MeshRenderer>();
            instrument=SpyglassModel.Build();
            grip.gameObject.AddComponent<MeshFilter>().sharedMesh=instrument;
            var barrel=grip.gameObject.AddComponent<MeshRenderer>();
            lens=new Material(Resources.Load<Shader>("Spyglass"));
            lens.SetVector("_Eyepiece",new Vector4(SpyglassModel.Aperture,
                SpyglassModel.LipRadius/SpyglassModel.Aperture-1,SpyglassModel.EyeOffset,0));
            barrel.sharedMaterials=new[] { paint,lens };
            barrel.shadowCastingMode=ShadowCastingMode.Off;
            barrel.receiveShadows=false;
            // The reflection camera excludes the UI layer.
            grip.gameObject.layer=hand.gameObject.layer=LayerMask.NameToLayer("UI");

            // Apply black after bloom so bright rigging cannot bleed beyond the rim.
            renderPassEvent=RenderPassEvent.AfterRenderingPostProcessing;
            requiresIntermediateTexture=true;
        }

        static float Ease(float t,float start,float end) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));

        // Quintic easing brings the wrist to rest with zero speed and acceleration.
        static float SmootherStep(float t,float start,float end)
        {
            t=Mathf.InverseLerp(start,end,t);
            return t*t*t*(10+t*(6*t-15));
        }

        internal void Move(bool held,float dt,float deckFov,ulong attire,in HandMotion gait)
        {
            if(held && AtFullZoom) return;
            Shipwright.JackalRig.DressGrip(paint,attire,ref coatStyle);
            // Carrying the glass leaves the deck camera and aim controls alone.
            bool wasActive=Active;
            // A station may still own the camera until LateUpdate on the frame we leave.
            walkFov=deckFov;
            progress=Mathf.MoveTowards(progress,held ? 1 : 0,dt/(held ? RaiseSeconds : LowerSeconds));

            // Both directions retrace the same pose and fade on a partial release.
            float travel=Mathf.InverseLerp(TurnStart,1,progress);
            // Leave enough scene outside the old 27-degree view to bend the
            // perimeter without stretching a row of pixels across the rim.
            float halfAngle=Mathf.Tan(FieldOfView*Mathf.Deg2Rad*.5f)/CentreScale;
            if(Active || wasActive)
                eyes.fieldOfView=Mathf.Lerp(walkFov,2*Mathf.Atan(halfAngle)*Mathf.Rad2Deg,Ease(travel,.53f,.98f));

            SetModel(travel<=AtEye);
            // Overlap the reach with the turn. Keep the projected opening growing
            // smoothly as the full-screen lens takes over from the mesh.
            float distance=Mathf.Lerp(.36f,.26f,Ease(travel,0,.70f))-.052f*Ease(travel,.46f,.79f);
            float align=SmootherStep(travel,0,Aligned);
            // Keep both ends in view at rest. Pull the hand in as the wrist
            // turns so every walking FOV reaches the same eyepoint.
            float side=Mathf.Min(1,eyes.aspect/(16f/9));
            float carry=.12f+.21f/(side*Mathf.Tan(walkFov*.5f*Mathf.Deg2Rad));
            distance+=(carry-.36f)*(1-align);
            if(InFrame)
            {
                float lift=SmootherStep(progress,0,Mathf.Lerp(TurnStart,1,.57f));
                float cast=4*align*(1-align);
                float sway=.55f*(1-align);
                var palm=new Vector3(.19f*(1-align)+.012f*cast,
                    -.14f*(1-lift)-.012f*cast,distance+.063f*cast);
                var turn=new Vector3(-9*(1-align)+3*cast,-43*(1-align),Mathf.Lerp(-169,-171,align)+6*cast);
                grip.SetLocalPositionAndRotation(palm+sway*gait.Offset,Quaternion.Euler(turn+sway*gait.Angle));
            }

            float opening=SpyglassModel.Aperture/((distance-SpyglassModel.EyeOffset)*2*Mathf.Tan(eyes.fieldOfView*.5f*Mathf.Deg2Rad));
            float reveal=Ease(travel,AtEye,1);
            float cover=Ease(travel,Aligned,AtEye);
            lens.SetFloat("_Fade",Fade);
            lens.SetVector("_Aperture",new Vector4(opening,cover,reveal,CentreScale));
        }

        void SetModel(bool visible)
        {
            if(!grip || grip.gameObject.activeSelf==visible) return;
            grip.gameObject.SetActive(visible);
            if(!cameraData) return;
            if(visible) previousColour=cameraData.requiresColorOption;
            cameraData.requiresColorOption=visible ? CameraOverrideOption.On : previousColour;
        }

        internal void Lower()
        {
            if(Active && eyes) eyes.fieldOfView=walkFov;
            progress=0;
            SetModel(false);
        }

        // The wrist shader works in world space. Fit it after the camera has
        // moved for this frame so the elbow follows even during a quick pan.
        internal void Enqueue()
        {
            if(InFrame)
            {
                // Cutlass wrist and sleeve axis after the half turn above.
                var wrist=grip.TransformPoint(-.031f,.068f,.031f);
                var axis=grip.TransformDirection(new Vector3(-.18f,.77f,.61f).normalized);
                var eye=eyes.transform;
                var reach=eye.TransformPoint(.32f,-.39f,.16f)-wrist;
                var line=Vector3.RotateTowards(axis,reach.normalized,55*Mathf.Deg2Rad,0);
                FirearmView.PoseArm(arm,wrist,axis,axis,wrist+.305f*line,
                    eye.TransformPoint(FirearmView.CameraShoulder(1)),1,sword:true);
                sleeve.SetPropertyBlock(arm);
            }
            if(Active) cameraData.scriptableRenderer.EnqueuePass(this);
        }

        sealed class MaskData
        {
            internal SpyglassView view;
        }

        // Match the visible hand and both barrel submeshes without relying on
        // scene depth, which can also contain nearby railings or cannons.
        TextureHandle HandMask(RenderGraph graph,TextureDesc desc)
        {
            if(!InFrame) return graph.defaultResources.blackTexture;
            desc.name="Spyglass foreground";
            desc.format=GraphicsFormat.R8_UNorm;
            desc.clearBuffer=true;
            desc.clearColor=Color.black;
            var mask=graph.CreateTexture(desc);
            using var pass=graph.AddRasterRenderPass<MaskData>(desc.name,out var data);
            data.view=this;
            pass.SetRenderAttachment(mask,0);
            pass.SetRenderFunc(static (MaskData d,RasterGraphContext ctx) =>
            {
                var v=d.view;
                ctx.cmd.DrawMesh(v.hand.sharedMesh,v.hand.transform.localToWorldMatrix,v.paint,0,1,v.arm);
                for(int i=0;i<v.instrument.subMeshCount;i++)
                    ctx.cmd.DrawMesh(v.instrument,v.grip.localToWorldMatrix,v.lens,i,2);
            });
            return mask;
        }

        sealed class LensData
        {
            internal TextureHandle source, mask;
            internal Material lens;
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
            var mask=HandMask(graph,desc);
            using var pass=graph.AddRasterRenderPass<LensData>("Spyglass lens",out var data);
            data.source=source;
            data.mask=mask;
            data.lens=lens;
            pass.UseTexture(source);
            pass.UseTexture(mask);
            pass.SetRenderAttachment(result,0,AccessFlags.WriteAll);
            pass.SetRenderFunc(static (LensData d,RasterGraphContext ctx) =>
            {
                var props=ctx.renderGraphPool.GetTempMaterialPropertyBlock();
                props.SetTexture("_BlitTexture",d.source);
                props.SetVector("_BlitScaleBias",new Vector4(1,1,0,0));
                props.SetTexture("_SpyglassMask",d.mask);
                ctx.cmd.DrawProcedural(Matrix4x4.identity,d.lens,1,MeshTopology.Triangles,3,1,props);
            });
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
