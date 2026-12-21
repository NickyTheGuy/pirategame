using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGame.Shipwright
{
    // A port/starboard plan with the bow at the top. Keep the centre clear for walking and aiming.
    internal sealed class DamageHud
    {
        static readonly Color Ink = new Color32(21,54,61,255), Paper = new Color32(255,240,201,249),
            Brass = new Color32(214,151,59,255), Copper = new Color32(166,54,30,255),
            Teal = new Color32(17,121,114,255), Ocean = new Color32(19,129,173,255),
            Track = new Color32(219,202,161,255);
        GUIStyle text;
        readonly int[] health = new int[HullDamage.Count];
        float until;
        string notice;
        bool wet;

        internal void Reset()
        {
            for (int i=0; i<health.Length; ++i) health[i] = 100;
            until = 0;
            wet = false;
        }

        internal void Observe(HullDamage hull)
        {
            void Message(string message)
            {
                notice = message;
                until = Time.time + 2.2f;
            }
            for (int i=0; i<health.Length; ++i)
            {
                var s = hull.Sections[i];
                if (s.Health < health[i])
                    Message(HullDamage.Label(i) + (s.Leaking ? "  •  Taking water!" : "  •  Hull struck"));
                else if (s.Health > health[i]) Message(HullDamage.Label(i) + "  •  Patched");
                health[i] = s.Health;
            }
            if (wet && hull.Water == 0) Message("The hold is dry");
            wet = hull.Water > 0;
        }

        static void Block(float x, float y, float w, float h, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(x,y,w,h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void Label(float x,float y,float w,string message,Color color,int size=15,bool center=false)
        {
            text.alignment = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            text.fontSize = size;
            text.normal.textColor = color;
            GUI.Label(new Rect(x,y,w,24),message,text);
        }

        void Bar(float x,float y,float w,float fraction,Color color)
        {
            Block(x,y,w,6,Track);
            Block(x,y,w*Mathf.Clamp01(fraction),6,color);
        }

        public void Draw(DamageControl control, bool locked)
        {
            if (Event.current.type != EventType.Repaint) return;
            text ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, padding = new RectOffset() };
            var matrix = GUI.matrix;
            var tint = GUI.color;
            float scale = Mathf.Clamp(Mathf.Min(Screen.width/1100f,Screen.height/690f),.7f,1.4f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            float mid = Screen.width / (2*scale);
            var hull = control.Hull;
            if (hull.Lost)
            {
                float top = Screen.height/(2*scale)-74;
                Block(mid-233,top-4,466,156,Brass);
                Block(mid-229,top,458,148,Paper);
                Label(mid-215,top+19,430,"RED JACKAL LOST",Copper,22,true);
                Label(mid-215,top+56,430,hull.Water >= HullDamage.Capacity ?
                    "The hold flooded." : "The hull gave way.",Ink,17,true);
                Label(mid-215,top+100,430,"Esc   /   Main menu   /   Start a new voyage",Teal,16,true);
            }
            else
            {
                bool expanded = hull.Integrity < 100 || wet || Keyboard.current?.tabKey.isPressed == true;
                int nearby = locked ? -1 : control.Nearby;
                int height = expanded ? 158 : 63;
                Block(18,18,256,height,Paper);
                Block(18,18,5,height,expanded && hull.Leaks>0 ? Copper : Brass);
                Label(35,24,123,"HULL   " + hull.Integrity + "%",Ink);
                int percent = Mathf.Min(99,Mathf.CeilToInt(100*hull.Water/HullDamage.Capacity));
                Label(151,24,120,"BILGE   " + percent + "%",hull.Water>70 ? Copper : Ink);
                Bar(35,50,102,hull.Integrity/100f,hull.Leaks>0 ? Copper : Teal);
                Bar(151,50,107,hull.Water/HullDamage.Capacity,Ocean);
                if (expanded)
                {
                    for (int i=0; i<HullDamage.Count; ++i)
                    {
                        int row = 2 - i % 3;
                        int inset = row == 0 ? 11 : row == 2 ? 5 : 0;
                        float x = i<3 ? 35+inset : 177;
                        float y = 68+25*row;
                        var s = hull.Sections[i];
                        var state = s.Leaking ? Copper : s.Health < 100 ? Brass : Teal;
                        if (nearby == i) Block(x-2,y-2,85-inset,24,Ink);
                        Block(x,y,81-inset,20,state);
                        Label(x,y-2,81-inset,s.Leaking ? "Leak " + s.Health : s.Health + "%",Color.white,13,true);
                    }
                    Label(116,66,61,"BOW",Ink,12,true);
                    Label(116,91,61,"MID",Ink,12,true);
                    Label(116,116,61,"AFT",Ink,12,true);
                    Label(34,144,94,"PORT",Ink,12);
                    Label(169,144,96,"STARBOARD",Ink,12,true);
                }
                else Label(35,56,234,control.CanDrill ? "H   Practice hit       Tab   Sections" : "Tab   Hull sections",Ink,13);

                string hint = null;
                float progress = control.Stroke;
                bool damaged = nearby >= 0 && hull.Sections[nearby].Health < 100;
                if (progress > 0) hint = control.Pump ? "Pumping water" : "Bailing water";
                else if (damaged)
                {
                    progress = hull.Sections[nearby].Progress;
                    hint = control.Busy(nearby) ? "Crew patching   •   Hold Q to bail" :
                        "Hold R   •   Patch " + HullDamage.Label(nearby) + "   /   " + hull.PatchSeconds + " s";
                }
                else if (control.Below && wet) hint = "Hold Q   •   " + (control.Pump ? "Pump " : "Bail ") +
                    hull.StrokeVolume + " L per stroke";
                else if (control.Below && hull.Integrity < 100) hint = "Move to the damaged planks   •   Hold R";
                else if (!locked && (wet || hull.Integrity < 100)) hint = "Go below at the hatch   •   F";
                if (hint != null && !locked)
                {
                    float y = Screen.height/scale * (control.Below ? .83f : .635f);
                    Block(mid-175,y,350,42,Paper);
                    Label(mid-172,y+5,344,hint,Ink,16,true);
                    Bar(mid-160,y+32,320,progress,Teal);
                }
                if (Time.time < until)
                {
                    Block(mid-144,25,288,38,Ink);
                    Label(mid-144,32,288,notice,Paper,16,true);
                }
            }
            GUI.matrix = matrix;
            GUI.color = tint;
        }
    }
}
