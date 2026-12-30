using UnityEngine;

namespace PirateGame
{
    // Red Jackal v01. Metres from the mast. +Z forward, +X starboard, Y up.
    public static class DeckLayout
    {
        public const float Stern = -10.5f, Bow = 8.5f, Hold = -2.32f;
        public const float Speed = 4.5f;
        internal const float SprintFactor = 1.4f, CrouchFactor = .5f;
        internal const float CrouchDrop = .48f, CrouchSeconds = .18f; // metres, seconds to duck or rise
        const float Gravity = 20f;
        public const byte Jump = 1, Sprint = 2, Crouch = 128;

        public static float WidthAt(float z)
        {
            if (z < -.75f)
                return 2.85f - 1.44f * Mathf.Pow((-.75f - z) / 9.75f, 1.94f);
            float t = (z + .75f) / 9.25f;
            return 2.85f - 2.73f * (.26f * t * t + .74f * Mathf.Pow(t, 2.8f));
        }

        public static Vector3 Spawn(ulong id)
        {
            int slot = (int)((id - 1) % 6);
            return new Vector3(slot % 2 == 0 ? -.8f : .8f, 0, -6.1f + slot / 2 * 1.55f);
        }

        static float Floor(float z) => z < -7.63f ? .45f : z < -7.15f ? .225f : 0;

        // Shoulder clearance is included in these bounds.
        // The low four bits represent empty guns in station order. Bit four clears the hold bay.
        public static bool StationClear(float x,float z,bool below,int empty)
        {
            if (below) return (empty & 16)!=0 || x>=-.49f || z<=-4.45f || z>=-1.47f;
            int side=x<0 ? 0 : 2;
            if (Mathf.Abs(z+4.65f)<.85f && Mathf.Abs(x)>.91f) return (empty & (1<<side))!=0;
            if (Mathf.Abs(z-4.1f)<.665f && Mathf.Abs(x)>.627f) return (empty & (2<<side))!=0;
            return true;
        }

        internal static bool RoomToFall(Vector3 feet,Vector3 direction,Boarding rig=default,int empty=0,uint broken=0)
        {
            bool below=feet.y<-.5f;
            float level=Mathf.Max(Floor(feet.z),rig.Footing(feet.x,feet.z));
            for(int i=1;i<=3;i++)
            {
                var p=feet+direction*(i*.44f);
                if(!Clear(p.x,p.z,below,empty,broken:broken)) return false;
                if(!below && (Mathf.Abs(level-Mathf.Max(Floor(p.z),rig.Footing(p.x,p.z)))>.08f ||
                    (Mathf.Abs(p.x)<HalfWidth && p.z>Lip && p.z<Rim))) return false;
            }
            return true;
        }

        internal static bool Clear(float x, float z, bool below, int empty, Vector3? from=null,uint broken=0)
        {
            if (!StationClear(x,z,below,empty)) return false;
            float side = Mathf.Abs(x);
            if (below)
            {
                if (z < -6.43f || z > 3.24f || side > .68f * WidthAt(z) - .39f) return false;
                if (x*x + z*z < .59f*.59f) return false;
                if (z > Foot && z < 3.18f && side < HalfWidth) return false;
                if (x > .66f && z > -4.38f && z < -1.29f) return false; // prize rack
                if (x < -.33f && z < -5.04f) return false; // casks
                if (z > 2.94f && x < -.16f) return false;
                // The forward chest and stores end the walking lane.
                return true;
            }
            if (z < Stern + .42f || z > 7.63f || side > WidthAt(z) - .49f) return false;
            if (z < -7.15f && side > (z < -7.63f ? 1.003f : .84f)) return false;
            if (z > -9.23f && z < -8.13f && side < .86f) return false; // wheel
            if (x*x + z*z < .73f*.73f) return false;
            if (z > 6.31f && side < .5f) return false; // bowsprit bitts
            var at=new Vector3(x,Floor(z),z);
            return !Shipwright.StorePlan.Pirate(1).Blocks(from ?? at,at,broken);
        }

        // Walkable slope through the rungs, leaving the aft end open for a drop.
        public const float HatchInset = .14f;
        const float HalfWidth = .79f-HatchInset, Lip = .96f, Foot = 1.55f, Rim = 2.94f;
        internal static bool Opening(float x, float z) => Mathf.Abs(x) < HalfWidth && z >= Lip && z < Rim;
        internal static float Stair(float z) => Mathf.Lerp(Hold, 0, Mathf.InverseLerp(Foot, Rim, z));

        public struct Motion
        {
            float vertical;
            internal float Air { get; private set; }
            QuarterVault vault;
            internal bool Airborne => vertical!=0 || vault.Active;
            byte pressed;
            internal System.Func<Vector3,Vector3,bool> Blocked;
            internal BoardingDeck Crossing;
            internal uint BrokenStores;

            // Below the rim the sides are solid. Enter the stairs from the lower landing,
            // or step off any edge of the opening above.
            bool CanMove(Vector3 from, float x, float z, int empty)
            {
                // Approach the steps from below. Passing beside a high tread
                // must not lift a sailor straight up to the rail.
                if(from.y>=0 && Mathf.Abs(z-Boarding.Lane)<=Boarding.HalfWidth &&
                    Mathf.Abs(from.z-Boarding.Lane)>Boarding.HalfWidth &&
                    Mathf.Abs(x)<=Boarding.Rail && Boarding.StepHeight(x)>from.y+.28f) return false;
                if(Crossing.Fight.Bridged && (from.y>=0 || Crossing.Away(from)))
                {
                    // Keep the return path open, but stop new outbound trips.
                    int side=Crossing.Fight.Side;
                    if(Crossing.Fight.Recalling && from.x*side<=Boarding.Rail && x*side>Boarding.Rail)
                        return false;
                    if(Crossing.Floor(new Vector3(x,from.y-Air,z),out float landing))
                    {
                        if((Crossing.Won || Crossing.Fight.Plan!=null) && from.x*Crossing.Fight.Side>Crossing.End.x*Crossing.Fight.Side &&
                           Mathf.Abs(landing-Surface(from))>.34f) return false;
                        return true;
                    }
                    if(Crossing.Away(from) && from.x*Crossing.Fight.Side>2.14f) return false;
                }
                if (from.y >= 0) return Clear(x,z,false,empty,from,BrokenStores);
                if (Opening(x,z))
                {
                    if (Opening(from.x,from.z)) return true;
                    return z <= Foot;
                }
                return from.y == Hold && Clear(x,z,true,empty);
            }

            // When a sailor steps off the hatch rim the deck below may be
            // clear at eye level but occupied where the boots will land.
            // Sweep the same stride at the destination tread as well. Use
            // the usual exit rule so a crowded landing can still open up.
            bool Occupied(Vector3 from,Vector3 to)
            {
                if(Blocked==null) return false;
                if(Blocked(from,to)) return true;
                if(!Opening(to.x,to.z) || Crossing.Away(to)) return false;
                float ground=Stair(to.z);
                if(to.y<=ground+.001f) return false;
                if(!Opening(from.x,from.z))
                {
                    to.y=ground;
                    return Blocked(to,to);
                }
                from.y=to.y=ground;
                return Blocked(from,to);
            }

            internal float Surface(Vector3 p)
            {
                if((p.y>=0 || Crossing.Away(p)) && Crossing.Floor(p-Vector3.up*Air,out float height)) return height;
                if (Opening(p.x,p.z)) return Stair(p.z);
                return p.y < 0 ? Hold : Mathf.Max(Floor(p.z),Crossing.Fight.Footing(p.x,p.z));
            }

            public void Step(ref Vector3 feet, Vector3 direction, byte buttons, float dt, int empty = 0,
                Vector3 impulse=default)
            {
                int down = buttons & ~pressed;
                pressed = buttons;
                bool riding=Crossing.Away(feet);
                bool grounded = feet.y <= Surface(feet) || riding && vertical==0;
                bool stairs = Opening(feet.x,feet.z);
                bool crouching = (buttons & Crouch) != 0;
                bool leap=grounded && !crouching && (down & Jump)!=0;
                if(vault.Step(ref feet,direction,leap,dt,Crossing,null,Blocked))
                {
                    vertical=Air=0;
                    return;
                }
                float speed = Speed * (crouching ? CrouchFactor : (buttons & Sprint) != 0 ? SprintFactor : 1);
                Vector3 delta = direction * (speed * dt)+impulse;
                // A high rail sweeps fore and aft with the roll. Follow the
                // actual plank when walking straight across, in either direction.
                if(Crossing.Fight.Bridged && Crossing.Fight.Plan!=null && impulse==Vector3.zero &&
                    Mathf.Abs(delta.z)<Mathf.Abs(delta.x)*.2f)
                {
                    var near=Crossing.Fight.Near;
                    float along=Mathf.InverseLerp(near.x,Crossing.End.x,feet.x);
                    float nextAlong=Mathf.InverseLerp(near.x,Crossing.End.x,feet.x+delta.x);
                    if(along!=nextAlong && Mathf.Abs(feet.z-Crossing.Plank(along).z)<=Boarding.HalfWidth)
                        delta.z=Crossing.Plank(nextAlong).z-Crossing.Plank(along).z;
                }
                if(grounded && !riding && Mathf.Abs(feet.x)<HalfWidth && delta.z!=0)
                {
                    // Nine treads in just 1.39 m. Keep the climb tied to the
                    // same physical feet on host and client. Ease into the
                    // first step from either deck and preserve small inputs.
                    bool climbing=stairs && feet.z>=Foot;
                    float lip=climbing ? 0 :
                        feet.y==Hold && delta.z>0 && feet.z<Foot ? Foot-feet.z :
                        feet.y>=0 && delta.z<0 && feet.z>=Rim ? feet.z-Rim : 1;
                    if(lip<.31f)
                    {
                        float cap=dt*(.545f+.045f*Mathf.Abs(direction.z*speed));
                        float advance=delta.z-impulse.z;
                        float step=Mathf.Clamp(advance*.52f,-cap,cap)+impulse.z*.52f;
                        delta.z=Mathf.Lerp(step,delta.z,Mathf.SmoothStep(0,1,lip/.31f));
                    }
                }
                if (delta.x != 0 && CanMove(feet,feet.x+delta.x,feet.z,empty) &&
                    !Occupied(feet,feet+Vector3.right*delta.x)) feet.x += delta.x;
                float next = feet.z + delta.z;
                // A grounded step over the last tread clears the forward coaming.
                var candidate = feet;
                if (stairs && grounded && next >= Rim && feet.z >= Foot) candidate.y = 0;
                if (delta.z != 0 && CanMove(candidate,feet.x,next,empty) &&
                    !Occupied(feet,candidate+Vector3.forward*delta.z))
                    feet = candidate+Vector3.forward*delta.z;
                float floor = Surface(feet);
                if (leap && (riding ? Crossing.There(feet).y>=-.04f : feet.y>=0)) vertical = 5.2f;
                else if (grounded && (stairs || riding || floor >= feet.y - .23f)) feet.y = floor;
                vertical -= Gravity * dt;
                feet.y = Mathf.Max(floor, feet.y + vertical * dt);
                if (feet.y == floor) vertical = 0;
                Air=feet.y-floor;
            }
        }
    }
}
