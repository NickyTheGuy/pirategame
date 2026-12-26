using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly bool spacingTest=HasFlag("-spacingTest");
        int spacingTick;
        float nearestCrew=100, nearestGuard=100;

        void CheckSpacing()
        {
            void Check(Vector3 a,Vector3 b,int ship,int first,int second)
            {
                var d=a-b;
                if(Mathf.Abs(d.y)>=CharacterBody.Height) return;
                d.y=0;
                float gap=d.magnitude;
                if(ship<0) nearestCrew=Mathf.Min(gap,nearestCrew);
                else nearestGuard=Mathf.Min(gap,nearestGuard);
                // Leave 1 cm for the independent motion of the two hulls.
                if(gap<CharacterBody.Spacing-.01f)
                    Verify(false,$"Overlap at tick {spacingTick} {fight.Stage} ship {ship} slots {first}/{second} {a:F3} {b:F3} gap {gap:F3}");
            }
            for(int i=0;i<Crew.Capacity;i++)
            {
                var p=Watch.Poses[i];
                if(p.Recruit==0 || p.Health.Dead) continue;
                var a=Watch.BodyAt(i);
                foreach(var sailor in crew.Values)
                    if(!sailor.Health.Dead) Check(a,sailor.Pose.Feet,-1,i,-1);
                for(int j=0;j<i;j++)
                    if(Watch.Poses[j].Recruit!=0 && !Watch.Poses[j].Health.Dead)
                        Check(a,Watch.BodyAt(j),-1,i,j);
                if(fight.Bridged)
                    foreach(var guard in Range.Watch[fight.Ship])
                        if(!guard.Health.Dead) Check(a,crossing.Here(guard.Feet),-1,i,-2);
            }
            if(fight.Bridged)
                foreach(var sailor in crew.Values)
                    if(!sailor.Health.Dead)
                        foreach(var guard in Range.Watch[fight.Ship])
                            if(!guard.Health.Dead) Check(sailor.Pose.Feet,crossing.Here(guard.Feet),-1,-1,-2);
            for(int ship=0;ship<Range.Watch.Length;ship++)
            {
                var watch=Range.Watch[ship];
                for(int i=0;i<watch.Length;i++)
                    if(!watch[i].Health.Dead)
                        for(int j=0;j<i;j++)
                            if(!watch[j].Health.Dead) Check(Range.BodyAt(watch[i]),Range.BodyAt(watch[j]),ship,i,j);
            }
            if(++spacingTick%250==0)
                Debug.Log($"Spacing {spacingTick} {fight.Stage} {LocalFeet:F2} {Watch.Poses[0].Feet:F2} {trips[0].Goal} {Watch.Poses[1].Feet:F2} {trips[1].Goal} min {nearestCrew:F3} {nearestGuard:F3}");
        }
    }
}
