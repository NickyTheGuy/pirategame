using System.Collections.Generic;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;
using Phase=PirateGame.Boarding.Phase;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Only the voyage authority tracks individual falls. Clients receive
        // the two percentages in the same snapshot as the boarding phase.
        readonly HashSet<ulong> standingPirates=new();
        int pirateLosses, pirateLimit, enemyLimit, initialEnemyLosses;
        const int CaptainLoss=2;
        // Break when casualty points reach three fifths of the original party.
        static int LossLimit(int people) => Mathf.Max(1,(3*people+4)/5);

        void BeginMorale(PatrolRange.Watchman[] guards)
        {
            standingPirates.Clear();
            pirateLosses=0;
            CountPirates();
            pirateLimit=LossLimit(standingPirates.Count);
            int defenders=0;
            foreach(var guard in guards) if(guard.Combatant) defenders++;
            enemyLimit=LossLimit(defenders);
            initialEnemyLosses=EnemyLosses(guards);
            fight.PirateMorale=fight.EnemyMorale=100;
        }

        static int EnemyLosses(PatrolRange.Watchman[] guards)
        {
            int losses=0;
            foreach(var guard in guards)
                if(guard.Health.Dead) losses+=guard.Role==PatrolRange.WatchRole.Captain ? CaptainLoss : 1;
            return losses;
        }

        void CountPirate(ulong id,bool dead)
        {
            // A disconnect costs nothing. A revived sailor can fall again.
            if(!dead) standingPirates.Add(id);
            else if(standingPirates.Remove(id)) pirateLosses+=id==(serverBoat ? owner : fight.Captain) ? CaptainLoss : 1;
        }

        void CountPirates()
        {
            foreach(var pair in crew) CountPirate(pair.Key,pair.Value.Health.Dead);
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                ref var p=ref Watch.Poses[i];
                if(p.Recruit!=0) CountPirate(CrewWatch.Id(i),p.Health.Dead);
            }
        }

        static byte MoralePercent(int losses,int limit) =>
            (byte)Mathf.Clamp(100-100*losses/Mathf.Max(1,limit),0,100);

        bool AnyPlayerStanding()
        {
            foreach(var sailor in crew.Values) if(!sailor.Health.Dead) return true;
            return false;
        }

        // The last surviving hire stepping off the plank settles the race.
        // Check each human after both the player and hire movement this tick.
        void StepRetreat()
        {
            if(!HiresAboard()) return;
            foreach(var pair in crew)
            {
                var player=pair.Value;
                if(player.Health.Dead || !crossing.Away(player.Pose.Feet)) continue;
                player.Health.Damage(CharacterHealth.Maximum);
                ReleaseSailor(pair.Key,player);
            }
            EndBoardingFight(false);
        }

        void BreakRanks()
        {
            fight.Begin(Phase.Retreat);
            System.Array.Clear(cuts,0,cuts.Length);
            System.Array.Clear(swords,0,swords.Length);
            foreach(var player in crew.Values) player.Aid=default;
            for(int i=0;i<Watch.Poses.Length;i++) Watch.Poses[i].Aid=default;
            StepRetreat();
        }

        void SettleBoardingLoss()
        {
            Chest.ForfeitLoot();
            Hands.ForfeitLoot();
            cargo.ForfeitLoot();
            foreach(var pair in crew)
            {
                var player=pair.Value;
                player.Bag.ForfeitLoot();
                if(player.Key>=0 && player.Bag[player.Key].Empty) SelectFirearm(player,-1);
                if(!fight.Routed || !player.Health.Dead) continue;
                ReleaseSailor(pair.Key,player);
                SelectFirearm(player,-1);
                Respawn(pair.Key,player);
                if(solo) { Equipped=-1; aligned=false; Ransom(); }
            }
            if(solo && InHand==Item.Empty) Equipped=-1;
            if(!solo) SendRoster();
        }

        void Ransom() => Hint("“We traded our loot to get you back.”");

        void EndBoardingFight(bool won)
        {
            if(won) fight.EnemyMorale=0;
            fight.Begin(won ? Phase.Victory : Phase.Defeat,Boarding.CheerSeconds);
            var guards=Range.Watch[fight.Ship];
            for(int i=0;i<guards.Length;i++)
            {
                ref var guard=ref guards[i];
                if(guard.Health.Dead) continue;
                guard.Health.StandDown();
                guard.Reaction=default;
                guard.Elevation=0;
                guard.Action=won ? TaskAtSea.Surrender : TaskAtSea.Cheer;
                // A kneeling shooter still needs the full transition to empty hands.
                guard.ActionStart=AuthorityFrame.Time;
            }
            if(won)
            {
                Range.Victory(fight.Ship,this);
                BeginCargo();
            }
        }

        // Opt-in bars for tuning. Ordinary voyages communicate the result in the world.
        readonly bool showMorale=HasFlag("-moraleBars");
        GUIStyle moraleLabel;
        void DrawMorale()
        {
            if(Event.current.type!=EventType.Repaint || !fight.Bridged ||
                fight.Finished && fight.Clock>1.5f) return;
            float scale=Mathf.Clamp(Mathf.Min(Screen.width/1280f,Screen.height/720f),.78f,1.6f);
            float width=154*scale, center=Screen.width*.5f, top=22*scale;
            var prior=GUI.color;
            moraleLabel??=new GUIStyle(GUI.skin.label) {
                alignment=TextAnchor.MiddleCenter,fontStyle=FontStyle.Bold,padding=new RectOffset()
            };
            moraleLabel.fontSize=Mathf.RoundToInt(13*scale);
            void Bar(float x,string title,byte percent,Color tint)
            {
                void Fill(float y,float w,float h,Color c)
                {
                    GUI.color=c;
                    GUI.DrawTexture(new Rect(x,top+y*scale,w,h*scale),Texture2D.whiteTexture);
                }
                Fill(0,width,29,new Color(.035f,.075f,.09f,.88f));
                Fill(23,width,6,new Color(.16f,.13f,.1f));
                if(percent>0) Fill(23,width*percent*.01f,6,tint);
                GUI.color=new Color(1,.94f,.79f);
                GUI.Label(new Rect(x,top,width,22*scale),title,moraleLabel);
            }
            Bar(center-width-4*scale,"Crew morale",fight.PirateMorale,new Color(.26f,.86f,.76f));
            Bar(center+4*scale,"Enemy morale",fight.EnemyMorale,new Color(1,.48f,.32f));
            GUI.color=prior;
        }
    }
}
