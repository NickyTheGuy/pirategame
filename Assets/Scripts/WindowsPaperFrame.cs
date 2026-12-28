#if UNITY_STANDALONE_WIN && !UNITY_EDITOR && !UNITY_SERVER
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace PirateGame
{
    // Keep the real resizable window and its client coordinates. Only the
    // non-client area is painted here, so gameplay and UI input stay aligned.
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

        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int left, top, right, bottom; }
        [StructLayout(LayoutKind.Sequential)]
        struct Tracking { public int size, flags; public IntPtr window; public int time; }
        delegate IntPtr Procedure(IntPtr window, int message, IntPtr wp, IntPtr lp, UIntPtr id, UIntPtr data);

        [DllImport("user32")] static extern IntPtr GetActiveWindow();
        [DllImport("user32")] static extern int GetWindowLongW(IntPtr w, int index);
        [DllImport("user32")] static extern int GetDpiForWindow(IntPtr w);
        [DllImport("user32")] static extern int GetSystemMetricsForDpi(int index, int dpi);
        [DllImport("user32")] static extern bool GetWindowRect(IntPtr w, out Rect bounds);
        [DllImport("user32")] static extern bool IsZoomed(IntPtr w);
        [DllImport("user32")] static extern bool IsIconic(IntPtr w);
        [DllImport("user32")] static extern IntPtr GetWindowDC(IntPtr w);
        [DllImport("user32")] static extern int ReleaseDC(IntPtr w, IntPtr dc);
        [DllImport("user32")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int width, int height, int flags);
        [DllImport("user32")] static extern int SetWindowRgn(IntPtr w, IntPtr region, bool paint);
        [DllImport("user32")] static extern IntPtr SetCapture(IntPtr w);
        [DllImport("user32")] static extern bool ReleaseCapture();
        [DllImport("user32")] static extern bool TrackMouseEvent(ref Tracking tracking);
        [DllImport("user32")] static extern bool PostMessageW(IntPtr w, int message, IntPtr wp, IntPtr lp);
        [DllImport("gdi32")] static extern IntPtr CreateRoundRectRgn(int x, int y, int w, int h, int ew, int eh);
        [DllImport("gdi32")] static extern bool DeleteObject(IntPtr handle);
        [DllImport("gdi32")] static extern int SetDIBitsToDevice(IntPtr dc, int x, int y, int width, int height,
            int sx, int sy, int start, int rows, uint[] pixels, int[] header, int colorMode);
        [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr w, int key, ref int value, int size);
        [DllImport("comctl32", ExactSpelling=true)] static extern bool SetWindowSubclass(IntPtr w, Procedure proc, UIntPtr id, UIntPtr data);
        [DllImport("comctl32", ExactSpelling=true)] static extern bool RemoveWindowSubclass(IntPtr w, Procedure proc, UIntPtr id);
        [DllImport("comctl32", ExactSpelling=true)] static extern IntPtr DefSubclassProc(IntPtr w, int message, IntPtr wp, IntPtr lp);

        static readonly Procedure Callback = Handle;
        static Color32[] paper;
        static int width, height, dpi, rim, title, button, hover, pressed;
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
            SetWindowPos(w, IntPtr.Zero, 0, 0, 0, 0, 0x37); // FRAMECHANGED, no move, resize, activation or reordering
            Refresh(w);
        }

        static bool Windowed(IntPtr w) => (GetWindowLongW(w, Style) & Caption) == Caption;
        static bool Control(int hit) => hit == Min || hit == Max || hit == Close;
        static int Scale(int points) => (points * dpi + 48) / 96;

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
                if (width != 0) { width = height = hover = 0; SetWindowRgn(w, IntPtr.Zero, true); }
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
            int diameter = Scale(8);
            var region = zoom ? IntPtr.Zero : CreateRoundRectRgn(0, 0, x+1, y+1, diameter, diameter);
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
            hover = hit;
            if (hit != 0)
            {
                var tracking = new Tracking { size=Marshal.SizeOf<Tracking>(), flags=0x12, window=w };
                TrackMouseEvent(ref tracking); // TME_LEAVE | TME_NONCLIENT
            }
            Paint(w, true);
        }

        [AOT.MonoPInvokeCallback(typeof(Procedure))]
        static IntPtr Handle(IntPtr w, int message, IntPtr wp, IntPtr lp, UIntPtr id, UIntPtr data)
        {
            if (message == NcDestroy)
                RemoveWindowSubclass(w, Callback, id);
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
                        var client = Marshal.PtrToStructure<Rect>(lp);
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

        // Positive on the inside. At the tangent points the arc meets the
        // straight edges without changing the apparent weight of the ink.
        static float Inset(float x, float y, float radius)
        {
            if (x >= radius || y >= radius) return Math.Min(x,y);
            float dx = radius-x, dy = radius-y;
            return radius-Mathf.Sqrt(dx*dx+dy*dy);
        }

        static uint Pixel(int x, int y)
        {
            int u = x*WindowPaper.width/width;
            int v = WindowPaper.height-1-y*WindowPaper.height/height;
            Color32 c = paper[v*WindowPaper.width+u];
            int edge = Math.Min(x,width-x-1), foot = height-y-1;
            float radius = maximized ? 0 : Scale(4);
            float outer = Inset(edge+.5f,Math.Min(y,foot)+.5f,radius);
            float border = Scale(1);
            if (outer < border+.5f)
                c = Color32.Lerp(c,new Color32(0,0,0,255),.5f*Mathf.Clamp01(border+.5f-outer));
            if (outer > border && y < Scale(4))
            {
                float light = Mathf.Clamp01(1-Math.Abs(outer-border-.5f));
                light *= Mathf.Clamp01((Scale(4)-y)/(Scale(4)-border));
                c = Color32.Lerp(c,new Color32(255,255,255,255),.68f*light);
            }
            // Keep the complete arc on our side of the rectangular game surface.
            float offset = radius*.30f+.5f;
            float inkEdge = Inset(edge-rim+.5f+offset,Math.Min(y-title,foot-rim)+.5f+offset,radius);
            if (Math.Abs(inkEdge)<1)
                c = Color32.Lerp(c,new Color32(55,29,12,255),.72f*(1-Math.Abs(inkEdge)));
            if (y >= Scale(3) && y < title-Scale(3) && x >= width-3*button && edge >= Scale(3))
            {
                int index = (width-x-1)/button;
                float dx = (x+.5f-width+(index+.5f)*button)*96/dpi;
                float dy = (y+.5f-title*.5f)*96/dpi;
                int kind = index==0 ? Close : index==1 ? Max : Min;
                if (hover == kind)
                    c = Color32.Lerp(c, kind==Close ? new Color32(163,36,14,255) : new Color32(84,49,21,255),
                        pressed==kind ? .38f : .20f);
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
