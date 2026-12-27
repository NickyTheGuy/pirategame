namespace PirateGame.Shipwright
{
    // WornStrap also drives the existing crouch stance. First-person arms never
    // instantiate a second set of stowed guns in front of the camera.
    internal sealed partial class PirateModel
    {
        internal ushort WornStrap { get; private set; }
        void FitStrap(ushort strap)
        {
            if (pirate) pirate.ShowStrap(strap);
            WornStrap=strap;
        }
    }
}
