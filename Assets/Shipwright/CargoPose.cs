using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        // A private mesh for the camera. Retain the actual sleeves, hands and
        // finger weights and leave the remote sailor's shared skin untouched.
        internal Mesh CarrySleeves()
        {
            var mesh=Object.Instantiate(body.sharedMesh);
            mesh.name="Cargo sleeves";
            var bones=body.bones;
            var weights=mesh.boneWeights;
            var arms=System.Array.ConvertAll(bones,b=>b.name is "ArmL" or "ArmR" or
                "ForeL" or "ForeR" or "RollL" or "RollR" or "HandL" or "HandR");
            bool Keep(int i) => arms[weights[i].boneIndex0];
            var indices=new List<int>();
            for(int sub=0;sub<mesh.subMeshCount;sub++)
            {
                indices.Clear();
                var triangles=mesh.GetTriangles(sub);
                for(int j=0;j<triangles.Length;j+=3)
                {
                    if(!Keep(triangles[j]) || !Keep(triangles[j+1]) || !Keep(triangles[j+2])) continue;
                    indices.Add(triangles[j]);
                    indices.Add(triangles[j+1]);
                    indices.Add(triangles[j+2]);
                }
                mesh.SetTriangles(indices,sub,false);
            }
            mesh.UploadMeshData(true);
            body.sharedMesh=mesh;
            return mesh;
        }

        // Carry at waist level by both side handles. Apply after the walking
        // pose so the elbows track the load while the lower body keeps striding.
        internal void LiftCargo(Transform load,bool small)
        {
            var yaw=Root.rotation;
            load.SetPositionAndRotation(Root.position+yaw*new Vector3(0,(small ? .886f : .739f)-Lowered,
                small ? .395f : .448f),yaw*Quaternion.Euler(0,180,0));
            // Hook under the lower arc of the brass ring or the middle of
            // the rope. Both run fore and aft, with the thumbs forward.
            var centre=load.position+yaw*Vector3.up*(small ? .078f : .269f);
            var side=yaw*Vector3.right*(small ? .255f : .402f);
            FreeArm(true);
            FreeArm(false);
            if(freeHands>=0) body.SetBlendShapeWeight(freeHands,100);
            Shape(1,100,1);
            Shape(-1,100,1);
            Reach(armL.bone,foreL.bone,handL,1,centre+side,yaw*Quaternion.Euler(-9,0,-9),1);
            Reach(armR.bone,foreR.bone,handR,-1,centre-side,yaw*Quaternion.Euler(-9,0,9),1);
            Sleeves();
        }
    }
}
