using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PirateGame.Shipwright
{
    // V06 and the two turn leads have short direction reversals on the arms.
    // Filter in source time so a dropped frame, network seek or camera cut
    // cannot change the result. Sample both corrections before fitting props.
    internal static class StartArms
    {
        static readonly string[] limbs={
            "RightShoulder","RightUpperArm","RightLowerArm","RightHand",
            "LeftShoulder","LeftUpperArm","LeftLowerArm","LeftHand"
        };
        static readonly Dictionary<AnimationClip,Quaternion[,]> curves=new();

        internal static void Sample(int id,float seconds,AnimationClipPlayable track,
            PlayableGraph graph,Dictionary<string,Transform> map)
        {
            bool start=id is 6 or VoyageMotion.Turn or VoyageMotion.TurnL;
            Quaternion[,] keys=null;
            if(start && seconds<28f/30)
            {
                var clip=track.GetAnimationClip();
                if(!curves.TryGetValue(clip,out keys))
                {
                    int last=Mathf.Min(28,Mathf.RoundToInt(clip.length*30));
                    var raw=new Quaternion[last+1,limbs.Length];
                    keys=new Quaternion[last+1,limbs.Length];
                    for(int f=0;f<=last;f++)
                    {
                        track.SetTime(f/30.0);
                        graph.Evaluate(0);
                        for(int j=0;j<limbs.Length;j++) raw[f,j]=map[limbs[j]].localRotation;
                    }
                    for(int f=0;f<=last;f++)
                        for(int j=0;j<limbs.Length;j++)
                        {
                            var centre=raw[f,j];
                            int width=Mathf.Min(f,last-f);
                            if(width>0)
                            {
                                var near=Quaternion.Slerp(raw[f-1,j],raw[f+1,j],.5f);
                                var smooth=Quaternion.Slerp(centre,near,.5f);
                                if(width>1)
                                {
                                    var far=Quaternion.Slerp(raw[f-2,j],raw[f+2,j],.5f);
                                    smooth=Quaternion.Slerp(Quaternion.Slerp(centre,near,4f/7),far,.125f);
                                }
                                centre=Quaternion.Slerp(centre,smooth,Mathf.SmoothStep(0,1,(last-f)*.33f));
                            }
                            keys[f,j]=centre;
                        }
                    curves.Add(clip,keys);
                }
            }
            track.SetTime(seconds);
            graph.Evaluate(0);
            StrideBalance.Apply(id,seconds,track,graph,map);
            if(keys==null)return;
            float frame=seconds*30;
            int n=(int)frame;
            if(n<0 || n+1>=keys.GetLength(0))return;
            for(int j=0;j<limbs.Length;j++)
                map[limbs[j]].localRotation=Quaternion.Slerp(keys[n,j],keys[n+1,j],frame-n);
        }
    }
}
