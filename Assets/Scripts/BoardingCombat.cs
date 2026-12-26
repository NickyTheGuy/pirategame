using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        const float SlashInterval=1.12f, ThrustInterval=2.35f;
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

        readonly int[] opponent={-1,-1};
        ulong[] attackers;

        // Choose a reachable place to fight rather than walking to the
        // opponent's centre. Test both shoulders before circling behind.
        Vector3 FightingSpot(Vector3 here,Vector3 target,int guard,ulong hire=0,bool flank=false)
        {
            var direction=here-target;
            direction.y=0;
            direction.Normalize();
            float radius=guard<0 ? 1.03f : 1.18f;
            int preferred=(guard<0 ? hire==CrewWatch.Id(0) : guard%2==0) ? 1 : -1;
            if(flank) direction=Quaternion.Euler(0,preferred*72,0)*direction;
            var space=new Passage(this,hire,guard);
            for(int n=0;n<12;n++)
            {
                int sign=n%2==1 ? preferred : -preferred;
                var spot=target+Quaternion.Euler(0,sign*((n+1)/2)*30,0)*direction*radius;
                spot.y=0;
                if(!fight.OpenDeck(spot)) continue;
                var check=guard<0 ? crossing.Here(spot) : spot;
                if(!space.Clear(check,check,false)) continue;
                if(guard<0 && InFiringLine(check)) continue;
                return spot;
            }
            return here;
        }

        bool InFiringLine(Vector3 point)
        {
            foreach(var player in crew.Values)
            {
                if(player.Health.Disabled || !Stack.IsFirearm(player.Weapon.Kind) || player.Weapon.Spent) continue;
                var local=Quaternion.Euler(0,-player.Pose.Yaw,0)*(point-player.Pose.Feet);
                if(local.z>0 && local.z<4 && Mathf.Abs(local.y)<1 && Mathf.Abs(local.x)<.53f) return true;
            }
            return false;
        }

        // With the captain still on the Jackal, keep both sides of the
        // entry clear. Any living player on the far deck can lead the push.
        bool HoldEntry(out Vector3 leader,out bool alive)
        {
            leader=fight.Entry;
            alive=false;
            foreach(var pair in crew)
            {
                var p=pair.Value;
                if(p.Health.Dead) continue;
                alive=true;
                if(!crossing.Away(p.Pose.Feet)) continue;
                var at=crossing.There(p.Pose.Feet);
                if(at.x*fight.Bank>=fight.Beam-.24f) continue;
                leader=new Vector3(at.x,0,at.z);
                return false;
            }
            return alive;
        }

        Vector3 LandingPost(int slot) => fight.Entry+Vector3.forward*
            (Mathf.Sign(LaneOffset(slot))*fight.Ahead*1.02f);

        bool FallBack(int slot,Vector3 here,Vector3 danger,out Vector3 safe)
        {
            safe=here;
            ref var hand=ref Watch.Poses[slot];
            if(hand.Health.HP>35) return false;
            float nearest=3.8f;
            var cover=here;
            void Cover(Vector3 p)
            {
                var ally=crossing.There(p);
                ally.y=0;
                var dist=Vector3.Distance(ally,here);
                if(dist>=nearest) return;
                var retreat=ally+(ally-danger).normalized*.94f;
                if(!fight.OpenDeck(retreat)) return;
                var point=crossing.Here(retreat);
                if(Blocked(CrewWatch.Id(slot),point,point)) return;
                nearest=dist;
                cover=retreat;
            }
            foreach(var player in crew.Values)
                if(!player.Health.Disabled && crossing.Away(player.Pose.Feet)) Cover(player.Pose.Feet);
            int other=1-slot;
            if(advance[other]>=1 && !OnRepairs(other) && Watch.Poses[other].Health.HP>35) Cover(Watch.Poses[other].Feet);
            safe=cover;
            return nearest<3.8f;
        }

        int PickOpponent(int slot,Vector3 here)
        {
            var guards=Range.Watch[fight.Ship];
            int best=-1,other=1-slot;
            bool hold=HoldEntry(out var lead,out bool alive);
            float cost=float.PositiveInfinity;
            for(int j=0;j<guards.Length;j++)
            {
                ref var guard=ref guards[j];
                if(guard.Health.Dead) continue;
                float score=Vector3.Distance(guard.Feet,here);
                if(hold && (guard.Feet-fight.Entry).sqrMagnitude>2.55f*2.55f && score>1.45f) continue;
                if(!hold && alive && (guard.Feet-lead).sqrMagnitude>4.5f*4.5f && score>1.6f) continue;
                if(score<=PatrolRange.CutReach) score-=2;
                if(attackers[j]!=0 && attackers[j]!=CrewWatch.Id(slot))
                {
                    if(crew.ContainsKey(attackers[j]) && (guard.Feet-lead).sqrMagnitude<5) score-=1.65f;
                    if(attackers[j]==CrewWatch.Id(other) && Watch.Poses[other].Health.HP<=35) score-=1.5f;
                }
                if(guard.Feet.x*here.x<0) score+=Mathf.Abs(here.z-fight.Gate);
                if(opponent[slot]==j) score-=.62f;
                if(advance[other]>=1 && !Watch.Poses[other].Health.Dead && opponent[other]==j) score+=1.6f;
                if(guard.Health.HP<=PatrolRange.CutDamage(Item.Cutlass)) score-=.85f;
                if(score>=cost) continue;
                best=j;
                cost=score;
            }
            return best;
        }

        void Attack(int slot,float dt)
        {
            ref var pirate=ref Watch.Poses[slot];
            var guards=Range.Watch[fight.Ship];
            var here=crossing.There(pirate.Feet);
            here.y=0;
            pirate.Feet=crossing.Here(here);
            int foe=opponent[slot]=PickOpponent(slot,here);
            if(foe<0)
            {
                var post=LandingPost(slot);
                if(!HoldEntry(out var lead,out bool alive) && alive)
                {
                    var beside=lead+Vector3.forward*Mathf.Sign(LaneOffset(slot));
                    post=fight.OpenDeck(beside) ? beside : Vector3.MoveTowards(lead,here,1);
                }
                if((here-post).sqrMagnitude>.1f) WalkTo(slot,crossing.Here(OnDeck(here,post)),dt);
                else pirate.Facing=Bearing(crossing.Here(new Vector3(0,0,fight.Gate))-pirate.Feet);
                pirate.Action=TaskAtSea.Charge;
                return;
            }
            ref var guard=ref guards[foe];
            Vector3 toward=crossing.Here(guard.Feet)-pirate.Feet;
            pirate.Facing=Bearing(toward);
            pirate.Action=TaskAtSea.Slash;
            float now=AuthorityFrame.Time;
            bool inReach=toward.sqrMagnitude<=PatrolRange.CutReach*PatrolRange.CutReach;
            if((!inReach || now<nextCut[slot]-.4f) && FallBack(slot,here,guard.Feet,out var cover))
            {
                if((cover-here).sqrMagnitude>.12f) WalkTo(slot,crossing.Here(OnDeck(here,cover)),dt);
                pirate.Action=TaskAtSea.Charge;
                return;
            }
            if(!inReach)
            {
                var spot=FightingSpot(here,guard.Feet,-1,CrewWatch.Id(slot));
                var goal=crossing.Here(OnDeck(here,spot));
                WalkTo(slot,goal,dt);
                if(pirate.Action==TaskAtSea.Walk) pirate.Action=TaskAtSea.Charge;
                return;
            }
            if(now<nextCut[slot]) return;
            pirate.ActionStart=now;
            nextCut[slot]=now+SlashInterval;
            guard.Health.Damage(PatrolRange.CutDamage(Item.Cutlass),guard.Feet-here);
            if(guard.Health.Dead) guard.Reaction=default;
        }

        bool ChooseBoarder(int slot,bool engaged,Vector3 feet,out ulong target,out Vector3 position)
        {
            ulong found=0;
            float nearest=float.PositiveInfinity;
            Vector3 point=default;
            void Consider(ulong id,Vector3 p)
            {
                if(p.y<0 && !crossing.Away(p)) return;
                float d=Vector3.Distance(feet,p);
                if(engaged)
                {
                    if(!crossing.Away(p)) d+=12;
                    if(attackers[slot]==id) d-=.85f;
                    for(int j=0;j<attackers.Length;j++)
                        if(j!=slot && attackers[j]==id && !Range.Watch[fight.Ship][j].Health.Disabled)
                            d+=1.35f;
                }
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
            attackers[slot]=engaged ? found : 0;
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

        enum Defence { Front, Flank, Cover, Reserve }

        // Only two bayonets close on one attacker. The second takes a
        // shoulder. Refill ranks from the surviving watch on this deck.
        Defence Assignment(int i,ulong target,Vector3 mark,float age)
        {
            var guards=Range.Watch[fight.Ship];
            var guard=guards[i];
            int alive=0,closer=0;
            float gap=(crossing.Here(guard.Feet)-mark).sqrMagnitude;
            for(int j=0;j<guards.Length;j++)
            {
                if(guards[j].Health.Disabled) continue;
                alive++;
                if(i==j || target==0 || attackers[j]!=target) continue;
                float other=(crossing.Here(guards[j].Feet)-mark).sqrMagnitude;
                if(other<gap || other==gap && j<i) closer++;
            }
            if(closer>=2) return Defence.Reserve;
            if(gap>1.6f*1.6f && alive>2)
            {
                if(guard.Role==PatrolRange.WatchRole.Captain && age<6) return Defence.Reserve;
                if(guard.Role==PatrolRange.WatchRole.Rifleman && age<MusketReload+3 && gap>2.4f*2.4f)
                    return Defence.Cover;
            }
            return closer==0 ? Defence.Front : Defence.Flank;
        }

        bool ClearBarrel(int slot,Vector3 eye,Vector3 ray,float distance)
        {
            var guards=Range.Watch[fight.Ship];
            var dir=ray.normalized;
            for(int j=0;j<guards.Length;j++)
            {
                if(slot==j || guards[j].Health.Dead) continue;
                var offset=crossing.Here(guards[j].Feet)-eye;
                float along=Vector3.Dot(offset,dir);
                if(along<=0 || along>=distance) continue;
                var gap=dir*along-offset;
                if(gap.y>0 && gap.y<CharacterBody.Height &&
                    gap.x*gap.x+gap.z*gap.z<CharacterBody.Radius*CharacterBody.Radius) return false;
            }
            return true;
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
                    MoveGuard(i,post,dt,false);
                    continue;
                }

                var mark=Boarding.Chain(fight.Side,i%2);
                ulong target=0;
                bool contact=fight.Bridged && ChooseBoarder(i,engaged,feet,out target,out mark);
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
                        now>=fire[i] && (guard.FiredAt==0 || now-guard.FiredAt>=MusketReload) &&
                        ClearBarrel(i,eye,ray,(aim-eye).magnitude))
                    {
                        fire[i]=now+.15f;
                        FireAtBoarder(ref guard,eye,ray);
                    }
                    continue;
                }
                if(guard.Action==TaskAtSea.Rise && now-guard.ActionStart<Boarding.RiseSeconds) continue;
                var duty=Assignment(i,target,mark,now-invasion);
                if(duty==Defence.Reserve)
                {
                    thrust[i]=0;
                    if(!inPlace) MoveGuard(i,post,dt,false);
                    else guard.Action=TaskAtSea.Ready;
                    continue;
                }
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
                if(contact && local.x*fight.Bank<fight.Beam-.32f && duty!=Defence.Cover)
                    MoveGuard(i,FightingSpot(guard.Feet,local,i,flank:duty==Defence.Flank),dt,true);
                else
                {
                    // Hold the entry if the attackers have gone back for repairs.
                    guard.Action=TaskAtSea.Aim;
                    if(contact && now>=fire[i] && (guard.FiredAt==0 || now-guard.FiredAt>=MusketReload) &&
                        ClearBarrel(i,eye,ray,ray.magnitude))
                    {
                        fire[i]=now+.25f;
                        FireAtBoarder(ref guard,eye,ray);
                    }
                }
            }
        }

        void MoveGuard(int i,Vector3 goal,float dt,bool charge)
        {
            ref var guard=ref Range.Watch[fight.Ship][i];
            var next=OnDeck(guard.Feet,goal);
            var step=StepPast(0,guard.Feet,next,dt*(charge ? 3.45f : 2.12f),i);
            if(step==guard.Feet)
            {
                guard.Action=TaskAtSea.Ready;
                return;
            }
            float stern=fight.Tier==0 ? -7.12f : fight.Tier==1 ? -8.82f : -10.2f;
            float high=fight.Tier==0 ? .45f : fight.Tier==1 ? .9f : 1.1f;
            step.y=high*Mathf.InverseLerp(stern+1,stern,step.z);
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
