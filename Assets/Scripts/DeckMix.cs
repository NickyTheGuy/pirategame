using System.Collections.Generic;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        DeckMix deckMix;

        struct StepTrack
        {
            internal bool Ready, Air;
            internal Vector3 Last;
            internal float Distance, LastMove;
            internal int Count, Recruit;
            internal Item Held;
            internal Duty Order;
            internal bool KnowsOrder;
        }

        // Playback only. All positions are in the same space as the listener.
        sealed partial class DeckMix
        {
            readonly DeckSession d;
            readonly Dictionary<string,AudioClip> clips=new();
            readonly Dictionary<AudioClip,float> trims=new();
            readonly AudioSource[] voices=new AudioSource[24];
            // Share the audible sequence across sailors, even on the same frame.
            readonly VoiceTakes deckSteps=new("DeckAudio/Step",4);
            StepTrack[] hands=new StepTrack[Crew.Capacity];
            StepTrack[] guards;
            BoardingDeck deck,previous;
            bool paused,ready,boarding;
            int ship=-1;
            readonly bool trace=HasFlag("-deckSounds");
            internal DeckMix(DeckSession session)
            {
                d=session;
                foreach(var clip in Resources.LoadAll<AudioClip>("DeckAudio")) clips.Add(clip.name,clip);
                // Match the level of the in-game originals. The review copies
                // of Cut, Thrust and Strike were quieter by 2.2, 1.1 and 3.5 dB.
                trims[clips["Cut2"]]=trims[clips["Cut3"]]=1.29f;
                trims[clips["Thrust2"]]=trims[clips["Thrust3"]]=1.135f;
                trims[clips["Strike2"]]=trims[clips["Strike3"]]=1.49f;
                // Decode the long loops before the first deck frame or grapple.
                clips["Wash"].LoadAudioData();
                clips["Sail"].LoadAudioData();
                clips["HullWater"].LoadAudioData();
                clips["BoardingDrums"].LoadAudioData();
            }

            internal void Clear()
            {
                foreach(var v in voices) if(v) v.Stop();
                System.Array.Clear(hands,0,hands.Length);
                guards=null;
                ship=-1;
                paused=ready=boarding=false;
                previous=deck=default;
                ClearBattle();
                ResetShip();
            }

            // At the helm the camera pulls 29–37 metres behind the ship. Keep
            // positions relative to the pilot, preserving the current view's pan.
            Vector3 SourcePosition(Vector3 at) => d.Piloting ?
                d.eyes.transform.position+at-(d.PilotStance+Vector3.up*EyeHeight) : at;

            AudioSource Play(string name,Vector3 at,float gain,float pitch=1,bool local=false,float range=16) =>
                Play(clips[name],at,gain,pitch,local,range,vocal:false);

            AudioSource Play(AudioClip clip,Vector3 at,float gain,float pitch=1,bool local=false,float range=16,bool vocal=true,
                float offset=0,float near=2.4f,VoiceTakes choices=null)
            {
                if(paused) return null;
                at=SourcePosition(at);
                float distance=local ? 0 : Vector3.Distance(d.eyes.transform.position,at);
                if(distance>=range) return null;
                // A call for help or a boarding order always wins the voice slot.
                if(vocal) StopChatter();
                for(int i=0;i<voices.Length;i++)
                {
                    var v=voices[i];
                    if(!v)
                    {
                        v=voices[i]=new GameObject("Deck sound").AddComponent<AudioSource>();
                        v.transform.SetParent(d.transform,false);
                        v.playOnAwake=false;
                        v.dopplerLevel=0;
                    }
                    if(v.isPlaying) continue;
                    // Distant or paused events and a full pool must not spend a take.
                    if(choices!=null)
                    {
                        clip=choices.Next();
                        if(trims.TryGetValue(clip,out float trim)) gain*=trim;
                    }
                    if(v==speech) speech=null;
                    if(v==chatter) chatter=null;
                    v.outputAudioMixerGroup=vocal ? VoyageMix.Crew : VoyageMix.World;
                    if(v==guardCall) guardCall=null;
                    if(v==traderVoice) traderVoice=null;
                    v.transform.position=at;
                    v.spatialBlend=local ? 0 : 1;
                    v.maxDistance=range;
                    v.minDistance=near;
                    v.volume=gain*Mathf.InverseLerp(range,range*.54f,distance);
                    v.pitch=pitch;
                    v.priority=local ? 72 : 115;
                    v.clip=clip;
                    if(offset>0) v.time=offset;
                    v.Play();
                    Heard?.Invoke(clip.name);
                    if(trace) Debug.Log($"Deck sound {clip.name} at {d.Sea.Time:F2}s, {distance:F1}m");
                    return v;
                }
                return null;
            }

            internal System.Action<string> Heard;

            // Measure distance on the timber under the sailor. Subtract movement
            // of the far ship and the plank before deciding whether a foot moved.
            void Walk(ref StepTrack track,Vector3 feet,bool local,bool player,bool stopped,bool air=false,bool guard=false)
            {
                // Defenders never change decks. Accumulate their strides in
                // their own hull, so roll cannot produce a footfall, and
                // transform only the sounds we actually need to play.
                Vector3 start=!guard && deck.Fight.Bridged && previous.Fight.Bridged ?
                    deck.Carry(previous,track.Last) : track.Last;
                var delta=feet-start;
                track.Last=feet;
                if(!track.Ready || stopped || delta.sqrMagnitude>2.56f)
                {
                    track.Distance=0;
                    track.Air=air;
                    return;
                }
                if(air || track.Air)
                {
                    if(track.Air!=air && (!air || delta.y>0))
                        Play(air ? "Scuff" : "Land",feet,air ? .065f : .19f,1,local);
                    track.Air=air;
                    track.Distance=0;
                    return;
                }
                float now=Time.time;
                delta.y=0;
                if(delta.sqrMagnitude<.000025f) return;
                if(now-track.LastMove>.23f) track.Distance=.65f;
                track.LastMove=now;
                track.Distance+=delta.magnitude;
                float stride=player ? 1.56f : 1.12f;
                if(track.Distance<stride) return;
                track.Distance-=stride;
                float pitch=1+((++track.Count*3)%7-3)*.019f;
                float across=feet.x*deck.Fight.Side;
                bool plank=!guard && deck.Fight.Bridged && !deck.Home(feet) && across<deck.Far(deck.PathAt(feet)).x*deck.Fight.Side;
                bool below=(!guard && deck.Away(feet) && !plank ? deck.There(feet).y : feet.y)<-.8f;
                if(guard) feet=deck.Here(feet);
                float gain=local ? .124f : .078f;
                if(plank || below) EffectAt(plank ? Effect.Plank : Effect.Hollow,feet,gain,local,12,pitch:pitch);
                else Play(clip:null,feet,gain,pitch,local,12,vocal:false,choices:deckSteps);
                if(below && !guard && !plank && !deck.Away(feet) && d.damage.WetBoots(feet))
                    EffectAt(Effect.WetStep,feet,local ? .128f : .079f,local,12);
            }

            internal void Contact(Sailor player,Discharge shot)
            {
                bool local=shot.Shooter==d.LocalId;
                if(!shot.Melee)
                {
                    if(shot.Impact) Bullet(shot.Surface,shot.Point);
                    if(!local && Stack.IsMusket(shot.Kind) && d.crew.TryGetValue(d.LocalId,out var listener) &&
                        PassedEar(shot.Origin,shot.Point,listener.Pose.Feet,out var at,listener.Pose.Lowered))
                        Whiz(at);
                    return;
                }
                if(shot.Surface==PistolSurface.Air && d.Melee.Miss)
                    Swing(shot.Kind,shot.Origin,player.Weapon.Backhand,local);
                else if(shot.Surface==PistolSurface.Character && d.Melee.Flesh)
                {
                    if(Stack.IsCutlass(shot.Kind)) EffectAt(Effect.Strike,shot.Point,.21f);
                    else EffectAt(shot.Stock ? Effect.StockBlow : Effect.BayonetHit,shot.Point,.23f);
                }
                else if(shot.Surface==PistolSurface.Wood) EffectAt(Effect.StockWood,shot.Point,.15f);
                else if(d.Melee.Blade && shot.Surface==PistolSurface.Blade)
                    EffectAt(Effect.ShotBlade,shot.Point,.17f);
                else if(d.Melee.Blade && shot.Surface==PistolSurface.Metal)
                    EffectAt(Effect.BladeBlock,shot.Point,.17f);
            }

            void Swing(Item kind,Vector3 at,bool backhand,bool local)
            {
                bool cut=Stack.IsCutlass(kind);
                EffectAt(cut ? Effect.Cut : Effect.Thrust,at,local ? .17f : .14f,local,pitch:backhand ? .93f : 1);
            }

            void Human(ulong id,Sailor sailor)
            {
                ref var t=ref sailor.Steps;
                bool local=id==d.LocalId;
                var feet=sailor.Pose.Feet;
                bool stopped=sailor.Health.Disabled || d.sailing.Ship.Pilot==id || d.Battery.Held(id)>=0 || d.WorkingCaptain(id);
                // Local physics knows whether the player left the deck. Peers
                // receive only feet. Allow for the skew between fleet snapshots.
                bool air;
                if(d.solo) air=d.OnJackal ? sailor.Motion.Airborne : d.WalkFor(id,sailor).Airborne;
                else
                {
                    float floor=d.deckWalk!=null && !deck.Away(feet) ? d.deckWalk.Surface(feet) :
                        new DeckLayout.Motion{Crossing=deck}.Surface(feet);
                    air=feet.y-floor>(t.Air ? .1f : .28f);
                }
                Walk(ref t,feet,local,true,stopped,air);
                var w=sailor.Weapon;
                Item item=stopped ? Item.Empty : local ? d.InHand : w.Kind;
                if(t.Ready && t.Held!=item && !sailor.Health.Disabled)
                {
                    bool drawing=item!=Item.Empty;
                    bool sword=Stack.IsCutlass(drawing ? item : t.Held);
                    string sound=drawing ? (sword ? "Draw" : "Leather") : (sword ? "Sheathe" : "Holster");
                    Play(sound,feet+Vector3.up,.115f,Stack.IsMusket(drawing ? item : t.Held) ? .85f : 1,local);
                }
                t.Held=item;
                t.Ready=true;
            }

            internal void Update(bool pause)
            {
                if(pause!=paused)
                {
                    paused=pause;
                    foreach(var v in voices) if(v)
                    {
                        if(pause) v.Pause(); else v.UnPause();
                    }
                    PauseShip(pause);
                    PauseBattle(pause);
                }
                if(paused || !d.crew.ContainsKey(d.LocalId)) return;
                var f=d.fight;
                previous=deck;
                // Feet are in simulation space, independent of camera smoothing.
                deck=f.Bridged ? new BoardingDeck(f,d.AuthorityFrame,d.Range.Brigs[f.Ship],d.gangways) : default;
                if(hands.Length!=d.Watch.Poses.Length)
                {
                    // A smaller crew can leave the last speaker in reserve.
                    if(speech) speech.Stop();
                    speech=null;
                    caller=0;
                    hands=new StepTrack[d.Watch.Poses.Length];
                }
                FollowSpeaker();
                foreach(var entry in d.crew) Human(entry.Key,entry.Value);
                ShipSounds();
                BattleSounds();
                CrewCalls();
                for(int i=0;i<hands.Length;i++)
                {
                    ref var t=ref hands[i];
                    ref var p=ref d.Watch.Poses[i];
                    if(p.Recruit==0) continue;
                    Walk(ref t,p.Feet,false,false,p.Health.Disabled);
                    t.Ready=true;
                }
                ready=true;
                boarding=f.Active;
                if(!f.Bridged || !d.WatchReady(f.Ship)) { ship=-1; return; }
                var watch=d.Range.Watch[f.Ship];
                if(ship!=f.Ship || guards.Length!=watch.Length)
                {
                    guards=new StepTrack[watch.Length];
                    ship=f.Ship;
                }
                for(int i=0;i<watch.Length;i++)
                {
                    ref var h=ref watch[i];
                    Walk(ref guards[i],h.Feet,false,false,h.Health.Disabled,guard:true);
                    guards[i].Ready=true;
                }
            }
        }
    }
}
