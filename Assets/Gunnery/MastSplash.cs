using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame.Gunnery
{
    public sealed partial class GunEffects
    {
        // The same emitter already owns this hull's bow wash. Sample on the
        // deck thread before the shoulder job takes over its mesh buffers.
        internal MastState WaterMasts;
        int downAtSea, splashing;
        MastWash[] mastWashes;

        sealed class MastWash
        {
            internal float Start;
            internal int Count;
            internal readonly Crossing[] Points=new Crossing[16];
        }

        void MastSplash(Pose hull,int slice,Ocean.Frame sea,SurfaceWaves waves,bool reset)
        {
            int down=0;
            for(int i=0;i<3;i++)
                if(WaterMasts.Hits(i)==4) down|=1<<i;
            int falling=down&~downAtSea;
            downAtSea=down;
            float range=(hull.position-sea.Origin).sqrMagnitude;
            // The first snapshot of a wreck, a ship swap or a jump in sea
            // time must never replay the impact of an already missing mast.
            if(reset || range>230*230) { splashing=0; return; }
            splashing|=falling;
            if(splashing==0) return;
            mastWashes??=new MastWash[3];
            var spars=FleetSpars.On(slice);
            bool classic=slice<3 || slice==FleetWater.Player(1);
            bool far=range>105*105;
            var inverse=Quaternion.Inverse(sea.Rotation);
            var wind=SeaWind.Current.Velocity*.11f;
            for(int i=0;i<spars.Length;i++)
            {
                int bit=1<<i;
                if((splashing&bit)==0) continue;
                var wash=mastWashes[i]??=new MastWash();
                var spar=spars[i];
                if((falling&bit)!=0)
                {
                    wash.Start=sea.Time;
                    float first=MastState.Hinge+shoulders.Profile.Width(spar.Foot.z,0);
                    float span=spar.Head.y-first;
                    wash.Count=Mathf.Clamp(Mathf.CeilToInt(span/2.2f),5,wash.Points.Length);
                    for(int j=0;j<wash.Count;j++)
                    {
                        float y=first+span*((j+.65f)/wash.Count);
                        float z=slice<3 ? MastState.ClassicZ(slice,i,y) :
                            Mathf.Lerp(spar.Foot.z,spar.Head.z,y/spar.Head.y);
                        wash.Points[j]=new Crossing { Kind=Entry.Mast,Local=new Vector3(0,y,z) };
                    }
                }
                float age=sea.Time-wash.Start;
                if(age>5.7f) { splashing&=~bit; continue; }
                if(age<1) continue;

                // Follow the falling stock through the moving wave, from
                // the fast tip to the heel. Once wet, each point stays put
                // in sea coordinates even as the parent sails on.
                float t=Mathf.Min(age/1.8f,classic ? 1 : 1.18f);
                float loose=Mathf.Max(0,age-(classic ? 1.44f : 1.28f));
                float angle=classic ? 90*t*(.17f+.83f*t)+17*Mathf.Min(loose,1) :
                    1.57f*t*t*Mathf.Rad2Deg;
                var turn=hull.rotation*Quaternion.AngleAxis(angle,Vector3.back);
                var shift=new Vector3((classic ? 4.7f : 5.8f)*loose,
                    MastState.Hinge-(classic ? 4.905f : 6.5f)*loose*loose,0);
                var origin=hull.position+hull.rotation*shift-turn*(Vector3.up*MastState.Hinge);
                for(int j=0;j<wash.Count;j++)
                {
                    ref var hit=ref wash.Points[j];
                    if(!hit.Entered)
                    {
                        if(age>3.2f) continue;
                        var p=origin+turn*hit.Local;
                        float gap=p.y-Ocean.Level-Ocean.Rise(p,sea.Time);
                        if(gap>0)
                        {
                            hit.At=p;
                            hit.Time=sea.Time;
                            hit.LastGap=gap;
                            continue;
                        }
                        // Interpolate even at low frame rates. The outer
                        // tip can travel several metres between two samples.
                        float weight=hit.LastGap>0 ? hit.LastGap/(hit.LastGap-gap) : 1;
                        hit.At=Vector3.Lerp(hit.At,p,weight);
                        hit.Time=Mathf.Lerp(hit.Time,sea.Time,weight);
                        hit.Out=Vector3.ProjectOnPlane(hull.rotation*Vector3.forward,Vector3.up).normalized;
                        hit.Entered=true;
                        hit.Power=.91f+.55f*(j+.5f)/wash.Count;
                        waves.Strike(hit.At,hit.Power,1.45f);
                    }
                    float elapsed=sea.Time-hit.Time;
                    if(elapsed<0 || elapsed>=2.5f) continue;
                    seed=(slice*3+i)*829+j*233;
                    if(elapsed<1.43f) Escape(hit,elapsed,inverse,sea,wind,far);
                    MastFoam(hit,elapsed,inverse,sea,wind,far);
                }
            }
        }

        // A long spar displaces water to either side. The spray falls
        // back under gravity while the two broken rims follow the swell.
        void MastFoam(in Crossing hit,float age,Quaternion inverse,Ocean.Frame sea,Vector3 wind,bool far)
        {
            var white=new Color(.82f,1,1.08f);
            var blue=new Color(.075f,.52f,.65f);
            var along=Vector3.Cross(Vector3.up,hit.Out);
            float rise=Mathf.Clamp01(age*12);
            float foam=rise*(1-age/2.5f);
            for(int side=-1;side<=1;side+=2)
            {
                var outward=hit.Out*side;
                float pattern=Rand(313+side);
                float reach=(1.69f+.67f*pattern)*Mathf.Sqrt(age);
                var rim=hit.At+outward*reach+along*(pattern-.5f);
                rim.y=Ocean.Level+Ocean.Rise(rim,sea.Time)+.06f;
                var edge=inverse*(rim-sea.Origin);
                Quad(edge,inverse*along*(1.1f+pattern),inverse*outward*(.42f+.25f*age),
                    white,foam*.83f,1);
                if(age>1.43f) continue;
                float speed=(4.2f+1.69f*Rand(201+side))*Mathf.Sqrt(hit.Power);
                var tip=hit.At+(outward*(2.07f+.95f*pattern)+Vector3.up*speed+
                    wind*(.58f*age)+Vector3.down*(4.905f*age))*age;
                float opacity=rise*Mathf.Clamp01((tip.y-rim.y)*2);
                if(opacity<=0) continue;
                var crest=inverse*(tip-sea.Origin);
                var span=crest-edge;
                Streak(edge+span*.47f,span*.61f,(.69f+.38f*pattern)*rise,blue,.95f*opacity,4);
                if(!far) Puff(crest,.17f+.31f*age,white,opacity*.68f);
            }
        }
    }
}
