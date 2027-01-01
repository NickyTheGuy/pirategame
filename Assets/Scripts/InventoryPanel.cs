using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.UIElements;

namespace PirateGame
{
    // Slot IDs follow the transfer protocol, even when the hold grows.
    internal sealed partial class InventoryPanel : VisualElement
    {
        const int None=-1, Close=-2, Action=-3, Pitch=98, Size=88;
        const int Deep=0x0D2630, Ink=0x12333D, Rim=0x446068, Paper=0xFFF0CE, Brass=0xE8B866,
            Muted=0xA7C1BC, Aqua=0x65CCB6, Red=0xFFAB7C, Slot=0x193F48;
        readonly DeckSession deck;
        readonly ShipUpgradePanel.UnityChart chart=new();
        internal readonly VisualElement Board=new();
        readonly System.Collections.Generic.Dictionary<(Item kind,byte style),Texture2D> textures=new();
        readonly System.Collections.Generic.List<Image> pictures=new();
        readonly Image ghost=Picture();
        readonly Image silver=Picture();

        static Image Picture()=>new() {pickingMode=PickingMode.Ignore,
            style={position=Position.Absolute}, scaleMode=ScaleMode.ScaleToFit};

        void Place(Image image, Stack stack, float x, float y, int size)
        {
            var key=(stack.Kind,stack.Style);
            if(!textures.TryGetValue(key,out var texture))
                textures[key]=texture=ItemArt.Icon(stack.Kind,stack.Style);
            image.image=texture;
            image.style.left=x;
            image.style.top=y;
            image.style.width=image.style.height=size;
            image.style.display=DisplayStyle.Flex;
        }

        void DragIcon()
        {
            if(pressed==selected && pressed>=0 && hover!=pressed && !At(pressed).Empty)
                Place(ghost,At(pressed),pointer.x-34,pointer.y-34,68);
            else ghost.style.display=DisplayStyle.None;
        }

        bool RepairSlot(int id) => deck.ChestOpen &&
            (id==Inventory.Personal+Inventory.PlankSlot || id==Inventory.Personal+Inventory.LinenSlot);

        void Pictures()
        {
            int used=0;
            int count=quick ? deck.Bag.KeyCount : Count;
            for(int i=0;i<count;i++)
            {
                if(!quick && !VisibleSlot(i)) continue;
                var item=At(i);
                if(item.Empty) continue;
                if(used==pictures.Count)
                {
                    var image=Picture();
                    Board.Insert(0,image);
                    pictures.Add(image);
                }
                var p=quick ? new Vector2(9+i*78,43) : deck.OpenCargo!=null ? PrizeSlot(i) : SlotOrigin(i);
                int size=quick ? 72 : deck.OpenCargo!=null ? Size : SlotSize(i);
                if(item.Count>1 || RepairSlot(i))
                    Place(pictures[used++],item,p.x+8,p.y+1,size-17);
                else Place(pictures[used++],item,p.x+3,p.y+4,size-7);
            }
            for(int i=used;i<pictures.Count;i++) pictures[i].style.display=DisplayStyle.None;
            DragIcon();
        }

        int selected=None, hover=None, pressed=None, heading;
        bool quick, split;
        Vector2 pointer;
        string error;
        const int FirstX=300, SecondX=948, Portrait=-8, PreviousLoot=-9, NextLoot=-10, HireTab=-11;
        const int LootPerPage=60, LootTop=421, GeneralY=399;
        int lootPage;
        int LootPages => (deck.Chest.Loot+LootPerPage-1)/LootPerPage;
        readonly OutfitPreview portrait=new();
        readonly Image pirate=Picture();
        bool NoHire => deck.ManagingCrew && deck.ManagedHire==null;
        Inventory Other => deck.ManagingCrew ? deck.ManagedHire?.Bag : deck.Chest;
        int Width => quick ? 14+78*(deck.Bag?.KeyCount ?? Inventory.BaseKeys) :
            deck.OpenCargo!=null ? 988 : deck.ChestOpen || deck.ManagingCrew && !NoHire ? SecondX+636 : FirstX+636;
        int Height => quick ? 122 : deck.OpenCargo!=null ? 594 : deck.ChestOpen ? 884 : 696;
        Rect Figure => new(25,108,254,Height-222);
        int Count => deck.OpenCargo!=null ? Inventory.Clothing : NoHire ? 0 :
            Inventory.Personal+(deck.ChestOpen || deck.ManagingCrew ? Other.Capacity : 0);
        int SilverX => (deck.ChestOpen ? SecondX : Width)-334;
        int DetailSlot => selected>=0 ? selected : hover;
        Inventory Owner(int id) => id<Inventory.Personal ? deck.Bag : Other;
        static int SlotId(int id) => id<Inventory.Personal ? id : id-Inventory.Personal;
        Stack At(int id) => deck.OpenCargo!=null && id<Inventory.ParcelSlots ?
            deck.OpenCargo.Contents[id] : Owner(id)[SlotId(id)];

        internal InventoryPanel(DeckSession session)
        {
            deck=session;
            style.position=Position.Absolute;
            style.left=style.right=style.top=style.bottom=0;
            Board.style.position=Position.Absolute;
            Board.style.transformOrigin=new TransformOrigin(0,0);
            Board.generateVisualContent+=ctx=>chart.Paint(Draw,ctx.painter2D);
            RegisterCallback<GeometryChangedEvent>(_=>Layout());
            RegisterCallback<DetachFromPanelEvent>(_=>{ preview.Release(); portrait.Release(); chart.ReleaseFont(); });
            Board.Add(displayGood);
            Board.Add(pirate);
            silver.image=SilverReadout.Coin;
            silver.style.top=19;
            silver.style.width=silver.style.height=54;
            Board.Add(silver);
            Board.RegisterCallback<PointerDownEvent>(e=>{
                pointer=e.localPosition;
                Down(Hit(pointer),e.button,e.shiftKey);
            });
            Board.RegisterCallback<PointerMoveEvent>(e=>{
                int id=Hit(e.localPosition);
                if(pressed==Portrait) portrait.Turn(e.localPosition.x-pointer.x);
                if(pressed==Turntable) preview.Turn((Vector2)e.localPosition-pointer);
                pointer=e.localPosition;
                if(id!=hover) { hover=id; Refresh(); }
                else if(pressed>=0) { DragIcon(); Board.MarkDirtyRepaint(); }
            });
            Board.RegisterCallback<WheelEvent>(e=>{
                var p=e.localMousePosition;
                if(!deck.ChestOpen || p.x<SecondX || p.y<GeneralY-20 || p.y>=Height-97 || e.delta.y==0) return;
                ChangePage(e.delta.y>0 ? 1 : -1);
                e.StopPropagation();
            });
            Board.RegisterCallback<PointerLeaveEvent>(_=>{ hover=pressed=None; Refresh(); });
            Board.RegisterCallback<PointerUpEvent>(e=>{
                int id=Hit(e.localPosition);
                if(e.button==0 && pressed>=0 && id>=0 && id!=pressed && selected==pressed) Drop(id,split);
                pressed=None;
                DragIcon();
                Board.MarkDirtyRepaint();
            });
            Board.Add(ghost);
            Add(Board);
            Hide();
        }

        void Layout()
        {
            float w=contentRect.width,h=contentRect.height;
            if(!(w>0 && h>0)) return;
            float scale=quick ? Mathf.Min(1,h/800f,w/640f) : Mathf.Min(1.4f,(w-32)/Width,(h-30)/Height);
            Board.style.width=Width;
            Board.style.height=Height;
            Board.style.scale=new Scale(new Vector2(scale,scale));
            Board.style.left=(w-Width*scale)*.5f;
            Board.style.top=quick ? h-(Height+16)*scale : (h-Height*scale)*.5f;
        }

        internal void Show()
        {
            quick=false;
            lootPage=0;
            portrait.Reset();
            chosen=None;
            hover=pressed=selected=None;
            error=null;
            style.backgroundColor=new Color(.012f,.045f,.065f,.64f);
            pickingMode=Board.pickingMode=PickingMode.Position;
            style.display=DisplayStyle.Flex;
            Layout();
            Refresh();
        }

        internal void Hide()
        {
            if(style.display.value==DisplayStyle.None) return;
            pirate.image=null;
            pirate.style.display=DisplayStyle.None;
            portrait.Release();
            displayGood.image=null;
            displayGood.style.display=DisplayStyle.None;
            preview.Release();
            style.display=DisplayStyle.None;
        }

        internal void Quick(int degrees)
        {
            int value=deck.InHand==Item.Compass ? degrees : 0;
            if(quick && style.display.value==DisplayStyle.Flex && value==heading) return;
            heading=value;
            quick=true;
            hover=pressed=selected=None;
            style.backgroundColor=Color.clear;
            pickingMode=Board.pickingMode=PickingMode.Ignore;
            style.display=DisplayStyle.Flex;
            Refresh();
        }

        internal void Refresh()
        {
            if(style.display.value==DisplayStyle.None || deck.Bag==null) return;
            if(deck.ChestOpen) lootPage=Mathf.Min(lootPage,LootPages-1);
            if(quick) Layout();
            silver.style.display=quick ? DisplayStyle.None : DisplayStyle.Flex;
            if(!quick) silver.style.left=SilverX;
            if(deck.OpenCargo!=null) SelectGood();
            if(!quick && deck.OpenCargo==null && !NoHire)
            {
                var hand=deck.ManagedHire;
                pirate.image=portrait.Show(hand==null ? PirateModel.Player : (int)hand.Specialty,
                    hand?.Look ?? deck.Bag.Look(),hand?.Strap ?? deck.Bag.Stowed(),hand?.Face ?? deck.LocalFace);
                pirate.style.left=Figure.x;
                pirate.style.top=Figure.y;
                pirate.style.width=Figure.width;
                pirate.style.height=Figure.height;
                pirate.style.display=DisplayStyle.Flex;
            }
            else pirate.style.display=DisplayStyle.None;
            Pictures();
            chart.UpdateLabels(Draw,Board);
            ghost.BringToFront();
            Board.MarkDirtyRepaint();
        }

        internal void Reconcile(bool rejected)
        {
            selected=pressed=None;
            error=rejected ? (deck.OpenCargo==null ? "Contents changed. Select again." : "Loot changed") : null;
            Refresh();
        }

        bool VisibleSlot(int id)
        {
            if(deck.OpenCargo!=null)
                return id<Inventory.ParcelSlots || id>=Inventory.PackStart && id<Inventory.Clothing;
            if(deck.ChestOpen && id>=Inventory.Personal)
            {
                int index=SlotId(id)-deck.Chest.LootStart;
                return index<0 || index/LootPerPage==lootPage;
            }
            return SlotId(id)>=Inventory.PackStart || SlotId(id)<Owner(id).KeyCount;
        }

        internal static Rect LootButton(int step) => new(SecondX+276+step*68,GeneralY-20,44,40);

        void ChangePage(int step)
        {
            // Keep the selection and its real slot ID for moves between pages.
            int next=Mathf.Clamp(lootPage+step,0,LootPages-1);
            if(next==lootPage) return;
            lootPage=next;
            hover=Hit(pointer);
            Refresh();
        }

        static int KeyPitch(Inventory bag) => Mathf.Min(86,600/bag.KeyCount);
        int SlotSize(int id) => deck.ChestOpen && id>=Inventory.Personal ?
            (SlotId(id)<Inventory.JackalArms ? 60 : 56) :
            SlotId(id)<Inventory.PackStart ? KeyPitch(Owner(id))-8 : SlotId(id)<Inventory.Clothing ? 56 : 60;
        int BarY => deck.ChestOpen ? 357 : 309;
        int PackY => deck.ChestOpen ? 561 : 493;

        internal Vector2 SlotOrigin(int id)
        {
            int cell=SlotId(id);
            if(deck.ChestOpen && id>=Inventory.Personal)
            {
                if(cell<Inventory.JackalArms) return new Vector2(SecondX+cell%9*67,147+cell/9*64);
                if(cell<Inventory.PlankSlot) return new Vector2(SecondX+(cell-Inventory.JackalArms)*65,318);
                if(cell<=Inventory.LinenSlot) return new Vector2(SecondX+238+(cell-Inventory.PlankSlot)*176,318);
                int cargo=cell-deck.Chest.LootStart-lootPage*LootPerPage;
                return new Vector2(SecondX+cargo%10*60,LootTop+cargo/10*60);
            }
            int x=deck.ManagingCrew && id<Inventory.Personal ? SecondX : FirstX;
            if(cell<Inventory.PackStart) return new Vector2(x+cell*KeyPitch(Owner(id)),BarY);
            if(cell<Inventory.Clothing) return new Vector2(x+(cell-Inventory.PackStart)*60,PackY);
            if(cell<Inventory.Accessories) return new Vector2(x+(cell-Inventory.Clothing)*65,147);
            return new Vector2(x+276+(cell-Inventory.Accessories)*65,147);
        }

        // A solo ship can carry 38 hands. Keep the two original tabs and
        // anchor the page to the selected hire when the roster changes.
        int FirstHire
        {
            get
            {
                var roster=deck.Hands.Roster;
                for(int i=0;i<roster.Count;i++)
                    if(roster[i]==deck.ManagedHire) return i-i%2;
                return 0;
            }
        }
        static Rect Tab(int index) => new(FirstX+index%2*218,20,206,49);
        static Rect PageButton(int step) => new(step<0 ? 744 : 870,20,48,49);
        int PageTarget(int start,int step)
        {
            int pages=(deck.Hands.Roster.Count+1)/2;
            return 2*((start/2+step+pages)%pages);
        }

        int Hit(Vector2 point)
        {
            if(quick || !deck.InventoryOpen) return None;
            if(new Rect(Width-68,19,48,48).Contains(point)) return Close;
            if(deck.OpenCargo!=null) return PrizeHit(point);
            if(NoHire) return None;
            if(deck.ChestOpen && LootPages>1)
            {
                // A disabled arrow must not act like a click on empty space.
                if(LootButton(-1).Contains(point)) return PreviousLoot;
                if(LootButton(1).Contains(point)) return NextLoot;
            }
            if(deck.ManagingCrew)
            {
                int start=FirstHire, count=deck.Hands.Roster.Count;
                if(count>2)
                    for(int d=-1;d<=1;d+=2)
                        if(PageButton(d).Contains(point)) return HireTab-PageTarget(start,d);
                for(int i=start;i<Mathf.Min(start+2,count);i++)
                    if(deck.Owns(deck.Hands.Roster[i]) && Tab(i).Contains(point)) return HireTab-i;
            }
            if(Figure.Contains(point)) return Portrait;
            if(selected>=0 && (deck.ChestOpen || deck.ManagingCrew || At(selected).Equippable) &&
                new Rect(Width-191,Height-73,151,47).Contains(point)) return Action;
            for(int i=0;i<Count;i++)
                if(VisibleSlot(i) && new Rect(SlotOrigin(i),Vector2.one*SlotSize(i)).Contains(point)) return i;
            return None;
        }

        void Down(int id,int button,bool one)
        {
            if(quick || !deck.InventoryOpen || button>1) return;
            hover=id;
            error=null;
            split=one;
            pressed=None;
            if(id==Close) { deck.CloseInventory(); return; }
            if(deck.OpenCargo!=null) { PrizeDown(id,button,one); return; }
            if(id==Portrait && button==0) { pressed=Portrait; return; }
            if(id is PreviousLoot or NextLoot)
            {
                if(button==0) ChangePage(id==PreviousLoot ? -1 : 1);
                return;
            }
            if(id<=HireTab) { deck.SelectHire(deck.Hands.Roster[HireTab-id]); return; }
            if(id==Action) { QuickMove(selected,one); return; }
            if(id<0 || id==selected && button==0) selected=None;
            else if(button==1 && !At(id).Empty) { QuickMove(id,one); return; }
            else if(selected>=0) { Drop(id,one); return; }
            else if(!At(id).Empty) pressed=selected=id;
            Refresh();
        }

        internal void Number(int key)
        {
            if(deck.OpenCargo!=null) return;
            if(deck.ManagingCrew)
            {
                if(selected>=0 && selected!=Inventory.Personal+key) Drop(Inventory.Personal+key,false);
                return;
            }
            if(selected>=0 && selected!=key) Drop(key,false);
            else { selected=None; deck.Equip(key); Refresh(); }
        }

        string MoveError(int target,bool one)
        {
            return Inventory.MoveError(Owner(selected),SlotId(selected),Owner(target),SlotId(target),one);
        }

        void Drop(int target,bool one)
        {
            error=MoveError(target,one);
            if(error==null)
            {
                if(deck.MoveItem(selected,target,one)) selected=None;
                else error="Try again";
            }
            else if(SlotId(selected)==Owner(selected).Holster) selected=None;
            Refresh();
        }

        void QuickMove(int id,bool one)
        {
            if(id<0 || At(id).Empty) return;
            selected=id;
            int start=Inventory.PackStart, end=Inventory.Clothing;
            if(deck.ManagingCrew)
            {
                if(id<Inventory.Personal) { start+=Inventory.Personal; end+=Inventory.Personal; }
            }
            else if(id<Inventory.Personal && deck.ChestOpen) { start=Inventory.Personal; end=Count; }
            else if(id>=Inventory.PackStart && id<Inventory.Clothing)
            {
                start=0;
                end=Inventory.Personal;
            }
            var held=At(id);
            if(start==Inventory.Personal)
            {
                int reserved=deck.Chest.SupplySlot(held.Kind);
                if(reserved>=0 && deck.Chest[reserved].Count<held.Limit)
                {
                    Drop(Inventory.Personal+reserved,one);
                    return;
                }
            }
            if(start==0 && held.PistolSlots>0 && deck.Bag.Holster>=0 && !one)
            {
                Drop(deck.Bag.Holster,false);
                return;
            }
            // A fitted slot can exchange its item with the pack in one step.
            // With several possible replacements the player chooses the target.
            int empty=None,replace=None,choices=0;
            for(int i=start;i<end;i++)
            {
                if(start==0 && i>=Inventory.PackStart && i<Inventory.Clothing) continue;
                if(!Owner(i).Accepts(SlotId(i),held)) continue;
                var stack=At(i);
                if(stack.Kind==held.Kind && stack.Count<held.Limit) { Drop(i,one); return; }
                if(empty<0 && stack.Empty) empty=i;
                if(start==0) { choices++; replace=i; }
            }
            if(empty>=0) Drop(empty,one);
            else if(choices==1 && !one) Drop(replace,false);
            else { error=held.Equippable || deck.ChestOpen || deck.ManagingCrew ? "No free slot" : "Equipment only"; Refresh(); }
        }

        void Group(Chart c,string title,int x,int y,int width,Inventory inv,int first,int n)
        {
            c.Text(x,y,20,title,Paper,true);
            c.Text(x+width-24,y,17,$"{inv.Used(first,n)} / {n}",Muted,false,true);
        }

        void Cell(Chart c,int id,int x,int y,int size)
        {
            var stack=At(id);
            bool pick=id==(deck.OpenCargo==null ? selected : chosen), active=deck.OpenCargo==null && id==deck.Equipped;
            int edge=pick ? Brass : hover==id ? Paper : active ? Aqua : Rim;
            bool personal=id<Inventory.Personal || deck.ManagingCrew;
            int cell=SlotId(id);
            if(selected>=0 && !pick && (hover==id || personal && Owner(id).Group(cell)!=Storage.Pack))
            {
                if(MoveError(id,split)==null) edge=Aqua;
                else if(hover==id) edge=Red;
            }
            int border=pick || active ? 3 : 1;
            c.Box(x,y,size,size,edge);
            c.Box(x+border,y+border,size-border*2,size-border*2,
                pick ? 0x55482F : active ? 0x1B5C57 : hover==id ? 0x2B515A : stack.Empty ? Deep : Slot);
            if(stack.Empty && !quick)
            {
                if(personal && cell>=Inventory.Clothing)
                    ItemArt.Silhouette(c,Owner(id).Group(cell),x+size/2,y+size/2,0x395A61);
                else c.Disc(x+size/2,y+size/2,2,Rim);
            }
            if(personal && cell<Inventory.PackStart && deck.OpenCargo==null)
            {
                c.Box(x+3,y+3,20,20,active ? Aqua : Ink);
                c.Text(x+13,y+13,16,Inventory.KeyLabel(cell),active ? Deep : Brass,true,true);
            }
            if(stack.Count>1 || RepairSlot(id))
            {
                c.Box(x+size-30,y+size-24,27,21,Deep);
                c.Text(x+size-17,y+size-14,16,stack.Count.ToString(),stack.Empty ? Red : Paper,true,true);
            }
        }

        void Equipment(Chart c,int x,Inventory bag)
        {
            Group(c,"Clothing",x,121,255,bag,Inventory.Clothing,4);
            Group(c,"Accessories",x+276,121,320,bag,Inventory.Accessories,Inventory.AccessoryCount);
            int spare=Inventory.BaseKeys*KeyPitch(bag);
            Group(c,"Hotbar",x,BarY-27,spare-21,bag,0,Inventory.BaseKeys);
            if(bag.Holster>=0)
            {
                c.Text(x+spare,BarY-27,19,"Pistols",Brass,true);
                c.Text(x+572,BarY-27,17,$"{bag.Used(Inventory.BaseKeys,Inventory.HolsterKeys)} / {bag.KeyCount-Inventory.BaseKeys}",Muted,false,true);
            }
            Group(c,"Pack",x,PackY-27,596,bag,Inventory.PackStart,Inventory.Pack);
        }

        void Draw(Chart c)
        {
            if(deck.Bag==null) return;
            if(quick)
            {
                string name=deck.InHand==Item.Compass ? $"Compass   {heading:000}°" : new Stack(deck.InHand).Name;
                if(deck.InHand!=Item.Empty)
                {
                    c.Box(Width/2-109,0,218,33,Deep);
                    c.Text(Width/2,16,18,name,Paper,true,true);
                }
                c.Box(0,36,Width,86,Deep);
                for(int i=0;i<deck.Bag.KeyCount;i++) Cell(c,i,9+i*78,43,72);
                return;
            }
            c.Box(0,0,Width,Height,Deep);
            c.Box(5,5,Width-10,Height-10,0x917944);
            c.Box(6,6,Width-12,Height-12,Ink);
            c.Box(7,7,Width-14,80,Deep);
            c.Box(7,87,Width-14,1,0x917944);
            c.Text(32,46,33,deck.OpenCargo?.Title ?? (deck.ManagingCrew ? "Crew inventory" : "Your inventory"),Paper,false,false,true);
            c.Text(SilverX+65,31,17,"Pieces of eight",Muted,true);
            c.Text(SilverX+65,56,25,SilverReadout.Amount(deck.Silver),Paper,true);
            if(deck.ChestOpen)
            {
                int x=SecondX;
                c.Box(x-27,106,1,Height-232,Rim);
                c.Text(x,46,33,"Sea chest",Paper,false,false,true);
                Group(c,"Armory",x,121,596,deck.Chest,0,deck.Chest.Armory);
                Group(c,"Cannonballs",x,294,190,deck.Chest,deck.Chest.Armory,deck.Chest.Cannonballs);
                c.Text(x+238,294,20,"Repairs",Paper,true);
                c.Text(x+305,346,18,"Planks",Muted,true);
                c.Text(x+481,346,18,"Linen",Muted,true);
                Group(c,"General",x,GeneralY,596,deck.Chest,deck.Chest.LootStart,deck.Chest.Loot);
                if(LootPages>1)
                {
                    c.Text(x+298,GeneralY,18,$"{lootPage+1} / {LootPages}",Paper,true,true);
                    for(int d=-1;d<=1;d+=2)
                    {
                        var r=LootButton(d);
                        int cx=(int)r.center.x;
                        bool enabled=lootPage+d>=0 && lootPage+d<LootPages;
                        bool over=enabled && hover==(d<0 ? PreviousLoot : NextLoot);
                        c.Box((int)r.x,(int)r.y,(int)r.width,(int)r.height,over ? Rim : enabled ? Slot : Deep);
                        int arrow=enabled ? Brass : Rim;
                        c.Line(cx-4*d,GeneralY-8,cx+4*d,GeneralY,3,arrow);
                        c.Line(cx+4*d,GeneralY,cx-4*d,GeneralY+8,3,arrow);
                    }
                }
            }
            int right=Width-44;
            c.Line(right-9,35,right+9,53,3,hover==Close ? Paper : Brass);
            c.Line(right-9,53,right+9,35,3,hover==Close ? Paper : Brass);
            if(deck.OpenCargo is Parcel parcel)
            {
                DrawPrize(c,parcel);
                return;
            }
            if(NoHire)
            {
                c.Text(Width/2,Height/2,26,deck.Hands.Roster.Count==0 ?
                    "No hired crew aboard" : "No hires of your own",Muted,true,true);
                return;
            }
            if(deck.ManagingCrew)
            {
                int start=FirstHire, count=deck.Hands.Roster.Count;
                if(count>2)
                {
                    for(int d=-1;d<=1;d+=2)
                    {
                        var r=PageButton(d);
                        int cx=(int)r.center.x;
                        c.Box((int)r.x,(int)r.y,48,49,hover==HireTab-PageTarget(start,d) ? Rim : Slot);
                        c.Line(cx-5*d,34,cx+5*d,44,3,Brass);
                        c.Line(cx-5*d,54,cx+5*d,44,3,Brass);
                    }
                    c.Text(831,44,18,$"{start/2+1}/{(count+1)/2}",Paper,true,true);
                }
                for(int i=start;i<Mathf.Min(start+2,count);i++)
                {
                    var hire=deck.Hands.Roster[i];
                    if(!deck.Owns(hire)) continue;
                    var tab=Tab(i);
                    bool chosen=hire==deck.ManagedHire;
                    c.Box((int)tab.x,(int)tab.y,(int)tab.width,(int)tab.height,
                        chosen ? Brass : hover==HireTab-i ? Rim : Slot);
                    c.Text((int)tab.center.x,(int)tab.center.y,21,hire.Name,chosen ? Deep : Paper,true,true);
                }
                c.Box(SecondX-27,106,1,Height-232,Rim);
                c.Text(SecondX,46,33,"Your inventory",Paper,false,false,true);
                Equipment(c,SecondX,deck.Bag);
            }
            c.Box((int)Figure.x,(int)Figure.y,(int)Figure.width,(int)Figure.height,Deep);
            int tint=hover==Portrait ? Brass : Muted;
            int y=Height-130;
            c.Line(124,y,180,y,2,tint);
            for(int d=-1;d<=1;d+=2)
            {
                c.Line(152+d*28,y,152+d*20,y-5,2,tint);
                c.Line(152+d*28,y,152+d*20,y+5,2,tint);
            }
            Equipment(c,FirstX,deck.ManagedHire?.Bag ?? deck.Bag);
            for(int i=0;i<Count;i++)
            {
                if(!VisibleSlot(i)) continue;
                var p=SlotOrigin(i);
                int size=SlotSize(i);
                Cell(c,i,(int)p.x,(int)p.y,size);
                int cell=SlotId(i);
                if((i<Inventory.Personal || deck.ManagingCrew) &&
                    (cell<Inventory.PackStart || cell>=Inventory.Clothing && cell<Inventory.Accessories))
                    c.Text((int)p.x+size/2,(int)p.y+size+17,18,Owner(i).Group(cell).ToString(),Muted,true,true);
            }
            c.Box(7,Height-96,Width-14,89,Deep);
            c.Box(7,Height-97,Width-14,1,Rim);
            if(error!=null) c.Text(40,Height-49,18,error,Red,true);
            else if(DetailSlot>=0 && !At(DetailSlot).Empty)
            {
                var stack=At(DetailSlot);
                c.Text(40,Height-49,stack.Gear ? 21 : 23,stack.Name,Paper,true);
                string type=stack.PistolSlots>0 ? (stack.PistolSlots==1 ? "+1 pistol slot" : $"+{stack.PistolSlots} pistol slots") :
                    Stack.IsCutlass(stack.Kind) ? $"Melee   {Gunnery.PatrolRange.CutDamage(stack.Kind)} damage" :
                    Stack.IsFirearm(stack.Kind) ? (stack.Spent ? "Unloaded" : "Loaded") :
                    stack.Kind==Item.RumBottle ? "Revive" : stack.Gear ? stack.Fit.ToString() : stack.Kind is Item.Planks or Item.Linen ? "Repairs" :
                    stack.Kind is Item.Cannonball or Item.MusketAmmo or Item.PistolAmmo ? "Ammunition" : "Loot";
                c.Text(280,Height-48,17,stack.Gear ? type : $"{type}   {stack.Count}/{stack.Limit}",Muted);
            }
            else
            {
                c.Text(40,Height-49,18,deck.InHand==Item.Empty ? "Hands free" : "In hand",Muted);
                if(deck.InHand!=Item.Empty) c.Text(128,Height-49,21,new Stack(deck.InHand).Name,Brass,true);
            }
            if(selected>=0 && (deck.ChestOpen || deck.ManagingCrew || At(selected).Equippable))
            {
                string action=deck.ManagingCrew ? (selected>=Inventory.Personal ? "Take" : "Give") :
                    deck.ChestOpen ? (selected>=Inventory.Personal ? "Take" : "Stow") :
                    selected>=Inventory.PackStart && selected<Inventory.Clothing ? "Equip" : "Unequip";
                c.Box(Width-191,Height-73,151,47,hover==Action ? Paper : Brass);
                c.Text(Width-116,Height-50,19,action,Deep,true,true);
            }
            if(pressed>=0 && pressed==selected && hover!=pressed)
            {
                int px=(int)pointer.x,py=(int)pointer.y;
                c.Disc(px,py,34,Deep);
            }
        }
    }
}
