using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace PirateGame.Shipwright
{
    // Reusable UI Toolkit surface. The future dockyard can own the menu's lifetime.
    public sealed class ShipUpgradePanel : VisualElement
    {
        readonly UpgradeMenu menu;
        readonly VisualElement board = new VisualElement();
        readonly UnityChart chart = new UnityChart();

        readonly Image ship = new Image { pickingMode = PickingMode.Ignore };
        readonly VisualElement pins = new VisualElement { pickingMode = PickingMode.Ignore };
        readonly Image[] portraits=new Image[9];
        ShipRenderer renderer;
        int pointer=-1;
        bool pan, dragging;
        Vector2 start, previous;

        public ShipUpgradePanel(UpgradeMenu menu)
        {
            this.menu = menu;
            style.flexGrow = 1;
            style.backgroundColor = UnityChart.ColorOf(UpgradeMenu.Paper);
            style.overflow = Overflow.Hidden;
            board.style.position = Position.Absolute;
            board.style.width = UpgradeMenu.Width;
            board.style.height = UpgradeMenu.Height;
            board.style.transformOrigin = new TransformOrigin(0,0);
            board.generateVisualContent += context => chart.Paint(menu,context.painter2D);
            ship.style.position=Position.Absolute;
            ship.scaleMode=ScaleMode.StretchToFill;
            board.Add(ship);
            pins.style.position=Position.Absolute;
            pins.style.width=UpgradeMenu.Width;
            pins.style.height=UpgradeMenu.Height;
            pins.generateVisualContent += ctx => chart.Paint(menu,ctx.painter2D,true);
            board.Add(pins);
            RegisterCallback<AttachToPanelEvent>(_ => Refresh());
            RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                pointer=-1;
                ship.image=null;
                renderer?.Dispose();
                renderer=null;
                chart.ReleaseFont();
            });
            board.RegisterCallback<PointerDownEvent>(Down);
            board.RegisterCallback<PointerMoveEvent>(Move);
            board.RegisterCallback<PointerUpEvent>(Up);
            board.RegisterCallback<PointerCaptureOutEvent>(_ => pointer=-1);
            board.RegisterCallback<PointerLeaveEvent>(_ => { if(pointer<0 && menu.Move(-1,-1)) Refresh(); });
            board.RegisterCallback<WheelEvent>(e =>
            {
                Vector2 p=e.localMousePosition;
                if (!menu.OverModel(p.x,p.y)) return;
                menu.Camera.Magnify(Mathf.Exp(-Mathf.Clamp(e.delta.y,-12,12)*.052f),p.x,p.y);
                menu.Move(p.x,p.y);
                if(panel!=null) Refresh();
                e.StopPropagation();
            });
            RegisterCallback<GeometryChangedEvent>(e =>
            {
                var r = e.newRect;
                float scale = Mathf.Min(r.width/UpgradeMenu.Width, r.height/UpgradeMenu.Height);
                if (scale <= 0) return;
                board.style.scale = new Scale(new Vector2(scale,scale));
                board.style.left = (r.width-UpgradeMenu.Width*scale)/2;
                board.style.top = (r.height-UpgradeMenu.Height*scale)/2;
            });
            Add(board);
        }

        void Down(PointerDownEvent e)
        {
            if (pointer>=0 || e.button<0 || e.button>2) return;
            Vector2 p=e.localPosition;
            if (menu.OverModel(p.x,p.y))
            {
                pointer=e.pointerId;
                start=previous=p;
                dragging=false;
                pan=e.button!=0 || e.shiftKey;
                board.CapturePointer(pointer);
            }
            else if(e.button==0)
            {
                menu.Click(p.x,p.y);
                Refresh();
            }
            e.StopPropagation();
        }

        void Move(PointerMoveEvent e)
        {
            Vector2 p=e.localPosition;
            if (pointer!=e.pointerId)
            {
                if(menu.Move(p.x,p.y)) Refresh();
                return;
            }
            if(!dragging && (p-start).sqrMagnitude<10) return;
            dragging=true;
            Vector2 d=p-previous;
            previous=p;
            if(pan) menu.Camera.Pan(d.x,d.y); else menu.Camera.Orbit(d.x,d.y);
            menu.Move(-1,-1);
            RefreshView();
        }

        void Up(PointerUpEvent e)
        {
            if (pointer!=e.pointerId) return;
            board.ReleasePointer(pointer);
            pointer=-1;
            if(!dragging && !pan && !menu.ManagingCrew) menu.Click(start.x,start.y);
            menu.Move(e.localPosition.x,e.localPosition.y);
            Refresh();
        }

        void RefreshView()
        {
            if (panel==null) return;
            ship.style.display=pins.style.display=menu.FriendsOpen || menu.ManagingShips || menu.Outfitting ? DisplayStyle.None : DisplayStyle.Flex;
            for(int i=0;i<portraits.Length;i++)
            {
                if(menu.ManagingShips && portraits[i]==null)
                {
                    var image=portraits[i]=new Image { pickingMode=PickingMode.Ignore,scaleMode=ScaleMode.ScaleToFit,
                        image=Resources.Load<Texture2D>("Dock/Card"+(i+1)) };
                    image.style.position=Position.Absolute;
                    image.style.left=UpgradeMenu.CardLeft(i)+9;
                    image.style.top=UpgradeMenu.CardTop(i)+10;
                    image.style.width=184;
                    image.style.height=174;
                    board.Add(image);
                }
                if(portraits[i]!=null) portraits[i].style.display=menu.ManagingShips ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if(menu.FriendsOpen || menu.ManagingShips || menu.Outfitting) return;
            var view=menu.Camera;
            ship.style.left=view.Left;
            ship.style.top=view.Top;
            ship.style.width=view.Width;
            ship.style.height=view.Height;
            renderer ??= new ShipRenderer();
            ship.image=renderer.Render(menu);
            ship.MarkDirtyRepaint();
            pins.MarkDirtyRepaint();
        }

        internal void Refresh()
        {
            // UI Toolkit forbids changing child elements inside generateVisualContent.
            RefreshView();
            chart.UpdateLabels(menu,board);
            board.MarkDirtyRepaint();
        }

        internal sealed class UnityChart : Chart
        {
            readonly List<Label> labels = new List<Label>();
            VisualElement parent;
            int used;
            Painter2D pen;
            Font heading;
            public void ReleaseFont()
            {
                if (!heading) return;
                if (Application.isPlaying) Object.Destroy(heading);
                else Object.DestroyImmediate(heading);
                heading=null;
            }

            internal static Color ColorOf(int rgb) =>
                new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

            public void Paint(UpgradeMenu menu, Painter2D painter, bool overlay=false)
                => Paint(overlay ? menu.DrawMarkers : menu.Draw,painter);

            internal void Paint(System.Action<Chart> draw, Painter2D painter)
            {
                pen = painter;
                try { draw(this); }
                finally { pen = null; }
            }

            public void UpdateLabels(UpgradeMenu menu, VisualElement board)
                => UpdateLabels(menu.Draw,board);

            internal void UpdateLabels(System.Action<Chart> draw, VisualElement board)
            {
                parent = board;
                used = 0;
                draw(this);
                for(int i=used;i<labels.Count;i++) labels[i].style.display = DisplayStyle.None;
            }

            public override void Text(int x,int y,int size,string value,int color,
                bool bold=false,bool center=false,bool serif=false)
            {
                if (pen != null) return;
                if (used == labels.Count)
                {
                    var next = new Label { pickingMode = PickingMode.Ignore };
                    // Use the standard generator for these single-line labels at every board scale.
                    next.style.unityTextGenerator = TextGeneratorType.Standard;
                    next.style.position = Position.Absolute;
                    next.style.whiteSpace = WhiteSpace.NoWrap;
                    next.style.marginLeft = next.style.marginTop = next.style.marginRight = next.style.marginBottom = 0;
                    next.style.paddingLeft = next.style.paddingTop = next.style.paddingRight = next.style.paddingBottom = 0;
                    labels.Add(next);
                    parent.Add(next);
                }
                var label = labels[used++];
                label.text = value;
                var s = label.style;
                s.display = DisplayStyle.Flex;
                s.left = center ? x-160 : x;
                s.top = y-size;
                s.width = center ? 320 : UpgradeMenu.Width-x;
                s.height = size*2;
                s.unityTextAlign = center ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
                if (serif && !heading) heading=Font.CreateDynamicFontFromOSFont(
                    new[] { "Georgia", "Cambria", "Liberation Serif", "Times New Roman" },40);
                s.unityFont = serif && heading ? new StyleFont(heading) : new StyleFont(StyleKeyword.Null);
                s.fontSize = size;
                s.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
                s.color = ColorOf(color);
            }

            public override void Box(int x,int y,int w,int h,int color)
            {
                if (pen == null) return;
                pen.fillColor = ColorOf(color);
                pen.BeginPath();
                pen.MoveTo(new Vector2(x,y)); pen.LineTo(new Vector2(x+w,y));
                pen.LineTo(new Vector2(x+w,y+h)); pen.LineTo(new Vector2(x,y+h));
                pen.ClosePath(); pen.Fill();
            }
            public override void Disc(int x,int y,int r,int color)
            {
                if (pen == null) return;
                pen.fillColor = ColorOf(color);
                pen.BeginPath();
                pen.Arc(new Vector2(x,y),r,Angle.Degrees(0),Angle.Degrees(360));
                pen.ClosePath(); pen.Fill();
            }
            public override void Shape(int color,params int[] xy)
            {
                if (pen == null) return;
                pen.fillColor = ColorOf(color);
                pen.BeginPath(); pen.MoveTo(new Vector2(xy[0],xy[1]));
                for (int i=2;i<xy.Length;i+=2) pen.LineTo(new Vector2(xy[i],xy[i+1]));
                pen.ClosePath(); pen.Fill();
            }
            public override void Line(int x,int y,int u,int v,int width,int color)
            {
                if (pen == null) return;
                pen.strokeColor = ColorOf(color);
                pen.lineWidth = width;
                pen.BeginPath(); pen.MoveTo(new Vector2(x,y)); pen.LineTo(new Vector2(u,v)); pen.Stroke();
            }
        }
    }
}
