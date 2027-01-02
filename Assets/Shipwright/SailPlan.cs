namespace PirateGame.Shipwright
{
    // Indexed like FleetSpars, from the original FBX brigs to the fitted pirates.
    // Both strings use the same panel order. A fitting group controls paint and
    // equipment. The mast controls which sails leave the ship when it breaks.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal sealed class SailPlan
    {
        readonly string groups, masts;
        internal SailPlan(string groups,string masts)
        {
            this.groups=groups;
            this.masts=masts;
        }

        internal static SailPlan On(int slice) => slice>=WarshipPlan.FirstTradeSlice ? WarshipPlan.MerchantAt(slice).Sheets : plans[slice];
        internal int Count => groups.Length;
        internal int Group(int panel) => groups[panel]-'0';
        internal int Mast(int panel) => masts[panel]-'0';

        // B1–B3 reserve six legacy panel indices, including unused slots.
        // B4–B9 and S1–S9 use the two canvas probes in sequence, each ordered
        // by first vertex. Match the centre of each squared-up sail to its mast.
        // P1 has main and jib. P2–P9 use the rig file order and reef anchors.
        static readonly SailPlan[] plans={
            // Fitting groups, then mast numbers from stern to bow
            new("111000", "111000"),                        // B1
            new("111000", "111000"),                        // B2
            new("111000", "111000"),                        // B3
            new("000011", "100222"),                        // B4
            new("00000011", "11100222"),                    // B5
            new("00000011", "11100222"),                    // B6
            new("0000001111", "1110022222"),                // B7
            new("000000111", "110002222"),                  // B8
            new("000000011111", "111000222222"),            // B9

            new("00", "01"),                                // S1
            new("0000", "0000"),                            // S2
            new("0000", "1011"),                            // S3
            new("0000011", "1100222"),                      // S4
            new("0000011", "1110022"),                      // S5
            new("0000001111", "1110022222"),                // S6
            new("0000011111", "1110022222"),                // S7
            new("00000001111", "11100022222"),              // S8
            new("00000000000011111", "11100012112222222"),  // S9

            new("01", "00"),                                // P1
            new("1100", "0000"),                            // P2
            new("11001", "11001"),                          // P3
            new("10011", "10011"),                          // P4
            new("110001110", "110001110"),                  // P5
            new("1000110", "2111220"),                      // P6
            new("110001110", "221112220"),                  // P7
            new("1101110", "2212220"),                      // P8
            new("110000111100011", "221111222200022"),      // P9
        };
    }
}
