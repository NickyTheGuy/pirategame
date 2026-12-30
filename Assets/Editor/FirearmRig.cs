using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// The project FBXs batch stationary and moving pieces into Body. Separate
// complete connected surfaces at import, leaving the source art untouched.
sealed class FirearmRig : AssetPostprocessor
{
    public override uint GetVersion() => 18;

    // Turn a cupped cap and two retaining bands on the existing rammer.
    // Add the rings at import so the detail follows the rod in one draw.
    static void Ferrule(Mesh rod, Transform body, Quaternion basis, float scale)
    {
        var points=new List<Vector3>(rod.vertices);
        var colors=new List<Color>(rod.colors);
        var uv=new List<Vector2>(rod.uv);
        var indices=new List<int>(rod.triangles);
        var toLocal=body.InverseTransformVector(Quaternion.Inverse(basis)*Vector3.forward*scale);
        var right=body.InverseTransformVector(Quaternion.Inverse(basis)*Vector3.right*scale);
        var up=body.InverseTransformVector(Quaternion.Inverse(basis)*Vector3.up*scale);
        var b=new Bounds(points[indices[0]],Vector3.zero);
        foreach(int i in indices) b.Encapsulate(points[i]);
        var direction=toLocal.normalized;
        float length=0;
        foreach(int i in indices) length=Mathf.Max(length,Vector3.Dot(points[i]-b.center,direction));
        var end=b.center+direction*length;
        if(uv.Count==0) uv.AddRange(new Vector2[points.Count]);
        const int sides=20;
        Color brass=new(.76f,.43f,.127f,1), edge=new(.95f,.72f,.31f,1), groove=new(.108f,.062f,.034f,1);
        void Ring(float z,float r,Color tint,bool connect=true)
        {
            int start=points.Count;
            for(int i=0;i<sides;i++)
            {
                float a=i*(2*Mathf.PI/sides);
                points.Add(end+.001f*(toLocal*z+r*(right*Mathf.Cos(a)+up*Mathf.Sin(a))));
                colors.Add(tint);
                uv.Add(Vector2.zero);
                if(!connect) continue;
                int k=start+i, n=start+(i+1)%sides;
                indices.Add(k-sides); indices.Add(n-sides); indices.Add(k);
                indices.Add(k); indices.Add(n-sides); indices.Add(n);
            }
        }
        Ring(-31,4.6f,groove,false);
        Ring(-30,6.05f,brass);
        Ring(-29,6.1f,edge);
        Ring(-28.5f,5.65f,groove);
        Ring(-27,5.65f,groove);
        Ring(-26.5f,6.1f,edge);
        Ring(-25,6.05f,brass);
        Ring(-24,4.6f,groove);
        Ring(-5.4f,5.7f,groove,false);
        Ring(-4.6f,7.05f,brass);
        Ring(-3.8f,7.2f,edge);
        Ring(-2.8f,7.2f,groove);
        Ring(-1.9f,7.2f,brass);
        Ring(1.7f,7.2f,brass);
        Ring(2.6f,6.45f,edge);
        Ring(2.6f,5.4f,brass);
        Ring(.8f,3.2f,groove);
        Ring(.5f,0,groove);
        rod.SetVertices(points);
        rod.SetColors(colors);
        rod.SetUVs(0,uv);
        rod.SetTriangles(indices,0);
        rod.RecalculateNormals();
    }

    static float Ramp(float from,float to,float x) =>
        Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,x));

    // The pistol is scaled about the trigger. Seat the life-sized thumb
    // along the smaller stock, following its curve under the lock.
    // Work in the study's millimetres. The smooth falloffs keep the pad
    // continuous with the web and leave the articulated trigger free.
    static Vector3 PistolThumb(Vector3 p,Vector4 skin)
    {
        float pad=Ramp(8,46,p.y)*Ramp(66,29,p.z)*Ramp(43,22,p.x)*
            Ramp(-76,-24,p.z)*Ramp(.14f,.01f,skin.x);
        if(pad==0) return Vector3.zero;
        float tip=Ramp(-9,-32,p.x);
        float arch=Ramp(-29,1,p.x)*Ramp(46,10,p.x);
        // The thumb folds above the palm. Its UV seam distinguishes the
        // two facing surfaces where they nearly meet at the knuckle.
        float web=Ramp(.673f,.711f,skin.w)*Ramp(40,50,p.y)*Ramp(71,58,p.y)*Ramp(44,31,p.x);
        return pad*new Vector3(8*tip-4*Ramp(0,24,p.x),-4-10.5f*arch+.65f*web,6-tip);
    }

    // The lower fingers follow the pommel as the pistol grip flares.
    // Cup the tip of the index against the moving face inside the guard.
    static Vector3 PistolPads(Vector3 p,Vector4 skin)
    {
        float x=p.x,y=p.y,z=p.z;
        float heel=Ramp(23,-26,y)*Ramp(-89,-53,y)*Ramp(55,24,z)*Ramp(-51,-20,z)*Ramp(52,27,Mathf.Abs(x));
        float crest=Ramp(32,8,Mathf.Abs(x))*Ramp(-28,0,z);
        float tip=Ramp(.16f,.7f,skin.x)*Ramp(18,6,Mathf.Abs(x));
        var fit=PistolThumb(p,skin)+new Vector3(.19f*x*heel,-1.8f*heel+(7.4f-.32f*(y-7))*tip,
            (1+6.7f*crest)*heel-(2.83f+4.52f*Ramp(79,101,z))*tip);

        // The folded pads share a sloping contact plane. Draw each toward
        // its own centre along that plane, tapering into the knuckle web.
        // The ring finger also closes around the narrower waist of the grip.
        var at=p+fit;
        float web=Ramp(.42f,.54f,skin.w);
        float u=skin.z-.008f*web;
        float ring=Ramp(.164f,.205f,u),middle=Ramp(.339f,.377f,u);
        float h=at.y+.63f*at.z,centre=-39+29*ring+27*middle;
        float pressure=.215f*(centre-h)*Ramp(.685f,.515f,skin.w)*Ramp(.563f,.501f,u)*Ramp(-.02f,.02f,u);
        pressure*=Mathf.Lerp(Ramp(-44,-35,h),1,ring)*Mathf.Lerp(1,Ramp(23,13,h),middle);
        float curl=4.1f*ring*(1-middle)*Ramp(.49f,.37f,skin.w)*Ramp(37,8,Mathf.Abs(at.x));
        return fit+new Vector3(-.032f*at.x*curl,pressure+.63f*curl,(.63f-.11f*web)*pressure-curl);
    }

    // Fit the ready key to the common naval lock, trigger bow and fore-end
    // in millimetres. Each digit has its own strip in the study's hand UVs.
    static Vector3 MusketPads(Vector3 p,Vector4 skin)
    {
        float x=p.x,y=p.y,z=p.z;
        float Separate(float seam,float centre,float width=15) =>
            (Ramp(seam-.017f,seam+.017f,skin.z)-.5f)*Ramp(width,6,Mathf.Abs(z-centre))*Ramp(.68f,.54f,skin.w);
        if(z>180)
        {
            // Cup the underside of the rod without closing the fingertips
            // through it. Keep the centres of the pads on the fore-end.
            var radius=new Vector3(x,y-24,0);
            float r=radius.magnitude;
            float fingers=Separate(.185f,368)+1.22f*Separate(.362f,394)+Separate(.538f,421);
            return radius*(3.93f*Ramp(61,25,r)/Mathf.Max(12,r))+Vector3.forward*(5*fingers);
        }
        // Seat the index inside the guard, with the middle finger below
        // the rear spur and the base of the thumb clear of the lock plate.
        float stock=Ramp(-81,-31,z)*Ramp(60,29,z)*Ramp(50,21,Mathf.Abs(x))*Ramp(47,24,Mathf.Abs(y));
        float plate=Ramp(3,22,x)*Ramp(56,32,x)*Ramp(47,25,y)*Ramp(-22,-3,y)*Ramp(1,23,z)*Ramp(83,51,z);
        float finger=skin.x*Ramp(55,82,z);
        float tip=Ramp(86,108,z);
        float spur=Ramp(18,4,Mathf.Abs(x))*Ramp(-4,10,z)*Ramp(28,14,z)*Ramp(-5,-20,y)*Ramp(-57,-33,y);
        return new Vector3(.14f*x*stock+4*plate,.099f*y*stock+(6.5f+1.5f*tip)*finger-7*spur,
            -(6.53f+3.3f*tip)*finger+1.9f*spur+5*Separate(.36f,7,23));
    }

    // Smooth the turn from the palm into the standing wrist. Work in the
    // original grip frame in mm, before the three loading keys are applied.
    static class SupportWrist
    {
        sealed class Loop
        {
            internal readonly List<int> adjacent=new();
            internal readonly List<(int b,int c,Vector3 normal)> faces=new();
            internal float weight;
        }

        internal static Vector3[] Ease(Vector3[] rest,int[] triangles)
        {
            var vertices=new Dictionary<Vector3Int,int>();
            var seams=new int[rest.Length];
            var loops=new Loop[rest.Length];
            var order=new List<int>();
            var centre=new Vector3(-58,-12,350);
            for(int i=0;i<rest.Length;i++)
            {
                seams[i]=i;
                if(rest[i].z<180) continue;
                var key=Vector3Int.RoundToInt(rest[i]*100);
                if(vertices.TryGetValue(key,out int index))
                {
                    seams[i]=index;
                    continue;
                }
                vertices.Add(key,i);
                float t=Mathf.InverseLerp(66,42,Vector3.Distance(centre,rest[i]));
                if(t<=0) continue;
                loops[i]=new Loop {weight=.48f*t*t*(3-2*t)};
                order.Add(i);
            }
            void Corner(int a,int b,int c)
            {
                var ring=loops[a];
                if(ring==null || a==b || a==c || b==c) return;
                if(!ring.adjacent.Contains(b)) ring.adjacent.Add(b);
                if(!ring.adjacent.Contains(c)) ring.adjacent.Add(c);
                ring.faces.Add((b,c,Vector3.Cross(rest[b]-rest[a],rest[c]-rest[a])));
            }
            for(int i=0;i<triangles.Length;i+=3)
            {
                int a=seams[triangles[i]],b=seams[triangles[i+1]],c=seams[triangles[i+2]];
                Corner(a,b,c);
                Corner(b,c,a);
                Corner(c,a,b);
            }
            // Use the same pass order before and after an FBX vertex reorder.
            order.Sort((i,j)=>
            {
                int z=rest[i].z.CompareTo(rest[j].z);
                if(z!=0) return z;
                int y=rest[i].y.CompareTo(rest[j].y);
                return y!=0 ? y : rest[i].x.CompareTo(rest[j].x);
            });
            var placed=(Vector3[])rest.Clone();
            var before=new Vector3[rest.Length];
            // Project each step onto the side of the original face. A third
            // of the signed area remains even at the tightest fold.
            for(int step=0;step<27;step++)
            {
                placed.CopyTo(before,0);
                foreach(int i in order)
                {
                    var ring=loops[i];
                    if(ring.adjacent.Count<2)continue;
                    var next=Vector3.zero;
                    foreach(var j in ring.adjacent) next+=before[j];
                    next=Vector3.Lerp(before[i],next/ring.adjacent.Count,ring.weight);
                    next=rest[i]+Vector3.ClampMagnitude(next-rest[i],13);
                    foreach(var face in ring.faces)
                    {
                        var b=placed[face.b];
                        var c=placed[face.c];
                        var floor=face.normal.sqrMagnitude*.34f;
                        float Area(Vector3 p)=>Vector3.Dot(face.normal,Vector3.Cross(b-p,c-p));
                        float after=Area(next);
                        if(after>=floor)continue;
                        float prior=Area(before[i]);
                        next=Vector3.Lerp(before[i],next,.98f*Mathf.InverseLerp(prior,after,floor));
                    }
                    placed[i]=next;
                }
            }
            var shifts=new Vector3[rest.Length];
            for(int i=0;i<rest.Length;i++) shifts[i]=placed[seams[i]]-rest[seams[i]];
            return shifts;
        }
    }

    // The left hand slides along the fore-end while the musket rotates.
    // Open the thumb and fingertips over the ramrod pipes, keeping the
    // underside of the middle pad in contact as the barrel turns.
    static Vector3 SupportRoll(Vector3 p)
    {
        if(p.z<180) return Vector3.zero;
        var radial=new Vector3(p.x,p.y-24,0);
        float r=radial.magnitude;
        float fingertips=Ramp(2,13,p.x)*Ramp(5,14,p.y);
        float thumb=Ramp(-7,-14,p.x)*Ramp(23,35,p.y);
        float under=Ramp(8,0,Mathf.Abs(p.x))*Ramp(13,7,p.y);
        float relief=2.84f+3.25f*fingertips+3*thumb-1.28f*under;
        return radial*(relief*Ramp(61,25,r)/Mathf.Max(12,r));
    }

    // Opposite side of the same key. Lift the thumb over the wrist of
    // the stock, take the index out of the bow and unfold the three lower
    // fingers underneath before the hand moves outboard to the cock.
    static Vector3 StockRelease(Vector3 p,Vector3 open,Vector4 skin)
    {
        float thumb=Ramp(-12,13,p.y)*Ramp(44,-8,p.x)*
            Mathf.Max(Ramp(.53f,.72f,skin.z),Ramp(.38f,.57f,skin.w));
        var palm=new Vector3(16,-1,-5)*Ramp(84,24,p.x);
        var fingers=Vector3.Lerp(.59f*open,new Vector3(31,0,2),Ramp(20,62,p.z));
        var arc=Vector3.Lerp(palm,fingers,Ramp(.78f,.24f,skin.w));
        return Vector3.Lerp(arc,new Vector3(2,25,-7),thumb);
    }

    // Four mirrored panels, with their folds exactly on the 22 (short
    // pistol cuff: 18) spokes of the imported rings. Split normals at
    // the welts must select the same embroidery on each side of a seam.
    static Vector2 CuffPanel(Vector3 p,Vector3 origin,Vector3 axis,bool pistol=false)
    {
        axis.Normalize();
        var d=p-origin;
        float h=Vector3.Dot(d,axis);
        // The raised stitch between the two hems has its own closed
        // surface. Lay its two sides obliquely across the same weave.
        if(pistol && h>8 && h<70)
            return new Vector2(.46f+(p.z+141)*.013f,.5f+((p.y+11)*.76f-(p.x-86)*.64f)*.012f);
        var a=Vector3.Cross(axis,Vector3.up).normalized;
        var b=Vector3.Cross(axis,a);
        float radians=Mathf.Atan2(Vector3.Dot(d,b),Vector3.Dot(d,a));
        int half=pistol ? 9 : 11;
        int spoke=(Mathf.RoundToInt(radians*half/Mathf.PI)+half)%half;
        int fold=half/2;
        float u=spoke<=fold ? (float)spoke/fold : (float)(half-spoke)/(half-fold);
        return new Vector2(u,pistol ? Mathf.InverseLerp(0,78,h) : Mathf.InverseLerp(32,125,h));
    }

    // The hand studies share a control cage. Attach the sculpted poses
    // to their rest vertices after FBX seam splitting and reordering.
    void BakeGrip(Mesh mesh, Vector3[] points, Transform body, Quaternion basis, float scale, bool musket)
    {
        string path=musket ? "Assets/Editor/LoadingHands.bytes" : "Assets/Editor/TriggerHand.bytes";
        context.DependsOnSourceAsset(path);
        var poses=new Dictionary<Vector3Int,(Vector4 skin,Vector3[] offsets)>();
        int count=musket ? 4 : 1;
        bool nearMusket=musket && !assetPath.EndsWith("Far.fbx");
        var support=nearMusket ? new Vector3[points.Length] : null;
        using(var input=new BinaryReader(File.OpenRead(path)))
            while(input.BaseStream.Position<input.BaseStream.Length)
            {
                var rest=new Vector3Int(input.ReadInt16(),input.ReadInt16(),input.ReadInt32());
                float arm=input.ReadByte()/255f, trigger=input.ReadByte()/255f;
                var skin=new Vector4(trigger,arm,input.ReadUInt16()/65535f,input.ReadUInt16()/65535f);
                var offsets=new Vector3[count];
                for(int k=0;k<count;k++)
                {
                    var d=new Vector3(input.ReadInt16(),input.ReadInt16(),input.ReadInt16());
                    offsets[k]=body.InverseTransformVector(Quaternion.Inverse(basis)*d*(scale/100000));
                }
                poses.Add(rest,(skin,offsets));
            }
        var vertices=mesh.vertices;
        var colors=mesh.colors;
        var panels=nearMusket || !musket ? mesh.uv : null;
        var skinData=new Vector4[points.Length];
        var targets=new Vector3[count][];
        var roll=nearMusket ? new Vector3[points.Length] : null;
        for(int k=0;k<count;k++) targets[k]=new Vector3[points.Length];
        int matched=0;
        for(int i=0;i<vertices.Length;i++)
        {
            var key=Vector3Int.RoundToInt((points[i]-Vector3.up*(musket ? 41 : 0))*100);
            if(!poses.TryGetValue(key,out var pose))
            {
                // FBX unit conversion can shift the last decimal place.
                for(int j=0;j<27;j++)
                    if(poses.TryGetValue(key+new Vector3Int(j%3-1,j/3%3-1,j/9-1),out pose)) break;
            }
            if(pose.offsets==null)
            {
                // Fabric and turned leather cuffs use the same swatches as the body.
                var p=points[i];
                skinData[i]=new Vector4(0,1,.5f+.42f*Mathf.Sin((p.x+p.y)*.013f),
                    .5f+.43f*Mathf.Sin((p.z-p.x*.37f)*.015f));
                if(colors[i].a<.1f)
                {
                    bool linen=colors[i].r>.22f;
                    float shade=musket && !assetPath.EndsWith("Far.fbx")
                        ? Mathf.Clamp(colors[i].g/(linen ? .65f : .091f),.48f,1) : 1;
                    colors[i]=new Color(shade,shade,shade,linen ? .075f : .093f);
                    if(!linen && panels!=null)
                    {
                        var q=p-Vector3.up*(musket ? 41 : 0);
                        panels[i]=!musket
                            ? CuffPanel(q,new Vector3(28.37f,-7.284f,-106.845f),new Vector3(.06f,-.10f,-1),true)
                            : q.z>125 ? CuffPanel(q,new Vector3(-58,-30,331),new Vector3(-.14f,-1.09f,-.75f))
                            : CuffPanel(q,new Vector3(58,-24,-73),new Vector3(.66f,-.91f,-.8f));
                    }
                }
                continue;
            }
            matched++;
            colors[i].a=.16f;
            skinData[i]=pose.skin;
            var ready=pose.offsets[0];
            if(nearMusket || !musket)
            {
                var at=points[i]+basis*body.TransformVector(ready)*(1000/scale);
                var pads=nearMusket ? MusketPads(at-Vector3.up*41,pose.skin) : PistolPads(at,pose.skin);
                ready+=body.InverseTransformVector(Quaternion.Inverse(basis)*pads*(scale*.001f));
                if(nearMusket)
                {
                    var p=at-Vector3.up*41;
                    if(p.z>180) support[i]=p+pads;
                    var open=basis*body.TransformVector(pose.offsets[1]-ready)*(1000/scale);
                    var relief=p.z>180 ? SupportRoll(p) : StockRelease(p+pads,open,pose.skin);
                    roll[i]=body.InverseTransformVector(Quaternion.Inverse(basis)*relief*(scale*.001f));
                }
            }
            // Preserve the three absolute loading keys, including the hand
            // the pistol borrows for the paper and rod.
            vertices[i]+=ready;
            for(int k=1;k<count;k++) targets[k][i]=pose.offsets[k]-ready;
        }
        int required=musket ? (assetPath.EndsWith("GripFar.fbx") ? 1300 : 5400) : 3800;
        if(matched<required) context.LogImportError($"Hand registration {matched} in {assetPath}");
        if(panels!=null) mesh.uv=panels;
        mesh.SetUVs(1,skinData);
        mesh.colors=colors;
        // The fourth position and normal occupy the spare component of
        // the three loading keys. Keep all original absolute poses.
        Vector3[] rollNormal=null;
        if(nearMusket)
        {
            // Keep the pistol's borrowed hand and all absolute tool poses
            // unchanged. The stock and its fore-end roll share the new wrist.
            var offsets=SupportWrist.Ease(support,mesh.triangles);
            for(int i=0;i<offsets.Length;i++)
            {
                if(offsets[i].sqrMagnitude==0)continue;
                var offset=body.InverseTransformVector(Quaternion.Inverse(basis)*offsets[i]*(scale*.001f));
                vertices[i]+=offset;
                for(int k=1;k<count;k++) targets[k][i]-=offset;
            }
            for(int i=0;i<vertices.Length;i++) targets[0][i]=vertices[i]+roll[i];
            mesh.vertices=targets[0];
            mesh.RecalculateNormals();
            rollNormal=mesh.normals;
        }
        for(int k=1;k<count;k++)
        {
            for(int i=0;i<vertices.Length;i++) targets[0][i]=vertices[i]+targets[k][i];
            mesh.vertices=targets[0];
            mesh.RecalculateNormals();
            if(nearMusket)
            {
                var delta=new Vector4[vertices.Length];
                var normal=new Vector4[vertices.Length];
                var normals=mesh.normals;
                for(int i=0;i<vertices.Length;i++)
                {
                    delta[i]=targets[k][i];
                    delta[i].w=roll[i][k-1];
                    normal[i]=normals[i];
                    normal[i].w=rollNormal[i][k-1];
                }
                mesh.SetUVs(2*k,delta);
                mesh.SetUVs(2*k+1,normal);
            }
            else
            {
                mesh.SetUVs(2*k,targets[k]);
                mesh.SetUVs(2*k+1,mesh.normals);
            }
        }
        mesh.vertices=vertices;
        mesh.RecalculateNormals();
    }

    // All three cutlass finishes share the same wire wrap and inner guard.
    // Seat the index inside the basket while the lower fingers can still
    // open four degrees. Retain the cuff geometry and original normals.
    static void CutlassPads(Transform hilt,Transform hand,Mesh mesh,Vector3[] vertices,Color[] colors)
    {
        var forward=hilt.Find("Forward").position-hilt.position;
        var up=hilt.Find("Up").position-hilt.position;
        var turn=Quaternion.LookRotation(forward,up);
        float unit=forward.magnitude*.001f;
        var normals=mesh.normals;
        var panels=mesh.uv;
        for(int i=0;i<vertices.Length;i++)
        {
            var p=Quaternion.Inverse(turn)*(hand.TransformPoint(vertices[i])-hilt.position)/unit;
            if(colors[i].a>.084f && colors[i].a<.10f)
                panels[i]=CuffPanel(p,new Vector3(31,68,-31),new Vector3(.18f,.77f,-.61f));
            if(colors[i].a<=.14f || colors[i].a>=.2f) continue;
            var across=new Vector3(p.x,p.y,0);
            float r=across.magnitude;
            float wire=1.12f*Ramp(33,19,r)*Ramp(57,42,Mathf.Abs(p.z))/Mathf.Max(12,r);
            float basket=5.5f*Ramp(17,35,p.x)*Ramp(63,42,p.x)*Ramp(-3,-18,p.y)*
                Ramp(-43,-30,p.y)*Ramp(4,25,p.z);
            var offset=across*wire-Vector3.right*basket;
            vertices[i]+=hand.InverseTransformVector(turn*offset*unit);
        }
        mesh.uv=panels;
        mesh.vertices=vertices;
        mesh.RecalculateNormals();
        var fit=mesh.normals;
        for(int i=0;i<fit.Length;i++)
            if(colors[i].a<=.14f || colors[i].a>=.2f) fit[i]=normals[i];
        mesh.normals=fit;
    }

    void OnPostprocessModel(GameObject prefab)
    {
        if(assetPath.StartsWith("Assets/Resources/Cutlasses/Grip"))
        {
            // The cutlass has its own cage and grip pressure, but uses the
            // same hand, linen and leather maps as the other weapon rigs.
            var hand=prefab.transform.Find("Body");
            var gripMesh=hand.GetComponent<MeshFilter>().sharedMesh;
            var color=gripMesh.colors;
            var wrist=gripMesh.uv2;
            var uv=gripMesh.uv;
            var p=gripMesh.vertices;
            var data=new Vector4[p.Length];
            for(int i=0;i<p.Length;i++)
            {
                var tex=uv[i];
                if(color[i].a>.1f && color[i].a<.14f) color[i].a=.16f;
                else if(color[i].a<.1f)
                {
                    bool linen=color[i].r>.22f;
                    float shade=Mathf.Clamp(color[i].g/(linen ? .65f : .091f),.48f,1);
                    color[i]=new Color(shade,shade,shade,linen ? .075f : .093f);
                    tex=new Vector2(.5f+.42f*Mathf.Sin(13*(p[i].x+p[i].y)),
                        .5f+.43f*Mathf.Sin(15*(p[i].z-.37f*p[i].x)));
                }
                data[i]=new Vector4(wrist[i].x,wrist[i].y,tex.x,tex.y);
            }
            gripMesh.colors=color;
            gripMesh.SetUVs(1,data);
            if(assetPath.EndsWith("/Grip.fbx")) CutlassPads(prefab.transform,hand,gripMesh,p,color);
            return;
        }
        bool musket=assetPath.StartsWith("Assets/Resources/Muskets/");
        if(!musket && !assetPath.StartsWith("Assets/Resources/Pistols/")) return;
        var name=Path.GetFileNameWithoutExtension(assetPath);
        bool grip=name.StartsWith("Grip"), far=name.EndsWith("Far");
        var root=prefab.transform;
        var body=root.Find("Body");
        if(!body || !root.Find("Forward") || !root.Find("Up")) return;
        var forward=root.Find("Forward").position-root.position;
        var up=root.Find("Up").position-root.position;
        var basis=Quaternion.Inverse(Quaternion.LookRotation(forward,up));
        var filter=body.GetComponent<MeshFilter>();
        var mesh=filter.sharedMesh;
        var positions=mesh.vertices;
        var triangles=mesh.triangles;
        var points=new Vector3[positions.Length];
        // Use the study's dimensions in mm, with the common lock at height 76.
        for(int i=0;i<points.Length;i++)
            points[i]=basis*(body.TransformPoint(positions[i])-root.position)*(1000/forward.magnitude)
                +Vector3.up*(musket ? 41 : 0);

        // Rejoin normals split at a sharp edge or UV seam for classification only.
        var index=new Dictionary<Vector3,int>();
        var parent=new int[positions.Length];
        int Find(int v)
        {
            while(parent[v]!=v) v=parent[v]=parent[parent[v]];
            return v;
        }
        for(int i=0;i<positions.Length;i++)
        {
            if(!index.TryGetValue(positions[i],out var j)) index.Add(positions[i],j=i);
            parent[i]=j;
        }
        for(int i=0;i<triangles.Length;i+=3)
        {
            int a=Find(triangles[i]);
            parent[Find(triangles[i+1])]=a;
            parent[Find(triangles[i+2])]=a;
        }
        var bounds=new Dictionary<int,Bounds>();
        for(int i=0;i<points.Length;i++)
        {
            int k=Find(i);
            if(bounds.TryGetValue(k,out var b)) b.Encapsulate(points[i]);
            else b=new Bounds(points[i],Vector3.zero);
            bounds[k]=b;
        }

        string Part(Bounds b)
        {
            var p=b.center;
            if(grip) return musket && p.z>125 ? "Support" : "Body";
            if(b.min.z>66 && b.max.z<94 && b.max.y<38 && b.size.x<10) return "Trigger";
            if(b.min.z>180 && Mathf.Abs(p.y-(musket ? 47.8f : 46.9f))<.2f &&
                Mathf.Abs(p.x)<.2f && b.size.x<14 && b.size.y<14 && b.size.z>12) return "Rammer";
            // The low-detail exports combine the lock with the stock too.
            if(far && p.x>16 && b.max.y>81)
            {
                if(b.min.z>99 && b.max.z<142) return "Steel";
                if(b.min.z>42 && b.max.z<114) return "Cock";
            }
            return "Body";
        }

        var groups=new Dictionary<string,List<int>>();
        foreach(var i in triangles)
        {
            string label=Part(bounds[Find(i)]);
            if(!groups.TryGetValue(label,out var list)) groups[label]=list=new List<int>();
            list.Add(i);
        }
        if(grip) BakeGrip(mesh,points,body,basis,forward.magnitude,musket);
        foreach(var pair in groups)
        {
            if(pair.Key=="Body") continue;
            var part=new GameObject(pair.Key).transform;
            part.SetParent(root,false);
            part.localRotation=body.localRotation;
            part.localPosition=body.localPosition;
            part.localScale=body.localScale;
            var subset=Object.Instantiate(mesh);
            subset.name=pair.Key;
            subset.triangles=pair.Value.ToArray();
            UnityEditor.MeshUtility.Optimize(subset);
            if(pair.Key=="Rammer" && !far) Ferrule(subset,body,basis,forward.magnitude);
            context.AddObjectToAsset(pair.Key,subset);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh=subset;
            part.gameObject.AddComponent<MeshRenderer>().sharedMaterials=body.GetComponent<MeshRenderer>().sharedMaterials;
        }
        mesh.triangles=groups["Body"].ToArray();
        foreach(string required in grip ? (musket ? new[]{"Support"} : new string[0]) :
                new[]{"Trigger","Rammer","Cock","Steel"})
            if(!root.Find(required)) context.LogImportError("Missing "+required+" for "+assetPath);
    }
}
