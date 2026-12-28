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
        internal const int Solo = 0, Join = 1, Settings = 2, Quit = 3, Cancel = 4;
        const float Height = MenuLayout.Height;
        readonly Rect[] targets = new Rect[5];
        readonly Material pen = new(Resources.Load<Shader>("PauseDrawing"));
        readonly Texture2D letters;
        readonly MenuSheet sheet;
        Camera eyes;
        Vector4 hover;
        int pressed = -1;
        float clock, paper, waitProgress, cancelHover;
        double deckStart = -1;
        bool liveDeck, waiting;
        const float DrawDeckSeconds = 1.12f, ColourStartSeconds = 1.16f, ColourSeconds = 1.05f;
        internal bool OnPaper => paper >= 1;

        internal TitleDrawing(MenuSheet sheet, string address)
        {
            this.sheet = sheet;
            sheet.Bind(pen);
            letters = PauseLettering.Prepare(pen, 0, 3, targets, address);
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
            requiresIntermediateTexture = true;
        }

        internal int Pointer(Vector2 pixel, bool down, bool up, bool active)
        {
            var point = MenuLayout.Point(pixel);
            int target = -1;
            for (int i = 0; i < Cancel; i++)
            {
                bool over = active && paper < .1f && !waiting && targets[i].Contains(point);
                if (over) target = i;
                hover[i] = InkMotion.Hover.Advance(hover[i], over, InkMotion.Delta);
            }
            if (active && waiting && waitProgress > .24f && targets[Cancel].Contains(point))
                target = Cancel;
            cancelHover = InkMotion.Hover.Advance(cancelHover, target == Cancel, InkMotion.Delta);
            if (!active || down) pressed = target;
            int click = up && pressed == target ? target : -1;
            if (up) pressed = -1;
            return click;
        }

        void Waiting(bool show)
        {
            waiting = show;
            waitProgress = InkMotion.Action.Advance(waitProgress, show, InkMotion.Delta);
            pen.SetVector("_Waiting", new Vector4(waitProgress, cancelHover, 0, 0));
        }

        internal void Show(bool connecting, bool leaving)
        {
            if (!eyes)
            {
                eyes = Camera.main;
                if (!eyes) return;
                RenderPipelineManager.beginCameraRendering += Enqueue;
            }
            liveDeck = false;
            deckStart = -1;
            Waiting(connecting);
            paper = InkMotion.Paper.Advance(paper, leaving || connecting || waitProgress > 0, InkMotion.Delta);
            clock = Mathf.Min(3,clock + InkMotion.Delta*1.2f);
            pen.SetVector("_Timing", new Vector4(clock, 0, 0, 0));
            pen.SetVector("_Hover", hover);
            pen.SetFloat("_PaperOnly", InkMotion.Ease(paper));
            sheet.Step(pen);
        }

        // Keep reading the live camera throughout. The network may not yet
        // have placed the local sailor when the client first connects.
        internal bool RevealDeck(bool ready)
        {
            // Use a time stamp for the running game. A slow frame should
            // not leave the page up while the rest of the crew moves ahead.
            if (ready && deckStart < 0)
                deckStart = Time.unscaledTimeAsDouble + waitProgress * InkMotion.Action.BuildOut;
            if (waitProgress > 0)
            {
                Waiting(false);
                return true;
            }
            liveDeck = true;
            float deckTime = deckStart < 0 ? 0 : (float)(Time.unscaledTimeAsDouble - deckStart);
            float drawn = Mathf.Clamp01(deckTime / DrawDeckSeconds);
            float colour = Mathf.Clamp01((deckTime - ColourStartSeconds) / ColourSeconds);
            pen.SetVector("_Arrival", new Vector4(InkMotion.Ease(drawn), colour, 0, 0));
            return colour < 1;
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
            desc.name = liveDeck ? "Live deck drawing" : "Moving island drawing";
            data.cameraColor = graph.CreateTexture(desc);
            float width = Height * eyes.pixelWidth / eyes.pixelHeight;
            pen.SetVector("_Paper", new Vector4(width, Height, 0, 0));
            sheet.Layout(pen, width);
            graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(live, data.cameraColor, pen, liveDeck ? 7 : 6));
        }

        internal void Close()
        {
            if (ReferenceEquals(eyes,null)) return;
            RenderPipelineManager.beginCameraRendering -= Enqueue;
            eyes = null;
            hover = Vector4.zero;
            pressed = -1;
            liveDeck = waiting = false;
            clock = paper = waitProgress = cancelHover = 0;
            deckStart = -1;
        }

        internal void Dispose()
        {
            Close();
            Object.Destroy(letters);
            Object.Destroy(pen);
        }
    }
}
