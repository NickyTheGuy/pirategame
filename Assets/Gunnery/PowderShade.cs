using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Gunnery
{
    // Project the entire broadside once, along the sun. The four channels
    // store optical depth at sea level and three heights above it. A sail
    // above a bank of smoke still catches the light. Neither the sea nor
    // the crew has to loop over the guns or sample scene depth.
    internal sealed class PowderShade
    {
        static readonly int Depth=Shader.PropertyToID("_PowderDepth");
        static readonly int RowX=Shader.PropertyToID("_PowderAcross");
        static readonly int RowZ=Shader.PropertyToID("_PowderAhead");
        static readonly int Height=Shader.PropertyToID("_PowderHeight");
        static readonly int Active=Shader.PropertyToID("_PowderActive");

        struct Cloud
        {
            internal Vector4 centre;
            internal Vector4 span;
            internal Vector4 layers;
        }

        const int Resolution=768;
        const float Span=240,Cell=Span/Resolution;
        readonly Cloud[] clouds=new Cloud[1536];
        int count;
        bool active, pending;
        Vector3 across,ahead,origin;
        Vector2 side,along;
        Ocean.Frame sea;
        ComputeBuffer buffer;
        RenderTexture depth;
        Material shade;
        CommandBuffer batch;

        internal void Begin(Ocean.Frame frame,Vector3 toSun)
        {
            count=0;
            sea=frame;
            // Snap the light's grid in sea space. Camera rotation, deck
            // roll and a moving ship must not drag the shadow over a wave.
            origin=new Vector3(Mathf.Round(sea.Origin.x/Cell)*Cell,Ocean.Level,
                Mathf.Round(sea.Origin.z/Cell)*Cell);
            var sun=sea.Rotation*toSun;
            float lift=Mathf.Max(.2f,sun.y);
            across=new Vector3(1,-sun.x/lift,0)/Span;
            ahead=new Vector3(0,-sun.z/lift,1)/Span;
            var azimuth=new Vector2(sun.x,sun.z).normalized;
            if(azimuth.sqrMagnitude<.5f)azimuth=Vector2.up;
            side=new Vector2(azimuth.y,-azimuth.x)/Span;
            along=azimuth/(Span*lift);
        }

        internal void Roll(Vector3 centre,float size,float alpha,int shape)
        {
            if(alpha<.015f || count==clouds.Length)return;
            var p=centre-origin;
            float u=Vector3.Dot(p,across),v=Vector3.Dot(p,ahead);
            float edge=Mathf.Max(Mathf.Abs(u),Mathf.Abs(v));
            if(edge>=.5f)return;
            float density=alpha*Mathf.Clamp01((.5f-edge)*12);
            float slope=.69f/(size+.26f);
            ref var cloud=ref clouds[count++];
            cloud.centre=new Vector4(.5f+u,.5f+v,shape-8,0);
            cloud.span=new Vector4(side.x,side.y,along.x,along.y)*(size*1.13f);
            float DepthAt(float level)=>density*Mathf.Clamp01(.5f+(p.y-level)*slope);
            cloud.layers=new Vector4(DepthAt(0),DepthAt(3),DepthAt(6),DepthAt(9));
        }

        Vector4 Row(Vector3 axis,float offset)
        {
            var n=Quaternion.Inverse(sea.Rotation)*axis;
            return new Vector4(n.x,n.y,n.z,offset+Vector3.Dot(sea.Origin-origin,axis));
        }

        void Prepare()
        {
            if(batch!=null)return;
            depth=new RenderTexture(Resolution,Resolution,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear)
            {
                name="Drifting powder",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear
            };
            buffer=new ComputeBuffer(clouds.Length,3*16);
            shade=new Material(Resources.Load<Shader>("PowderDepth"));
            shade.SetBuffer("_Rolls",buffer);
            batch=new CommandBuffer{name="Powder in sunlight"};
            RenderPipelineManager.beginCameraRendering+=BeforeCamera;
        }

        // Record once for the first camera, which may be the sea mirror.
        // The render context submits this before any of that camera's
        // receivers. A second camera reuses the very same light-space map.
        void BeforeCamera(ScriptableRenderContext context,Camera camera)
        {
            if(!pending)return;
            context.ExecuteCommandBuffer(batch);
            pending=false;
        }

        internal void Project()
        {
            if(count==0 || !SystemInfo.supportsComputeShaders ||
                !SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf))
            {
                Hide();
                return;
            }
            Prepare();
            if(!shade.shader.isSupported || (!depth.IsCreated() && !depth.Create()))
            {
                Hide();
                return;
            }
            buffer.SetData(clouds,0,0,count);
            batch.Clear();
            batch.SetRenderTarget(depth,RenderBufferLoadAction.DontCare,RenderBufferStoreAction.Store);
            batch.ClearRenderTarget(false,true,Color.clear);
            batch.DrawProcedural(Matrix4x4.identity,shade,0,MeshTopology.Triangles,6,count);
            pending=true;
            Shader.SetGlobalTexture(Depth,depth);
            Shader.SetGlobalVector(RowX,Row(across,.5f));
            Shader.SetGlobalVector(RowZ,Row(ahead,.5f));
            Shader.SetGlobalVector(Height,Row(Vector3.up,0));
            Shader.SetGlobalFloat(Active,1);
            active=true;
        }

        internal void Hide()
        {
            pending=false;
            if(!active)return;
            active=false;
            Shader.SetGlobalFloat(Active,0);
        }

        internal void Close()
        {
            Hide();
            if(batch!=null)
            {
                RenderPipelineManager.beginCameraRendering-=BeforeCamera;
                batch.Release();
            }
            buffer?.Release();
            if(shade)Object.Destroy(shade);
            if(depth)
            {
                Shader.SetGlobalTexture(Depth,null);
                depth.Release();
                Object.Destroy(depth);
            }
        }
    }
}
