using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Run while each ship is fitted in the existing -dockTest -storesTest sweep.
        static void CheckCabin(string key, Transform root, System.Action<string,Vector3,Vector3> photo)
        {
            int tier=key[1]-'0';
            if(tier<3 || key=="B3") return;
            var room=DeckJoinery.Get(key).Room;
            Verify(room!=null && room.Half>room.Door && room.Front>room.Back,"cabin layout "+key);
            bool pirate=key[0]=='P';
            var walk=pirate ? new PirateWalk(PirateHull.At(tier),room.Floor) : null;
            var plan=pirate ? null : WarshipPlan.Get(tier+(key[0]=='S' ? 10 : 0));

            Vector3 At(float x,float z)=>new(x,room.Floor,z);
            bool Clear(Vector3 p)=>pirate ? walk.ClearOnLevel(p.x,p.z,p.y) :
                plan.Floor(p,out float y) && Mathf.Abs(y-p.y)<.01f;
            float wall=(room.Half+room.Door)*.5f;
            Verify(!Clear(At(-wall,room.Front)) && !Clear(At(wall,room.Front)),key+" solid cabin walls");
            Verify(!Clear(room.Desk),key+" solid chart table");

            if(room.Seat!=default) Verify(!Clear(room.Seat),key+" solid chair");
            if(room.CanSleep) Verify(!Clear(room.Berth),key+" solid berth");

            // On the S3 the last step opens straight into the room. Stop at
            // the normal prize pickup position, short of the rack itself.
            float outside=room.Front+.85f, inside=(room.Front+room.Back)*.5f;
            var eye=At(-.36f,room.Front+1.95f)+Vector3.up*EyeHeight;
            if(key=="S3")
            {
                var hold=new PrizeHold(tier,plan);
                outside=hold.Foot;
                inside=hold.Landing.z;
                eye=hold.At(hold.Foot+1.22f)+Vector3.up*EyeHeight;
            }
            else if(pirate && tier<=4)
                eye=At(-.43f,room.Front+1.19f)+Vector3.up*EyeHeight;
            else if(!pirate && tier<=6)
                eye=At(.21f,room.Front+1.33f)+Vector3.up*EyeHeight;

            var feet=At(0,outside);
            Verify(outside>room.Front && inside<room.Front && Clear(feet),key+" cabin approach");
            void WalkTo(float z)
            {
                const float dt=.02f;
                float start=feet.z;
                int ticks=Mathf.CeilToInt(Mathf.Abs(z-start)/(DeckLayout.Speed*dt));
                var stride=Vector3.forward*((z-start)/(ticks*DeckLayout.Speed*dt));
                for(int i=1;i<=ticks;i++)
                {
                    var target=At(0,Mathf.Lerp(start,z,(float)i/ticks));
                    if(pirate) walk.Step(ref feet,stride,0,dt,default);
                    else
                    {
                        feet.z=target.z;
                        Verify(plan.Floor(feet,out float height),$"{key} cabin floor at {feet:F2}");
                        feet.y=height;
                    }
                    Verify((feet-target).sqrMagnitude<.0001f,$"{key} cabin passage {feet:F2} to {target:F2}");
                }
            }
            WalkTo(inside);
            WalkTo(outside);
            Debug.Log($"PG-Test {key} cabin entry, return, walls and table passed");

            Vector3 Here(Vector3 p)=>pirate ? p : root.TransformPoint(p);
            photo(key+"-Door",Here(eye),Here(At(0,room.Front)+Vector3.up*1.23f));
            var corner=At(-Mathf.Sign(room.Desk.x)*room.Door*.55f,room.Front-.34f);
            photo(key+"-Cabin",Here(corner+Vector3.up*EyeHeight),Here(room.Desk+Vector3.up*1.02f));
            if(room.CanSleep)
                photo(key+"-Berth",Here(At(-room.Door*.52f,room.Front-.25f)+Vector3.up*EyeHeight),
                    Here(room.Berth+Vector3.up*1.01f));
        }
    }
}
