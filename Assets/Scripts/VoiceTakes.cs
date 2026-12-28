using UnityEngine;

namespace PirateGame
{
    // Each listener cycles through every recording before reusing one.
    // Keep the random draw separate from the simulation.
    internal sealed class VoiceTakes
    {
        static readonly System.Random random=new();
        readonly AudioClip[] clips;
        int remaining;

        internal VoiceTakes(string path,int count)
        {
            clips=new AudioClip[count];
            for(int i=0;i<count;i++)
            {
                string name=i==0 ? path : path+(i+1);
                clips[i]=Resources.Load<AudioClip>(name);
                if(!clips[i]) throw new System.InvalidOperationException("Missing voice "+name);
            }
            remaining=count;
        }

        internal AudioClip Next()
        {
            // The previous cycle ends with its last take in slot zero.
            int first=remaining==0 && clips.Length>1 ? 1 : 0;
            if(remaining==0) remaining=clips.Length;
            int index=random.Next(first,remaining);
            var clip=clips[index];
            clips[index]=clips[--remaining];
            clips[remaining]=clip;
            return clip;
        }
    }
}
