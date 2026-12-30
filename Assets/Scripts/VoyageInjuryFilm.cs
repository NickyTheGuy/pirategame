using System.Collections;
using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Opt-in local PG-Test only. First follow a real discharge through
        // the firearm commands. Then run a short segment of incoming shot
        // through the ship's timber and crew query. The ordinary simulation
        // handles both outcomes, including the full recovery interval.
        IEnumerator VoyageInjuryFilm(FilmFrames shoot,bool port)
        {
            PracticeOnDeck(true);
            var me=crew[LocalId];
            me.Pose.Feet=new Vector3(.12f,0,-6.88f);
            FilmLook(Range.Practice[0].Feet+Vector3.up);
            float side=port ? -1 : 1;
            var mate=FilmPartner(Range.Practice[0].Feet+new Vector3(port ? .235f : -.189f,0,-3.08f));
            int slot=Inventory.Rifle;
            void Request(FirearmAction action,int key)
            {
                var line=Quaternion.Euler(mate.Input.Pitch,mate.Input.Yaw,0)*Vector3.forward;
                Verify(ApplyFirearm(2,new FirearmInput {Slot=key,Revision=mate.Bag.Revision,Action=action,
                    Aiming=true,Buffer=Melee.Buffer,Direction=line}),"Splinter "+action);
            }
            bool disabled=false,stood=false;
            yield return shoot(438,f=>
            {
                mate.LastInput=Time.time;
                mate.Input=new Command {Pitch=5};
                if(f==12 || f==157) Request(FirearmAction.Select,f==12 ? slot : -1);
                if(f==66) Request(FirearmAction.Fire,slot);
                if(f==98)
                {
                    var health=Range.Practice[0].Health;
                    var point=health.Bullet.Centre+.16f*health.Bullet.Outward;
                    Debug.Log($"PG-Test Splinter shoulder {point:F4} watch HP {health.HP}");
                    Verify(health.HP==100-PatrolRange.MusketDamage && side*point.x>.04f && point.y>1.23f,
                        port ? "musket stopped at the left shoulder" : "musket stopped at the right shoulder");
                }
                if(f==211)
                {
                    var centre=mate.Pose.Feet+Vector3.up*1.17f;
                    var a=Sea.ToWorld(centre-Vector3.right*(side*.82f));
                    var b=Sea.ToWorld(centre+Vector3.right*(side*.56f));
                    bool hit=Range.JackalHull.Sweep(a,b,Sea.Time,Sea.Time,out var result);
                    Verify(hit && result.Kind==GunCycle.Impact.Character && result.Sailor==2,"round shot intercepted by rifleman");
                    HitSailor(result);
                    Debug.Log($"PG-Test Splinter round shot {result.Travel:F3} start {mate.Pose.Feet:F3}");
                }
                disabled|=mate.Health.Disabled;
                if(disabled && !stood && !mate.Health.Disabled && mate.Health.HP==100-CharacterHealth.CannonDamage)
                {
                    stood=true;
                    Debug.Log($"PG-Test Splinter regained control f{f} HP {mate.Health.HP} at {mate.Pose.Feet:F3}");
                }
                if(f>384) mate.Input.Move=Vector2.up;
                mate.Look=mate.Bag.Look(mate.Key);
                mate.Strap=mate.Bag.Stowed(mate.Key);
            });
            Verify(mate.Shots==1 && disabled && stood,"survivor stood after round shot");
        }

        void InjuryCamera(int frame,bool port)
        {
#if !PG_TEST_PRE_VOYAGE
            if((frame is 156 or 157 or 177 or 211 or 244 or 361 or 385) && HasFlag("-voyageProps"))
                FilmRifle(frame);
#endif
            float side=port ? -1 : 1;
            var watch=Range.Practice[0].Feet;
            Vector3 from,at;
            if(filmBroadside && frame<211)
            {
                // A second pass can stay on the shooter's shoulder as the
                // butt lifts off the strap. Use the same discharge and clock.
                var feet=crew[2].Pose.Feet;
                from=feet+(filmReverse ? new Vector3(.43f,2.08f,.69f) : new Vector3(1.07f,1.47f,.56f));
                at=feet+new Vector3(.17f,1.30f-.184f*Fade(161,192,frame),.19f);
                eyes.fieldOfView=24;
            }
            else if(frame<177)
            {
                from=watch+new Vector3(side*1.84f,1.42f,-1.61f);
                at=watch+Vector3.up*.982f;
                eyes.fieldOfView=49;
            }
            else
            {
                var feet=crew[2].Pose.Feet;
                if(port)
                {
                    // The recovered watchman shoulders his own rifle again.
                    // Stay clear of the barrel and see both boots as the
                    // round drives the sailor across the deck to the gun.
                    from=new Vector3(1.84f,1.21f,-7.35f);
                    at=new Vector3(-1.28f,.866f,-5.67f);
                    eyes.fieldOfView=44;
                }
                else
                {
                    from=new Vector3(.57f,1.49f,feet.z+2.78f);
                    at=new Vector3(-.09f+.086f*feet.x,.952f,feet.z);
                    eyes.fieldOfView=47;
                }
            }
            eyes.transform.SetPositionAndRotation(from,Quaternion.LookRotation(at-from));
        }

#if !PG_TEST_PRE_VOYAGE
        // Inspect the hand weapon and any other visible rifle independently.
        // A stowed mesh can remain on the back after the hand is empty.
        void FilmRifle(int frame)
        {
            var mate=crew[2];
            var gun=mate.Display;
            var mid=mate.Pose.Feet+Vector3.up;
            var line=$"PG-Test gear f{frame}";
            Debug.Log($"{line} key {mate.Key}, simulation {mate.Weapon.Kind}, display {gun?.Shown}, visible {gun?.Visible}, resting {gun?.Resting}, active {gun?.FilmWeapon?.gameObject.activeInHierarchy}");
            foreach(var part in UnityEngine.Object.FindObjectsByType<MeshRenderer>())
            {
                if(!part.enabled || part.forceRenderingOff || (part.bounds.center-mid).sqrMagnitude>2.89f) continue;
                string name=part.name;
                for(var p=part.transform.parent;p;p=p.parent) name=p.name+"/"+name;
                string id=name.ToLowerInvariant();
                if(!id.Contains("musket") && !id.Contains("rifle") && !id.Contains("gunstock")) continue;
                Debug.Log($"{line} {name}, at {part.transform.position:F3} scale {part.bounds.size:F3}");
            }
        }
#endif
    }
}
