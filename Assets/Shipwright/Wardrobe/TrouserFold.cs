using System;
using System.Collections.Generic;
using UnityEngine;

namespace PG.CrewBases1710
{
    // The upper panels need extra give across the seat when both knees
    // approach the waist. Solve two folds once on the inactive 02U template.
    // Runtime animation only interpolates the resulting blend shapes.
    internal static class TrouserFold
    {
        internal const string Open="OpenSeat", Forward="FoldSeat";
        const float Unit=100000f; // millimetres in the source mesh axes

        static float Ease(float a,float b,float value)=>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,value));

        const string PressLeft="PressCalfL", PressRight="PressCalfR";

        // Compare the same bind axis on the thigh and shin. A shin twist
        // by itself must not push in the cloth. Cache the two pairs once.
        internal readonly struct Compression
        {
            readonly Transform thigh,shin;
            readonly Vector3 upper,lower;
            internal Compression(Transform[] bones,Matrix4x4[] bind,int leg)
            {
                thigh=bones[leg];shin=bones[leg+1];
                upper=bind[leg].MultiplyVector(Vector3.forward).normalized;
                lower=bind[leg+1].MultiplyVector(Vector3.forward).normalized;
            }
            internal float Alignment()=>Vector3.Dot(thigh.rotation*upper,shin.rotation*lower);
        }

        // As the crew member settles onto one knee, let the folded leg
        // gather fabric before the calf reaches the back of the thigh.
        // A straight opposite knee or a raised thigh fades out this lead.
        static float Press(float knee,float otherKnee,float down,float otherDown)
        {
            float support=otherDown+Mathf.Min(0,down)-.4f*Mathf.Max(0,otherKnee);
            float lead=Mathf.InverseLerp(-.22f,-.82f,knee);
            float contact=Mathf.InverseLerp(-.65f,-.82f,knee);
            return Mathf.Lerp(contact,lead*lead,Ease(.92f,.98f,support));
        }

        internal static Compression[] Calves(SkinnedMeshRenderer part,int first)
        {
            var mesh=part.sharedMesh;
            if(mesh.GetBlendShapeIndex(PressLeft)!=first+2 || mesh.GetBlendShapeIndex(PressRight)!=first+3)return null;
            var bones=part.bones;
            var bind=mesh.bindposes;
            return new[]{new Compression(bones,bind,2),new Compression(bones,bind,7)};
        }

        internal static void Pose(SkinnedMeshRenderer part,int first,GarmentLift left,GarmentLift right,Compression[] calves)
        {
            if(!part || !part.enabled)return;
            float amount=100*Ease(.20f,-.34f,Mathf.Max(left.Down,right.Down));
            float forward=Ease(.25f,.80f,.5f*(left.Front+right.Front));
            Set(first,amount*(1-forward));
            Set(first+1,amount*forward);
            // Only a tightly folded knee touches the upper leg. The open
            // seat already draws some of the cloth away from the calf.
            if(calves!=null)
            {
                float depth=100-.18f*amount;
                float l=calves[0].Alignment(),r=calves[1].Alignment();
                Set(first+2,depth*Press(l,r,left.Down,right.Down));
                Set(first+3,depth*Press(r,l,right.Down,left.Down));
            }
            void Set(int i,float value)
            {
                if(Mathf.Abs(part.GetBlendShapeWeight(i)-value)>.0001f)part.SetBlendShapeWeight(i,value);
            }
        }

        // The two hips and three intermediate rotations use the compact
        // Striped-Slops palette. Y points aft and Z up in the imported mesh.
        static Matrix4x4[] HipPose(float angle,Vector3 axis)
        {
            var palette=new Matrix4x4[18];
            Array.Fill(palette,Matrix4x4.identity);
            for(int side=0;side<2;side++)
            {
                float sign=side==0 ? -1 : 1;
                var hip=new Vector3(95*sign,0,912);
                var swing=new Vector3(axis.x,-sign*axis.y,-sign*axis.z).normalized;
                int thigh=2+side*5;
                for(int j=0;j<4;j++)
                {
                    var r=Quaternion.AngleAxis(angle*.25f*(j+1),swing);
                    palette[j==3 ? thigh : 12+side*3+j]=Matrix4x4.TRS(hip-r*hip,r,Vector3.one);
                }
                palette[thigh+2]=palette[thigh];
            }
            return palette;
        }

        internal static void Add(Mesh mesh,Vector3[] source,int[] index,BoneWeight[] weights)
        {
            if(mesh.bindposeCount!=18)return;
            // UV splits share a single solution. Fix the waist and the
            // knee repair, leaving a soft transition at both edges.
            var weld=new Dictionary<Vector3,int>();
            var map=new int[source.Length];
            var used=new List<int>();
            Array.Fill(map,-1);
            for(int i=0;i<source.Length;i++)
            {
                var p=source[i];
                if(p.z*Unit<=636)continue;
                if(!weld.TryGetValue(p,out int id))
                {
                    weld.Add(p,id=used.Count);
                    used.Add(i);
                }
                map[i]=id;
            }
            var edges=new List<(int a,int b,float rest,float gain)>();
            var seen=new HashSet<(int,int)>();
            int count=used.Count;
            var amount=new float[count];
            var total=new float[count];
            for(int i=0;i<count;i++)
            {
                float z=source[used[i]].z*Unit;
                amount[i]=Ease(680,756,z)*Ease(1080,1030,z);
            }
            for(int i=0;i<index.Length;i+=3)
            for(int j=0;j<3;j++)
            {
                int a=map[index[i+j]],b=map[index[i+(j+1)%3]];
                if(a<0 || b<0 || a==b || !seen.Add(a<b ? (a,b) : (b,a)))continue;
                float rest=(source[used[a]]-source[used[b]]).magnitude*Unit;
                if(rest<.01f)continue;
                float gain=1/Mathf.Max(4,rest);
                edges.Add((a,b,rest,gain));
                total[a]+=gain;
                total[b]+=gain;
            }

            var basePose=new Vector3[count];
            var trial=new Vector3[count];
            var force=new Vector3[count];
            var inverse=new Matrix4x4[count];
            var delta=new Vector3[source.Length];
            Bake(Open,HipPose(137,new Vector3(-.73f,.65f,-.23f)));
            Bake(Forward,HipPose(114,new Vector3(-.74f,.67f,.08f)));

            // The calf presses a broad hollow into the back of the thigh.
            // Taper towards the rolled cuff, side seams and seat. The front
            // leather and thread stay completely outside these two shapes.
            for(int side=0;side<2;side++)
            {
                for(int i=0;i<source.Length;i++)
                {
                    var p=source[i]*Unit;
                    float f=Ease(-50,83,p.y)*Ease(524,659,p.z)*Ease(932,796,p.z)*Ease(7,52,side==0 ? -p.x : p.x);
                    delta[i]=new Vector3(0,-68*f/Unit,0);
                }
                mesh.AddBlendShapeFrame(side==0 ? PressLeft : PressRight,100,delta,null,null);
            }

            void Bake(string shape,Matrix4x4[] palette)
            {
                for(int i=0;i<count;i++)
                {
                    var w=weights[used[i]];
                    Matrix4x4 skin=default;
                    for(int j=0;j<16;j++)
                        skin[j]=palette[w.boneIndex0][j]*w.weight0+palette[w.boneIndex1][j]*w.weight1+
                                palette[w.boneIndex2][j]*w.weight2+palette[w.boneIndex3][j]*w.weight3;
                    inverse[i]=skin.inverse;
                    trial[i]=basePose[i]=skin.MultiplyPoint3x4(source[used[i]]*Unit);
                }
                // Cloth compresses into a fold more readily than it stretches.
                // Relax overly long edges while retaining clearance for seams.
                for(int pass=0;pass<78;pass++)
                {
                    Array.Clear(force,0,count);
                    foreach(var (a,b,rest,gain) in edges)
                    {
                        var line=trial[b]-trial[a];
                        float ratio=rest/Mathf.Max(.01f,line.magnitude);
                        var pull=line*(gain*(1-Mathf.Clamp(1,.55f*ratio,1.05f*ratio)));
                        force[a]+=pull;
                        force[b]-=pull;
                    }
                    for(int i=0;i<count;i++)
                    {
                        float f=amount[i];
                        if(f==0 || total[i]==0)continue;
                        var shift=trial[i]-basePose[i];
                        shift+=f*(force[i]*(.85f/total[i])-.005f*shift);
                        trial[i]=basePose[i]+shift*(.99f+.01f*f);
                    }
                }
                for(int i=0;i<count;i++)
                {
                    force[i]=Vector3.ClampMagnitude(inverse[i].MultiplyVector(trial[i]-basePose[i]),50)*(amount[i]/Unit);
                    // Carry the front rise under the sash when both thighs
                    // lift. Fade into the side seams and leave the cap fixed.
                    var p=source[used[i]]*Unit;
                    float rise=Ease(834,1014,p.z)*Ease(1125,1030,p.z)*Ease(-12,-111,p.y)*Ease(152,75,Mathf.Abs(p.x));
                    force[i]+=new Vector3(0,-12,42)*(rise/Unit);
                }
                for(int i=0;i<map.Length;i++)
                    delta[i]=map[i]>=0 ? force[map[i]] : Vector3.zero;
                mesh.AddBlendShapeFrame(shape,100,delta,null,null);
            }
        }
    }
}
