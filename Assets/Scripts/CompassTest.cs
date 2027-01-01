using System.Collections;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Measure the live red tip in ocean space even when viewed from another deck.
        void CheckWorldNeedle(Transform needle)
        {
            Verify(needle && needle.gameObject.activeInHierarchy,"visible compass needle");
            var tip=Sea.Rotation*needle.forward;
            Verify(tip.z>0 && Mathf.Abs(tip.x)<.001f,"world north on crew compass "+tip);
        }

        // -solo -compassTest. Change the sailor and ship independently, including
        // a straight look up or down and the wrap through zero degrees.
        IEnumerator CompassTest()
        {
            helmTest=freeTestCursor=true;
            yield return new WaitForSecondsRealtime(.5f);
            yield return MoveTestGear(Inventory.PackStart,0,Item.Compass,Time.realtimeSinceStartup+10);
            Equip(0);
            SetWalkFov(65);
            var end=new WaitForEndOfFrame();
            IEnumerator Look(float ship,float yaw,float tilt,Vector3 expected,string image=null)
            {
                sailing.Ship.Heading=ship;
                aligned=false;
                command.Yaw=yaw;
                pitch=tilt;
                yield return null;
                yield return end;
                Verify(HeldTool==Item.Compass && ToolView.PalmVisible && ToolView.Needle.gameObject.activeInHierarchy &&
                    !GripVisible && !LanternLit,"compass visible on its own");
                var tip=ToolView.Needle.localRotation*Vector3.forward;
                Verify(Vector3.Angle(tip,expected)<.15f,"north at "+ship+" + "+yaw+" got "+tip);
                if(image!=null) view.Capture(image,1920);
            }
            yield return Look(0,0,3,Vector3.forward,"North");
            yield return Look(0,90,3,Vector3.left,"East");
            yield return Look(0,180,3,Vector3.back,"South");
            yield return Look(0,270,3,Vector3.right,"West");
            yield return Look(90,0,-80,Vector3.left);
            yield return Look(90,180,80,Vector3.right);
            yield return Look(300,60,0,Vector3.forward);
            yield return Look(300,59,0,Quaternion.Euler(0,1,0)*Vector3.forward);
            var before=ToolView.Needle.localRotation;
            yield return Look(300,61,0,Quaternion.Euler(0,-1,0)*Vector3.forward);
            Verify(Mathf.Abs(Quaternion.Angle(before,ToolView.Needle.localRotation)-2)<.05f,"wrap north");
            Equip(1);
            yield return null;
            Verify(LanternLit && !ToolView.PalmVisible && !ToolView.Needle.gameObject.activeInHierarchy,"lantern replaces compass");
            Equip(0);
            yield return null;
            Verify(HeldTool==Item.Compass && ToolView.PalmVisible && !LanternLit,"compass returns");
            Equip(0);
            yield return null;
            Verify(HeldTool==Item.Empty && !ToolView.PalmVisible && !ToolView.Needle.gameObject.activeInHierarchy,"compass stowed");
            Debug.Log("Compass test passed");
            Application.Quit();
        }
    }
}
