using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    // Client-only. Health snapshots already tell us who was hurt and how far
    // through a fall they are. Never replay a wound when a model first appears.
    internal sealed class SailorAudio
    {
        internal enum Cue { None, Hurt, LastBreath, FirstContact, Weight }

        internal struct Track
        {
            bool known;
            int hp;
            float age;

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
            Play(cue,anchor,model.Recruit,false,british);
        }

        internal void Player(ref Track track,CharacterHealth health,Transform figure,int id,bool local)
        {
            if(paused) return;
            var cue=track.Advance(health,DeckView.Shipmate.SeatAt,DeckView.Shipmate.ShoulderAt);
            if(cue!=Cue.None) Play(cue,local ? listener : figure,id,local,false);
        }

        void Play(Cue cue,Transform anchor,int id,bool local,bool british)
        {
            if(!anchor || !anchor.gameObject.activeInHierarchy) return;
            bool voice=cue==Cue.Hurt || cue==Cue.LastBreath;
            float range=voice ? 65 : 35;
            float distance=local ? 0 : Vector3.Distance(listener.position,anchor.position);
            if(distance>=range) return;
            var source=Available();
            if(!source) return;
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
                _=>(weight,.37f)
            };
            float fadeFrom=voice ? 29 : 12;
            source.volume=level*(local ? .86f : Mathf.InverseLerp(range,fadeFrom,distance));
            source.pitch=1+(voice ? .022f : .012f)*(id%4-1);
            source.clip=clip;
            if(distance<10) source.Play();
            else source.PlayDelayed(distance/343f);
            OnPlay?.Invoke(cue,distance);
        }
    }
}
