using System.Collections;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // One observer, one crew member, the ordinary solo authority. Submit
        // the same requests and clocks as the player's first-person takes.
        IEnumerator VoyagePartnerFilm(string shot,FilmFrames shoot,bool sentry)
        {
            bool cut=shot=="Edge" || shot=="Cross";
            bool stock=shot=="Point";
            bool struck=shot=="Wound";
            bool rifle=stock || struck || shot=="Longarm";
            int key=cut ? Inventory.Melee : rifle ? Inventory.Rifle : Inventory.Pistol;
            var me=crew[LocalId];
            me.Pose.Feet=new Vector3(-.78f,0,-6.86f);
            Vector3 start=new(.16f,0,-3.27f);
            if(cut || stock || struck)
            {
                PracticeOnDeck(struck || sentry);
                start=Range.Practice[0].Feet-Vector3.forward*(struck ? 3.11f : cut ? 1.19f : 1.22f);
            }
            var mate=FilmPartner(start);
            FilmLook(start+Vector3.up);
            void Request(FirearmAction action,int slot,bool sight=false)
            {
                var line=Quaternion.Euler(mate.Input.Pitch,mate.Input.Yaw,0)*Vector3.forward;
                Verify(ApplyFirearm(2,new FirearmInput{Slot=slot,Revision=mate.Bag.Revision,
                    Action=action,Aiming=sight,Buffer=Melee.Buffer,Direction=line}),shot+" "+action);
            }
            void Wear()
            {
                // Same public equipment packet as the other players receive.
                mate.Look=mate.Bag.Look(mate.Key);
                mate.Strap=mate.Bag.Stowed(mate.Key);
            }
            if(cut || stock)
            {
                yield return shoot(365,f=>
                {
                    mate.LastInput=Time.time;
                    mate.Input=new Command{Pitch=11};
                    if(f==12 || f==316) Request(FirearmAction.Select,f==12 ? key : -1);
                    if(cut && f==59) Request(FirearmAction.Parry,key);
                    if(cut && f>=59 && f<112) mate.Input.Buttons|=GuardButton;
                    if(f==127 || f==184 || f==235 || f==281) Request(FirearmAction.Fire,key);
                    if(f>=251 && f<266) mate.Input.Move=Vector2.down;
                    Wear();
                });
                Verify(mate.Thrusts==4 && mate.Shots==0,"four observed melee actions");
            }
            else if(struck)
            {
                yield return shoot(288,f=>
                {
                    mate.LastInput=Time.time;
                    mate.Input=new Command{Pitch=7};
                    if(f==15 || f==211) Request(FirearmAction.Select,f==15 ? key : -1);
                    if(f==76) Request(FirearmAction.Fire,key,true);
                    Wear();
                });
                Verify(mate.Shots==1 && Range.Practice[0].Health.HP<100,"struck watchman");
            }
            else
            {
                int endLoad=146+(int)(ReloadTime(mate.Bag[key].Kind)*60);
                yield return shoot(endLoad+222,f=>
                {
                    mate.LastInput=Time.time;
                    mate.Input=new Command{Pitch=3};
                    if(f==12 || f==endLoad+111) Request(FirearmAction.Select,f==12 ? key : -1);
                    if(f==89 || f==endLoad+39) Request(FirearmAction.Fire,key,true);
                    if(f==146 || f==endLoad+76) Request(FirearmAction.Reload,key);
                    if(!rifle && (f==endLoad+139 || f==endLoad+190))
                        Request(FirearmAction.Select,f==endLoad+139 ? Inventory.BaseKeys : -1);
                    Wear();
                });
                Verify(mate.Shots==2 && mate.Bag[key].Spent && mate.Weapon.Remaining==0,"observed firing, reload and cancellation");
            }
        }

        void FilmPartnerCamera(string shot,int frame)
        {
            var feet=crew[2].Pose.Feet;
            Vector3 from,at;
            float fov=52;
            if(shot=="Profile")
            {
                float along=Fade(65,432,frame);
                from=new Vector3(1.91f,1.18f,feet.z+.61f-1.32f*along);
                at=new Vector3(feet.x,1.03f+feet.y*.48f,feet.z);
            }
            else if(shot=="Heel")
            {
                from=feet+new Vector3(1.54f,.86f,1.81f);
                at=feet+Vector3.up*(.97f-.52f*crew[2].Pose.Lowered);
            }
            else if(shot=="Wound")
            {
                from=new Vector3(1.15f,1.46f,-3.86f);
                var watch=Range.Practice[0];
                at=watch.Feet+Vector3.up*(watch.Health.Dead ? 1.03f-.52f*Fade(83,131,frame) : 1.04f);
                fov=54;
            }
            else if(shot=="Edge" || shot=="Point" || shot=="Cross")
            {
                float drift=Fade(0,355,frame);
                from=shot=="Cross" ? new Vector3(.71f,1.69f,-5.17f+.25f*drift) :
                    new Vector3(1.57f,1.37f,-3.91f+1.17f*drift);
                at=new Vector3(-.86f,.96f,-3.26f);
                fov=shot=="Cross" ? 58 : 51;
            }
            else
            {
                float drift=Fade(86,737,frame);
                from=feet+new Vector3(1.92f,1.42f,.32f+1.33f*drift);
                at=feet+new Vector3(0,1.21f,.33f);
                fov=46;
            }
            eyes.transform.SetPositionAndRotation(from,Quaternion.LookRotation(at-from));
            eyes.fieldOfView=fov;
        }
    }
}
