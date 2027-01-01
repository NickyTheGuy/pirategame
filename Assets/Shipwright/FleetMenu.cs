using System.Globalization;

namespace PirateGame.Shipwright
{
    public sealed partial class UpgradeMenu
    {
        const int FleetTab=500, FirstCard=501;
        readonly DeckSession session;
        bool CanChoose => session!=null && session.IsCaptain;
        bool Away => CanChoose && !Shared && !session.OnJackal;
        internal bool ManagingShips { get; private set; }
        internal static int CardLeft(int i) => 26+i%3*440;
        internal static int CardTop(int i) => 166+i/3*211;

        int FleetHit(float x,float y)
        {
            for(int i=0;i<9;i++)
                if(i+1!=session.PirateTier && Inside(x,y,CardLeft(i),CardTop(i),428,198))
                    return FirstCard+i;
            return -1;
        }

        void DrawFleet(Chart c)
        {
            var current=PirateHull.At(session.PirateTier);
            c.Text(788,46,16,"NOW ABOARD",Gold,true);
            c.Text(922,45,25,current.title,Ink,true,false,true);
            c.Box(0,94,Width,Height-94,Paper);
            c.Text(28,129,32,"Pirate ships",Ink,true,false,true);
            string warning=Shared ? session.socialError : null;
            c.Text(268,131,18,string.IsNullOrEmpty(warning) ?
                "Choose a ship to board it here, on your current heading." : warning,Muted);
            c.Text(942,131,16,"Hires travel with you. Extras stay in reserve.",Gold,true);
            for(int i=0;i<9;i++)
            {
                var ship=PirateHull.At(i+1);
                bool aboard=i+1==session.PirateTier, hot=hover==FirstCard+i;
                int x=CardLeft(i),y=CardTop(i),left=x+200;
                Frame(c,x,y,428,198,aboard ? Active : hot ? 0xFFF0BB : Panel,
                    aboard ? Mint : hot ? Gold : Edge,aboard || hot ? 3 : 2);
                c.Box(left,y+18,44,25,aboard ? Mint : Ink);
                c.Text(left+22,y+30,16,"T"+ship.tier,Paper,true,true);
                c.Text(left+53,y+31,15,ship.guns+" guns   /   "+ship.hires+" hires",Gold,true);
                c.Text(left,y+59,25,ship.title,Ink,true,false,true);
                c.Text(left,y+83,16,ship.kind,Muted);
                c.Line(left,y+100,x+407,y+100,1,Edge);
                c.Text(left,y+117,15,ship.length.ToString("0.#",CultureInfo.InvariantCulture)+" m / "+
                    ship.speed.ToString("0.#",CultureInfo.InvariantCulture)+" m/s",Ink,true);
                c.Line(left+131,y+109,left+131,y+125,1,Edge);
                c.Text(left+173,y+117,15,(PrizeCargo.Shelves+2*i)+" crates",Ink,true,true);
                c.Text(left,y+140,15,i==0 ? "Boarding starts at T2" : ship.Planks+" planks   /   "+2*ship.Planks+" carriers",Muted,true);
                c.Text(left,y+174,17,aboard ? "CURRENT SHIP" : "Board ship  ›",aboard ? Mint : Gold,true);
            }
        }
    }
}
