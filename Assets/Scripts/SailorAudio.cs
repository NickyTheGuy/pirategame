using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    // Client-only. Health snapshots already tell us who was hurt and how far
    // through a fall they are. Never replay a wound when a model first appears.
    internal sealed class SailorAudio
    {
        internal enum Cue { None, Hurt, LastBreath, FirstContact, Weight, Pour, Slap, UpFool }

        internal struct Track
        {
            bool known;
            int hp;
            float age;
            internal Treatment lastAid;
            internal AudioSource stream;

            internal Cue Advance(CharacterHealth health,float first,float last,bool reset=false)
            {
                float now=health.FallenFor;
                Cue result=Cue.None;
                if(known && !reset)
                {
                    if(health.Dead)
                    {
                        // Start the recording just before contact, allowing for
                        // the leading cloth sound. Skip old beats on a slow frame.
                        float seat=first-.028f, shoulder=last-.052f;
                        if(age<shoulder && now>=shoulder && now-shoulder<.17f) result=Cue.Weight;
                        else if(age<seat && now>=seat && now-seat<.17f) result=Cue.FirstContact;
                        else if(hp>0 && now<.24f) result=Cue.LastBreath;
                    }
                    else if(health.HP<hp) result=Cue.Hurt;
                }
                known=true;
                hp=health.HP;
                age=now;
                return result;
            }
        }

        readonly Transform listener;
        readonly AudioClip hurt, lastBreath, pirateHurt, pirateBreath, contact, weight;
        readonly AudioClip pour, slap, upFool;
        // Only audible impacts need sources. Allow the breath and both
        // wooden hits to overlap without creating an emitter per crew member.
        readonly AudioSource[] pool=new AudioSource[16];
        bool paused;
        internal System.Action<Cue,float> OnPlay;

        internal SailorAudio(Transform listener)
        {
            this.listener=listener;
            AudioClip Load(string name) => Resources.Load<AudioClip>("SailorAudio/"+name);
            hurt=Load("Hurt");
            lastBreath=Load("LastBreath");
            pirateHurt=Load("PirateHurt");
            pirateBreath=Load("PirateBreath");
            contact=Load("FirstContact");
            weight=Load("Weight");
            pour=Resources.Load<AudioClip>("ReviveAudio/Pour");
            slap=Resources.Load<AudioClip>("ReviveAudio/Slap");
            upFool=Resources.Load<AudioClip>("ReviveAudio/UpFool");
        }

        internal void Pause(bool pause)
        {
            if(paused==pause) return;
            paused=pause;
            foreach(var source in pool)
            {
                if(!source) continue;
                if(pause) source.Pause();
                else source.UnPause();
            }
        }

        internal void Clear()
        {
            foreach(var source in pool)
                if(source) source.Stop();
            paused=false;
        }

        AudioSource Available()
        {
            for(int index=0;index<pool.Length;index++)
            {
                if(pool[index] && pool[index].isPlaying) continue;
                if(!pool[index])
                {
                    var emit=new GameObject("Sailor reaction").AddComponent<AudioSource>();
                    emit.playOnAwake=false;
                    emit.dopplerLevel=0;
                    pool[index]=emit;
                }
                return pool[index];
            }
            return null;
        }

        internal void Observe(PirateModel model,CharacterHealth health,bool british,bool reset=false)
        {
            if(paused) return;
            var cue=model.Sounds.Advance(health,model.FirstContactAt,PirateModel.ShoulderAt,reset);
            if(cue==Cue.None) return;
            var anchor=cue==Cue.Weight ? model.Torso : cue==Cue.FirstContact ? model.Seat : model.Throat;
            Play(cue,anchor,false,model.Recruit,british);
        }

        internal void Player(ref Track track,CharacterHealth health,Transform figure,int id,bool local)
        {
            if(paused) return;
            var cue=track.Advance(health,DeckView.Shipmate.SeatAt,DeckView.Shipmate.ShoulderAt);
            if(cue!=Cue.None) Play(cue,local ? listener : figure,local,id);
        }

        // Use the same treatment clock as the hand and droplets. The rescuer's
        // voice must outlive both the slap and the last bottle leaving their hand.
        internal void Revive(ref Track track,Treatment aid,Transform throat,bool captain,bool local=false)
        {
            if(paused) return;
            var anchor=local ? listener : throat;
            var before=track.lastAid;
            track.lastAid=aid;
            if(aid.Target!=before.Target || aid.Seconds<before.Seconds)
            {
                // A finished source may already be playing another sailor's cue.
                var stream=track.stream;
                if(stream && stream.clip==pour && stream.transform.parent==anchor) stream.Stop();
                track.stream=null;
                return;
            }
            if(before.Seconds<RumBottle.PourAt && aid.Seconds>=RumBottle.PourAt && aid.Seconds<RumBottle.PourEnd)
                track.stream=Play(Cue.Pour,anchor,local);
            if(before.Seconds<PirateModel.SlapAt && aid.Seconds>=PirateModel.SlapAt)
            {
                Play(Cue.Slap,anchor,local);
                // The shout clip includes a short beat of silence after impact.
                if(captain) Play(Cue.UpFool,anchor,local);
            }
        }

        AudioSource Play(Cue cue,Transform anchor,bool local,int id=1,bool british=false)
        {
            if(!anchor || !anchor.gameObject.activeInHierarchy) return null;
            bool voice=cue==Cue.Hurt || cue==Cue.LastBreath || cue==Cue.UpFool;
            float range=cue==Cue.Pour ? 15 : voice ? 65 : 35;
            float distance=local ? 0 : Vector3.Distance(listener.position,anchor.position);
            if(distance>=range) return null;
            var source=Available();
            if(!source) return null;
            source.outputAudioMixerGroup=voice ? VoyageMix.Crew : VoyageMix.World;
            source.transform.SetParent(anchor,false);
            source.transform.localPosition=Vector3.zero;
            source.spatialBlend=local ? 0 : 1;
            // Begin the logarithmic drop inside the practice shooting distance.
            // The quiet stereo reflections narrow with the apparent width of the deck.
            source.minDistance=voice ? 1.78f : 2.1f;
            source.maxDistance=range;
            source.spread=voice && !local ? Mathf.Clamp(195f/Mathf.Max(distance,1),26,96) : 0;
            // Lose fine breath and clothing detail across the water. A pooled
            // source can return to the listener for their own very next hit.
            source.TryGetComponent(out AudioLowPassFilter air);
            if(distance>4)
            {
                if(!air) air=source.gameObject.AddComponent<AudioLowPassFilter>();
                air.enabled=true;
                air.cutoffFrequency=Mathf.Max(1950,10000/(1+.16f*(distance-4)));
            }
            else if(air) air.enabled=false;
            source.priority=local ? 58 : voice ? 88 : 104;
            (AudioClip clip,float level)=cue switch
            {
                Cue.Hurt=>british ? (hurt,.12f) : (pirateHurt,.094f),
                Cue.LastBreath=>british ? (lastBreath,.113f) : (pirateBreath,.105f),
                Cue.FirstContact=>(contact,.20f),
                Cue.Pour=>(pour,.235f),
                Cue.Slap=>(slap,.38f),
                Cue.UpFool=>(upFool,.169f),
                _=>(weight,.37f)
            };
            float fadeFrom=voice ? 29 : 12;
            source.volume=level*(local ? .86f : Mathf.InverseLerp(range,fadeFrom,distance));
            source.pitch=1+(voice ? .022f : .012f)*(id%4-1);
            source.clip=clip;
            if(distance<10) source.Play();
            else source.PlayDelayed(distance/343f);
            OnPlay?.Invoke(cue,distance);
            return source;
        }
    }
}
