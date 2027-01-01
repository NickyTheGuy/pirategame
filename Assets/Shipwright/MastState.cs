using Unity.Netcode;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Two bits per mast, ordered stern to bow like FleetSpars. The same
    // second blow leaves a pirate mast tethered but parts a naval one.
    internal struct MastState : INetworkSerializeByMemcpy
    {
        internal const float Hinge = 2.35f;
        byte damage;
        internal readonly int Hits(int index) => (damage >> (2*index)) & 3;
        internal readonly bool Damaged => damage!=0;
        internal readonly bool Matches(MastState other) => damage==other.damage;
        internal readonly bool Broken => (damage & 0x2a)!=0;
        internal readonly float Lean(int index) => Hits(index) switch { 1=>3, 2=>9, _=>0 };
        internal bool Strike(int index)
        {
            if(Hits(index)>=2) return false;
            damage+=(byte)(1 << (2*index));
            return true;
        }

        internal void Mend(int index) => damage &= (byte)~(3 << (2*index));

        // Fitted ships have two damage groups. A three-master shares
        // its after canvas between main and mizzen. The small Spanish
        // rigs have just one group. Each remaining support contributes.
        internal readonly float Drive(int slice,bool fore,bool friendly)
        {
            if(!Damaged) return 1;
            int count=FleetSpars.On(slice).Length;
            bool split=count>1 && (slice<9 || slice>=12);
            int start=split && fore ? count-1 : 0;
            int end=split && !fore ? count-1 : count;
            float sum=0;
            for(int i=start;i<end;i++)
                sum+=friendly ? 1-.3f*Hits(i) : Hits(i)==2 ? 0 : 1;
            return sum/(end-start);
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
