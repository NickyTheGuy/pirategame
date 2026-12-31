using System.Collections;
using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        void CheckBallFlight()
        {
            foreach(bool musket in new[]{false,true})
            {
                var ball=new FlintlockBall(Vector3.zero,Vector3.forward,Vector3.right*5,musket,100);
                Verify(ball.Velocity.z==(musket ? 450 : 350) && ball.Velocity.x==5,"relative launch speed");
                ball.Advance(.02f);
                Verify(ball.Position.z>6 && ball.Position.z<9 && ball.Velocity.y<0,"first sweep and gravity");
                float elapsed=.02f;
                while(ball.Remaining>0 && elapsed<1)
                {
                    ball.Advance(.02f);
                    elapsed+=.02f;
                }
                Verify(ball.Remaining==0 && Mathf.Abs(ball.Position.magnitude-100)<.01f &&
                    ball.Position.y<-.25f && ball.Velocity.z<(musket ? 300 : 210) &&
                    Mathf.Abs(elapsed-(musket ? .30f : .40f))<.021f,"100 m stop, drag and drop");
                Debug.Log($"PG-Test {(musket ? "Musket" : "Pistol")} at 100 m by {elapsed:F2} s, drop {-ball.Position.y:F2} m");
            }
        }

        // An unobstructed short flight over the sea, in the practice target's
        // frame. Exchange occupied and empty space after the first 20 ms.
        void CheckCrossingShot()
        {
            var frame=AuthorityFrame;
            var dummy=Range.Practice[0];
            var from=new Vector3(-7,5,0);
            var crossing=from+Vector3.left*10-Vector3.up*1.2f;
            foreach(bool enters in new[]{false,true})
            {
                Range.Practice[0]=dummy;
                Range.Practice[0].Feet=crossing+(enters ? Vector3.forward : Vector3.zero);
                bullets.Add(new LiveBullet {
                    Ship=-1, Guard=-1, Source=frame.ToWorld(from), Shot=new Discharge { Origin=from, Kind=Item.Flintlock },
                    Ball=new FlintlockBall(frame.ToWorld(from),frame.Rotation*Vector3.left,Vector3.zero,false,13)
                });
                StepBullets(frame,.02f);
                Verify(bullets.Count==1 && Range.Practice[0].Health.HP==100,"target beyond first step");
                Range.Practice[0].Feet=crossing+(enters ? Vector3.zero : Vector3.forward);
                StepBullets(frame,.02f);
                StepBullets(frame,.02f);
                Verify(bullets.Count==0 && Range.Practice[0].Health.HP==(enters ? 50 : 100),
                    "only the sailor in the flight path at contact is hit");
            }
            Range.Practice[0]=dummy;
            Debug.Log("PG-Test moving target passed, cleared and intercepted in flight");
        }

        IEnumerator HitTest()
        {
            helmTest=true;
            float limit=Time.realtimeSinceStartup+45;
            while((Bag==null || !crew.ContainsKey(LocalId) || (!solo && crew.Count<2)) &&
                Time.realtimeSinceStartup<limit) yield return null;
            Verify(Bag!=null && crew.ContainsKey(LocalId),"hit drill joined");
            var me=crew[LocalId];
            var sight=GetComponent<GunView>();
            Verify(Unity.Netcode.FastBufferWriter.GetWriteSize<CharacterHealth>()==16,"health snapshot size");
            if(!solo)
            {
                // Fire across the gap between ships. Both clients must get the
                // mark from the fleet snapshot. Only the shooter gets an X.
                var shooter=crew[1];
                int grunts=0;
                if(view) Reactions.OnPlay=(cue,distance)=>
                {
                    if(cue==SailorAudio.Cue.Hurt && distance>15) grunts++;
                };
                if(LocalId==1) Equip(2);
                command.Yaw=270;
                pitch=0;
                yield return new WaitForSeconds(1.1f);
                if(LocalId==1)
                {
                    testSight=true;
                    var sea=Sea;
                    var pose=Range.Brigs[0].At(sea.Time);
                    var target=sea.ToDeck(pose.position+pose.rotation*(Range.Watch[0][2].Feet+Vector3.up*1.56f));
                    var dir=(target-LocalFeet-Vector3.up*EyeHeight).normalized;
                    if(eyes) eyes.transform.forward=dir;
                    command.Yaw=Quaternion.LookRotation(dir).eulerAngles.y;
                    pitch=Quaternion.LookRotation(dir).eulerAngles.x;
                    RequestFirearm(FirearmAction.Fire);
                }
                while((shooter.Shots==0 || shooter.LastHit!=PistolSurface.Character) && Time.realtimeSinceStartup<limit) yield return null;
                Verify(shooter.Shots==1 && shooter.LastHit==PistolSurface.Character,"replicated pistol hit "+shooter.LastHit);
                yield return new WaitForSeconds(.14f);
                if(view) Verify(sight.HitVisible==(LocalId==1),"shooter-only hit marker");
                while(!Range.Watch[0][2].Health.Bullet.Present && Time.realtimeSinceStartup<limit) yield return null;
                yield return new WaitForSeconds(.12f);
                var struck=Range.Watch[0][2].Health;
                Verify(struck.HP==50 && struck.Bullet.Present && me.Health.HP==100,"one shared wound");
                Verify(Range.Watch[0][2].Reaction.Cause==Shipwright.CrewReaction.Sound.Wounded &&
                    Range.Watch[0][2].Reaction.Active,"shared flinch");
                if(view) Verify(sight.WoundVisible(0,2),"remote skinned wound");
                if(view)
                {
                    Reactions.OnPlay=null;
                    Verify(grunts==1,"one shared grunt across the water");
                }
                Debug.Log($"Shared hit test passed sailor {LocalId} wound {struck.Bullet.Key} HP {struck.HP}");
                Application.Quit();
                yield break;
            }

            CheckBallFlight();
            CheckCrossingShot();
            var practice=Range.Practice;
            var feet=practice[0].Feet;
            var cover=new Vector3(0,0,1.5f);
            practice[0].Feet=cover;
            var blocked=Range.FirearmHit(new Vector3(0,1.25f,-1.5f),Vector3.forward,AuthorityFrame,Battery,Item.Flintlock,false);
            Verify(blocked.Surface==PistolSurface.Wood && practice[0].Health.HP==100 &&
                !practice[0].Health.Bullet.Present,"cover stops pistol without a wound");
            practice[0].Feet=feet;
            me.Pose.Feet=feet-Vector3.forward*2.22f;
            Equip(Inventory.BaseKeys);
            command.Yaw=0;
            pitch=10;
            yield return new WaitForSeconds(.7f);
            if(view) Time.captureFramerate=30;
            bool film=HasFlag("-allFrames");
            for(int frame=0;frame<161;frame++)
            {
                if(frame==25)
                {
                    RequestFirearm(FirearmAction.Fire);
                    RequestFirearm(FirearmAction.Fire);
                    Verify(me.Shots==1 && practice[0].Health.HP==100 && bullets.Count==1,"no trigger-time damage");
                    yield return new WaitForFixedUpdate();
                    Verify(me.Shots==1 && me.LastHit==PistolSurface.Character && practice[0].Health.HP==50 &&
                        practice[0].Health.Bullet.Present,"pistol deals 50 once");
                }
                if(frame>85 && frame<124)
                {
                    float t=Mathf.SmoothStep(0,1,(frame-85)/38f);
                    me.Pose.Feet=feet-Vector3.forward*Mathf.Lerp(2.22f,.96f,t);
                    pitch=10+12*t;
                }
                if(view) yield return new WaitForEndOfFrame();
                else yield return null;
                if(view && frame==30) Verify(sight.HitVisible && practiceModel.Wounded,"confirmed marker and wound");
                if(view && frame==144) Verify(!sight.HitVisible && practiceModel.Wounded,"stain outlasts confirmation");
                if(view && (film || frame==18 || frame==29 || frame==31 || frame==35 || frame==84 || frame==144))
                    view.Capture("Hit"+frame.ToString("D3"));
            }
            if(view) Time.captureFramerate=0;
            Equip(2);
            pitch=-45;
            yield return new WaitForSeconds(.5f);
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.45f);
            Verify(bullets.Count==0 && me.LastHit!=PistolSurface.Character && (!view || !sight.HitVisible) && practice[0].Health.HP==50,"miss gives no marker");
            Equip(Inventory.BaseKeys+1);
            pitch=22;
            yield return new WaitForSeconds(.5f);
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForFixedUpdate();
            Verify(practice[0].Health.Dead && me.Shots==3,"second pistol shot finishes target");
            yield return new WaitForSeconds(.14f);
            if(view) Verify(sight.HitVisible,"finishing shot confirmed");
            StepPractice(CharacterHealth.RespawnSeconds);
            Verify(practice[0].Health.HP==100 && !practice[0].Health.Bullet.Present &&
                (!view || !practiceModel.Wounded),"clean practice respawn");
            Debug.Log("Hit test passed");
            Application.Quit();
        }
    }
}
