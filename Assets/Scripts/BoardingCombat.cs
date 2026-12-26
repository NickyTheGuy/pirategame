using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        const float SlashInterval=1.12f, ThrustInterval=2.35f;
        // Ease back to the normal closing pace before reaching blade range.
        const float CloseQuarters=2.4f;
        internal const float BayonetWindup=.78f;

        // March along the outboard planking and cross the centreline only
        // between the two open stairwells. All goals are in British coordinates.
        Vector3 OnDeck(Vector3 feet,Vector3 goal)
        {
            float lane=fight.Tier==0 ? 1.06f : 1.43f;
            float side=feet.x<0 ? -1 : 1;
            if(Mathf.Abs(feet.z-fight.Gate)>.48f && Mathf.Abs(feet.x)<lane-.08f)
                return new Vector3(lane*side,feet.y,feet.z);
            if(feet.x*goal.x<0 && Mathf.Abs(feet.z-fight.Gate)>.22f)
                return new Vector3(lane*side,0,fight.Gate);
            if(Mathf.Abs(goal.z-fight.Gate)>.48f && feet.x*Mathf.Sign(goal.x)<lane-.08f)
                return new Vector3(lane*Mathf.Sign(goal.x),0,fight.Gate);
            return goal;
        }

        void Attack(int slot,float dt)
        {
            ref var pirate=ref Watch.Poses[slot];
            var guards=Range.Watch[fight.Ship];
            var here=crossing.There(pirate.Feet);
            here.y=0;
            pirate.Feet=crossing.Here(here);
            float best=float.PositiveInfinity;
            int foe=-1;
            for(int j=0;j<guards.Length;j++)
            {
                if(guards[j].Health.Dead) continue;
                float d=(guards[j].Feet-here).sqrMagnitude;
                if(d>=best) continue;
                best=d;
                foe=j;
            }
            if(foe<0) return;
            ref var guard=ref guards[foe];
            Vector3 toward=crossing.Here(guard.Feet)-pirate.Feet;
            pirate.Facing=Bearing(toward);
            pirate.Action=TaskAtSea.Slash;
            float now=AuthorityFrame.Time;
            if(best>PatrolRange.CutReach*PatrolRange.CutReach)
            {
                var goal=crossing.Here(OnDeck(here,guard.Feet));
                WalkTo(ref pirate,goal,dt,sprint:best>CloseQuarters*CloseQuarters);
                pirate.Action=TaskAtSea.Charge;
                return;
            }
            if(now<nextCut[slot]) return;
            pirate.ActionStart=now;
            nextCut[slot]=now+SlashInterval;
            guard.Health.Damage(PatrolRange.CutDamage(Item.Cutlass),guard.Feet-here);
            if(guard.Health.Dead) guard.Reaction=default;
        }

        bool NearestBoarder(Vector3 feet,out ulong target,out Vector3 position)
        {
            ulong found=0;
            float nearest=float.PositiveInfinity;
            Vector3 point=default;
            void Consider(ulong id,Vector3 p)
            {
                if(p.y<0 && !crossing.Away(p)) return;
                float d=(feet-p).sqrMagnitude;
                if(d>=nearest) return;
                nearest=d;
                found=id;
                point=p;
            }
            foreach(var pair in crew)
                if(!pair.Value.Health.Dead) Consider(pair.Key,pair.Value.Pose.Feet);
            for(int i=0;i<Crew.Capacity;i++)
            {
                ref var p=ref Watch.Poses[i];
                if(p.Recruit!=0 && !p.Health.Dead) Consider(CrewWatch.Id(i),p.Feet);
            }
            target=found;
            position=point;
            return found!=0;
        }

        void WoundBoarder(ulong id,int damage,Vector3 d)
        {
            if(crew.TryGetValue(id,out var sailor))
            {
                sailor.Health.Damage(damage,d);
                if(sailor.Health.Dead) ReleaseSailor(id,sailor);
                return;
            }
            for(int i=0;i<Crew.Capacity;i++)
            {
                if(id!=CrewWatch.Id(i)) continue;
                ref var p=ref Watch.Poses[i];
                p.Health.Damage(damage,d);
                if(p.Health.Dead) Hull.Release(id);
            }
        }

        // Two flanks along the gun lanes, with a second line looking across
        // the gap between stairwells. Wider ships have room for deeper files.
        Vector3 Perimeter(int slot)
        {
            int pair=slot/2;
            float lane=fight.Tier==0 ? 1.04f : 1.42f;
            float side=(pair%2==0 ? 1 : -1)*fight.Bank;
            float spread=pair switch {
                0=>2.74f, 1=>1.04f, 2=>1.49f, 3=>2.32f,
                4=>3.68f, 5=>3.46f, 6=>4.64f, _=>4.52f };
            return new Vector3(lane*side,0,fight.Gate+(slot%2==0 ? -spread : spread));
        }

        // The shot, the step up from one knee and the rush share the authority's
        // clock. Delay the charge until a pirate actually reaches the plank.
        float invasion;
        const float FireDelay=.55f, StandDelay=2.26f;
        void Defend(float dt)
        {
            var guards=Range.Watch[fight.Ship];
            float now=AuthorityFrame.Time;
            if(fight.Bridged && invasion==0)
            {
                foreach(var p in crew.Values)
                    if(!p.Health.Dead && crossing.Away(p.Pose.Feet)) invasion=now;
                for(int i=0;i<Crew.Capacity;i++)
                    if(advance[i]>.03f && !Watch.Poses[i].Health.Dead) invasion=now;
            }
            for(int i=0;i<guards.Length;i++)
            {
                ref var guard=ref guards[i];
                if(guard.Health.Disabled) continue;
                var feet=crossing.Here(guard.Feet);
                var post=Perimeter(i);
                bool inPlace=(post-guard.Feet).sqrMagnitude<.025f;
                bool engaged=invasion>0 && now-invasion>StandDelay+i%4*.12f;
                if(!engaged && !inPlace)
                {
                    MoveGuard(ref guard,post,dt,false);
                    continue;
                }

                var mark=Boarding.Chain(fight.Side,i%2);
                ulong target=0;
                bool contact=fight.Bridged && NearestBoarder(feet,out target,out mark);
                // Cover both sides of the board. The second file tracks the
                // following pirate instead of putting every muzzle on the leader.
                if(!engaged && contact && i%2==1 && advance[1]>0 && !Watch.Poses[1].Health.Dead)
                    mark=Watch.Poses[1].Feet;

                if(!engaged)
                {
                    if(guard.Action!=TaskAtSea.Kneel)
                    {
                        guard.ActionStart=now;
                        guard.Action=TaskAtSea.Kneel;
                    }
                }
                else if(guard.Action==TaskAtSea.Kneel)
                {
                    guard.Action=TaskAtSea.Rise;
                    guard.ActionStart=now;
                }
                var aim=contact ? mark+Vector3.up*1.24f : Boarding.Chain(fight.Side,i%2)+Vector3.up*.34f;
                float height=1.43f-guard.Crouch(now)*Boarding.KneeDrop;
                var eye=crossing.Here(guard.Feet+Vector3.up*height);
                var ray=aim-eye;
                // Commit to a line of fire just before squeezing the trigger.
                // A pirate who moves through the sights can dodge the volley.
                float trigger=invasion+FireDelay+i%4*.34f;
                if(!engaged && invasion>0 && contact && now>=trigger-.22f)
                {
                    if(volleyAim[i]==Vector3.zero) volleyAim[i]=ray.normalized;
                    ray=volleyAim[i];
                }
                var direction=crossing.Direction(ray.normalized);
                guard.Facing=(short)Mathf.RoundToInt(Bearing(direction));
                guard.Elevation=(sbyte)Mathf.RoundToInt(Mathf.Asin(direction.y)*Mathf.Rad2Deg);
                if(!engaged)
                {
                    if(contact && invasion>0 && now>=trigger &&
                        now-guard.ActionStart>=Boarding.LowerSeconds+.6f &&
                        now>=fire[i] && (guard.FiredAt==0 || now-guard.FiredAt>=MusketReload))
                    {
                        fire[i]=now+.15f;
                        FireAtBoarder(ref guard,eye,ray);
                    }
                    continue;
                }
                if(guard.Action==TaskAtSea.Rise && now-guard.ActionStart<Boarding.RiseSeconds) continue;
                if(contact && (mark-feet).sqrMagnitude<1.46f*1.46f)
                {
                    guard.Action=TaskAtSea.Thrust;
                    if(thrust[i]<=0)
                    {
                        thrust[i]=now+BayonetWindup+i%3*.19f;
                        guard.ActionStart=thrust[i]-BayonetWindup;
                    }
                    else if(now>=thrust[i])
                    {
                        thrust[i]=now+ThrustInterval;
                        WoundBoarder(target,PatrolRange.BayonetDamage,mark-feet);
                    }
                    else if(thrust[i]-now<=BayonetWindup) guard.ActionStart=thrust[i]-BayonetWindup;
                    continue;
                }
                if(thrust[i]-now<=BayonetWindup) thrust[i]=0;
                var local=crossing.There(mark);
                if(contact && local.x*fight.Bank<fight.Beam-.32f)
                    MoveGuard(ref guard,new Vector3(local.x,0,local.z),dt,true);
                else
                {
                    // Hold the entry if the attackers have gone back for repairs.
                    guard.Action=TaskAtSea.Aim;
                    if(contact && now>=fire[i] && (guard.FiredAt==0 || now-guard.FiredAt>=MusketReload))
                    {
                        fire[i]=now+.25f;
                        FireAtBoarder(ref guard,eye,ray);
                    }
                }
            }
        }

        void MoveGuard(ref PatrolRange.Watchman guard,Vector3 goal,float dt,bool charge)
        {
            var next=OnDeck(guard.Feet,goal);
            float speed=charge ? 3.45f : 2.12f;
            if(!charge || (guard.Feet-goal).sqrMagnitude>CloseQuarters*CloseQuarters)
                speed*=DeckLayout.SprintFactor;
            var step=Vector3.MoveTowards(guard.Feet,next,dt*speed);
            float stern=fight.Tier==0 ? -7.12f : fight.Tier==1 ? -8.82f : -10.2f;
            float high=fight.Tier==0 ? .45f : fight.Tier==1 ? .9f : 1.1f;
            step.y=high*Mathf.InverseLerp(stern+1,stern,step.z);
            if(charge)
                foreach(var friend in Range.Watch[fight.Ship])
                    if(!friend.Health.Dead && CharacterBody.Blocks(guard.Feet,step,friend.Feet))
                    {
                        guard.Action=TaskAtSea.Ready;
                        return;
                    }
            guard.Facing=(short)Mathf.RoundToInt(Bearing(step-guard.Feet));
            guard.Feet=step;
            guard.Action=charge ? TaskAtSea.Rush : TaskAtSea.Walk;
        }

        void FireAtBoarder(ref PatrolRange.Watchman guard,Vector3 eye,Vector3 ray)
        {
            guard.FiredAt=AuthorityFrame.Time;
            var travel=Scatter(ray);
            var enemy=FirstPirate(AuthorityFrame,eye,travel,45);
            if(enemy!=0) WoundBoarder(enemy,RifleLine.Damage,travel);
        }
    }
}
