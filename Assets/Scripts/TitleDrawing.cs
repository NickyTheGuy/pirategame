using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace PirateGame
{
    // Each frame uses the current camera colour. Only the paper and pen
    // paths remain stationary while the sea and the viewpoint move.
    internal sealed class TitleDrawing : ScriptableRenderPass
    {
        internal const int Solo = 0, Join = 1, Settings = 2, Quit = 3;
        const float Height = 900;
        readonly Rect[] targets = new Rect[4];
        readonly Material pen = new(Resources.Load<Shader>("PauseDrawing"));
        readonly Texture2D letters;
        Camera eyes;
        Vector4 hover;
        int pressed = -1;
        float clock;

        internal TitleDrawing()
        {
            letters = PauseLettering.Prepare(pen, 0, 3, targets);
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
            requiresIntermediateTexture = true;
        }

        internal int Pointer(Vector2 pixel, bool down, bool up, bool active)
        {
            var point = new Vector2(pixel.x, Screen.height - pixel.y) * (Height / Screen.height);
            int target = -1;
            for (int i = 0; i < targets.Length; i++)
            {
                bool over = active && targets[i].Contains(point);
                if (over) target = i;
                hover[i] = Mathf.MoveTowards(hover[i], over ? 1 : 0,
                    Mathf.Min(Time.unscaledDeltaTime,.05f) / (over ? .29f : .38f));
            }
            if (!active || down) pressed = target;
            int click = up && pressed == target ? target : -1;
            if (up) pressed = -1;
            return click;
        }

        internal void Show(bool panel)
        {
            if (!eyes)
            {
                eyes = Camera.main;
                if (!eyes) return;
                RenderPipelineManager.beginCameraRendering += Enqueue;
            }
            clock = Mathf.Min(3,clock + Mathf.Min(.05f,Time.unscaledDeltaTime)*1.2f);
            pen.SetVector("_Timing", new Vector4(clock, 0, 0, 0));
            pen.SetVector("_Hover", hover);
            pen.SetFloat("_Panel", panel ? 1 : 0);
        }

        void Enqueue(ScriptableRenderContext context, Camera camera)
        {
            if (camera == eyes) camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var data = frame.Get<UniversalResourceData>();
            var live = data.activeColorTexture;
            var desc = graph.GetTextureDesc(live);
            desc.name = "Moving island drawing";
            data.cameraColor = graph.CreateTexture(desc);
            pen.SetVector("_Paper", new Vector4(Height * eyes.pixelWidth / eyes.pixelHeight, Height, 0, 0));
            graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(live, data.cameraColor, pen, 6));
        }

        internal void Close()
        {
            if (ReferenceEquals(eyes,null)) return;
            RenderPipelineManager.beginCameraRendering -= Enqueue;
            eyes = null;
            hover = Vector4.zero;
            pressed = -1;
            clock = 0;
        }

        internal void Dispose()
        {
            Close();
            Object.Destroy(letters);
            Object.Destroy(pen);
        }
    }
}
