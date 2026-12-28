using System.Collections.Generic;
using UnityEngine;

namespace PirateGame
{
    // One report and one working hand per sailor. A shot can ring out
    // through a weapon change, while handling stops with the animation.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup] // Only the immutable cue sheet is static.
    internal sealed class FirearmSound
    {
        readonly AudioSource report, hand;
        readonly Dictionary<string, AudioClip> clips=new();
        internal bool Handling => hand.isPlaying;

        readonly struct Cue
        {
            internal readonly float At, Volume, Until;
            internal readonly string Pistol, Musket;

            internal Cue(float at, string clip, float volume, float until=0, string musket=null)
            {
                At=at;
                Pistol=clip;
                Musket=musket ?? clip;
                Volume=volume;
                Until=until;
            }
        }

        // Same normalized clock as FirearmReload. Slides and pours follow the
        // length of the gesture. Short impacts keep their recorded pitch.
        static readonly Cue[] sequence={
            new(.080f,"HalfCock",.23f),
            new(.109f,"Packet",.12f),
            new(.185f,"Tear",.20f),
            new(ReloadBeat.Prime,"Prime",.087f,ReloadBeat.Primed),
            new(.297f,"Pan",.24f),
            new(ReloadBeat.Charge,"Pour",.10f,ReloadBeat.Charged),
            new(.446f,"Paper",.145f,.502f),
            new(ReloadBeat.Draw,"WoodDraw",.15f,ReloadBeat.Clear,"IronDraw"),
            new(ReloadBeat.Lip-.005f,"WoodLip",.16f,0,"IronLip"),
            new(ReloadBeat.Ram,"WoodSeat",.21f,.737f,"IronSeat"),
            new(ReloadBeat.Tamp-.005f,"Tamp",.16f),
            new(ReloadBeat.Lift,"WoodLift",.11f,ReloadBeat.Lifted,"IronLift"),
            new(ReloadBeat.Return,"WoodReturn",.205f,ReloadBeat.Stowed+.005f,"IronReturn"),
            new(.941f,"Cock",.285f)
        };
        int next;
        float previous;

        internal FirearmSound(Transform grip, Transform emitter, bool local)
        {
            foreach(var clip in Resources.LoadAll<AudioClip>("FlintlockAudio"))
                clips.Add(clip.name,clip);
            var muzzle=new GameObject("Gun report").transform;
            muzzle.SetParent(emitter,false);
            report=Source(muzzle,local,3.5f,85f);
            hand=Source(grip,local,.75f,10f);
        }

        static AudioSource Source(Transform parent, bool local, float near, float far)
        {
            var source=parent.gameObject.AddComponent<AudioSource>();
            source.outputAudioMixerGroup=VoyageMix.World;
            source.playOnAwake=false;
            source.dopplerLevel=0;
            source.spatialBlend=local ? 0 : 1;
            source.minDistance=near;
            source.maxDistance=far;
            source.priority=local ? 50 : 110;
            return source;
        }

        internal void Fire(Item kind, Vector3 origin)
        {
            Cancel();
            bool musket=Stack.IsMusket(kind);
            report.transform.position=origin;
            // Both samples start at trigger release with the strike and
            // report already aligned to the 52 ms visual lock time.
            report.PlayOneShot(clips[musket ? "Musket" : "Pistol"],musket ? .81f : .71f);
        }

        internal void Cancel()
        {
            if(previous>0) hand.Stop();
            next=0;
            previous=0;
        }

        internal void Draw(Item kind, float cycle)
        {
            if(cycle==0)
            {
                if(previous>0) Cancel();
                return;
            }
            if(cycle<previous-.02f) Cancel();
            if(cycle<=previous) return;
            previous=cycle;
            // The first visible snapshot may arrive halfway through a reload.
            // Never replay missed gestures or restart on duplicate snapshots.
            int before=next;
            while(next<sequence.Length && cycle>=sequence[next].At) next++;
            if(before==next) return;
            var cue=sequence[next-1];
            float duration=DeckSession.ReloadTime(kind);
            if((cycle-cue.At)*duration>.15f) return;
            bool musket=Stack.IsMusket(kind);
            hand.clip=clips[musket ? cue.Musket : cue.Pistol];
            hand.volume=cue.Volume;
            hand.pitch=cue.Until>0 ? hand.clip.length/((cue.Until-cue.At)*duration) : musket ? .95f : 1.04f;
            hand.Play();
        }
    }
}
