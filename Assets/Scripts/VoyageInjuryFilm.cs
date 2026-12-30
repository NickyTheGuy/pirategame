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
            float side=port ? -1 : 1;
            var watch=Range.Practice[0].Feet;
            Vector3 from,at;
            if(frame<177)
            {
                from=watch+new Vector3(side*1.84f,1.42f,-1.61f);
                at=watch+Vector3.up*.982f;
                eyes.fieldOfView=49;
            }
            else
            {
                var feet=crew[2].Pose.Feet;
                from=new Vector3(side*.57f,1.49f,feet.z+2.78f);
                at=new Vector3(-.09f*side+.086f*feet.x,.952f,feet.z);
                eyes.fieldOfView=47;
            }
            eyes.transform.SetPositionAndRotation(from,Quaternion.LookRotation(at-from));
        }
    }
}
