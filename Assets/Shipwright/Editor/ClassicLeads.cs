using UnityEditor;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Before the ordinary normals pass. Work in deck metres, on the
    // imported rig alone. The FBX, sockets and shot meshes stay intact.
    sealed class ClassicLeads : AssetPostprocessor
    {
        public override uint GetVersion()=>4;
        public override int GetPostprocessOrder()=>-10;

        void OnPostprocessModel(GameObject root)
        {
            int tier=assetPath switch {
                "Assets/Resources/RedJackal.fbx"=>0,
                "Assets/Shipwright/Resources/Patrol/Patrol.fbx"=>1,
                "Assets/Shipwright/Resources/Patrol/Heavy.fbx"=>2,
                "Assets/Shipwright/Resources/Patrol/Brigantine.fbx"=>3,
                _=>-1
            };
            if(tier<0) return;
            string rig=tier==0 ? "Standing rig" : "Bowsprit | heel, gammoning, cap";
            foreach(var part in root.GetComponentsInChildren<MeshFilter>())
            {
                if(part.name!=rig) continue;
                var mesh=part.sharedMesh;
                int matched=0;
                var frame=root.transform.worldToLocalMatrix*part.transform.localToWorldMatrix;
                float bow=Mathf.Sign(frame.MultiplyPoint3x4(mesh.bounds.center).z);
                float side=1;
                if(tier==0)
                {
                    bow=-Mathf.Sign(root.transform.Find("Socket_Helm").localPosition.z);
                    side=Mathf.Sign(root.transform.Find("Socket_Starboard aft").localPosition.x);
                }
                frame=Matrix4x4.Scale(new Vector3(side,1,bow))*frame;
                var local=frame.inverse;
                var vertices=mesh.vertices;
                var source=new Vector3[vertices.Length];
                for(int i=0;i<source.Length;i++) source[i]=frame.MultiplyPoint3x4(vertices[i]);

                // The two stays originally met in the middle of the spar.
                // Use opposing cheeks, or the Brigantine's existing paired
                // suspension loops under the spritsail yard.
                if(tier==0)
                {
                    Lead(new(1.48443f,1.073f,6.197f),new(0,2.958f,12.998f),
                        new(1.48443f,1.073f,6.197f),new(.079f,2.958f,12.998f),.028f,.04f);
                    Lead(new(.133f,-.702f,8.385f),new(0,2.958f,12.98f),
                        new(.133f,-.702f,8.385f),new(.054f,2.826f,12.842f),.034f,.04f);
                    // Hang the lift on the port side, clear of gaff and canvas.
                    Lead(new(0,14.31f,0),new(0,3.482f,-10.68f),
                        new(-.07f,14.31f,0),new(-.031f,3.482f,-10.68f),.031f,.04f,.357f);
                }
                else
                {
                    // Forefoot, old collar, new collar, old rail seat, new
                    // rail seat, outer collar. Same stations as the moorings.
                    (Vector3 foot,Vector3 cap,Vector3 inner,Vector3 rail,Vector3 eye,Vector3 outer) p=tier switch {
                        1=>(new(.1775f,-1.1831f,10.1414f),new(0,3.6043f,14.0789f),new(.088f,3.372f,13.525f),
                            new(1.8681f,1.3907f,7.208f),new(1.24f,1.405f,8.71f),new(0,3.8239f,14.6032f)),
                        2=>(new(.1738f,-1.3316f,12.5924f),new(0,4.2122f,17.5104f),new(.088f,3.927f,16.848f),
                            new(2.3775f,1.4201f,9.4f),new(1.83f,1.405f,10.6f),new(0,4.4819f,18.137f)),
                        _=>(new(.107f,-1.242f,14.932f),new(0,4.8738f,20.5372f),new(.55f,4.021f,19.821f),
                            new(2.6918f,1.3058f,10.691f),new(1.822f,1.54f,12.6f),new(0,5.1998f,21.2343f))
                    };
                    Lead(p.foot,p.cap,p.foot,p.inner,.051f,.033f);
                    Lead(p.rail,p.outer,p.eye,p.outer+Vector3.right*.115f,.036f,.083f);
                }
                int expected=tier==0 ? 40 : 32;
                if(matched!=expected)
                {
                    Debug.LogWarning($"Check {assetPath} rig. Only {matched}/{expected} end and intermediate rings matched. Kept original leads.",root);
                    return;
                }
                mesh.vertices=vertices;
                mesh.RecalculateBounds();

                void Lead(Vector3 a,Vector3 b,Vector3 from,Vector3 to,float radius,float slack,float sweep=0)
                {
                    // Imported corners can split at every flat face. Locate
                    // each original ring by its plane AND radius, so even
                    // at a common end we only move the intended strand.
                    for(int hand=1;hand>=-1;hand-=2)
                    {
                        var flip=new Vector3(hand,1,1);
                        var old=new Vector3[8];
                        var next=new Vector3[8];
                        for(int r=0;r<8;r++)
                        {
                            float u=r/7f;
                            float bend=Mathf.Sin(Mathf.PI*u);
                            old[r]=Vector3.Scale(flip,Vector3.Lerp(a,b,u))-Vector3.up*(slack*bend);
                            next[r]=Vector3.Scale(flip,Vector3.Lerp(from,to,u))-
                                (Vector3.up*slack+Vector3.right*sweep)*bend;
                        }
                        for(int r=0;r<8;r++)
                        {
                            int i0=Mathf.Max(0,r-1),i1=Mathf.Min(7,r+1);
                            Vector3 axis=(old[i1]-old[i0]).normalized;
                            var turn=Quaternion.FromToRotation(axis,next[i1]-next[i0]);
                            int hits=0;
                            for(int i=0;i<source.Length;i++)
                            {
                                var d=source[i]-old[r];
                                if(Mathf.Abs(Vector3.Dot(axis,d))>.00016f ||
                                    Mathf.Abs(d.sqrMagnitude-radius*radius)>.00001f) continue;
                                hits++;
                                vertices[i]=local.MultiplyPoint3x4(next[r]+turn*d);
                            }
                            if(hits>=6) matched++;
                        }
                        if(sweep>0) break;
                    }
                }
                return;
            }
            Debug.LogWarning($"Check {assetPath} rig. Missing {rig}.",root);
        }
    }
}
