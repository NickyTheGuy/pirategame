using UnityEngine;
using PirateGame.Gunnery;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace PirateGame
{
    // A one-frame exposure of color and depth. Only this client sees the drawing.
    internal sealed class PauseDrawing : ScriptableRenderPass
    {
        // Advance all pen, wash and return curves on the same faster clock.
        const float Speed = 1.2f;
        const float DrainSeconds = .44f;
        // The pen and the color drain run together from the first frame.
        const float DrawSeconds = 1.62f;
        const float PaperStartSeconds = .50f;
        const float PaperLeadSeconds = .2f;
        const float LetterStartSeconds = .15f;
        const float SettleSeconds = 2;
        const float Finish = DrawSeconds + SettleSeconds * Speed;
        const float ReturnSeconds = .62f;
        const float KeysTurnSeconds = .74f;
        const float KeysWriteSeconds = 1.48f, KeysBackSeconds = 1.02f;
        const float BleedSeconds = .29f, RecedeSeconds = .38f;
        const float PaperHeight = 900;
        const float StrokeSpacing = 28;

        readonly Material pen = new(Resources.Load<Shader>("PauseDrawing"));
        readonly Texture2D letters, keys;
        readonly DeckSession deck;
        // Private randomness never consumes a roll from gameplay.
        readonly System.Random variations = new();
        float blotAngle;
        readonly Vector4[] drops = new Vector4[3];
        readonly Vector4[] pivots = new Vector4[GunBattery.Count];
        readonly Vector4[] bores = new Vector4[GunBattery.Count];
        RTHandle scene, depth, page;
        RenderTexture marks, hatches;
        Camera eyes;
        float elapsed, lift;
        float keysTime, backHover;
        float Turn => Mathf.Clamp01(keysTime / KeysTurnSeconds);
        Vector4 hover, keyColumns;
        int pressed = -1;
        internal bool ReadingKeys { get; private set; }
        bool captured, panel;
        public bool ReadyToPlay => lift >= .5f;

        // Blend a straight ramp with smoothstep. Keep the pen moving at the
        // ends, with its fastest pass in the middle. Absorption has its own tail.
        static float Ease(float t) => Mathf.Lerp(t, Mathf.SmoothStep(0, 1, t), .52f);
        static float PenClock(float time) =>
            time < DrawSeconds ? DrawSeconds * Ease(time / DrawSeconds) : time;

        internal void Back()
        {
            ReadingKeys = false;
            pressed = -1;
        }

        internal int Pointer(Vector2 pixel, bool down, bool up, bool active)
        {
            var p = new Vector2(pixel.x, Screen.height - pixel.y) * (PaperHeight / Screen.height);
            bool ready = ReadingKeys ? Turn >= .8f : Turn <= .08f;
            int target = active && ready && page != null && lift == 0 ?
                PauseLettering.Hit(p, ReadingKeys, keyColumns.x, PenClock(elapsed) - PenClock(LetterStartSeconds * Speed)) : -1;
            if (!active || down) pressed = target;
            int clicked = up && pressed == target ? target : -1;
            if (up) pressed = -1;
            if (clicked == PauseLettering.Keys) ReadingKeys = true;
            if (clicked == PauseLettering.Back) Back();
            // Each word has its own capillary spread so a quick change of
            // target lets one recede while the next one is still filling.
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            float Wet(float value, bool on) =>
                Mathf.MoveTowards(value, on ? 1 : 0, dt / (on ? BleedSeconds : RecedeSeconds));
            for (int i = 0; i < 4; i++)
                hover[i] = Wet(hover[i], i == target);
            backHover = Wet(backHover, target == PauseLettering.Back);
            pen.SetVector("_Hover", hover);
            pen.SetFloat("_BackHover", backHover);
            return clicked;
        }

        public PauseDrawing(DeckSession deck, (string action, string key)[] bindings)
        {
            this.deck = deck;
            letters = PauseLettering.Prepare(pen, PenClock(LetterStartSeconds * Speed), Finish);
            keys = PauseKeys.Prepare(pen, bindings);
            pen.SetVector("_PaperFade", new Vector4(PaperStartSeconds, PenClock(DrawSeconds - PaperLeadSeconds * Speed), 0, 0));
            blotAngle = (float)variations.NextDouble()*2*Mathf.PI;
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
            requiresIntermediateTexture = true;
        }

        // Freeze the exact page being shown while the live camera is revealed.
        // Reversing the lift restores that page, then continues the original strokes.
        public bool Show(bool returning, bool settings)
        {
            if (returning && page == null) return false;
            if (!eyes)
            {
                eyes = Camera.main;
                if (!eyes) return true;
                RenderPipelineManager.beginCameraRendering += Enqueue;
            }
            if (returning || lift > 0)
            {
                // Shorten the return if the drawing was interrupted.
                float duration = ReturnSeconds * Mathf.Lerp(.14f, 1, elapsed / DrawSeconds);
                lift = Mathf.MoveTowards(lift, returning ? 1 : 0, Time.unscaledDeltaTime * Speed / duration);
                return lift < 1;
            }
            if (!captured) return true;
            float step = Mathf.Min(Time.unscaledDeltaTime, .05f);
            // Reverse from the current stroke, even if Back interrupts the list.
            // The last rows keep soaking after the scene and heading have stopped.
            float lastTurn = Turn;
            keysTime = ReadingKeys ? Mathf.Min(KeysWriteSeconds, keysTime + step)
                : Mathf.Max(0, keysTime - step * KeysWriteSeconds / KeysBackSeconds);
            // Ease the entire sheet on the same reversible clock. Retain a
            // little motion at either end so Back starts drawing out ink at once.
            float t = keysTime / KeysWriteSeconds;
            pen.SetFloat("_ListProgress", Mathf.Lerp(t, Mathf.SmoothStep(0, 1, t), .84f));
            if (elapsed >= Finish && lastTurn == Turn && panel == settings) return true;
            panel = settings;
            pen.SetFloat("_Panel", panel ? 1 : 0);
            pen.SetFloat("_Turn", Turn);
            var previous = RenderTexture.active;
            // A slow capture frame should not skip the start of the color drain.
            if (page == null) Sketch();
            else elapsed = Mathf.Min(elapsed + step * Speed, Finish);
            pen.SetVector("_Timing", new Vector4(PenClock(elapsed), DrawSeconds, SettleSeconds * Speed, DrainSeconds));
            Graphics.Blit(scene?.rt, page.rt, pen, 1);
            RenderTexture.active = previous;
            // Retain stroke times and the original paper until the book closes.
            // The colour capture can go as soon as the drawing has settled.
            if (elapsed >= Finish && scene != null)
            {
                scene.Release();
                scene = null;
            }
            return true;
        }

        void Enqueue(ScriptableRenderContext context, Camera camera)
        {
            if (camera == eyes) camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(this);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var data = frame.Get<UniversalResourceData>();
            if (!captured)
            {
                int w = eyes.pixelWidth, h = eyes.pixelHeight;
                scene = RTHandles.Alloc(w, h, colorFormat: GraphicsFormat.R8G8B8A8_SRGB,
                    filterMode: FilterMode.Bilinear, wrapMode: TextureWrapMode.Clamp, name: "Pause color");
                depth = RTHandles.Alloc(w, h, colorFormat: GraphicsFormat.R32_SFloat,
                    wrapMode: TextureWrapMode.Clamp, name: "Pause depth");
                graph.AddBlitPass(data.activeColorTexture, graph.ImportTexture(scene), Vector2.one, Vector2.zero);
                graph.AddBlitPass(data.activeDepthTexture, graph.ImportTexture(depth), Vector2.one, Vector2.zero);
                float focalLength = PaperHeight*.5f / Mathf.Tan(eyes.fieldOfView*Mathf.Deg2Rad*.5f);
                pen.SetVector("_Paper", new Vector4(PaperHeight*w/h, PaperHeight, focalLength, StrokeSpacing));
                pen.SetVector("_Lens", new Vector4(eyes.nearClipPlane, eyes.farClipPlane, 0, 0));
                RememberBarrels();
                captured = true;
                return;
            }
            if (page == null) return;
            // Crop only the scene when resizing. Anchor the writing to the
            // new screen edges, even while the drawing is lifting away.
            float aspect = (float)eyes.pixelWidth * page.rt.height / (eyes.pixelHeight * page.rt.width);
            var scale = new Vector2(Mathf.Min(1,aspect), Mathf.Min(1,1/aspect));
            var live = data.activeColorTexture;
            var desc = graph.GetTextureDesc(live);
            desc.colorFormat = page.rt.graphicsFormat;
            data.cameraColor = graph.CreateTexture(desc);
            float width = PaperHeight * eyes.pixelWidth / eyes.pixelHeight;
            keyColumns = PauseKeys.Columns(width);
            pen.SetVector("_KeyColumns", keyColumns);
            pen.SetVector("_Lift", new Vector4(scale.x, scale.y, Ease(lift), width));
            if (lift == 0)
            {
                graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(graph.ImportTexture(page), data.cameraColor, pen, 5));
                return;
            }
            pen.SetTexture("_Page", page.rt);
            graph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(live, data.cameraColor, pen, 4));
        }

        // Narrow raised bands break the depth gradient. Keep the real bore
        // direction across those bands so the pen can turn around the gun.
        void RememberBarrels()
        {
            var battery = deck.Battery;
            for (int i = 0; i < GunBattery.Count; i++)
            {
                var gun = battery.Guns[i];
                var axis = GunBattery.Bore(i, gun.Traverse, gun.Elevation) * Vector3.forward;
                pivots[i] = eyes.transform.InverseTransformPoint(GunBattery.Pivot(i));
                pivots[i].w = battery.Installed(i) ? .235f * battery.Scale[i].y : 0;
                bores[i] = eyes.transform.InverseTransformDirection(axis);
                bores[i].w = battery.Length(i);
            }
            pen.SetVectorArray("_Pivot", pivots);
            pen.SetVectorArray("_Bore", bores);
        }

        // Rotate into the gaps from the previous opening, then jitter each
        // drop independently. Keep the centre of the sheet clear.
        void PlaceDrops(float paperWidth)
        {
            float Roll() => (float)variations.NextDouble();
            float sector = 2*Mathf.PI/drops.Length;
            float turn = sector*(variations.Next(drops.Length) + .43f + .14f*Roll());
            blotAngle = Mathf.Repeat(blotAngle + turn, 2*Mathf.PI);
            for (int i = 0; i < drops.Length; i++)
            {
                float angle = blotAngle + i*sector + .38f*(Roll()-.5f);
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var pos = Vector2.one*.5f + dir*((.32f+.125f*Roll())/Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.y)));
                // Let a drop fall off the sheet if it would read as punctuation.
                if (PauseLettering.OverlapsInk(pos.x * paperWidth, pos.y * PaperHeight))
                    pos = -Vector2.one;
                drops[i] = new Vector4(pos.x, pos.y, (6.2f-1.84f*i)*(.77f+.41f*Roll()), 0);
            }
            pen.SetVectorArray("_Drops", drops);
            pen.SetFloat("_Variation", 97*Roll());
        }

        void Sketch()
        {
            int w = scene.rt.width, h = scene.rt.height;
            page = RTHandles.Alloc(w, h, colorFormat: GraphicsFormat.R8G8B8A8_SRGB,
                filterMode: FilterMode.Bilinear, wrapMode: TextureWrapMode.Clamp, name: "Pause drawing");
            marks = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            marks.wrapMode = TextureWrapMode.Clamp;
            marks.filterMode = FilterMode.Bilinear;
            float paperWidth = PaperHeight*w/h;
            PlaceDrops(paperWidth);

            // Average edge coverage and color over successively larger neighbourhoods.
            var descriptor = new RenderTextureDescriptor(Mathf.CeilToInt(paperWidth), (int)PaperHeight,
                GraphicsFormat.R8G8B8A8_UNorm, 0) { useMipMap = true, autoGenerateMips = false, mipCount = 6 };
            var density = RenderTexture.GetTemporary(descriptor);
            density.wrapMode = TextureWrapMode.Clamp;
            density.filterMode = FilterMode.Trilinear;
            Graphics.Blit(scene.rt, density, pen, 3);
            density.GenerateMips();
            pen.SetTexture("_Density", density);
            pen.SetTexture("_Depth", depth.rt);
            Graphics.Blit(scene.rt, marks, pen, 0);

            // Each quad carries a small fan of tapered pen strokes, once per pause.
            int rows = Mathf.CeilToInt(PaperHeight / StrokeSpacing);
            int cols = Mathf.CeilToInt(paperWidth / StrokeSpacing);
            // Pressure and arrival time are independent of the outline beneath.
            hatches = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.RGHalf, RenderTextureReadWrite.Linear);
            RenderTexture.active = hatches;
            GL.Clear(false, true, Color.clear);
            pen.SetTexture("_World", scene.rt);
            pen.SetPass(2);
            Graphics.DrawProceduralNow(MeshTopology.Triangles, 6*rows*cols);
            pen.SetTexture("_World", null);
            pen.SetTexture("_Density", null);
            RenderTexture.ReleaseTemporary(density);
            pen.SetTexture("_Depth", null);
            depth.Release();
            depth = null;
            pen.SetTexture("_Marks", marks);
            pen.SetTexture("_Hatches", hatches);
        }

        void ReleaseSource()
        {
            pen.SetTexture("_Marks", null);
            if (marks) RenderTexture.ReleaseTemporary(marks);
            marks = null;
            pen.SetTexture("_Hatches", null);
            if (hatches) RenderTexture.ReleaseTemporary(hatches);
            hatches = null;
            scene?.Release();
            scene = null;
            depth?.Release();
            depth = null;
        }

        public void Close()
        {
            if (ReferenceEquals(eyes, null)) return;
            RenderPipelineManager.beginCameraRendering -= Enqueue;
            eyes = null;
            captured = false;
            Back();
            elapsed = lift = keysTime = backHover = 0;
            hover = Vector4.zero;
            ReleaseSource();
            pen.SetTexture("_Page", null);
            page?.Release();
            page = null;
        }

        public void Dispose()
        {
            Close();
            Object.Destroy(letters);
            Object.Destroy(keys);
            Object.Destroy(pen);
        }
    }
}
