namespace PirateGame
{
    // One purse per human sailor, independent of ship, equipment and cargo.
    internal sealed class Purse
    {
        internal int Balance { get; private set; }

        // Whole pieces of eight. The target's commission sets the value in either navy.
        internal static int VictoryPay(int tier) =>
            tier is >=1 and <=9 ? 25*(tier+1)*(tier+1) : 0;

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
        internal void AwardVictory(int tier)
        {
            if(!solo && !network.IsServer) return;
            int reward=Purse.VictoryPay(tier);
            foreach(var sailor in crew.Values) sailor.Purse.Credit(reward);
        }
    }
}
