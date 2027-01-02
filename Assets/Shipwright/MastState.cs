using Unity.Netcode;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Three bits per mast, stern to bow. Values 0–3 count hits,
    // 4 is the stump, 5 and 6 retain the first two complete rebuilds.
    internal struct MastState : INetworkSerializeByMemcpy
    {
        internal const float Hinge=2.35f;
        ushort damage;
        readonly int Value(int index) => damage>>(3*index)&7;
        internal readonly int Hits(int index) => Mathf.Min(4,Value(index));
        internal readonly int Stage(int index) => Mathf.Max(0,Value(index)-4);
        internal readonly bool Damaged => damage!=0;
        internal readonly bool Matches(MastState other) => damage==other.damage;
        internal readonly bool Broken => (damage & 0x124)!=0;
        internal readonly float Lean(int index) => Hits(index) switch { 1=>3, 2=>6, 3=>9, _=>0 };
        internal readonly float Power(int index) => Hits(index)==4 ? 0 : 1-.2f*Hits(index);
        internal readonly float Height(int index,float top) => Hits(index)<4 ? top :
            Hinge+(top-Hinge)*Stage(index)/3;

        internal bool Strike(int index)
        {
            if((uint)index>=3 || Hits(index)==4) return false;
            damage+=(ushort)(1<<(3*index));
            return true;
        }

        internal void Mend(int index)
        {
            if(Hits(index)==4 && Stage(index)<2) damage+=(ushort)(1<<(3*index));
            else damage=(ushort)(damage & ~(7<<(3*index)));
        }

        internal static float ClassicZ(int slice,int index,float y) => index==0
            ? (slice==0 ? -4.14f : slice==1 ? -6.14f : -4.61f)-.036f*y
            : (slice==0 ? 5.64f : slice==1 ? 7.17f : 8.41f)-.022f*y;

        // Low stock projecting ahead of the foremast belongs to the bow.
        // Keep the bowsprit, its lashings and its shot surface together.
        internal static bool Bowsprit(int slice,Vector3 p) =>
            p.z>FleetSpars.On(slice)[^1].Foot.z+4 && p.y<.4f*p.z;

        internal static int Nearest(int slice,Vector3 p)
        {
            var spars=FleetSpars.On(slice);
            float best=float.PositiveInfinity;
            int mast=0;
            for(int i=0;i<spars.Length;i++)
            {
                float gap=Mathf.Abs(p.z-Z(slice,i,p.y));
                if(gap>=best) continue;
                best=gap;
                mast=i;
            }
            return mast;
        }

        static float Z(int slice,int i,float y)
        {
            if(slice<3) return ClassicZ(slice,i,y);
            var spar=FleetSpars.On(slice)[i];
            return Mathf.Lerp(spar.Foot.z,spar.Head.z,y/spar.Head.y);
        }

        // Check the confirmed timber contact against the shaft, since
        // yards and deck fittings can share the mast's collision mesh.
        internal static int Shaft(int slice,Vector3 p)
        {
            if(p.y<.25f || Mathf.Abs(p.x)>.62f) return -1;
            int i=Nearest(slice,p);
            float dz=p.z-Z(slice,i,p.y);
            float head=FleetSpars.On(slice)[i].Head.y;
            float radius=Mathf.Lerp(slice<3 ? .44f : .62f,.25f,p.y/head);
            return p.y<=head+1 && p.x*p.x+dz*dz<=radius*radius ? i : -1;
        }
    }
}
