using System;
using System.Globalization;
using static PirateGame.Shipwright.Refit;

namespace PirateGame.Shipwright
{
    // The Unity panel and offline preview share one fixed design space and hit map.
    public abstract class Chart
    {
        public virtual void Vessel(UpgradeMenu menu) { }
        public abstract void Box(int x, int y, int w, int h, int color);
        public abstract void Disc(int x, int y, int r, int color);
        public abstract void Line(int x, int y, int u, int v, int width, int color);
        public abstract void Shape(int color, params int[] xy);
        public abstract void Text(int x, int centerY, int size, string value, int color,
            bool bold = false, bool center = false, bool serif = false);
    }

    public sealed partial class UpgradeMenu
    {
        public const int Width = 1360, Height = 820;
        internal const int Paper=0xFFF4D7, Ink=0x183D45, Gold=0xA14A1B, Mint=0x04736C,
            Muted=0x61533D, Edge=0xDAB773, Active=0xC2F1D4, Panel=0xFFF9E3;
        static readonly string[] Names = { "Mainsail", "Jib", "Port aft", "Port fore",
            "Starboard aft", "Starboard fore", "Port bay" };

        public readonly Inspection View = new Inspection();
        public readonly ShipModel Vessel = new ShipModel();
        public readonly Refit Plan = new Refit();
        public Berth Selected { get; private set; } = Berth.PortAft;
        const int Outside=10, InsideHull=11, Less=12, More=13, Home=14, Markers=15, Remove=16;
        const int Undo = 100, Commit = 101, Option = 200;
        int hover = -1;
        Berth lastDeck=Berth.PortAft, lastRoom=Berth.LowerDeck;
        string message = "Red Jackal";
        public Func<Refit,bool> Install;
        bool blocked;
        internal Func<bool> OverCapacity;
        public int First => View.Interior ? 6 : 0;
        public int Last => View.Interior ? 7 : 6;
        int Step => View.Interior ? 852 : 142;

        static bool Inside(float x, float y, int left, int top, int width, int height) =>
            x >= left && x < left + width && y >= top && y < top + height;

        // Keep the badges attached to their 3D anchors, including when a fitting is removed.
        public bool Pin(int slot,out int x,out int y)
        {
            var point=View.Project(View.Anchor(slot));
            int ax=(int)Math.Round(point.X), ay=(int)Math.Round(point.Y);
            int side=View.Right.X<0 ? -1 : 1;
            int dx=slot==0 ? -60*side : slot==1 ? 58*side :
                slot==6 ? 0 : (slot%2==0 ? -26 : 26)*side;
            int dy=slot<2 ? -38 : slot==6 ? 47 : ((slot>=4)==(View.Forward.Z<0) ? 48 : -51);
            x=Math.Max(Inspection.X+21,Math.Min(Inspection.X+Inspection.W-21,ax+dx));
            y=Math.Max(Inspection.Y+21,Math.Min(Inspection.Y+Inspection.H-21,ay+dy));
            return !View.Interior && View.Pins && slot>=First && slot<Last && point.Z>.1f &&
                Inside(ax,ay,Inspection.X+3,Inspection.Y+3,Inspection.W-6,Inspection.H-6);
        }

        int Hit(float x, float y)
        {
            if (CanChoose && Inside(x,y,246,20,118,54)) return FleetTab;
            if (Shared && session.friendCode!=0 && Inside(x,y,370,20,192,54)) return FriendsTab;
            if (!Shared && Inside(x,y,370,20,192,54)) return ShipTab;
            if (Inside(x,y,568,20,180,54)) return CrewTab;
            if (FriendsOpen) return FriendsPanel(null,x,y);
            if (ManagingShips) return FleetHit(x,y);
            if (ManagingCrew) return CrewHit(x,y);
            if (Outfitting) return OutfitPanel(null,x,y);
            if(Inside(x,y,32,105,145,42)) return Outside;
            if(Inside(x,y,182,105,172,42)) return InsideHull;
            if(Inside(x,y,398,105,152,42)) return Markers;
            if(Inside(x,y,560,105,46,42)) return Less;
            if(Inside(x,y,678,105,46,42)) return More;
            if(Inside(x,y,737,105,135,42)) return Home;
            if (Plan[Selected]!=Part.Empty && Inside(x,y,1202,151,104,44)) return Remove;
            for(int i=First;i<Last;i++)
                if(Inside(x,y,32+(i-First)*Step,588,Step-12,72)) return i;
            if(OverModel(x,y))
            {
                int nearest=-1;
                float best=21*21;
                for(int i=First;i<Last;i++)
                {
                    if(!Pin(i,out int u,out int v)) continue;
                    var p=View.Project(View.Anchor(i));
                    float distance=Math.Min((u-x)*(u-x)+(v-y)*(v-y),
                        (p.X-x)*(p.X-x)+(p.Y-y)*(p.Y-y));
                    if(distance<best) { best=distance; nearest=i; }
                }
                return nearest;
            }
            if (Plan.Changes > 0)
            {
                if (Inside(x,y,1000,23,126,50)) return Undo;
                if (Inside(x,y,1140,23,188,50)) return Commit;
            }
            int top = 205;
            foreach (var item in Choices(Selected))
            {
                if (Inside(x,y,914,top,396,66) && Plan.CanFit(Selected,item)) return Option + (int)item;
                top += 73;
            }
            return -1;
        }

        public bool Move(float x, float y)
        {
            int previous = hover;
            hover = Hit(x,y);
            return previous != hover;
        }
        public bool Interactive => hover >= 0;

        public void Click(float x, float y)
        {
            int id = Hit(x,y);
            if (id < 0) return;
            blocked=false;
            if(id==FriendsTab)
            {
                FriendsOpen=true;
                ManagingShips=ManagingCrew=false;
                return;
            }
            if(FriendsOpen && id!=FleetTab && id!=CrewTab) { FriendClick(id); return; }
            FriendsOpen=false;
            if (id==FleetTab)
            {
                ManagingCrew=false;
                ManagingShips=true;
                confirm=false;
            }
            else if (ManagingShips && id>=FirstCard && id<FirstCard+9)
            {
                if(Shared) session.SocialOrder(ContactAction.Ship,id-FirstCard+1);
                else if(session.BoardPirate(id-FirstCard+1)) ChangeShip();
                hover=-1;
                return;
            }
            else if (id == ShipTab || id == CrewTab || ManagingCrew)
            {
                ManagingShips=false;
                CrewClick(id);
            }
            else if (Outfitting) FitClick(id);
            else if (id == Undo) { Plan.Revert(); message = "Changes reverted"; }
            else if (id == Commit)
            {
                if (Install != null && !Install(Plan)) blocked=true;
                else { Plan.Apply(); message = "Refit applied"; }
            }
            else if (id == Remove) { Plan.Fit(Selected,Part.Empty); message="Red Jackal"; }
            else if (id >= Option)
            {
                var next = (Part)(id - Option);
                Plan.Fit(Selected, Plan[Selected] == next ? Part.Empty : next);
                message = "Red Jackal";
            }
            else if (id == Outside || id == InsideHull)
            {
                bool below=id==InsideHull;
                if(below!=View.Interior)
                {
                    View.Reset(below);
                    Selected=below ? lastRoom : lastDeck;
                }
            }
            else if(id==Home) View.Reset(View.Interior);
            else if(id==More || id==Less) View.Magnify(id==More ? 1.22f : 1/1.22f);
            else if(id==Markers)
            {
                if(View.Interior) View.ToggleHull();
                else View.Pins=!View.Pins;
            }
            else
            {
                Selected=(Berth)id;
                if(View.Interior) lastRoom=Selected; else lastDeck=Selected;
            }
            Move(x,y);
        }

        static void Frame(Chart c, int x, int y, int w, int h, int fill, int rim, int border = 1)
        {
            c.Box(x,y,w,h,rim);
            c.Box(x+border,y+border,w-2*border,h-2*border,fill);
        }

        static void Plus(Chart c, int x, int y, int color)
        {
            c.Box(x-8,y-1,17,3,color); c.Box(x-1,y-8,3,17,color);
        }

        public void Draw(Chart c)
        {
            Harbour.Paint(c,ManagingCrew);
            c.Box(0,0,Width,91,Paper);
            c.Box(0,88,Width,6,0xA65B24);
            c.Box(0,88,Width,3,0xFFBD4D);
            SloopArt.Wheel(c,61,45);
            c.Text(97,44,CanChoose ? 24 : 36,"Shipwright",Ink,true,false,true);
            if(CanChoose) ButtonFace(c,FleetTab,246,20,118,50,"Ships",true,ManagingShips);
            if(Shared) ButtonFace(c,FriendsTab,370,20,192,50,"Friends",session.friendCode!=0,FriendsOpen);
            else ButtonFace(c,ShipTab,370,20,192,50,"Ship upgrades",true,!ManagingCrew && !ManagingShips);
            ButtonFace(c,CrewTab,568,20,180,50,"Crew  "+Hands.Roster.Count+" / "+Hands.Limit,true,ManagingCrew);
            if(FriendsOpen) { FriendsPanel(c); return; }
            if (ManagingShips) { DrawFleet(c); return; }
            if (Outfitting) { OutfitPanel(c); return; }
            if (ManagingCrew) { DrawCrew(c); return; }

            int count = Plan.Changes;
            string note = count == 0 ? message : count + (count == 1 ? " pending change" : " pending changes");
            c.Text(875,48,17,note,count == 0 ? Muted : Gold,false,true);
            ButtonFace(c,Undo,1000,23,126,46,"Revert",count>0);
            ButtonFace(c,Commit,1140,23,188,46,"Apply refit",count>0,false,true);
            Cut(c,22,98,860,57,8,Paper);
            var s = Plan.Totals();
            void Button(int id,int x,int width,string title,bool active=false)
            {
                ButtonFace(c,id,x,105,width,40,title,true,active,false,16);
            }
            Button(Outside,32,145,"Exterior",!View.Interior);
            Button(InsideHull,182,172,"Below deck  "+s.Rooms+"/1",View.Interior);
            Button(Markers,398,152,View.Interior ? (View.Hull ? "Isolate fitting" : "Show hull")
                : View.Pins ? "Hide markers" : "Show markers");
            Button(Less,560,46,"−");
            c.Text(642,126,16,Math.Round(View.Zoom*100)+"%",Muted,true,true);
            Button(More,678,46,"+");
            Button(Home,737,135,"Reset view");
            Cut(c,20,576,866,92,12,0xF5CC81);
            Cut(c,20,673,1320,137,12,Paper);
            c.Vessel(this);
            for (int i=First; i<Last; ++i) DrawSlot(c,i);
            DrawOptions(c,s);
            DrawStats(c,s,Plan.Totals(true));
        }

        public void DrawMarkers(Chart c)
        {
            if (FriendsOpen || ManagingShips || Outfitting || ManagingCrew || View.Interior) return;
            for(int i=First;i<Last;i++)
            {
                if(!Pin(i,out int x,out int y)) continue;
                bool fitted = Plan[(Berth)i] != Part.Empty;
                int color = hover==i ? Ink : i==(int)Selected ? Gold : fitted ? Mint : 0xB04220;
                var point=View.Project(View.Anchor(i));
                int ax=(int)point.X, ay=(int)point.Y;
                c.Line(ax,ay,x,y,3,Ink);
                c.Line(ax,ay,x,y,1,color);
                c.Disc(ax,ay,3,color);
                c.Disc(x,y,20,Ink);
                c.Disc(x,y,17,color);
                c.Disc(x,y,14,i==(int)Selected ? 0xFFE58F : Paper);
                if(fitted)
                {
                    c.Line(x-7,y,x-2,y+5,3,color);
                    c.Line(x-2,y+5,x+8,y-6,3,color);
                }
                else Plus(c,x,y,color);
            }
        }

        void DrawSlot(Chart c,int i)
        {
            var slot=(Berth)i;
            var part=Plan[slot];
            bool current=slot==Selected,empty=part==Part.Empty;
            int x=32+(i-First)*Step,y=588,w=Step-8;
            int tint=current ? Gold : hover==i ? Ink : empty ? Muted : Mint;
            Frame(c,x,y,w,72,current ? 0xFFE58F : hover==i ? Panel : Paper,tint,current ? 3 : 1);
            if (Plan.Changed(slot)) c.Shape(Gold,x+w-14,y,x+w,y,x+w,y+14);
            if(View.Interior)
            {
                if(empty) Plus(c,x+35,y+36,tint);
                else SloopArt.Icon(c,part,x+35,y+36,tint);
                c.Text(x+71,y+20,14,"PORT BAY   /   ONE LOWER-DECK SLOT",tint,true);
                c.Text(x+71,y+47,20,empty ? "Empty bay" : Info(part).Name,Ink,true);
            }
            else
            {
                c.Text(x+w/2,y+21,12,Names[i].ToUpperInvariant(),tint,true,true);
                c.Text(x+w/2,y+47,16,empty ? "+  Empty" : Info(part).Name,Ink,true,true);
            }
        }

        void DrawOptions(Chart c, Stats s)
        {
            Scroll(c,896,114,432,546);
            var type = Kind(Selected);
            int i = (int)Selected;
            string section = type==Group.Room ? "BELOW DECK" : type==Group.Sail ? "RIGGING" : "ARMAMENT";
            c.Text(919,139,14,section+"   /   "+Names[i].ToUpperInvariant(),Gold,true);
            c.Text(918,174,27,type==Group.Room ? "Choose a room" :
                type==Group.Sail ? "Choose a sail" : "Choose a gun",Ink,true,false,true);
            if(Plan[Selected]!=Part.Empty) ButtonFace(c,Remove,1202,151,104,40,"Remove",true,false,false,15);
            int y=205;
            foreach (var part in Choices(Selected))
            {
                var detail = Info(part);
                bool fitted = Plan[Selected]==part, locked = !Plan.CanFit(Selected,part);
                bool over = hover==Option+(int)part;
                int tone = locked ? 0x8D7953 : fitted ? Mint : Gold;
                Frame(c,914,y,396,66,fitted ? Active : over ? Edge : Paper,
                    over ? Gold : fitted ? Mint : Edge);
                SloopArt.Icon(c,part,946,y+33,tone);
                c.Text(977,y+21,19,detail.Name,locked ? Muted : Ink,true);
                c.Text(977,y+45,15,detail.Benefit,locked ? 0x8D7953 : Muted);
                if (locked || fitted)
                    c.Text(1262,y+20,12,locked ? "IN USE" : over ? "REMOVE" : "FITTED",tone,true,true);
                else Plus(c,1286,y+21,over ? Ink : Gold);
                y+=73;
            }
            if (type == Group.Room) return;
            c.Box(920,450,382,1,Edge);
            c.Text(923,483,15,type == Group.Sail ? "SAIL PLAN" : "GUN DECK",Gold,true);
            if (type == Group.Sail)
            {
                c.Text(923,608,19,s.Sails+" / 2 sails fitted",Mint,true);
            }
            else
            {
                c.Text(923,626,19,s.Batteries+" / 4 cannons fitted",Mint,true);
            }
        }

        static string Value(int n, bool decimalValue) => decimalValue ?
            (n/10f).ToString("0.0",CultureInfo.InvariantCulture) : n.ToString();

        void DrawStats(Chart c, Stats now, Stats old)
        {
            bool rooms = Kind(Selected)==Group.Room;
            c.Text(32,692,15, rooms ? "HOLD EFFECTS" : "PLANNED STATS",Gold,true);
            if (blocked) c.Text(255,692,16,OverCapacity?.Invoke()==true ? "Move excess loot first" : "Station obstructed",Gold);
            int x=32;
            void Stat(string name, int value, int previous, string unit="", bool tenths=false, bool lower=false)
            {
                c.Box(x,719,211,80,Panel);
                c.Text(x+15,741,15,name,Muted,true);
                c.Text(x+15,775,23,Value(value,tenths)+unit,Ink,true);
                if (value != previous)
                    c.Text(x+161,775,16,(value>previous ? "+" : "")+Value(value-previous,tenths),
                        (value<previous)==lower ? Mint : 0xB5351D,true,true);
                x+=217;
            }
            if (rooms)
            {
                Stat("Patch time",now.PatchTenths,old.PatchTenths," s",true,true);
                Stat("Water / stroke",now.WaterPerStroke,old.WaterPerStroke," L");
                Stat("Rum revive",now.ReviveTenths,old.ReviveTenths," s",true,true);
                Stat("Stamina",now.Stamina,old.Stamina);
                Stat("Live reload",now.ReloadTenths,old.ReloadTenths," s",true,true);
                Stat("Cargo",now.Crates,old.Crates," slots");
            }
            else
            {
                Stat("Top speed",now.Speed,old.Speed," kn",true);
                Stat("Handling",now.Handling,old.Handling);
                Stat("Port broadside",now.Damage,old.Damage," dmg");
                Stat("Starboard broadside",now.Starboard,old.Starboard," dmg");
                Stat("Gunners needed",now.Crew,old.Crew,"",false,true);
                Stat("Live reload",now.ReloadTenths,old.ReloadTenths," s",true,true);
            }
        }
    }
}
