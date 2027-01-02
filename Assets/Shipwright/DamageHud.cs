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

        internal void Dispose() => fps?.Dispose();

        Texture2D Icon(bool wood) => wood ? (planks ??= ItemArt.Icon(Item.Planks)) :
            (linen ??= ItemArt.Icon(Item.Linen));

        static readonly Color Short = new Color32(255,157,116,255);

        void Supply(float x,float y,bool wood,int count,int need=0)
        {
            Block(x,y,78,38,Ink);
            GUI.DrawTexture(new Rect(x+4,y+1,36,36),Icon(wood));
            Label(x+39,y+7,36,need>0 ? count+"/"+need : count.ToString(),
                count<Mathf.Max(1,need) ? Short : Paper,16,true);
        }

        // Per repair or per completed stage. A low stock shows what is
        // actually available, including the last plank in a two-plank job.
        void Cost(float x,float y,bool wood,int count,int need)
        {
            bool enough=count>=need;
            GUI.DrawTexture(new Rect(x,y,24,24),Icon(wood));
            Label(x+24,y,36,enough ? "×"+need : count+"/"+need,
                wood ? (enough ? Paper : Short) : (enough ? Ink : Copper),14,true);
        }

        // Group the actual panels by their supporting spar. Panel order in
        // a fitted hull follows the rig file and can alternate between masts.
        void Rigging(DamageControl control,float right,float top,bool inspect,int nearby)
        {
            var sails=control.Canvas;
            float x=right-254, y=top;
            if(inspect)
            {
                int count=FleetSpars.On(sails.Slice).Length;
                bool jackal=sails.Slice==FleetWater.Player(1);
                for(int mast=count-1;mast>=0;mast--)
                {
                    int hits=sails.Masts.Hits(mast);
                    bool down=hits==4;
                    int steps=down ? 3 : 4;
                    int filled=down ? sails.Masts.Stage(mast) : 4-hits;
                    string name=count==1 ? "MAST" : mast==count-1 ? "FOREMAST" :
                        mast==count-2 ? "MAINMAST" : "MIZZEN";
                    Block(x,y,254,36,Ink);
                    if(mast==nearby) Block(x,y,4,36,Brass);
                    Label(x+11,y,95,name,Paper,14);
                    Label(x+105,y,80,down ? "DOWN  "+filled+"/3" : filled*25+"%",
                        down || hits==3 ? Short : Paper,13,true);
                    if(hits>0) Cost(x+188,y+6,true,control.Planks,sails.PlankCost(mast));
                    float step=174f/steps;
                    for(int j=0;j<steps;j++)
                        Block(x+11+j*step,y+25,step-3,5,j<filled ? (down ? Brass : Paper) : Teal);
                    y+=36;
                    int number=0;
                    for(int panel=0;panel<sails.Panels;panel++)
                    {
                        if(sails.MastFor(panel)!=mast) continue;
                        bool fitted=sails.Fitted(panel);
                        int hp=sails.Health(panel);
                        string title=jackal ? (panel==0 ? "Main" : "Jib") : "Sail "+(++number);
                        Block(x,y,254,25,Paper);
                        Label(x+11,y,62,title,Ink,14);
                        Bar(x+72,y+9,62,hp*.01f,hp<50 ? Copper : hp<100 ? Brass : Teal);
                        Label(x+136,y,48,fitted ? hp+"%" : "—",fitted && hp<50 ? Copper : Ink,13,true);
                        if(fitted && hits==0 && hp<100) Cost(x+188,y,false,control.Linen,1);
                        y+=25;
                    }
                    y+=3;
                }
            }
            // Progress belongs to the whole crew, even away from the worker.
            if(sails.Progress>0)
            {
                Block(x,y,254,32,Ink);
                Label(x+11,y+4,76,"RIGGING",Paper,13);
                Bar(x+86,y+13,157,sails.Progress,Brass);
            }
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

        public void Draw(DamageControl control, bool locked, CharacterHealth health, bool showFps,bool showSilver)
        {
            if (Event.current.type != EventType.Repaint) return;
            bool inspect = Keyboard.current?.tabKey.isPressed == true;
            bool shipDamage = control.Hull.Leaks != 0 || control.Hull.Water != 0;
            var sails=control.Canvas;
            int mast=locked || !sails.Masts.Damaged ? -1 : control.NearbyMast;
            int need=mast<0 ? 0 : sails.PlankCost(mast);
            bool shortBrace = need>0 && control.Planks<need;
            bool shortLinen = !locked && mast<0 && control.Linen==0 && control.CanMendHere;
            if (!showFps && !inspect && !shortBrace && !shortLinen && health.HP==CharacterHealth.Maximum && sails.Progress==0 && !shipDamage && !control.Hull.Lost) return;
            text ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, padding = new RectOffset() };
            var matrix = GUI.matrix;
            var tint = GUI.color;
            float scale = Mathf.Clamp(Mathf.Min(Screen.width/1100f,Screen.height/690f),.7f,1.4f);
            float fpsTop = 24;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            float mid = Screen.width / (2*scale);
            float belowSilver=showSilver ? SilverReadout.Clearance : 0;
            var hull = control.Hull;
            if (!hull.Lost && (inspect || health.HP < CharacterHealth.Maximum))
            {
                float y=Screen.height/scale-73;
                Block(22,y,166,50,Ink);
                Label(34,y+3,142,health.Dead ? "DOWN" : "HEALTH   "+health.HP+" / "+CharacterHealth.Maximum,Paper,14);
                Bar(34,y+31,142,(float)health.HP/CharacterHealth.Maximum,health.HP<50 ? Copper : Teal);
            }
            if (!hull.Lost && (inspect || sails.Progress>0))
                Rigging(control,Screen.width/scale-18,18+belowSilver,inspect,mast);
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
                if (!inspect && (shortBrace || shortLinen))
                    Supply(Screen.width/scale-96,18+belowSilver+(sails.Progress>0 ? 35 : 0),
                        shortBrace,shortBrace ? control.Planks : control.Linen,shortBrace ? need : 1);
            }
            GUI.matrix = matrix;
            if (showFps)
                (fps ??= new HandwrittenFps()).Draw(Mathf.RoundToInt(24*scale), Mathf.RoundToInt(fpsTop*scale), scale);
            GUI.color = tint;
        }
    }
}
