using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        // The original gun strakes stay in place. These outer mouldings sit
        // on the solid wood beside each opening, clear of the lids and tackle.
        void PortSurrounds(DeckJoinery plan)
        {
            var pirate=plan.Pirate;
            var navy=plan.Naval;
            if(pirate!=null && tier==1) return;
            bool spanish=fleet=='S';
            float waist=pirate!=null || spanish && tier<=4 ? 0 : tier>=8 ? 4.88f : 2.44f;
            float quarter=float.NegativeInfinity,fore=float.PositiveInfinity;
            foreach(var edge in plan.Edges)
            {
                if(edge.step || edge.centreGap>0) continue;
                if(edge.sign>0) quarter=edge.z;
                else fore=edge.z;
            }

            // Recover the section at each height from the waist samples.
            // The upper limit on tumblehome and the slope per metre follow
            // BritishFleet47/Fleet.py and ArmadaFleet/Ship.py.
            float slope=spanish ? tier switch {5=>.021f,6=>.021f,7=>.022f,8=>.019f,9=>.017f,_=>.020f}
                : tier switch {5=>.019f,6=>.020f,7=>.021f,8=>.017f,_=>.016f};
            Vector3 Skin(int side,float z,float y,float depth)
            {
                float w;
                if(pirate!=null) w=pirate.HalfWidth(z,y);
                else
                {
                    var d=navy.waist;
                    float f=Mathf.InverseLerp(d.start,d.end,z)*(d.width.Length-1);
                    int i=Mathf.Min((int)f,d.width.Length-2);
                    float rail=Mathf.Lerp(d.width[i],d.width[i+1],f-i);
                    w=rail*Mathf.Max(spanish ? .858f : .872f,1-(waist+y)*slope)/(1-waist*slope);
                }
                return new Vector3(side*(w+depth),y,z);
            }

            // Follow the sheer along the full sill. The lower arris casts a
            // shadow across the wale, while the upper land ends below the bore.
            void Sill(int side,float start,float end,float top)
            {
                uint uv=Surface(Oak,Z);
                for(int j=0;j<=4;j++)
                {
                    float z=Mathf.Lerp(start,end,j*.25f);
                    int row=vertices.Count;
                    Point(Skin(side,z,top-.074f,-.028f),Walnut,uv);
                    Point(Skin(side,z,top-.074f,.127f),Walnut,uv);
                    Point(Skin(side,z,top-.054f,.154f),Oak,uv);
                    Point(Skin(side,z,top-.016f,.154f),Honey,uv);
                    Point(Skin(side,z,top,.138f),Honey,uv);
                    Point(Skin(side,z,top,-.028f),Oak,uv);
                    if(j==0) Cap(row,6);
                    else Strip(row-6,6);
                }
                Cap(vertices.Count-6,6);
            }

            void Port(int side,float z,float floor,float scale)
            {
                bool raised=navy!=null && floor>0;
                bool covered=floor<0 || floor==0 && (z<quarter || z>fore);
                bool lowest=floor<0 && Mathf.Abs(floor+waist)<.01f;
                float sill=floor+(pirate!=null ? .244f : lowest ? .307f : .286f);
                float openHeight=pirate!=null ? tier<=3 ? 1.114f : tier==7 ? 1.24f : 1.326f
                    : tier<=3 ? 1.16f : spanish ? 1.26f : 1.22f;
                // Keep the original round gilt surrounds on the high naval
                // batteries. The Sea Viper's sweeps need the narrower cheeks.
                bool sweeps=pirate!=null && tier==8 && floor==0;
                // At full traverse the big lower-deck guns sweep past the
                // original upright. Allow .65 m per unit of barrel scale,
                // including the muzzle swell, plus a little clearance.
                float inside=pirate!=null ? .760f : Mathf.Max(raised ? .764f : .744f,.65f*scale+.006f);
                float outside=sweeps ? .792f : pirate!=null ? .883f : inside+.116f;
                if(!raised) Sill(side,z-outside,z+outside,sill-.002f);
                for(int hand=-1;hand<=1;hand+=2)
                {
                    float mid=z+hand*(inside+outside)*.5f;
                    bool tall=covered && (floor<0 || mid<quarter || mid>fore);
                    float top=floor+(raised ? 1.36f : tall ? (pirate!=null ? 1.54f : 1.475f) : openHeight-.045f);
                    float foot=raised ? sill+.022f : sill-.003f;
                    uint uv=Surface(Oak,Y);
                    // A bevelled reveal, raised face and a second narrow
                    // step on the outer shoulder. Both ends follow the rake.
                    void Jamb(float y)
                    {
                        Vector3 At(float t,float depth)=>Skin(side,z+hand*Mathf.Lerp(inside,outside,t),y,depth);
                        Point(At(0,-.027f),Walnut,uv);
                        Point(At(0,.094f),Walnut,uv);
                        Point(At(.14f,.116f),Honey,uv);
                        Point(At(.75f,.116f),Oak,uv);
                        Point(At(.88f,.098f),Walnut,uv);
                        Point(At(1,.086f),Honey,uv);
                        Point(At(1,-.027f),Oak,uv);
                    }
                    int first=vertices.Count;
                    Jamb(foot); Jamb(top);
                    Cap(first,7); Cap(first+7,7); Strip(first,7);
                    if(sweeps) continue;
                    for(int j=0;j<2;j++)
                    {
                        float y=j==0 ? foot+.089f : top-.084f;
                        var pin=Skin(side,mid,y,.102f);
                        Round(pin,pin+X*(side*.028f),.021f,.015f,raised ? Brass : Iron,6);
                    }
                }
            }

            if(pirate!=null)
            {
                foreach(var gun in pirate.cannons) Port(gun.x<0 ? -1 : 1,gun.z,gun.y,1);
            }
            else foreach(var gun in navy.guns)
            {
                if(gun.bow)
                {
                    // The galliot's two chase guns fire over a low curved
                    // breastwork. There is no upright at the muzzle.
                    Sill(gun.side,navy.length*.381f,navy.length*.475f,.262f);
                    continue;
                }
                float floor=Mathf.Round((gun.at.y-.79f*gun.scale)/2.44f)*2.44f;
                Port(gun.side,gun.at.z,floor,gun.scale);
            }
        }
    }
}
