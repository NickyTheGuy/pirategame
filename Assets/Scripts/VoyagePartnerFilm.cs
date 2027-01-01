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
            // Use deck clothing to see both elbows under the stock in the private take.
            if(shot=="Longarm" && Shipwright.MusketTake.Get("Idle")!=null)
            {
                mate.Bag.Issue(2);
                mate.Outfit=mate.Bag.Outfit;
                if(filmReverse) me.Pose.Feet=start+new Vector3(1.33f,0,1.49f);
            }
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
            if(shot=="Scope")
            {
                Verify(mate.Bag[0].Kind==Item.Spyglass,"spyglass in first slot");
                Request(FirearmAction.Select,0);
                Wear();
                // Sample the rendered arm from the previous frame. Only the
                // optional crew animation bundle supplies the lookout pose.
                Transform forearm=null,hand=null;
                Quaternion prior=default;
                yield return shoot(312,f=>
                {
                    mate.LastInput=Time.time;
                    float scan=Fade(87,215,f);
                    mate.Input=new Command{Pitch=-4+6*scan,Yaw=9*scan};
                    var rig=mate.Figure.Rig;
                    if(f==25 || f==300)
                        Verify(rig.Wardrobe.GlassVisible && rig.Wardrobe.GlassLift==0,"spyglass carried in the right hand");
                    if(rig?.Wardrobe?.Motion?.Id==59)
                    {
                        if(!forearm)
                        {
                            var bones=rig.Wardrobe.Clothes.Surface.bones;
                            forearm=System.Array.Find(bones,b=>b.name=="LeftLowerArm");
                            hand=System.Array.Find(bones,b=>b.name=="LeftHand");
                        }
                        else Verify(Quaternion.Angle(prior,forearm.rotation)<45,"spyglass left forearm turns smoothly");
                        prior=forearm.rotation;
                        if(f==100)
                            Verify(Vector3.Dot(hand.forward,rig.Root.forward)<-.8f &&
                                Vector3.Dot(hand.position-forearm.position,rig.Root.up)>.05f,
                                "spyglass left thumb toward eye and elbow below hand");
                    }
                    if(f>=32 && f<231) mate.Input.Buttons|=GuardButton;
                    Wear();
                });
                Verify(mate.Shots==0 && mate.Thrusts==0 && !mate.Weapon.Guarding,"glass lowered clear of combat");
            }
            else if(shot=="Strap")
            {
                yield return shoot(366,f=>
                {
                    mate.LastInput=Time.time;
                    mate.Input=new Command{Pitch=2};
                    if(f==44 || f==241) Request(FirearmAction.Select,f==44 ? Inventory.BaseKeys : -1);
                    if(f==156) Request(FirearmAction.Fire,Inventory.BaseKeys,true);
                    Wear();
                });
                Verify(mate.Shots==1 && mate.Bag[Inventory.BaseKeys].Spent && mate.Key==-1,
                    "spare drawn, discharged and returned");
            }
            else if(cut || stock)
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

        IEnumerator VoyageGuardFilm(bool observe,FilmFrames shoot)
        {
            PracticeOnDeck(true);
            const int rifle=Inventory.Rifle;
            var start=Range.Practice[0].Feet-Vector3.forward*1.72f;
            var me=crew[LocalId];
            if(observe)
            {
                me.Pose.Feet=new Vector3(-.78f,0,-6.86f);
                Equip(0);
                FilmLook(start+Vector3.up);
            }
            var fighter=observe ? FilmPartner(start) : me;
            fighter.Pose.Feet=start;
            fighter.Bag.SetSpent(rifle,true);
            void Request(FirearmAction action,int slot=rifle)
            {
                if(!observe)
                {
                    if(action==FirearmAction.Select) Equip(rifle);
                    else RequestFirearm(action);
                    return;
                }
                Verify(ApplyFirearm(2,new FirearmInput{Slot=slot,Revision=fighter.Bag.Revision,Action=action,
                    Direction=Quaternion.Euler(fighter.Input.Pitch,0,0)*Vector3.forward}),"observed "+action);
            }
            yield return shoot(442,f=>
            {
                float step=-Fade(66,78,f)+Fade(84,96,f)+Fade(98,110,f)-Fade(116,128,f);
                float angle=10-6*Fade(101,129,f)+6*Fade(211,239,f);
                var input=new Command{Pitch=angle,Move=Vector2.up*(step*.17f)};
                if(f>=42 && f<159 || f>=216 && f<268) input.Buttons|=GuardButton;
                if(f>=104 && f<217) input.Buttons|=DeckLayout.Crouch;
                if(observe)
                {
                    fighter.LastInput=Time.time;
                    fighter.Input=input;
                }
                else
                {
                    pitch=angle;
                    command=input;
                }
                if(f==13 || f==401) Request(FirearmAction.Select,f==13 ? rifle : -1);
                if(f==147) Verify(fighter.Weapon.Guarding && fighter.Pose.Lowered>.46f,"crouched musket guard");
                if(f==164 || f==345) Request(FirearmAction.Fire);
                if(f==252) Verify(fighter.Weapon.Guarding && fighter.Pose.Lowered<.01f,"standing guard recovered");
                if(f==279) Request(FirearmAction.Reload);
                if(f==341) Verify(fighter.Weapon.Remaining>9,"reload before interruption");
                if(f==354) Verify(fighter.Weapon.Remaining==0 && fighter.Weapon.Thrust>0,"bayonet interrupts reload");
                if(observe)
                {
                    fighter.Look=fighter.Bag.Look(fighter.Key);
                    fighter.Strap=fighter.Bag.Stowed(fighter.Key);
                }
            });
            Verify(fighter.Thrusts==2 && fighter.Shots==0 && fighter.Bag[rifle].Spent &&
                Range.Practice[0].Health.HP<100,"two thrusts, contact and unspent ammunition count unchanged");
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
            else if(shot=="Longarm" && Shipwright.MusketTake.Get("Idle")!=null)
            {
                // Keep the full overhead stroke inside the picture on a rolling deck.
                float high=Fade(414,516,frame)-Fade(796,873,frame);
                float turn=Fade(114,606,frame);
                from=feet+new Vector3(1.61f-1.18f*turn,1.52f+.18f*high,1.72f+.59f*turn);
                at=feet+new Vector3(0,1.22f+.18f*high,.32f);
                fov=54+3*high;
            }
            else if(shot=="PortPistol" || shot=="PortRifle")
            {
                bool longGun=shot=="PortRifle";
                float drift=Fade(112,longGun ? 545 : 728,frame);
                float tamping=Fade(270,431,frame)-Fade(longGun ? 757 : 948,longGun ? 853 : 1044,frame);
                from=feet+(longGun ? new Vector3(-1.21f+.27f*drift,1.66f+.49f*drift,1.19f-.15f*drift)
                    : new Vector3(-.95f+.61f*drift,1.98f+.41f*drift,1.32f-.14f*drift));
                at=feet+new Vector3(.02f,1.31f+(longGun ? .16f : .02f)*tamping,.47f-.13f*tamping);
                fov=longGun ? 42+10*tamping : 37;
            }
            else if(shot=="PortGlass")
            {
                from=feet+new Vector3(-1.44f,1.81f,.61f-.44f*Fade(47,251,frame));
                at=feet+new Vector3(-.02f,1.49f,.28f);
                fov=39;
            }
            else if(shot=="Scope")
            {
                from=feet+new Vector3(1.34f,1.58f,.48f+.72f*Fade(49,264,frame));
                at=feet+new Vector3(.05f,1.37f,.27f);
                fov=45;
            }
            else if(shot=="PortWheel")
            {
                from=PilotStance+new Vector3(-1.65f,1.61f,.91f-.69f*Fade(65,339,frame));
                float approach=1-Fade(23,93,frame)+Fade(406,474,frame);
                at=PilotStance+new Vector3(.34f*approach,1.16f,.26f+.82f*approach);
                fov=47;
            }
            else if(shot=="Spokes")
            {
                from=PilotStance+new Vector3(1.34f,1.57f,.14f+.81f*Fade(77,364,frame));
                at=PilotStance+new Vector3(0,1.14f,.34f);
                fov=52;
            }
            else if(shot=="Strap")
            {
                from=feet+new Vector3(1.12f,1.26f,1.18f-.74f*Fade(31,261,frame));
                at=feet+new Vector3(.04f,1.22f,.24f);
                fov=50;
                if(filmReverse)
                {
                    // Keep the sling and right forearm in the same shot.
                    float reach=Fade(246,302,frame);
                    from=feet+new Vector3(.64f+.39f*reach,1.44f,-1.39f+.22f*reach);
                    at=feet+new Vector3(.12f+.14f*reach,1.17f,.03f);
                    fov=49;
                }
                else if(filmBroadside)
                {
                    from=feet+new Vector3(-.91f,1.82f,-1.27f);
                    at=feet+new Vector3(.06f,1.22f,-.07f);
                    fov=51;
                }
            }
            else if(shot=="GuardWatchman")
            {
                from=new Vector3(1.57f,1.46f-.61f*crew[2].Pose.Lowered,-3.99f+.66f*Fade(48,395,frame));
                at=new Vector3(-.86f,.96f-.23f*crew[2].Pose.Lowered,-3.47f);
                fov=52;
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
