using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // The timber observer already filters old scars and repair updates.
        internal void HearTimber(Vector3 world,LooseTimber.Change change) => deckMix?.Timber(Sea.ToDeck(world),change);

        sealed partial class DeckMix
        {
            // Reuse the listener's no-repeat shuffle. These clips all go to World.
            readonly VoiceTakes passes=new("DeckAudio/RoundPass",3);
            readonly VoiceTakes splits=new("DeckAudio/HullSplit",3);
            readonly VoiceTakes wrecks=new("DeckAudio/Wreck",2);
            const float PassRange=6.5f, BreakRange=60, SinkRange=145;
            readonly AudioSource[] bilge=new AudioSource[3];
            readonly Wreck[] sinking=new Wreck[1+PatrolBrig.Count];
            HullDamage voyage;
            Flight[] outgoing, incoming;
            float nextBall,nextBreak;

            struct Flight
            {
                internal uint Shot;
                internal Vector3 Point;
                internal float Time;
                internal bool Active;
            }

            // Sweep the actual replicated segment. A ray extended beyond the end
            // of a stopped ball would whiz through the very wall that caught it.
            static bool Passed(ref Flight last,in GunBattery.State shot,Vector3 ear,float now,out Vector3 point)
            {
                point=default;
                if(shot.Shot!=last.Shot || shot.Shot==0)
                {
                    last=new Flight{Shot=shot.Shot,Point=shot.Position,Time=now,Active=shot.Flying};
                    return false;
                }
                if(!last.Active || shot.Flying && shot.Position==last.Point) return false;
                Vector3 from=last.Point,step=shot.Position-from;
                float age=now-last.Time;
                last.Point=shot.Position;
                last.Time=now;
                last.Active=shot.Flying;
                if(age<0 || age>.32f || step.sqrMagnitude<.0001f ||
                    !shot.Flying && (shot.Impact==GunCycle.Impact.None || now-shot.ImpactTime>.32f)) return false;
                float t=Vector3.Dot(ear-from,step)/step.sqrMagnitude;
                if(t<=0 || t>1) return false;
                point=from+step*t;
                if((point-ear).sqrMagnitude>=PassRange*PassRange) return false;
                last.Active=false;
                if(!shot.Flying && ((point-shot.Position).sqrMagnitude<.36f ||
                    shot.Impact==GunCycle.Impact.Character)) return false;
                return point.y>Ocean.Level+Ocean.Rise(point,now);
            }

            Vector3 Ear => d.Piloting ? d.PilotStance+Vector3.up*EyeHeight : d.eyes.transform.position;

            void Track(GunBattery.State[] guns,ref Flight[] flights,Vector3 ear)
            {
                if(flights==null || flights.Length!=guns.Length) flights=new Flight[guns.Length];
                var sea=d.Sea;
                for(int i=0;i<guns.Length;i++)
                {
                    if(!guns[i].Flying && !flights[i].Active) continue;
                    if(!Passed(ref flights[i],guns[i],ear,sea.Time,out var p) || Time.time<nextBall) continue;
                    var clip=passes.Next();
                    // Start just before the rush. F3 has a longer approach than F1.
                    float offset=clip==clips["RoundPass3"] ? .59f : .14f;
                    if(Play(clip,sea.ToDeck(p),.44f,range:PassRange,vocal:false,offset:offset))
                        nextBall=Time.time+.16f;
                }
            }

            internal void Timber(Vector3 at,LooseTimber.Change change)
            {
                if(!ready || paused || !d.Playing ||
                    (Ear-at).sqrMagnitude>=BreakRange*BreakRange) return;
                if(change==LooseTimber.Change.Sealed)
                    EffectAt(Effect.SealHull,at,.26f,range:28,near:4);
                else if(change==LooseTimber.Change.PatchLost)
                    EffectAt(Effect.PatchBreak,at,.31f,range:BreakRange,near:5);
                else if(Time.time>=nextBreak && Play(clip:null,at,.36f,range:BreakRange,vocal:false,near:5,choices:splits))
                    nextBreak=Time.time+.16f;
            }

            void FloodWater(float fill,float gain)
            {
                if(!bilge[0])
                {
                    if(fill<=0) return;
                    bilge[0]=Loop("BilgeLap");
                    bilge[1]=Loop("BilgeRoll");
                    bilge[2]=Loop("BilgeAir");
                    foreach(var v in bilge) v.volume=0;
                }
                // Keep the loops running in phase through bailing and small changes
                // in level. Equal-power blends join shallow, half and full holds.
                float level=Mathf.Clamp01(fill)*2;
                float smooth=1-Mathf.Exp(-4*Time.deltaTime);
                for(int i=0;i<bilge.Length;i++)
                {
                    var v=bilge[i];
                    float weight=Mathf.Clamp01(1-Mathf.Abs(i-level));
                    float target=gain*Mathf.Sin(weight*Mathf.PI*.5f)*Mathf.Clamp01(fill*20);
                    v.volume=Mathf.Lerp(v.volume,target,smooth);
                    if(fill>0 && !v.isPlaying) v.Play();
                    else if(fill<=0 && v.isPlaying && v.volume<.0005f) v.Stop();
                }
            }

            struct Wreck
            {
                internal bool Active,Under;
                internal AudioSource Source;
                internal AudioClip Surface;
            }

            void Sink(int slot,float age,Vector3 at)
            {
                ref var w=ref sinking[slot];
                if(age<0)
                {
                    if(w.Active && w.Source) w.Source.Stop();
                    w.Active=false;
                    return;
                }
                if(!w.Active)
                {
                    w.Active=true;
                    w.Surface=null;
                    if(!ready || age>.5f || (Ear-at).sqrMagnitude>=SinkRange*SinkRange) return;
                    if(!w.Source)
                    {
                        var v=w.Source=new GameObject("Foundering").AddComponent<AudioSource>();
                        v.transform.SetParent(d.transform,false);
                        v.playOnAwake=false;
                        v.outputAudioMixerGroup=VoyageMix.World;
                        v.dopplerLevel=0;
                        v.priority=90;
                        v.minDistance=24;
                        v.maxDistance=SinkRange;
                        v.spatialBlend=1;
                    }
                    w.Surface=wrecks.Next();
                    w.Source.volume=0;
                    w.Source.clip=null;
                    w.Under=false;
                }
                if(!w.Surface) return;
                var source=w.Source;
                source.transform.position=SourcePosition(at);
                if(source.clip && !source.isPlaying) { w.Surface=null; return; }
                // Use the real camera, even at the helm or in the wreck view.
                // The inside of a dry hull below sea level is still in air.
                var eye=d.eyes.transform.position;
                var world=d.Sea.ToWorld(eye);
                float depth=Ocean.Level+Ocean.Rise(world,d.Sea.Time)-world.y;
                bool under=depth>(w.Under ? -.18f : .18f) && !d.view.Sheltered(eye);
                if(!source.clip || w.Under!=under)
                {
                    source.volume=Mathf.MoveTowards(source.volume,0,Time.deltaTime*3);
                    if(source.volume>0) return;
                    w.Under=under;
                    source.clip=under ? clips["Submerge"] : w.Surface;
                    if(age>=source.clip.length) { w.Surface=null; return; }
                    source.time=age;
                    source.Play();
                    Heard?.Invoke(source.clip.name);
                    if(trace) Debug.Log($"Deck sound {source.clip.name} at {d.Sea.Time:F2}s, wreck {slot}");
                }
                source.volume=Mathf.MoveTowards(source.volume,
                    .46f*Mathf.InverseLerp(SinkRange,75,Vector3.Distance(Ear,at)),Time.deltaTime*3);
            }

            void BattleSounds()
            {
                var state=d.sailing.Ship;
                var sea=d.Sea;
                if(voyage!=d.Hull)
                {
                    ClearBattle();
                    voyage=d.Hull;
                }
                Vector3 ear=sea.ToWorld(Ear);
                Track(d.Enemy.Guns,ref incoming,ear);
                Track(d.Battery.Guns,ref outgoing,ear);
                float below=Mathf.InverseLerp(0,-2,d.LocalFeet.y);
                float gain=deck.Away(d.LocalFeet) || d.Hull.Lost ? 0 : Mathf.Lerp(.055f,.17f,below);
                FloodWater(d.Hull.Lost ? 0 : d.Hull.Water/HullDamage.Capacity,gain);
                Sink(0,state.Foundering>0 ? state.Foundering*PatrolBrig.SinkSeconds : -1,Vector3.zero);
                for(int i=0;i<d.Range.Brigs.Length;i++)
                {
                    ref var brig=ref d.Range.Brigs[i];
                    float age=sea.Time-brig.FounderedAt;
                    if(age<0 && !sinking[i+1].Active) continue;
                    Sink(i+1,age,sea.ToDeck(brig.Centre(sea.Time)));
                }
            }

            void PauseBattle(bool pause)
            {
                void Toggle(AudioSource v)
                {
                    if(!v) return;
                    if(pause) v.Pause(); else v.UnPause();
                }
                foreach(var v in bilge) Toggle(v);
                foreach(var w in sinking) Toggle(w.Source);
            }

            void ClearBattle()
            {
                foreach(var v in bilge) if(v) { v.Stop(); v.volume=0; }
                for(int i=0;i<sinking.Length;i++)
                {
                    ref var w=ref sinking[i];
                    if(w.Source) w.Source.Stop();
                    w.Active=false;
                    w.Surface=null;
                }
                incoming=outgoing=null;
                voyage=null;
                nextBall=nextBreak=0;
            }
        }
    }
}
