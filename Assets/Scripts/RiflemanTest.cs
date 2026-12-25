using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        void CheckRiflemen()
        {
            for(int i=0;i<PatrolBrig.Count;i++)
            {
                int rifles=0,gunners=0;
                Verify(!Range.Brigs[i].Boarded,"boarding off on a normal voyage");
                foreach(var hand in Range.Watch[i])
                {
                    bool sentry=hand.Role==PatrolRange.WatchRole.Rifleman;
                    if(sentry) rifles++;
                    if(hand.Role==PatrolRange.WatchRole.Gunner) gunners++;
                    Verify(hand.Weapon==Item.Musket && hand.InHand(true)==Item.Musket &&
                        hand.InHand(false)==(sentry ? Item.Musket : Item.Empty),"service musket loadout");
                    if(sentry) Verify(hand.Gun<0 && hand.Action!=TaskAtSea.Gun,"rifleman left the guns free");
                }
                Verify(rifles==(i<2 ? 1 : i<4 ? 3 : 7) && gunners==(i<2 ? 1 : i<4 ? 3 : 6) &&
                    Range.Watch[i].Length==2+rifles+gunners,"watch size "+i);
            }
            Debug.Log("Riflemen checked on all six ships, 1/3/7 with service muskets");
        }

        IEnumerator RiflemanTest()
        {
            helmTest=true;
            var guns=GetComponent<GunView>();
            if(view) guns.HideSightForCapture();
            var frame=view ? new WaitForEndOfFrame() : null;
            yield return new WaitForSeconds(.8f);
            yield return frame;
            CheckRiflemen();
            float worst=0;
            void CheckHands(int ship)
            {
                if(!view) return;
                for(int i=0;i<Range.Watch[ship].Length;i++)
                {
                    var hand=Range.Watch[ship][i];
                    var model=guns.WatchModel(ship,i);
                    bool drawn=!hand.Health.Dead && hand.InHand(Range.Brigs[ship].Boarded)==Item.Musket;
                    Verify(model.MusketDrawn==drawn,$"weapon visibility {ship}/{i}");
                    if(drawn) worst=Mathf.Max(worst,model.MusketGap);
                }
            }
            void Photo(int ship,string name,Vector3 from,Vector3 to,float angle)
            {
                var pose=Range.Brigs[ship].At(Sea.Time);
                FleetPhoto(name,pose.position+pose.rotation*from,pose.position+pose.rotation*to,angle);
            }
            CheckHands(0);
            var post=Range.Watch[0][^1].Feet;
            Photo(0,"Rifleman",post+new Vector3(2.95f,1.54f,-.52f),post+Vector3.up*1.12f,47);
            Photo(0,"RiflemanGrip",post+new Vector3(1.5f,1.24f,-.72f),post+Vector3.up*1.18f,34);
            Photo(0,"RiflemanDeck",new(8,3.7f,-3),new(0,1,0),46);
            var brig=Range.Brigs[0].At(Sea.Time);
            FleetPhoto("RiflemanAbeam",Sea.ToWorld(new Vector3(-1.7f,EyeHeight,-3)),
                brig.position+brig.rotation*(post+Vector3.up),17);

            // Bring all three anchored watches inside the crew detail radius.
            sailing.Ship.Position=new Vector2(-60,0);
            yield return new WaitForSeconds(.4f);
            yield return frame;
            for(int i=0;i<6;i+=2) CheckHands(i);
            Photo(2,"RiflemenII",new(13,9,-3),new(0,0,-1),55);
            Photo(4,"RiflemenIII",new(16,13,-4),new(0,0,-1.5f),53);
            var hull=Range.Brigs[0].At(Sea.Time);
            var near=hull.position+hull.rotation*(post+Vector3.up*1.4f);
            Range.PassShot(near+hull.rotation*Vector3.right*4,near,Sea.Time,CrewReaction.Sound.Incoming);
            Verify(Range.Watch[0][^1].Reaction.Active,"rifleman reacted");
            yield return new WaitForSeconds(.18f);
            yield return frame;
            CheckHands(0);
            Photo(0,"RiflemanDuck",post+new Vector3(3,1.52f,-.72f),post+Vector3.up,48);
            // Only this drill sets the future boarding flag. Exercise both
            // transitions twice and leave neighbouring vessels alone.
            for(int tick=0;tick<4;tick++)
            {
                Range.Brigs[0].Boarded=tick%2==0;
                yield return new WaitForSeconds(.4f);
                yield return frame;
                CheckHands(0);
                CheckHands(2);
                if(tick==2) Photo(0,"BoardingCheck",new(8,3.7f,-3),new(0,1,0),46);
            }
            Range.Watch[0][^1].Health.CannonHit(Vector3.forward);
            yield return new WaitForSeconds(.3f);
            yield return frame;
            CheckHands(0);
            Range.Watch[0][^1].Health.Damage(10);
            yield return null;
            yield return frame;
            CheckHands(0);
            Range.Brigs[0].Boarded=true;
            CannonPlaytest.Flood(ref Range.Brigs[0],Sea.Time-PatrolBrig.ResetSeconds-1);
            sailing.Ship.Position=Vector2.zero;
            yield return new WaitForSeconds(.5f);
            yield return frame;
            Verify(Range.Brigs[0].Generation==1 && Range.Watch[0][^1].Health.HP==100,"fresh rifleman");
            CheckRiflemen();
            CheckHands(0);
            Debug.Log($"Worst musket grip gap {worst*1000:F1} mm");
            Verify(worst<.015f,"both hands on the stock");
            Debug.Log("Rifleman test passed");
            Application.Quit();
        }
    }
}
