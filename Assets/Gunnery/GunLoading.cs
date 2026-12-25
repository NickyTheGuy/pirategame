using UnityEngine;

namespace PirateGame.Gunnery
{
    // One deck-local pose for the mount, the two hands and the sailor's body.
    // The gun runs in and levels for loading, then returns to the live aim.
    internal readonly struct GunLoading
    {
        internal const float RodLength=1.12f;
        // Key times in seconds on the standard gun. Lock the palms before
        // lifting the shaft and keep them in place until it is set down.
        internal const float Lift=3.48f, Align=4.12f, Withdraw=5.53f, Clear=6f, SetDown=6.5f;
        internal const float OpenHand=30;
        internal readonly float Time, Traverse, Elevation, Recoil, Grip, Seat, Drive, Across, Step, Shift;
        internal readonly int Side;
        internal readonly Vector3 Rod, Ball, Stance;
        internal readonly Quaternion Axis, Facing;

        // Even the powder-room upgrade passes through all poses.
        internal static float Clock(float remaining,float duration) =>
            GunCycle.Reload*Mathf.Clamp01(1-remaining/duration);

        // The hand nearest the muzzle finishes seating the ball first.
        // The butt hand closes first, then the other hand joins the grip.
        internal float Fingers(int hand)
        {
            float t=Time;
            float delay=hand==-Side ? .075f : 0;
            float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float open=Ease(2.43f+delay,2.9f+delay)-Ease(7.08f,7.48f);
            float wrap=Ease(3.04f+delay,Lift-.09f+delay)-Ease(SetDown+delay,6.78f+delay);
            return OpenHand*open+(100-OpenHand)*wrap;
        }

        internal static GunLoading Jackal(GunBattery battery,int gun) =>
            new(GunBattery.Pivot(gun),battery.Guns[gun],battery.ReloadTime,battery.Length(gun));
        internal static GunLoading British(PatrolBattery battery,int gun) =>
            new(PatrolBattery.Pivot(gun),battery.Guns[gun],GunCycle.Reload,GunBattery.Reach);

        internal GunLoading(Vector3 pivot,in GunBattery.State gun,float duration,float reach)
        {
            float t=Time=Clock(gun.Remaining,duration);
            float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            // Approach from the wider part of the deck, clear of the rolling wheels.
            int rail=pivot.x<0 ? -1 : 1;
            Side=pivot.z>0 ? rail : -rail;
            Across=Ease(.12f,.84f)-Ease(7.37f,GunCycle.Reload);
            Step=Ease(.42f,2.04f)-Ease(6.88f,7.86f);
            float work=Ease(.49f,1.93f)-Ease(6.9f,7.92f);
            Traverse=gun.Traverse*(1-work);
            Elevation=Mathf.Lerp(gun.Elevation,4,work)+3*(Ease(0,.08f)-Ease(.08f,.36f));
            Recoil=.33f*(Ease(0,.12f)-Ease(6.9f,7.96f))+(reach-.09f)*work;
            var bed=Quaternion.Euler(0,rail*90+Traverse,0);
            var bore=bed*Quaternion.Euler(-Elevation,0,0);
            var muzzle=pivot-bed*Vector3.forward*Recoil+bore*Vector3.forward*reach;

            // Take the rammer from beside the port, swing the head in line,
            // seat the load, draw back 24 cm for a second tamp, then withdraw.
            float lift=Ease(Lift,Align)-Ease(Clear,SetDown);
            Drive=.94f*Ease(Align,4.74f)-.46f*Ease(4.88f,5.16f)
                +.52f*Ease(5.16f,5.4f)-Ease(Withdraw,Clear);
            Grip=Ease(2.34f,3.02f)-Ease(6.87f,7.19f);
            Seat=Ease(1.11f,1.7f)-Ease(2.34f,2.86f);
            // Bring the head clear of the lip before swinging across the bore.
            float align=Ease(3.78f,Align)-Ease(Clear,6.28f);
            float clear=Ease(Lift,3.84f)-Ease(6.24f,SetDown);
            Axis=bore*Quaternion.Euler(-10*(1-lift),0,0);
            Rod=muzzle+bore*new Vector3(Side*.277f*(1-align),.065f*Mathf.Sin(lift*Mathf.PI)-.158f*(1-lift),
                .055f-.52f*Drive-.38f*(1-clear))+Axis*Vector3.forward*(RodLength*.5f);
            float offer=Ease(1.58f,2.34f);
            Ball=muzzle+bore*new Vector3(.23f*Side*(1-offer),.28f*(1-offer),
                -.34f*(1-offer)+.12f-.32f*Ease(2.32f,2.88f));
            Facing=bed*Quaternion.Euler(0,-Side*90,0);
            Stance=new Vector3(pivot.x+rail*.14f,0,pivot.z-rail*Side*.63f);
            Shift=Side*(.018f+.194f*clear-.353f*Drive);
        }

        internal Vector3 Feet(Vector3 post)
        {
            post.z=Mathf.Lerp(post.z,Stance.z,Across);
            post.x=Mathf.Lerp(post.x,Stance.x,Step);
            return post;
        }

        internal static float GripPoint(int side,int hand) => .195f+side*hand*.19f;
        internal Vector3 Handle(int hand) => Rod+Axis*Vector3.forward*GripPoint(Side,hand);
    }
}
