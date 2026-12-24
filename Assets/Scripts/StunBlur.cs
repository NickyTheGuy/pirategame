using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace PirateGame
{
    // Soften the live player view, including water and smoke. No depth texture
    // or permanent renderer feature is needed. The HUD is drawn afterwards.
    internal sealed class StunBlur : ScriptableRenderPass
    {
        internal float Strength;

        internal StunBlur()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            requiresIntermediateTexture = true;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer context)
        {
            var resources = context.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer) return;
            var source = resources.activeColorTexture;
            var desc = graph.GetTextureDesc(source);
            int width = desc.width, height = desc.height;
            desc.clearBuffer = false;
            desc.msaaSamples = MSAASamples.None;
            desc.filterMode = FilterMode.Bilinear;
            // Repeated 2:1 filtering smooths fine lines before enlarging the
            // image again. Ease back to full resolution as control returns.
            int levels = Mathf.Clamp(Mathf.CeilToInt(Mathf.Log(1 + Strength*height/105f,2)),1,4);
            var previous = source;
            for (int i=1; i<levels*2; i++)
            {
                int shift = Mathf.Min(i,levels*2-i);
                desc.width = Mathf.Max(1,width >> shift);
                desc.height = Mathf.Max(1,height >> shift);
                desc.name = "Stunned vision";
                var next = graph.CreateTexture(desc);
                graph.AddBlitPass(previous,next,Vector2.one,Vector2.zero,passName:"Stun blur");
                previous = next;
            }
            graph.AddBlitPass(previous,source,Vector2.one,Vector2.zero,passName:"Stun composite");
        }
    }
}
