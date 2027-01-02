using UnityEngine;
using PirateGame.Shipwright;

namespace PirateGame.Gunnery
{
    internal sealed partial class PatrolRange
    {
        // One aggressor per trader. Deck references are authority-only. A remote
        // client needs just the alarm, settled pose and usual shot snapshots.
        readonly DeckSession[] attackers=new DeckSession[PatrolBrig.Count];
        readonly float[] alarmAt=new float[PatrolBrig.Count],helmAt=new float[PatrolBrig.Count];

        internal DeckSession Threat(int slot)=>Brigs[slot].MerchantCode!=0 && Brigs[slot].Fleeing ?
            attackers[slot] : null;

        internal bool Defending(int slot,DeckSession deck)=>Brigs[slot].MerchantCode!=0 ?
            Brigs[slot].Fleeing && attackers[slot]==deck : deck.LeadPatrol;

        internal void AlarmTrader(int slot,float time)
        {
            if(slot<0) return;
            ref var ship=ref Brigs[slot];
            if(ship.MerchantCode==0 || !ship.Afloat(time) || ship.Boarded) return;
            if(!ship.Fleeing)helmAt[slot]=time;
            ship.Fleeing=true;
            attackers[slot]=JackalHull.Deck;
            alarmAt[slot]=time;
        }

        // Test the part of a committed shot that actually flew, clipped to
        // the hull stations and the height of the working deck. Sight lines,
        // forecasts, high overs and shots stopped by another hull don't count.
        internal void PassingShot(int slot,Vector3 from,Vector3 to,float time)
        {
            ref var b=ref Brigs[slot];
            if(b.MerchantCode==0 || b.Boarded || !b.Afloat(time) || (to-from).sqrMagnitude<.000001f)return;
            var pose=b.At(time);
            var a=Local(pose,from);
            var z=Local(pose,to);
            var plan=b.Plan;
            const float margin=3;
            if(Mathf.Min(a.z,z.z)>plan.length*.5f+margin || Mathf.Max(a.z,z.z)<-plan.length*.5f-margin ||
                Mathf.Min(a.y,z.y)>4 || Mathf.Max(a.y,z.y)<plan.water-1) return;
            var delta=z-a;
            int steps=Mathf.Max(1,Mathf.CeilToInt(delta.magnitude/.75f));
            var sections=plan.sections;
            for(int j=0;j<=steps;j++)
            {
                var p=a+delta*(j/(float)steps);
                if(p.y>4 || p.y<plan.water-1 || Mathf.Abs(p.x)>plan.beam*.5f+margin)continue;
                foreach(var section in sections)
                {
                    float dx=Mathf.Max(0,Mathf.Abs(p.x)-section.y);
                    float dz=p.z-section.x;
                    if(dx*dx+dz*dz>margin*margin) continue;
                    AlarmTrader(slot,time);
                    return;
                }
            }
        }

        void SailTraders(in Sailing.State lead,float dt)
        {
            for(int i=1;i<Brigs.Length;i+=2)
            {
                ref var hull=ref Brigs[i];
                if(hull.MerchantCode==0 || !hull.Afloat(lead.Seconds))continue;
                hull.SampleTime=lead.Seconds;
                if(hull.Boarded){hull.Speed=hull.TurnRate=0;continue;}
                var foe=Threat(i);
                var danger=foe && foe!=JackalHull.Deck ? foe.SailingSnapshot : lead;
                var away=hull.Position-danger.Position;
                if(hull.Fleeing && (!foe || !foe.TradeTarget ||
                    lead.Seconds-alarmAt[i]>18 && away.sqrMagnitude>PatrolPilot.Pursuit*PatrolPilot.Pursuit))
                {
                    hull.Fleeing=false;
                    attackers[i]=null;
                }
                if(hull.Dismasted || hull.SpeedScale<=0)
                {
                    hull.Speed=hull.TurnRate=0;
                    continue;
                }
                // The helm never turns to offer a broadside. Guns can only
                // return fire as their normal arcs bear during the escape.
                float course=hull.Fleeing ? Mathf.Atan2(away.x,away.y)*Mathf.Rad2Deg : PatrolPilot.Route(hull.Position);
                float handling=Ocean.Handling(hull.WaterLevel);
                float drive=hull.SpeedScale*handling*SeaWind.Current.Drive(hull.Heading);
                float pace=hull.Fleeing ? Mathf.Lerp(8.4f,6.6f,Mathf.InverseLerp(8,37,hull.Plan.length)) : 4;
                hull.Speed=Mathf.MoveTowards(hull.Speed,pace*drive,dt*1.1f);
                float radius=Mathf.Max(12,hull.Plan.length*1.15f);
                float limit=Mathf.Min(PatrolPilot.TurnLimit(hull.Speed)*handling,hull.Speed/radius*Mathf.Rad2Deg);
                // Pay out canvas immediately. The tiller takes a moment to
                // come over, leaving time for a gun already bearing to speak.
                if(hull.Fleeing)limit*=Mathf.Lerp(.12f,1,Mathf.InverseLerp(.6f,2.8f,lead.Seconds-helmAt[i]));
                float turn=Mathf.Clamp(Mathf.DeltaAngle(hull.Heading,course)*1.4f,-limit,limit);
                hull.TurnRate=Mathf.Clamp(Mathf.MoveTowards(hull.TurnRate,turn,dt*18),-limit,limit);
                hull.Heading=Mathf.Repeat(hull.Heading+hull.TurnRate*dt,360);
                var bow=PatrolBrig.Forward(hull.Heading);
                hull.Position+=bow*(dt*hull.Speed);
                for(int j=0;j<Brigs.Length;j++)
                    if(j!=i && Brigs[j].Visible(lead.Seconds))Slide(ref hull.Position,bow,Sections(hull),Brigs[j],lead.Seconds);
            }
        }
    }
}
