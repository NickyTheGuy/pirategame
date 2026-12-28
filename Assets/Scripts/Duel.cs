using Unity.Netcode;
using UnityEngine;
using PirateGame.Gunnery;

namespace PirateGame
{
    // One encounter in Jackal metres. No Transform, view, network clock or physics scene.
    internal sealed partial class Duel
    {
        internal const ushort Revision=4202;
        internal const float Charge=.25f, Full=.6f, Buffer=.15f, Parry=.18f, Emergency=.1f;
        const float StaminaDelay=.6f, BreakTime=.78f, CounterTime=.54f;
        const float StockRange=1.42f, CloseReplyRange=1.65f, RetreatSeconds=.28f, RetreatSpeed=2.5f;
        const float StrafeFactor=.57f;
        static readonly float[] ExitAngles={ 0,45,-45,80,-80 };
        internal const float MaxCueLead=.10f;
        internal enum Action : byte { Ready, Prepare, Strike, Recover, Guard, Flinch, Broken }
        internal enum Move : byte { Cut, Return, Stab, Chop, High, Low, Stock }
        internal enum Press : byte { None, Attack, Defend, Step }
        internal enum Result : byte { None, Miss, Wood, Clash, Block, Parried, Wound, Butt }
        internal enum Region : byte { None, Head, Chest, Arm, Leg }

        internal struct Input : INetworkSerializeByMemcpy
        {
            internal int Round, Sequence;
            internal float Yaw, Pitch;
            internal Vector2 Walk;
            internal Press Edge;
            internal bool Attack, Guard, Duck, Sprint, Start, Reset, Clear, NoBuffer;
        }

        internal struct Fighter : INetworkSerializeByMemcpy
        {
            internal Vector3 Feet, Step, Push;
            internal float Yaw, Pitch, Lowered, Line, Aim, Age, Duration, Active, End;
            internal float StepAge, StepTime, Rest, Pressure, Energy, Posture, Counter, Grace, Penalty;
            internal float GuardWindow, GuardHeight, Pause, Delay, Rebound, BraceCooldown;
            internal bool Retreat, ShortGrip;
            internal bool British, Heavy, Charged, Quick, Backhand, Lean, Used, Braced, EmergencyGuard;
            internal Action Phase;
            internal Move Technique;
            internal CharacterHealth Health;
            internal PatrolRange.BladeWounds Wounds;
            internal Blade Stop;
            internal int Blows, Failures;
            internal Quaternion Facing => Quaternion.Euler(0,Yaw,0);
            internal Vector3 Torso => Feet+Vector3.up*(-Lowered-LeanDrop);
            internal float LeanDrop => Lean && StepTime>0 ? .25f*Mathf.Sin(Mathf.PI*StepAge/StepTime) : 0;
            internal bool Live => Phase==Action.Strike && Age>=Active && Age<=End;
            internal bool Open => Phase==Action.Ready || Phase==Action.Guard;
            internal void Begin(Action phase,float length=0)
            {
                Phase=phase;
                Age=0;
                Duration=length;
                Used=false;
                Pause=0;
            }
            internal void Spend(float amount)
            {
                Energy=Mathf.Max(0,Energy-amount);
                Rest=0;
            }
            internal void Interrupt(float duration,bool broken=false)
            {
                Begin(broken ? Action.Broken : Action.Flinch,duration);
                StepTime=Counter=0;
                Grace=duration+.52f;
            }
        }

        internal struct Snapshot : INetworkSerializeByMemcpy
        {
            internal ulong Captain;
            internal int Round, Tick, Ack, Viewers;
            internal Fighter Player, Regular;
            internal float Time;
            internal bool Started;
            internal bool Over => Player.Health.Dead || Regular.Health.Dead;
        }

        internal struct Contact : INetworkSerializeByMemcpy
        {
            internal int Round, Serial, Tick, Damage;
            internal Result Outcome;
            internal Region Part;
            internal bool British;
            internal Vector3 Point;
        }

        internal Snapshot State;
        internal System.Action<Contact> Report;
        internal int EmptyGuns;
        internal bool Knockback=true;
        internal float ParrySeconds=Parry;
        internal float CueLead;
        Input held, queued;
        int serial;
        float queuedAge, silence;
        bool readyToPress;

        internal void Reset(ulong id)
        {
            State=new Snapshot {
                Captain=id, Round=State.Round+1,
                Player=new Fighter { Feet=new Vector3(0,0,-5.78f), Pitch=12, Energy=100, Posture=100 },
                Regular=new Fighter { Feet=new Vector3(0,0,-3.93f), Yaw=180, British=true,
                    Technique=Move.High, Energy=100, Posture=100, Delay=.48f }
            };
            held=queued=default;
            serial=0;
            silence=0;
            CueLead=0;
            readyToPress=false;
        }

        internal void Submit(Input key)
        {
            if(State.Over || key.Round!=State.Round || key.Sequence<=State.Ack) return;
            State.Ack=key.Sequence;
            silence=0;
            ref var f=ref State.Player;
            if(key.Clear)
            {
                held=queued=default;
                readyToPress=false;
                if(f.Phase==Action.Prepare || f.Phase==Action.Guard) Recoil(ref f,Pose(f),.18f);
                return;
            }
            if(!readyToPress)
            {
                if(key.Attack || key.Guard || key.Edge!=Press.None || key.Start) return;
                readyToPress=true;
            }
            held=key;
            f.Yaw=key.Yaw;
            f.Pitch=key.Pitch;
            if(key.Start || key.Edge!=Press.None || key.Walk!=Vector2.zero) State.Started=true;
            if(key.Edge==Press.None)
            {
                // Classify the release now. Advancing another tick would turn a 240 ms tap into a heavy.
                // At exhaustion require a fresh held sample before forcing release.
                // A silent connection cannot spend the last reserve on a swing.
                if(f.Phase==Action.Prepare && (!key.Attack ||
                    f.Age>=Charge && f.Energy<22 ||
                    f.Age>Full && f.Energy<=Reserve(f))) Commit(ref f);
                return;
            }
            if(key.NoBuffer) queued=default;
            if(!key.NoBuffer && f.Phase==Action.Recover && f.Duration-f.Age<=Buffer+.00001f)
            {
                queued=key;
                queuedAge=0;
            }
            else Act(ref f,key,0);
        }

        static bool Sprinting(in Fighter f,in Input input) =>
            input.Sprint && input.Walk!=Vector2.zero && !input.Duck && f.Energy>0 && f.Phase==Action.Ready;

        internal static bool SprintThrust(Vector2 walk,bool sprinting) =>
            sprinting && Mathf.Abs(walk.y)>.5f;

        void Act(ref Fighter f,Input key,float buffered)
        {
            bool cancel=f.Phase==Action.Prepare;
            if(!f.Open && !cancel) return;
            if(key.Edge==Press.Attack)
            {
                if(cancel || f.Phase==Action.Guard && f.Counter<=0 && f.Age<f.GuardWindow) return;
                f.Quick=f.Counter>0;
                f.Counter=0;
                f.Heavy=f.Charged=f.Used=false;
                // Choose once on the press. A change of footing during
                // preparation cannot swap the blade to the opposite side.
                f.Technique=SprintThrust(key.Walk,Sprinting(f,key)) ? Move.Stab :
                    f.Backhand ? Move.Return : Move.Cut;
                // Share the take with the other client using the same blow
                // counter the regular already advances for each windup.
                f.Blows++;
                f.Begin(Action.Prepare);
            }
            else if(key.Edge==Press.Defend)
            {
                if(f.Phase==Action.Guard && f.Counter<=0) return;
                f.EmergencyGuard=cancel;
                if(cancel) f.Spend(10);
                f.Begin(Action.Guard);
                f.GuardWindow=Mathf.Max(0,(cancel ? Emergency : ParrySeconds)-buffered);
                f.GuardHeight=State.Regular.Technique==Move.Low ? .96f : 1.33f;
                f.Braced=false;
                queued=default;
            }
            else if(key.Edge==Press.Step && f.StepTime==0)
            {
                bool back=key.Walk.y<-.5f, forward=key.Walk.y>.5f;
                float cost=back ? 15 : 12;
                if(f.Energy<cost) return;
                if(cancel || f.Phase==Action.Guard) f.Begin(Action.Ready);
                f.Spend(cost);
                f.StepAge=0;
                f.Lean=key.Walk.sqrMagnitude<.01f;
                f.StepTime=f.Lean ? .20f : back ? .32f : forward ? .25f : .28f;
                f.Step=f.Facing*new Vector3(key.Walk.x,0,key.Walk.y).normalized*
                    (back ? .95f : forward ? .65f : .80f);
                queued=default;
            }
        }

        static float Reserve(in Fighter f) => f.Energy>=28 ? 28 : 22;

        static void Commit(ref Fighter f)
        {
            f.Heavy=f.Age+.00001f>=Charge && f.Energy>=22;
            f.Charged=f.Heavy && f.Age+.00001f>=Full && f.Energy>=28;
            if(f.Heavy && f.Pitch<6 && f.Technique!=Move.Stab) f.Technique=Move.Chop;
            bool tired=f.Energy<10;
            f.Spend(f.Charged ? 28 : f.Heavy ? 22 : 10);
            f.Line=f.Yaw;
            f.Aim=f.Pitch;
            f.Backhand=f.Technique==Move.Cut;
            f.Active=f.Heavy ? .16f : tired ? .25f : f.Quick ? .065f : .12f;
            f.End=f.Active+(f.Heavy ? .26f : tired ? .32f : .20f);
            f.Begin(Action.Strike,f.End);
        }

        static void StepBody(ref Fighter f,float dt)
        {
            f.Age+=dt;
            f.Rest+=dt;
            f.Pressure+=dt;
            f.Counter=Mathf.Max(0,f.Counter-dt);
            f.Grace=Mathf.Max(0,f.Grace-dt);
            f.Penalty=Mathf.Max(0,f.Penalty-dt);
            f.Rebound=Mathf.Max(0,f.Rebound-dt);
            f.BraceCooldown=Mathf.Max(0,f.BraceCooldown-dt);
            if(f.Penalty==0) f.Failures=0;
            if(f.Health.Dead) { f.Health.Step(dt); return; }
            f.Health.StepMelee(dt,false);
            if(f.Pressure>1 && f.Phase!=Action.Broken) f.Posture=Mathf.Min(100,f.Posture+22*dt);
            if(f.Phase==Action.Recover || f.Phase==Action.Flinch || f.Phase==Action.Broken)
            {
                if(f.Age>=f.Duration)
                {
                    if(f.Phase==Action.Broken) f.Posture=55;
                    f.Begin(Action.Ready);
                }
            }
        }

        void Player(ref Fighter f,float dt)
        {
            if(f.Phase==Action.Guard && f.Rebound<=0)
            {
                float h=State.Regular.Technique==Move.Low ? .96f : 1.33f;
                f.GuardHeight=Mathf.MoveTowards(f.GuardHeight,h,dt*3);
            }
            if(queued.Edge!=Press.None)
            {
                queuedAge+=dt;
                if(f.Phase==Action.Ready && queuedAge<=Buffer+dt) Act(ref f,queued,queuedAge);
                if(f.Phase!=Action.Recover || queuedAge>Buffer+dt) queued=default;
            }
            if(f.Phase==Action.Guard && f.Age>f.GuardWindow && !f.Braced)
            {
                if(!f.Used && !f.EmergencyGuard)
                {
                    f.Spend(Mathf.Min(12,2+2*f.Failures++));
                    f.Penalty=1.2f;
                }
                f.Braced=true;
            }
            if(f.Phase==Action.Guard && !held.Guard && (f.Braced || f.Used) && f.Rebound<=.08f)
            {
                if(f.Used || f.Age>.32f) f.Begin(Action.Ready);
                else Recoil(ref f,Pose(f),.16f);
            }
            if(f.Phase==Action.Prepare)
            {
                if(!held.Attack) Commit(ref f);
                else if(f.Age>Full && f.Energy>Reserve(f))
                    f.Spend(Mathf.Min(dt*5,f.Energy-Reserve(f)));
            }
            if(f.Phase==Action.Strike && f.Age<f.Active)
                f.Line=Mathf.MoveTowardsAngle(f.Line,f.Yaw,dt*(f.Heavy ? 40 : 85));
            f.Lowered=Mathf.MoveTowards(f.Lowered,held.Duck ? DeckLayout.CrouchDrop : 0,
                dt*DeckLayout.CrouchDrop/DeckLayout.CrouchSeconds);
            bool sprint=Sprinting(f,held);
            if(sprint) f.Spend(6*dt);
            float speed=held.Duck ? DeckLayout.CrouchFactor : sprint ? DeckLayout.SprintFactor : 1;
            if(f.Phase is Action.Flinch or Action.Broken) speed=0;
            if(f.Phase==Action.Strike) speed*=.4f;
            if(f.Phase==Action.Recover && f.Rebound>0) speed*=.4f;
            // A committed step covers ground faster than ordinary lateral footwork.
            var walk=new Vector3(held.Walk.x*StrafeFactor,0,held.Walk.y);
            var delta=f.Facing*walk*(DeckLayout.Speed*speed*dt);
            if(f.StepTime>0)
            {
                float u=Mathf.Clamp01(f.StepAge/f.StepTime);
                f.StepAge+=dt;
                float v=Mathf.Clamp01(f.StepAge/f.StepTime);
                delta=f.Step*((1-u)*(1-u)-(1-v)*(1-v));
                if(v>=1) f.StepTime=0;
            }
            MoveFeet(ref f,State.Regular.Feet,delta,dt);
            RecoverEffort(ref f,held.Walk!=Vector2.zero,dt);
        }

        static void RecoverEffort(ref Fighter f,bool moving,float dt)
        {
            if(f.Open && f.Rest>StaminaDelay && f.StepTime==0)
                f.Energy=Mathf.Min(100,f.Energy+dt*(f.Phase==Action.Guard ? 10 : moving ? 25 : 35));
        }

        // Test the whole backstep before committing. A gun or mast can force an angled exit.
        Vector3 ExitLine(Vector3 feet,Vector3 away)
        {
            Vector3 best=default;
            float clearance=0;
            foreach(float turn in ExitAngles)
            {
                var path=Quaternion.Euler(0,turn,0)*away;
                for(int n=1;n<=10;n++)
                {
                    var p=feet+path*(n*.1f*RetreatSpeed*RetreatSeconds);
                    if(!OnDeck(p)) break;
                    float score=n*(1-.004f*Mathf.Abs(turn));
                    if(score>clearance) { best=path; clearance=score; }
                    if(turn==0 && n==10) return best;
                }
            }
            return best;
        }

        // Read distance and visible facing only. Once planted the point cannot track a dodge.
        void Opponent(ref Fighter f,float dt)
        {
            var to=State.Player.Feet-f.Feet;
            float gap=to.magnitude;
            Vector3 delta=default;
            if(f.Phase==Action.Ready && f.Retreat)
            {
                f.Retreat=false;
                f.GuardWindow=0;
                f.Step=ExitLine(f.Feet,-to.normalized);
                f.Begin(Action.Guard,1.06f);
            }
            if(f.Phase==Action.Recover && f.Technique==Move.Stock && f.Rebound<=0)
            {
                if(f.Age<=dt) f.Step=ExitLine(f.Feet,-to.normalized);
                if(f.Age<=RetreatSeconds) delta=f.Step*(RetreatSpeed*dt);
            }
            else if(f.Phase==Action.Guard)
            {
                // Brace across the chest and take a short step back after a wound.
                // A low sweep or a change of angle can still reach the regular.
                if(f.Age<=RetreatSeconds) delta=f.Step*(RetreatSpeed*dt);
                if(f.Age>=f.Duration) f.Begin(Action.Ready);
            }
            else if(f.Open)
            {
                float angle=Mathf.Atan2(to.x,to.z)*Mathf.Rad2Deg;
                f.Yaw=Mathf.MoveTowardsAngle(f.Yaw,angle,220*dt);
                f.Delay-=dt;
                if(gap>=1.87f) delta=to.normalized*(2.32f*dt);
                if(gap<1.87f && f.Delay<=0 && f.Energy>=10 && Mathf.Abs(Mathf.DeltaAngle(f.Yaw,angle))<10)
                {
                    // If they follow the stock back, shorten the next jab instead of looping
                    // a nonlethal shove. Keep the normal point at full distance.
                    f.ShortGrip=f.Technique==Move.Stock && gap<CloseReplyRange;
                    f.Technique=f.ShortGrip ? Move.Low : gap<StockRange ? Move.Stock :
                        f.Blows%2==0 ? Move.High : Move.Low;
                    f.Blows++;
                    f.Line=f.Yaw;
                    f.Aim=State.Player.Lowered;
                    f.End=(f.Technique==Move.Stock ? .44f : f.Technique==Move.High ? .78f : .62f)
                        +Mathf.Clamp(CueLead,0,MaxCueLead);
                    f.Active=f.End-(f.Technique==Move.Stock ? .16f : .18f);
                    f.Spend(10);
                    f.Begin(Action.Strike,f.End);
                    f.Delay=.24f;
                }
            }
            if(f.Live) delta=f.Facing*Vector3.forward*(dt*(f.Technique==Move.Stock ? 1.7f : .87f));
            MoveFeet(ref f,State.Player.Feet,delta,dt);
            RecoverEffort(ref f,delta!=Vector3.zero,dt);
        }

        bool OnDeck(Vector3 p) => p.z>=-7.12f && p.z<=.52f &&
            DeckLayout.Clear(p.x,p.z,false,EmptyGuns);

        void MoveFeet(ref Fighter f,Vector3 other,Vector3 delta,float dt)
        {
            delta+=f.Push*dt;
            f.Push=Vector3.MoveTowards(f.Push,Vector3.zero,dt*14);
            int steps=Mathf.Max(1,Mathf.CeilToInt(delta.magnitude/.04f));
            delta/=steps;
            bool Clear(Vector3 from,Vector3 p) => OnDeck(p) && !CharacterBody.Blocks(from,p,other);
            for(int i=0;i<steps;i++)
            {
                var p=f.Feet+delta;
                if(Clear(f.Feet,p)) f.Feet=p;
                else if(Clear(f.Feet,new Vector3(p.x,0,f.Feet.z))) f.Feet.x=p.x;
                else if(Clear(f.Feet,new Vector3(f.Feet.x,0,p.z))) f.Feet.z=p.z;
            }
        }

        internal void Tick(float dt)
        {
            State.Tick++;
            if(!State.Started) return;
            ref var a=ref State.Player;
            ref var b=ref State.Regular;
            if(State.Over)
            {
                if(a.Health.Dead) a.Health.Step(dt);
                else Finish(ref a,dt);
                if(b.Health.Dead) b.Health.Step(dt);
                else Finish(ref b,dt);
                return;
            }
            State.Time+=dt;
            silence+=dt;
            if(silence>.35f && held.Sequence!=0)
            {
                held=queued=default;
                readyToPress=false;
                if(a.Phase is Action.Prepare or Action.Guard) Recoil(ref a,Pose(a),.18f);
            }
            var beforeA=a;
            var beforeB=b;
            StepBody(ref a,dt);
            StepBody(ref b,dt);
            Player(ref a,dt);
            Opponent(ref b,dt);
            Resolve(beforeA,beforeB,dt);
        }

        static void Finish(ref Fighter survivor,float dt)
        {
            // Let the winner recover from the last contact without allowing another hit.
            if(survivor.Phase is Action.Prepare or Action.Strike or Action.Guard)
                Recoil(ref survivor,Pose(survivor),.42f);
            survivor.StepTime=0;
            StepBody(ref survivor,dt);
        }
    }
}
