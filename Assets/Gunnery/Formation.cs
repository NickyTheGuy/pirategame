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
            if(!Moored(index) && ship.Afloat(ship.SampleTime)) formation.Rejoin(ship);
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

            public void Advance(PatrolRange range,PatrolPilot pilot,Sailing.State ship,bool alarm,float dt)
            {
                var fleet=range.Brigs;
                // The column keeps its station spacing when a member is grappled.
                // Other ships retain their own guns and rifle orders.
                for(int i=1;i<fleet.Length;i+=2)
                    if(fleet[i].Boarded)
                    {
                        for(int j=1;j<fleet.Length;j+=2)
                        {
                            fleet[j].Speed=fleet[j].TurnRate=0;
                            fleet[j].SampleTime=ship.Seconds;
                        }
                        return;
                    }
                if (fleet[1].Afloat(ship.Seconds)) guide=fleet[1];
                var before=guide;
                float pace=1, handling=1;
                bool seen=false,alive=false;
                for (int i=1; i<fleet.Length; i+=2)
                {
                    if (!fleet[i].Afloat(ship.Seconds)) continue;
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
                    if (fleet[i].Afloat(ship.Seconds)) Place(ref fleet[i]);
            }
        }
    }
}
