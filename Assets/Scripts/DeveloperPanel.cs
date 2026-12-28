using UnityEngine;
using UnityEngine.InputSystem;
using Kind = PirateGame.DeveloperOptions.Kind;

namespace PirateGame
{
    // Drawn over the running voyage. All coordinates are in panel points.
    internal sealed partial class DeveloperPanel
    {
        // Reserve a shared slot after the rail for an optional direction
        // indicator. The knob can reach either end without covering it.
        internal const float Width = 348, Track = 110;
        const float Header = 28, ContentTop = Header + 6, RowHeight = 29, DividerHeight = 17;
        const float FieldWidth = 180, LabelGap = 16;
        float measuredScale;
        float Control { get; set; } = 136;
        float LabelEnd => Control - LabelGap;
        internal float Start => Control + 5;
        // Nonnegative targets index the original rows, even if some are hidden.
        const int None = -1, Title = -2, Reset = -3, Close = -4, Scrollbar = -5;
        Material frame;
        static readonly Color Line = new(1,1,1,.25f);
        static readonly Color Divider = new(1,1,1,Line.a * .75f);
        static readonly Color Hover = new(1,1,1,.14f);
        readonly DeckSession deck;
        readonly DeveloperOptions options;
        readonly float[] centers;
        GUIStyle label;
        Texture2D resetIcon, closeIcon, direction, checkedBox, emptyBox;
        int drag = None;
        float scale, height, scroll, overflow, thumbHeight, thumbOffset;
        Vector2 at, grip, pointer, origin;
        Vector2? savedPointer;
        bool placed;

        internal DeveloperPanel(DeckSession deck)
        {
            this.deck = deck;
            options = DeveloperOptions.ForVoyage(deck);
            centers = new float[options.Rows.Count];
        }

        internal void Toggle(Vector2? releasePoint = null)
        {
            DismissMenu();
            drag = None;
            var mouse = Application.isFocused ? Mouse.current : null;
            if (deck.DeveloperOpen && mouse != null)
            {
                // Capture before mouse look locks the cursor to the centre.
                // Panel coordinates keep the same control under the pointer
                // even when the window changes size between visits.
                Layout();
                savedPointer = Local(releasePoint ?? mouse.position.ReadValue());
            }
            deck.DeveloperOpen = !deck.DeveloperOpen;
            deck.RefreshCursor();
            if (deck.DeveloperOpen && mouse != null && savedPointer is Vector2 saved)
            {
                var target = ScreenPoint(saved.x,saved.y);
                target.x = Mathf.Clamp(target.x, 0, Screen.width-1);
                target.y = Mathf.Clamp(target.y, 0, Screen.height-1);
                if (Application.isBatchMode) InputSystem.QueueDeltaStateEvent(mouse.position,target);
                else mouse.WarpCursorPosition(target);
                pointer = Local(target);
            }
        }

        // A single layout drives painting, hit testing and scrolling. Defer
        // separators so empty or hidden groups leave no stray lines.
        void Layout()
        {
            float y = ContentTop + 3.5f;
            int divider = None;
            bool any = false;
            for (int i=0; i<centers.Length; ++i)
            {
                var row = options.Rows[i];
                centers[i] = -1;
                if (row.Visible?.Invoke() == false) continue;
                if (row.Type == Kind.Separator)
                {
                    if (any) divider = i;
                    continue;
                }
                if (divider != None)
                {
                    centers[divider] = y + DividerHeight/2;
                    y += DividerHeight;
                    divider = None;
                }
                centers[i] = y + RowHeight/2;
                y += RowHeight;
                any = true;
            }
            float content = y + 8.5f;
            scale = Mathf.Min(Mathf.Clamp(Screen.height / 880f, 1, 2),
                Mathf.Min(Screen.width / (Width + 12), Screen.height / 192f));
            height = Mathf.Min(content, Screen.height / scale - 12);
            overflow = content - height;
            scroll = Mathf.Clamp(scroll, 0, overflow);
            thumbHeight = Mathf.Max(18, ScrollTrack * (height - ContentTop) / (content - ContentTop));
            if (!placed) at = new Vector2(Screen.width / scale - Width - 16, 16);
            at.x = Mathf.Clamp(at.x, 6, Screen.width / scale - Width - 6);
            at.y = Mathf.Clamp(at.y, 6, Screen.height / scale - height - 6);
        }

        // Centre the full span from the widest left label to the far edge
        // of the field. The title buttons and scrollbar have their own margins.
        void CentreColumns()
        {
            label.fontStyle = FontStyle.Normal;
            label.fontSize = Mathf.RoundToInt(13*scale);
            var content = new GUIContent();
            float widest = 0;
            foreach (var row in options.Rows)
            {
                content.text = row.Type == Kind.Checkbox ? row.Group : row.Label;
                if (string.IsNullOrEmpty(content.text)) continue;
                widest = Mathf.Max(widest, label.CalcSize(content).x);
            }
            Control = (Width + widest/scale + LabelGap - FieldWidth)/2;
            measuredScale = scale;
        }

        float ScrollTrack => height - ContentTop - 8;
        float ThumbTop => ContentTop + 4 + (ScrollTrack - thumbHeight)*scroll/overflow;
        Vector2 Local(Vector2 screen) => new Vector2(screen.x, Screen.height - screen.y) / scale - at;

        internal Vector2 ScreenPoint(float x, float y)
        {
            Layout();
            return new Vector2((at.x+x)*scale, Screen.height-(at.y+y)*scale);
        }

        int Hit(Vector2 p)
        {
            if (p.x < 0 || p.x > Width || p.y < 0 || p.y > height) return None;
            if (p.y < Header)
            {
                if (p.x < Header) return Close;
                if (p.x > Width-Header) return Reset;
                return Title;
            }
            if (p.y < ContentTop) return None;
            if (overflow > 0 && p.x >= Width-11) return Scrollbar;
            for (int i=0; i<centers.Length; ++i)
            {
                if (centers[i] < 0 || Mathf.Abs(p.y + scroll - centers[i]) > 13) continue;
                var row = options.Rows[i];
                if (row.Editable?.Invoke() != true) continue;
                if (row.Type == Kind.Menu && MenuField(centers[i]-scroll).Contains(p)) return i;
                if (row.Type == Kind.Checkbox && p.x >= Control-5 && p.x <= Control+FieldWidth) return i;
                if (row.Type == Kind.Slider && p.x >= Start-10 && p.x <= Start+Track+10) return i;
            }
            return None;
        }

        internal void Handle(Vector2 point, Vector2? press, bool release, bool focused, float wheel = 0)
        {
            Layout();
            if (!focused) { DismissMenu(); drag = None; pointer = Vector2.left; return; }
            pointer = Local(point);
            if (menuRow != None)
            {
                HandleMenu(press,release);
                return;
            }
            if (press.HasValue)
            {
                grip = Local(press.Value);
                drag = Hit(grip);
                if (drag >= 0 && options.Rows[drag].Type == Kind.Menu)
                {
                    menuRow = drag;
                    drag = None;
                    menuPress = None;
                    openingPress = !release;
                    return;
                }
                if (drag == Scrollbar)
                    thumbOffset = grip.y >= ThumbTop && grip.y <= ThumbTop+thumbHeight
                        ? grip.y - ThumbTop : thumbHeight/2;
            }
            if (drag == Title)
            {
                at += pointer - grip;
                placed = true;
                Layout();
                pointer = Local(point);
            }
            else if (drag == Scrollbar && overflow > 0)
                scroll = overflow * Mathf.Clamp01((pointer.y-ContentTop-4-thumbOffset)/(ScrollTrack-thumbHeight));
            else if (drag >= 0)
            {
                var row = options.Rows[drag];
                if (centers[drag] < 0 || !row.Editable()) drag = None;
                else row.Slide?.Invoke((pointer.x-Start)/Track);
            }
            else if (drag == None && wheel != 0 && new Rect(0,0,Width,height).Contains(pointer))
                scroll = Mathf.Clamp(scroll - Mathf.Clamp(wheel,-120,120)*RowHeight/120, 0, overflow);

            if (!release) return;
            if (drag == Hit(pointer))
            {
                if (drag == Close) Toggle(point);
                else if (drag == Reset) options.Reset();
                else if (drag >= 0) options.Rows[drag].Toggle?.Invoke();
            }
            drag = None;
        }

        Rect Box(float x,float y,float w,float h) => new(Mathf.Round((origin.x+x)*scale),
            Mathf.Round((origin.y+y)*scale), Mathf.Round(w*scale), Mathf.Round(h*scale));

        void Fill(float x,float y,float w,float h,Color color,float radius=0,float border=0)
        {
            if (w <= 0) return;
            GUI.DrawTexture(Box(x,y,w,h), Texture2D.whiteTexture, ScaleMode.StretchToFill,
                true, 0, color, border*scale, radius*scale);
        }

        void Text(float x,float y,float width,string value,TextAnchor anchor=TextAnchor.MiddleCenter,
            int size=13, bool bold=false)
        {
            label.alignment = anchor;
            label.fontSize = Mathf.RoundToInt(size*scale);
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            GUI.Label(Box(x,y-11,width,22),value,label);
        }

        void Slider(DeveloperOptions.Row row,float y,bool hot)
        {
            Text(10,y,LabelEnd-10,row.Label,TextAnchor.MiddleRight);
            if (row.Angle != null)
            {
                var arrow = Box(Start+Track+9,y-7,14,14);
                var matrix = GUI.matrix;
                GUIUtility.RotateAroundPivot(row.Angle(),arrow.center);
                GUI.DrawTexture(arrow,direction);
                GUI.matrix = matrix;
            }
            Text(Control+FieldWidth-39,y,39,row.Display(),TextAnchor.MiddleRight,12);
            float x = Start + row.Position()*Track;
            Fill(Start,y-1.5f,x-Start-7,3,Color.white,1.5f);
            Fill(x+7,y-1.5f,Start+Track-x-7,3,new Color(1,1,1,.46f),1.5f,1);
            if (hot) Fill(x-9,y-9,18,18,Hover,9);
            Fill(x-5,y-5,10,10,Color.white,5);
        }

        internal static Rect TitleIcon(bool close)
        {
            const float size = 16, inset = (Header-size)/2;
            return new Rect(close ? inset : Width-inset-size, inset, size, size);
        }

        void Button(int id, Texture2D icon)
        {
            var r = TitleIcon(id == Close);
            if (Hit(pointer) == id) Fill(r.center.x-12,r.center.y-12,24,24,Hover,12);
            GUI.DrawTexture(Box(r.x,r.y,r.width,r.height),icon);
        }

        internal void Draw()
        {
            if (!deck.DeveloperOpen || Event.current.type != EventType.Repaint) return;
            if (label == null) Prepare();
            Layout();
            if (measuredScale != scale) CentreColumns();
            int depth = GUI.depth;
            Color tint = GUI.color;
            GUI.depth = -30000;
            GUI.color = Color.white;
            origin = at;
            var bounds = Box(0,0,Width,height);
            float padding = Mathf.Ceil(14*scale);
            frame.SetVector("_Frame",new Vector4(bounds.width,bounds.height,Mathf.Round(Header*scale),scale));
            frame.SetFloat("_Padding",padding);
            Graphics.DrawTexture(new Rect(bounds.x-padding,bounds.y-padding,
                bounds.width+2*padding,bounds.height+2*padding),Texture2D.whiteTexture,frame);
            Text(38,Header/2,Width-76,"Developer Options",TextAnchor.MiddleCenter,14,true);
            Button(Close,closeIcon);
            Button(Reset,resetIcon);
            int hover = Hit(pointer);
            if (overflow > 0)
                Fill(Width-7,ThumbTop,3,thumbHeight,hover == Scrollbar || drag == Scrollbar ? Color.white : Line,1.5f);

            GUI.BeginGroup(Box(0,ContentTop,Width,height-ContentTop));
            origin = Vector2.zero;
            for (int i=0; i<centers.Length; ++i)
            {
                float y = centers[i] - scroll - ContentTop;
                if (y < -RowHeight/2 || y > height-ContentTop+RowHeight/2) continue;
                var row = options.Rows[i];
                GUI.color = row.Editable?.Invoke() == false ? new Color(1,1,1,.30f) : Color.white;
                switch (row.Type)
                {
                    case Kind.Menu:
                        DrawField(row,y,hover == i);
                        break;
                    case Kind.Separator:
                        Fill(16,y,Width-32,1,Divider);
                        break;
                    case Kind.Checkbox:
                        if (row.Group != null)
                            Text(10,y,LabelEnd-10,row.Group,TextAnchor.MiddleRight);
                        if (hover == i) Fill(Control-4,y-12,24,24,Hover,6);
                        GUI.DrawTexture(Box(Control,y-8,16,16),row.Checked() ? checkedBox : emptyBox);
                        Text(Control+22,y,FieldWidth-22,row.Label,TextAnchor.MiddleLeft);
                        break;
                    case Kind.Slider:
                        Slider(row,y,drag == i || hover == i);
                        break;
                }
            }
            GUI.EndGroup();
            if (menuRow != None)
            {
                origin = at;
                GUI.color = Color.white;
                DrawMenu();
            }
            GUI.color = tint;
            GUI.depth = depth;
        }

        // Small grayscale glyphs are rasterised once, in 16-point coordinates.
        static float Segment(Vector2 p,Vector2 a,Vector2 b)
        {
            var ab = b-a;
            return (p-a-ab*Mathf.Clamp01(Vector2.Dot(p-a,ab)/ab.sqrMagnitude)).magnitude;
        }

        static Texture2D Icon(System.Func<Vector2,Color> sample)
        {
            const int size = 64;
            var texture = new Texture2D(size,size,TextureFormat.RGBA32,true) { wrapMode=TextureWrapMode.Clamp };
            for (int y=0; y<size; ++y)
            for (int x=0; x<size; ++x)
                texture.SetPixel(x,size-1-y,sample(new Vector2(x+.5f,y+.5f)*(16f/size)));
            texture.Apply(true,true);
            return texture;
        }

        static Color Checkbox(Vector2 p,bool on)
        {
            float d = new Vector2(Mathf.Max(0,Mathf.Abs(p.x-8)-4.6f),
                Mathf.Max(0,Mathf.Abs(p.y-8)-4.6f)).magnitude;
            if (d > 3.25f) return Color.clear;
            if (!on) return new Color(.78f,.78f,.78f,d > 1.95f ? .9f : .0225f);
            float grey = .39f + .22f*Mathf.Exp(-p.y*.37f) + (p.y < 8 ? .056f : 0);
            if (d > 2.4f) grey = .70f-p.y*.013f;
            if (Mathf.Min(Segment(p,new(3.8f,8.3f),new(7,12)),Segment(p,new(7,12),new(12.3f,4.1f))) < 1.1f)
                return Color.white;
            return new Color(grey,grey,grey,d > 2.4f ? 1 : .5f);
        }

        void Prepare()
        {
            frame = new Material(Resources.Load<Shader>("DeveloperFrame"));
            label = new GUIStyle(GUI.skin.label) { padding=new RectOffset(), wordWrap=false };
            label.normal.textColor = Color.white;
            emptyBox = Icon(p=>Checkbox(p,false));
            checkedBox = Icon(p=>Checkbox(p,true));
            PrepareMenu();
            closeIcon = Icon(p=>Mathf.Min(Segment(p,new(3,3),new(13,13)),Segment(p,new(3,13),new(13,3))) < .85f
                ? Color.white : Color.clear);
            direction = Icon(p=>Segment(p,new(8,2),new(8,13.5f)) < .95f ||
                Segment(new Vector2(Mathf.Abs(p.x-8),p.y),new(0,2),new(4.6f,6.6f)) < .95f ? Color.white : Color.clear);
            resetIcon = Icon(p=>
            {
                var q = p-new Vector2(8.4f,8.2f);
                bool arc = Mathf.Abs(q.magnitude-5.66f)<.86f && !(q.x<0 && q.y>-.9f && q.y<3.5f);
                bool head = Mathf.Min(Segment(p,new(2,2.9f),new(2,7)),Segment(p,new(2,7),new(6.1f,7)))<.83f;
                return arc || head ? Color.white : Color.clear;
            });
        }

        internal void Dispose()
        {
            Object.Destroy(frame);
            Object.Destroy(resetIcon);
            Object.Destroy(closeIcon);
            Object.Destroy(direction);
            Object.Destroy(checkedBox);
            Object.Destroy(emptyBox);
            Object.Destroy(menuCheck);
            Object.Destroy(menuArrows);
            Object.Destroy(field);
            Object.Destroy(menuBlur);
            Object.Destroy(backdrop);
            Object.Destroy(softened);
        }
    }
}
