using System.Collections;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        void StageSilverBreach(int slot)
        {
            float y=HullWaterline.Patrol(Range.Brigs[slot]).Level-1.5f;
            Range.Apply(new PatrolRange.Contact {
                Kind=GunCycle.Impact.Wood, Index=slot, Time=AuthorityFrame.Time,
                Mark=new PatrolBrig.Mark { Point=new Vector3(-2,y,1), Normal=Vector3.left }
            },strength:HullDamage.DrillDamage);
            Range.Timber(slot).ReadWater(HullDamage.Capacity-.001f);
        }

        IEnumerator SilverTrial()
        {
            helmTest=freeTestCursor=true;
            yield return new WaitForSeconds(.8f);
            if(HasFlag("-silverReload"))
            {
                Verify(Silver==200+Purse.VictoryPay(Range.Brigs[5].ShipTier)-7,"solo balance loaded across launches");
                PlayerPrefs.DeleteKey(SoloSilver+".PG-Test");
                PlayerPrefs.Save();
                Debug.Log("PG-Test silver reload passed");
                Application.Quit();
                yield break;
            }
            var purse=new Purse();
            Verify(!purse.TrySpend(1) && !purse.Credit(0) && !purse.Credit(-1) && purse.Credit(20) &&
                !purse.TrySpend(0) && !purse.TrySpend(-1) && !purse.TrySpend(21) && purse.Balance==20 &&
                purse.TrySpend(20) && purse.Balance==0 && purse.Credit(int.MaxValue) && !purse.Credit(1) &&
                purse.Balance==int.MaxValue,"balance checks and exact payment");
            for(int tier=1;tier<=9;tier++)
            {
                int pay=Purse.VictoryPay(tier);
                Verify(pay>Purse.VictoryPay(tier-1),"rising reward T"+tier);
                for(int players=1;players<=16;players++)
                {
                    int sum=0;
                    for(int i=0;i<players;i++)
                    {
                        int share=Purse.Share(pay,players,i);
                        Verify(share>=pay/players && share<=(pay+players-1)/players,"even split");
                        sum+=share;
                    }
                    Verify(sum==pay,"one conserved payout");
                }
            }
            Verify(Purse.VictoryPay(1)==100 && Purse.VictoryPay(9)==2500 && Purse.VictoryPay(10)==0,"payout bounds");
            Verify(Silver==0 && Bag[Inventory.PackStart+1].Kind==Item.Coins,"gold cargo is separate");
            int revision=Bag.Revision;
            IEnumerator Sink(int slot)
            {
                // Stage a nearly flooded hold. The next wave must cross the threshold.
                int before=Silver;
                StageSilverBreach(slot);
                Verify(before==Silver,"no payment on hit");
                float until=Time.time+5;
                while(Range.Brigs[slot].Afloat(AuthorityFrame.Time) && Time.time<until) yield return null;
                Verify(Range.Timber(slot).Lost,$"sunk by flooding, slot {slot}, water {Range.Timber(slot).Water}");
            }
            // Moving patrols reuse three berths. Resolve both outcomes for every
            // commission, including replacements that use a different hull tier.
            for(int tier=1;tier<=9;tier++)
            {
                int pay=Purse.VictoryPay(tier);
                foreach(int code in new[]{tier,10+tier})
                {
                    Range.Deploy(code);
                    int slot=PatrolRange.Berth(code);
                    yield return Sink(slot);
                    Verify(Silver==pay && cargo.Items.Count==0,$"sinking {code} pays {pay} without cargo");

                    Range.Reset();
                    Range.Deploy(code);
                    PrizeFixture(slot);
                    yield return new WaitForFixedUpdate();
                    yield return null;
                    Verify(fight.Stage==Boarding.Phase.Victory && Silver==2*pay && cargo.Items.Count>0,
                        $"boarding {code} adds {pay} plus cargo");
                    CastOff();
                    Verify(TrySpendSilver(LocalId,2*pay) && Silver==0,"spend both prizes");
                }
                Debug.Log($"PG-Test T{tier} both navies paid {pay} for sinking and boarding");
            }
            Range.Reset();
            Range.Deploy(PatrolChoice);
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
                Verify(SilverReadout.Coin,"piece of eight art");
                command.Yaw=0;
                pitch=9;
                yield return new WaitForSeconds(.6f);
                yield return SilverPictures(1920,1080);
                yield return SilverPictures(900,540);
            }
            int balance=Silver;
            Verify(!TrySpendSilver(LocalId+1,1) && !TrySpendSilver(LocalId,balance+1) && !TryCreditSilver(LocalId,-2) && Silver==balance &&
                TryCreditSilver(LocalId,5) && TrySpendSilver(LocalId,12) && Silver==balance-7 &&
                Bag.Revision==revision,"authority payments, purse only");
            Debug.Log("PG-Test silver passed");
            Application.Quit();
        }

        IEnumerator SilverPictures(int width,int height)
        {
            var target=new RenderTexture(width,height,24);
            target.Create();
            inventorySettings.targetTexture=target;
            yield return null;
            eyes.targetTexture=target;
            eyes.Render();
            eyes.targetTexture=null;
            yield return RefitPlaytest.Capture(target,"PG-Test-Deck-"+width);
            Verify(OpenInventory(false),"open inventory after victory");
            yield return null;
            // Refresh the camera behind the open menu so no earlier HUD pixels remain.
            eyes.targetTexture=target;
            eyes.Render();
            eyes.targetTexture=null;
            yield return RefitPlaytest.Capture(target,"PG-Test-Pack-"+width);
            CloseInventory();
            inventorySettings.targetTexture=null;
            Destroy(target);
        }
    }
}
