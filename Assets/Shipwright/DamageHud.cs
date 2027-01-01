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
        Texture2D planks, linen;
        HandwrittenFps fps;
        static Texture2D coin;
        internal static Texture2D Coin => coin ? coin : coin=Resources.Load<Texture2D>("PieceOfEight");
        internal static string Amount(int pieces) => pieces.ToString("N0",System.Globalization.CultureInfo.InvariantCulture);
        readonly GUIContent total=new();
        int shown=-1;

        void DrawSilver(float right,int pieces)
        {
            if(shown!=pieces)
            {
                shown=pieces;
                total.text=Amount(pieces);
            }
            text.fontSize=21;
            text.alignment=TextAnchor.MiddleCenter;
            text.normal.textColor=Paper;
            float width=Mathf.Max(42,Mathf.Ceil(text.CalcSize(total).x));
            float left=right-width-38;
            void Rim(Rect rect,Color color,float radius) =>
                GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color,0,radius);
            GUI.color=Color.white;
            Rim(new Rect(left,19,width+38,36),new Color32(207,172,103,224),6);
            Rim(new Rect(left+1,20,width+36,34),new Color32(11,37,47,245),5);
            GUI.DrawTexture(new Rect(left-18,16,42,42),Coin,ScaleMode.ScaleToFit);
            GUI.Label(new Rect(left+27,18,width,36),total,text);
        }

        internal void Dispose() => fps?.Dispose();

        void Supply(float x,float y,bool wood,int count)
        {
            var icon=wood ? (planks ??= ItemArt.Icon(Item.Planks)) : (linen ??= ItemArt.Icon(Item.Linen));
            Block(x,y,78,38,Ink);
            GUI.DrawTexture(new Rect(x+4,y+1,36,36),icon);
            Label(x+39,y+7,36,count.ToString(),count>0 ? Paper : new Color32(255,157,116,255),16,true);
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

        public void Draw(DamageControl control, bool locked, CharacterHealth health, bool showFps,int silver)
        {
            if (Event.current.type != EventType.Repaint) return;
            bool inspect = Keyboard.current?.tabKey.isPressed == true;
            bool shipDamage = control.Hull.Leaks != 0 || control.Hull.Water != 0;
            bool shortLinen = !locked && control.Canvas.Damaged && control.AtRigging && control.Linen==0;
            if (silver<0 && !showFps && !inspect && !shortLinen && health.HP==CharacterHealth.Maximum && control.Canvas.Progress==0 && !shipDamage && !control.Hull.Lost) return;
            text ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, padding = new RectOffset() };
            var matrix = GUI.matrix;
            var tint = GUI.color;
            float scale = Mathf.Clamp(Mathf.Min(Screen.width/1100f,Screen.height/690f),.7f,1.4f);
            float fpsTop = 24;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            float mid = Screen.width / (2*scale);
            float belowSilver=silver>=0 ? 50 : 0;
            if(silver>=0) DrawSilver(Screen.width/scale-18,silver);
            var hull = control.Hull;
            var sails=control.Canvas;
            if (!hull.Lost && (inspect || health.HP < CharacterHealth.Maximum))
            {
                float y=Screen.height/scale-73;
                Block(22,y,166,50,Ink);
                Label(34,y+3,142,health.Dead ? "DOWN" : "HEALTH   "+health.HP+" / "+CharacterHealth.Maximum,Paper,14);
                Bar(34,y+31,142,(float)health.HP/CharacterHealth.Maximum,health.HP<50 ? Copper : Teal);
            }
            if (!hull.Lost && (inspect || sails.Progress>0))
            {
                float x=Screen.width/scale-272;
                Block(x,18+belowSilver,254,sails.Progress>0 ? 63 : 48,Paper);
                for (int i=0;i<2;i++)
                {
                    int hp=sails.Health(i);
                    float left=x+14+i*120;
                    string condition=sails.Fitted(i) ? hp+"%" : "—";
                    Label(left,21+belowSilver,112,(i==0 ? "MAIN   " : "JIB   ")+condition,Ink,14);
                    Bar(left,48+belowSilver,104,hp/100f,hp<50 ? Copper : Teal);
                }
                if (sails.Progress>0) Bar(x+14,65+belowSilver,224,sails.Progress,Brass);
            }
            if (hull.Lost)
            {
                float top = Screen.height/scale-171;
                Block(mid-233,top-4,466,156,Brass);
                Block(mid-229,top,458,148,Paper);
                Label(mid-215,top+36,430,"RED JACKAL LOST",Copper,22,true);
                Label(mid-215,top+78,430,"The hold flooded.",Ink,17,true);
            }
            else
            {
                int nearby = locked ? -1 : control.Nearby;
                if (inspect)
                {
                    Block(18,18,256,158,Paper);
                    Label(35,24,123,"HULL   " + hull.Integrity + "%",Ink);
                    int percent = Mathf.Min(99,Mathf.CeilToInt(100*hull.Water/HullDamage.Capacity));
                    Label(151,24,120,"BILGE   " + percent + "%",hull.Water>70 ? Copper : Ink);
                    Bar(35,50,102,hull.Integrity/100f,hull.Leaks>0 ? Copper : Teal);
                    Bar(151,50,107,hull.Water/HullDamage.Capacity,Ocean);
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
                    Supply(18,176,true,control.Planks);
                    Supply(96,176,false,control.Linen);
                    fpsTop = 222;
                }
                else if (shipDamage)
                {
                    // Six on-deck sections, bow up. The blue track fills with bilge water.
                    Block(24,24,52,76,Ink);
                    for (int i=0; i<HullDamage.Count; ++i)
                    {
                        int row = 2-i%3;
                        int inset = row == 0 ? 5 : row == 2 ? 2 : 0;
                        var section = hull.Sections[i];
                        Block(i<3 ? 29+inset : 51,29+row*19,20-inset,17,
                            section.Leaking ? Copper : section.Health < 100 ? Brass : Teal);
                    }
                    Bar(29,89,42,hull.Water/HullDamage.Capacity,Ocean);
                    fpsTop = 108;
                    if (!locked && control.Planks==0 && (nearby>=0 && hull.Sections[nearby].CanPatch || control.AimingAtHole))
                    {
                        Supply(24,104,true,0);
                        fpsTop = 150;
                    }
                }
                if (!inspect && shortLinen) Supply(Screen.width/scale-96,18+belowSilver,false,0);
            }
            GUI.matrix = matrix;
            if (showFps)
                (fps ??= new HandwrittenFps()).Draw(Mathf.RoundToInt(24*scale), Mathf.RoundToInt(fpsTop*scale), scale);
            GUI.color = tint;
        }
    }
}
