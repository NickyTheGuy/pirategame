using UnityEngine;

namespace PirateGame
{
    // Each listener cycles through every recording before reusing one.
    // Keep the random draw separate from the simulation.
    internal sealed class VoiceTakes
    {
        static readonly System.Random random=new();
        readonly AudioClip[] clips;
        int remaining,protectedCount;

        // A synthesized first take can share the same shuffle as the imported clips.
        internal VoiceTakes(string path,int count,AudioClip original=null)
        {
            clips=new AudioClip[count];
            for(int i=0;i<count;i++)
            {
                string name=i==0 ? path : path+(i+1);
                clips[i]=i==0 && original ? original : Resources.Load<AudioClip>(name);
                if(!clips[i]) throw new System.InvalidOperationException("Missing audio "+name);
            }
            remaining=count;
        }

        internal AudioClip Next()
        {
            // Played clips end up in reverse order. Protect the most recent
            // half across the shuffle, releasing the oldest one each draw.
            if(remaining==0)
            {
                remaining=clips.Length;
                protectedCount=clips.Length/2;
            }
            int index=random.Next(protectedCount,remaining);
            if(protectedCount>0) protectedCount--;
            var clip=clips[index];
            clips[index]=clips[--remaining];
            clips[remaining]=clip;
            return clip;
        }
    }
}
