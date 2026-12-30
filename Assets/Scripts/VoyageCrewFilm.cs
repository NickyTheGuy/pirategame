using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        IEnumerator VoyageCrewFilm(string shot,FilmFrames shoot)
        {
            var me=crew[LocalId];
            Hands=new Crew(1710);
            void Hire(Duty duty)
            {
                Verify(Hands.Hire(Hands.Offers[(int)duty]),"hire "+duty);
                Watch.Sync(Hands,Battery,Hull);
            }
            switch(shot)
            {
                case "Porter":
                case "Shelf":
                {
                    me.Pose.Feet=new Vector3(.13f,0,-5.91f);
                    var crate=new Parcel(TradeGoods.Load(Freight.NavalStores,0,1,1)) {Data=new Parcel.State
                        {Id=1,Origin=-1,Source=1,Slot=-1,Kind=Freight.NavalStores,
                         Feet=new Vector3(-.32f,0,-3.35f),Place=Stowage.Loose}};
                    cargo.Items.Add(crate);
                    Hire(Duty.Sailor);
                    FilmLook(crate.Data.Feet+Vector3.up*.72f);
                    int lift=-1,rack=-1,frame=0;
                    var end=new WaitForEndOfFrame();
                    if(shot=="Shelf")
                    {
                        for(int i=0;i<1080 && Watch.Poses[0].Feet.y>-.48f;i++) yield return end;
                        Verify(crate.Held,"previously picked up on deck");
                    }
                    yield return shoot(shot=="Shelf" ? 554 : 1007,f=>
                    {
                        frame=f;
                        if(crate.Held && lift<0) lift=f;
                        if(crate.Data.Place==Stowage.Rack && rack<0) rack=f;
                        var hand=Watch.Poses[0];
                        var aim=hand.Feet+Vector3.up*.97f;
                        aim.y=Mathf.Max(.47f,aim.y);
                        FilmLook(aim);
                    },0,()=>rack>=0 && frame>=rack+49);
                    Debug.Log($"PG-Test porter lift {lift}, shelf {rack}, {crate.Data.Place}");
                    Verify(lift>=0 && rack>lift && !crate.Held,"crew pickup and delivery");
                    break;
                }
                case "Gunner":
                case "Larboard":
                {
                    me.Pose.Feet=shot=="Gunner" ? new Vector3(.85f,0,-6.55f) : new Vector3(.79f,0,-2.53f);
                    Hire(Duty.Gunner);
                    var aim=Watch.Poses[0].Feet+Vector3.up;
                    FilmLook(aim);
                    int post=-1,first=-1,last=-1;
                    yield return shoot(932,f=>
                    {
                        if(f==27) GiveOrder(CrewAction.Fire,Watch.Poses[0].Recruit);
                        int held=Battery.Held(CrewWatch.Id(0));
                        var target=Watch.Poses[0].Feet+Vector3.up*.96f;
                        if(held>=0)
                        {
                            post=held;
                            var gun=Battery.Guns[post];
                            if(gun.Shot==1 && first<0) first=f;
                            if(gun.Shot>=2 && last<0) last=f;
                            target=Vector3.Lerp(target,GunBattery.Pivot(post),.37f);
                        }
                        aim=Vector3.Lerp(aim,target,.086f);
                        FilmLook(aim);
                    },10);
                    Debug.Log($"PG-Test gunner post {post}, first {first}, second {last}");
                    Verify(post>=0 && first>=0 && last>first,"crew fired, reloaded and fired again");
                    break;
                }
                case "Carpenter":
                {
                    me.Pose.Feet=new Vector3(.78f,DeckLayout.Hold,2.87f);
                    Hire(Duty.Shipwright);
                    var focus=new Vector3(.43f,DeckLayout.Hold+1.12f,1.16f);
                    FilmLook(focus);
                    GiveOrder(CrewAction.Repair,Watch.Poses[0].Recruit);
                    HitHull(159,new Vector3(2,-1.59f,.08f),55);
                    int repair=-1,bail=-1;
                    // Skip the transit on the upper deck, out of sight.
                    var end=new WaitForEndOfFrame();
                    for(int i=0;i<720 && Watch.Poses[0].Feet.y>-.39f;i++) yield return end;
                    yield return shoot(424,f=>
                    {
                        var hand=Watch.Poses[0];
                        if(hand.Action==TaskAtSea.Repair && repair<0) repair=f;
                        if(hand.Action==TaskAtSea.Bail && bail<0) bail=f;
                        var target=hand.Feet+Vector3.up*(hand.Action==TaskAtSea.Repair ? .83f : .99f);
                        if(hand.Action==TaskAtSea.Repair) target.x+=.25f;
                        focus=Vector3.Lerp(focus,target,.091f);
                        FilmLook(focus);
                    },0);
                    Debug.Log($"PG-Test shipwright repair {repair}, bail {bail}, leaks {Hull.Leaks}, water {Hull.Water:F2}");
                    Verify(repair>=0 && bail>repair && Hull.Leaks==0,"shipwright patched and bailed");
                    break;
                }
                case "Doctor":
                {
                    me.Pose.Feet=new Vector3(.03f,0,-5.59f);
                    Hire(Duty.Surgeon);
                    Hire(Duty.Sailor);
                    var start=Watch.Poses[1].Feet;
                    FilmLook(start+Vector3.up);
                    int aid=-1,awake=-1;
                    int slot=Chest.RumInHold();
                    int stock=Chest[slot].Count;
                    yield return shoot(677,f=>
                    {
                        if(f==29) Watch.Poses[1].Health.Damage(100,Vector3.left);
                        var hand=Watch.Poses[1];
                        if(Watch.Poses[0].Aid.Seconds>0 && aid<0) aid=f;
                        if(hand.Health.HP==50 && awake<0) awake=f;
                        var target=Vector3.Lerp(hand.Feet,Watch.Poses[0].Feet,.23f);
                        target.y+=1-.55f*Fade(36,81,f)+(awake>=0 ? .55f*Fade(awake,awake+37,f) : 0);
                        FilmLook(target);
                    },12);
                    Debug.Log($"PG-Test physician treating at {aid}, awake {awake}, rum {Chest[slot].Count}");
                    Verify(aid>0 && awake>aid && Chest[slot].Count==stock-1,"surgeon used a bottle to save the crewman");
                    break;
                }
                case "Splinters":
                {
                    me.Pose.Feet=new Vector3(-.19f,0,-5.55f);
                    Hire(Duty.Gunner);
                    Hire(Duty.Sailor);
                    FilmLook(new Vector3(-.41f,1,-1.85f));
                    bool flinch=false,duck=false;
                    yield return shoot(237,f=>
                    {
                        // The existing splinter trial's incoming ball hits the
                        // port planks. Let the impact and each crewman resolve.
                        if(f==50) Enemy.TestShot(0,AuthorityFrame,new Vector3(-2.6f,-1.47f,-1.7f),Vector3.right);
                        var a=Watch.Poses[0].Reaction;
                        var b=Watch.Poses[1].Reaction;
                        duck|=a.Timber && a.Cause==CrewReaction.Sound.Splinters;
                        flinch|=b.Timber && b.Cause==CrewReaction.Sound.SplinterFlinch;
                    },0);
                    Verify(duck && flinch && !Watch.Poses[0].Reaction.Timber && !Watch.Poses[1].Reaction.Timber,
                        "splinter shield, flinch, return");
                    break;
                }
                case "Shock":
                {
                    me.Pose.Feet=new Vector3(.08f,0,-5.46f);
                    Hire(Duty.Gunner);
                    Hire(Duty.Sailor);
                    FilmLook(new Vector3(0,.98f,-2.67f));
                    bool down=false,resumed=false;
                    yield return shoot(397,f=>
                    {
                        // Authority-level hit requests, with no fabricated
                        // attacker. Both actors move and recover on their own.
                        if(f==34)
                        {
                            Watch.Hit(CrewWatch.Id(0),Vector3.right,Battery,Hull);
                            Watch.Poses[1].Health.ButtStrike(false,Watch.Poses[1].Facing,Vector3.forward);
                        }
                        var a=Watch.Poses[0];
                        down|=a.Health.Disabled;
                        resumed|=down && !a.Health.Disabled && a.Health.HP==10;
                        if(f==235)
                        {
                            Watch.Poses[0].Health.Damage(100,Vector3.forward);
                            Watch.Poses[1].Health.Damage(100,Vector3.back);
                        }
                        var centre=(a.Feet+Watch.Poses[1].Feet)*.5f;
                        centre.y+=.93f-.49f*Fade(236,295,f);
                        FilmLook(centre);
                    },0);
                    Verify(down && resumed && Watch.Poses[0].Health.Dead && Watch.Poses[1].Health.Dead,
                        "impact, recovery, two falls");
                    break;
                }
            }
        }

        void FilmWorkCamera(string shot,int frame)
        {
            Vector3 from,at;
            switch(shot)
            {
                case "Battery":
                {
                    float near=Fade(140,260,frame)-Fade(520,585,frame);
                    float peek=Fade(250,517,frame);
                    from=new Vector3(.58f-.77f*peek,1.7f-.42f*near,-2.73f-.28f*near);
                    at=new Vector3(-1.27f,.94f,-4.22f);
                    break;
                }
                case "Surgeon":
                {
                    float drift=Fade(143,429,frame);
                    from=new Vector3(1.07f-.79f*drift,1.12f-.32f*drift,-1.09f);
                    at=new Vector3(.36f,.87f-.49f*Fade(41,100,frame)+.53f*Fade(462,526,frame),-3.12f);
                    break;
                }
                case "Damage":
                {
                    float second=Fade(184,309,frame);
                    from=new Vector3(.39f-.61f*second,-1.12f,1.94f-.59f*second);
                    at=new Vector3(1.57f-.42f*second,-1.46f,.11f+1.14f*second);
                    break;
                }
                case "Shelf":
                {
                    float rise=Fade(0,126,frame);
                    from=new Vector3(-.19f+.21f*rise,-1.01f,-4.47f);
                    at=Watch.Poses[0].Feet+Vector3.up;
                    at.y=Mathf.Min(at.y,-.94f);
                    break;
                }
                default:
                    from=new Vector3(.01f,1.16f,-4.58f);
                    at=new Vector3(-1.22f,.94f,-2.68f);
                    break;
            }
            eyes.transform.SetPositionAndRotation(from,Quaternion.LookRotation(at-from));
            eyes.fieldOfView=shot=="Shelf" ? 62 : 56;
        }
    }
}
