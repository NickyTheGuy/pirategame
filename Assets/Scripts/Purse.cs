using System.Collections.Generic;
using UnityEngine;

namespace PirateGame
{
    // One purse per human sailor, independent of ship, equipment and cargo.
    internal sealed class Purse
    {
        internal int Balance { get; private set; }
        internal Purse(int silver=0) => Balance=System.Math.Max(0,silver);

        // Whole pieces of eight. The target's commission sets the value in either navy.
        internal static int VictoryPay(int tier) =>
            tier is >=1 and <=9 ? 25*(tier+1)*(tier+1) : 0;

        // Split whole coins in stable connection order. Shares differ by at most one.
        internal static int Share(int reward,int sailors,int seat) =>
            reward/sailors+(seat<reward%sailors ? 1 : 0);

        internal bool Credit(int pieces)
        {
            if(pieces<=0 || pieces>int.MaxValue-Balance) return false;
            Balance+=pieces;
            return true;
        }

        internal bool TrySpend(int price)
        {
            if(price<=0 || price>Balance) return false;
            Balance-=price;
            return true;
        }
    }

    public sealed partial class DeckSession
    {
        const string SoloSilver="PirateGame.Solo.PiecesOfEight";
        System.Action savePurses;

        void OpenSoloPurse(Sailor player)
        {
            savePurses=null;
            // Developer sessions never write their staged prizes into a live character.
            if(sessionScene!=DeveloperScene.Game || PassingDrill) return;
            bool trial=HasFlag("-silverTest");
            if(!trial && System.Array.Exists(System.Environment.GetCommandLineArgs(),arg=>
                arg.StartsWith("-") && (arg.EndsWith("Test") || arg.EndsWith("Drill") ||
                arg.EndsWith("Film") || arg.EndsWith("Study") || arg is "-patrolBoard" or
                "-fleetBoard" or "-boardingMatrix" or "-fleetService" or "-gunAction"))) return;
            string key=trial ? SoloSilver+".PG-Test" : SoloSilver;
            if(trial && !HasFlag("-silverReload")) PlayerPrefs.DeleteKey(key);
            player.Purse=new Purse(PlayerPrefs.GetInt(key,0));
            savePurses=()=>{
                PlayerPrefs.SetInt(key,player.Purse.Balance);
                PlayerPrefs.Save();
            };
        }

        void SilverChanged()
        {
            savePurses?.Invoke();
            if(solo && InventoryOpen) inventoryPanel?.Refresh();
        }

        // Future merchants call these on the authority with a validated price.
        // Clients have no request to set their own balance or supply an amount.
        internal bool TrySpendSilver(ulong id,int price)
        {
            if((!solo && !network.IsServer) || !crew.TryGetValue(id,out var sailor) ||
                !sailor.Purse.TrySpend(price)) return false;
            SilverChanged();
            return true;
        }

        internal bool TryCreditSilver(ulong id,int amount)
        {
            if((!solo && !network.IsServer) || !crew.TryGetValue(id,out var sailor) ||
                !sailor.Purse.Credit(amount)) return false;
            SilverChanged();
            return true;
        }

        internal void AwardVictory(int tier)
        {
            if((!solo && !network.IsServer) || crew.Count==0) return;
            int reward=Purse.VictoryPay(tier);
            var players=new List<ulong>(crew.Keys);
            players.Sort();
            for(int i=0;i<players.Count;i++)
                crew[players[i]].Purse.Credit(Purse.Share(reward,players.Count,i));
            SilverChanged();
        }
    }
}
