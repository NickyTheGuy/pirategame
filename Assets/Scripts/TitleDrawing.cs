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
        float clock, paper, waitProgress, cancelHover, arrival;
        bool liveDeck, waiting;
        const float ArrivalSeconds = 1.95f;
        // Let the last of the lettering lift over the first lines of the deck.
        const float ShoreClear = .56f;
        internal bool CanDepart(int choice) => paper >= (choice == Solo ? ShoreClear : 1);
        internal bool Prepared { get; private set; }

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

        void FadeTitle(bool leaving)
        {
            paper = InkMotion.Paper.Advance(paper, leaving, InkMotion.Delta);
            float shore = Mathf.SmoothStep(0, 1, paper / ShoreClear);
            pen.SetVector("_TitleFade", new Vector4(shore, InkMotion.Ease(paper), 0, 0));
        }

        internal void Show(bool connecting, bool leaving)
        {
            if (!eyes)
            {
                eyes = Camera.main;
                if (!eyes) return;
                RenderPipelineManager.beginCameraRendering += Enqueue;
            }
            liveDeck = !Prepared;
            arrival = 0;
            if (!Prepared)
            {
                // Compile the live pass over the initial deck behind bare paper.
                pen.SetFloat("_Arrival", 0);
                pen.SetVector("_TitleFade", Vector4.one);
                return;
            }
            Waiting(connecting);
            FadeTitle(leaving || connecting || waitProgress > 0);
            clock = Mathf.Min(3,clock + InkMotion.Delta*1.2f);
            pen.SetVector("_Timing", new Vector4(clock, 0, 0, 0));
            pen.SetVector("_Hover", hover);
            sheet.Step(pen);
        }

        // Keep reading the live camera throughout. The network may not yet
        // have placed the local sailor when the client first connects.
        internal bool RevealDeck(bool ready)
        {
            liveDeck = true;
            FadeTitle(true);
            Waiting(!ready);
            // One clock for the live scene. Limit a single hitch without slowing
            // normal low frame rates or skipping ahead during frame capture.
            if (ready) arrival += Mathf.Min(Time.deltaTime, .1f) / ArrivalSeconds;
            pen.SetFloat("_Arrival", arrival);
            return arrival < 1;
        }

        void Enqueue(ScriptableRenderContext context, Camera camera)
        {
            if (camera != eyes) return;
            ConfigureInput(liveDeck ? ScriptableRenderPassInput.Depth : ScriptableRenderPassInput.None);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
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
            Prepared = true;
        }

        internal void Close()
        {
            if (ReferenceEquals(eyes,null)) return;
            RenderPipelineManager.beginCameraRendering -= Enqueue;
            eyes = null;
            hover = Vector4.zero;
            pressed = -1;
            liveDeck = waiting = false;
            clock = paper = waitProgress = cancelHover = arrival = 0;
        }

        internal void Dispose()
        {
            Close();
            Object.Destroy(letters);
            Object.Destroy(pen);
        }
    }
}
