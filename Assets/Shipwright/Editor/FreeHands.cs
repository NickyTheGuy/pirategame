using UnityEditor;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Import the sculpted poses for every skinned crew member.
    sealed class FreeHands : AssetPostprocessor
    {
        public override uint GetVersion() => 21;

        void OnPostprocessModel(GameObject root)
        {
            const string path="Assets/Shipwright/Resources/Hands/";
            if(!assetPath.StartsWith(path,System.StringComparison.Ordinal) ||
                !assetPath.EndsWith(".fbx",System.StringComparison.Ordinal)) return;
            var body=root.GetComponentInChildren<SkinnedMeshRenderer>();
            if(!body) return; // Separate mallet and pail.
            SortMaterials(body.sharedMesh);
            if(!assetPath.StartsWith(path+"British") && assetPath!=path+"Captain.fbx")
                MarkTrialCloth(body);
            bool rum=assetPath==path+"Player.fbx" || assetPath==path+"Physician.fbx";
            SculptedPoses(body,rum ? root.transform : null);
        }

        // The original five pirates have clothes sewn into a single mesh.
        // Mark only their existing fabric in the bind pose, before any animation.
        static void MarkTrialCloth(SkinnedMeshRenderer body)
        {
            var mesh=body.sharedMesh;
            var weights=mesh.boneWeights;
            var bones=body.bones;
            var uv=mesh.uv;
            var mask=new Vector4[mesh.vertexCount];
            bool gunner=mesh.subMeshCount==3;
            foreach(int part in gunner ? new[]{0} : new[]{0,2})
            {
                foreach(int v in mesh.GetTriangles(part))
                {
                    var bone=bones[weights[v].boneIndex0].name;
                    int tile=(int)(uv[v].x*4)+4*(int)((1-uv[v].y)*4);
                    if(tile==14) continue;
                    if(bone is "ShinL" or "ShinR" or "ShoeL" or "ShoeR") mask[v].w=1;
                    else if(bone is "LegL" or "LegR" || part==0 && tile==12 && bone=="Hips") mask[v].z=1;
                    else if(bone=="Brim" || bone=="Neck" &&
                        (part==2 && tile is 4 or 5 or 7 or 13 || part==0 && tile==11)) mask[v].x=1;
                    else if(bone is "Chest" or "ArmL" or "ArmR" or "ForeR" or "ForeL" or "Drape" or
                        "Hips" or "HemL" or "HemR" or "VentL" or "VentR")
                    {
                        if(part==2 && tile is not (8 or 9 or 10 or 11) ||
                           part==0 && (tile==10 || gunner && tile is 2 or 3 or 6 or 7)) mask[v].y=1;
                    }
                }
            }
            mesh.SetUVs(3,mask);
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

        const int Thumb=4,ThumbNail=5,PalmSurface=6;

        // The FBX has separate tubes and nail plates. Join coincident vertices
        // across UV seams, then identify each part by its open-hand position.
        // Each digit and its nail must share one set of pivots.
        static int[] Digits(Mesh mesh,int hand,Matrix4x4 local,Vector3[] points,Vector3[] spread)
        {
            var weld=new System.Collections.Generic.Dictionary<Vector3,int>();
            var parent=new int[points.Length];
            // Include the fixed rings under each knuckle. Only the open
            // hand's moving vertices contribute to the bounds below.
            var weights=mesh.boneWeights;
            int Find(int i)
            {
                while(i!=parent[i]) i=parent[i]=parent[parent[i]];
                return i;
            }
            for(int i=0;i<points.Length;i++)
            {
                if(weights[i].boneIndex0!=hand) { parent[i]=-1; continue; }
                var p=points[i]+spread[i];
                if(!weld.TryGetValue(p,out int id)) weld[p]=id=i;
                parent[i]=id;
            }
            var tri=mesh.GetTriangles(1);
            for(int t=0;t<tri.Length;t+=3)
                for(int j=0;j<3;j++)
                {
                    int a=tri[t+j],b=tri[t+(j+1)%3];
                    if(parent[a]>=0 && parent[b]>=0)
                        parent[Find(a)]=Find(b);
                }
            var bounds=new System.Collections.Generic.Dictionary<int,Bounds>();
            for(int i=0;i<points.Length;i++)
            {
                if(parent[i]<0 || spread[i]==Vector3.zero) continue;
                int id=Find(i);
                var p=local.MultiplyPoint3x4(points[i]+spread[i]);
                if(!bounds.TryGetValue(id,out var box)) box=new Bounds(p,Vector3.zero);
                box.Encapsulate(p);
                bounds[id]=box;
            }
            var digit=new int[points.Length];
            for(int i=0;i<points.Length;i++)
            {
                if(parent[i]<0) { digit[i]=-1; continue; }
                if(!bounds.TryGetValue(Find(i),out var box)) { digit[i]=PalmSurface; continue; }
                var p=box.center;
                // Thumb and thumbnail sit near the wrist. The four spread
                // fingers are roughly 30 mm apart, centred on z = 13 mm.
                digit[i]=p.y>-65 ? (p.z>85 ? ThumbNail : Thumb) : Mathf.Clamp(Mathf.RoundToInt((p.z-13)/30+1.5f),0,3);
            }
            return digit;
        }

        // Work in the original hand's millimetres from JackalGunner.hand.
        // Start from SpreadL for all three keys, so the fingertips keep their
        // length as the ring and little fingers uncurl later than the index.
        static void SlapGrip(Transform root,SkinnedMeshRenderer body,Vector3[] delta,Vector3[] normal)
        {
            var mesh=body.sharedMesh;
            var bones=body.bones;
            int hand=System.Array.FindIndex(bones,b=>b.name=="HandL");
            var centre=root.InverseTransformPoint(bones[hand].position);
            var local=Matrix4x4.Scale(Vector3.one*(1000/.88f))*Matrix4x4.Translate(-centre)*
                root.worldToLocalMatrix*body.transform.localToWorldMatrix;
            var back=local.inverse;
            var points=mesh.vertices;
            var normals=mesh.normals;
            int spread=mesh.GetBlendShapeIndex("RammerL");
            mesh.GetBlendShapeFrameVertices(spread,0,delta,normal,null);
            var digit=Digits(mesh,hand,local,points,delta);
            float[] knuckles={68,75,78,74};
            float[] length={.80f,.96f,1.035f,.94f};
            // The grip hides the first four rings under the palm and gives
            // them a single texture row. Continue the skin over the exposed
            // knuckles on the open hand, using the same 1536 px atlas.
            var uv=mesh.uv;
            for(int i=0;i<digit.Length;i++)
            {
                int f=digit[i];
                if(f<0 || f>=Thumb) continue;
                var p=local.MultiplyPoint3x4(points[i]+delta[i]);
                float depth=-p.y;
                if(Mathf.Abs(uv[i].y*1536-893)<.5f)
                    uv[i].y+=Mathf.Clamp((knuckles[f]+2-depth)*6.5f,-12,174)/1536;
                // Use the back of the hand's coordinates at the join.
                var skin=new Vector2((404-.51f*depth+316*(p.z-13)/52)/1024,1-(209+6.74f*depth)/1536);
                uv[i]=Vector2.Lerp(uv[i],skin,Smooth(-5,4,p.x)*(1-Smooth(80,100,depth)));
            }
            mesh.uv=uv;

            void Key(float weight,float curl,float fan,float thumb)
            {
                mesh.GetBlendShapeFrameVertices(spread,0,delta,normal,null);
                for(int i=0;i<digit.Length;i++)
                {
                    int f=digit[i];
                    if(f<0) continue;
                    if(f==Thumb || f==ThumbNail)
                    {
                        delta[i]*=thumb;
                        normal[i]*=thumb;
                        if(f==ThumbNail) delta[i]+=back.MultiplyVector(new Vector3(.55f,.15f,-1.34f));
                        continue;
                    }
                    var p=local.MultiplyPoint3x4(points[i]+delta[i]);
                    var n=local.MultiplyVector(normals[i]+normal[i]);
                    // Both surfaces share the same light across the knuckles.
                    var ridge=new Vector3(1,-.38f,(p.z-13)/85).normalized;
                    float join=Smooth(52,73,-p.y)*(1-Smooth(83,102,-p.y))*Smooth(-6,3,p.x);
                    n=Vector3.Lerp(n.normalized,ridge,join);
                    if(f==PalmSurface)
                    {
                        if(join>0) normal[i]=back.MultiplyVector(n).normalized-normals[i];
                        continue;
                    }
                    float d=knuckles[f],reach=104*length[f],offset=f-1.5f;
                    float distance=-p.y-d;
                    float Centre(float along) => 13+offset*(25+10*along/104);
                    // Round off the broad grip pads where they emerge from
                    // the palm. Keep clearance even at the narrowest spread.
                    float taper=Smooth(-28,-2,distance)*(1-.7f*Smooth(9,45,distance));
                    float axis=Centre(Mathf.Max(0,distance));
                    p.z-=.145f*taper*(p.z-axis);
                    p.x-=.125f*taper*(p.x+6);
                    float inset=Smooth(-20,-6,distance)*(1-Smooth(-6,26,distance));
                    p.x-=(3+2*Mathf.Abs(offset))*inset;
                    if(Mathf.Abs(offset)>1) p.z-=inset*(offset*.94f+.135f*(p.z-axis));
                    if(f==3)
                    {
                        // Draw the base of the index inside the web of the thumb.
                        p.z-=.34f*Mathf.Max(0,p.z-47)*(1-Smooth(-6,16,distance));
                        p.x-=4.8f*Smooth(44,50,p.z)*Smooth(-6,1,p.x)*(1-Smooth(-5,13,distance));
                    }
                    void Flex(float part,float x,float swing,float bend)
                    {
                        float along=part*reach;
                        var joint=new Vector3(x,-d-along,Centre(along));
                        float w=Smooth(-14,14,distance-along);
                        var turn=Quaternion.AngleAxis(w*bend,Vector3.back)*Quaternion.AngleAxis(w*swing,Vector3.left);
                        p=joint+turn*(p-joint);
                        n=turn*n;
                    }
                    int lag=3-f;
                    Flex(.74f,-6,0,curl*(7+2*lag));
                    Flex(.44f,-4,0,curl*(12+3*lag));
                    Flex(0,-6,fan*offset,curl*(8+3*lag)+.6f);
                    delta[i]=back.MultiplyPoint3x4(p)-points[i];
                    normal[i]=back.MultiplyVector(n).normalized-normals[i];
                }
                mesh.AddBlendShapeFrame("SlapL",weight,delta,normal,null);
            }
            Key(35,1,-.9f,.35f);
            Key(72,.5f,0,.47f);
            Key(100,.04f,-1.9f,.35f);
        }

        static float Smooth(float a,float b,float x) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));

        // In palm space the bottle axis is +Z. Support the heel of the
        // hand where the glass flares out under the little finger, then
        // ease the two upper pads over the twine and wax rim. The finger
        // on the wide side already follows its own unwound arc.
        static Vector3 BottlePad(Vector3 p)
        {
            var radial=new Vector3(p.x,p.y,0);
            float heel=Smooth(-.021f,-.040f,p.z);
            float low=(.0012f+.014f*heel)*Mathf.Lerp(1,Smooth(-.024f,0,p.y),heel);
            float high=Mathf.Lerp(.0021f,.0017f,Smooth(.014f,.024f,p.z));
            float lift=Mathf.Lerp(low,high,Smooth(-.006f,.004f,p.z));
            return radial.normalized*(lift*(1-Smooth(.050f,.088f,radial.magnitude)));
        }

        // The four fingers are spaced 22 mm along the handle in the imported
        // rig. Derive a correction from the two existing wraps, in palm space.
        // The bottle flares from the narrow neck to a 40 mm shoulder radius.
        static void BottleGrip(Transform root,SkinnedMeshRenderer body,Vector3[] wrap,Vector3[] wrapNormals,
            Vector3[] tight,Vector3[] tightNormals)
        {
            var mesh=body.sharedMesh;
            var bones=body.bones;
            int hand=System.Array.FindIndex(bones,b=>b.name=="HandR");
            var wrist=bones[hand];
            var weights=mesh.boneWeights;
            var centre=root.InverseTransformPoint(wrist.position)+new Vector3(.056f,-.092f,.013f)*.88f;
            var local=Matrix4x4.Translate(-centre)*root.worldToLocalMatrix*body.transform.localToWorldMatrix;
            var back=local.inverse;
            var positions=mesh.vertices;
            var normals=mesh.normals;
            for(int i=0;i<tight.Length;i++)
            {
                bool palm=weights[i].boneIndex0==hand;
                if(!palm && tight[i]==Vector3.zero) continue;
                var close=tight[i]*.78f;
                var closeNormal=tightNormals[i]*.78f;
                var p=local.MultiplyPoint3x4(positions[i]+wrap[i]);
                // Leave room for the wax rim and the twine under the ring finger.
                float release=p.z>.022f ? .40f : p.z<0 ? .19f : 0;
                if(p.z<-.022f && tight[i]!=Vector3.zero)
                {
                    // Uncurl the little finger along a wider arc of the same
                    // length. Turn the nail and the skin normals with the pad.
                    var radial=new Vector3(p.x,p.y,0);
                    float arc=Mathf.Max(0,Mathf.Atan2(-p.y,-p.x));
                    var turn=Quaternion.AngleAxis(-arc*.34f*Mathf.Rad2Deg,Vector3.forward);
                    var offset=turn*(radial+radial.normalized*.017f)-radial;
                    var n=local.MultiplyVector(normals[i]+wrapNormals[i]);
                    tight[i]=back.MultiplyVector(offset)-close;
                    tightNormals[i]=back.MultiplyVector(turn*n-n)-closeNormal;
                }
                else
                {
                    tight[i]*=-release;
                    tightNormals[i]*=-release;
                }
                // Fit at the resting squeeze. Keep the live tightening
                // through the pour and rotate the skin normals with the pad.
                if(!palm) continue;
                p+=local.MultiplyVector(close+tight[i]);
                var pad=BottlePad(p);
                if(pad==Vector3.zero) continue;
                tight[i]+=back.MultiplyVector(pad);
                Vector3 Tangent(Vector3 axis) => axis+
                    (BottlePad(p+axis*.0005f)-BottlePad(p-axis*.0005f))*1000;
                var x=Tangent(Vector3.right);
                var y=Tangent(Vector3.up);
                var z=Tangent(Vector3.forward);
                var before=local.MultiplyVector(normals[i]+wrapNormals[i]+closeNormal+tightNormals[i]);
                var after=Vector3.Cross(y,z)*before.x+Vector3.Cross(z,x)*before.y+Vector3.Cross(x,y)*before.z;
                tightNormals[i]+=back.MultiplyVector(after.normalized*before.magnitude-before);
            }
            mesh.AddBlendShapeFrame("BottleR",100,tight,tightNormals,null);
        }
    }
}
