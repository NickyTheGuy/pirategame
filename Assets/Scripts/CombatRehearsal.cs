using System.Collections;
using PirateGame.Gunnery;
using UnityEngine;
using UnityEngine.InputSystem;
using static PirateGame.CombatMotion;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Rehearsal cues never send messages or apply combat results.
        void MotionCue(CombatStage s,float before)
        {
            if(deckMix==null || before>=s.Seconds) return;
            var m=s.Current;
            void At(float beat,CombatCue cue)
            {
                float t=beat*m.Seconds;
                if(before<t && s.Seconds>=t) deckMix.Combat(cue,s.Lead.Grip.position);
            }
            switch(m.Action)
            {
                case Kind.Cut: case Kind.Short: At(m.Power==0 ? .335f : .55f,CombatCue.MissedCut); break;
                case Kind.Thrust: case Kind.Lunge: At(.34f,CombatCue.MissedThrust); break;
                case Kind.Link: At(.22f,CombatCue.MissedCut); At(.57f,CombatCue.MissedCut); break;
                case Kind.StepCut: At(m.Power==0 ? .394f : .575f,CombatCue.MissedCut); break;
                case Kind.Brace: At(.46f,CombatCue.BlockedCut); break;
                case Kind.Measure:
                    At(.466f,m.Line switch {0=>CombatCue.BlockedThrust,1=>CombatCue.Parry,2 or 8=>CombatCue.Stab,_=>CombatCue.MissedThrust});
                    break;
                case Kind.PointParry: At(.47f,CombatCue.BlockedThrust); break;
                case Kind.Parry: case Kind.Emergency: case Kind.Double: case Kind.Clash:
                    At(.46f,CombatCue.Parry); break;
                case Kind.Chain: At(.23f,CombatCue.Parry); At(.73f,CombatCue.Parry); break;
                case Kind.Riposte: At(.29f,CombatCue.Parry); At(m.Power==0 ? .603f : .73f,CombatCue.Cut); break;
                case Kind.Lock: At(.32f,CombatCue.Parry); break;
                case Kind.Point when m.Line!=3: At(.41f,CombatCue.MissedThrust); break;
                case Kind.Miss: case Kind.Late: At(.47f,CombatCue.Cut); break;
                case Kind.Kick: case Kind.Hilt: case Kind.Elbow: case Kind.Pommel: case Kind.Shoulder:
                case Kind.BackElbow: case Kind.Whip: case Kind.Tackle: At(.47f,CombatCue.Stock); break;
                case Kind.Rail: case Kind.Cannon: case Kind.Mast: case Kind.Throw: At(.79f,CombatCue.Stock); break;
                case Kind.Finish when m.Line==0: At(m.Tool==Weapon.Axe ? .69f : .56f,CombatCue.Cut); break;
                case Kind.Style:
                    var cue=m.Tool is Weapon.Musket or Weapon.Pike or Weapon.Rapier or Weapon.Dagger ?
                        CombatCue.MissedThrust : CombatCue.MissedCut;
                    At(m.Line==1 ? .22f : m.Tool==Weapon.Axe ? .56f : .36f,cue);
                    if(m.Line==1) At(.65f,cue);
                    break;
            }
        }

        internal bool RehearsingCombat { get; private set; }
        IEnumerator CombatRehearsal()
        {
            RehearsingCombat=inspectingWatch=freeTestCursor=true;
            RefreshCursor();
            yield return new WaitForSeconds(.35f);
            if(!Playing) { RehearsingCombat=inspectingWatch=freeTestCursor=false; yield break; }
            var gun=GetComponent<GunView>();
            gun.HideSightForCapture();
            var root=new GameObject("PG-Test combat rehearsal");
            var oldFov=eyes.fieldOfView;
            var oldNear=eyes.nearClipPlane;
            var combatStage=new CombatStage(root.transform,eyes);

            bool check=HasFlag("-motionCheck");
            if(check)
            {
                combatStage.Hide=true;
                yield return MotionCheck(combatStage);
                Leave();
            }
            while(Playing)
            {
                combatStage.Panel(InMenu);
                bool tick=!InMenu && !combatStage.Paused;
                float before=combatStage.Seconds;
                if(!InMenu)
                {
                    float dt=Mathf.Min(.05f,Time.unscaledDeltaTime);
                    if(Application.isFocused && Keyboard.current!=null) combatStage.Controls(Keyboard.current,dt);
                    before=combatStage.Seconds;
                    if(!combatStage.Paused) combatStage.Time=Mathf.Repeat(combatStage.Time+dt*combatStage.Speed,combatStage.Duration);
                }
                combatStage.Draw();
                if(tick && !combatStage.Paused) MotionCue(combatStage,before);
                yield return null;
            }
            RehearsingCombat=inspectingWatch=freeTestCursor=false;
            eyes.fieldOfView=oldFov;
            eyes.nearClipPlane=oldNear;
            gun.RestoreSight();
            combatStage.Dispose();
            Destroy(root);
            if(check)
            {
                yield return null;
                if(Playing || RehearsingCombat || root || !eyes) throw new System.Exception("PG-Test exit");
                Debug.Log("PG-Test return to menu passed");
                Application.Quit();
            }
            RefreshCursor();
        }
    }
}
