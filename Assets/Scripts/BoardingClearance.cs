using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // A plank ends on a short set of steps. The file on those steps has
        // no sidestep available. Leave it a shoulder's width at deck level
        // and fight at sword distance from the leading boot. Release each
        // strip independently as the carriers reach the prize.
        float LandingRoom(Vector3 feet,out Vector3 nearest)
        {
            nearest=default;
            float best=4;
            if(gangways==null || fight.Stage is not (Boarding.Phase.Haul or Boarding.Phase.Lay or Boarding.Phase.Storm)
                || Mathf.Abs(feet.y)>1.65f) return best;
            bool Waiting(int post)
            {
                int slot=berthAt[post];
                return slot>=0 && advance[slot]<1 && !Watch.Poses[slot].Health.Disabled;
            }
            for(int post=0;post<berthAt.Length;post+=2)
            {
                bool first=Waiting(post),second=Waiting(post+1);
                if(!first && !second) continue;
                var landing=gangways.Entry(fight,post/2);
                float width=0;
                if(first && second) width=Boarding.PassingLane;
                else landing.z+=fight.Ahead*LaneOffset(berthAt[first ? post : post+1]);
                float dz=Mathf.Abs(feet.z-landing.z)-width;
                if(dz>1.25f) continue;
                // The middle of a double file is not a safe post. Take the
                // signed distance to its outside edges, including the descent.
                float dx=fight.Bank*(landing.x-feet.x);
                float d=dx>0 && dz>0 ? Mathf.Sqrt(dx*dx+dz*dz) : Mathf.Max(dx,dz);
                if(d<best) { best=d; nearest=landing; }
            }
            return best;
        }

        bool ClosesLanding(Vector3 from,Vector3 to,bool naval)
        {
            if(gangways==null || !fight.Caught) return false;
            float min=naval ? .87f : .712f;
            var after=LandingRoom(to,out _);
            return after<min && after+.00001f<LandingRoom(from,out _);
        }

        bool ClearLanding(int slot,bool naval,Vector3 here,float dt)
        {
            var d=LandingRoom(here,out var near);
            if(d>=(naval ? .81f : .685f)) return false;
            var path=new Passage(this,naval ? 0 : CrewWatch.Id(slot),naval ? slot : -1);
            var best=here;
            float score=d;
            // Prefer backing up to the centre of the deck. A gun or hatch
            // may only leave an opening along the ship.
            for(int n=0;n<10;n++)
            {
                float angle=(n/2)*22.5f*(n%2==0 ? 1 : -1);
                var dir=Quaternion.Euler(0,angle,0)*Vector3.right*(-fight.Bank);
                var at=here+dir*dt*2.12f;
                float room=LandingRoom(at,out _);
                // Back down the length of the strip if there is no room to
                // step sideways yet. Distance to an edge can stay constant.
                float exit=Vector3.Distance(near,here)-Vector3.Distance(near,at);
                float gain=room+.08f*exit+.13f*(Mathf.Abs(at.z-near.z)-Mathf.Abs(here.z-near.z));
                if(gain<=score+.000001f || !fight.OpenDeck(at)) continue;
                if(!path.Clear(naval ? here : crossing.Here(here),naval ? at : crossing.Here(at),false)) continue;
                best=at;
                score=gain;
            }
            if(best==here) return false;
            if(fight.Plan!=null && fight.Plan.Floor(best,out float y,broken:fight.BrokenStores))
                best.y=y;
            else if(fight.Plan==null) best.y=fight.QuarterFloor(best.z);
            if(naval)
            {
                ref var guard=ref Range.Watch[fight.Ship][slot];
                guard.Facing=(short)Mathf.RoundToInt(Bearing(near-best));
                guard.Action=TaskAtSea.GuardStep;
                guard.Feet=best;
            }
            else
            {
                ref var pirate=ref Watch.Poses[slot];
                pirate.Facing=Bearing(crossing.Here(best)-pirate.Feet);
                pirate.Action=TaskAtSea.Walk;
                pirate.Feet=crossing.Here(best);
            }
            return true;
        }

        // Test a candidate in the prize's deck frame, away from the client
        // camera and the visual IK. A free lane belongs to that stroke only.
        // Any number of fighters can commit at once on separate lines.
        static bool MeetsSailor(Vector3 a,Vector3 b,Vector3 feet,float lowered=0)
        {
            const float reach=CharacterBody.Radius+.038f;
            float top=CharacterBody.Height-lowered;
            if(feet.y>Mathf.Max(a.y,b.y)+.04f || feet.y+top<Mathf.Min(a.y,b.y)-.04f ||
                feet.x<Mathf.Min(a.x,b.x)-reach || feet.x>Mathf.Max(a.x,b.x)+reach ||
                feet.z<Mathf.Min(a.z,b.z)-reach || feet.z>Mathf.Max(a.z,b.z)+reach) return false;
            // Closest points between the steel and a vertical capsule. If
            // the projection is above the cap, project back from the cap.
            var low=feet+Vector3.up*CharacterBody.Radius;
            var high=feet+Vector3.up*(top-CharacterBody.Radius);
            var delta=b-a;
            var u=Mathf.Clamp01(((feet.x-a.x)*delta.x+(feet.z-a.z)*delta.z)/
                Mathf.Max(.000001f,delta.x*delta.x+delta.z*delta.z));
            var near=a+delta*u;
            var body=new Vector3(feet.x,Mathf.Clamp(near.y,low.y,high.y),feet.z);
            u=Mathf.Clamp01(Vector3.Dot(body-a,delta)/Mathf.Max(.000001f,delta.sqrMagnitude));
            return (body-(a+delta*u)).sqrMagnitude<reach*reach;
        }

        bool SweepsAlly(int slot,bool guard,Vector3 a,Vector3 b)
        {
            if(guard)
            {
                var line=Range.Watch[fight.Ship];
                for(int j=0;j<line.Length;j++)
                {
                    ref var other=ref line[j];
                    if(j!=slot && other.Combatant && MeetsSailor(a,b,other.Feet,other.Crouch(AuthorityFrame.Time)))
                        return true;
                }
            }
            else
            {
                for(int j=0;j<Watch.Poses.Length;j++)
                {
                    ref var other=ref Watch.Poses[j];
                    if(j!=slot && other.Recruit!=0 && !other.Health.Dead &&
                        MeetsSailor(a,b,crossing.There(Watch.BodyAt(j)))) return true;
                }
                foreach(var member in crew.Values)
                    if(!member.Health.Dead && MeetsSailor(a,b,crossing.There(member.Pose.Feet),member.Pose.Lowered))
                        return true;
            }
            return false;
        }

        bool TimberInWay(Vector3 a,Vector3 b)
        {
            var v=b-a;
            float distance=v.magnitude;
            return distance>.01f && !Range.ClearDeckShot(fight.Ship,a,v/distance,distance);
        }

        // Ranges are measured along the attack, not between decks. A
        // crouching jab can reach down a step. An uphill guard must raise
        // the point or move before it can present the same threat.
        static bool InHeight(TaskAtSea action,float rise)
        {
            return action switch
            {
                TaskAtSea.LowThrust=>rise>=-.91f && rise<=.43f,
                TaskAtSea.Thrust=>rise>=-.75f && rise<=.86f,
                TaskAtSea.ButtStrike=>Mathf.Abs(rise)<=.55f,
                TaskAtSea.Chop=>rise>=-.86f && rise<=.69f,
                _=>Mathf.Abs(rise)<=.69f
            };
        }

        // A moving ally can enter after commitment. Let the attack cost
        // its normal recovery and miss, without redirecting its damage.
        bool OpenContact(int slot,bool guard,Vector3 feet,Vector3 foe,TaskAtSea action)
        {
            if(!InHeight(action,foe.y-feet.y)) return false;
            var line=Vector3.ProjectOnPlane(foe-feet,Vector3.up).normalized;
            var a=feet+Vector3.up*1.23f+line*.11f;
            var b=foe+ContactPlace(action,foe-feet);
            return !SweepsAlly(slot,guard,a,b) && !TimberInWay(a,b);
        }

        // Measure height from the attacking shoulder, then confine it to
        // the target's trunk on their own step. At close quarters present
        // the flat of the chest instead of putting the mark behind the guard.
        static Vector3 ContactPlace(TaskAtSea action,Vector3 offset,float lowering=0,Vector3 aim=default)
        {
            var delta=Vector3.ProjectOnPlane(offset,Vector3.up);
            float gap=delta.magnitude;
            if(action==TaskAtSea.Slash && aim.sqrMagnitude>.0001f)
            {
                // The approved diagonal meets the near shoulder of a moving
                // opponent. Pick that side of the existing hit capsule, never
                // aim the wrist at a point behind a fighter moving across it.
                var f=Vector3.ProjectOnPlane(aim,Vector3.up).normalized;
                var right=Vector3.Cross(Vector3.up,f);
                float distance=Vector3.Dot(delta,f);
                float tip=Mathf.InverseLerp(.905f,1.406f,distance-.142f);
                var onEdge=f*Mathf.Lerp(.905f,1.406f,tip)+right*Mathf.Lerp(-.043f,.049f,tip);
                float chest=Mathf.Clamp(Mathf.Lerp(1.16f,1.555f,tip)-offset.y,
                    .79f-lowering*.65f,1.46f-lowering);
                return Vector3.up*chest+Vector3.ClampMagnitude(onEdge-delta,.212f);
            }
            float line=action==TaskAtSea.Chop ? 1.435f : action==TaskAtSea.LowThrust ? .99f : 1.245f;
            float height=Mathf.Clamp(line-offset.y,.753f-lowering*.64f,1.478f-lowering);
            float near=Cutting(action) ? Mathf.Lerp(.042f,.25f,
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(.81f,1.2f,gap))) : .21f;
            return Vector3.up*height-delta.normalized*near;
        }

        // Remember only strokes that have actually started. A crew mate
        // approaching from the side sees the sweep before taking their next
        // step. This never prevents a strike in a separate clear opening.
        sealed class SwingRoom
        {
            internal readonly Vector3[] baseAt=new Vector3[12],tipAt=new Vector3[12];
            internal readonly float[] at=new float[12];
            internal Vector3 origin;
            internal float started;
            internal TaskAtSea stroke;
            internal bool committed;

            // A hand reaching away from the body can be well outside
            // the capsule. Honour its space for the instant the two
            // weapons actually pass one another.
            internal bool AcrossHands(Vector3 start,Vector3 end,float time)
            {
                float age=time-started;
                if(!committed || age<0 || age>at[^1]+.052f || (start-origin).sqrMagnitude>8.41f)
                    return false;
                int k=0;
                while(k<at.Length-1 && at[k]<age) k++;
                float t=k==0 ? 0 : Mathf.InverseLerp(at[k-1],at[k],age);
                var a=k==0 ? baseAt[k] : Vector3.Lerp(baseAt[k-1],baseAt[k],t);
                var b=k==0 ? tipAt[k] : Vector3.Lerp(tipAt[k-1],tipAt[k],t);
                var line=end-start;
                float inv=1/Mathf.Max(.00001f,line.sqrMagnitude);
                bool Crosses(Vector3 p)
                {
                    float u=Mathf.Clamp01(Vector3.Dot(p-start,line)*inv);
                    return (p-start-u*line).sqrMagnitude<.114f*.114f;
                }
                var along=(b-a).normalized;
                return Cutting(stroke) ? Crosses(a-.073f*along) :
                    Crosses(a+.36f*along) || Crosses(a+.661f*along);
            }

            internal bool Closing(Vector3 from,Vector3 to,float now)
            {
                float age=now-started;
                if(age<0 || age>at[^1]+.072f || (to-origin).sqrMagnitude>6.76f) return false;
                bool Enters(Vector3 a,Vector3 b)
                {
                    if(!MeetsSailor(a,b,to)) return false;
                    if(!MeetsSailor(a,b,from)) return true;
                    // Someone backing out of the arc must be able to leave.
                    var axis=Vector3.ProjectOnPlane(b-a,Vector3.up);
                    var d=Vector3.ProjectOnPlane(from-a,Vector3.up);
                    d-=axis*Mathf.Clamp01(Vector3.Dot(d,axis)/Mathf.Max(.000001f,axis.sqrMagnitude));
                    return Vector3.Dot(to-from,d)<-.00001f;
                }
                for(int n=0;n<at.Length;n++)
                {
                    if(at[n]+.072f<age) continue;
                    if(at[n]>age+.274f) break;
                    if(Enters(baseAt[n],tipAt[n]) || n>0 && Enters(tipAt[n-1],tipAt[n])) return true;
                }
                return false;
            }
        }
        SwingRoom[] guardRoom,crewRoom;

        bool ClosesSwing(int slot,bool guard,Vector3 from,Vector3 to)
        {
            var rooms=guard ? guardRoom : crewRoom;
            if(rooms==null || fight.Stage!=Boarding.Phase.Storm) return false;
            var line=Range.Watch[fight.Ship];
            float now=AuthorityFrame.Time;
            for(int j=0;j<rooms.Length;j++)
            {
                var room=rooms[j];
                if(j==slot || room==null || !room.committed || now-room.started>1) continue;
                if(guard)
                {
                    if(j>=line.Length || !line[j].Combatant || line[j].Action!=room.stroke) continue;
                }
                else if(j>=Watch.Poses.Length || Watch.Poses[j].Health.Disabled || Watch.Poses[j].Action!=room.stroke)
                    continue;
                if(room.Closing(from,to,now)) return true;
            }
            return false;
        }

        // Approved B cut, sampled from the 02U grip in deck metres.
        // Seven wind-up samples include key 19. The other five follow
        // the descending edge in 48 ms steps. The server can reserve the
        // correct shoulder and follow-through without loading a client rig.
        static readonly (Vector3 heel, Vector3 tip)[] cutPath={
            (new Vector3(.111f,1.148f,.401f),new Vector3(.078f,1.690f,.750f)),
            (new Vector3(.255f,1.354f,.273f),new Vector3(.335f,1.985f,.386f)),
            (new Vector3(.348f,1.495f,.181f),new Vector3(.343f,2.137f,.110f)),
            (new Vector3(.336f,1.529f,.191f),new Vector3(.166f,2.132f,.036f)),
            (new Vector3(.325f,1.515f,.358f),new Vector3(.153f,2.112f,.180f)),
            (new Vector3(.230f,1.401f,.748f),new Vector3(.346f,2.022f,.871f)),
            (new Vector3(-.036f,1.163f,.903f),new Vector3(.059f,1.558f,1.405f)),
            (new Vector3(-.199f,.914f,.766f),new Vector3(-.243f,.858f,1.407f)),
            (new Vector3(-.179f,.889f,.642f),new Vector3(-.252f,.731f,1.264f)),
            (new Vector3(-.106f,.921f,.557f),new Vector3(-.105f,.881f,1.201f)),
            (new Vector3(.042f,1.027f,.488f),new Vector3(.080f,1.348f,1.047f)),
            (new Vector3(.072f,1.111f,.442f),new Vector3(.020f,1.621f,.836f))
        };

        // Use the measured service steel and the action clock, including
        // the portion of the recovery where the edge still crosses a flank.
        bool StrokeClear(int slot,bool guard,Vector3 here,Vector3 target,TaskAtSea task,int take)
        {
            if(!InHeight(task,target.y-here.y)) return false;
            var forward=Vector3.ProjectOnPlane(target-here,Vector3.up);
            if(forward.sqrMagnitude<.01f) return false;
            float hit=ContactTime(task);
            var turn=Quaternion.LookRotation(forward);
            bool blade=Cutting(task);
            bool heel=task==TaskAtSea.ButtStrike;
            float gap=forward.magnitude;
            // Inside the hilt a full diagonal would start beyond the
            // opponent. Leave room for the short rising or overhead cut.
            if(task==TaskAtSea.Slash && gap<.978f) return false;
            // Test the hand, the strong of the blade and the swept tip. Use
            // a separate path for the long arm as its point must pass the
            // target's side when the heel strikes.
            var end=GunEffects.Tip(blade ? Item.OfficerCutlass : Item.Musket);
            var prior=Vector3.zero;
            var rooms=guard ? guardRoom : crewRoom;
            var room=rooms!=null && (uint)slot<rooms.Length ? (rooms[slot]??=new SwingRoom()) : null;
            if(room!=null) room.committed=false;
            for(int n=0;n<=11;n++)
            {
                float t=n<7 ? hit*(n+1)/7 : hit+.048f*(n-6);
                float Ease(float from,float to)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,t));
                Vector3 grip;
                Quaternion angle;
                if(blade)
                {
                    var p=CombatMotion.BoardingCut(t,hit,.29f,task==TaskAtSea.Backcut,task==TaskAtSea.Chop,false,take).Steel;
                    float amount=Ease(0,.14f)*(1-Ease(hit+.12f,hit+.29f));
                    grip=Vector3.Lerp(new Vector3(.29f,1.16f,.374f),p.Grip,amount);
                    angle=Quaternion.Slerp(Quaternion.Euler(-43,-12,-21),p.Turn,amount);
                }
                else
                {
                    float press=Ease(hit-.21f,hit)-Ease(hit+.04f,hit+.29f);
                    float load=Ease(0,hit-.21f)-Ease(hit-.21f,hit);
                    float shortStock=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.03f,1.64f,gap));
                    float yaw=Mathf.Lerp(6*load-5.6f,-85,Mathf.Lerp(
                        1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.13f,1.87f,gap)),shortStock,press));
                    bool low=task==TaskAtSea.LowThrust;
                    float pitch=Mathf.Lerp(-7,-4,press)-(low ? 5*(press+load) : 0);
                    float available=gap-Mathf.Lerp(.29f,.065f,press);
                    float extent=end.z*Mathf.Cos(pitch*Mathf.Deg2Rad)*Mathf.Cos(yaw*Mathf.Deg2Rad);
                    float z=Mathf.Clamp((available-extent)/PirateModel.BodyScale,-.155f,.08f+.33f*press-.15f*load);
                    if(heel)
                    {
                        float rotate=Ease(0,hit-.12f)-Ease(hit+.08f,hit+.31f);
                        pitch=Mathf.Lerp(pitch,5+9*press,rotate);
                        yaw=Mathf.Lerp(yaw,-87-27*press,rotate);
                        z=Mathf.Lerp(.234f,.275f+.285f*press,rotate);
                    }
                    grip=new Vector3(.16f-(heel ? .205f*press : 0),1.15f+
                        (heel ? .13f*press : low ? -.16f*(press+load) : 0),z);
                    angle=Quaternion.Euler(pitch,yaw,0);
                }
                var hand=here+turn*(grip*PirateModel.BodyScale);
                var weapon=turn*angle;
                var start=blade ? hand : hand-weapon*Vector3.forward*.36f;
                var tip=hand+weapon*end;
                if(task==TaskAtSea.Slash && (!guard ||
                    Range.Watch[fight.Ship][slot].Role!=PatrolRange.WatchRole.Shipwright))
                {
                    start=here+turn*cutPath[n].heel;
                    tip=here+turn*cutPath[n].tip;
                }
                if(SweepsAlly(slot,guard,start,tip) || TimberInWay(start,tip) ||
                    n>0 && (SweepsAlly(slot,guard,prior,tip) || TimberInWay(prior,tip))) return false;
                if(room!=null)
                {
                    float contact=AuthorityFrame.Time+t;
                    for(int j=0;j<rooms.Length;j++)
                        if(j!=slot && rooms[j]!=null && rooms[j].AcrossHands(start,tip,contact))
                            return false;
                    room.at[n]=t;
                    room.baseAt[n]=start;
                    room.tipAt[n]=tip;
                }
                prior=tip;
            }
            if(room!=null)
            {
                room.origin=here;
                room.started=AuthorityFrame.Time;
                room.stroke=task;
                room.committed=true;
            }
            return true;
        }

        bool ChooseStroke(int slot,bool guard,Vector3 here,Vector3 target,int take,ref TaskAtSea task)
        {
            if(StrokeClear(slot,guard,here,target,task,take)) return true;
            if(Stabbing(task))
            {
                if(task==TaskAtSea.ButtStrike) return false;
                task=task==TaskAtSea.LowThrust ? TaskAtSea.Thrust : TaskAtSea.LowThrust;
                return StrokeClear(slot,guard,here,target,task,take);
            }
            var first=task;
            if(first!=TaskAtSea.Chop)
            {
                task=TaskAtSea.Chop;
                if(StrokeClear(slot,guard,here,target,task,take)) return true;
            }
            if(first!=TaskAtSea.Slash)
            {
                task=TaskAtSea.Slash;
                if(StrokeClear(slot,guard,here,target,task,take)) return true;
            }
            task=TaskAtSea.Backcut;
            return first!=task && StrokeClear(slot,guard,here,target,task,take);
        }
    }
}
