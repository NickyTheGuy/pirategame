using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        ArmContour contour;

        // Reuse the same cut and bones across actions, including held poses.
        internal void FitArmContours(bool active)
        {
            if(!active)
            {
                contour?.Restore();
                return;
            }
            if(contour==null) contour=new ArmContour(clothes.Surface);
            contour.Apply(clothes.Revision,HeldTool==Item.Compass);
        }

        void OnDisable() => contour?.Restore();
        void OnDestroy() => contour?.Release();

        // Approximate the Blender volume pass with ordinary GPU skinning. The original
        // shoulder, forearm, hand and every attachment keep their animation. Only the
        // visible skin can use these extra leaf transforms. No per-frame mesh writes.
        sealed class ArmContour
        {
            const int Steps=8;
            // Upper end needs its own twist. Wrist starts at the real forearm.
            const int PerSide=Steps+(Steps-1);
            readonly SkinnedMeshRenderer body;
            readonly Transform[] original,extended;
            readonly Side left,right;
            readonly float[] shapes;
            int revision=-1;
            bool applied;

            sealed class Side
            {
                readonly int upper,fore,hand,start;
                internal int WristIndex=>hand;
                readonly Transform elbow,wrist;
                readonly Transform[] bones;
                readonly Quaternion wristBind;
                readonly Vector3 shaft,shoulder,along;

                internal Side(string name,Transform[] bones,Matrix4x4[] bind,int start)
                {
                    this.bones=bones;
                    this.start=start;
                    int Find(string suffix) => System.Array.FindIndex(bones,b=>b && b.name==name+suffix);
                    upper=Find("UpperArm");
                    fore=Find("LowerArm");
                    hand=Find("Hand");
                    elbow=bones[fore];
                    wrist=bones[hand];

                    // Read bind matrices, not a pose that may already be in mid-reload.
                    // These directions and ratios are independent of the FBX scale.
                    shoulder=bind[upper].inverse.MultiplyPoint3x4(Vector3.zero);
                    var axis=bind[fore].inverse.MultiplyPoint3x4(Vector3.zero)-shoulder;
                    along=axis/axis.sqrMagnitude;
                    shaft=bind[fore].MultiplyVector(axis).normalized;
                    wristBind=(bind[fore]*bind[hand].inverse).rotation;
                    for(int i=0;i<PerSide;i++)
                    {
                        var t=new GameObject(name+(i<Steps ? "ElbowBend" : "WristBend")+i).transform;
                        t.SetParent(i<Steps ? elbow : wrist,false);
                        bones[start+i]=t;
                    }
                }

                internal void Extend(Matrix4x4[] bind,BoneWeight[] weights,Vector3[] vertices)
                {
                    for(int i=0;i<PerSide;i++) bind[start+i]=bind[i<Steps ? fore : hand];
                    for(int i=0;i<weights.Length;i++)
                    {
                        var w=weights[i];
                        // Exclude the shoulder, digits and every other multi-joint seam.
                        if(w.weight2>0) continue;
                        int a=w.boneIndex0,b=w.boneIndex1;
                        if((a==upper && (w.weight1==0 || b==fore)) || (a==fore && b==upper && w.weight1>0))
                        {
                            // Feather underneath the rolled sleeve, from 296 to 373 mm
                            // off centre in the 02U rest pose. Full volume at 376 mm.
                            float u=Vector3.Dot(vertices[i]-shoulder,along);
                            float mask=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.385f,.701f,u));
                            if(mask>0)
                                weights[i]=Blend(a==fore ? w.weight0 : w.weight1,start,fore,mask,upper);
                        }
                        else if(w.weight1>0 && ((a==fore && b==hand) || (a==hand && b==fore)))
                        {
                            float t=a==hand ? w.weight0 : w.weight1;
                            // Last forearm ring. Stop before any knuckle or thumb weights.
                            if(t<.8f) weights[i]=Blend(t,start+Steps-1,hand,1,fore,true);
                        }
                    }
                }

                // The two nearest quaternion samples are almost co-oriented. Linear
                // interpolation of their transforms preserves the original smooth
                // weight gradients without averaging opposing rotation matrices.
                static BoneWeight Blend(float t,int first,int end,float mask,int source,bool wrist=false)
                {
                    float p=t*Steps;
                    int index=Mathf.Min((int)p,Steps-1);
                    int a=wrist && index==0 ? source : first+index;
                    int b=index+1==Steps ? end : first+index+1;
                    float y=mask*(p-index), x=mask-y, z=1-mask;
                    if(y>x) { (a,b)=(b,a); (x,y)=(y,x); }
                    if(z>y) { (b,source)=(source,b); (y,z)=(z,y); }
                    if(y>x) { (a,b)=(b,a); (x,y)=(y,x); }
                    return new BoneWeight {
                        boneIndex0=a,weight0=x,boneIndex1=b,weight1=y,boneIndex2=source,weight2=z
                    };
                }

                internal void Pose()
                {
                    // Transport the forearm's axial roll onto the humerus by shortest
                    // swing. An anatomical bend never approaches 180 degrees even
                    // when the original upper/lower roll difference passes through it.
                    var toShoulder=Quaternion.Inverse(elbow.localRotation)*elbow.localPosition;
                    var swing=Quaternion.FromToRotation(shaft,toShoulder);
                    for(int i=0;i<Steps;i++)
                        bones[start+i].localRotation=Quaternion.Lerp(swing,Quaternion.identity,i/(float)Steps);
                    var foreInHand=Quaternion.Inverse(wrist.localRotation)*wristBind;
                    for(int i=1;i<Steps;i++)
                        bones[start+Steps+i-1].localRotation=Quaternion.Lerp(foreInHand,Quaternion.identity,i/(float)Steps);
                }
            }

            // CrewWardrobe shares immutable body cuts between sailors, but owns
            // private cuts for the player. Keep the same sharing for corrected skins.
            sealed class Cut
            {
                internal Mesh original,skin;
                internal int users;
            }
            static readonly Dictionary<Mesh,Cut> cuts=new();
            Cut cut;

            internal ArmContour(SkinnedMeshRenderer body)
            {
                this.body=body;
                original=body.bones;
                extended=new Transform[original.Length+2*PerSide];
                original.CopyTo(extended,0);
                var mesh=body.sharedMesh;
                shapes=new float[mesh.blendShapeCount];
                var bind=mesh.bindposes;
                left=new Side("Left",extended,bind,original.Length);
                right=new Side("Right",extended,bind,original.Length+PerSide);
            }

            void Acquire(Mesh source)
            {
                Release();
                if(!cuts.TryGetValue(source,out cut))
                {
                    var bind=source.bindposes;
                    System.Array.Resize(ref bind,extended.Length);
                    var weights=source.boneWeights;
                    var vertices=source.vertices;
                    left.Extend(bind,weights,vertices);
                    right.Extend(bind,weights,vertices);
                    var mesh=Object.Instantiate(source);
                    mesh.name="Crew skin with arm contours";
                    mesh.bindposes=bind;
                    mesh.boneWeights=weights;
                    mesh.AddBlendShapeFrame("Compass palm",100,CompassPad(vertices,bind[right.WristIndex]),null,null);
                    cut=new Cut { original=source,skin=mesh };
                    cuts.Add(source,cut);
                }
                cut.users++;
            }

            void Switch(Mesh mesh,Transform[] bones)
            {
                var bounds=body.localBounds;
                for(int i=0;i<shapes.Length;i++) shapes[i]=body.GetBlendShapeWeight(i);
                body.bones=bones;
                body.sharedMesh=mesh;
                for(int i=0;i<shapes.Length;i++) body.SetBlendShapeWeight(i,shapes[i]);
                body.localBounds=bounds;
            }

            internal void Apply(int outfit,bool compass)
            {
                var current=body.sharedMesh;
                if(cut==null || (current!=cut.skin && current!=cut.original))
                {
                    Acquire(current);
                    revision=outfit;
                }
                // The player's cut can change triangles in place on outfit changes.
                if(revision!=outfit)
                {
                    cut.skin.SetTriangles(cut.original.triangles,0,false);
                    revision=outfit;
                }
                left.Pose();
                right.Pose();
                if(current!=cut.skin) Switch(cut.skin,extended);
                // Cuts are shared. Only the wearer holding the compass uses the pad.
                int pad=cut.skin.blendShapeCount-1;
                float weight=compass ? 100 : 0;
                if(body.GetBlendShapeWeight(pad)!=weight) body.SetBlendShapeWeight(pad,weight);
                applied=true;
            }

            internal void Restore()
            {
                if(!applied || !body) return;
                if(body.sharedMesh==cut.skin) Switch(cut.original,original);
                else body.bones=original; // Wardrobe already installed a different cut.
                for(int i=original.Length;i<extended.Length;i++)
                    if(extended[i]) extended[i].localRotation=Quaternion.identity;
                applied=false;
            }

            internal void Release()
            {
                Restore();
                if(cut==null) return;
                if(--cut.users==0)
                {
                    cuts.Remove(cut.original);
                    Object.Destroy(cut.skin);
                }
                cut=null;
            }
        }
    }
}
