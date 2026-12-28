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
        float clock, headingLead, opening, paper, waitProgress, cancelHover, arrival;
        bool liveDeck, waiting;
        const float LiveStartSeconds = .55f;
        const float ArrivalSeconds = 1.50f;
        // Let the last of the lettering lift over the first lines of the deck.
        const float ShoreClear = .56f;
        internal bool CanDepart(int choice) => paper >= (choice == Solo ? ShoreClear : 1);
        internal bool Prepared { get; private set; }

        internal TitleDrawing(MenuSheet sheet, string address)
        {
            this.sheet = sheet;
            letters = PauseLettering.Prepare(pen, 0, 3, targets, address);
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
            requiresIntermediateTexture = true;
        }

        int Hit(Vector2 point)
        {
            if (waiting) return waitProgress > .24f && targets[Cancel].Contains(point) ? Cancel : -1;
            if (paper >= .1f) return -1;
            for (int i = 0; i < Cancel; i++)
                if (targets[i].Contains(point)) return i;
            return -1;
        }

        internal int Pointer(MenuPointer pointer, bool active)
        {
            int target = active ? Hit(pointer.Point) : -1;
            for (int i = 0; i < Cancel; i++)
                hover[i] = InkMotion.Hover.Advance(hover[i], target == i, InkMotion.Delta);
            cancelHover = InkMotion.Hover.Advance(cancelHover, target == Cancel, InkMotion.Delta);
            if (!active) pressed = -1;
            else if (pointer.Press is Vector2 down) pressed = Hit(down);
            int click = pointer.Released && pressed == target ? target : -1;
            if (pointer.Released) pressed = -1;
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
            opening = InkMotion.Paper.Advance(opening, false, InkMotion.Delta);
            paper = InkMotion.Paper.Advance(paper, leaving, InkMotion.Delta);
            float shore = Mathf.SmoothStep(0, 1, Mathf.Max(opening, paper / ShoreClear));
            pen.SetVector("_TitleFade", new Vector4(shore, InkMotion.Ease(paper), 0, 0));
        }

        internal void Cover()
        {
            if (eyes) return;
            eyes = Camera.main;
            if (!eyes) return;
            eyes.clearFlags = CameraClearFlags.SolidColor;
            RenderPipelineManager.beginCameraRendering += Enqueue;
            opening = 1;
            pen.SetFloat("_Retreat", 1);
            pen.SetVector("_TitleFade", new Vector4(1, 0, 0, 0));
        }

        internal void Show(bool connecting, bool leaving)
        {
            if (!eyes) Cover();
            if (!eyes) return;
            liveDeck = !Prepared;
            arrival = 0;
            if (!Prepared)
            {
                // Warm the live pass under the same paper and title.
                sheet.Bind(pen);
                pen.SetVector("_Arrival", Vector4.zero);
                return;
            }
            Waiting(connecting);
            FadeTitle(leaving || connecting || waitProgress > 0);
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
            if (ready) arrival += Mathf.Min(Time.deltaTime, .1f);
            float live = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(LiveStartSeconds, ArrivalSeconds, arrival));
            pen.SetVector("_Arrival", new Vector4(arrival, live, 0, 0));
            return arrival < ArrivalSeconds;
        }

        void Enqueue(ScriptableRenderContext context, Camera camera)
        {
            if (camera != eyes) return;
            ConfigureInput(liveDeck ? ScriptableRenderPassInput.Depth : ScriptableRenderPassInput.None);
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            // Let the title write while the workers prepare the voyage. The
            // choices keep their original timing from the first shore frame.
            if (!Prepared) headingLead = Mathf.Min(3, headingLead + InkMotion.Delta*1.2f);
            else if (!liveDeck) clock = Mathf.Min(3, clock + InkMotion.Delta*1.2f);
            pen.SetVector("_Timing", new Vector4(clock, headingLead, 0, 0));
            var data = frame.Get<UniversalResourceData>();
            var live = data.activeColorTexture;
            var desc = graph.GetTextureDesc(live);
            desc.name = liveDeck ? "Live deck drawing" : "Moving island drawing";
            data.cameraColor = graph.CreateTexture(desc);
            float width = Height * eyes.pixelWidth / eyes.pixelHeight;
            pen.SetVector("_Paper", new Vector4(width, Height, 0, 0));
            sheet.Layout(pen, width);
            graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(live, data.cameraColor, pen, liveDeck ? 7 : 6));
            if (liveDeck) Prepared = true;
        }

        internal void Close()
        {
            if (ReferenceEquals(eyes,null)) return;
            RenderPipelineManager.beginCameraRendering -= Enqueue;
            eyes = null;
            hover = Vector4.zero;
            pressed = -1;
            liveDeck = waiting = false;
            clock = headingLead = opening = paper = waitProgress = cancelHover = arrival = 0;
        }

        internal void Dispose()
        {
            Close();
            Object.Destroy(letters);
            Object.Destroy(pen);
        }
    }
}
