using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Gunnery
{
    // One clip bank per voyage. Only guns that actually fire need voices.
    internal sealed class CannonAudio
    {
        readonly Dictionary<string,AudioClip> clips=new();
        internal CannonAudio()
        {
            foreach(var clip in Resources.LoadAll<AudioClip>("CannonAudio"))
                clips.Add(clip.name,clip);
        }

        readonly struct Cue
        {
            internal readonly string Name;
            internal readonly float At, Volume, End, Pitch;
            internal readonly bool Hands;
            internal Cue(float at,string name,float volume,float end=0,bool hands=true,float pitch=1)
                => (At,Name,Volume,End,Hands,Pitch)=(at,name,volume,end,hands,pitch);
        }

        // Seconds on the same eight-second clock as GunLoading. Slides follow
        // the work rate. Hits keep their pitch even with a powder room.
        readonly Cue[] cues={
            new(.06f,"CheckRope",.23f,.58f,false),
            new(GunLoading.RunIn,"Roll",.15f,1.73f),
            new(1.76f,"Round",.18f),
            new(2.19f,"Seat",.23f,2.86f),
            new(GunLoading.Lift-.13f,"Lift",.135f,3.93f),
            new(GunLoading.Align,"Drive",.155f,4.71f),
            new(4.72f,"Tamp",.235f),
            new(5.38f,"Tamp",.19f,pitch:1.09f),
            new(GunLoading.Withdraw,"Withdraw",.13f,GunLoading.Clear),
            new(6.1f,"Rest",.145f,6.67f),
            new(6.8f,"RunOut",.185f,7.87f,false),
            new(7.87f,"Stop",.245f,hands:false)
        };

        internal sealed class Gun
        {
            readonly CannonAudio bank;
            readonly AudioSource report,work;
            AudioSource strike,skim;
            Vector3 contact,glance;
            internal bool Striking => strike && strike.isPlaying;
            internal bool Skipping => skim && skim.isPlaying;
            int next;
            bool hands;
            internal bool Firing => report.isPlaying;
            internal bool Working => hands && work.isPlaying;

            internal Gun(CannonAudio bank,Transform bed,Transform carriage)
            {
                this.bank=bank;
                report=Source(bed,7,185,48);
                work=Source(carriage,3.25f,17,115);
            }

            static AudioSource Source(Transform parent,float near,float far,int priority)
            {
                var source=parent.gameObject.AddComponent<AudioSource>();
                source.outputAudioMixerGroup=VoyageMix.World;
                source.playOnAwake=false;
                source.spatialBlend=1;
                source.dopplerLevel=0;
                source.minDistance=near;
                source.maxDistance=far;
                source.priority=priority;
                return source;
            }

            internal void Begin(float distance,uint shot,int index,bool recent)
            {
                next=0;
                hands=false;
                work.Stop();
                if(!recent || distance>report.maxDistance || !report.isActiveAndEnabled) return;
                bool far=distance>23;
                report.clip=bank.clips[far ? "AcrossWater" : "Blast"];
                // Variation is deterministic and independent of ballistic RNG.
                report.pitch=.97f+.016f*((shot+index*3)%5);
                report.volume=far ? .75f : .84f;
                if(distance<10) report.Play();
                else report.PlayDelayed(distance/343f);
            }

            internal void Stop()
            {
                report.Stop();
                work.Stop();
                if(strike) strike.Stop();
                if(skim) skim.Stop();
                hands=false;
                next=bank.cues.Length;
            }

            internal void Pause(bool pause)
            {
                Toggle(report);
                Toggle(work);
                Toggle(strike);
                Toggle(skim);
                void Toggle(AudioSource source)
                {
                    if(!source) return;
                    if(pause) source.Pause();
                    else source.UnPause();
                }
            }

            // A bounce can still be audible when the same ball hits the hull.
            // Keep the voices at the two sea positions as the listener sails on.
            internal void Impact(Transform parent, Ocean.Frame sea, Vector3 listener,
                in GunBattery.State state, bool skip, int index)
            {
                var (name,level) = skip ? ("SeaSkim",.42f) : state.Impact switch
                {
                    GunCycle.Impact.Wood=>("HullCrack",.72f),
                    GunCycle.Impact.Water=>("SeaPlunge",.65f),
                    GunCycle.Impact.Canvas=>("Tear",.48f),
                    GunCycle.Impact.Spar=>("Spar",.59f),
                    _=>(null,0f)
                };
                if(name==null) return;
                var point=skip ? state.SkipPoint : state.Position;
                var local=sea.ToDeck(point);
                float distance=Vector3.Distance(local,listener);
                const float range=145;
                if(distance>=range) return;
                ref AudioSource voice=ref (skip ? ref skim : ref strike);
                if(!voice)
                {
                    var anchor=new GameObject(skip ? "Ball skip" : "Ball impact").transform;
                    anchor.SetParent(parent,false);
                    voice=Source(anchor,skip ? 8 : 14,range,skip ? 91 : 58);
                }
                if(skip) glance=point; else contact=point;
                voice.transform.position=local;
                voice.clip=bank.clips[name];
                voice.pitch=.95f+.023f*((state.Shot+3*index)%5);
                float force=Mathf.Clamp01(state.Velocity.magnitude/GunCycle.Speed);
                voice.volume=level*Mathf.Lerp(.65f,1,force)
                    *Mathf.InverseLerp(range,90,distance);
                if(distance<10) voice.Play();
                else voice.PlayDelayed(distance/343f);
            }

            internal void Follow(Ocean.Frame sea)
            {
                if(Striking) strike.transform.position=sea.ToDeck(contact);
                if(Skipping) skim.transform.position=sea.ToDeck(glance);
            }

            internal void Step(float remaining,float duration,bool staffed,bool crew,float distance)
            {
                if(hands && !staffed)
                {
                    work.Stop();
                    hands=false;
                }
                if(remaining<=0 || next>=bank.cues.Length) return;
                float t=GunLoading.Clock(remaining,duration);
                int before=next;
                while(next<bank.cues.Length && bank.cues[next].At<=t) next++;
                if(next==before || distance>work.maxDistance || !work.isActiveAndEnabled) return;
                var cue=bank.cues[next-1];
                // Skip missed work on late joins, and never replay a cue on
                // duplicate snapshots. A manual gun holds its sights during run-in.
                if(t-cue.At>.14f || (cue.Hands && !staffed) || (!crew && cue.Name=="Roll")) return;
                hands=cue.Hands;
                work.clip=bank.clips[cue.Name];
                work.pitch=cue.End>0 ? work.clip.length/
                    (GunLoading.Elapsed(cue.End,duration)-GunLoading.Elapsed(cue.At,duration)) : cue.Pitch;
                work.volume=cue.Volume*Mathf.InverseLerp(work.maxDistance,10,distance);
                work.Play();
            }
        }
    }
}
