using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Keep these on the ordinary dock inspection route. The hull, crew,
        // rig and portable equipment stay visible at their actual stations.
        void BelowPhotos(string key,Transform root,System.Action<string,Vector3,Vector3> photo)
        {
            float field=eyes.fieldOfView;
            int tier=key[1]-'0';
            bool pirate=key[0]=='P';
            var plan=DeckJoinery.Get(key);
            Vector3 Here(Vector3 v)=>pirate ? v : root.TransformPoint(v);
            void Look(string label,Vector3 from,Vector3 at)=>photo(key+"-"+label,Here(from),Here(at));
            try
            {
                eyes.fieldOfView=62;
                switch(key)
                {
                    case "P1":
                        Look("Below",new(0,-.75f,-5.75f),new(.05f,-1.1f,.3f));
                        Look("Hammock",new(-.56f,-.76f,.56f),new(1.95f,-1.02f,1.90f)); return;
                    case "B1":
                        Look("Below",new(.68f,-.67f,-5.18f),new(0,-.97f,-3.3f));
                        Look("Hammock",new(.31f,-.74f,-4.56f),new(-1.38f,-.69f,-5.72f)); return;
                    case "B2":
                        Look("Below",new(1.2f,-.74f,-6.67f),new(-.25f,-1.05f,-3.6f));
                        Look("Hammock",new(.33f,-.79f,-7.93f),new(-1.78f,-.76f,-7.16f)); return;
                    case "B3":
                        Look("Below",new(-.78f,-.77f,-8.66f),new(1.75f,-1.04f,-3.18f));
                        Look("Hammock",new(1.26f,-.86f,-1.22f),new(2.76f,-.92f,-.48f)); return;
                    case "S1":
                        Look("Below",new(-.16f,1.68f,-3.46f),new(1.28f,.51f,1.0f));
                        Look("Sweeps",new(.34f,1.37f,1.86f),new(1.92f,.65f,2.62f)); return;
                }
                float y=(plan.Lowest?.y ?? PirateWalk.Hold)+1.58f;
                var (a,b)=plan.Hammocks[0];
                var target=(a+b)*.5f-Vector3.up*.6f;
                Look("Hammock",new(Mathf.Min(.24f,target.x+2.27f),y,target.z-1.51f),target);
                if(pirate)
                {
                    var h=plan.Pirate;
                    float start=tier==2 ? -.81f : tier<6 ? 2.02f : .029f*h.length+3.59f;
                    if(tier>=6)
                        Look("Below",new(-1.62f,y,start-.23f),new(-2.38f,y-.17f,start-7.47f));
                    else
                        Look("Below",new(.89f,y,start+.31f),new(1.73f,y-.17f,start-4.81f));
                    Look("Racks",h.PortShelf+new Vector3(Mathf.Min(-h.PortShelf.x-.16f,2.65f),1.45f,-1.61f),
                        h.PortShelf+Vector3.up*.91f);
                    for(int i=0;i<h.rooms.Length;i++)
                    {
                        var p=h.rooms[i];
                        var view=p+Vector3.up*1.39f-Vector3.right*Mathf.Sign(p.x)*Mathf.Min(2.08f,Mathf.Abs(p.x)-.41f);
                        Look("Bay"+(i+1),view+Vector3.forward*.24f,p+Vector3.up*.94f);
                    }
                    Look("Mess",new(.73f,y,h.length*.355f-2.12f),new(0,-1.38f,h.length*.355f-.35f));
                }
                else
                {
                    Look("Below",new(-1.31f,y,4.45f),new(-1.89f,y-.07f,-3.44f));
                    Look("Mess",new(.66f,y,plan.Lowest.end-2.44f),new(0,y-.32f,plan.Lowest.end-.35f));
                    foreach(var d in plan.Naval.decks)
                        if(d.y<0 && d.id!=4)
                            Look(d.id==5 ? "Middle" : "Battery",new(1.28f,d.y+1.62f,-2.44f),
                                new(d.Rail(1)*.62f,d.y+1.27f,4.33f));
                }
            }
            finally {eyes.fieldOfView=field;}
        }
    }
}
