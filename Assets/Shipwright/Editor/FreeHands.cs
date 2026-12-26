using UnityEditor;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Import the sculpted poses for every skinned crew member.
    sealed class FreeHands : AssetPostprocessor
    {
        public override uint GetVersion() => 13;

        void OnPostprocessModel(GameObject root)
        {
            const string path="Assets/Shipwright/Resources/Hands/";
            if(!assetPath.StartsWith(path,System.StringComparison.Ordinal) ||
                !assetPath.EndsWith(".fbx",System.StringComparison.Ordinal)) return;
            var body=root.GetComponentInChildren<SkinnedMeshRenderer>();
            if(!body) return; // Separate mallet and pail.
            SortMaterials(body.sharedMesh);
            SculptedPoses(body.sharedMesh);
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
        static void SculptedPoses(Mesh mesh)
        {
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
                }
            }
            finally { Object.DestroyImmediate(source); }
        }
    }
}
