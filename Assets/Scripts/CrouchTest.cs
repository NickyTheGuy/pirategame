using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly bool crouchTest=HasFlag("-crouchTest");

        // Trigger a near miss only once everyone is in position. The server
        // runs the same shot, lookout and body checks as a solo voyage.
        void StageCrouch()
        {
            if(Hands.Roster.Count!=0) return;
            foreach(var p in crew.Values)
                if(p.Pose.Lowered<DeckLayout.CrouchDrop) return;
            var hand=Hands.Offers[0];
            Hands.Hire(hand);
            Hands.Assign(hand,Duty.Sailor);
            Watch.Sync(Hands,Battery,Hull);
            var start=Watch.BodyAt(0)+Vector3.up*1.95f+Vector3.forward*.72f;
            FirstPirate(AuthorityFrame,start,Vector3.back,1.5f,true);
        }

        bool Exposed(Vector3 feet,float height)
        {
            var shot=new CharacterSweep(feet+Vector3.up*height+Vector3.left*.52f,Vector3.right,1,.006f);
            CheckCrew(ref shot);
            return shot.Found;
        }

        IEnumerator CrouchTrial()
        {
            float deadline=Time.realtimeSinceStartup+20;
            while((Bag==null || (!solo && crew.Count<2)) && Time.realtimeSinceStartup<deadline) yield return null;
            Verify(Bag!=null && (solo || crew.Count==2),"crouch crew joined");
            var me=crew[LocalId];
            movementInput.Yaw=LocalId==1 ? 326 : 34;
            Equip(2);
            testSight=true;
            yield return new WaitForSeconds(.7f);
            Verify(Exposed(LocalFeet,1.6f),"standing head exposed");
            if(view) view.Capture("PG-Test-Standing",1920);
            movementInput.Buttons=DeckLayout.Crouch | DeckLayout.Sprint | DeckLayout.Jump;
            float deck=LocalFeet.y;
            deadline=Time.realtimeSinceStartup+8;
            while(Watch.Poses[0].Lowered<DeckLayout.CrouchDrop && Time.realtimeSinceStartup<deadline)
            {
                Verify(LocalFeet.y==deck,"jump blocked while ducking");
                yield return null;
            }
            var hire=Watch.Poses[0];
            Verify(hire.Lowered==DeckLayout.CrouchDrop && !Exposed(hire.Feet,1.6f) && Exposed(hire.Feet,1),
                "hire ducks under incoming fire");
            foreach(var p in crew.Values)
                Verify(p.Pose.Lowered==DeckLayout.CrouchDrop && !Exposed(p.Pose.Feet,1.6f) && Exposed(p.Pose.Feet,1),
                    "crew sees lowered heads and exposed bodies");
            yield return new WaitForSeconds(.22f);
            if(view)
            {
                Verify(Vector3.Distance(eyes.transform.position,me.Pose.Eye)<.04f,"crouched camera follows sights");
                view.Capture("PG-Test-Crouching",1920);
                // Clear our own gun from the observer camera for the pose checks.
                me.Display.Draw(Item.Empty,false,0,0,0,Sea,false);
                CrewPlaytest.Picture(view,"PG-Test-TakingCover",hire.Feet+new Vector3(1.95f,1.1f,-1.45f),
                    hire.Feet+Vector3.up*.72f);
                if(!solo)
                {
                    var mate=crew[LocalId==1 ? 2UL : 1UL];
                    CrewPlaytest.Picture(view,"PG-Test-Shipmate",mate.Pose.Feet+new Vector3(-Mathf.Sign(mate.Pose.Feet.x)*1.75f,1.1f,1.74f),
                        mate.Pose.Feet+Vector3.up*.76f);
                }
                DrawFirearm(LocalId,me);
            }
            // This line hits the nearby barrel only from a lowered eye.
            Verify(SightingFirearm,"aim from cover");
            var aim=(GunBattery.Pivot(LocalId==1 ? 0 : 2)-me.Pose.Eye).normalized;
            movementInput.Yaw=Mathf.Repeat(Bearing(aim),360);
            pitch=-Mathf.Asin(aim.y)*Mathf.Rad2Deg;
            // Saving the three captures can outlast the server's input timeout.
            // Wait for the new aim and full crouch in the same authoritative pose.
            bool ReadyToFire() => me.Pose.Lowered==DeckLayout.CrouchDrop &&
                Mathf.Abs(Mathf.DeltaAngle(me.Pose.Yaw,movementInput.Yaw))<.01f;
            deadline=Time.realtimeSinceStartup+5;
            while(!ReadyToFire() && Time.realtimeSinceStartup<deadline) yield return null;
            Verify(ReadyToFire(),"crouched aim confirmed after captures");
            if(eyes) eyes.transform.rotation=Quaternion.LookRotation(aim);
            RequestFirearm(FirearmAction.Fire);
            yield return new WaitForSeconds(.55f);
            Verify(me.Shots==1 && me.LastHit==PistolSurface.Metal && me.Pose.Lowered==DeckLayout.CrouchDrop,
                "fire from lowered sights without standing");
            testSight=false;
            movementInput=default;
            yield return new WaitForSeconds(.9f);
            Verify(me.Pose.Lowered==0 && Exposed(LocalFeet,1.6f) && Watch.Poses[0].Lowered==0,"rise after cover");
            yield return CheckPace(1,true,DeckLayout.Speed*.5f,DeckLayout.Crouch);
            Verify(OpenInventory(false),"interrupt crouch");
            movementInput=default;
            yield return new WaitForSeconds(.4f);
            CloseInventory();
            yield return new WaitForSeconds(.45f);
            Verify(me.Pose.Lowered==0,"pack does not latch crouch");
            yield return CheckPace(-1,false,DeckLayout.Speed*.5f,DeckLayout.Crouch);
            if(!solo)
            {
                nextSend=Time.time+1.5f;
                yield return new WaitForSeconds(.8f);
                Verify(me.Pose.Lowered==0,"stale crouch expired");
            }
            Debug.Log("Crouch test passed");
            Application.Quit();
        }
    }
}
