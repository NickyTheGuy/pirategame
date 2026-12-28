using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    // Drawn over the running voyage. All coordinates are in panel points.
    internal sealed class DeveloperPanel
    {
        internal const float Width = 310, Start = 157, Track = 92;
        internal const float PowerY = 77, BearingY = 106, CheckY = 165, DamageY = 195;
        const float LabelEnd = 136, Control = Start - 5;
        const int Title = 1, Power = 2, Bearing = 3, Reset = 4, Close = 5, Check = 6, Damage = 7;
        static readonly Color Backdrop = new(0,0,0,.84f);
        static readonly Color Line = new(1,1,1,.25f);
        static readonly Color Hover = new(1,1,1,.14f);
        readonly DeckSession deck;
        GUIStyle label;
        Texture2D resetIcon, closeIcon, direction, checkedBox, emptyBox;
        int drag;
        float scale;
        Vector2 at, grip, pointer;
        bool placed;
        bool Enabled => deck.Hull.PracticeHits > 0;
        float Height => Enabled ? 217 : 188;

        internal DeveloperPanel(DeckSession deck) => this.deck = deck;

        internal void Toggle()
        {
            drag = 0;
            deck.DeveloperOpen = !deck.DeveloperOpen;
            deck.RefreshCursor();
        }

        void Layout()
        {
            scale = Mathf.Min(Mathf.Clamp(Screen.height / 880f, 1, 2),
                Mathf.Min(Screen.width / (Width + 12), Screen.height / 229f));
            if (!placed) at = new Vector2(Screen.width / scale - Width - 16, 16);
            at.x = Mathf.Clamp(at.x, 6, Screen.width / scale - Width - 6);
            at.y = Mathf.Clamp(at.y, 6, Screen.height / scale - Height - 6);
        }

        Vector2 Local(Vector2 screen) => new Vector2(screen.x, Screen.height - screen.y) / scale - at;
        int Hit(Vector2 p)
        {
            if (p.x < 0 || p.x > Width || p.y < 0 || p.y > Height) return 0;
            if (p.y < 34)
            {
                if (p.x < 36) return Close;
                if (p.x > Width-36) return deck.IsSolo ? Reset : 0;
                return Title;
            }
            if (!deck.IsSolo) return 0;
            if (Mathf.Abs(p.y-CheckY) < 13 && p.x >= Control-5 && p.x <= Width-12) return Check;
            if (p.x < Start-10 || p.x > Start+Track+10) return 0;
            if (Mathf.Abs(p.y-PowerY) < 13) return Power;
            if (Mathf.Abs(p.y-BearingY) < 13) return Bearing;
            if (Enabled && Mathf.Abs(p.y-DamageY) < 13) return Damage;
            return 0;
        }

        internal void Handle(Vector2 point, Vector2? press, bool release, bool focused)
        {
            Layout();
            if (!focused) { drag = 0; pointer = Vector2.left; return; }
            if (press.HasValue)
            {
                grip = Local(press.Value);
                drag = Hit(grip);
            }
            pointer = Local(point);
            float t = Mathf.Clamp01((pointer.x-Start) / Track);
            if (drag == Title)
            {
                at += pointer - grip;
                placed = true;
                Layout();
            }
            else if (drag == Power) deck.SetWind(Mathf.Round(t*100)/100, deck.WindBearing);
            else if (drag == Bearing) deck.SetWind(deck.WindStrength, Mathf.Round(t*359));
            else if (drag == Damage && Enabled)
                deck.SetPracticeHits(1 + Mathf.RoundToInt(t*(HullDamage.MaxPracticeHits-1)));
            if (!release) return;
            if (drag == Hit(pointer))
            {
                if (drag == Close) Toggle();
                else if (drag == Reset) deck.SetWind(SeaWind.Default.Strength, SeaWind.Default.Bearing);
                else if (drag == Check) deck.SetPracticeHits(Enabled ? 0 : 1);
            }
            drag = 0;
        }

        Rect Box(float x,float y,float w,float h) => new(Mathf.Round((at.x+x)*scale),
            Mathf.Round((at.y+y)*scale), Mathf.Round(w*scale), Mathf.Round(h*scale));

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

        void Heading(float y,string title)
        {
            Fill(16,y,Width/2-48,1,Line);
            Text(Width/2-32,y,64,title,TextAnchor.MiddleCenter,13,true);
            Fill(Width/2+32,y,Width/2-48,1,Line);
        }

        void Slider(int id,string name,float y,float t,string value)
        {
            Text(10,y,LabelEnd-10,name,TextAnchor.MiddleRight);
            Text(256,y,39,value,TextAnchor.MiddleRight,12);
            float x = Start + Mathf.Clamp01(t)*Track;
            // The gap beside the knob and the unfilled rail show the actual
            // translucent backing. No opaque paint over the water behind it.
            Fill(Start,y-1.5f,x-Start-7,3,Color.white,1.5f);
            Fill(x+7,y-1.5f,Start+Track-x-7,3,new Color(1,1,1,.46f),1.5f,1);
            if (drag == id || Hit(pointer) == id) Fill(x-9,y-9,18,18,Hover,9);
            Fill(x-5,y-5,10,10,Color.white,5);
        }

        void Button(int id,float x,Texture2D icon)
        {
            if (Hit(pointer) == id) Fill(x-12,5,24,24,Hover,12);
            GUI.DrawTexture(Box(x-8,9,16,16),icon);
        }

        internal void Draw()
        {
            if (!deck.DeveloperOpen || Event.current.type != EventType.Repaint) return;
            Layout();
            if (label == null) Prepare();
            int depth = GUI.depth;
            Color tint = GUI.color;
            GUI.depth = -30000;
            GUI.color = Color.white;
            Fill(0,0,Width,Height,Backdrop,10);
            Text(38,17,Width-76,"Developer Options",TextAnchor.MiddleCenter,14,true);
            Button(Close,19,closeIcon);
            if (deck.IsSolo) Button(Reset,Width-19,resetIcon);
            Heading(49,"Water");
            var wind = SeaWind.Current;
            Slider(Power,"Wind Power",PowerY,wind.Strength,$"{wind.Strength*100:F0}%");
            Slider(Bearing,"Blows To",BearingY,wind.Bearing/359,$"{Mathf.RoundToInt(wind.Bearing)%360:000}°");
            var matrix = GUI.matrix;
            var arrow = Box(LabelEnd-79,BearingY-7,14,14);
            GUIUtility.RotateAroundPivot(wind.Bearing-deck.SailingSnapshot.Heading,arrow.center);
            GUI.DrawTexture(arrow,direction);
            GUI.matrix = matrix;
            Heading(137,"Ships");
            if (deck.IsSolo)
            {
                if (Hit(pointer) == Check) Fill(Control-4,CheckY-12,24,24,Hover,6);
                GUI.DrawTexture(Box(Control,CheckY-8,16,16),Enabled ? checkedBox : emptyBox);
                Text(Control+22,CheckY,Width-Control-26,"Simulate Damage",TextAnchor.MiddleLeft);
                if (Enabled)
                    Slider(Damage,"Damage",DamageY,(deck.Hull.PracticeHits-1f)/(HullDamage.MaxPracticeHits-1),
                        $"{deck.Hull.PracticeHits}/{HullDamage.MaxPracticeHits}");
            }
            else Text(0,CheckY,Width,"Server controlled");
            GUI.color = tint;
            GUI.depth = depth;
        }

        // Small grayscale glyphs are rasterised once, in 16-point coordinates.
        // The checkbox uses the same glossy inset rim in both states.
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
            float grey = (on ? .39f : .25f) + .22f*Mathf.Exp(-p.y*.37f) + (p.y < 8 ? .056f : 0);
            if (d > 2.4f) grey = .70f-p.y*.013f;
            if (on && Mathf.Min(Segment(p,new(3.8f,8.3f),new(7,12)),Segment(p,new(7,12),new(12.3f,4.1f))) < 1.1f)
                return Color.white;
            return new Color(grey,grey,grey);
        }

        void Prepare()
        {
            label = new GUIStyle(GUI.skin.label) { padding=new RectOffset(), wordWrap=false };
            label.normal.textColor = Color.white;
            emptyBox = Icon(p=>Checkbox(p,false));
            checkedBox = Icon(p=>Checkbox(p,true));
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
            Object.Destroy(resetIcon);
            Object.Destroy(closeIcon);
            Object.Destroy(direction);
            Object.Destroy(checkedBox);
            Object.Destroy(emptyBox);
        }
    }
}
