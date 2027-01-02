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
        // Four compact polar coordinates per mast, in the straight shaft's
        // frame. Square-root height gives finer placement near the deck.
        // 64 angular steps, 1024 heights over 64 m (tallest spar is 55.7 m).
        struct Scars
        {
            ushort a,b,c,d;
            internal void Set(int hit,ushort point)
            {
                if(hit==0) a=point;
                else if(hit==1) b=point;
                else if(hit==2) c=point;
                else d=point;
            }
            internal readonly ushort Get(int hit) => hit switch { 0=>a,1=>b,2=>c,_=>d };
            internal readonly bool Same(Scars other) => a==other.a && b==other.b && c==other.c && d==other.d;
        }
        Scars first,second,third;
        readonly Scars Marks(int i) => i switch { 0=>first,1=>second,_=>third };
        void Store(int i,Scars marks)
        {
            if(i==0) first=marks;
            else if(i==1) second=marks;
            else third=marks;
        }

        const float Turn=2*Mathf.PI/64, Rise=8f/1023;
        internal readonly Vector2 Scar(int index,int hit)
        {
            int bits=Marks(index).Get(hit);
            float rise=(bits>>6)*Rise;
            return new Vector2((bits&63)*Turn,rise*rise);
        }

        internal readonly bool SameMast(MastState other,int index) =>
            Value(index)==other.Value(index) && Marks(index).Same(other.Marks(index));
        internal readonly bool Matches(MastState other) => damage==other.damage &&
            first.Same(other.first) && second.Same(other.second) && third.Same(other.third);
        internal readonly bool Broken => (damage & 0x124)!=0;
        internal readonly float Lean(int index) => Hits(index) switch { 1=>3, 2=>6, 3=>9, _=>0 };
        internal readonly float Power(int index) => Hits(index)==4 ? 0 : 1-.2f*Hits(index);
        internal readonly float Height(int index,float top) => Hits(index)<4 ? top :
            Hinge+(top-Hinge)*Stage(index)/3;

        internal bool Strike(int index,int slice,Vector3 contact)
        {
            if((uint)index>=3 || Hits(index)==4) return false;
            var marks=Marks(index);
            float angle=Mathf.Atan2(contact.x,contact.z-Z(slice,index,contact.y));
            int azimuth=Mathf.RoundToInt(angle/Turn)&63;
            int height=Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(Mathf.Max(0,contact.y))/Rise),0,1023);
            marks.Set(Hits(index),(ushort)(height<<6 | azimuth));
            Store(index,marks);
            damage+=(ushort)(1<<(3*index));
            return true;
        }

        internal void Mend(int index)
        {
            if(Hits(index)==4 && Stage(index)<2) damage+=(ushort)(1<<(3*index));
            else
            {
                damage=(ushort)(damage & ~(7<<(3*index)));
                Store(index,default);
            }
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
