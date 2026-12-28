using UnityEngine;

namespace PirateGame
{
    // The debug panel is independent of the pause sheet. Keep the voyage
    // running while its pointer owns input, including at the wheel and guns.
    internal sealed class WindPanel
    {
        const float Width = 310, Height = 143, Left = 94, Track = 149;
        const float PowerY = 48, BearingY = 78;
        const int Title = 1, Power = 2, Bearing = 3, Reset = 4, Close = 5;
        static readonly Color Backdrop = new(0,0,0,.76f);
        static readonly Color TrackColor = new(1,1,1,.33f);
        static readonly Color Hover = new(1,1,1,.19f);
        readonly DeckSession deck;
        GUIStyle label;
        int drag;
        float scale;
        Vector2 at, grip, pointer;
        bool placed;

        internal WindPanel(DeckSession deck) => this.deck = deck;
        internal void Toggle()
        {
            drag = 0;
            deck.WindOpen = !deck.WindOpen;
            deck.RefreshCursor();
        }

        void Layout()
        {
            scale = Mathf.Min(2, Mathf.Clamp(Screen.height / 880f, 1, 2),
                Mathf.Min(Screen.width / (Width + 12), Screen.height / (Height + 12)));
            if (!placed) at = new Vector2(Screen.width / scale - Width - 16, 16);
            at.x = Mathf.Clamp(at.x, 6, Screen.width / scale - Width - 6);
            at.y = Mathf.Clamp(at.y, 6, Screen.height / scale - Height - 6);
        }

        Vector2 Local(Vector2 screen) => new Vector2(screen.x, Screen.height - screen.y) / scale - at;
        int Hit(Vector2 p)
        {
            if (p.x < 0 || p.x > Width || p.y < 0 || p.y > Height) return 0;
            if (p.y < 23) return p.x < 25 ? Close : Title;
            if (!deck.IsSolo) return 0;
            if (p.y > 108 && p.x > 225) return Reset;
            if (p.x < Left - 9 || p.x > Left + Track + 9) return 0;
            if (Mathf.Abs(p.y - PowerY) < 13) return Power;
            if (Mathf.Abs(p.y - BearingY) < 13) return Bearing;
            return 0;
        }

        internal void Handle(Vector2 point, Vector2? press, bool release, bool focused)
        {
            Layout();
            if (!focused) { drag = 0; return; }
            if (press.HasValue)
            {
                grip = Local(press.Value);
                drag = Hit(grip);
            }
            pointer = Local(point);
            float t = Mathf.Clamp01((pointer.x - Left) / Track);
            if (drag == Title)
            {
                at += pointer - grip;
                placed = true;
                Layout();
            }
            else if (drag == Power) deck.SetWind(Mathf.Round(t * 100) / 100, deck.WindBearing);
            else if (drag == Bearing) deck.SetWind(deck.WindStrength, Mathf.Round(t * 359));
            if (!release) return;
            if (drag == Hit(pointer))
            {
                if (drag == Close) Toggle();
                if (drag == Reset) deck.SetWind(SeaWind.Default.Strength, SeaWind.Default.Bearing);
            }
            drag = 0;
        }

        Rect Box(float x,float y,float w,float h) => new(Mathf.Round((at.x+x)*scale),
            Mathf.Round((at.y+y)*scale), Mathf.Round(w*scale), Mathf.Round(h*scale));
        void Fill(float x,float y,float w,float h,Color color,float radius=0)
        {
            GUI.DrawTexture(Box(x,y,w,h), Texture2D.whiteTexture, ScaleMode.StretchToFill,
                true, 0, color, 0, radius*scale);
        }
        void Text(float x,float y,float width,string value,TextAnchor anchor=TextAnchor.MiddleCenter)
        {
            label.alignment = anchor;
            label.normal.textColor = Color.white;
            GUI.Label(Box(x,y-10,width,20),value,label);
        }
        void Stroke(float x,float y,float length,float angle,Color color,float width=1.5f)
        {
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, (at+new Vector2(x,y))*scale);
            Fill(x-length*.5f,y-width*.5f,length,width,color);
            GUI.matrix = matrix;
        }

        void Slider(int id, string name, float y, float t, string value)
        {
            Text(6,y,75,name,TextAnchor.MiddleRight);
            Text(254,y,43,value,TextAnchor.MiddleRight);
            float x = Left + t*Track;
            Fill(Left,y-1,Track,2,TrackColor);
            Fill(Left,y-1,t*Track,2,Color.white);
            if (drag == id) Fill(x-10,y-10,20,20,Hover,10);
            Fill(x-5,y-5,10,10,Color.white,5);
        }

        internal void Draw()
        {
            if (!deck.WindOpen || Event.current.type != EventType.Repaint) return;
            Layout();
            int depth = GUI.depth;
            GUI.depth = -30000;
            label ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold,
                padding = new RectOffset(), wordWrap = false };
            label.fontSize = Mathf.RoundToInt(12*scale);
            Fill(0,0,Width,Height,Backdrop,6);
            if (Hit(pointer)==Close) Fill(4,2,19,19,Hover,10);
            Stroke(13.5f,11.5f,12,45,Color.white);
            Stroke(13.5f,11.5f,12,-45,Color.white);
            Text(25,11,260,deck.IsSolo ? "Debug – Wind" : "Debug – Server wind");
            var wind = SeaWind.Current;
            Slider(Power,"Strength",PowerY,wind.Strength,$"{wind.Strength*100:F0}%");
            Slider(Bearing,"Blows to",BearingY,wind.Bearing/359,$"{wind.Bearing:000}°");
            Fill(14,104,Width-28,1,TrackColor);
            var ship = deck.SailingSnapshot;
            float angle = wind.Bearing - ship.Heading;
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle,(at+new Vector2(26,124))*scale);
            Fill(25,117,2,15,Color.white);
            Stroke(24,120,7,-52,Color.white,2);
            Stroke(28,120,7,52,Color.white,2);
            GUI.matrix = matrix;
            Text(44,124,75,$"{ship.Speed:F2} m/s",TextAnchor.MiddleLeft);
            float change=Mathf.Round((wind.Drive(ship.Heading)-1)*1000)*.1f;
            Text(119,124,100,$"Drive {change:+0.#;-0.#;0}%");
            if(deck.IsSolo)
            {
                if (Hit(pointer)==Reset) Fill(228,113,67,22,Hover,4);
                Text(228,124,67,"Reset");
            }
            else Text(220,124,80,"Read only");
            GUI.depth = depth;
        }
    }
}
