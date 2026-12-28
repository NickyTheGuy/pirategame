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
        internal readonly Vector3 Rod, Ball, Stance, Muzzle;
        internal readonly Quaternion Axis, Facing;
        internal readonly float Push, Return;
        readonly Vector3 forward, right, carriage;
        readonly float scale;
        // Do not walk away with the staff in hand or after planting for the heave.
        internal static bool CanCross(float remaining,float duration)
        {
            float t=Clock(remaining,duration);
            return t>=.54f && t<2.92f || t>=5.84f && t<6.04f;
        }

        // Even the powder-room upgrade passes through all poses.
        internal static float Clock(float remaining,float duration) =>
            GunCycle.Reload*Mathf.Clamp01(1-remaining/duration);

        // The shot starts the trucks rolling immediately. The breeching takes
        // the load, gives a few centimetres and holds until the crew hauls out.
        internal static float Travel(float t, float reach, bool crew)
        {
            float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float roll=Mathf.Clamp01(t/.24f);
            float stop=.71f*roll*(2-roll)-.047f*Ease(.24f,.37f)+.009f*Ease(.37f,.51f);
            // Keep the working muzzle at the established hand position for each barrel.
            float distance=crew ? Mathf.Lerp(stop,reach+.24f,Ease(.54f,1.84f)) : stop;
            // The first heave starts the wheels slowly. Carry the weight of the
            // carriage into the second pull, brake at the port and settle once.
            float outboard=.25f*Ease(6.8f,7.38f)+.63f*Ease(7.08f,7.85f)+.12f*Ease(7.59f,7.89f);
            return distance*(1-outboard)+.011f*(Ease(7.89f,7.94f)-Ease(7.94f,GunCycle.Reload));
        }

        internal static float SightKick(float age)
        {
            if(age<=0 || age>=.24f) return 0;
            return Mathf.Sin(age*24)*Mathf.Exp(-age*10)*1.68f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.24f,age)));
        }

        internal static float PitchKick(float t)
        {
            float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            return 1.85f*Ease(0,.067f)-2.18f*Ease(.067f,.206f)
                +.49f*Ease(.206f,.28f)-.16f*Ease(.28f,.45f)
                -.42f*(Ease(7.82f,7.9f)-Ease(7.9f,GunCycle.Reload));
        }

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
            new(battery.Centre(gun),battery.Guns[gun],battery.ReloadTime,battery.Length(gun));
        internal static GunLoading British(PatrolBattery battery,int gun) =>
            new(PatrolBattery.Pivot(gun),battery.Guns[gun],GunCycle.Reload,GunBattery.Reach);

        internal static GunLoading Naval(Shipwright.WarshipPlan.Gun port,in GunBattery.State gun) =>
            new(port.at,gun,GunCycle.Reload,GunBattery.Reach*port.scale,port.scale,port.bow);

        internal GunLoading(Vector3 pivot,in GunBattery.State gun,float duration,float reach,float size=1,bool bow=false)
        {
            float t=Time=Clock(gun.Remaining,duration);
            float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            // Approach from the wider part of the deck, clear of the rolling wheels.
            int rail=pivot.x<0 ? -1 : 1;
            scale=size;
            Side=bow || pivot.z>0 ? rail : -rail;
            var mount=Quaternion.Euler(0,bow ? 0 : rail*90,0);
            forward=mount*Vector3.forward;
            right=mount*Vector3.right;
            Return=Ease(5.99f,6.83f)-Ease(7.61f,8);
            Push=Ease(6.52f,6.84f)-Ease(7.68f,7.9f);
            Across=Ease(.025f,.48f)-Ease(7.48f,GunCycle.Reload);
            Step=Ease(.46f,2.04f)-Ease(6.72f,7.77f);
            float work=Ease(.49f,1.93f)-Ease(7.67f,7.99f);
            Traverse=gun.Traverse*(1-work);
            Elevation=Mathf.Lerp(gun.Elevation,4,work)+PitchKick(t);
            Recoil=Travel(t,reach,true);
            var bed=mount*Quaternion.Euler(0,Traverse,0);
            carriage=pivot-bed*Vector3.forward*Recoil;
            var bore=bed*Quaternion.Euler(-Elevation,0,0);
            Muzzle=carriage+bore*Vector3.forward*reach;

            // Take the rammer from beside the port, swing the head in line,
            // seat the load, draw back 24 cm for a second tamp, then withdraw.
            float lift=Ease(Lift,Align)-Ease(Clear,SetDown);
            // Take up the slack slowly. Let the head rebound a little after
            // impact, leaving a distinct pause before the shorter second push.
            Drive=.18f*Ease(Align,4.42f)+.78f*Ease(4.29f,4.72f)
                -.027f*Ease(4.72f,4.8f)-.48f*Ease(4.86f,5.15f)
                +.547f*Ease(5.16f,5.39f)-Ease(Withdraw,Clear);
            Grip=Ease(2.34f,3.02f)-Ease(SetDown,6.75f);
            Seat=Ease(1.11f,1.7f)-Ease(2.34f,2.86f);
            // Bring the head clear of the lip before swinging across the bore.
            float align=Ease(3.78f,Align)-Ease(Clear,6.28f);
            float clear=Ease(Lift,3.84f)-Ease(6.24f,SetDown);
            float swing=4*lift*(1-lift);
            Axis=bore*Quaternion.Euler(-8*(1-lift)+4*swing,-Side*6*(1-align),0);
            Rod=Muzzle+bore*new Vector3(Side*.22f*(1-align),.093f*swing-.178f*(1-lift),
                .055f-.52f*Drive-.38f*(1-clear))+Axis*Vector3.forward*(RodLength*.5f);
            // Carry the ball around the rim. Clear the muzzle plane before
            // crossing the bore so the ball never has to pass through iron.
            float raise=Ease(1.43f,1.99f);
            float offer=Ease(1.83f,2.25f);
            Ball=Muzzle+bore*new Vector3(Side*(.264f-.264f*offer),
                (.215f*raise-.11f*(1-raise))*(1-offer),
                .138f-.34f*(1-raise)-.35f*Ease(2.28f,2.8f));
            // Lower the staff along the cheek as the gunner moves aft, then
            // turn the hips outboard and plant beside the rear truck.
            Rod-=(forward*(.14f+(reach+.24f+.83f*size)*Return)+Vector3.down*.08f)*Ease(Clear,SetDown);
            Facing=bed*Quaternion.Euler(0,-Side*Mathf.Lerp(90,31,Return),0);
            Stance=pivot+forward*.14f+right*(Side*.63f)-Vector3.up*(size*.79f);
            Shift=Side*(.018f+.194f*clear-.353f*Drive);
        }

        internal Vector3 Feet(Vector3 post)
        {
            // Step back from the breech first, then pass alongside the wheels.
            // Use the same offset when testing incoming shots against the crew.
            float back=Mathf.SmoothStep(0,1,Time/.18f)-Mathf.SmoothStep(0,1,(Time-.36f)/.42f);
            float outside=Mathf.SmoothStep(0,1,(Time-.07f)/.37f)-Mathf.SmoothStep(0,1,(Time-.57f)/.83f);
            outside+=Mathf.SmoothStep(0,1,(Time-6.83f)/.42f)-Mathf.SmoothStep(0,1,(Time-7.49f)/.46f);
            // Opposing crews can recoil together. Keep each gunner on
            // their own side of the centreline until clear of the breech.
            float room=Mathf.Max(0,Mathf.Abs(Vector3.Dot(post,forward))-CharacterBody.Spacing*.5f);
            post-=forward*(back*Mathf.Min(.36f,room));
            post+=right*(Vector3.Dot(Stance-post,right)*Across+Side*outside*.23f);
            post+=forward*(Vector3.Dot(Stance-post,forward)*Step);
            // Stay on the actual gun deck, including decks below the water datum.
            post.y=Mathf.Lerp(post.y,Stance.y,Step);
            var plant=carriage+right*(Side*(.34f*scale+.35f))-forward*(.7f*scale+.28f);
            plant.y=Stance.y;
            return Vector3.Lerp(post,plant,Return);
        }

        // The forward hand bears on the cheek, the trailing palm on its heel.
        internal Vector3 Cheek(int hand)
        {
            var bed=Quaternion.AngleAxis(Traverse,Vector3.up);
            bool front=hand==Side;
            return carriage+bed*(right*(Side*(front ? .355f : .29f))-
                forward*(front ? .37f : .73f)-Vector3.up*(front ? .085f : .175f))*scale;
        }

        internal static float GripPoint(int side,int hand) => side==hand ? .385f : .055f;
        internal Vector3 Handle(int hand) => Rod+Axis*Vector3.forward*GripPoint(Side,hand);
    }
}
