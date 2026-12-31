using System;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        // The Player.fbx crop owns its mesh and dies with its hands. Its two cuffs
        // have three uniformly weighted wrist rings, unlike the sculpted gun grips.
        // Give each ring a single deformation transform about the shared wrist
        // pivot. The palm, all finger keys, sleeves and action markers stay intact.
        CameraWrist cameraL,cameraR;

        void BindCameraWrists(Mesh mesh,Transform[] bones,BoneWeight[] weights)
        {
            int n=bones.Length;
            var bind=mesh.bindposes;
            Array.Resize(ref bones,n+6);
            Array.Resize(ref bind,n+6);
            cameraL=new CameraWrist(handL.bone,rollL.bone,n,bones,bind,weights);
            cameraR=new CameraWrist(handR.bone,rollR.bone,n+3,bones,bind,weights);
            mesh.bindposes=bind;
            mesh.boneWeights=weights;
            body.bones=bones;
        }

        void PoseCameraWrists()
        {
            cameraL.Apply();
            cameraR.Apply();
        }

        sealed class CameraWrist
        {
            readonly Transform palm,roll;
            readonly Transform[] rings=new Transform[3];
            readonly float[] curl=new float[3];

            internal CameraWrist(Transform palm,Transform roll,int first,Transform[] bones,
                Matrix4x4[] bind,BoneWeight[] weights)
            {
                this.palm=palm;
                this.roll=roll;
                int a=Array.IndexOf(bones,palm), b=Array.IndexOf(bones,roll);
                // Roll and Hand have identical bind axes on both sides of Player.
                for(int i=0;i<3;i++)
                {
                    var ring=new GameObject(palm.name+" wrist "+(i+1)).transform;
                    ring.SetParent(palm,false);
                    bones[first+i]=rings[i]=ring;
                    bind[first+i]=bind[a];
                }
                for(int i=0;i<weights.Length;i++)
                {
                    var w=weights[i];
                    if(w.weight1<=0 || w.weight2>0) continue;
                    float fraction;
                    if(w.boneIndex0==a && w.boneIndex1==b) fraction=w.weight0;
                    else if(w.boneIndex0==b && w.boneIndex1==a) fraction=w.weight1;
                    else continue;
                    // Imported hand weights are .19, .61, .91. Read the actual
                    // values so a different vertex precision gives the same fit.
                    int k=fraction<.4f ? 0 : fraction<.76f ? 1 : 2;
                    curl[k]=fraction;
                    weights[i]=new BoneWeight { boneIndex0=first+k,weight0=1 };
                }
                Apply();
            }

            internal void Apply()
            {
                var turn=Quaternion.Inverse(palm.rotation)*roll.rotation;
                for(int i=0;i<3;i++)
                    rings[i].localRotation=Quaternion.Slerp(turn,Quaternion.identity,curl[i]);
            }
        }
    }
}
