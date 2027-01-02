using UnityEngine;

namespace PirateGame.Shipwright
{
    // Use the voyage's deck-space strike, never a render frame, world pose,
    // list offset in a shader buffer or Unity's shared random stream.
    internal static class TimberVariation
    {
        internal static int Seed(int id,Vector3 point)
        {
            unchecked
            {
                uint bits=(uint)id*0x9e3779b9u;
                bits^=(uint)Mathf.RoundToInt(point.x*64)*73856093u;
                bits^=(uint)Mathf.RoundToInt(point.y*64)*19349663u;
                bits^=(uint)Mathf.RoundToInt(point.z*64)*83492791u;
                bits^=bits>>16;
                bits*=0x7feb352du;
                bits^=bits>>15;
                return (int)(bits & 65535);
            }
        }

        internal static Vector2 Grain(int id,Vector3 point)
        {
            int seed=Seed(id,point);
            return new Vector2(seed & 255,seed >> 8)/255f;
        }

        // Only blind dents get a different silhouette. Through holes keep
        // the shared clearance profile that later shots pass through.
        internal static float Chip(int seed,float y,int side)
        {
            float taper=((seed&15)/15f-.5f)*.32f;
            float slope=((seed>>4&15)/15f-.5f)*.46f;
            float step=(seed>>8&15)/15f-.5f;
            float lip=(side>0 ? seed>>12 : seed>>6)&15;
            float bite=Mathf.Max(0,1-Mathf.Abs(y-step)*4);
            return 1+taper+side*slope*y+bite*(lip/15f-.5f)*.46f;
        }
    }
}
