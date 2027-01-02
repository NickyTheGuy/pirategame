using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame
{
    // Local solo geometry. Boarding's network snapshot remains the Jackal's.
    internal sealed class BoardingRoutes
    {
        internal readonly struct Path
        {
            internal readonly float z, rail, height;
            readonly float station,stow;
            internal Path(PirateHull hull,int gap,bool gate)
            {
                var aft=hull.cannons[gap-1];
                var fore=hull.cannons[gap];
                z=(aft.z+fore.z)*.5f;
                rail=hull.HalfWidth(z)-.09f;
                height=gate ? Boarding.Thickness : hull.tier<=3 ? 1.23f : 1.46f;
                // Work between the guns at the rail, then back up far enough
                // to spread out around the handles behind both carriages.
                station=Mathf.Min(.78f,z-aft.z-.70f);
                float inside=Mathf.Min(Mathf.Abs(aft.x),Mathf.Abs(fore.x))-.83f;
                stow=z-aft.z<Boarding.Handle+.34f+.70f ?
                    Mathf.Min(rail-1.83f,inside-.41f) : rail-1.83f;
            }

            internal Vector3 Chain(int side,int end) =>
                new(side*(rail-.26f),.97f,z+Boarding.CarrierEdge(end)*Mathf.Max(station,.68f));
            internal Vector3 Near(int side) => new(side*rail,height,z);
            internal Vector3 Base(int side) => new(side*(rail-1.64f),0,z);
            internal Vector3 Station(int side,int end) =>
                new(side*(rail-.78f),0,z+Boarding.CarrierEdge(end)*station);
            internal Vector3 Carry(int side,Boarding.Lift lift) =>
                new(side*(stow+lift.Shift*.32f-.06f*lift.Dip+.30f*lift.Push),
                    lift.Position(side).y,z);
            internal Vector3 Carrier(int side,int end,Boarding.Lift lift) =>
                new(side*(stow+lift.Shift*.32f+.09f*lift.Push),0,
                    z+Boarding.CarrierEdge(end)*(Boarding.Handle+lift.Reach));
        }
        internal readonly Path[] Paths;
        internal readonly float NearestBase,OutermostRail;
        internal readonly int Tier;
        internal int Hands => Paths.Length*2;

        // The authored gate is the four-metre gap in the weather battery.
        // Adjacent paths use the spaces between neighbouring carriages.
        internal BoardingRoutes(PirateHull hull)
        {
            Tier=hull.tier;
            var guns=hull.cannons;
            int gap=0;
            float error=float.PositiveInfinity;
            for(int j=1;j<guns.Length;j++)
            {
                var a=guns[j-1];
                var b=guns[j];
                if(a.y!=0 || b.y!=0 || a.x*b.x<=0) continue;
                float score=Mathf.Abs(b.z-a.z-3.994f);
                if(score>=error) continue;
                gap=j;
                error=score;
            }
            Paths=new Path[hull.Planks];
            NearestBase=float.PositiveInfinity;
            for(int j=0;j<Paths.Length;j++)
            {
                int at=gap+j-Paths.Length/2;
                Paths[j]=new Path(hull,at,at==gap);
                NearestBase=Mathf.Min(NearestBase,Paths[j].rail-1.64f);
                OutermostRail=Mathf.Max(OutermostRail,Paths[j].rail-.42f);
            }
        }

        // The receiving patrols use different gun spacing. Match the order
        // of the landings along the rail even on opposite headings.
        static readonly float[][] gaps={
            new[]{-4.18f,-.14f,1.64f,4.62f},
            new[]{-6.02f,-2.1f,2.1f,5.95f},
            new[]{-6.2f,-2.705f,.37f,3.485f}
        };
        internal float Target(Boarding f,int lane)
        {
            int count=Paths.Length;
            int j=f.Ahead>0 ? lane : count-1-lane;
            if(f.Plan!=null) return f.Plan.Crossing(j+(count==4 ? 0 : 1));
            if(count==3 && f.Tier==0) return j==0 ? -4.18f : j==1 ? f.Gate : 4.62f;
            return gaps[f.Tier][j+(count==4 ? 0 : 1)];
        }
        internal float Centre(Boarding f)
        {
            float middle=0;
            for(int j=0;j<Paths.Length;j++) middle+=Target(f,j)*f.Ahead-Paths[j].z;
            return middle/Paths.Length;
        }
        internal Vector3 Far(Boarding f,int lane)
        {
            float z=Target(f,lane);
            float y=Mathf.Abs(z-f.Gate)<.1f ? .11f : 1.43f;
            if(f.Plan?.Merchant==true) y=f.Plan.stairs.Length==0 ? .36f : y>.5f ? .92f : y;
            return new Vector3(f.Bank*((f.Plan?.waist.Rail(z) ?? f.Beam)-.18f),y,z);
        }
        internal Vector3 Hook(Boarding f,int lane,int end)
        {
            float z=Target(f,lane)+Boarding.CarrierEdge(end)*f.Ahead*.62f;
            return new Vector3(f.Bank*((f.Plan?.waist.Rail(z) ?? f.Beam)-.08f),1.17f,z);
        }
        // On the smallest patrol the forward gun narrows the aisle to x = .86 .. .985.
        internal Vector3 Aisle(Boarding f) => f.Plan!=null ? f.Entry : new(f.Bank*(f.Tier==0 ? .93f : 1.42f),0,f.Gate);
        internal Vector3 Entry(Boarding f,int lane)
        {
            float x=Aisle(f).x,z=Target(f,lane);
            if(f.Plan?.Merchant==true) return new Vector3(f.Bank*Mathf.Max(.12f,f.Plan.waist.Rail(z)-.63f),0,z);
            // On the shorter commissions the aft plank lands abreast of
            // a raised stair. Stop both files outside its rail, still in
            // the same clear gap between the two gun carriages.
            if(f.Plan!=null)
            foreach(var stair in f.Plan.stairs)
            {
                if(stair.bottom!=0 || stair.top<=0 || f.Bank*stair.x<=0) continue;
                float margin=Boarding.PassingLane+.22f;
                if(Mathf.Abs(stair.x-x)>.91f ||
                    z<Mathf.Min(stair.start,stair.end)-margin ||
                    z>Mathf.Max(stair.start,stair.end)+margin) continue;
                x=stair.x+.97f*f.Bank;
            }
            return new Vector3(x,0,z);
        }

        internal bool InReach(Boarding f,Pose pose,ref float span)
        {
            for(int j=0;j<Paths.Length;j++)
            for(int end=0;end<2;end++)
            {
                var delta=pose.position+pose.rotation*Hook(f,j,end)-Paths[j].Chain(f.Side,end);
                span=Mathf.Max(span,delta.magnitude);
            }
            return span<=Boarding.Reach;
        }
    }

    internal readonly partial struct BoardingDeck
    {
        internal readonly BoardingRoutes Routes;
        internal Vector3 Near(int lane) => Routes==null ? Fight.Near : Routes.Paths[lane].Near(Fight.Side);
        internal Vector3 Far(int lane) => Routes==null ? End : Here(Routes.Far(Fight,lane));
        internal Vector3 Entry(int lane) => Here(Routes.Entry(Fight,lane));
        internal Vector3 Plank(float t,int lane) => Vector3.Lerp(Near(lane),Far(lane),t);

        internal int PathAt(Vector3 feet)
        {
            if(Routes==null) return 0;
            float best=float.PositiveInfinity;
            int lane=0;
            for(int j=0;j<Routes.Paths.Length;j++)
            {
                var near=Near(j);
                var far=Far(j);
                float t=Mathf.InverseLerp(near.x,far.x,feet.x);
                float d=Mathf.Abs(feet.z-Vector3.Lerp(near,far,t).z);
                if(d<best) { lane=j; best=d; }
            }
            return lane;
        }
        internal bool Home(Vector3 feet) => !Fight.Bridged ||
            feet.x*Fight.Side<=Near(PathAt(feet)).x*Fight.Side;
        bool FleetAway(Vector3 feet)
        {
            float x=feet.x*Fight.Side;
            // Everywhere except the rail itself, every lane gives the same answer.
            if(x>Routes.OutermostRail) return true;
            if(x<=Routes.NearestBase) return false;
            var path=Routes.Paths[PathAt(feet)];
            return x>path.rail-.42f || x>path.rail-1.64f && feet.y>.01f &&
                Mathf.Abs(feet.z-path.z)<=Boarding.HalfWidth;
        }
        internal bool Ramp(Vector3 at,out float height)
        {
            float x=at.x*Fight.Side;
            height=0;
            for(int j=0;j<Routes.Paths.Length;j++)
            {
                var path=Routes.Paths[j];
                var a=path.Base(Fight.Side);
                if(x<a.x*Fight.Side) continue;
                var b=Near(j);
                if(x>b.x*Fight.Side)
                {
                    a=b;
                    b=Far(j);
                    if(x>b.x*Fight.Side)
                    {
                        a=b;
                        b=Entry(j);
                        if(x>b.x*Fight.Side) continue;
                    }
                }
                var p=Vector3.Lerp(a,b,Mathf.InverseLerp(a.x,b.x,at.x));
                if(Mathf.Abs(at.z-p.z)>Boarding.HalfWidth) continue;
                height=p.y;
                return true;
            }
            return false;
        }
    }
}
