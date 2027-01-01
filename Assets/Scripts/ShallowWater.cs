using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace PirateGame
{
    // Use the completed opaque geometry, including the fitted ships that
    // can be missed by a depth prepass. No scene colour copy or second view.
    internal sealed class ShallowWater : ScriptableRenderPass
    {
        static readonly int Bottom=Shader.PropertyToID("_BeforeSeaDepth");
        readonly Material ocean;
        RTHandle image;

        internal ShallowWater(Material ocean)
        {
            this.ocean=ocean;
            renderPassEvent=RenderPassEvent.AfterRenderingOpaques;
            requiresIntermediateTexture=true;
        }

        sealed class Copy
        {
            internal TextureHandle source;
        }

        public override void RecordRenderGraph(RenderGraph graph,ContextContainer context)
        {
            var resources=context.Get<UniversalResourceData>();
            var depth=resources.activeDepthTexture;
            var desc=context.Get<UniversalCameraData>().cameraTargetDescriptor;
            if(!depth.IsValid() || resources.isActiveTargetBackBuffer || desc.msaaSamples>1)
            {
                ocean.SetFloat("_ShallowLight",0);
                return;
            }
            if(image==null || image.rt.width!=desc.width || image.rt.height!=desc.height)
            {
                image?.Release();
                image=RTHandles.Alloc(desc.width,desc.height,colorFormat:GraphicsFormat.R32_SFloat,
                    filterMode:FilterMode.Point,wrapMode:TextureWrapMode.Clamp,name:"Depth before waves");
                ocean.SetTexture(Bottom,image.rt);
            }
            using var pass=graph.AddRasterRenderPass<Copy>("Depth before waves",out var data);
            data.source=depth;
            pass.UseTexture(depth);
            pass.SetRenderAttachment(graph.ImportTexture(image),0,AccessFlags.WriteAll);
            pass.AllowPassCulling(false);
            pass.SetRenderFunc(static (Copy d,RasterGraphContext ctx) =>
                Blitter.BlitTexture(ctx.cmd,d.source,new Vector4(1,1,0,0),0,false));
        }

        internal void Dispose() => image?.Release();
    }
}
