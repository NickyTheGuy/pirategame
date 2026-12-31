using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace PirateGame.Shipwright
{
    // Correct the shared 02U source pose before stance, weapon and deck IK.
    // The FBX Root is upright with 100 units of armature scale. All offsets
    // below are relative to that bone, so different body scales share a take.
    internal static class StrideBalance
    {
        struct Offset
        {
            internal float rise;
            internal Vector3 left,right;
        }

        static readonly Dictionary<AnimationClip,Offset[]> gait=new();

        internal static void Apply(int id,float seconds,AnimationClipPlayable track,
            PlayableGraph graph,Dictionary<string,Transform> map)
        {
            bool walk=id is >=2 and <=10 or 12 or 13 or 14 or 16 or 65 or VoyageMotion.SideL
                or VoyageMotion.Down or VoyageMotion.Retreat or VoyageMotion.CircleL or VoyageMotion.CarryChest;
            float guide=id switch
            {
                9 or VoyageMotion.Lower=>.62f,
                42 or VoyageMotion.PlankL=>.12f,
                64 or 66 or VoyageMotion.LiftChest or VoyageMotion.StowChest=>.18f,
                _=>0
            };
            if(!walk && guide==0 && id!=1) return;
            var hips=map["Hips"];
            var frame=hips.parent;
            var left=map["LeftFoot"];
            var right=map["RightFoot"];
            Offset fit=default;
            if(walk && VoyageMotion.PlantTiming(id) is byte[] plants)
            {
                var clip=track.GetAnimationClip();
                if(!gait.TryGetValue(clip,out var offsets))
                {
                    offsets=Measure(id,plants,track,graph,frame,hips,left,right);
                    gait.Add(clip,offsets);
                    track.SetTime(seconds);
                    graph.Evaluate(0);
                }
                float sample=Mathf.Clamp(seconds*30,0,offsets.Length-1);
                int i=(int)sample;
                var a=offsets[i];
                var b=offsets[Mathf.Min(i+1,offsets.Length-1)];
                float u=sample-i;
                fit.rise=Mathf.Lerp(a.rise,b.rise,u);
                fit.left=Vector3.Lerp(a.left,b.left,u);
                fit.right=Vector3.Lerp(a.right,b.right,u);
            }
            if(id is 42 or VoyageMotion.PlankL)
            {
                // The plank pickup puts the curled fingers 48 mm through
                // the sole plane at frame 40. Ease the load onto bent legs
                // before the grip. Keep both boot anchors and the live
                // handle targets independent of this source correction.
                float f=seconds*30;
                fit.rise=.00060f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(29,39,f))*
                    Mathf.SmoothStep(1,0,Mathf.InverseLerp(40,52,f));
                // Open the stance briefly while the forearms pass the
                // knee rolls on the way up. The soles stay on their marks.
                guide-=.35f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(48,58,f))*
                    Mathf.SmoothStep(1,0,Mathf.InverseLerp(61,69,f));
            }
            if(id==1 || walk || fit.rise>0)
            {
                left.GetPositionAndRotation(out var l,out var lTurn);
                right.GetPositionAndRotation(out var r,out var rTurn);
                if(id==1)
                {
                    // Let the hip over the loaded boot rise and the opposite
                    // knee go soft. Follow the actual lookout shift, including
                    // its pauses, with a smaller counter-roll above the belt.
                    var spine=map["Spine"];
                    float side=Mathf.Clamp((hips.localPosition.x-.000055f)/.00032f,-1,1);
                    float height=-3+4*side+7*side*side;
                    hips.localPosition+=new Vector3(22*side,height,-5*side)*.00001f;
                    float roll=2.8f+6.8f*side;
                    hips.rotation=Quaternion.AngleAxis(roll,frame.forward)*hips.rotation;
                    spine.rotation=Quaternion.AngleAxis(-roll-1.2f*side,frame.forward)*spine.rotation;
                }
                else hips.localPosition+=Vector3.up*fit.rise;
                VoyageMotion.Foot.FitLeg(left,l+frame.TransformVector(fit.left),lTurn,frame.forward-.17f*frame.right);
                VoyageMotion.Foot.FitLeg(right,r+frame.TransformVector(fit.right),rTurn,frame.forward+.17f*frame.right);
            }
            if(guide!=0)
            {
                TrackKnee(left,frame.forward-.4f*frame.right,guide);
                TrackKnee(right,frame.forward+.4f*frame.right,guide);
            }
        }

        // Arc the knee over the foot without changing flexion or either end
        // of the leg. Keep room between the knees for a two-handed pickup.
        static void TrackKnee(Transform boot,Vector3 forward,float weight)
        {
            var knee=boot.parent;
            var thigh=knee.parent;
            var upper=knee.position-thigh.position;
            var lower=boot.position-knee.position;
            float bend=Vector3.Angle(upper,lower);
            float start=weight>.5f ? 55 : 82;
            if(bend<=start) return;
            var axis=(upper+lower).normalized;
            var pole=Vector3.ProjectOnPlane(upper,axis);
            var guide=Vector3.ProjectOnPlane(forward,axis);
            float angle=Vector3.SignedAngle(pole,guide,axis);
            float turn=weight*Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,start+38,bend))*angle;
            var planted=boot.rotation;
            thigh.rotation=Quaternion.AngleAxis(turn,axis)*thigh.rotation;
            boot.rotation=planted;
        }

        // A few extension keys on each stride put a corner in the swing
        // and in the vertical path of the pelvis. Filter symmetrically in
        // source time once per clip. No phase delay, per-actor history or
        // changes to travel distance, contact keys or ankle orientation.
        static Offset[] Measure(int id,byte[] plants,AnimationClipPlayable track,PlayableGraph graph,
            Transform frame,Transform hips,Transform left,Transform right)
        {
            int end=plants.Length-1;
            bool loop=id!=6;
            var raw=new Offset[end+1];
            var result=new Offset[end+1];
            if(end<6) return result;
            for(int f=0;f<=end;f++)
            {
                track.SetTime(f/30.0);
                graph.Evaluate(0);
                raw[f].rise=hips.localPosition.y;
                raw[f].left=frame.InverseTransformPoint(left.position);
                raw[f].right=frame.InverseTransformPoint(right.position);
            }
            int At(int f)=>loop ? (f+end)%end : Mathf.Clamp(f,0,end);
            for(int f=0;f<=end;f++)
            {
                if(!loop && (f==0 || f==end)) continue;
                var a=raw[At(f-2)];
                var b=raw[At(f-1)];
                var c=raw[f];
                var d=raw[At(f+1)];
                var e=raw[At(f+2)];
                float smooth=(raw[At(f-3)].rise+6*(a.rise+e.rise)+15*(b.rise+d.rise)+
                    20*c.rise+raw[At(f+3)].rise)/64;
                result[f].rise=smooth-c.rise-(id is 6 or 9 ? 0 : .00005f);
                Vector3 Swing(int flag,Vector3 delta)
                {
                    // Side steps finish with a repeat of frame zero, whose
                    // contact bit can differ from the final release marker.
                    if((plants[At(f)]&flag)!=0) return Vector3.zero;
                    float free=((plants[At(f-1)]|plants[At(f+1)])&flag)!=0 ? 1f/3 :
                        ((plants[At(f-2)]|plants[At(f+2)])&flag)!=0 ? 2f/3 : 1;
                    delta.y=Mathf.Max(0,delta.y);
                    // The braking take lifts immediately after the last
                    // plant. Use the full arc from its first free key.
                    return delta*((loop ? free : 1)/16);
                }
                result[f].left=Swing(1,a.left+e.left+4*(b.left+d.left)-10*c.left);
                result[f].right=Swing(2,a.right+e.right+4*(b.right+d.right)-10*c.right);
            }
            return result;
        }
    }
}
