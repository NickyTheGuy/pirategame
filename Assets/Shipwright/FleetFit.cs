using System;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // A berth is a real socket in the fitted hull. No 32-bit masks on the large batteries.
    internal sealed class FleetFit
    {
        internal readonly PirateHull Hull;
        internal uint BrokenStores;
        internal MastState Masts;
        internal readonly Part[] Parts;
        internal readonly PatrolBrig.Sail[] Damage;
        internal readonly SailPlan Plan;
        readonly int[] groupSize=new int[2];
        internal const float EmergencyDrive=.1f;
        internal int Main => Hull.guns;
        internal int FirstRoom => Main+2;
        internal FleetFit(PirateHull hull)
        {
            Hull=hull;
            Plan=SailPlan.On(FleetWater.Player(hull.tier));
            Damage=new PatrolBrig.Sail[Plan.Count];
            for(int p=0;p<Plan.Count;p++) groupSize[Plan.Group(p)]++;
            Parts=new Part[FirstRoom+hull.rooms.Length];
            for(int i=0;i<Main;i++) Parts[i]=Part.Long;
            Parts[Main]=Parts[Main+1]=Part.Merchant;
            for(int i=0;i<hull.rooms.Length;i++) Parts[FirstRoom+i]=Enum.Parse<Part>(hull.defaults[i]);
        }

        internal Part Gun(int i) => Parts[i];
        internal Part Sail(int i) => Parts[Main+i];
        internal Part Room(int i) => Parts[FirstRoom+i];
        internal bool Has(Part p) => Array.IndexOf(Parts,p,FirstRoom)>=0;
        internal float Drive
        {
            get
            {
                float speed=0;
                bool installed=false;
                for(int i=0;i<2;i++)
                {
                    if(Sail(i)==Part.Empty) continue;
                    installed=true;
                    float canvas=0;
                    for(int p=0;p<Plan.Count;p++)
                        if(Plan.Group(p)==i) canvas+=Damage[p].Health*Masts.Power(Plan.Mast(p));
                    speed+=canvas*.005f/groupSize[i]*(1+(Refit.Info(Sail(i)).Speed-20)*.01f);
                }
                // Mending a small topsail must never slow the ship down.
                return installed ? Mathf.Max(EmergencyDrive,speed) : 0;
            }
        }
        internal float Handling
        {
            get
            {
                float turn=1;
                for(int i=0;i<2;i++)
                    if(Sail(i)!=Part.Empty) turn+=(Refit.Info(Sail(i)).Turn-5)*.005f;
                return turn;
            }
        }

        internal static string Deck(Vector3 p) => p.y<.01f ? "Weather deck" : p.z<0 ? "Quarterdeck" : "Forecastle";
        internal string Name(int index)
        {
            if(index>=FirstRoom) return "Bay "+(index-FirstRoom+1);
            if(index>=Main) return index==Main ? "Main canvas" : "Fore canvas";
            var p=Hull.cannons[index];
            int n=1;
            for(int j=0;j<index;j++)
                if(Deck(Hull.cannons[j])==Deck(p) && p.x*Hull.cannons[j].x>0) n++;
            return (p.x<0 ? "Port " : "Starboard ")+n;
        }
    }

    public sealed partial class UpgradeMenu
    {
        const int SocketId=600, ChoiceId=720;
        int socket;
        Part[] draft;
        FleetFit saved;
        internal bool Outfitting => Away && !ManagingShips && !ManagingCrew;
        string fitMessage;

        internal void ChangeShip()
        {
            saved=session.Outfit;
            draft=saved==null ? null : (Part[])saved.Parts.Clone();
            socket=0;
            fitMessage=null;
            Reconcile(true);
        }

        int Changes()
        {
            int count=0;
            for(int i=0;i<draft.Length;i++) if(draft[i]!=saved.Parts[i]) count++;
            return count;
        }

        // One shared layout for drawing and picking, with one numbered button per gun.
        int OutfitPanel(Chart c,float mx=-1,float my=-1)
        {
            int hit=-1;
            void Button(int id,int x,int y,int w,int h,string label,bool active=false,bool enabled=true,int font=16)
            {
                if(c!=null) ButtonFace(c,id,x,y,w,h,label,enabled,active,false,font);
                if(enabled && Inside(mx,my,x,y,w,h)) hit=id;
            }
            var hull=saved.Hull;
            int changes=Changes();
            if(c!=null)
            {
                c.Box(0,94,Width,Height-94,Paper);
                c.Text(784,47,17,changes==0 ? "Fitted" : changes+" pending",Muted,true);
                Frame(c,24,113,891,682,Panel,Edge,2);
                Frame(c,932,113,404,682,Panel,Edge,2);
                c.Text(48,151,31,hull.title,Ink,true,false,true);
                c.Text(526,152,17,hull.guns+" gun ports     /     "+hull.rooms.Length+" bays     /     T"+hull.tier,Gold,true);
                c.Line(46,183,891,183,2,Edge);
                c.Text(48,208,15,"CANNONS     •     STERN TO BOW",Gold,true);
                c.Text(400,208,15,"S   Swivel      L   Long gun      C   Carronade      –   Empty",Muted,true);
            }
            Button(Undo,996,21,121,48,"Revert",false,changes>0);
            Button(Commit,1133,21,192,48,"Apply refit",false,changes>0);
            int row=-1,n=0;
            string prior=null;
            for(int i=0;i<hull.guns;i++)
            {
                var gun=hull.cannons[i];
                string label=FleetFit.Deck(gun)+" "+(gun.x<0 ? "Port" : "Starboard");
                if(label!=prior)
                {
                    row++;
                    n=0;
                    prior=label;
                    c?.Text(48,259+57*row,15,FleetFit.Deck(gun),Ink,true);
                    c?.Text(170,259+57*row,15,gun.x<0 ? "Port" : "Starboard",Muted,true);
                }
                string type=draft[i] switch { Part.Light=>"S",Part.Long=>"L",Part.Heavy=>"C",_=>"–" };
                int pitch=Math.Min(59,627/Math.Max(1,CountInRow(i)));
                Button(SocketId+i,264+n*pitch,238+row*57,pitch-3,39,(n+1)+type,i==socket,true,14);
                n++;
            }
            if(c!=null)
            {
                if(row<5)
                {
                    int y=292+57*row;
                    c.Box(48,y,837,553-y,0xF7EACB);
                    c.Text(460,(y+531)/2,22,hull.kind,Ink,true,true,true);
                    c.Text(460,(y+595)/2,16,hull.length+" m     /     "+hull.beam+" m beam",Muted,false,true);
                }
                c.Line(46,576,891,576,2,Edge);
                c.Text(48,606,15,"SAILS",Gold,true);
                c.Text(48,694,15,"HOLD BAYS",Gold,true);
            }
            for(int i=0;i<2;i++)
            {
                int slot=saved.Main+i;
                Button(SocketId+slot,48+i*424,625,412,43,(i==0 ? "Main" : "Fore")+"   /   "+Short(draft[slot]),slot==socket);
            }
            for(int i=0;i<hull.rooms.Length;i++)
            {
                int slot=saved.FirstRoom+i;
                Button(SocketId+slot,48+141*i,716,134,50,(i+1)+"   "+Short(draft[slot]),slot==socket,true,14);
            }
            bool isGun=socket<saved.Main,isRoom=socket>=saved.FirstRoom;
            var slotKind=isGun ? Berth.PortAft : isRoom ? Berth.LowerDeck : Berth.Main;
            if(c!=null)
            {
                c.Text(957,148,15,isGun ? FleetFit.Deck(hull.cannons[socket]).ToUpperInvariant() :
                    isRoom ? "HOLD" : "RIGGING",Gold,true);
                c.Text(957,185,28,saved.Name(socket),Ink,true,false,true);
                c.Text(957,219,16,"Fitted    "+Short(saved.Parts[socket]),Muted,true);
            }
            int top=246;
            foreach(var part in Refit.Choices(slotKind))
            {
                var info=Refit.Info(part);
                int id=ChoiceId+(int)part;
                Button(id,957,top,354,38,info.Name,draft[socket]==part);
                string effect=part switch {
                    Part.Merchant=>"Standard speed and turning",
                    Part.Racing=>"+5% speed, −7.5% turn rate",
                    Part.Storm=>"−5% speed, +7.5% turn rate",
                    Part.Infirmary=>"25% faster treatment",
                    Part.Galley=>"25% faster crew movement",
                    _=>info.Benefit
                };
                c?.Text(1134,top+54,14,effect,Muted,false,true);
                top+=69;
            }
            Button(ChoiceId,957,top+4,354,40,"Remove",draft[socket]==Part.Empty);
            if(c!=null)
            {
                if(isGun)
                {
                    int[] damage=new int[2];
                    for(int i=0;i<saved.Main;i++)
                        if(draft[i]!=Part.Empty) damage[hull.cannons[i].x<0 ? 0 : 1]+=Refit.Info(draft[i]).Shot;
                    c.Text(958,565,15,"BROADSIDE DAMAGE",Gold,true);
                    c.Text(958,603,20,"Port  "+damage[0]+"     Starboard  "+damage[1],Ink,true);
                }
                if(isRoom) c.Text(1134,736,14,"Each room benefit applies once.",Muted,false,true);
                if(fitMessage!=null) c.Text(1134,766,15,fitMessage,Gold,true,true);
            }
            return hit;
        }

        int CountInRow(int i)
        {
            var guns=saved.Hull.cannons;
            int count=0;
            for(int j=0;j<guns.Length;j++)
                if(guns[j].x*guns[i].x>0 && FleetFit.Deck(guns[i])==FleetFit.Deck(guns[j])) count++;
            return count;
        }
        static string Short(Part part) => part switch {
            Part.Empty=>"Empty",Part.Hold=>"Cargo",Part.Magazine=>"Powder",Part.Pumps=>"Pumps",_=>Refit.Info(part).Name };
        void FitClick(int id)
        {
            fitMessage=null;
            if(id==Undo) Array.Copy(saved.Parts,draft,draft.Length);
            else if(id==Commit) fitMessage=session.InstallFleet(draft);
            else if(id>=ChoiceId) draft[socket]=(Part)(id-ChoiceId);
            else socket=id-SocketId;
        }
    }
}
