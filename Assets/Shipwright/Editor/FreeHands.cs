using UnityEditor;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Import the sculpted poses for every skinned crew member.
    sealed class FreeHands : AssetPostprocessor
    {
        public override uint GetVersion() => 15;

        void OnPostprocessModel(GameObject root)
        {
            const string path="Assets/Shipwright/Resources/Hands/";
            if(!assetPath.StartsWith(path,System.StringComparison.Ordinal) ||
                !assetPath.EndsWith(".fbx",System.StringComparison.Ordinal)) return;
            var body=root.GetComponentInChildren<SkinnedMeshRenderer>();
            if(!body) return; // Separate mallet and pail.
            SortMaterials(body.sharedMesh);
            bool rum=assetPath==path+"Player.fbx" || assetPath==path+"Physician.fbx";
            SculptedPoses(body,rum ? root.transform : null);
        }

        // FBX lists the first material encountered first. Read the map number
        // stored in the UV tile before normalizing it for the menu and deck.
        static void SortMaterials(Mesh mesh)
        {
            var uv=mesh.uv;
            var indices=new int[mesh.subMeshCount][];
            for(int part=0;part<mesh.subMeshCount;part++)
            {
                var triangles=mesh.GetTriangles(part);
                int slot=Mathf.FloorToInt(uv[triangles[0]].x);
                indices[slot]=triangles;
            }
            for(int i=0;i<uv.Length;i++) uv[i].x-=Mathf.Floor(uv[i].x);
            mesh.uv=uv;
            for(int i=0;i<indices.Length;i++)
            {
                if(indices[i]==null) throw new System.InvalidOperationException("Missing crew texture slot "+i);
                mesh.SetTriangles(indices[i],i,false);
            }
        }

        // These crews have sculpted knuckles and nails. Keep their FBX
        // poses on the same open / partial / closed clock as the other rigs.
        static void SculptedPoses(SkinnedMeshRenderer body,Transform bottleRig)
        {
            var mesh=body.sharedMesh;
            var source=Object.Instantiate(mesh);
            try
            {
                var delta=new Vector3[mesh.vertexCount];
                var normal=new Vector3[mesh.vertexCount];
                mesh.ClearBlendShapes();
                void Add(string pose,string channel,int weight)
                {
                    int index=source.GetBlendShapeIndex(pose);
                    if(index<0) throw new System.InvalidOperationException("Missing crew pose "+pose);
                    source.GetBlendShapeFrameVertices(index,0,delta,normal,null);
                    mesh.AddBlendShapeFrame(channel,weight,delta,normal,null);
                }
                if(source.GetBlendShapeIndex("Trigger")>=0)
                {
                    foreach(string grip in new[]{"Small","Trigger","Support","Cock","Paper","Rod","Port","Cradle"})
                        Add(grip,grip,100);
                }
                if(source.GetBlendShapeIndex("FreeHands")>=0) Add("FreeHands","FreeHands",100);
                foreach(string side in new[]{"L","R"})
                {
                    Add("Sleeve"+side,"Sleeve"+side,100);
                    Add("Shot"+side,"Shot"+side,100);
                    string channel="Rammer"+side;
                    Add("Spread"+side,channel,30);
                    Add("Curl"+side,channel,65);
                    Add(channel,channel,100);
                    // Handle tightens only the last part of the wrap. Keep
                    // the open and half-closed keys on a single timeline.
                    var tight=new Vector3[mesh.vertexCount];
                    var tightNormal=new Vector3[mesh.vertexCount];
                    source.GetBlendShapeFrameVertices(source.GetBlendShapeIndex("Handle"+side),0,tight,tightNormal,null);
                    for(int i=0;i<tight.Length;i++)
                    {
                        tight[i]-=delta[i];
                        tightNormal[i]-=normal[i];
                    }
                    mesh.AddBlendShapeFrame("Handle"+side,100,tight,tightNormal,null);
                    if(bottleRig && side=="R") BottleGrip(bottleRig,body,delta,normal,tight,tightNormal);
                }
                if(bottleRig) SlapGrip(bottleRig,body,delta,normal);
            }
            finally { Object.DestroyImmediate(source); }
        }

        // Extend the fingers together for broad contact. The thumb moves
        // back toward the wrist on SpreadL, while the four fingers extend.
        static void SlapGrip(Transform root,SkinnedMeshRenderer body,Vector3[] delta,Vector3[] normal)
        {
            var mesh=body.sharedMesh;
            int spread=mesh.GetBlendShapeIndex("RammerL");
            mesh.GetBlendShapeFrameVertices(spread,0,delta,normal,null);
            var local=root.worldToLocalMatrix*body.transform.localToWorldMatrix;
            var back=local.inverse;
            for(int i=0;i<delta.Length;i++)
            {
                if(delta[i]==Vector3.zero) continue;
                var motion=local.MultiplyVector(delta[i]);
                float thumb=Mathf.InverseLerp(0,.005f,motion.y);
                // Keep the relaxed spacing across the knuckles.
                motion.z*=.18f;
                delta[i]=Vector3.Lerp(back.MultiplyVector(motion),.16f*delta[i],thumb);
                normal[i]*=1-.84f*thumb;
            }
            mesh.AddBlendShapeFrame("SlapL",100,delta,normal,null);
        }

        // The four fingers are spaced 22 mm along the handle in the imported
        // rig. Derive a correction from the two existing wraps, in palm space.
        // The bottle flares from the narrow neck to a 40 mm shoulder radius.
        static void BottleGrip(Transform root,SkinnedMeshRenderer body,Vector3[] wrap,Vector3[] wrapNormals,
            Vector3[] tight,Vector3[] tightNormals)
        {
            var mesh=body.sharedMesh;
            var wrist=System.Array.Find(body.bones,b=>b.name=="HandR");
            var centre=root.InverseTransformPoint(wrist.position)+new Vector3(.056f,-.092f,.013f)*.88f;
            var local=Matrix4x4.Translate(-centre)*root.worldToLocalMatrix*body.transform.localToWorldMatrix;
            var back=local.inverse;
            var positions=mesh.vertices;
            var normals=mesh.normals;
            for(int i=0;i<tight.Length;i++)
            {
                if(tight[i]==Vector3.zero) continue;
                var p=local.MultiplyPoint3x4(positions[i]+wrap[i]);
                // Leave room for the wax rim and the twine under the ring finger.
                float release=p.z>.022f ? .40f : p.z<0 ? .19f : 0;
                if(p.z<-.022f)
                {
                    // Uncurl the little finger along a wider arc of the same
                    // length. Turn the nail and the skin normals with the pad.
                    var radial=new Vector3(p.x,p.y,0);
                    float arc=Mathf.Max(0,Mathf.Atan2(-p.y,-p.x));
                    var turn=Quaternion.AngleAxis(-arc*.34f*Mathf.Rad2Deg,Vector3.forward);
                    var offset=turn*(radial+radial.normalized*.017f)-radial;
                    var n=local.MultiplyVector(normals[i]+wrapNormals[i]);
                    tight[i]=back.MultiplyVector(offset)-tight[i]*.78f;
                    tightNormals[i]=back.MultiplyVector(turn*n-n)-tightNormals[i]*.78f;
                }
                else
                {
                    tight[i]*=-release;
                    tightNormals[i]*=-release;
                }
            }
            mesh.AddBlendShapeFrame("BottleR",100,tight,tightNormals,null);
        }
    }
}
