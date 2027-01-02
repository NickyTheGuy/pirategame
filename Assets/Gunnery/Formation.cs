using UnityEngine;
using PirateGame.Shipwright;

namespace PirateGame.Gunnery
{
    internal sealed partial class PatrolRange
    {
        // Use the same departure when staging a broadside at a fixed range.
        internal void LineUp()
        {
            formation.LineUp(Brigs[1]);
            for (int i=3;i<Brigs.Length;i+=2) formation.Place(ref Brigs[i]);
        }

        internal void ReleaseGrapple(int index)
        {
            ref var ship=ref Brigs[index];
            ship.Boarded=false;
            if(ship.MerchantCode==0 && !Moored(index) && !ship.Dismasted && ship.Afloat(ship.SampleTime)) formation.Rejoin(ship);
        }

        // Store the track by distance, so reducing sail or stopping never closes
        // up the column. A missing hull leaves its own slot open until it returns.
        sealed class Formation
        {
            internal const float Gap = 58;
            const float Interval = .5f;
            struct Knot
            {
                internal Vector2 Position;
                internal float Heading, Curvature;
                internal Knot(PatrolBrig b)
                {
                    Position=b.Position;
                    Heading=b.Heading;
                    Curvature=b.Speed>.001f ? b.TurnRate/b.Speed : 0;
                }
            }
            readonly Knot[] trail = new Knot[256];
            int head;
            float fraction;
            PatrolBrig guide;
            readonly Vector2[] offset=new Vector2[PatrolBrig.Count];

            public void Reset()
            {
                var lead=PatrolBrig.Fresh();
                PatrolPilot.Depart(ref lead);
                LineUp(lead);
            }

            public void LineUp(PatrolBrig lead)
            {
                head=0;
                fraction=0;
                guide=lead;
                System.Array.Clear(offset,0,offset.Length);
                var forward=PatrolBrig.Forward(lead.Heading);
                for (int i=0;i<trail.Length;i++)
                    trail[i]=new Knot(lead) { Position=lead.Position-forward*(i*Interval), Curvature=0 };
            }

            public void Place(ref PatrolBrig hull)
            {
                int lag=(int)(hull.HullIndex*Gap/Interval);
                var a=trail[(head+lag)%trail.Length];
                var b=lag==0 ? new Knot(guide) : trail[(head+lag-1)%trail.Length];
                float t=lag==0 ? 1 : fraction/Interval;
                hull.Position=Vector2.Lerp(a.Position,b.Position,t);
                hull.Heading=Mathf.LerpAngle(a.Heading,b.Heading,t);
                hull.Speed=guide.Speed;
                hull.TurnRate=guide.Speed*Mathf.Lerp(a.Curvature,b.Curvature,t);
                hull.SampleTime=guide.SampleTime;
            }

            // Blend the displaced berth into the recorded wake. Otherwise a
            // released escort snaps back to its old station on the next tick.
            public void Rejoin(PatrolBrig ship)
            {
                var station=ship;
                Place(ref station);
                var shift=ship.Position-station.Position;
                float turn=Mathf.DeltaAngle(station.Heading,ship.Heading);
                int lag=(int)(ship.HullIndex*Gap/Interval);
                for(int j=0;j<trail.Length;j++)
                {
                    float distance=Mathf.Abs(j-lag)*Interval;
                    float weight=Mathf.SmoothStep(1,0,Mathf.InverseLerp(Interval,Gap*.5f,distance));
                    ref var knot=ref trail[(head+j)%trail.Length];
                    knot.Position+=shift*weight;
                    knot.Heading+=turn*weight;
                }
                if(lag==0) guide=ship;
            }

            // Keep the recorded wake moving when a ship drops out. Each
            // follower eases out of its station to clear the stopped hull,
            // then returns to the same gap. Never bend the next ship's wake.
            void PassDisabled(PatrolBrig[] fleet,int slot,float dt,Vector2 player)
            {
                ref var mover=ref fleet[slot];
                float heading=mover.Heading;
                Place(ref mover);
                var forward=PatrolBrig.Forward(mover.Heading);
                var right=new Vector2(forward.y,-forward.x);
                var station=mover.Position;
                var shift=Vector2.zero;
                for(int j=1;j<fleet.Length;j+=2)
                {
                    ref var stopped=ref fleet[j];
                    if(!stopped.Dismasted || !stopped.Visible(guide.SampleTime)) continue;
                    var delta=station-stopped.Position;
                    if(delta.sqrMagnitude>Gap*Gap) continue;
                    float across=Vector2.Dot(delta,right);
                    float side=Vector2.Dot(delta+offset[slot],right);
                    if(stopped.Boarded && Mathf.Abs(side)<1)
                        side=Vector2.Dot(stopped.Position-player,right);
                    float beam=(mover.Plan?.beam ?? 9)+(stopped.Plan?.beam ?? 9);
                    float margin=(beam*.5f+5)*Mathf.SmoothStep(1,0,Mathf.InverseLerp(16,Gap,delta.magnitude));
                    shift+=right*(Mathf.Sign(side)*Mathf.Max(0,margin-Mathf.Abs(across)));
                }
                if(offset[slot]==Vector2.zero && shift==Vector2.zero) return;
                var travel=forward*(mover.Speed*dt);
                var change=Vector2.ClampMagnitude(shift-offset[slot],travel.magnitude*.65f);
                mover.Position+=offset[slot]+change;
                var course=travel+change;
                float angle=Mathf.Atan2(course.x,course.y)*Mathf.Rad2Deg;
                mover.Heading=Mathf.MoveTowardsAngle(heading,angle,12*dt);
                mover.TurnRate=Mathf.DeltaAngle(heading,mover.Heading)/dt;
                forward=PatrolBrig.Forward(mover.Heading);
                for(int j=1;j<fleet.Length;j+=2)
                    if(fleet[j].Dismasted)
                        Slide(ref mover.Position,forward,Sections(mover),fleet[j],guide.SampleTime);
                offset[slot]=mover.Position-station;
            }

            public void Advance(PatrolRange range,PatrolPilot pilot,Sailing.State ship,bool alarm,float dt)
            {
                var fleet=range.Brigs;
                // The column keeps its station spacing when a member is grappled.
                // Other ships retain their own guns and rifle orders.
                for(int i=1;i<fleet.Length;i+=2)
                    if(fleet[i].MerchantCode==0 && fleet[i].Boarded && !fleet[i].Dismasted)
                    {
                        for(int j=1;j<fleet.Length;j+=2)
                        {
                            if(fleet[j].MerchantCode!=0) continue;
                            fleet[j].Speed=fleet[j].TurnRate=0;
                            fleet[j].SampleTime=ship.Seconds;
                        }
                        return;
                    }
                if (fleet[1].MerchantCode==0 && fleet[1].Afloat(ship.Seconds) && !fleet[1].Dismasted && offset[1]==Vector2.zero)
                    guide=fleet[1];
                var before=guide;
                float pace=1, handling=1;
                bool seen=false,alive=false;
                for (int i=1; i<fleet.Length; i+=2)
                {
                    ref var member=ref fleet[i];
                    if(member.MerchantCode!=0){offset[i]=Vector2.zero;continue;}
                    if(!member.Afloat(ship.Seconds) || member.Dismasted)
                    {
                        offset[i]=Vector2.zero;
                        if(member.Afloat(ship.Seconds))
                        {
                            member.Speed=member.TurnRate=0;
                            member.SampleTime=ship.Seconds;
                        }
                        continue;
                    }
                    alive=true;
                    // Water reduces both speed and helm authority. Sail loss
                    // compounds the speed penalty on the same hull.
                    float response=Ocean.Handling(fleet[i].WaterLevel);
                    handling=Mathf.Min(handling,response);
                    pace=Mathf.Min(pace,fleet[i].SpeedScale*response);
                    if (!range.ClearShot(ship.Position,i,ship.Seconds)) continue;
                    if (i==1) seen=true;
                    else if (Vector2.Distance(ship.Position,fleet[i].Position) <=
                             (pilot.Engaged ? PatrolPilot.Pursuit : PatrolPilot.Sight)) alarm=true;
                }
                if (!alive) return;
                pilot.Step(ref guide,ship,seen,alarm,dt,pace,handling);
                for (int i=0; i<fleet.Length; i+=2)
                    Slide(ref guide.Position,PatrolBrig.Forward(guide.Heading),Naval,fleet[i],ship.Seconds);
                float length=Vector2.Distance(before.Position,guide.Position);
                fraction+=length;
                while (fraction>=Interval)
                {
                    fraction-=Interval;
                    float t=1-fraction/length;
                    head=(head+trail.Length-1)%trail.Length;
                    trail[head]=new Knot(guide) {
                        Position=Vector2.Lerp(before.Position,guide.Position,t),
                        Heading=Mathf.LerpAngle(before.Heading,guide.Heading,t)
                    };
                }
                for (int i=1;i<fleet.Length;i+=2)
                    if (fleet[i].MerchantCode==0 && fleet[i].Afloat(ship.Seconds) && !fleet[i].Dismasted)
                        PassDisabled(fleet,i,dt,ship.Position);
            }
        }
    }
}
