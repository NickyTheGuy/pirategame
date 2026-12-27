using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Only the authority knows where a scattered British round actually
        // stopped. Send an optional sound at that instant, never on late join.
        const string SoundMessage="deck.sound";
        enum CombatCue : byte { Pass, Cut, Stab, Stock }

        static bool PassedEar(Vector3 start,Vector3 end,Vector3 feet,out Vector3 at)
        {
            var ear=feet+Vector3.up*EyeHeight;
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
                    PassedEar(start,end,pair.Value.Pose.Feet,out var at))
                    CombatSound(CombatCue.Pass,at,pair.Key);
        }

        void CombatSound(CombatCue cue,Vector3 at,ulong listener=0)
        {
            if(solo)
            {
                deckMix?.Combat(cue,at);
                return;
            }
            if(!network || !network.IsServer || !network.IsListening) return;
            using var data=new FastBufferWriter(13,Allocator.Temp);
            data.WriteValueSafe((byte)cue);
            data.WriteValueSafe(at);
            if(listener!=0)
                network.CustomMessagingManager.SendNamedMessage(SoundMessage,listener,data,NetworkDelivery.Unreliable);
            else
                network.CustomMessagingManager.SendNamedMessageToAll(SoundMessage,data,NetworkDelivery.Unreliable);
        }

        void ReceiveSound(ulong sender,FastBufferReader reader)
        {
            if(sender!=NetworkManager.ServerClientId || solo || !Playing || deckMix==null ||
               !reader.TryBeginRead(13)) return;
            reader.ReadValueSafe(out byte cue);
            reader.ReadValueSafe(out Vector3 at);
            deckMix.Combat((CombatCue)cue,at);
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
                if(cue==CombatCue.Stock) Play("Drop",at,.19f,.87f);
                if(cue is CombatCue.Cut or CombatCue.Stab)
                    Play("Strike",at,.16f,cue==CombatCue.Cut ? 1 : .87f);
            }
        }
    }
}
