using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        sealed partial class DeckMix
        {
            // Each group advances independently, including the spyglass catch
            // which only plays if the lens actually reaches the eye.
            enum NavigationCue
            {
                KeelGrind, RigWind, BowSlap, ShoreBreak, GlassRaise, GlassStop, GlassLower, ChartOpen, ChartFold
            }

            readonly VoiceTakes[] navigationTakes=System.Array.ConvertAll(System.Enum.GetNames(typeof(NavigationCue)),
                name=>new VoiceTakes("DeckAudio/"+name,3));

            AudioSource NavigationAt(NavigationCue cue,Vector3 at,float gain,float range,float near,bool local=false) =>
                Play(clip:null,at,gain,local:local,range:range,vocal:false,near:near,choices:navigationTakes[(int)cue]);

            AudioSource NavigationSource(string name,bool ambience)
            {
                var v=new GameObject(name).AddComponent<AudioSource>();
                v.transform.SetParent(d.transform,false);
                v.outputAudioMixerGroup=VoyageMix.World;
                v.playOnAwake=false;
                v.dopplerLevel=0;
                v.priority=ambience ? 170 : 72;
                return v;
            }

            void StartTake(AudioSource v,NavigationCue cue,float gain,float offset=0)
            {
                v.Stop();
                v.clip=navigationTakes[(int)cue].Next();
                v.volume=gain;
                v.timeSamples=(int)(v.clip.samples*offset);
                v.Play();
                Heard?.Invoke(v.clip.name);
                if(trace) Debug.Log($"Deck sound {v.clip.name} at {d.Sea.Time:F2}s");
            }

            // Two alternating sources per ambience. Follow actual audio playback
            // so a pause or a slow frame cannot advance an inaudible playlist.
            sealed class Ambience
            {
                internal AudioSource current,previous;
                internal float level;

                internal void Stop()
                {
                    if(current) current.Stop();
                    if(previous) previous.Stop();
                    level=0;
                }

                internal void Pause(bool pause)
                {
                    if(pause) { if(current) current.Pause(); if(previous) previous.Pause(); }
                    else { if(current) current.UnPause(); if(previous) previous.UnPause(); }
                }
            }

            readonly Ambience rigWind=new(),breakers=new();
            AudioSource glass,paper;
            float lift,nextCoast,lastContact,nextSpray,lastBow;
            bool raising,chartOut,grounded,wetBow;
            Vector3 shore,pan;
            const float SurfRange=320;

            void ResetNavigation()
            {
                rigWind.Stop();
                breakers.Stop();
                if(glass) glass.Stop();
                if(paper) paper.Stop();
                raising=chartOut=grounded=wetBow=false;
                lift=nextCoast=lastContact=nextSpray=lastBow=0;
                shore=pan=default;
            }

            void PauseNavigation(bool stop)
            {
                rigWind.Pause(stop);
                breakers.Pause(stop);
                if(!stop) return;
                // A menu stows both tools. Never resume a discarded gesture.
                if(glass) glass.Stop();
                if(paper) paper.Stop();
                chartOut=raising=false;
                lift=0;
            }

            void Blend(Ambience bed,NavigationCue cue,float target,Vector3 direction=default)
            {
                const float overlap=1.6f;
                bed.level=Mathf.MoveTowards(bed.level,target,.068f*Time.deltaTime);
                if(bed.level<=0)
                {
                    if(bed.current && bed.current.isPlaying) bed.Stop();
                    return;
                }
                if(!bed.current || !bed.current.isPlaying ||
                    (target>0 && bed.current.clip.length-bed.current.time<=overlap))
                {
                    if(target<=0 && (!bed.current || !bed.current.isPlaying)) { bed.Stop(); return; }
                    var free=bed.previous;
                    bed.previous=bed.current;
                    bed.current=free ? free : NavigationSource(cue.ToString(),true);
                    StartTake(bed.current,cue,0);
                }
                // Equal power through the overlap. Pan the surf from the coast
                // in deck space, with the camera as the ear even at the wheel.
                float t=bed.previous && bed.previous.isPlaying ?
                    Mathf.Clamp01(bed.current.time/overlap)*Mathf.PI*.5f : Mathf.PI*.5f;
                void Set(AudioSource v,float gain)
                {
                    v.volume=gain*bed.level;
                    if(cue!=NavigationCue.ShoreBreak) return;
                    v.spatialBlend=.83f;
                    v.minDistance=5;
                    v.transform.position=d.eyes.transform.position+direction*4;
                }
                Set(bed.current,Mathf.Sin(t));
                if(bed.previous && bed.previous.isPlaying) Set(bed.previous,Mathf.Cos(t));
            }

            void Instruments(float progress,bool chart)
            {
                if(chartOut!=chart)
                {
                    if(!paper) paper=NavigationSource("Chart",false);
                    chartOut=chart;
                    StartTake(paper,chart ? NavigationCue.ChartOpen : NavigationCue.ChartFold,.125f);
                }
                if(progress==lift) return;
                if(progress==0)
                {
                    // Switching tools, taking a station and opening a menu can
                    // stow the glass instantly without playing the return.
                    if(glass) glass.Stop();
                    raising=false;
                }
                else
                {
                    bool up=progress>lift;
                    if(lift==0 || up!=raising)
                    {
                        if(!glass) glass=NavigationSource("Spyglass",false);
                        raising=up;
                        // Enter the matching portion of the slide on a reversal.
                        StartTake(glass,up ? NavigationCue.GlassRaise : NavigationCue.GlassLower,.145f,
                            Mathf.Min(.94f,up ? lift : 1-lift));
                    }
                    if(progress==1) NavigationAt(NavigationCue.GlassStop,default,.115f,16,2.4f,true);
                }
                lift=progress;
            }

            void Coast(WindwardMap map,Vector2 position,float exposure)
            {
                float now=Time.time;
                bool contact=map && map.TouchingBottom;
                if(contact)
                {
                    if(!grounded && ready)
                        NavigationAt(NavigationCue.KeelGrind,new Vector3(0,-2,0),.31f,65,17);
                    grounded=true;
                    lastContact=now;
                }
                else if(now-lastContact>.75f) grounded=false;

                if(!map) shore=default;
                else if(now>=nextCoast)
                {
                    shore=map.NearestShore(position,SurfRange);
                    nextCoast=now+.45f;
                }
                float strength=0;
                if(shore!=default)
                {
                    var direction=Quaternion.Inverse(d.Sea.Rotation)*shore.normalized;
                    pan=pan==default ? direction : Vector3.Slerp(pan,direction,1-Mathf.Exp(-4*Time.deltaTime));
                    strength=Mathf.InverseLerp(SurfRange,38,shore.magnitude);
                }
                Blend(breakers,NavigationCue.ShoreBreak,.087f*strength*exposure,pan);
            }

            void Spray(in Ocean.Frame sea,float speed,float exposure)
            {
                var hull=HullWaterline.Player(d.sailing.Hull);
                var bow=new Vector3(0,hull.Level,hull.Entrance);
                var p=sea.ToWorld(bow);
                float depth=Ocean.Level+Ocean.Rise(p,sea.Time)-p.y;
                // Require a fresh rising wave face. A sustained crest, the
                // ship settling at anchor or a held grounding cannot retrigger.
                if(!ready || grounded || speed<.19f || d.Hull.Lost) wetBow=depth>0;
                else if(depth<.025f) wetBow=false;
                else if(depth>.22f && !wetBow)
                {
                    wetBow=true;
                    if(depth>lastBow && Time.time>=nextSpray)
                    {
                        float gain=(.105f+.13f*speed)*exposure;
                        if(NavigationAt(NavigationCue.BowSlap,bow,gain,hull.Length*1.8f+10,hull.Length*.48f))
                            nextSpray=Time.time+3.8f;
                    }
                }
                lastBow=depth;
            }

            void Navigation(float open,bool fighting,bool away)
            {
                var state=d.sailing.Ship;
                var map=d.solo ? d.windward : null;
                Instruments(d.Spyglass?.Progress ?? 0,map && map.ChartVisible);
                float speed=Mathf.Clamp01(state.Speed/Sailing.FullSpeed);
                float exposure=(.16f+.84f*open)*(fighting ? .44f : 1);
                if(d.Hull.Lost) exposure=0;
                float wind=Mathf.Clamp01(SeaWind.Current.Strength+.24f*speed);
                Blend(rigWind,NavigationCue.RigWind,.078f*wind*exposure*(away ? .62f : 1));
                Coast(d.Hull.Lost ? null : map,state.Position,exposure);
                Spray(d.Sea,speed,exposure);
            }
        }
    }
}
