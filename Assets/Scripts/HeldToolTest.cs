using System.Collections;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        IEnumerator MoveTestGear(int from,int to,Item expected,float limit)
        {
            Verify(OpenInventory(false) && MoveItem(from,to),"assign "+expected);
            while(waitingMove && Time.realtimeSinceStartup<limit) yield return null;
            Verify(!waitingMove && Bag[to].Kind==expected,"server confirmed "+expected);
            CloseInventory();
        }

        // -heldToolTest on a dedicated server and two clients. The observer
        // acknowledges each rendered change with a small turn before the next swap.
        IEnumerator HeldToolTest()
        {
            helmTest=freeTestCursor=true;
            float limit=Time.realtimeSinceStartup+90;
            bool Joined() => Bag!=null && crew.ContainsKey(1) && crew.ContainsKey(2);
            while(!Joined() && Time.realtimeSinceStartup<limit) yield return null;
            Verify(Joined(),"both tool players on deck");
            bool owner=LocalId==1;
            var mate=crew[owner ? 2UL : 1UL];
            var rig=mate.Figure.Rig.Wardrobe;
            Verify(rig,"tool crew model loaded");
            const float facing=273;
            command.Yaw=owner ? 27 : facing;
            pitch=owner ? -4 : 16;
            SetWalkFov(owner ? 65 : 55);

            if(!owner)
            {
                // Stow the observer's resting musket to leave the frame clear.
                yield return MoveTestGear(Inventory.Rifle,FreePack,Item.Musket,limit);
            }

            var end=new WaitForEndOfFrame();
            var steps=new[]{Item.Lantern,Item.Empty,Item.Hammer,Item.Spyglass,Item.Hammer,Item.Empty,
                Item.Compass,Item.Hammer,Item.Compass,Item.Empty};
            for(int i=0;i<steps.Length;i++)
            {
                var item=steps[i];
                var tool=item==Item.Spyglass ? Item.Empty : item;
                bool first=i==System.Array.IndexOf(steps,item);
                if(owner)
                {
                    if(item==Item.Hammer && Bag[1].Kind==Item.Lantern)
                        yield return MoveTestGear(Inventory.HammerSlot,1,Item.Hammer,limit);
                    // A request to patch an intact deck must leave both hands in sync.
                    mendForTest=i==0;
                    if(item==Item.Compass && Bag[0].Kind==Item.Spyglass)
                        yield return MoveTestGear(Inventory.PackStart,0,Item.Compass,limit);
                    if(item==Item.Compass) command.Yaw=first ? 345 : 145;
                    Equip(item switch {
                        Item.Empty=>Equipped, Item.Hammer or Item.Lantern=>1, _=>0
                    });
                }

                bool Arrived() => owner ?
                    InHand==item && HeldTool==tool && LanternLit==(item==Item.Lantern) &&
                    (item==Item.Spyglass || Spyglass?.InFrame!=true) :
                    mate.Weapon.Tool==item && rig.HeldTool==tool && rig.LanternLit==(item==Item.Lantern) &&
                    rig.GlassVisible==(item==Item.Spyglass);
                do { yield return end; } while(!Arrived() && Time.realtimeSinceStartup<limit);
                Verify(Arrived(),"held tool pose "+item);
                if(item==Item.Compass && !owner) CheckWorldNeedle(rig.CompassNeedle);
                if(tool!=Item.Empty && first)
                {
                    yield return new WaitForSeconds(.45f);
                    yield return end;
                    Verify(Arrived() && !GripVisible,"clear view of "+item);
                    if(owner) Verify(ToolView.PalmVisible==(item==Item.Compass),"open hand only for compass");
                    if(item==Item.Compass && !owner) CheckWorldNeedle(rig.CompassNeedle);
                    view.Capture(item.ToString(),1920);
                    if(item==Item.Compass && !owner)
                    {
                        var dial=rig.CompassNeedle.parent;
                        var p=dial.position;
                        Verify(Vector3.Distance(rig.ShaftContact(true),p)<.003f,"right palm under the compass");
                        Shipwright.CrewPlaytest.Picture(view,"CompassGrip",p+.235f*dial.up-.055f*dial.forward,p,1920);
                        Shipwright.CrewPlaytest.Picture(view,"CompassSide",p-.32f*dial.right+.075f*dial.up,p,1920);
                        Shipwright.CrewPlaytest.Picture(view,"CompassArm",p+.85f*dial.right+.14f*dial.up+.22f*dial.forward,p-.22f*dial.forward,1920);
                    }
                }

                float heading=facing+i+1;
                if(owner)
                {
                    while(mate.Pose.Yaw!=heading && Time.realtimeSinceStartup<limit) yield return null;
                    Verify(mate.Pose.Yaw==heading,"crew saw "+item);
                }
                else command.Yaw=heading;
            }
            if(!owner) yield return new WaitForSecondsRealtime(1);
            Debug.Log("Network held tool test passed");
            Application.Quit();
        }
    }
}
