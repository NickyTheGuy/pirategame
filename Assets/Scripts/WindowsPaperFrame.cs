#if UNITY_STANDALONE_WIN && !UNITY_EDITOR && !UNITY_SERVER
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PirateGame
{
    // Keep the real resizable window and its client coordinates. The paper
    // is outside the game surface. Only its soft shadow falls inside.
    static class WindowsPaperFrame
    {
        const int Style = -16, Caption = 0xc00000;
        const int Client = 1, Drag = 2, Min = 8, Max = 9, Close = 20;
        const int Left = 10, Right = 11, Top = 12, TopLeft = 13, TopRight = 14,
            Bottom = 15, BottomLeft = 16, BottomRight = 17;
        const int NcCalcSize = 0x83, NcHitTest = 0x84, NcPaint = 0x85, NcActivate = 0x86,
            NcMouseMove = 0xa0, NcButtonDown = 0xa1, NcDoubleClick = 0xa3, NcLeave = 0x2a2,
            MouseMove = 0x200, ButtonUp = 0x202, CaptureChanged = 0x215, SystemCommand = 0x112,
            WindowPosChanged = 0x47, StyleChanged = 0x7d, NcDestroy = 0x82;
        const int Timer = 0x113, WashTimer = 0x50475743;
        const float WashInSeconds = .26f, WashOutSeconds = .32f;

        [StructLayout(LayoutKind.Sequential)]
        struct WinRect { public int left, top, right, bottom; }
        [StructLayout(LayoutKind.Sequential)]
        struct MonitorInfo { public int size; public WinRect display, work; public int flags; }
        [StructLayout(LayoutKind.Sequential)]
        struct Tracking { public int size, flags; public IntPtr window; public int time; }
        delegate IntPtr Procedure(IntPtr window, int message, IntPtr wp, IntPtr lp, UIntPtr id, UIntPtr data);

        [DllImport("user32")] static extern IntPtr GetActiveWindow();
        [DllImport("user32")] static extern int GetWindowLongW(IntPtr w, int index);
        [DllImport("user32")] static extern int GetDpiForWindow(IntPtr w);
        [DllImport("user32")] static extern int GetSystemMetricsForDpi(int index, int dpi);
        [DllImport("user32")] static extern bool GetWindowRect(IntPtr w, out WinRect bounds);
        [DllImport("user32")] static extern IntPtr MonitorFromWindow(IntPtr w, uint flags);
        [DllImport("user32")] static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32")] static extern bool IsZoomed(IntPtr w);
        [DllImport("user32")] static extern bool IsIconic(IntPtr w);
        [DllImport("user32")] static extern IntPtr GetWindowDC(IntPtr w);
        [DllImport("user32")] static extern int ReleaseDC(IntPtr w, IntPtr dc);
        [DllImport("user32")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int width, int height, int flags);
        [DllImport("user32")] static extern int SetWindowRgn(IntPtr w, IntPtr region, bool paint);
        [DllImport("user32")] static extern IntPtr SetCapture(IntPtr w);
        [DllImport("user32")] static extern bool ReleaseCapture();
        [DllImport("user32")] static extern bool TrackMouseEvent(ref Tracking tracking);
        [DllImport("user32")] static extern UIntPtr SetTimer(IntPtr w, UIntPtr id, uint interval, IntPtr callback);
        [DllImport("user32")] static extern bool KillTimer(IntPtr w, UIntPtr id);
        [DllImport("user32")] static extern bool PostMessageW(IntPtr w, int message, IntPtr wp, IntPtr lp);
        [DllImport("gdi32")] static extern IntPtr CreatePolygonRgn(int[] points, int count, int fill);
        [DllImport("gdi32")] static extern bool DeleteObject(IntPtr handle);
        [DllImport("gdi32")] static extern int SetDIBitsToDevice(IntPtr dc, int x, int y, int width, int height,
            int sx, int sy, int start, int rows, uint[] pixels, int[] header, int colorMode);
        [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr w, int key, ref int value, int size);
        [DllImport("comctl32", ExactSpelling=true)] static extern bool SetWindowSubclass(IntPtr w, Procedure proc, UIntPtr id, UIntPtr data);
        [DllImport("comctl32", ExactSpelling=true)] static extern bool RemoveWindowSubclass(IntPtr w, Procedure proc, UIntPtr id);
        [DllImport("comctl32", ExactSpelling=true)] static extern IntPtr DefSubclassProc(IntPtr w, int message, IntPtr wp, IntPtr lp);

        static readonly Procedure Callback = Handle;
        static Color32[] paper;
        static Texture2D horizontalShade, verticalShade;
        static int width, height, dpi, rim, title, button, hover, pressed;
        static float wash;
        static long washTick;
        static bool maximized;
        static readonly Strip[] strips = { new(), new(), new(), new() };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        static void Start()
        {
            if (Application.isBatchMode) return;
            Application.onBeforeRender += Install;
            Install();
        }

        static void Install()
        {
            var w = GetActiveWindow();
            if (w == IntPtr.Zero) return;
            var shader = Resources.Load<Shader>("PauseDrawing");
            if (!shader) return;
            Application.onBeforeRender -= Install;
            var sheet = WindowPaper.Create(shader);
            paper = sheet.GetPixels32();
            UnityEngine.Object.Destroy(sheet);
            if (!SetWindowSubclass(w, Callback, UIntPtr.Zero, UIntPtr.Zero)) return;
            // Disable the compositor's second caption and automatic Windows 11 rounding.
            int disabled = 1;
            DwmSetWindowAttribute(w, 2, ref disabled, sizeof(int));
            DwmSetWindowAttribute(w, 33, ref disabled, sizeof(int));
            // Apply the caption change and launch position together. Later
            // resizing, dragging and fullscreen transitions belong to the player.
            var info = new MonitorInfo { size = Marshal.SizeOf<MonitorInfo>() };
            const int frameChanged = 0x35; // Keep size, activation and Z order.
            if (!Screen.fullScreen && Windowed(w) && !IsZoomed(w) && !IsIconic(w) &&
                GetWindowRect(w, out var r) && GetMonitorInfoW(MonitorFromWindow(w, 2), ref info))
            {
                var origin = LaunchOrigin(r, info);
                SetWindowPos(w, IntPtr.Zero, origin.x, origin.y, 0, 0, frameChanged);
            }
            else SetWindowPos(w, IntPtr.Zero, 0, 0, 0, 0, frameChanged | 2); // Keep position too.
            Refresh(w);
        }

        static Vector2Int LaunchOrigin(WinRect window, MonitorInfo monitor)
        {
            int w = window.right - window.left, h = window.bottom - window.top;
            var screen = monitor.display;
            var area = monitor.work;
            int x = screen.left + (screen.right - screen.left - w) / 2;
            int y = screen.top + (screen.bottom - screen.top - h) / 2;
            return new Vector2Int(Math.Max(area.left, Math.Min(x, area.right - w)),
                                  Math.Max(area.top, Math.Min(y, area.bottom - h)));
        }

        static bool Windowed(IntPtr w) => (GetWindowLongW(w, Style) & Caption) == Caption;
        static bool Control(int hit) => hit == Min || hit == Max || hit == Close;
        static int Scale(int points) => (points * dpi + 48) / 96;

        static Texture2D ShadowRamp(bool horizontal)
        {
            const int samples = 32;
            var ramp = new Texture2D(horizontal ? samples : 1, horizontal ? 1 : samples,
                TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int i=0; i<samples; i++)
            {
                float fade = 1-i/(samples-1f);
                ramp.SetPixel(horizontal ? i : 0, horizontal ? 0 : i,
                    new Color(.14f,.067f,.025f,.18f*fade*fade));
            }
            ramp.Apply(false,true);
            return ramp;
        }

        public static void DrawShadow()
        {
            if (width == 0 || Screen.fullScreen || Event.current.type != EventType.Repaint) return;
            if (!horizontalShade) horizontalShade = ShadowRamp(true);
            if (!verticalShade) verticalShade = ShadowRamp(false);
            int w = Screen.width, h = Screen.height, span = Scale(4);
            GUI.DrawTextureWithTexCoords(new Rect(0,0,span,h),horizontalShade,new Rect(0,0,1,1));
            GUI.DrawTextureWithTexCoords(new Rect(w-span,0,span,h),horizontalShade,new Rect(1,0,-1,1));
            GUI.DrawTextureWithTexCoords(new Rect(0,0,w,span),verticalShade,new Rect(0,1,1,-1));
            GUI.DrawTextureWithTexCoords(new Rect(0,h-span,w,span),verticalShade,new Rect(0,0,1,1));
        }

        static void Metrics(int resolution)
        {
            dpi = resolution;
            rim = Scale(8);
            title = GetSystemMetricsForDpi(4, dpi) + GetSystemMetricsForDpi(33, dpi) + GetSystemMetricsForDpi(92, dpi);
            button = Scale(46);
        }

        static void Refresh(IntPtr w)
        {
            if (!Windowed(w))
            {
                if (width != 0)
                {
                    StopWash(w);
                    wash = 0;
                    width = height = hover = pressed = 0;
                    SetWindowRgn(w, IntPtr.Zero, true);
                }
                return;
            }
            if (IsIconic(w) || !GetWindowRect(w, out var r)) return;
            int x = r.right - r.left, y = r.bottom - r.top;
            bool zoom = IsZoomed(w);
            int resolution = GetDpiForWindow(w);
            if (width == x && height == y && maximized == zoom && dpi == resolution) return;
            Metrics(resolution);
            width = x;
            height = y;
            maximized = zoom;
            var region = IntPtr.Zero;
            if (!zoom && x > 2*rim && y > title+rim)
            {
                var points = Perimeter();
                region = CreatePolygonRgn(points,points.Length/2,1);
            }
            if (SetWindowRgn(w, region, true) == 0 && region != IntPtr.Zero) DeleteObject(region);
            Paint(w);
        }

        static int Hit(int x, int y)
        {
            if (!maximized)
            {
                if (y < Scale(4)) return x < rim ? TopLeft : x >= width-rim ? TopRight : Top;
                if (y >= height-rim) return x < rim ? BottomLeft : x >= width-rim ? BottomRight : Bottom;
                if (x < rim) return Left;
                if (x >= width-rim) return Right;
            }
            if (y >= title) return Client;
            int fromRight = width - x;
            return fromRight <= button ? Close : fromRight <= button*2 ? Max : fromRight <= button*3 ? Min : Drag;
        }

        static void Hover(IntPtr w, int hit)
        {
            if (!Control(hit)) hit = 0;
            if (hover == hit) return;
            bool changeWash = hover == Close || hit == Close;
            hover = hit;
            if (changeWash && washTick == 0)
            {
                if (SetTimer(w, (UIntPtr)WashTimer, 16, IntPtr.Zero) != UIntPtr.Zero)
                    washTick = System.Diagnostics.Stopwatch.GetTimestamp();
                else wash = hover == Close ? 1 : 0;
            }
            if (hit != 0)
            {
                var tracking = new Tracking { size=Marshal.SizeOf<Tracking>(), flags=0x12, window=w };
                TrackMouseEvent(ref tracking); // TME_LEAVE | TME_NONCLIENT
            }
            Paint(w, true);
        }

        static void StopWash(IntPtr w)
        {
            if (washTick != 0) KillTimer(w, (UIntPtr)WashTimer);
            washTick = 0;
        }

        // Only the close button changes between ticks. Reversing a hover
        // keeps the current amount of pigment, even during a captured press.
        static void FadeWash(IntPtr w)
        {
            if (washTick == 0) return;
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            float dt = (now - washTick) / (float)System.Diagnostics.Stopwatch.Frequency;
            washTick = now;
            bool wet = hover == Close;
            wash = Mathf.MoveTowards(wash, wet ? 1 : 0, dt / (wet ? WashInSeconds : WashOutSeconds));
            if (wash == (wet ? 1 : 0)) StopWash(w);
            if (width < button || IsIconic(w)) return;
            var dc = GetWindowDC(w);
            if (dc == IntPtr.Zero) return;
            try { strips[0].Draw(dc, width-button, 0, button, title); }
            finally { ReleaseDC(w, dc); }
        }

        [AOT.MonoPInvokeCallback(typeof(Procedure))]
        static IntPtr Handle(IntPtr w, int message, IntPtr wp, IntPtr lp, UIntPtr id, UIntPtr data)
        {
            if (message == NcDestroy)
            {
                StopWash(w);
                RemoveWindowSubclass(w, Callback, id);
            }
            else if (message == Timer && wp == (IntPtr)WashTimer)
            {
                FadeWash(w);
                return IntPtr.Zero;
            }
            else if (message == WindowPosChanged || message == StyleChanged)
            {
                var result = DefSubclassProc(w, message, wp, lp);
                Refresh(w);
                return result;
            }
            else if (Windowed(w))
            {
                int hit = unchecked((int)wp.ToInt64());
                switch (message)
                {
                    case NcCalcSize:
                        // Both RECT and NCCALCSIZE_PARAMS begin with the proposed rectangle.
                        Metrics(GetDpiForWindow(w));
                        var client = Marshal.PtrToStructure<WinRect>(lp);
                        client.left += rim; client.right -= rim; client.top += title; client.bottom -= rim;
                        Marshal.StructureToPtr(client, lp, false);
                        return IntPtr.Zero;
                    case NcHitTest:
                        if (width == 0 || !GetWindowRect(w, out var r)) break;
                        long pos = lp.ToInt64();
                        return (IntPtr)Hit((short)pos - r.left, (short)(pos >> 16) - r.top);
                    case NcActivate: Paint(w); return (IntPtr)1;
                    case NcPaint: Paint(w); return IntPtr.Zero;
                    case NcMouseMove:
                        Hover(w, hit);
                        if (Control(hit)) return IntPtr.Zero;
                        break;
                    case NcLeave: Hover(w, 0); break;
                    case NcButtonDown:
                    case NcDoubleClick:
                        if (!Control(hit)) break;
                        pressed = hit;
                        SetCapture(w);
                        Paint(w, true);
                        return IntPtr.Zero;
                    case MouseMove:
                    case ButtonUp:
                        if (pressed == 0) break;
                        long point = lp.ToInt64();
                        Hover(w, Hit((short)point + rim, (short)(point >> 16) + title));
                        if (message == ButtonUp)
                        {
                            int chosen = hover == pressed ? pressed : 0;
                            pressed = 0;
                            ReleaseCapture();
                            Hover(w, 0);
                            if (chosen != 0)
                                PostMessageW(w, SystemCommand, (IntPtr)(chosen==Close ? 0xf060 : chosen==Min ? 0xf020 :
                                    maximized ? 0xf120 : 0xf030), IntPtr.Zero);
                        }
                        return IntPtr.Zero;
                    case CaptureChanged: pressed = 0; Hover(w, 0); break;
                }
            }
            return DefSubclassProc(w, message, wp, lp);
        }

        // Top-down 32-bit DIBs cover just the four paper strips. Reuse the
        // buffers while dragging, and repaint only the title bar for hover.
        sealed class Strip
        {
            public uint[] pixels;
            public readonly int[] header = { 40, 0, 0, 0x200001, 0, 0, 0, 0, 0, 0 };

            public void Draw(IntPtr dc, int left, int top, int w, int h)
            {
                if (pixels == null || pixels.Length < w*h) pixels = new uint[w*h];
                for (int y=0, i=0; y<h; y++)
                    for (int x=0; x<w; x++) pixels[i++] = Pixel(left+x,top+y);
                header[1] = w;
                header[2] = -h;
                SetDIBitsToDevice(dc,left,top,w,h,0,0,0,h,pixels,header,0);
            }
        }

        static void Paint(IntPtr w, bool captionOnly=false)
        {
            if (width <= 2*rim || height <= title+rim) return;
            var dc = GetWindowDC(w);
            if (dc == IntPtr.Zero) return;
            try
            {
                strips[0].Draw(dc,0,0,width,title);
                if (captionOnly) return;
                strips[1].Draw(dc,0,height-rim,width,rim);
                strips[2].Draw(dc,0,title,rim,height-title-rim);
                strips[3].Draw(dc,width-rim,title,rim,height-title-rim);
            }
            finally { ReleaseDC(w,dc); }
        }

        // A fixed cut at each position keeps the fibres still during hover.
        static float Fibre(int pos, int side)
        {
            uint seed = unchecked((uint)(pos*747796405 + side*2891336453L));
            seed = unchecked(((seed >> (int)((seed >> 28)+4)) ^ seed)*277803737u);
            return ((seed ^ (seed >> 22)) & 255)/255f;
        }

        // POINT coordinates around the four edges. Break up the turns as
        // well as the straights, keeping the paper within the native bounds.
        static int[] Perimeter()
        {
            int r = Scale(4);
            var points = new int[2*(2*width+2*height)];
            int index = 0;
            for (int side=0; side<4; side++)
            {
                int length = side%2==0 ? width : height;
                for (int i=r; i<length+r; i++)
                {
                    int along = i, depth = (int)(Fibre(i,side)*.54f*dpi/96+.25f);
                    if (i >= length-r)
                    {
                        float t = (i-length+r)/(2f*r);
                        float rough = (Fibre(i,side)-.35f)*dpi/96;
                        along = length-Math.Max(0,(int)(r*(1-t)*(1-t)+(1-t)*rough+.5f));
                        depth = Math.Max(0,(int)(r*t*t+t*rough+.5f));
                    }
                    points[index++] = side==0 ? along : side==1 ? width-depth : side==2 ? width-along : depth;
                    points[index++] = side==0 ? depth : side==1 ? along : side==2 ? height-depth : height-along;
                }
            }
            return points;
        }

        // Positive on the inside of the nominal four-point turn.
        static float Inset(float x, float y, float radius)
        {
            if (x >= radius || y >= radius) return Math.Min(x,y);
            float dx = radius-x, dy = radius-y;
            return radius-Mathf.Sqrt(dx*dx+dy*dy);
        }

        // A broad red brush stroke with a pooled rim and a few dry fibres.
        // Keep its footprint fixed as the wash soaks into the paper.
        static Color32 CloseWash(Color32 sheet, float x, float y)
        {
            float u = x / 20, v = (y + .048f*x) / 11;
            float grain = Fibre((int)((x+24)*4), (int)((y+24)*4)) - .5f;
            float drift = .45f*Mathf.Sin(.67f*x+.36f*y) + .33f*Mathf.Cos(.43f*x-.82f*y);
            float d = 11*(1 - Mathf.Sqrt(u*u + v*v)) + drift + .85f*grain;
            float edge = Mathf.Clamp01(.5f + d*.86f);
            if (edge == 0) return sheet;
            float pool = Mathf.Exp(-2.8f*(d-.85f)*(d-.85f));
            float bloom = .10f*Mathf.Sin(.35f*x+.5f*y) + .07f*Mathf.Cos(.68f*y-.18f*x);
            float density = .57f + .23f*pool + bloom + .29f*grain;
            float amount = wash*wash*(3-2*wash);
            if (pressed == Close && hover == Close) amount = Mathf.Lerp(amount, 1, .55f) * 1.3f;
            var pigment = Color32.Lerp(new Color32(211,49,25,255), new Color32(143,26,9,255), pool*.70f);
            return Color32.Lerp(sheet, pigment, edge*amount*density);
        }

        static uint Pixel(int x, int y)
        {
            int u = x*WindowPaper.width/width;
            int v = WindowPaper.height-1-y*WindowPaper.height/height;
            Color32 c = paper[v*WindowPaper.width+u];
            int edge = Math.Min(x,width-x-1), foot = height-y-1;
            float radius = maximized ? 0 : Scale(4);
            float outer = Inset(edge+.5f,Math.Min(y,foot)+.5f,radius);
            int side = y<=edge ? 0 : foot<=edge ? 2 : x==edge ? 3 : 1;
            int pos = side==0 ? x : side==1 ? y : side==2 ? width-1-x : foot;
            if (!maximized) outer -= Fibre(pos,side)*.54f*dpi/96;
            float border = Scale(1);
            if (outer < border+.5f)
                c = Color32.Lerp(c,new Color32(0,0,0,255),.10f*Mathf.Clamp01(border+.5f-outer));
            if (outer > border && y < Scale(4))
            {
                float light = Mathf.Clamp01(1-Math.Abs(outer-border-.5f));
                light *= Mathf.Clamp01((Scale(4)-y)/(Scale(4)-border));
                c = Color32.Lerp(c,new Color32(255,255,255,255),.68f*light);
            }
            int inside = Math.Max(rim-edge,Math.Max(title-y,rim-foot));
            if (inside<=Scale(2))
            {
                float tooth = Fibre(pos,side+4);
                float coverage = Mathf.Clamp01((.3f+.54f*tooth)*dpi/96+1-inside);
                c = Color32.Lerp(c,new Color32(51,24,9,255),.59f*coverage);
            }
            if (y >= Scale(3) && y < title-Scale(3) && x >= width-3*button && edge >= Scale(3))
            {
                int index = (width-x-1)/button;
                float dx = (x+.5f-width+(index+.5f)*button)*96/dpi;
                float dy = (y+.5f-title*.5f)*96/dpi;
                int kind = index==0 ? Close : index==1 ? Max : Min;
                if (kind == Close)
                {
                    if (wash > 0 || pressed == Close) c = CloseWash(c, dx, dy);
                }
                else if (hover == kind)
                    c = Color32.Lerp(c, new Color32(84,49,21,255), pressed==kind ? .38f : .20f);
                if (Math.Abs(dx)<9 && Math.Abs(dy)<9)
                {
                    // Slight nib drift along the stroke, independent of display scale.
                    dx += .13f*Mathf.Sin(dy*.81f);
                    dy += .13f*Mathf.Sin(dx*.72f+1);
                    float ax = Math.Abs(dx), ay = Math.Abs(dy);
                    float d = kind==Close ? Math.Max(Math.Abs(ax-ay)*.707f,Math.Max(ax,ay)-5) :
                        kind==Min ? Math.Max(ay,ax-5) : Math.Abs(Math.Max(ax,ay)-5);
                    if (kind==Max && maximized)
                    {
                        float front = Math.Max(Math.Abs(dx+1.4f),Math.Abs(dy-1.4f));
                        float back = Math.Max(Math.Abs(dx-1.4f),Math.Abs(dy+1.4f));
                        d = Math.Min(Math.Abs(front-4),Math.Max(Math.Abs(back-4),4-front));
                    }
                    float ink = Mathf.Clamp01(.5f+(.65f+.07f*Mathf.Sin(dx+dy)-d)*dpi/96);
                    c = Color32.Lerp(c,new Color32(49,26,12,255),ink);
                }
            }
            return (uint)(c.r<<16 | c.g<<8 | c.b);
        }
    }
}
#endif
