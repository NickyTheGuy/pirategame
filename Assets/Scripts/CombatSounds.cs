using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Only the authority knows where the round stopped or the blade landed.
        // Flybys are optional. Send confirmed melee outcomes once to all viewers.
        const string SoundMessage="deck.sound";
        enum CombatCue : byte { Pass, Cut, Stab, Parry, MissedCut, MissedThrust, BlockedCut, BlockedThrust, Stock }

        static bool PassedEar(Vector3 start,Vector3 end,Vector3 feet,out Vector3 at,float lowered=0)
        {
            var ear=feet+Vector3.up*(EyeHeight-lowered);
            var delta=end-start;
            float t=Vector3.Dot(ear-start,delta)/Mathf.Max(.001f,delta.sqrMagnitude);
            at=start+delta*t;
            return t>0 && t<1 && (at-start).sqrMagnitude>1 &&
                (at-end).sqrMagnitude>.01f && (ear-at).sqrMagnitude<1.35f*1.35f;
        }

        void PassBy(Vector3 start,Vector3 end,ulong victim)
        {
            foreach(var pair in crew)
                if(pair.Key!=victim && !pair.Value.Health.Dead &&
                    PassedEar(start,end,pair.Value.Pose.Feet,out var at,pair.Value.Pose.Lowered))
                    CombatSound(CombatCue.Pass,at,pair.Key);
        }

        void CombatSound(CombatCue cue,Vector3 at,ulong listener=0,int attacker=-1,ulong defender=0)
        {
            if(solo)
            {
                ShowCombat(cue,at,attacker,defender);
                return;
            }
            if(!network || !network.IsServer || !network.IsListening) return;
            using var data=new FastBufferWriter(22,Allocator.Temp);
            data.WriteValueSafe((byte)cue);
            data.WriteValueSafe(at);
            if(cue!=CombatCue.Pass)
            {
                data.WriteValueSafe((byte)attacker);
                data.WriteValueSafe(defender);
            }
            if(listener!=0)
                network.CustomMessagingManager.SendNamedMessage(SoundMessage,listener,data,NetworkDelivery.Unreliable);
            else
                network.CustomMessagingManager.SendNamedMessageToAll(SoundMessage,data,NetworkDelivery.ReliableSequenced);
        }

        void ReceiveSound(ulong sender,FastBufferReader reader)
        {
            if(sender!=NetworkManager.ServerClientId || solo || !Playing || deckMix==null ||
               !reader.TryBeginRead(13)) return;
            reader.ReadValueSafe(out byte cue);
            reader.ReadValueSafe(out Vector3 at);
            if((CombatCue)cue==CombatCue.Pass) { deckMix.Combat(CombatCue.Pass,at); return; }
            if(!reader.TryBeginRead(9)) return;
            reader.ReadValueSafe(out byte attacker);
            reader.ReadValueSafe(out ulong defender);
            ShowCombat((CombatCue)cue,at,attacker,defender);
        }

        void ShowCombat(CombatCue cue,Vector3 at,int attacker,ulong defender)
        {
            if(!view) return;
            deckMix.Combat(cue,at);
            if(cue==CombatCue.Parry && crew.TryGetValue(defender,out var player))
                player.Impact=new MeleeImpact(true,1,true);
            if(Melee.Sparks && cue is CombatCue.BlockedCut or CombatCue.BlockedThrust or CombatCue.Parry)
            {
                bool parry=cue==CombatCue.Parry;
                if(cue!=CombatCue.BlockedCut && crew.TryGetValue(defender,out var target) &&
                    target.Display is { Visible:true } weapon)
                    at=weapon.GuardPoint(parry);
                steel.Clash(at,parry,eyes.transform.rotation);
            }
            if(!Melee.Hitstop || !fight.Active) return;
            if(defender==0 && cue is (CombatCue.Cut or CombatCue.BlockedCut) && (uint)attacker<Watch.Poses.Length)
            {
                var model=displayHands.Body(attacker);
                if(model!=null) model.Impact=new MeleeImpact(cue==CombatCue.BlockedCut,1);
            }
            if(defender!=0 && cue is (CombatCue.Stab or CombatCue.BlockedThrust or CombatCue.Cut or CombatCue.BlockedCut)
                && (uint)attacker<Range.Watch[fight.Ship].Length)
            {
                var model=GetComponent<Gunnery.GunView>().WatchModel(fight.Ship,attacker);
                if(model!=null) model.Impact=new MeleeImpact(cue is CombatCue.BlockedThrust or CombatCue.BlockedCut,1);
            }
        }

        sealed partial class DeckMix
        {
            float nextPass;
            void Whiz(Vector3 at)
            {
                if(Time.time<nextPass) return;
                Play("Whiz",at,.14f,1,false,6);
                nextPass=Time.time+.14f;
            }
            internal void Combat(CombatCue cue,Vector3 at)
            {
                if(cue==CombatCue.Pass) Whiz(at);
                if(d.Melee.Flesh && cue==CombatCue.Stock) Play("Drop",at,.19f,.87f);
                if(d.Melee.Flesh && cue is CombatCue.Cut or CombatCue.Stab)
                    Play("Strike",at,.16f,cue==CombatCue.Cut ? 1 : .87f);
                if(d.Melee.Blade && cue is CombatCue.Parry or CombatCue.BlockedThrust or CombatCue.BlockedCut)
                    Play("Parry",at,cue==CombatCue.Parry ? .22f : .17f);
                if(d.Melee.Miss && cue is CombatCue.MissedCut or CombatCue.MissedThrust)
                    Play(cue==CombatCue.MissedCut ? "Cut" : "Thrust",at,.14f);
            }
        }
    }
}
