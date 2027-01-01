using UnityEngine;

namespace PirateGame.Gunnery
{
    // One deck-local pose for the mount, the two hands and the sailor's body.
    // The gun runs in and levels for loading, then returns to the live aim.
    internal readonly struct GunLoading
    {
        internal const float RodLength=1.12f;
        internal const float Offer=1.47f;
        // Key times on the original eight-second animation. Lock the palms before
        // lifting the shaft and keep them in place until it is set down.
        internal const float End=8f, RunIn=.64f;
        internal const float Lift=3.48f, Align=4.12f, Withdraw=5.421f, Clear=5.845f, SetDown=6.5f;
        internal const float OpenHand=30;
        internal readonly float Time, Traverse, Elevation, Recoil, Grip, Seat, Drive, Across, Step, Shift;
        internal readonly int Side;
        internal readonly Vector3 Rod, Ball, Stance, Muzzle;
        internal readonly Quaternion Axis, Facing;
        internal readonly float Push, Return;
        readonly Vector3 forward, right, carriage;
        readonly float scale;
        readonly Vector3 station;
        readonly float barrel,azimuth,tilt,girth;
        readonly bool atBow,fleet;
        internal readonly float HeightOffset;
        internal readonly bool Pirate;
        // Do not walk away with the staff in hand or after planting for the heave.
        internal static bool CanCross(float remaining,float duration)
        {
            float t=Clock(remaining,duration);
            return t>=.54f && t<2.92f || t>=5.84f && t<6.04f;
        }

        // Keep recoil in real time. Stretch the crew, tools and carriage
        // together from the start of the roll until the gun is ready.
        internal static float Clock(float remaining,float duration)
        {
            float age=duration-remaining;
            return age<=RunIn ? Mathf.Max(0,age) :
                Mathf.Lerp(RunIn,End,Mathf.InverseLerp(RunIn,duration,age));
        }

        // Convert a pose or sound cue back to seconds since firing.
        internal static float Elapsed(float poseTime,float duration) =>
            poseTime<=RunIn ? poseTime : Mathf.Lerp(RunIn,duration,Mathf.InverseLerp(RunIn,End,poseTime));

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
            return distance*(1-outboard)+.011f*(Ease(7.89f,7.94f)-Ease(7.94f,End));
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
                -.42f*(Ease(7.82f,7.9f)-Ease(7.9f,End));
        }

        // The breeching takes up, rings through the eye bolts and dies away.
        // These are two phases of the same travelling wave. Pin both ends
        // of the line with 4*u*(1-u) when sampling it on the CPU or GPU.
        internal static Vector2 Snap(float t)
        {
            if(t<=.064f || t>=.67f) return default;
            float time=t-.064f;
            float build=Mathf.Min(1,time*8);
            float fade=1-time/.606f;
            float pull=.103f*build*build*fade*fade;
            float phase=31*(time-.09f);
            return new Vector2(Mathf.Sin(phase+.91f)*pull,Mathf.Sin(phase-.91f)*pull);
        }

        // Artist-space wheel centres shared by the original meshes and the
        // packed naval rigs. The .186 m envelope allows for vertex welding,
        // while missing the iron straps just above the forward axle.
        internal const float Rear=-.556f, Front=.285f, Height=-.606f, Radius=.18f;
        internal static byte Truck(float y,float z,float size)
        {
            float up=y-Height*size;
            float fore=z-(z>0 ? Front : Rear)*size;
            return up*up+fore*fore<.186f*.186f*size*size ? (byte)(z>0 ? 5 : 6) : (byte)0;
        }

        internal static void Mount(in GunBattery.State gun,float t,float reach,
            out float yaw,out float elevation,out float recoil)
        {
            float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float work=Ease(.22f,1.25f)-Ease(7.67f,7.99f);
            yaw=gun.Traverse*(1-work);
            elevation=Mathf.Lerp(gun.Elevation,4,work)+PitchKick(t);
            recoil=Travel(t,reach,true);
        }

        // The hand nearest the muzzle finishes seating the ball first.
        // The butt hand closes first, then the other hand joins the grip.
        internal float Fingers(int hand)
        {
            float t=Time;
            float delay=hand==-Side ? .075f : 0;
            float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float open=Ease(2.43f+delay,2.9f+delay)-Ease(7.08f,7.48f);
            float wrap=Ease(3.04f+delay,Lift-.09f+delay)-Ease(SetDown+delay,SetDown+.17f+delay);
            return OpenHand*open+(100-OpenHand)*wrap;
        }

        internal Shipwright.MatchStroke Match(Transform deck)
        {
            if(!Shipwright.MatchStroke.InHand(Time)) return default;
            var axis=Quaternion.LookRotation(PushForward)*Quaternion.Euler(-Elevation,0,0);
            var offset=GunEffects.VentOffset(barrel/GunBattery.Reach,girth,!Pirate);
            // Fire with the outboard hand, keeping the arm alongside the breech.
            return new Shipwright.MatchStroke(deck,carriage,axis,offset,Time,Side>0);
        }

        internal static GunLoading Jackal(GunBattery battery,int gun,GunBattery.State? display=null) =>
            new(battery.Centre(gun),display ?? battery.Guns[gun],battery.ReloadTime,battery.Length(gun),
                pirate:true,diameter:battery.Scale[gun].z);
        internal static GunLoading British(PatrolBattery battery,int gun,GunBattery.State? display=null) =>
            new(PatrolBattery.Pivot(gun),display ?? battery.Guns[gun],GunCycle.Reload,GunBattery.Reach);

        internal static GunLoading Naval(Shipwright.WarshipPlan.Gun port,in GunBattery.State gun) =>
            new(port.at,gun,GunCycle.Reload,GunBattery.Reach*port.scale,port.scale,port.bow,naval:true,lane:port.lane);

        // The chocks ride the carriage, clear of the side tackle and the
        // gunner's knees. Pitch the barrel independently of the staff.
        internal static Quaternion Bearing(Vector3 pivot,out int side,bool bow=false,int lane=0)
        {
            int rail=pivot.x<0 ? -1 : 1;
            side=lane!=0 ? lane : bow || pivot.z>0 ? rail : -rail;
            return Quaternion.Euler(0,bow ? 0 : rail*90,0);
        }

        internal static Vector3 Chocks(int side,float size) => new Vector3(.413f*side,-.041f,.079f)*size;

        internal GunLoading(Vector3 pivot,in GunBattery.State gun,float duration,float reach,float size=1,bool bow=false,bool pirate=false,bool naval=false,int lane=0,float diameter=1)
        {
            float t=Time=Clock(gun.Remaining,duration);
            station=pivot; barrel=reach; azimuth=gun.Traverse; tilt=gun.Elevation;
            atBow=bow; fleet=naval;
            float Ease(float a,float b) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            // Approach from the wider part of the deck, clear of the rolling wheels.
            scale=size;
            girth=pirate ? diameter : size;
            HeightOffset=.79f*(size-1);
            Pirate=pirate;
            var mount=Bearing(pivot,out Side,bow,lane);
            forward=mount*Vector3.forward;
            right=mount*Vector3.right;
            Return=Ease(SetDown,6.92f)-Ease(7.78f,8);
            Push=Ease(6.73f,6.94f)-Ease(7.73f,7.91f);
            Across=Ease(.015f,.43f)-Ease(7.76f,End);
            Step=Ease(.46f,1.76f)-Ease(7.77f,8);
            Mount(gun,t,reach,out Traverse,out Elevation,out Recoil);
            var bed=mount*Quaternion.Euler(0,Traverse,0);
            carriage=pivot-bed*Vector3.forward*Recoil;
            var rest=carriage+bed*Chocks(Side,size);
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
            Grip=Ease(2.34f,2.9f)-Ease(SetDown,SetDown+.21f);
            Seat=Ease(1.11f,1.7f)-Ease(2.34f,2.86f);
            // Bring the head clear of the lip before swinging across the bore.
            float align=Ease(3.83f,Align)-Ease(Clear,6.12f);
            float clear=Ease(Lift,4.015f)-Ease(5.98f,SetDown);
            float swing=4*lift*(1-lift);
            Axis=Quaternion.Slerp(bed,bore,lift)*Quaternion.Euler(-6*swing,Side*3*swing,0);
            var atBore=Muzzle+bore*Vector3.forward*(.055f+RodLength*.5f-.52f*Drive);
            var path=atBore-rest;
            Rod=rest+forward*(Vector3.Dot(path,forward)*clear)
                +right*(Vector3.Dot(path,right)*align)+Vector3.up*(path.y*lift+.14f*swing);
            // Carry the ball around the rim. Clear the muzzle plane before
            // crossing the bore so the ball never has to pass through iron.
            float raise=Ease(1.43f,1.99f);
            float offer=Ease(1.83f,2.25f);
            float scoop=1-Ease(Offer,1.83f);
            Ball=Muzzle+bore*new Vector3(Side*(.264f*(1-offer)+.36f*scoop),
                (.21f*raise+.092f*(1-raise))*(1-offer)-HeightOffset*scoop,
                .138f-.34f*(1-raise)-.35f*Ease(2.28f,2.8f));
            // Step in to serve the bore, back out to the chocks, then turn
            // outboard only after putting the weight of the staff down.
            Facing=bed*Quaternion.Euler(0,-Side*Mathf.Lerp(90,24,Return),0);
            float width=bow ? 1.01f : naval ? 1.213f : pirate ? 1.12f : 1.235f;
            float inboard=Ease(1.33f,1.93f)-Ease(2.48f,2.98f)+align;
            width=Mathf.Lerp(width,.97f+.37f*(size-1),Grip);
            width=Mathf.Lerp(width,.845f-.033f*Seat,inboard);
            float rackStep=Ease(2.34f,2.99f)-clear;
            Stance=pivot+forward*(-.025f+.24f*clear-.121f*Drive-.053f*Seat+(.28f-Recoil)*rackStep)
                +right*(Side*width)-Vector3.up*(size*.79f);
            Shift=Side*(.027f+.224f*clear-.215f*Drive);
        }

        // Stay outside the running lines until past the rear axle. Turn in
        // behind the carriage only after the last foot has cleared the wheel.
        internal Vector3 Feet(Vector3 post)
        {
            float t=Time;
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float pass=Ease(.38f,.83f)-Ease(1.24f,1.86f);
            float back=Ease(SetDown,6.6f)-Ease(6.7f,6.91f);
            float turnIn=Ease(6.72f,6.93f);
            float home=Ease(7.83f,8);
            var plant=carriage+PushAxis*(Side*(.32f*scale+.331f))-
                PushForward*((Pirate ? .974f : .72f)*scale+.35f);
            var p=Vector3.Lerp(post,Stance,Step);
            float across=Vector3.Dot(Stance-post,right);
            p+=right*(across*(Across-Step)+Side*pass*.13f+Side*back*.105f);
            // Stay behind the actual (possibly traversed) rear wheel until
            // both boots have cleared the working side of the carriage.
            // Wait a half-step off the centreline with room behind the
            // breech. The first recoil then needs one short backward step.
            float ready=1-Ease(.04f,.56f)+Ease(7.69f,8);
            var waiting=right*(Side*.199f)-forward*.253f;
            p+=ready*waiting;
            if(t<1)
            {
                var bore=PushForward;
                float outside=Side*Vector3.Dot(p-carriage,PushAxis);
                float guard=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.68f*scale,1.04f*scale,outside));
                float depth=Vector3.Dot(carriage-p,bore);
                float retreat=(Pirate ? 1.412f : 1.308f)*scale;
                p-=bore*(Mathf.Max(0,retreat-depth)*guard*(1-Ease(.75f,1)));
            }
            p+=forward*(Vector3.Dot(plant-p,forward)*Ease(SetDown+.035f,6.88f));
            p+=right*(Vector3.Dot(plant-p,right)*turnIn);
            p.y=Mathf.Lerp(post.y,Stance.y,Step);
            p=Vector3.Lerp(p,post+waiting,home);
            // Close the last handspan inside the running lines only after
            // passing the axle. Use the same foot position for clearance,
            // the visible watch and the server's hit and traffic checks.
            float stepIn=.078f*(Ease(1.47f,1.94f)-Ease(5.856f,6.30f))+.074f*Push;
            p+=Facing*Vector3.forward*stepIn;
            // Take the weight off the palms before the barrel swings back to aim.
            float release=Ease(7.76f,7.91f)-Ease(7.92f,8);
            return p-PushForward*(.116f*release);
        }

        // Sample the next step on the existing eight-second work clock.
        // This never advances the battery or changes the live gun state.
        internal Pose Footing(Vector3 post,float seconds)
        {
            var sample=new GunBattery.State { Traverse=azimuth, Elevation=tilt, Remaining=End-seconds };
            var at=new GunLoading(station,sample,End,barrel,scale,atBow,Pirate,fleet,Side,girth);
            return new Pose(at.Feet(post),Quaternion.Slerp(
                Quaternion.LookRotation(forward)*Quaternion.Euler(0,azimuth,0),at.Facing,at.Step));
        }

        // The two rear-facing risers are at different heights on the
        // imported naval carriage and the pirate deck gun.
        internal Vector3 PushForward=>Quaternion.AngleAxis(Traverse,Vector3.up)*forward;
        internal Vector3 PushAxis=>Quaternion.AngleAxis(Traverse,Vector3.up)*right;
        internal Vector3 Cheek(int hand)
        {
            bool front=hand==Side;
            float depth=Pirate ? (front ? .6055f : .8183f) : (front ? .40f : .58f);
            // The second palm rests on the lower step. Allow for the
            // small difference between the two hand poses under load.
            float rear=Side>0 ? .3294f : .3275f;
            float drop=Pirate ? (front ? .228f : rear) : (front ? .225f : .345f);
            // The thumb of the mirrored lower hand sits nearer the truck.
            // Bring that palm in on its step while the wheel spins past.
            float bottom=Side>0 ? .251f : .247f;
            return carriage+(PushAxis*(Side*(Pirate ? (front ? .304f : bottom) : .305f))-
                PushForward*depth-Vector3.up*drop)*scale;
        }

        // A released, partially loaded gun remains inboard. To get to the
        // normal deck aisle first pass the heel on the working side of the lines.
        internal Vector3 AftCorner
        {
            get
            {
                var at=carriage-PushForward*((Pirate ? 1.04f : .76f)*scale+.49f)
                    +PushAxis*(Side*(Pirate ? 1.15f : 1.22f));
                at.y=Stance.y;
                return at;
            }
        }

        internal static float GripPoint(int side,int hand) => side==hand ? .385f : .055f;
        internal Vector3 Handle(int hand) => Rod+Axis*Vector3.forward*GripPoint(Side,hand);
    }
}
