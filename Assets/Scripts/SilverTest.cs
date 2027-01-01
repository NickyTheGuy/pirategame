using System.Collections;
using System.IO;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        IEnumerator SilverTrial()
        {
            helmTest=freeTestCursor=true;
            yield return new WaitForSeconds(.8f);
            var purse=new Purse();
            Verify(!purse.TrySpend(1) && !purse.Credit(0) && !purse.Credit(-1) && purse.Credit(20) &&
                !purse.TrySpend(0) && !purse.TrySpend(-1) && !purse.TrySpend(21) && purse.Balance==20 &&
                purse.TrySpend(20) && purse.Balance==0 && purse.Credit(int.MaxValue) && !purse.Credit(1) &&
                purse.Balance==int.MaxValue,"balance checks and exact payment");
            for(int tier=1;tier<=9;tier++)
                Verify(Purse.VictoryPay(tier)>Purse.VictoryPay(tier-1),"rising reward T"+tier);
            Verify(Purse.VictoryPay(1)==100 && Purse.VictoryPay(9)==2500 && Purse.VictoryPay(10)==0,"payout bounds");
            Verify(Silver==0 && Bag[Inventory.PackStart+1].Kind==Item.Coins,"gold cargo is separate");
            int revision=Bag.Revision;
            IEnumerator Sink(int slot)
            {
                // Stage a nearly flooded hold. The next wave must cross the threshold.
                int before=Silver;
                BreachTarget(slot);
                Range.Timber(slot).ReadWater(HullDamage.Capacity-.001f);
                Verify(before==Silver,"no payment on hit");
                float until=Time.time+5;
                while(Range.Brigs[slot].Afloat(AuthorityFrame.Time) && Time.time<until) yield return null;
                Verify(Range.Timber(slot).Lost,"sunk by flooding");
            }
            yield return Sink(0);
            Verify(Silver==100 && cargo.Items.Count==0 && Bag.Revision==revision,"naval victory without cargo");
            Range.Brigs[0].FounderedAt=AuthorityFrame.Time-PatrolBrig.ResetSeconds;
            yield return new WaitForFixedUpdate();
            yield return null;
            Verify(Range.Brigs[0].Generation==1,"fresh enemy in the same berth");
            for(int visit=0;visit<2;visit++)
            {
                PrizeFixture(0);
                Verify(Silver==100*(visit+1),"crossing is not a victory");
                yield return new WaitForFixedUpdate();
                yield return null;
                Verify(fight.Stage==Boarding.Phase.Victory && Silver==200 && cargo.Items.Count==6,
                    "boarding grants the same reward once plus six physical prizes");
                CastOff();
            }
            yield return Sink(0);
            Verify(Silver==200,"sinking a captured ship cannot pay again");
            int tierAtSea=Range.Brigs[5].ShipTier;
            yield return Sink(5);
            Verify(Silver==200+Purse.VictoryPay(tierAtSea) && Bag.Revision==revision,
                "commission sets reward, pack unchanged");
            Debug.Log($"PG-Test T{tierAtSea} {Range.Brigs[5].Fleet} sinking, total {Silver}");
            if(view)
            {
                Verify(DamageHud.Coin,"piece of eight art");
                command.Yaw=0;
                pitch=9;
                yield return new WaitForSeconds(.6f);
                yield return SilverPicture("Deck");
                Verify(OpenInventory(false),"open inventory after victory");
                yield return SilverPicture("Pack");
                CloseInventory();
            }
            Debug.Log("PG-Test silver passed");
            Application.Quit();
        }

        IEnumerator SilverPicture(string name)
        {
            if(Application.isBatchMode) yield break;
            yield return null;
            yield return new WaitForEndOfFrame();
            Directory.CreateDirectory("Builds");
            var frame=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            frame.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0);
            File.WriteAllBytes("Builds/PG-Test-"+name+".png",frame.EncodeToPNG());
            Destroy(frame);
        }
    }
}
