using System.Collections;
using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Use normal inputs on one client. The second client must see the
        // same four contacts without drawing a weapon or firing any rounds.
        IEnumerator ImpactStudy()
        {
            var guns=GetComponent<GunView>();
            var shooter=crew[1];
            var keys=new[]{Inventory.Pistol,Inventory.Rifle,Inventory.BaseKeys,Inventory.BaseKeys+1};
            Transform first=null;
            yield return new WaitForSeconds(1);
            for(int j=0;j<keys.Length;j++)
            {
                float along=-1.9f;
                Vector3 Aim(float offset=0)
                {
                    var source=shooter.Pose.Eye;
                    if(j==3)
                    {
                        var frame=AuthorityFrame;
                        var pose=Range.Brigs[0].At(frame.Time);
                        var side=pose.position+pose.rotation*new Vector3(3.1f,-.18f+offset,along);
                        return (frame.ToDeck(side)-source).normalized;
                    }
                    if(j==2)return (Battery.Centre(0)-source).normalized;
                    return Quaternion.Euler(60,j==0 ? 12 : 32,0)*Vector3.forward;
                }
                var angles=Quaternion.LookRotation(Aim()).eulerAngles;
                pitch=Mathf.DeltaAngle(0,angles.x);
                command.Yaw=angles.y;
                if(LocalId==1)
                {
                    Equip(keys[j]);
                    testSight=true;
                    yield return new WaitForSeconds(.78f);
                    if(j==3)
                    {
                        // Leave room for pistol spread, drop and roll at the moored brig.
                        // Sample the exposed planks before firing the one live round.
                        bool Wood(float offset)
                        {
                            var contact=Range.TraceFirearm(shooter.Pose.Eye,Aim(offset),AuthorityFrame,Battery);
                            return contact.Ship==0 && contact.Store==0 && contact.Surface==PistolSurface.Wood;
                        }
                        bool ClearShot()
                        {
                            for(int lane=0;lane<5;lane++)
                            {
                                along=-1.9f+lane*.6f;
                                if(Wood(0) && Wood(-.4f) && Wood(.4f)) return true;
                            }
                            return false;
                        }
                        float deadline=Time.realtimeSinceStartup+4;
                        while(!ClearShot())
                        {
                            Verify(Time.realtimeSinceStartup<deadline,"exposed timber on the rolling brig");
                            yield return null;
                        }
                    }
                    eyes.transform.forward=Aim();
                    RequestFirearm(FirearmAction.Fire);
                    testSight=false;
                }
                float until=Time.realtimeSinceStartup+9;
                while(guns.ImpactCount<=j && Time.realtimeSinceStartup<until)yield return null;
                Verify(guns.ImpactCount==j+1,$"mark {j} placed once after shot {shooter.Shots}, {shooter.LastHit}");
                var hit=guns.LatestImpact;
                var stamp=guns.LatestStamp;
                Debug.Log($"PG-Test mark {j} {shooter.LastHit} ship {hit.Ship} barrel {hit.Barrel} at {hit.Point:F4}");
                Verify(hit.Ship==(j==3 ? 0 : -1) && hit.Barrel==(j==2 ? 0 : -1),"struck object "+j);
                Verify(shooter.LastHit==(j==2 ? PistolSurface.Metal : PistolSurface.Wood),"struck material "+j);
                if(j==0)first=stamp;
                yield return new WaitForSeconds(2.3f);
                yield return new WaitForEndOfFrame();
                Verify(first && first.GetComponent<MeshRenderer>().enabled &&
                    stamp.GetComponent<MeshRenderer>().enabled,"persistent impact after weapon swap");
                Verify(Vector3.Distance(stamp.localPosition,hit.Point)<.001f &&
                    Vector3.Dot(stamp.localRotation*Vector3.forward,hit.Normal)>.99f,"surface alignment");
                if(j<2)Verify(Vector3.Distance(stamp.position,hit.Point)<.001f,"mark on the struck deck plank");
                if(j==3)
                {
                    var pose=Range.Brigs[0].At(Sea.Time);
                    var expected=Sea.ToDeck(pose.position+pose.rotation*hit.Point);
                    Verify(Vector3.Distance(stamp.position,expected)<.04f,"mark follows moving brig");
                }
                if(j==1)
                {
                    command.Yaw=21;
                    pitch=62;
                    yield return new WaitForSeconds(1.5f);
                    yield return new WaitForEndOfFrame();
                }
                view.Capture("Impact"+j,1920);
                if(j>0)
                {
                    // Inspect the actual rendered patch after the ordinary player view.
                    var focus=j==1 ? (first.position+stamp.position)*.5f : stamp.position;
                    var forward=j==1 ? Vector3.down : -stamp.forward;
                    var sky=Mathf.Abs(forward.y)>.9f ? Vector3.forward : Vector3.up;
                    var camera=eyes.transform;
                    var old=new UnityEngine.Pose(camera.position,camera.rotation);
                    camera.SetPositionAndRotation(focus-forward*(j==1 ? .82f : .59f),
                        Quaternion.LookRotation(forward,sky));
                    guns.HideSightForCapture();
                    view.Capture("Detail"+j);
                    guns.RestoreSight();
                    camera.SetPositionAndRotation(old.position,old.rotation);
                }
            }
            if(solo)
            {
                // Use the same cover query to isolate a canvas roll. A broken
                // roll must not leave a floating decal or stain the next object.
                var frame=AuthorityFrame;
                var roll=Range.TraceFirearm(new Vector3(-1.5f,.17f,-1.55f),Vector3.left,frame,Battery,1);
                Verify(roll.Surface==PistolSurface.Cloth && roll.Store!=0,"canvas receiver");
                guns.MarkImpact(ImpactAnchor.At(roll,frame,Range,Battery,PirateTier),roll.Surface,false);
                yield return new WaitForSeconds(.2f);
                yield return new WaitForEndOfFrame();
                var cloth=guns.LatestStamp.GetComponent<MeshRenderer>();
                Verify(cloth.enabled,"cloth impact visible");
                eyes.transform.SetPositionAndRotation(roll.Point+roll.Normal*.42f,Quaternion.LookRotation(-roll.Normal));
                guns.HideSightForCapture();
                view.Capture("Canvas");
                var saved=Range.JackalHull.BrokenStores;
                Range.JackalHull.BrokenStores|=roll.Store;
                yield return null;
                yield return new WaitForEndOfFrame();
                Verify(!cloth.enabled && first.GetComponent<MeshRenderer>().enabled,"only destroyed cover loses its marks");
                Range.JackalHull.BrokenStores=saved;
                guns.RestoreSight();
            }
            Debug.Log($"PG-Test impact study passed for {LocalId}, pistol and musket, gun and moving brig");
            Application.Quit();
        }
    }
}
