using UnityEngine;

namespace PirateGame.Shipwright
{
    // Fitted warships have several separate sheets per sail group. Store
    // the impact in the unreefed model's coordinates, in sixteenths of a
    // metre, in the same four bytes used for an original brig's panel/UV.
    internal static class TornCanvas
    {
        internal const float Naval=1.55f, Pirate=1.4f; // nominal radius squared

        internal static uint Pack(Vector3 p)
        {
            uint x=(uint)Mathf.Clamp(Mathf.RoundToInt(p.x*16)+512,0,1023);
            uint y=(uint)Mathf.Clamp(Mathf.RoundToInt(p.y*16)+128,1,2047);
            uint z=(uint)Mathf.Clamp(Mathf.RoundToInt(p.z*16)+1024,0,2047);
            return x<<22 | y<<11 | z;
        }

        internal static Vector3 Point(uint cut)=>new Vector3(
            (int)(cut>>22)-512,(int)(cut>>11&2047)-128,(int)(cut&2047)-1024)/16;

        // See ClothRim in FleetRig.hlsl. Split along the warp, then across
        // a few uneven rows of weft. Keep the edge stable as the yard moves.
        static float Wave(float x)=>Mathf.Abs(Mathf.Repeat(x,1)-.5f)*4-1;

        internal static bool Clear(Vector3 p,Vector3 centre,float area,float radius)
        {
            Vector3 d=p-centre;
            if(d.sqrMagnitude>area*2.4f || radius*radius>=area) return false;
            float s=d.x+.79f*d.z+.17f*d.y;
            float split=Wave(s*1.73f+centre.y)*.22f + Wave(s*5.37f+centre.z)*.115f +
                Wave(s*16.8f)*.062f + Wave(d.y*3.9f+centre.x)*.11f;
            float edge=d.x*d.x+d.z*d.z+.76f*d.y*d.y+.12f*Mathf.Abs(d.y*s);
            float bore=Mathf.Sqrt(area)-radius;
            return edge-split<bore*bore;
        }
    }
}
