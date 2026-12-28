using System.Collections;
using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        static void DuelRules()
        {
            var d=new Duel();
            Duel.Contact contact=default;
            int hits=0;
            d.Report=c=> { contact=c; hits++; };
            int seq=0;
            void Key(Duel.Press edge=Duel.Press.None,bool held=false,bool guard=false,Vector2 walk=default,bool duck=false)
            {
                d.Submit(new Duel.Input { Round=d.State.Round, Sequence=++seq, Pitch=12,
                    Start=seq>1, Edge=edge, Attack=held, Guard=guard, Walk=walk, Duck=duck });
            }
            void Reset(float gap=1.85f)
            {
                seq=hits=0;
                contact=default;
                d.Reset(1);
                d.State.Regular.Feet.z=d.State.Player.Feet.z+gap;
                Key();
                Key();
            }
            void Wait(int ticks)
            {
                while(ticks-->0) d.Tick(Time.fixedDeltaTime);
            }
            void Opening(int tick,Duel.Press edge,bool hold,Duel.Result expected)
            {
                Reset();
                // A human sends heartbeats throughout the opening.
                for(int i=0;i<71;i++)
                {
                    Key(i==tick ? edge : Duel.Press.None,false,hold && i>=tick,
                        i==tick && edge==Duel.Press.Step ? Vector2.right : default);
                    Wait(1);
                }
                Verify(contact.Outcome==expected && hits==1,$"Duel opening {edge} tick {tick} expected {expected}, got {contact.Outcome} x{hits}");
            }
            // Exercise the input edge, including a change of direction
            // between press and release. A sprint alone never attacks.
            foreach(var walk in new[]{Vector2.zero,Vector2.left,Vector2.right,Vector2.up,Vector2.down,
                new Vector2(1,1).normalized,new Vector2(-1,1).normalized,
                new Vector2(1,-1).normalized,new Vector2(-1,-1).normalized})
            foreach(bool sprint in new[]{false,true})
            foreach(bool backhand in new[]{false,true})
            {
                Reset();
                d.State.Player.Backhand=backhand;
                var key=new Duel.Input { Round=d.State.Round, Sequence=++seq, Walk=walk, Sprint=sprint, Pitch=12 };
                d.Submit(key);
                Verify(d.State.Player.Phase==Duel.Action.Ready,"Duel movement without attack");
                key.Sequence=++seq; key.Edge=Duel.Press.Attack; key.Attack=true;
                d.Submit(key);
                var expected=sprint && walk.y!=0 ? Duel.Move.Stab : backhand ? Duel.Move.Return : Duel.Move.Cut;
                Verify(d.State.Player.Technique==expected && d.State.Player.Blows==1,"Duel attack selection");
                Key(walk:-walk);
                Verify(d.State.Player.Technique==expected && d.State.Player.Phase==Duel.Action.Strike,
                    "Duel technique changed on release");
            }
            foreach(bool duck in new[]{false,true})
            {
                Reset();
                d.Submit(new Duel.Input { Round=d.State.Round, Sequence=++seq, Edge=Duel.Press.Attack,
                    Attack=true, Walk=Vector2.down, Sprint=true, Duck=duck });
                d.State.Player.Age=Duel.Full;
                d.Submit(new Duel.Input { Round=d.State.Round, Sequence=++seq });
                Verify(d.State.Player.Charged && d.State.Player.Technique==(duck ? Duel.Move.Chop : Duel.Move.Stab),
                    "Duel high charged strike");
            }
            // All three visual takes must coincide while the hit is live.
            foreach(bool british in new[]{false,true})
            foreach(var move in british ? new[]{Duel.Move.High,Duel.Move.Low,Duel.Move.Stock} :
                new[]{Duel.Move.Cut,Duel.Move.Return,Duel.Move.Stab,Duel.Move.Chop})
            {
                var f=new Duel.Fighter { British=british, Technique=move, Active=.16f, End=.4f,
                    Phase=Duel.Action.Strike, Aim=12, Yaw=21, Line=21 };
                var target=new Duel.Fighter();
                target.Health.MeleeHit(10,Vector3.forward);
                target.Health.StepMelee(.08f,false);
                Vector3 lastWind=default,lastFlinch=default;
                for(int n=1;n<=CombatMotion.TakeCount;n++)
                {
                    f.Blows=n;
                    f.Age=.07f;
                    var wind=CombatMotion.DisplayBlade(f,true,default);
                    var flinch=CombatMotion.DuelFlinch(target,f);
                    Verify(n==1 || (wind.Grip-lastWind).magnitude>.003f && (flinch-lastFlinch).magnitude>.04f,
                        "Duel repeated attack and reaction");
                    lastWind=wind.Grip; lastFlinch=flinch;
                    for(int j=0;j<=12;j++)
                    {
                        f.Age=Mathf.Lerp(f.Active,f.End,j/12f);
                        var blade=Duel.Pose(f);
                        var shown=CombatMotion.DisplayBlade(f,true,flinch);
                        Verify(shown.Grip==blade.Grip && shown.Turn==blade.Turn,"Duel live blade drift");
                    }
                }
            }
            Opening(49,Duel.Press.Defend,false,Duel.Result.Parried);
            Verify(d.State.Player.Energy==97 && d.State.Player.Counter>0,"Duel parry cost and counter");
            Opening(10,Duel.Press.Defend,true,Duel.Result.Block);
            Opening(49,Duel.Press.Step,false,Duel.Result.Miss);
            Opening(64,Duel.Press.Defend,false,Duel.Result.Wound);
            Verify(Mathf.RoundToInt(Time.fixedDeltaTime*1000)==20,"Duel timing grid");
            Reset();
            for(int i=0;i<56;i++) { Key(); Wait(1); }
            Verify(hits==0,"Duel first point has not reached the chest at 1120 ms");
            Wait(1);
            Verify(hits==1 && contact.Damage==25,"Duel first wound at 1140 ms");
            Reset(1.16f);
            Key(Duel.Press.Attack);
            Wait(22);
            Verify(hits==1 && contact.Outcome==Duel.Result.Wound && d.State.Regular.Health.HP<100,
                $"Duel one crossing, got {contact.Outcome} x{hits}");
            Reset();
            Key(Duel.Press.Attack,true);
            Wait(12);
            Key(Duel.Press.Defend,false,true);
            Verify(d.State.Player.EmergencyGuard && d.State.Player.GuardWindow==Duel.Emergency &&
                d.State.Player.Energy==90,"Duel defensive cancel");
            Wait(14);
            Verify(hits==0 && d.State.Player.Phase!=Duel.Action.Strike,"Duel no offensive feint");
            foreach(int ticks in new[] { 12,13,29,30,31 })
            {
                Reset();
                for(int i=0;i<ticks;i++) { Key(i==0 ? Duel.Press.Attack : Duel.Press.None,true); Wait(1); }
                Verify(hits==0,"Duel charge cannot land early");
                Key();
                Wait(1);
                Verify(d.State.Player.Heavy==(ticks>12) && d.State.Player.Charged==(ticks>=30),
                    $"Duel hold split {ticks}");
                Key(Duel.Press.Defend);
                Verify(d.State.Player.Phase==Duel.Action.Strike,"Duel committed");
            }
            Reset();
            d.State.Player.Energy=0;
            Key(Duel.Press.Step,false,false,Vector2.left);
            Verify(d.State.Player.StepTime==0,"Duel no exhausted dash");
            for(int i=0;i<15;i++) { Key(i==0 ? Duel.Press.Attack : Duel.Press.None,true); Wait(1); }
            Verify(!d.State.Player.Heavy && d.State.Player.Active>.2f,"Duel tired light");
            Reset();
            d.State.Player.Feet=new Vector3(.78f,0,-4.65f);
            Key(Duel.Press.Step,false,false,Vector2.right);
            Wait(16);
            Verify(d.State.Player.Feet.x<=.91f,"Duel cannon clips movement");
            Reset(1.1f);
            d.State.Player.Health.Damage(97);
            Wait(55);
            Verify(contact.Outcome==Duel.Result.Butt && d.State.Player.Health.HP==1 &&
                d.State.Player.Feet.z< -5.78f,"Duel nonlethal stock creates space");
            foreach(bool duck in new[] { false,true })
            {
                Reset();
                int shoves=0, jabs=0;
                for(int i=0;i<750 && !d.State.Over;i++)
                {
                    int before=hits;
                    Key(walk:Vector2.up,duck:duck);
                    Wait(1);
                    if(hits==before) continue;
                    if(contact.Outcome==Duel.Result.Butt) shoves++;
                    if(contact.Outcome==Duel.Result.Wound) jabs++;
                }
                Verify(shoves>0 && jabs>0 && d.State.Player.Health.Dead,
                    $"Duel cannot crowd the point forever, crouch {duck}, stock {shoves}, jabs {jabs}");
            }
            Reset();
            for(int i=0;i<47;i++) { Key(); Wait(1); }
            d.State.Player.Energy=0;
            d.State.Player.Rest=0;
            Key(Duel.Press.Defend);
            Wait(12);
            Verify(contact.Outcome==Duel.Result.Parried && d.State.Player.Energy==0,"Duel last reserve parry");
            Reset();
            d.State.Player.Posture=10;
            for(int i=0;i<58;i++) { Key(i==3 ? Duel.Press.Defend : Duel.Press.None,false,true); Wait(1); }
            Verify(d.State.Player.Phase==Duel.Action.Broken,"Duel posture break");
            Wait(40);
            Verify(d.State.Player.Posture>=55 && d.State.Player.Phase==Duel.Action.Ready,"Duel break recovers");
            Reset();
            Duel.Recoil(ref d.State.Player,Duel.Pose(d.State.Player),.14f);
            Key(Duel.Press.Attack);
            Key(Duel.Press.Defend,false,true);
            Wait(8);
            Verify(d.State.Player.Phase==Duel.Action.Guard && d.State.Player.GuardWindow<.06f,
                "Duel guard replaces buffered attack without banking the window");
            Reset();
            Key(Duel.Press.Attack,true);
            d.Submit(new Duel.Input { Round=d.State.Round, Sequence=++seq, Clear=true });
            Wait(16);
            Verify(hits==0 && d.State.Player.Phase==Duel.Action.Ready,"Duel menu clears charge");
            Reset(1.22f);
            d.State.Regular.Delay=3;
            for(int i=0;i<30;i++) { Key(i==0 ? Duel.Press.Attack : Duel.Press.None,true); Wait(1); }
            Key();
            Wait(23);
            Verify(hits==1 && contact.Damage>=30 && d.State.Player.Energy==72,
                $"Duel charged hit pays once, {hits} contacts, {contact.Damage} damage, {d.State.Player.Energy} remaining");
            Reset();
            d.State.Regular.Feet=new Vector3(0,0,.41f);
            d.State.Player.Feet=new Vector3(0,0,-.80f);
            Key(Duel.Press.Attack);
            Wait(20);
            Verify(contact.Outcome==Duel.Result.Wood && d.State.Regular.Health.HP==100,"Duel mast stops the blade");
            Reset();
            Key(Duel.Press.Attack,true);
            Wait(21);
            Verify(d.State.Player.Phase!=Duel.Action.Strike && hits==0,"Duel stale hold clears");
            foreach(int energy in new[] { 0,21,22,28,100 })
            {
                Reset(1.18f);
                d.State.Regular.Delay=3;
                d.State.Player.Energy=energy;
                Key(Duel.Press.Attack,true);
                for(int i=0;i<(energy<22 ? 10 : 20);i++) { Key(held:true); Wait(1); }
                Wait(60);
                Verify(hits==0 && d.State.Player.Phase==Duel.Action.Ready,
                    $"Duel lost release cannot force a hit at {energy} stamina");
            }
            Reset();
            d.CueLead=Duel.MaxCueLead;
            for(int i=0;i<70;i++) { Key(i==58 ? Duel.Press.Defend : Duel.Press.None); Wait(1); }
            Verify(contact.Outcome==Duel.Result.Parried && d.State.Player.GuardWindow==Duel.Parry,
                "Duel longer cue keeps the normal guard window");
            for(int i=0;i<10;i++)
            {
                Reset();
                d.Submit(new Duel.Input { Round=d.State.Round-1, Sequence=300, Edge=Duel.Press.Attack });
                Verify(d.State.Player.Phase==Duel.Action.Ready && d.State.Tick==0 &&
                    d.State.Regular.Health.HP==100 && d.State.Player.Energy==100,"Duel clean retry");
            }
            Debug.Log("PG-Test Duel rules passed");
        }

            // The first captain leaves with a charged weapon. The observer inherits a fresh
        // round and a replacement client joins while a thrust is already coming in.
        IEnumerator DuelReconnect()
        {
            float deadline=Time.realtimeSinceStartup+28;
            bool pressed=false;
            int clear=0;
            while(Time.realtimeSinceStartup<deadline)
            {
                yield return null;
                var s=duel.State;
                if(s.Round==0) continue;
                if(s.Round==1 && s.Viewers==2 && AtSword)
                {
                    if(clear++<3) { OrderDuel(default); continue; }
                    OrderDuel(new Duel.Input { Edge=pressed ? Duel.Press.None : Duel.Press.Attack, Attack=true, Pitch=12 });
                    pressed=true;
                    if(s.Player.Phase==Duel.Action.Prepare && s.Player.Age>.60f)
                    {
                        Debug.Log("PG-Test Duel leaving on charge");
                        Application.Quit(0);
                        yield break;
                    }
                }
                if(s.Round!=2) continue;
                if(!s.Started)
                    Verify(s.Player.Phase==Duel.Action.Ready && s.Player.Energy==100 &&
                        s.Player.Health.HP==100 && s.Regular.Health.HP==100,"Duel clean succession");
                if(AtSword) OrderDuel(new Duel.Input { Start=clear++>3, Pitch=12 });
                if(s.Viewers==2 && s.Player.Health.Dead && s.Regular.Health.HP==100)
                {
                    Debug.Log($"PG-Test Duel rejoin passed {LocalId} captain {s.Captain} HP {s.Player.Health.HP}");
                    // The captain must not disconnect (and trigger another reset) before
                    // the joining observer actually receives the final snapshot.
                    if(AtSword)
                    {
                        while(duel.State.Viewers==2 && Time.realtimeSinceStartup<deadline) yield return null;
                        Verify(duel.State.Viewers==1,"Duel replacement completed");
                    }
                    else yield return new WaitForSecondsRealtime(.4f);
                    Application.Quit(0);
                    yield break;
                }
            }
            Verify(false,"Duel replacement timeout");
        }

        IEnumerator DuelTrial()
        {
            bool clip=solo && view && HasFlag("-duelClip");
            if(solo) DuelRules();
            if(view && solo) Time.captureFramerate=25;
            if(clip) System.IO.Directory.CreateDirectory("Builds/Film");
            var end=view ? new WaitForEndOfFrame() : null;
            float deadline=Time.realtimeSinceStartup+(clip ? 300 : 45);
            while((duel.State.Round==0 || (!solo && duel.State.Viewers<2)) && Time.realtimeSinceStartup<deadline)
                yield return null;
            Verify(duel.State.Round!=0 && (solo || duel.State.Viewers==2),"Duel joined");
            using var mix=clip ? new CannonPlaytest.Mix("Duel") : null;
            int round=0, frame=0, victories=0;
            float since=0;
            bool defended=false, cut=false, ready=false, reset=false, captured=false;
            int last=0;
            while(Time.realtimeSinceStartup<deadline)
            {
                yield return end;
                var s=duel.State;
                if(s.Round!=round)
                {
                    round=s.Round;
                    since=Time.time;
                    cut=defended=ready=reset=captured=false;
                    last=0;
                }
                float t=s.Time;
                float age=Time.time-since;
                if(clip)
                {
                    bool record=round==2;
                    mix.Render(record);
                    if(record) view.Capture($"Film/Frame{frame++:0000}",1920);
                }
                // Synchronous camera readback can stall a sending client past a whole parry window.
                // In co-op record from the spectator while the other client controls the sword.
                if(view && (solo || !AtSword) && !captured && t>.75f)
                {
                    view.Capture($"PG-Test-Opening-{round}",1920);
                    captured=true;
                }
                if(lastResult>last)
                {
                    last=lastResult;
                    if(view && (solo || !AtSword)) view.Capture($"PG-Test-Duel-{round}-{last}-{lastContact.Outcome}",1920);
                    Debug.Log($"PG-Test Duel frame {round}/{last} {lastContact.Outcome} by {LocalId}");
                }
                if(age<.65f) { OrderDuel(new Duel.Input { Pitch=12 }); continue; }
                var key=new Duel.Input { Pitch=12, Start=!s.Started };
                if(round==1)
                {
                    key.Guard=true;
                    if(!defended) { key.Edge=Duel.Press.Defend; defended=true; }
                    if(t>1.55f)
                    {
                        Verify(lastContact.Outcome==Duel.Result.Block && s.Player.Health.HP==97,"Duel held guard");
                        key.Reset=!reset;
                        reset=true;
                    }
                }
                else if(round==2)
                {
                    if(t>=.98f && !defended) { key.Edge=Duel.Press.Defend; defended=true; }
                    // Several reliable results can arrive in one spectator frame after a capture.
                    // The first event identifies the opening even when the riposte already landed.
                    if(t>=1.35f && !ready && firstContact.Serial==1)
                    {
                        Verify(firstContact.British && firstContact.Outcome==Duel.Result.Parried && firstContact.Damage==0,
                            $"Duel timely guard got {firstContact.Outcome}");
                        ready=true;
                    }
                    float gap=s.Regular.Feet.z-s.Player.Feet.z;
                    if(ready && !s.Over)
                    {
                        if(gap>1.18f) key.Walk=Vector2.up;
                        if(gap<1.41f && s.Player.Phase==Duel.Action.Ready && !cut)
                        {
                            key.Edge=Duel.Press.Attack;
                            cut=true;
                        }
                        if(s.Player.Phase!=Duel.Action.Ready) cut=false;
                    }
                    if(s.Over)
                    {
                        Verify(s.Regular.Health.Dead && !s.Player.Health.Dead,"Duel riposte and finish");
                        if(victories==0)
                        {
                            victories++;
                            since=Time.time;
                            Debug.Log($"PG-Test Duel won in {t:F2}s HP {s.Player.Health.HP} energy {s.Player.Energy:F1}");
                        }
                        if(Time.time-since>1.1f && !reset) { key.Reset=true; reset=true; }
                    }
                }
                else if(round==3)
                {
                    if(t>.91f && !defended)
                    {
                        key.Walk=Vector2.right;
                        key.Edge=Duel.Press.Step;
                        defended=true;
                    }
                    if(t>1.62f)
                    {
                        Verify(lastContact.Outcome==Duel.Result.Miss && s.Player.Health.HP==100 &&
                            s.Player.Feet.x>.70f,"Duel physical sidestep");
                        if(!reset) { key.Reset=true; reset=true; }
                    }
                }
                else if(round==4)
                {
                    if(s.Player.Health.Dead && s.Player.Health.FallenFor>.6f)
                    {
                        Verify(victories==1 && !s.Regular.Health.Dead,"Duel loss and retry");
                        if(view) view.Capture("PG-Test-Defeat",1920);
                        if(!solo && AtSword)
                        {
                            while(duel.State.Viewers==2 && Time.realtimeSinceStartup<deadline) yield return null;
                            Verify(duel.State.Viewers==1,"Duel observer completed");
                        }
                        Debug.Log($"PG-Test Duel passed {LocalId} {lastResult} results, {frame} film frames");
                        Application.Quit(0);
                        yield break;
                    }
                }
                OrderDuel(key);
            }
            Verify(false,$"Duel timeout round {round} {duel.State.Time} {duel.State.Player.Phase}");
        }
    }
}
