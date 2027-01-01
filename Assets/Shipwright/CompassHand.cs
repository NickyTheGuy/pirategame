using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        internal static readonly Vector3 CompassForearm=new Vector3(.68f,-.18f,-.71f).normalized;
        static Mesh compassPalm;
        internal static Mesh CompassPalm => compassPalm ? compassPalm : compassPalm=BakePalm();

        // The camera grip is rigid. Pose the same hand as the deck player once,
        // then keep only the right hand and wrist in the dial's local frame.
        static Mesh BakePalm()
        {
            var skin=Template.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r=>r.name=="Body");
            var bones=skin.bones;
            var forearm=Instantiate(bones.First(b=>b.name=="RightLowerArm"));
            forearm.name="RightLowerArm";
            var joints=forearm.GetComponentsInChildren<Transform>(true).ToDictionary(b=>b.name);
            var wrist=joints["RightHand"];
            var pose=HandShape.Compass;
            forearm.localScale=Vector3.one*(100*PirateModel.BodyScale);
            forearm.rotation=pose.turn*Quaternion.Inverse(wrist.localRotation);
            forearm.rotation=Quaternion.FromToRotation(-forearm.up,CompassForearm)*forearm.rotation;
            forearm.position+=pose.wrist-wrist.position;
            wrist.rotation=pose.turn;
            new PlayerHand(joints,"Right").Close(new HandHold{shape=pose},false);

            var body=skin.sharedMesh;
            var weights=body.boneWeights;
            var points=body.vertices;
            var normals=body.normals;
            var uv=body.uv;
            var bind=body.bindposes;
            var included=new bool[bones.Length];
            for(int i=0;i<bones.Length;i++)
            {
                if(!joints.TryGetValue(bones[i].name,out var joint))continue;
                included[i]=true;
                bind[i]=joint.localToWorldMatrix*bind[i];
            }
            var positions=new List<Vector3>();
            var directions=new List<Vector3>();
            var coords=new List<Vector2>();
            var colours=new List<Color>();
            var remap=new int[points.Length];
            for(int i=0;i<points.Length;i++)
            {
                var w=weights[i];
                if(!included[w.boneIndex0])continue;
                Vector3 p=default,n=default;
                void Add(int index,float weight)
                {
                    if(weight<=0 || !included[index])return;
                    p+=weight*bind[index].MultiplyPoint3x4(points[i]);
                    n+=weight*bind[index].MultiplyVector(normals[i]);
                }
                Add(w.boneIndex0,w.weight0);
                Add(w.boneIndex1,w.weight1);
                Add(w.boneIndex2,w.weight2);
                Add(w.boneIndex3,w.weight3);
                if(Vector3.Dot(p-pose.wrist,CompassForearm)>.075f)continue;
                positions.Add(p);
                directions.Add(n.normalized);
                coords.Add(uv[i]);
                // Use the portrait UVs and skin texture directly in Flintlock.
                colours.Add(new Color(1,1,1,.13f));
                remap[i]=positions.Count;
            }
            var faces=new List<int>();
            var triangles=body.triangles;
            for(int i=0;i<triangles.Length;i+=3)
            {
                int a=remap[triangles[i]],b=remap[triangles[i+1]],c=remap[triangles[i+2]];
                if(a==0 || b==0 || c==0)continue;
                faces.Add(a-1);
                faces.Add(b-1);
                faces.Add(c-1);
            }
            Destroy(forearm.gameObject);
            var palm=new Mesh{name="Compass hand"};
            palm.SetVertices(positions);
            palm.SetNormals(directions);
            palm.SetUVs(0,coords);
            palm.SetColors(colours);
            palm.SetTriangles(faces,0);
            palm.UploadMeshData(true);
            return palm;
        }
    }
}
