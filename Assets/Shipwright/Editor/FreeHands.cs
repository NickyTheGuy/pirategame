using UnityEditor;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // CrewModels.py binds the digits to the wrist. Bake the changing finger
    // silhouettes on import so the original portraits and idle poses survive.
    sealed class FreeHands : AssetPostprocessor
    {
        public override uint GetVersion() => 3;

        void OnPostprocessModel(GameObject root)
        {
            const string path="Assets/Shipwright/Resources/Hands/";
            bool prop=assetPath==path+"Gunner.fbx" || assetPath==path+"BritishGunner.fbx" ||
                assetPath==path+"Physician.fbx" || assetPath==path+"BritishShipwright.fbx";
            if(!prop && assetPath!=path+"Sailor.fbx" && assetPath!=path+"Shipwright.fbx" &&
                assetPath!=path+"BritishRifleman.fbx" && assetPath!=path+"Captain.fbx") return;
            var body=root.GetComponentInChildren<SkinnedMeshRenderer>();
            var bones=body.bones;
            int left=System.Array.FindIndex(bones,b=>b.name=="HandL");
            int right=System.Array.FindIndex(bones,b=>b.name=="HandR");
            var mesh=body.sharedMesh;
            var weights=mesh.boneWeights;
            var uv=mesh.uv;
            var skin=uv[System.Array.FindIndex(weights,w=>w.boneIndex0==right)];
            var vertices=mesh.vertices;
            if(prop)
            {
                var delta=new Vector3[vertices.Length];
                var centre=body.transform.InverseTransformPoint(bones[left].position);
                for(int i=0;i<vertices.Length;i++)
                    if(weights[i].boneIndex0==left && uv[i]!=skin) delta[i]=centre-vertices[i];
                mesh.AddBlendShapeFrame("FreeHands",100,delta,null,null);
            }

            var normals=mesh.normals;
            void Bake(int hand,string shape)
            {
                // Wrist coordinates in metres, +X into the grip and +Z along
                // the shaft. Work in this frame on either side of the FBX.
                var wrist=root.transform.InverseTransformPoint(bones[hand].position);
                var local=Matrix4x4.Scale(new Vector3(-Mathf.Sign(wrist.x),1,1))*
                    Matrix4x4.Translate(-wrist)*root.transform.worldToLocalMatrix*body.transform.localToWorldMatrix;
                var toMesh=local.inverse;
                var rest=Rings(0);
                var slots=new int[vertices.Length];
                var count=new int[rest.Length];
                for(int i=0;i<vertices.Length;i++)
                {
                    slots[i]=-2;
                    if(weights[i].boneIndex0!=hand || uv[i]!=skin) continue;
                    slots[i]=-1; // palm
                    var p=local.MultiplyPoint3x4(vertices[i]);
                    for(int j=0;j<rest.Length;j++)
                    {
                        var d=p-rest[j].centre;
                        if(Mathf.Abs(d.magnitude-rest[j].radius)>.0001f ||
                            Mathf.Abs(Vector3.Dot(d,rest[j].axis))>.0001f) continue;
                        slots[i]=j;
                        count[j]++;
                        break;
                    }
                }
                if(System.Array.Exists(count,n=>n<7))
                    context.LogImportError($"{shape} finger rings changed on {assetPath}: {string.Join(",",count)}");

                // Three poses keep the fingertips outside the shaft as the
                // knuckles flex, instead of cutting straight through it.
                foreach(int key in new[]{30,65,100})
                {
                    var target=Rings(key);
                    var delta=new Vector3[vertices.Length];
                    var normalDelta=new Vector3[vertices.Length];
                    for(int i=0;i<vertices.Length;i++)
                    {
                        int j=slots[i];
                        if(j==-2) continue;
                        var p=local.MultiplyPoint3x4(vertices[i]);
                        var q=p;
                        if(j>=0)
                        {
                            var turn=Quaternion.FromToRotation(rest[j].axis,target[j].axis);
                            q=target[j].centre+turn*(p-rest[j].centre);
                            var n=turn*local.MultiplyVector(normals[i]);
                            normalDelta[i]=toMesh.MultiplyVector(n).normalized-normals[i];
                        }
                        // Flatten the palm pad against the 48 mm shaft. The
                        // standing mesh is scaled to 93% in PirateModel.
                        var radial=new Vector3(q.x-.056f,q.y+.092f,0);
                        if(radial.magnitude<.025f) q+=radial.normalized*(.025f-radial.magnitude);
                        delta[i]=toMesh.MultiplyVector(q-p);
                    }
                    mesh.AddBlendShapeFrame(shape,key,delta,normalDelta,null);
                }
            }
            Bake(left,"RammerL");
            Bake(right,"RammerR");
        }

        // Each digit is a sweep. Match its original ring planes rather than
        // relying on vertex order, which Unity changes during FBX import.
        struct Ring { internal Vector3 centre,axis; internal float radius; }
        static Ring[] Rings(int key)
        {
            var rings=new Ring[18];
            int next=0;
            void Add(Vector3 a,Vector3 b,Vector3 c,float r)
                => rings[next++]=new Ring { centre=b,axis=(c-a).normalized,radius=r };
            for(int finger=0;finger<4;finger++)
            {
                float z=.013f+(finger-1.5f)*.024f;
                float fan=(finger-1.5f)*.008f;
                var a=new Vector3(0,-.056f,z);
                var b=new Vector3(0,-.103f,z);
                var c=new Vector3(.028f,-.130f,z);
                var d=new Vector3(.049f,-.118f,z);
                if(key==30)
                {
                    b=new(-.012f,-.104f,z+fan*.4f);
                    c=new(-.019f,-.140f,z+fan*.8f);
                    d=new(-.013f,-.168f+.004f*Mathf.Abs(finger-1.6f),z+fan);
                }
                if(key==65)
                {
                    b=new(.001f,-.105f,z);
                    c=new(.016f,-.14f,z+.3f*fan);
                    d=new(.047f,-.149f,z+.5f*fan);
                }
                if(key==100)
                {
                    b=new(.012f,-.107f,z);
                    c=new(.046f,-.134f,z);
                    d=new(.085f,-.115f+.002f*finger,z);
                }
                Add(a,a,b,.016f); Add(a,b,c,.016f); Add(b,c,d,.013f); Add(c,d,d,.007f);
            }
            // Seat the rotating thumb base inside the palm even at full spread.
            var baseJoint=new Vector3(0,-.032f,key==0 ? .055f : .042f);
            Vector3 tip=key switch {
                30=>new(.057f,-.022f,.113f),
                65=>new(.079f,-.042f,.079f),
                100=>new(.093f,-.072f,.036f),
                _=>new(.055f,-.082f,.054f)
            };
            Add(baseJoint,baseJoint,tip,.023f);
            Add(baseJoint,tip,tip,.016f);
            return rings;
        }
    }
}
