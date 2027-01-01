using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using PirateGame.Gunnery;
using PirateGame.Shipwright;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Only the authority knows where the round stopped or the blade landed.
        // Flybys are optional. Send confirmed melee outcomes once to all viewers.
        const string SoundMessage="deck.sound";
        enum CombatCue : byte { Pass, Cut, Stab, Parry, MissedCut, MissedThrust, BlockedCut, BlockedThrust, Stock, Wood }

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

        void CombatSound(CombatCue cue,Vector3 at,ulong listener=0,int attacker=-1,ulong defender=0,int watchman=-1)
        {
            if(solo)
            {
                ShowCombat(cue,at,attacker,defender,watchman);
                return;
            }
            if(!network || !network.IsServer || !network.IsListening) return;
            using var data=new FastBufferWriter(23,Allocator.Temp);
            data.WriteValueSafe((byte)cue);
            data.WriteValueSafe(at);
            if(cue!=CombatCue.Pass)
            {
                data.WriteValueSafe((byte)attacker);
                data.WriteValueSafe(defender);
                // A player ID identifies a boarder, but the defending watch
                // also needs a berth when several guards cover the same blow.
                if(watchman>=0) data.WriteValueSafe((byte)watchman);
            }
            if(listener!=0)
                network.CustomMessagingManager.SendNamedMessage(SoundMessage,listener,data,NetworkDelivery.Unreliable);
            else
                ToCrew(SoundMessage,data,NetworkDelivery.ReliableSequenced);
        }

        void ReceiveSound(ulong sender,FastBufferReader reader)
        {
            if(sender!=NetworkManager.ServerClientId || solo || !Playing ||
               !reader.TryBeginRead(13)) return;
            reader.ReadValueSafe(out byte cue);
            reader.ReadValueSafe(out Vector3 at);
            if((CombatCue)cue==CombatCue.Pass) { deckMix?.Combat(CombatCue.Pass,at); return; }
            if(!reader.TryBeginRead(9)) return;
            reader.ReadValueSafe(out byte attacker);
            reader.ReadValueSafe(out ulong defender);
            int watchman=-1;
            if(defender==0 && reader.TryBeginRead(1))
            {
                reader.ReadValueSafe(out byte slot);
                watchman=slot;
            }
            ShowCombat((CombatCue)cue,at,attacker,defender,watchman);
        }

        // A blocked player trace stops on the hurt capsule. Only a defender
        // already covering that spot can move the visible bind onto the steel.
        Vector3 MeetGuard(Vector3 at,out Vector3 travel,out VoyageMotion stoppedBy,
            FirearmView returning=null,PirateModel source=null,int watchman=-1)
        {
            stoppedBy=null;
            travel=Vector3.zero;
            if(!fight.Active) return at;
            var guards=Range.Watch[fight.Ship];
            var deck=new BoardingDeck(fight,Sea,Range.Brigs[fight.Ship]);
            float closest=.83f*.83f;
            int slot=(uint)watchman<guards.Length ? watchman : -1;
            if(slot<0) for(int i=0;i<guards.Length;i++)
            {
                if(!Blocking(guards[i].Action)) continue;
                float gap=(at-deck.Here(guards[i].Feet+Vector3.up*1.32f)).sqrMagnitude;
                if(gap>=closest) continue;
                closest=gap;
                slot=i;
            }
            if(slot<0) return at;
            var model=GetComponent<GunView>().WatchModel(fight.Ship,slot);
            if(model==null) return at;
            var meet=model.Root.position+model.Root.up*1.45f+model.Root.forward*.45f;
            meet=BetweenBlades(source,model,meet);
            if(source!=null && model.BladeDrawn)
            {
                // Two hires can hit the same guard in one beat. Catch the
                // second cut on the blade that's already raised.
                if(model.Contact.Defending && model.Contact.Weight>0)
                    meet=model.StrongOfGuard(meet,.54f*model.Contact.Weight);

                // A clash inside the shoulder can flip the defending sword.
                // Leave a forearm's length in front of the chest. The two
                // weapons and the sparks all use the same point.
                var root=model.Root;
                if(Vector3.ProjectOnPlane(meet-root.position,root.up).sqrMagnitude<.28f*.28f)
                {
                    meet=model.StrongOfGuard(meet,.34f);
                    float ahead=Vector3.Dot(meet-root.position,root.forward);
                    meet+=root.forward*Mathf.Max(0,.34f-ahead);
                }
            }
            if(Melee.Hitstop && source!=null && source.BladeDrawn && model.MusketDrawn)
                stoppedBy=model.Wardrobe?.Motion;
            if(Melee.Hitstop && returning is { Visible:true } && model.MusketDrawn &&
                model.Contact.Defending && !model.Contact.Fresh && model.Contact.Weight>0)
            {
                travel=returning.SecondBind(model,meet);
                meet-=travel;
            }
            model.Contact=new BladeContact(meet,true,Melee.Hitstop,true,travel,
                travel==Vector3.zero ? null : returning.Cutter);
            return meet;
        }

        // At close range the heel of a slash can stop on the lock while
        // the rest passes through the coat. Catch a square cut outside
        // the shoulder and one already across the body nearer the centre.
        static Vector3 MusketCatch(Vector3 local)
        {
            if(local.z<=1.04f || local.z>=1.35f || Mathf.Abs(local.y)>=.2f ||
                local.x<=-.17f || local.x>=.49f) return default;
            float side=Mathf.InverseLerp(.105f,.32f,local.x);
            return Vector3.Lerp(new Vector3(.125f,.075f,-.025f),new Vector3(-.05f,.15f,0),side);
        }

        // On either side of the fight meet the incoming diagonal first
        // with the strong of the defending blade. The deck under either
        // displayed figure can lead or trail the authoritative hull.
        static Vector3 BetweenBlades(PirateModel source,PirateModel defender,Vector3 fallback)
        {
            if(source==null || defender==null) return fallback;
            var root=source.Root;
            var local=Quaternion.Inverse(root.rotation)*(defender.Root.position-root.position);
            float distance=local.z;
            if(distance<.61f || distance>1.80f) return fallback;
            if(!source.Pilot || !source.Pilot.Posing)
            {
                if(!source.BladeDrawn || distance>1.11f)
                {
                    var pointOnGuard=defender.StrongOfGuard(fallback,source.BladeDrawn ? .13f : .194f);
                    return source.BladeDrawn ? source.StrongOfGuard(pointOnGuard,.14f) :
                        source.MeetStock(pointOnGuard);
                }
                // When two fighters are pressed shoulder to shoulder, the
                // defender's normal guard can sit inside the attacker's head.
                // Take the bind outside both faces on the incoming side.
                var line=Vector3.ProjectOnPlane(defender.Root.position-root.position,root.up).normalized;
                var side=Vector3.Cross(root.up,line);
                var close=source.CloseBind(side,root.up,defender);
                float across=Mathf.Lerp(.304f,.172f,Mathf.InverseLerp(.75f,1.11f,distance));
                return root.position+line*Mathf.Max(.415f,distance*.599f)+side*(across*close.x)+root.up*close.y;
            }
            float bind=Mathf.Clamp(distance-.396f,.916f,1.224f);
            float along=Mathf.InverseLerp(.903f,1.405f,bind);
            var point=new Vector3(Mathf.Clamp(local.x*.42f,-.204f,.204f),
                Mathf.Lerp(1.16f,1.555f,along),bind);
            point.y=Mathf.Clamp(point.y,local.y+1.068f,local.y+1.455f);
            if(!source.Kit && defender.MusketDrawn) point+=MusketCatch(local);
            var meet=root.position+root.rotation*point;
            // At shoulder distance the defender's normal mark can lie
            // inside the cutter's face. Catch the diagonal on its short
            // outside line, where the first hand span of steel can reach.
            // Leave a full forearm's width on the guard's right side.
            if(distance<.90f && !source.Kit && defender.BladeDrawn &&
                Vector3.Dot(fallback-root.position,root.forward)<.50f)
            {
                var shortLine=new Vector3(-.315f,1.295f,.845f);
                var outside=root.position+root.rotation*shortLine;
                if(local.x-shortLine.x>.24f && Mathf.Abs(local.y)<.2f &&
                    (outside-fallback).sqrMagnitude<=.68f*.68f) return outside;
            }
            return (meet-fallback).sqrMagnitude<.68f*.68f ? meet : fallback;
        }

        void ShowCombat(CombatCue cue,Vector3 at,int attacker,ulong defender,int watchman=-1)
        {
            if(!view) return;
            deckMix?.Combat(cue,at);
            if(cue is CombatCue.Pass or CombatCue.MissedCut or CombatCue.MissedThrust) return;
            bool parry=cue==CombatCue.Parry;
            bool blocked=parry || cue is CombatCue.BlockedThrust or CombatCue.BlockedCut;
            // A hire cuts a guard (no boarder ID). A watchman can cut,
            // thrust or strike with the stock at either kind of boarder.
            PirateModel source=null,victim=null;
            if(crew.TryGetValue(defender,out var player))
            {
                victim=player.Figure?.Rig;
                if(parry) player.Impact=new MeleeImpact(true,1,true);
                if(blocked && player.Display is { Visible:true } weapon)
                {
                    at=weapon.GuardPoint(parry);
                    player.Contact=new BladeContact(at,true,Melee.Hitstop,true);
                }
            }
            else if(defender!=0)
                victim=displayHands.Body(CrewWatch.Berth(defender));

            if(fight.Active)
            {
                if(defender==0) source=displayHands.Body(attacker);
                else if((uint)attacker<Range.Watch[fight.Ship].Length)
                {
                    source=GetComponent<GunView>().WatchModel(fight.Ship,attacker);
                    if(victim!=null && cue is CombatCue.Cut or CombatCue.Stab)
                    {
                        ref var guard=ref Range.Watch[fight.Ship][attacker];
                        var stroke=cue==CombatCue.Stab ? PatrolRange.Stroke.Jab : guard.Action switch {
                            TaskAtSea.Chop=>PatrolRange.Stroke.Chop,
                            TaskAtSea.Backcut=>PatrolRange.Stroke.Return, _=>PatrolRange.Stroke.Cut };
                        var deck=new BoardingDeck(fight,Sea,Range.Brigs[fight.Ship]);
                        victim.MarkBoarder(at,at-deck.Here(guard.Feet),stroke);
                    }
                }
            }
            VoyageMotion stoppedBy=null;
            if(blocked && defender==0) at=MeetGuard(at,out _,out stoppedBy,source:source,watchman:watchman);
            else if(blocked && player==null) at=BetweenBlades(source,victim,at);
            // The confirmed point is in the simulation's ship frame. The
            // displayed brig trails it slightly while the decks roll apart.
            if(!blocked && fight.Bridged && source!=null &&
                (defender==0 || CutlassCrossing.Away(at)))
            {
                var aboard=CutlassCrossing.There(at);
                at=new BoardingDeck(fight,Sea,Range.Brigs[fight.Ship]).Here(aboard);
            }
            var contact=new BladeContact(at,blocked,Melee.Hitstop,opponent:stoppedBy);
            if(source!=null)
            {
                source.Contact=contact;
                source.Impact=Melee.Hitstop ? new MeleeImpact(blocked,1,parry) : default;
            }
            if(blocked)
            {
                if(victim!=null && player==null) victim.Contact=new BladeContact(at,true,Melee.Hitstop,true);
                if(Melee.Sparks) steel.Clash(at,parry,eyes.transform.rotation);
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
                if(cue==CombatCue.Wood) EffectAt(Effect.StockWood,at,.15f);
                if(d.Melee.Flesh && cue==CombatCue.Stock) EffectAt(Effect.StockBlow,at,.21f);
                if(d.Melee.Flesh && cue==CombatCue.Stab) EffectAt(Effect.BayonetHit,at,.2f);
                if(d.Melee.Flesh && cue==CombatCue.Cut) EffectAt(Effect.Strike,at,.16f);
                if(d.Melee.Blade && cue is CombatCue.Parry or CombatCue.BlockedThrust or CombatCue.BlockedCut)
                    EffectAt(cue==CombatCue.Parry ? Effect.BladeParry : Effect.BladeBlock,at,cue==CombatCue.Parry ? .22f : .18f);
                if(d.Melee.Miss && cue is CombatCue.MissedCut or CombatCue.MissedThrust)
                    EffectAt(cue==CombatCue.MissedCut ? Effect.Cut : Effect.Thrust,at,.14f);
            }
        }
    }
}
