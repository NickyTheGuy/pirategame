using UnityEngine;

namespace PirateGame.Shipwright
{
    // Fixed dimensions in deck metres, in the same order as Planking.
    // The lower and upper ends of a raked mast can be metres apart in Z.
    // Foot Z, head Y/Z, then half-span and centre Y/Z of the largest
    // cross yard where fitted. Measurements are from the rigged models.
    internal readonly struct SparLine
    {
        internal readonly Vector3 Foot,Head,Yard;
        // The fitted pirate ships have a tapered lower mast and topmast.
        // Join is the height of the lower mast's head. Radius is measured
        // where the shaft meets its exposed deck, including raised decks.
        internal readonly float Join,Radius,Deck;
        internal float Snap => Deck+MastState.Hinge;
        internal SparLine(float foot,float height,float tip,float span=0,float y=0,float z=0,
            float join=0,float radius=0,float deck=0)
        {
            Foot=new Vector3(0,0,foot);
            Head=new Vector3(0,height,tip);
            Yard=new Vector3(span,y,z);
            Join=join;
            Radius=radius;
            Deck=deck;
        }
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal static class FleetSpars
    {
        internal static System.ReadOnlySpan<SparLine> On(int slice) => slice>=WarshipPlan.FirstTradeSlice ? WarshipPlan.MerchantAt(slice).Spars : lines[slice];
        static readonly SparLine[][] lines=
        {
            new SparLine[] { new(-4.5f, 17.4f, -5.2f, 4.5f, 11.2f, -3.4f), new(5.8f, 15.8f, 5.2f, 4.8f, 9.9f, 6.8f) }, // B1
            new SparLine[] { new(-6.3f, 19.4f, -7.2f, 6.7f, 12.2f, -5.3f), new(7.1f, 18.1f, 6.5f, 5.9f, 11.1f, 7.8f) }, // B2
            new SparLine[] { new(-5.1f, 23.5f, -6.7f), new(8.1f, 21.7f, 7.1f, 7.1f, 12.4f, 9.4f) }, // B3
            new SparLine[] { new(-11, 21.3f, -12.7f, 3.6f, 9.4f, -10.9f, radius:.193f, deck:2.44f), new(-2.2f, 30.3f, -3.4f, 8.2f, 13, -2, radius:.318f), new(10.3f, 27.6f, 9.8f, 7.3f, 11.9f, 10.8f, radius:.263f, deck:2.44f) }, // B4
            new SparLine[] { new(-12, 23.3f, -13.9f, 3.9f, 10.4f, -12, radius:.204f, deck:2.44f), new(-2.4f, 33.1f, -3.7f, 8.9f, 14.4f, -2.2f, radius:.334f), new(11.2f, 30.2f, 10.6f, 8, 13.2f, 11.7f, radius:.279f, deck:2.44f) }, // B5
            new SparLine[] { new(-13.3f, 26.2f, -15.4f, 4.4f, 11.9f, -13.4f, radius:.216f, deck:2.44f), new(-2.7f, 37.3f, -4.1f, 10, 16.5f, -2.5f, radius:.354f), new(12.5f, 34, 11.8f, 9, 15.2f, 12.9f, radius:.295f, deck:2.44f) }, // B6
            new SparLine[] { new(-14.6f, 29.1f, -16.9f, 4.9f, 13.5f, -14.8f, radius:.226f, deck:2.44f), new(-2.9f, 41.6f, -4.5f, 11.1f, 18.6f, -2.9f, radius:.371f), new(13.7f, 37.9f, 13, 10, 17.1f, 14.2f, radius:.311f, deck:2.44f) }, // B7
            new SparLine[] { new(-16.1f, 30, -18.5f, 5.6f, 12.8f, -16.3f, radius:.231f, deck:2.44f), new(-3.3f, 43.8f, -5, 12.6f, 18.4f, -3.2f, radius:.376f), new(14.9f, 39.7f, 14.2f, 11.4f, 16.9f, 15.4f, radius:.317f, deck:2.44f) }, // B8
            new SparLine[] { new(-17.7f, 34.4f, -20.5f, 6.1f, 15.1f, -18.1f, radius:.245f, deck:2.44f), new(-3.6f, 50.2f, -5.5f, 9.9f, 22.8f, -4, radius:.397f), new(16.5f, 45.5f, 15.6f, 12.5f, 19.8f, 16.9f, radius:.335f, deck:2.44f) }, // B9
            new SparLine[] { new(-1.8f, 14.3f, -2, radius:.160f), new(6.4f, 11, 6.3f, radius:.160f) }, // S1
            new SparLine[] { new(2.1f, 25.3f, -0.9f, radius:.211f) }, // S2
            new SparLine[] { new(-4.3f, 23.4f, -5.2f, radius:.211f), new(7.1f, 21.7f, 6.3f, 6.1f, 13.7f, 7, radius:.210f) }, // S3
            new SparLine[] { new(-10.6f, 23.8f, -12.5f, 3.5f, 11.8f, -10.7f, radius:.202f, deck:2.44f), new(-2.1f, 31.7f, -3.4f, 7.9f, 14.9f, -1.9f, radius:.326f), new(10, 29.3f, 9.4f, 7.1f, 14, 10.4f, radius:.275f, deck:2.44f) }, // S4
            new SparLine[] { new(-12.1f, 23.9f, -14, 4, 10.7f, -12.1f, radius:.204f, deck:2.44f), new(-2, 32.8f, -3.2f, 9.1f, 14.2f, -1.8f, radius:.334f), new(11.3f, 30.2f, 10.7f, 8.2f, 13.2f, 11.8f, radius:.279f, deck:2.44f) }, // S5
            new SparLine[] { new(-12.8f, 26.5f, -14.9f, 4.3f, 12.1f, -12.9f, radius:.211f, deck:2.44f), new(-2.4f, 36.4f, -3.8f, 9.8f, 16, -2.3f, radius:.344f), new(12.1f, 33.5f, 11.4f, 8.8f, 14.9f, 12.5f, radius:.286f, deck:2.44f) }, // S6
            new SparLine[] { new(-14.8f, 29.5f, -17.1f, 4.9f, 13.7f, -15, radius:.226f, deck:2.44f), new(-2.5f, 40.5f, -4.1f, 11.1f, 18, -2.5f, radius:.371f), new(13.4f, 37.4f, 12.7f, 10, 16.9f, 13.8f, radius:.311f, deck:2.44f) }, // S7
            new SparLine[] { new(-16.3f, 31, -18.8f, 5.8f, 13.4f, -16.5f, radius:.231f, deck:2.44f), new(-2.9f, 43.5f, -4.6f, 13.1f, 18.3f, -2.9f, radius:.376f), new(14.9f, 40.1f, 14.1f, 11.8f, 17, 15.3f, radius:.317f, deck:2.44f) }, // S8
            new SparLine[] { new(-17.9f, 35.7f, -20.8f, 6.3f, 15.8f, -18.4f, radius:.245f, deck:2.44f), new(-3.2f, 55.7f, -5.3f, 10.1f, 22.6f, -3.6f, radius:.397f), new(16.7f, 51.2f, 15.7f, 12.8f, 20.1f, 17, radius:.335f, deck:2.44f) }, // S9
            new SparLine[] { new(0, 16, 0) }, // P1
            new SparLine[] { new(2.436f, 21.876f, -0.277f, join:15.415f, radius:0.184f) }, // P2
            new SparLine[] { new(-3.886f, 22.396f, -5.655f, join:15.771f, radius:0.184f), new(5.767f, 18.703f, 4.289f, join:13.242f, radius:0.184f) }, // P3
            new SparLine[] { new(-4.362f, 25.991f, -5.376f, join:18.234f, radius:0.244f), new(7.462f, 23.298f, 7.066f, 6.4f, 11.7f, 7.8f, join:12.498f, radius:0.244f) }, // P4
            new SparLine[] { new(-5.191f, 28.513f, -6.303f, 7.1f, 14.3f, -5.2f, join:15.2f, radius:0.255f), new(7.632f, 25.745f, 7.195f, join:13.766f, radius:0.255f) }, // P5
            new SparLine[] { new(-11.31f, 21.876f, -13.432f, join:11.762f, radius:0.265f), new(-2.123f, 31.381f, -3.347f, 8.1f, 15.8f, -2.2f, join:16.685f, radius:0.265f), new(10.162f, 26.401f, 9.713f, 7.5f, 13.3f, 10.4f, join:14.106f, radius:0.265f) }, // P6
            new SparLine[] { new(-12.936f, 22.2f, -15.977f, join:11.93f, radius:0.276f), new(-3.371f, 32.87f, -7.874f, join:17.457f, radius:0.276f), new(10.506f, 29.03f, 6.528f, join:15.468f, radius:0.276f) }, // P7
            new SparLine[] { new(-15.59f, 26.23f, -18.135f, join:14.017f, radius:0.286f), new(-3.405f, 35.46f, -4.788f, join:18.798f, radius:0.286f), new(13.44f, 33.111f, 12.877f, 10.1f, 16.6f, 13.7f, join:17.581f, radius:0.286f) }, // P8
            new SparLine[] { new(-17.03f, 33.296f, -20.26f, join:17.677f, radius:0.297f), new(-2.725f, 46.193f, -4.526f, 12.4f, 21.1f, -3, join:24.358f, radius:0.297f), new(16.506f, 42.491f, 15.784f, 11.4f, 19.4f, 16.7f, join:22.44f, radius:0.297f) }, // P9
        };
    }
}
