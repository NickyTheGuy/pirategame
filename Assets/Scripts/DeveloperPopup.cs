using UnityEngine;

namespace PirateGame
{
    internal sealed partial class DeveloperPanel
    {
        const float ItemHeight = 22, Inset = 4, Gap = 9;
        int menuRow = None, menuPress = None;
        bool openingPress;
        Texture2D menuCheck, menuArrows, field;
        Material menuBlur;
        Texture2D backdrop;
        RenderTexture softened;
        Rect MenuField(float y) => new(Control,y-11,FieldWidth,22);

        void PrepareMenu()
        {
            // A quieter version of the two-tone face on a checked box.
            field = Icon(p => {
                float shade = .31f + .16f*Mathf.Exp(-p.y*.37f) + (p.y < 8 ? .045f : 0);
                return new Color(shade,shade,shade,.5f);
            });
            menuCheck = Icon(p => Mathf.Min(Segment(p,new(2,8),new(6,13)),
                Segment(p,new(6,13),new(14,3))) < 1.25f ? Color.white : Color.clear);
            menuArrows = Icon(p => Segment(new Vector2(Mathf.Abs(p.x-8),Mathf.Abs(p.y-8)),
                new(0,5.5f),new(3.5f,2)) < 1 ? Color.white : Color.clear);
        }

        void DrawField(DeveloperOptions.Row row, float y, bool hot)
        {
            Text(10,y,LabelEnd-10,row.Label,TextAnchor.MiddleRight);
            var r = MenuField(y);
            GUI.DrawTexture(Box(r.x,r.y,r.width,r.height),field,ScaleMode.StretchToFill,true,0,
                Color.white,0,5*scale);
            Fill(r.x,r.y,r.width,r.height,new Color(1,1,1,hot ? .58f : .32f),5,1);
            foreach (var item in row.Menu)
                if (item.Scene == row.Current())
                    Text(Control+9,y,FieldWidth-32,item.Name,TextAnchor.MiddleLeft);
            GUI.DrawTexture(Box(r.xMax-19,y-7,14,14), menuArrows);
        }

        // Anchor the checked item over the field unless the menu would run
        // off the screen. Draw outside the panel's scrolling clip.
        Rect MenuBounds(DeveloperOptions.Row row)
        {
            float h = Inset, selected = 0;
            foreach (var item in row.Menu)
            {
                if (item.Divider) h += Gap;
                if (item.Scene == row.Current()) selected = h + ItemHeight/2;
                h += ItemHeight;
            }
            h += Inset;
            float y = centers[menuRow]-scroll-selected;
            return new Rect(Control-7,Mathf.Clamp(y,4-at.y,Screen.height/scale-at.y-h-4),FieldWidth+7,h);
        }

        int MenuHit(Vector2 p)
        {
            var row = options.Rows[menuRow];
            var r = MenuBounds(row);
            if (!r.Contains(p)) return None;
            float top = r.y+Inset;
            for (int i=0; i<row.Menu.Length; ++i)
            {
                var item = row.Menu[i];
                if (item.Divider) top += Gap;
                if (p.y >= top && p.y < top+ItemHeight && row.Available(item.Scene)) return i;
                top += ItemHeight;
            }
            return None;
        }

        internal bool DismissMenu()
        {
            if (menuRow == None) return false;
            menuRow = menuPress = None;
            openingPress = false;
            return true;
        }

        void HandleMenu(Vector2? press, bool release)
        {
            var row = options.Rows[menuRow];
            if (press.HasValue)
            {
                menuPress = MenuHit(Local(press.Value));
                if (menuPress == None) { DismissMenu(); return; }
            }
            if (!release) return;
            int end = MenuHit(pointer);
            // Accept a single click to open, or a continuous press and drag
            // onto a different item, as well as a second click to choose.
            if (openingPress && MenuField(centers[menuRow]-scroll).Contains(pointer))
            {
                openingPress = false;
                return;
            }
            bool choose = end != None && (openingPress || end == menuPress);
            DismissMenu();
            if (choose) row.Select(row.Menu[end].Scene);
        }

        void DrawBackdrop(Rect r)
        {
            var box = Box(r.x,r.y,r.width,r.height);
            int w = (int)box.width, h = (int)box.height;
            if (!backdrop || backdrop.width != w || backdrop.height != h)
            {
                Object.Destroy(backdrop);
                Object.Destroy(softened);
                backdrop = new Texture2D(w,h,TextureFormat.RGB24,false) { wrapMode = TextureWrapMode.Clamp };
                softened = new RenderTexture(w,h,0);
                softened.Create();
                menuBlur ??= new Material(Resources.Load<Shader>("DeveloperMenuBlur"));
            }
            // Copy only the area under the popup, including the already drawn
            // panel. The blur kernel is in screen pixels at every UI scale.
            backdrop.ReadPixels(new Rect(box.x,Screen.height-box.yMax,w,h),0,0,false);
            backdrop.Apply(false);
            var previous = RenderTexture.active;
            Graphics.Blit(backdrop,softened,menuBlur);
            RenderTexture.active = previous;
            GUI.DrawTexture(box,softened,ScaleMode.StretchToFill,true,0,Color.white,0,5*scale);
        }

        void DrawMenu()
        {
            var row = options.Rows[menuRow];
            var r = MenuBounds(row);
            int hot = MenuHit(pointer);
            Fill(r.x-2,r.y-1,r.width+4,r.height+5,new Color(0,0,0,.28f),7,2);
            DrawBackdrop(r);
            float top = r.y+Inset;
            for (int i=0; i<row.Menu.Length; ++i)
            {
                var item = row.Menu[i];
                if (item.Divider)
                {
                    Fill(r.x+1,top+4,r.width-2,1,new Color(1,1,1,.035f));
                    top += Gap;
                }
                if (hot == i) Fill(r.x+1,top,r.width-2,ItemHeight,new Color(1,1,1,.11f));
                GUI.color = new Color(1,1,1,!row.Available(item.Scene) ? .30f : hot == i ? 1 : .87f);
                if (item.Scene == row.Current())
                    GUI.DrawTexture(Box(r.x+6,top+4,14,14),menuCheck);
                string shortcut = row.Shortcut?.Invoke(item.Scene);
                float y = top+ItemHeight/2;
                Text(r.x+25,y,r.width-32-(shortcut == null ? 0 : 32),item.Name,TextAnchor.MiddleLeft,13,true);
                if (shortcut != null)
                {
                    GUI.color = new Color(1,1,1,.5f);
                    Text(r.xMax-40,y,30,shortcut,TextAnchor.MiddleRight);
                }
                GUI.color = Color.white;
                top += ItemHeight;
            }
            Fill(r.x,r.y,r.width,r.height,new Color(1,1,1,.17f),5,1);
        }
    }
}
