using UnityEngine;

namespace PirateGame
{
    // Red Jackal v01. Metres from the mast. +Z forward, +X starboard, Y up.
    public static class DeckLayout
    {
        public const float Stern = -10.5f, Bow = 8.5f, Hold = -2.32f;
        public const float Speed = 4.5f;
        const float Gravity = 20f;
        public const byte Jump = 1, Ladder = 2;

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

        // Shoulder clearance is included in these bounds. The ladder owns the hatch opening.
        // The low four bits represent empty guns in station order. Bit four clears the hold bay.
        public static bool StationClear(float x,float z,bool below,int empty)
        {
            if (below) return (empty & 16)!=0 || x>=-.49f || z<=-4.45f || z>=-1.47f;
            int side=x<0 ? 0 : 2;
            if (Mathf.Abs(z+4.65f)<.85f && Mathf.Abs(x)>.91f) return (empty & (1<<side))!=0;
            if (Mathf.Abs(z-4.1f)<.665f && Mathf.Abs(x)>.627f) return (empty & (2<<side))!=0;
            return true;
        }

        static bool Clear(float x, float z, bool below, int empty)
        {
            if (!StationClear(x,z,below,empty)) return false;
            float side = Mathf.Abs(x);
            if (below)
            {
                if (z < -6.43f || z > 3.24f || side > .68f * WidthAt(z) - .39f) return false;
                if (x*x + z*z < .59f*.59f) return false;
                if (z > 1.44f && z < 3.18f && side < .81f) return false;
                if (x < -.33f && z < -5.04f) return false; // casks
                if (z > 2.94f && x < -.16f) return false;
                // The forward chest and stores end the walking lane.
                return true;
            }
            if (z < Stern + .42f || z > 7.63f || side > WidthAt(z) - .49f) return false;
            if (z < -7.15f && side > (z < -7.63f ? 1.003f : .84f)) return false;
            if (z > -9.23f && z < -8.13f && side < .86f) return false; // wheel
            if (x*x + z*z < .73f*.73f) return false;
            if (z > .58f && z < 3.26f && side < 1.2f) return false;
            if (z > 6.31f && side < .5f) return false; // bowsprit bitts
            return true;
        }

        public static bool NearLadder(Vector3 p)
        {
            if (p.y == Hold)
                return p.z >= .67f && p.z <= 1.44f && Mathf.Abs(p.x) <= 1.19f;
            return p.y == 0 && p.z >= .48f && p.z <= 3.93f && Mathf.Abs(p.x) <= 1.8f;
        }

        // Simulated on the server or by offline play. No camera, mesh or physics dependency.
        public struct Motion
        {
            float vertical;
            byte pressed;
            bool below;
            int stage;
            static readonly Vector3 Top = new(0, .19f, 2.52f);
            static readonly Vector3 Landing = new(0, Hold, 1.23f);
            static readonly Vector3 Exit = new(0, 0, 3.6f);

            public bool Climbing => stage != 0;

            void Climb(ref Vector3 feet, float dt)
            {
                Vector3 goal = stage == 3 ? Landing : stage == 1 ? Top : below ? Exit : Landing;
                feet = Vector3.MoveTowards(feet, goal, dt * 2.25f);
                if (feet != goal) return;
                feet = goal;
                if (stage == 3) stage = 1;
                else if (stage == 1) stage = 2;
                else
                {
                    below = !below;
                    stage = 0;
                }
            }

            public void Step(ref Vector3 feet, Vector3 direction, byte buttons, float dt, int empty = 0)
            {
                int down = buttons & ~pressed;
                pressed = buttons;
                if (!Climbing && (down & Ladder) != 0 && NearLadder(feet))
                {
                    stage = below ? 3 : 1;
                    vertical = 0;
                }
                if (Climbing)
                {
                    Climb(ref feet, dt);
                    return;
                }

                float oldFloor = below ? Hold : Floor(feet.z);
                bool grounded = feet.y <= oldFloor;
                // Resolve each axis separately so diagonal input slides along obstructions.
                Vector3 delta = direction * (Speed * dt);
                if (Clear(feet.x + delta.x, feet.z, below, empty)) feet.x += delta.x;
                if (Clear(feet.x, feet.z + delta.z, below, empty)) feet.z += delta.z;
                float floor = below ? Hold : Floor(feet.z);
                if (grounded && (down & Jump) != 0 && !below) vertical = 5.2f;
                else if (grounded) feet.y = floor;
                vertical -= Gravity * dt;
                feet.y = Mathf.Max(floor, feet.y + vertical * dt);
                if (feet.y == floor) vertical = 0;
            }
        }
    }
}
