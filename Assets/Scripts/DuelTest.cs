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
            void Key(Duel.Press edge=Duel.Press.None,bool held=false,bool guard=false,Vector2 walk=default)
            {
                d.Submit(new Duel.Input { Round=d.State.Round, Sequence=++seq, Pitch=12,
                    Start=seq>1, Edge=edge, Attack=held, Guard=guard, Walk=walk });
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
                while(ticks-->0) d.Tick(.02f);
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
            Opening(49,Duel.Press.Defend,false,Duel.Result.Parried);
            Verify(d.State.Player.Energy==97 && d.State.Player.Counter>0,"Duel parry cost and counter");
            Opening(10,Duel.Press.Defend,true,Duel.Result.Block);
            Opening(49,Duel.Press.Step,false,Duel.Result.Miss);
            Opening(64,Duel.Press.Defend,false,Duel.Result.Wound);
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
            foreach(int ticks in new[] { 12,13,31 })
            {
                Reset();
                for(int i=0;i<ticks;i++) { Key(i==0 ? Duel.Press.Attack : Duel.Press.None,true); Wait(1); }
                Verify(hits==0,"Duel charge cannot land early");
                Key();
                Wait(1);
                Verify(d.State.Player.Heavy==(ticks>12) && d.State.Player.Charged==(ticks>30),
                    $"Duel hold split {ticks}");
                Key(Duel.Press.Defend);
                Verify(d.State.Player.Phase==Duel.Action.Strike,"Duel committed");
            }
            Reset();
            d.State.Player.Energy=0;
            Key(Duel.Press.Step,false,false,Vector2.left);
            Verify(d.State.Player.StepTime==0,"Duel no exhausted dash");
            Key(Duel.Press.Attack,true);
            Wait(15);
            Verify(!d.State.Player.Heavy && d.State.Player.Active>.2f,"Duel tired light");
            Reset();
            d.State.Player.Feet=new Vector3(.78f,0,-4.65f);
            Key(Duel.Press.Step,false,false,Vector2.right);
            Wait(16);
            Verify(d.State.Player.Feet.x<=.91f,"Duel cannon clips movement");
            Reset();
            Key(Duel.Press.Attack,true);
            Wait(21);
            Verify(d.State.Player.Phase!=Duel.Action.Strike && hits==0,"Duel stale hold clears");
            for(int i=0;i<10;i++)
            {
                Reset();
                d.Submit(new Duel.Input { Round=d.State.Round-1, Sequence=300, Edge=Duel.Press.Attack });
                Verify(d.State.Player.Phase==Duel.Action.Ready && d.State.Tick==0 &&
                    d.State.Regular.Health.HP==100 && d.State.Player.Energy==100,"Duel clean retry");
            }
            Debug.Log("PG-Test Duel rules passed");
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
                if(view && !captured && t>.75f)
                {
                    view.Capture($"PG-Test-Opening-{round}",1920);
                    captured=true;
                }
                if(lastResult>last)
                {
                    last=lastResult;
                    if(view) view.Capture($"PG-Test-Duel-{round}-{last}-{lastContact.Outcome}",1920);
                    Debug.Log($"PG-Test Duel seen {round}/{last} {lastContact.Outcome} by {LocalId}");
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
                    if(t>=.94f && !defended) { key.Edge=Duel.Press.Defend; defended=true; }
                    if(t>=1.35f && !ready)
                    {
                        Verify(lastContact.Outcome==Duel.Result.Parried && s.Player.Health.HP==100,
                            $"Duel timely guard got {lastContact.Outcome}");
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
