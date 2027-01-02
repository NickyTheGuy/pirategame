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

        // See ClothRim in FleetRig.hlsl. Sixteenth-metre centres and
        // binary fractions give the same thread offsets on CPU and GPU.
        static float Thread(float a,float b,float c)=>Mathf.Repeat((373*a+215*b+111*c)/64,1);
        static float Wave(float x)=>Mathf.Abs(Mathf.Repeat(x,1)-.5f)*4-1;

        internal static bool Clear(Vector3 p,Vector3 centre,float area,float radius)
        {
            Vector3 d=p-centre;
            float limit=area*2.4f-d.sqrMagnitude;
            if(limit<=0 || radius*radius>=area) return false;
            float x=Thread(centre.x,centre.y,centre.z);
            float y=Thread(centre.y,centre.z,centre.x);
            float z=Thread(centre.z,centre.x,centre.y);
            float across=d.x+.79f*d.z;
            float u=across+(.84f*x-.25f)*d.y;
            float v=d.y+(.46f*y-.23f)*across;
            float split=Wave(u*(1.36f+.74f*z)+y)*.22f + Wave(u*5.37f+z)*.115f +
                Wave(u*16.8f+x)*.062f + Wave(v*3.9f+x)*.11f;
            // Stretch one side and pull out a narrow tongue of warp or
            // weft. Taper both additions before the broad-phase boundary.
            float run=Mathf.Max(Mathf.Clamp01(1-7*Mathf.Abs(u)-1.6f*Mathf.Abs(d.z-.79f*d.x))*Mathf.Clamp01(.36f+v*(y-.5f)),
                Mathf.Clamp01(1-9*Mathf.Abs(v))*Mathf.Clamp01(.31f+u*(z-.5f)));
            float pull=.26f*(z-.5f)*(d.sqrMagnitude-2*d.y*d.y)+.22f*(x-.5f)*d.y+.18f*(y-.5f)*across;
            float edge=d.sqrMagnitude-.24f*d.y*d.y+.12f*Mathf.Abs(d.y*u)-split+
                (pull+.015f-.85f*run)*Mathf.Clamp01(limit*1.6f);
            if(radius==0) return edge<area;
            float bore=Mathf.Sqrt(area)-radius;
            return edge<bore*bore;
        }
    }
}
