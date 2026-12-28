using System;
using System.Collections.Generic;

namespace PirateGame.Shipwright
{
    public sealed partial class UpgradeMenu
    {
        const int ShipTab=400, CrewTab=401, Aboard=402, Tavern=403, Hire=404,
            NewFaces=405, Promote=406, Release=407, ResetFigure=408, PreviousPage=409,NextPage=410,Row=420,Job=470;
        int PageStart => hiring ? 0 : selectedHand/5*5;
        int PageEnd => Math.Min(List.Count,PageStart+5);
        public readonly Crew Hands;
        internal bool Shared { get; }
        readonly Action<CrewAction,int> request;
        int pendingHire;
        public UpgradeMenu() { Hands=new Crew(); }
        internal UpgradeMenu(DeckSession deck)
        {
            Hands=deck.Hands;
            session=deck;
            Shared=!deck.IsSolo;
            request=deck.GiveOrder;
            if(Shared) OpenCrew();
        }

        internal void Reconcile(bool changed)
        {
            if(changed) confirm=false;
            if(pendingHire!=0)
            {
                for(int i=0;i<Hands.Roster.Count;i++)
                    if(Hands.Roster[i].Id==pendingHire) { selectedHand=i;hiring=Hands.Limit>2 && Hands.Roster.Count<Hands.Limit;figure.Reset(false); }
                pendingHire=0;
            }
            if(Hands.Roster.Count==0) hiring=true;
            selectedHand=Math.Max(0,Math.Min(selectedHand,Hands.Roster.Count-1));
        }

        static string Skill(Duty role) => role==Duty.Surgeon ? "Physician" : role.ToString();
        static string OrderName(Duty order) => order==Duty.Shipwright ? "Damage control" :
            order==Duty.Gunner ? "Fire" : "Stand by";
        public bool ManagingCrew { get; private set; }
        public void OpenCrew() { ManagingShips=false; ManagingCrew=true; }
        readonly Inspection figure = new Inspection(true);
        public Inspection Camera => ManagingCrew ? figure : View;
        bool hiring=true, confirm;
        int selectedHand, candidate;
        IReadOnlyList<Hand> List => hiring ? Hands.Offers : Hands.Roster;
        int Index => hiring ? candidate : selectedHand;
        internal Hand Focus => List[Index];
        int Stride => hiring ? 111 : 76;

        public bool OverModel(float x,float y) =>
            !FriendsOpen && !ManagingShips && !Outfitting && Inside(x,y,Camera.Left,Camera.Top,Camera.Width,Camera.Height);

        int CrewHit(float x,float y)
        {
            if (Inside(x,y,43,188,126,45) && Hands.Roster.Count>0) return Aboard;
            if (Inside(x,y,174,188,138,45)) return Tavern;
            if (Inside(x,y,732,751,122,43)) return ResetFigure;
            if(!hiring && PageStart>0 && Inside(x,y,43,641,68,47)) return PreviousPage;
            if(!hiring && PageEnd<List.Count && Inside(x,y,244,641,68,47)) return NextPage;
            for(int i=PageStart;i<PageEnd;i++)
                if (Inside(x,y,43,247+(i-PageStart)*Stride,269,Stride-5)) return Row+i;
            if (hiring)
            {
                if (Inside(x,y,43,713,269,51)) return NewFaces;
                if (Inside(x,y,954,697,350,62) && Hands.Roster.Count<Hands.Limit) return Hire;
            }
            else
            {
                for(int i=0;i<3;i++)
                    if (Inside(x,y,954,390+78*i,350,65)) return Job+i;
                if (Inside(x,y,954,697,350,62) && Focus.Eligible) return Promote;
                if (!Focus.NeedsUnloading && Inside(x,y,43,713,269,51)) return Release;
            }
            return -1;
        }

        void CrewClick(int id)
        {
            bool authorized=confirm;
            confirm=false;
            var old=Focus;
            if (id==ShipTab || id==CrewTab) ManagingCrew=id==CrewTab;
            else if (id==Aboard || id==Tavern) hiring=id==Tavern;
            else if(id==PreviousPage) selectedHand=PageStart-5;
            else if(id==NextPage) selectedHand=PageEnd;
            else if (id==Release && !authorized) confirm=true;
            else if (id==Hire || id==NewFaces || id==Promote || id==Release || id>=Job)
            {
                if(id==Hire) pendingHire=old.Id;
                var action=id switch {
                    Hire=>CrewAction.Hire, NewFaces=>CrewAction.Refresh, Promote=>CrewAction.Promote,
                    Release=>CrewAction.Release, Job=>CrewAction.Repair, Job+1=>CrewAction.Fire, _=>CrewAction.StandBy
                };
                if(request==null) Hands.Apply(action,old.Id);
                else request(action,old.Id);
                if(!Shared) Reconcile(true);
            }
            else if (id>=Row)
            {
                if (hiring) candidate=id-Row;
                else selectedHand=id-Row;
            }
            if (id==ResetFigure || old!=Focus) figure.Reset(false);
        }

        static void Cut(Chart c,int x,int y,int w,int h,int r,int color) =>
            c.Shape(color,x+r,y,x+w-r,y,x+w,y+r,x+w,y+h-r,x+w-r,y+h,x+r,y+h,x,y+h-r,x,y+r);

        static void Scroll(Chart c,int x,int y,int w,int h)
        {
            Cut(c,x+3,y+7,w,h,14,0x95592E);
            Cut(c,x,y,w,h,14,0xB87938);
            Cut(c,x+2,y+2,w-4,h-4,13,0xFFE29D);
            Cut(c,x+6,y+6,w-12,h-12,11,0xCA9349);
            Cut(c,x+7,y+7,w-14,h-14,10,Paper);
            for(int i=0;i<4;i++)
            {
                int dx=x+(i%2==0 ? 13 : w-13), dy=y+(i<2 ? 13 : h-13);
                c.Disc(dx,dy,5,0x995726); c.Disc(dx,dy-1,4,0xF1AB38); c.Disc(dx-1,dy-2,2,0xFFF1AC);
            }
        }

        void ButtonFace(Chart c,int id,int x,int y,int w,int h,string text,
            bool enabled=true,bool selected=false,bool action=false,int size=18)
        {
            bool over=hover==id && enabled;
            int face=!enabled ? 0xEADBB8 : action ? (over?0xFF7941:0xD94C24) :
                selected ? (over?0x0D918C:0x057875) : over ? 0xFFE197 : 0xFFEEC3;
            int border=!enabled ? 0xC9B990 : action ? 0x9A3F21 : selected ? 0x165655 : 0xB67C38;
            Cut(c,x,y+3,w,h-1,8,border);
            Cut(c,x,y,w,h,8,border);
            Cut(c,x+1,y+1,w-2,h-2,7,face);
            c.Box(x+8,y+2,w-16,2,action ? 0xFFAD61 : selected ? 0x5ADAC1 : 0xFFFFE0);
            c.Text(x+w/2,y+h/2,size,text,!enabled ? 0x786548 : action||selected ? 0xFFFCE9 : Ink,true,true);
        }

        static void Bar(Chart c,int x,int y,int width,int height,double fraction,int tint)
        {
            c.Box(x,y,width,height,0xDCC79B);
            int filled=(int)Math.Round(width*Math.Max(0,Math.Min(1,fraction)));
            if(filled>0) c.Box(x,y,filled,height,tint);
        }

        static Part Badge(Duty d) => d==Duty.Sailor ? Part.Merchant : d==Duty.Gunner ? Part.Light :
            d==Duty.Shipwright ? Part.Workshop : Part.Infirmary;
        static int TintFor(Duty d) => d==Duty.Sailor ? 0x097C9F : d==Duty.Gunner ? 0xC54527 :
            d==Duty.Shipwright ? 0xA66018 : 0x078466;

        void DrawCrew(Chart c)
        {
            c.Text(824,35,13,"FIRST MATE",Gold,true);
            c.Text(824,60,20,Hands.Mate?.Name ?? "Unassigned",Ink,true,false,true);
            c.Text(1132,35,13,"CREW BERTHS",Gold,true);
            c.Text(1132,60,17,Hands.Roster.Count+" / "+Hands.Limit+"    •    "+Hands.Reserve+" reserve",Ink,true);
            Scroll(c,22,116,311,670);
            c.Text(178,153,27,hiring ? "At the tavern" : "Ship’s roster",Ink,true,true,true);
            ButtonFace(c,Aboard,43,188,126,45,"Aboard  "+Hands.Roster.Count,Hands.Roster.Count>0,!hiring,false,16);
            ButtonFace(c,Tavern,174,188,138,45,"Hire crew",true,hiring,false,16);
            for(int i=PageStart;i<PageEnd;i++)
            {
                var h=List[i];
                int y=247+(i-PageStart)*Stride, tone=TintFor(h.Specialty);
                bool selected=i==Index;
                if(selected || hover==Row+i)
                {
                    Cut(c,43,y,269,Stride-5,8,selected ? 0xD59B33 : 0xEFCC77);
                    Cut(c,45,y+2,265,Stride-9,7,selected ? 0xFFDE81 : 0xFFF0BA);
                }
                else if (i>0) c.Box(54,y-3,245,1,Edge);
                c.Shape(tone,54,y+8,96,y+8,96,y+63,75,y+54,54,y+63);
                c.Box(54,y+8,42,3,0xFCB947);
                SloopArt.Icon(c,Badge(h.Specialty),75,y+32,0xFFFBDF);
                c.Text(107,y+23,20,h.Name,Ink,true,false,true);
                c.Text(107,y+48,16,hiring ? Skill(h.Specialty)+"   Lv "+h.Level(h.Specialty) :
                    (h.IsMate?"Mate / ":"")+OrderName(h.Order),tone,true);
                if (hiring) c.Text(107,y+79,16,h.Trait.Name,Muted);
                else Bar(c,109,y+62,170,4,h.Trust/100,Mint);
                if(selected) c.Shape(0xAC5420,293,y+22,302,y+29,293,y+36);
            }
            if(!hiring && List.Count>5)
            {
                ButtonFace(c,PreviousPage,43,641,68,43,"‹",PageStart>0);
                ButtonFace(c,NextPage,244,641,68,43,"›",PageEnd<List.Count);
                c.Text(178,663,16,(PageStart+1)+" – "+PageEnd+" / "+List.Count,Ink,true,true);
            }
            else if(!hiring && List.Count<Hands.Limit)
            {
                int free=Hands.Limit-List.Count;
                c.Text(177,275+List.Count*Stride,16,free+(free==1?" open berth":" open berths"),Muted,false,true);
            }
            ButtonFace(c,hiring?NewFaces:Release,43,713,269,51,
                hiring?"Meet new recruits":Focus.NeedsUnloading?"Empty inventory first":confirm?"Confirm dismissal":"Dismiss "+Focus.Name,
                hiring || !Focus.NeedsUnloading,false,confirm,17);
            if (figure.Zoom<1.06f)
            {
                c.Shape(0xB66B36,484,700,544,681,699,681,790,698,743,712,553,719);
                c.Shape(0x94512C,516,708,582,698,706,700,737,707,683,719,536,715);
            }
            c.Vessel(this);
            c.Text(566,771,20,Skill(Focus.Specialty),Ink,true,true,true);
            ButtonFace(c,ResetFigure,732,751,122,43,"Reset",true,false,false,16);
            DrawRecord(c,Focus);
        }

        void DrawRecord(Chart c,Hand h)
        {
            Scroll(c,927,116,405,670);
            int tone=TintFor(h.Specialty);
            c.Text(955,153,15,h.IsMate ? "FIRST MATE" : hiring ? "AVAILABLE TO HIRE" : "ABOARD",Gold,true);
            c.Text(953,195,35,h.Name,Ink,true,false,true);
            c.Text(956,232,18,Skill(h.Specialty)+"    /    +60% specialty XP",tone,true);
            c.Box(955,254,348,1,Edge);
            c.Text(956,280,21,h.Trait.Name,Ink,true,false,true);
            c.Text(956,306,17,h.Trait.Effect,Muted);
            c.Box(955,327,348,1,Edge);
            c.Text(956,360,16,hiring ? "SKILLS" : "ASSIGN A DUTY",Gold,true);
            if (hiring)
            {
                c.Text(1255,360,14,"LEVEL",Muted,true,true);
                for(int i=0;i<4;i++)
                {
                    Duty role=(Duty)i;
                    int y=390+55*i;
                    SloopArt.Icon(c,Badge(role),977,y+24,TintFor(role));
                    c.Text(1005,y+23,17,Skill(role),h.Specialty==role?tone:Ink,true);
                    for(int j=0;j<Hand.MaxLevel;j++)
                        c.Box(1118+j*12,y+16,9,17,j<h.Level(role)?TintFor(role):0xDFCAA2);
                    c.Text(1268,y+24,20,h.Level(role).ToString(),Ink,true,true);
                }
                bool room=Hands.Roster.Count<Hands.Limit;
                ButtonFace(c,Hire,954,697,350,62,room?"Hire "+h.Name:"All berths filled",room,false,true,21);
            }
            else
            {
                for(int i=0;i<3;i++)
                {
                    var role=i==0 ? Duty.Shipwright : i==1 ? Duty.Gunner : Duty.Auto;
                    var skill=role==Duty.Auto ? "" : "    Lv "+h.Effective(role);
                    ButtonFace(c,Job+i,954,390+i*78,350,65,OrderName(role)+skill,true,h.Order==role);
                }
                c.Text(1129,637,16,h.Order==Duty.Shipwright ? "Patch leaks and bail water" :
                    h.Order==Duty.Gunner ? "Fire at brigs in range" : h.Specialty==Duty.Surgeon ? "Treat fallen crew" : "Off duty",Muted,false,true);
                c.Text(956,680,14,"Trust   "+(int)h.Trust+" / 100",Ink,true);
                Bar(c,1084,676,217,8,h.Trust/100,Mint);
                c.Box(1084+217*Hand.MateTrust/100,673,2,14,Gold);
                string label=h.IsMate ? "Step down as First Mate" : !h.Eligible ? "First Mate at 60 trust" :
                    Hands.Mate==null ? "Promote to First Mate" : "Replace "+Hands.Mate.Name+" as First Mate";
                ButtonFace(c,Promote,954,697,350,62,label,h.Eligible,false,h.Eligible&&!h.IsMate,17);
            }
        }
    }
}
