using System;
using UnityEngine;

namespace PirateGame
{
    // A short, directed climb between two verified landings on one hull.
    // Only the inside edge of a quarterdeck can start one. Keep the arc in
    // that hull's frame while the other ship rolls under the player's feet.
    internal struct QuarterVault
    {
        const float Clearance=1.1f;
        Vector3 lower, upper, last;
        float elapsed, duration, lip;
        bool ascending, away, returning;
        int vessel;
        internal bool Active=>duration>0;

        internal bool Step(ref Vector3 feet,Vector3 direction,bool jump,float dt,
            in BoardingDeck deck,PirateWalk walk,Func<Vector3,Vector3,bool> blocked)
        {
            if(!Active)
            {
                if(!jump || direction.sqrMagnitude<.01f) return false;
                away=deck.Away(feet);
                var stride=away ? deck.Direction(direction) : direction;
                if(Mathf.Abs(stride.z)<.35f) return false;
                ascending=stride.z<0;
                var at=away ? deck.There(feet) : feet;
                if(!Route(at,deck,walk)) return false;
                var goal=ascending ? upper : lower;
                var destination=away ? deck.Here(goal) : goal;
                if(blocked?.Invoke(destination,destination)==true) return false;
                vessel=deck.Fight.Ship;
                elapsed=0;
                returning=false;
                // The upward pull takes longer than the drop. The player
                // still clears a waist-high rail on the shallow wheel steps.
                float rise=upper.y-lower.y;
                duration=ascending ? .59f+.18f*rise : .35f+Mathf.Sqrt((rise+Clearance)*.1f);
            }
            else if((away && (!deck.Fight.Bridged || deck.Fight.Ship!=vessel)) ||
                ((away ? deck.There(feet) : feet)-last).sqrMagnitude>.36f)
            {
                // Cast-off, respawn or a station change moved this sailor.
                this=default;
                return false;
            }

            // Do not land on a fighter who stepped into the opening.
            if(elapsed>0 && !returning && blocked!=null)
            {
                var goal=ascending ? upper : lower;
                var destination=away ? deck.Here(goal) : goal;
                if(blocked(destination,destination)) returning=true;
            }
            elapsed=Mathf.Clamp(elapsed+(returning ? -dt : dt),0,duration);
            float t=ascending ? elapsed/duration : 1-elapsed/duration;
            float rim=upper.y+Clearance;
            float peak=ascending ? .68f : 1-.35f/duration;
            // Jump towards the edge, lift above the cap rail, shift weight
            // across it and settle on the planks. The return falls at 20 m/s².
            // Centre the arc over the actual edge, even if the sailor
            // started the run a stride or more behind it.
            float near=Mathf.SmoothStep(lower.z,lip+.46f,t/(peak-.14f));
            float far=Mathf.SmoothStep(upper.z,lip-.46f,(1-t)/(1-peak-.14f));
            var p=lower;
            p.z=Mathf.SmoothStep(near,far,Mathf.InverseLerp(peak-.14f,peak+.14f,t));
            if(t<peak)
            {
                float u=t/peak;
                float lift=ascending ? u*(1+u-u*u) : 1-(1-u)*(1-u);
                p.y=Mathf.Lerp(lower.y,rim,lift);
            }
            else
            {
                float u=(t-peak)/(1-peak);
                p.y=Mathf.Lerp(rim,upper.y,u*u);
            }
            last=p;
            feet=away ? deck.Here(p) : p;
            if(elapsed>=duration || returning && elapsed<=0) this=default;
            return true;
        }

        bool Route(Vector3 at,in BoardingDeck deck,PirateWalk walk)
        {
            float foot,top,bottom=0;
            if(away)
            {
                var fight=deck.Fight;
                if(fight.Plan!=null)
                {
                    var ledge=fight.Plan.quarter;
                    if(ledge==null || Mathf.Abs(at.x)>ledge.Rail(ledge.end)-.5f) return false;
                    top=ledge.y;
                    lip=foot=ledge.end;
                }
                else
                {
                    if(Mathf.Abs(at.x)<.54f || Mathf.Abs(at.x)>1.6f) return false;
                    top=fight.QuarterHeight;
                    lip=fight.QuarterRim;
                    foot=fight.QuarterFoot;
                }
            }
            else if(walk!=null)
            {
                var hull=walk.Hull;
                if(hull.tier<5) return false; // The low steps span the deck.
                bool high=hull.tier==9 && Mathf.Abs(at.z-walk.Command)<2;
                lip=foot=high ? walk.Command : hull.quarter;
                bottom=high ? hull.QuarterHeight : 0;
                top=bottom+hull.QuarterHeight;
                if(Mathf.Abs(at.x)>hull.HalfWidth(lip,top)-.55f) return false;
            }
            else return false; // Jackal has a continuous two-step rise.

            float gap=ascending ? at.z-foot : lip-at.z;
            if(gap<-.04f || gap>1.55f || Mathf.Abs(at.y-(ascending ? bottom : top))>.09f) return false;
            upper=ascending ? new Vector3(at.x,top,lip-.55f) : at;
            lower=ascending ? at : new Vector3(at.x,bottom,foot+.66f);
            // Both sides must be real, clear walking surfaces. This also
            // excludes gun carriages, the wheel, hatch openings and stowage.
            // On commissioned ships the gunwale reserves a wider strip
            // than the pirate deck. Check the first walkable plank behind it.
            float inset=away && deck.Fight.Plan!=null ? Shipwright.WarshipPlan.WeatherLip+.015f : .18f;
            for(int i=0;i<4;i++)
            {
                float t=i/3f;
                var high=new Vector3(at.x,top,Mathf.Lerp(lip-inset,upper.z,t));
                var low=new Vector3(at.x,bottom,Mathf.Lerp(foot+.17f,lower.z,t));
                if(!Open(high,deck,walk) || !Open(low,deck,walk)) return false;
            }
            return true;
        }

        bool Open(Vector3 at,in BoardingDeck deck,PirateWalk walk)
        {
            if(!away) return walk.ClearOnLevel(at.x,at.z,at.y) && !walk.OnStairs(at);
            var fight=deck.Fight;
            if(fight.Plan==null) return fight.OpenDeck(at);
            return fight.Plan.Floor(at,out float height,broken:fight.BrokenStores) && Mathf.Abs(height-at.y)<.08f;
        }
    }
}
