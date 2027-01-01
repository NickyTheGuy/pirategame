using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace PirateGame
{
    // Only request a depth copy when the viewer can actually touch a crest.
    // Use the original ocean material and transform so the pass sees the same
    // simulation, hull table, voyage time and moving surface as the main draw.
    internal sealed class WaterView : ScriptableRenderPass
    {
        readonly Material ocean;
        readonly int radius;
        Matrix4x4 toDeck;
        Vector4 x, z, eye, first;

        internal WaterView(Material ocean,int radius)
        {
            this.ocean=ocean;
            this.radius=radius;
            renderPassEvent=RenderPassEvent.BeforeRenderingPostProcessing;
            ConfigureInput(ScriptableRenderPassInput.Depth);
            requiresIntermediateTexture=true;
        }

        internal static float Axis(int i,int radius)
        {
            float f=i/(float)radius;
            float f4=f*f*f*f;
            return f*(44+278*f4*f4*f4);
        }

        // One extra cell on either side covers the extent of the near plane.
        Vector4 Grid(float centre,out float index)
        {
            int low=1-radius,high=radius-1;
            while(high>low+1)
            {
                int mid=low+(high-low)/2;
                if(Axis(mid,radius)>centre) high=mid;
                else low=mid;
            }
            index=low-1+radius;
            return new Vector4(Axis(low-1,radius),Axis(low,radius),Axis(high,radius),Axis(high+1,radius));
        }

        internal bool Touching(Transform surface,Vector3 position,Ocean.Frame frame,FleetWater hulls)
        {
            Vector3 local=frame.Rotation*position;
            local.y+=frame.Origin.y;
            float height=local.y-Ocean.Level;
            if(height>10 || hulls.Sheltered(position)) return false;
            // Allow for the mesh interpolation, the pressure ridge and wash.
            if(height>-6 && height>Ocean.Rise(frame.ToWorld(position),frame.Time)+1.85f) return false;
            toDeck=surface.localToWorldMatrix;
            x=Grid(local.x,out first.x);
            z=Grid(local.z,out first.y);
            eye=local;
            return true;
        }

        sealed class WaterData
        {
            internal TextureHandle source,depth;
            internal Material paint;
            internal Matrix4x4 toDeck;
            internal Vector4 x,z,eye,first;
        }

        public override void RecordRenderGraph(RenderGraph graph,ContextContainer context)
        {
            var resources=context.Get<UniversalResourceData>();
            if(resources.isActiveTargetBackBuffer) return;
            // A prepass can miss custom forward materials like the hull and
            // the sea. The main depth buffer includes both, right up to the lens.
            var depth=resources.activeDepthTexture;
            if(!depth.IsValid() || graph.GetTextureDesc(depth).msaaSamples!=MSAASamples.None)
                depth=resources.cameraDepthTexture;
            if(!depth.IsValid()) return;
            var source=resources.activeColorTexture;
            var desc=graph.GetTextureDesc(source);
            desc.clearBuffer=false;
            desc.msaaSamples=MSAASamples.None;
            desc.name="Light underwater";
            var result=graph.CreateTexture(desc);
            using var pass=graph.AddRasterRenderPass<WaterData>("Wave crossing the lens",out var data);
            data.source=source;
            data.depth=depth;
            data.paint=ocean;
            data.toDeck=toDeck;
            data.x=x;
            data.z=z;
            data.eye=eye;
            data.first=first;
            pass.UseTexture(data.source);
            pass.UseTexture(data.depth);
            pass.SetRenderAttachment(result,0,AccessFlags.WriteAll);
            pass.SetRenderFunc(static (WaterData d,RasterGraphContext ctx) =>
            {
                var props=ctx.renderGraphPool.GetTempMaterialPropertyBlock();
                props.SetTexture("_AirScene",d.source);
                props.SetTexture("_AirDepth",d.depth);
                props.SetVector("_GridX",d.x);
                props.SetVector("_GridZ",d.z);
                props.SetVector("_SeaEye",d.eye);
                props.SetVector("_LensNode",d.first);
                ctx.cmd.DrawProcedural(d.toDeck,d.paint,1,MeshTopology.Triangles,3,1,props);
            });
            resources.cameraColor=result;
        }
    }
}
