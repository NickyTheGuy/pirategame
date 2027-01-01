using System;
using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Prepare the inactive wardrobe once. A hoop follows one bone, a shirt
    // can follow several dozen. Each keeps its complete set of weights,
    // bind poses, shape channels and vertices without the unused matrices.
    internal sealed class GarmentBones : MonoBehaviour
    {
        readonly Dictionary<Mesh,Pattern> patterns=new();
        internal readonly DeckHair Hair=new();
        internal readonly DeckKit Kits=new();
        internal Transform Shelf {get;private set;}

        internal static GarmentBones Create()
        {
            var holder=new GameObject("Deck wardrobe").AddComponent<GarmentBones>();
            var shelf=new GameObject("Outfit patterns");
            shelf.SetActive(false);
            shelf.transform.SetParent(holder.transform,false);
            holder.Shelf=shelf.transform;
            return holder;
        }

        sealed class Pattern
        {
            internal readonly Mesh mesh;
            readonly int[] order;

            internal Pattern(Mesh source,string partName)
            {
                // Reassign just the four imported indices. SetBoneWeights
                // normalizes even an existing list and rounds some weights.
                // Leave meshes with extra influences completely untouched.
                var sizes=source.GetBonesPerVertex();
                for(int i=0;i<sizes.Length;i++)if(sizes[i]>4)return;
                var bind=source.bindposes;
                var weights=source.GetAllBoneWeights();
                if(bind.Length==0 || weights.Length==0)return;
                var map=new int[bind.Length];
                Array.Fill(map,-1);
                for(int i=0;i<weights.Length;i++)map[weights[i].boneIndex]=0;
                int count=0;
                for(int i=0;i<map.Length;i++)if(map[i]>=0)map[i]=count++;
                if(count==0 || count==bind.Length)return;

                order=new int[count];
                var poses=new Matrix4x4[count];
                for(int i=0;i<map.Length;i++)
                {
                    int j=map[i];
                    if(j<0)continue;
                    order[j]=i;
                    poses[j]=bind[i];
                }

                var copy=source.boneWeights;
                for(int i=0;i<copy.Length;i++)
                {
                    ref var w=ref copy[i];
                    w.boneIndex0=w.weight0==0 ? 0 : map[w.boneIndex0];
                    w.boneIndex1=w.weight1==0 ? 0 : map[w.boneIndex1];
                    w.boneIndex2=w.weight2==0 ? 0 : map[w.boneIndex2];
                    w.boneIndex3=w.weight3==0 ? 0 : map[w.boneIndex3];
                }
                mesh=UnityEngine.Object.Instantiate(source);
                mesh.name=source.name;
                mesh.bindposes=poses;
                KneePatch.Fit(mesh,copy,partName);
                mesh.boneWeights=copy;
                PG.CrewBases1710.GarmentLift.Anchor(mesh,source,partName);
            }

            internal void Fit(SkinnedMeshRenderer part)
            {
                if(!mesh)return;
                var bones=part.bones;
                var used=new Transform[order.Length];
                for(int i=0;i<used.Length;i++)used[i]=bones[order[i]];
                part.sharedMesh=mesh;
                part.bones=used;
            }
        }

        internal void Prepare(GameObject source,SkinnedMeshRenderer uniform=null)
        {
            SkinnedMeshRenderer oak=null,belt=null,box=null,fuse=null,line=null;
            foreach(var part in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                // The body is the lookup skeleton for the hands and weapons.
                // The issued uniform switches between independently bound meshes.
                if(part.name=="Body" || part==uniform)continue;
                var mesh=part.sharedMesh;
                if(!mesh || !mesh.isReadable || mesh.GetBlendShapeIndex("FemaleFit")<0)continue;
                if(!patterns.TryGetValue(mesh,out var pattern))patterns.Add(mesh,pattern=new Pattern(mesh,part.name));
                pattern.Fit(part);
                if(part.name=="Oak-Mallet") oak=part;
                if(part.name=="Broad-Belt") belt=part;
                if(part.name=="Powder-Box") box=part;
                if(part.name=="Fuse-Line") fuse=part;
                if(part.name=="Coiled-Line") line=part;
            }
            if(uniform || !belt || !VoyageMotion.Available) return;
            if(oak) HangTool(source.transform,oak,belt,false);
            if(line && line.sharedMesh.vertexCount==3604)HangTool(source.transform,line,belt,false,true);
            if(box && fuse && box.sharedMesh.vertexCount==1619 && fuse.sharedMesh.vertexCount==1966)
            {
                HangTool(source.transform,box,belt,true);
                HangTool(source.transform,fuse,belt,true);
            }
        }

        // Keep the maul and its three leather loops rigid. The imported
        // thigh bend and its sweeping corrective otherwise drive the
        // head through the working arm and leave the handle in the air.
        // This edits a copy on the inactive deck template only.
        void HangTool(Transform frame,SkinnedMeshRenderer tool,SkinnedMeshRenderer belt,bool powder,bool coil=false)
        {
            var source=tool.sharedMesh;
            var strap=belt.sharedMesh;
            var joints=belt.bones;
            if(!source.isReadable || !strap.isReadable || source.bindposeCount!=1 ||
                joints.Length!=1 || joints[0].name!="Hips" || tool.bones[0].name!=(powder ? "RightHipBend2" : "RightHipBend1")) return;
            var deck=frame.worldToLocalMatrix*tool.transform.localToWorldMatrix;
            var back=deck.inverse;
            var waist=frame.worldToLocalMatrix*belt.transform.localToWorldMatrix;
            var points=source.vertices;
            var normals=source.normals;
            var tangents=source.tangents;
            // 02U handle centre at the knot. Let the head hang behind
            // the breeches and leave the pistol clear on the right.
            var turn=Quaternion.Euler(4,0,0)*Quaternion.Euler(0,108,0);
            var pivot=new Vector3(.230f,1.027f,.1824f);
            var knot=new Vector3(.149f,1.004f,-.243f);
            var bend=back.rotation*turn*deck.rotation;
            bool rear=powder || coil;
            var scale=Vector3.one;
            if(coil)
            {
                // The loose coil is fastened flat against the back of the sash.
                // Keep the turn of the hip from driving the lower loop into
                // the knee. Flatten the winding enough to lie on the deck.
                float units=100*PirateModel.BodyScale;
                pivot=new Vector3(.177f,-.165f,.825f)/units;
                knot=new Vector3(.078f,.175f,.845f)/units;
                bend=Quaternion.AngleAxis(-10f,Vector3.right)*Quaternion.AngleAxis(6f,Vector3.up)*Quaternion.AngleAxis(162f,Vector3.forward);
                scale=new Vector3(.9f,.49f,.84f);
            }
            else if(powder)
            {
                // The gunner reaches through the forward pouch to work the
                // rammer. Hang it and the fuse on the rear crossbelt loop.
                // Coordinates are metres in the 02U mesh axes at crew scale.
                float units=100*PirateModel.BodyScale;
                pivot=new Vector3(.205f,-.098f,.950f)/units;
                knot=new Vector3(.130f,.128f,.963f)/units;
                bend=Quaternion.AngleAxis(161,Vector3.forward);
            }
            for(int i=0;i<points.Length;i++)
            {
                points[i]=rear ? knot+bend*Vector3.Scale(points[i]-pivot,scale) :
                    back.MultiplyPoint3x4(knot+turn*(deck.MultiplyPoint3x4(points[i])-pivot));
                if(coil)
                {
                    var n=normals[i];
                    normals[i]=new Vector3(n.x/scale.x,n.y/scale.y,n.z/scale.z).normalized;
                }
                normals[i]=bend*normals[i];
                var t=tangents[i];
                var direction=bend*(coil ? Vector3.Scale((Vector3)t,scale).normalized : (Vector3)t);
                tangents[i]=new Vector4(direction.x,direction.y,direction.z,t.w);
            }
            var copy=Instantiate(source);
            copy.name=source.name;
            copy.ClearBlendShapes();
            copy.vertices=points;
            copy.normals=normals;
            copy.tangents=tangents;
            copy.bindposes=new[]{strap.bindposes[0]*waist.inverse*deck};
            copy.RecalculateBounds();

            // Sample the belt itself once. All vertices inherit the same
            // displacement at each hip stop and for the second body fit.
            var leather=strap.vertices;
            var anchor=rear ? deck.MultiplyPoint3x4(knot) : new Vector3(.069f,1.001f,-.202f);
            int pin=0;
            float best=float.PositiveInfinity;
            for(int i=0;i<leather.Length;i++)
            {
                float d=(waist.MultiplyPoint3x4(leather[i])-anchor).sqrMagnitude;
                if(d<best){best=d;pin=i;}
            }
            for(int i=0;i<source.blendShapeCount;i++)
            {
                string channel=source.GetBlendShapeName(i);
                if(coil && channel=="FemaleFit")
                {
                    // Seat the loop on the wider sash, graduating the depth
                    // toward the free end where the coil meets the deck.
                    float mm=100000f*PirateModel.BodyScale;
                    var rest=copy.vertices;
                    for(int j=0;j<rest.Length;j++)
                    {
                        var p=rest[j]*mm;
                        float depth=Mathf.Lerp(3f,11f-.45f*(p.y-176f),Mathf.InverseLerp(158f,167f,p.y));
                        points[j]=new Vector3(10f,depth*Mathf.InverseLerp(770f,820f,p.z),0)/mm;
                    }
                    copy.AddBlendShapeFrame(channel,100,points,null,null);
                    continue;
                }
                // The rear loop moves with the pelvis, clear of the thigh.
                int stop=rear && channel!="FemaleFit" ? -1 : strap.GetBlendShapeIndex(channel);
                var offset=Vector3.zero;
                if(stop>=0)
                {
                    strap.GetBlendShapeFrameVertices(stop,0,leather,null,null);
                    offset=back.MultiplyVector(waist.MultiplyVector(leather[pin]));
                }
                Array.Fill(points,offset);
                copy.AddBlendShapeFrame(channel,100,points,null,null);
            }
            tools.Add(copy);
            tool.bones=joints;
            tool.sharedMesh=copy;
        }
        readonly List<Mesh> tools=new();

        void OnDestroy()
        {
            Hair.Close();
            Kits.Close();
            foreach(var mesh in tools)if(mesh)Destroy(mesh);
            foreach(var pattern in patterns.Values)if(pattern.mesh)Destroy(pattern.mesh);
        }
    }
}
