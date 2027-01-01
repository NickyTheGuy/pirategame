using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace PirateGame
{
    // The depth prepass can omit fitted hulls and gunport cuts. Take the
    // depth of the finished opaque scene, just before drawing the waves.
    // Colour stays in the camera target and the GPU blends into it directly.
    internal sealed class ShallowWater : ScriptableRenderPass
    {
        static readonly int Bottom=Shader.PropertyToID("_BeforeSeaDepth");
        readonly Material ocean;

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
            if(!depth.IsValid() || resources.isActiveTargetBackBuffer) return;
            var desc=graph.GetTextureDesc(depth);
            if(desc.msaaSamples!=MSAASamples.None) return;
            desc.name="Depth before waves";
            desc.depthBufferBits=DepthBits.None;
            desc.colorFormat=GraphicsFormat.R32_SFloat;
            desc.clearBuffer=false;
            var bottom=graph.CreateTexture(desc);
            using var pass=graph.AddRasterRenderPass<Copy>("Depth before waves",out var data);
            data.source=depth;
            pass.UseTexture(depth);
            pass.SetRenderAttachment(bottom,0,AccessFlags.WriteAll);
            pass.SetGlobalTextureAfterPass(bottom,Bottom);
            pass.SetRenderFunc(static (Copy d,RasterGraphContext ctx) =>
                Blitter.BlitTexture(ctx.cmd,d.source,new Vector4(1,1,0,0),0,false));
            ocean.SetFloat("_ShallowLight",1);
        }
    }
}
