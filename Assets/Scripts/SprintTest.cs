using System.Collections;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly bool sprintTest=HasFlag("-sprintTest");
        Command movementInput;

        static void CheckSprintSteps()
        {
            var motion=new DeckLayout.Motion();
            var feet=new Vector3(0,DeckLayout.Hold,1.25f);
            // The nine-tread flight has its own pace. Follow the same
            // button press to each landing and reject teleports, reversing
            // a step, getting stuck, or sprinting through a whole riser.
            int Climb(int sign)
            {
                int ticks=0;
                while(ticks<110)
                {
                    Vector3 before=feet;
                    motion.Step(ref feet,Vector3.forward*sign,DeckLayout.Sprint,.02f);
                    ticks++;
                    float rise=sign*(feet.y-before.y);
                    Verify(sign*(feet.z-before.z)>.001f && rise>=0 && rise<.04f,
                        "continuous hatch step "+sign+" at "+ticks+" "+feet);
                    if(sign>0 ? feet.y==0 && feet.z>2.94f : feet.y==DeckLayout.Hold) break;
                }
                return ticks;
            }
            int up=Climb(1);
            Verify(feet.y==0 && feet.z>2.94f && up is >=85 and <=95,"sprint up the hatch stairs");
            int down=Climb(-1);
            Verify(feet.y==DeckLayout.Hold && down is >=80 and <=90,"sprint down the hatch stairs");
            Debug.Log($"PG-Test hatch at 50 Hz: ascent {up}, descent {down} ticks");

            // Neither a late step under a falling player nor a step
            // over an occupied patch of floor may create an overlap.
            var entry=new Vector3(.69f,0,1.25f);
            var below=new Vector3(.54f,DeckLayout.Hold,1.25f);
            var drop=new DeckLayout.Motion {
                Blocked=(from,to)=>CharacterBody.BlocksHatch(from,to,below)
            };
            var rim=entry;
            drop.Step(ref entry,Vector3.left,0,.02f);
            Verify(entry==rim,"keep occupied landing clear");
            below.x=-.35f;
            drop.Step(ref entry,Vector3.left,0,.02f);
            Verify(entry.x<rim.x && entry.y<0,"use vacated landing");
            var approach=new Vector3(-.08f,DeckLayout.Hold,1.25f);
            Verify(CharacterBody.BlocksHatch(approach,approach+Vector3.right*.1f,entry),
                "keep a descending player's landing clear");
            var back=approach+Vector3.back;
            Verify(!CharacterBody.BlocksHatch(back,back+Vector3.right*.1f,rim+Vector3.back),
                "solid deck separates levels");

            var walk=new DeckLayout.Motion();
            motion=default;
            feet=DeckLayout.Spawn(1);
            var other=feet;
            // Finish before the faster sailor reaches the raised, stowed plank.
            for(int i=0;i<28;i++)
            {
                byte jump=i==0 ? DeckLayout.Jump : (byte)0;
                walk.Step(ref other,Vector3.forward,jump,.02f);
                motion.Step(ref feet,Vector3.forward,(byte)(jump|DeckLayout.Sprint),.02f);
                Verify(feet.y==other.y,"sprint preserves jump height");
            }
            Verify(feet.z>other.z && feet.y==0,"running jump lands on deck");
        }

        // Both clients use the ordinary input packet. Measure between snapshots
        // on the voyage clock, excluding the time it takes the order to arrive.
        IEnumerator CheckPace(float direction,bool shift,float expected,byte extra=0)
        {
            float deadline=Time.realtimeSinceStartup+5;
            float origin=LocalFeet.z;
            movementInput.Move=Vector2.up*direction;
            movementInput.Buttons=(byte)(extra | (shift ? DeckLayout.Sprint : 0));
            while((LocalFeet.z-origin)*direction<.55f && Time.realtimeSinceStartup<deadline) yield return null;
            float start=sailing.Ship.Seconds, z=LocalFeet.z;
            while(sailing.Ship.Seconds-start<.24f && Time.realtimeSinceStartup<deadline) yield return null;
            float speed=(LocalFeet.z-z)*direction/(sailing.Ship.Seconds-start);
            Debug.Log($"Pace check: buttons {movementInput.Buttons}, carrying {Carrying}, {speed:F2} m/s");
            Verify(Time.realtimeSinceStartup<deadline && Mathf.Abs(speed-expected)<.02f,"on-foot speed");
        }

        IEnumerator SprintTrial()
        {
            if(solo) CheckSprintSteps();
            float deadline=Time.realtimeSinceStartup+15;
            while((Bag==null || (!solo && crew.Count<2)) && Time.realtimeSinceStartup<deadline) yield return null;
            Verify(Bag!=null && (solo || crew.Count==2),"sprint crew ready");
            yield return new WaitForSeconds(.4f);
            if(HasFlag("-storesTest") || (!solo && HasFlag("-coverTest")))
            {
                yield return StoreWalk();
                yield break;
            }
            const float sprint=DeckLayout.Speed*DeckLayout.SprintFactor;
            yield return CheckPace(1,true,sprint);
            yield return CheckPace(1,false,DeckLayout.Speed);
            yield return CheckPace(-1,true,sprint);
            Verify(OpenInventory(false),"interrupt sprint");
            yield return new WaitForSeconds(.25f);
            var stopped=LocalFeet;
            yield return new WaitForSeconds(.3f);
            Verify(LocalFeet==stopped,"no movement with pack open");
            movementInput=default;
            CloseInventory();
            if(solo)
            {
                // Even a held sprint command has no effect while carrying.
                var box=new Parcel { Data=new Parcel.State { Id=1,Origin=-1,Slot=-1,Place=Stowage.Deck } };
                cargo.Items.Add(box);
                Verify(cargo.Take(box,LocalId),"lift crate");
                yield return CheckPace(1,true,DeckLayout.Speed);
                SetDown(box,LocalFeet,0);
                yield return CheckPace(-1,true,sprint);
            }
            else
            {
                yield return CheckPace(1,true,sprint);
                nextSend=Time.time+1; // Drop the input stream while Shift is held.
                yield return new WaitForSeconds(.5f);
                stopped=LocalFeet;
                yield return new WaitForSeconds(.22f);
                Verify(LocalFeet==stopped,"stale sprint expired");
            }
            movementInput=default;
            Debug.Log("Sprint test passed");
            Application.Quit();
        }
    }
}
