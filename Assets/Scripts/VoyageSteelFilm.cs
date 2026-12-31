#if !PG_TEST_PRE_VOYAGE
using System;
using System.Collections.Generic;
using System.IO;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // The stroke ledger records attacks and parries. A second ledger
        // follows steel even in a guard, recoil, draw or run. Keep the two
        // separate so a resting weapon can never register as an attack.
        sealed partial class FilmSpace
        {
            sealed class Steel
            {
                internal readonly Transform edge,tip,shoulder,muzzle;
                internal string name;
                internal Steel(Transform t)
                {
                    name=t.name.Replace(',',' ');
                    edge=t.Find("EdgeBase");
                    tip=t.Find("EdgeTip");
                    shoulder=t.Find("Shoulder");
                    muzzle=t.Find("Muzzle");
                }
                internal bool Blade=>edge && tip && tip.gameObject.activeInHierarchy;
            }
            readonly Dictionary<Transform,Steel> edges=new(90);
            readonly List<(string owner,string section,Vector3 start,Vector3 end)> lines=new(20);
            StreamWriter steel,surfaces,crosses,angles,cradle,faces,boots;
            readonly List<(string name,int start,int end)> windows=new();
            readonly List<(string name,PirateModel body)> targets=new();
            bool hazards;
            Mesh snapshot;
            readonly List<Vector3> surfacePoints=new(5000);
            readonly List<int> indices=new(18000);

            void StartSteel(string[] args)
            {
                wetCheck=HasFlag("-voyageFluid");
                if(HasFlag("-voyageProps"))
                {
                    cradle=new StreamWriter("PG-Test-cradle.csv");
                    cradle.WriteLine("frame,actor,side,atRest,carry,weight,active,motion,rawMM,holdMM,turn,rawTurn,"+
                        "wristX,wristY,wristZ,requestedX,requestedY,requestedZ,aimX,aimY,aimZ,reach,catch,"+
                        "slideMM,sideMM,targetMM,gripX,gripY,gripZ,forwardX,forwardY,forwardZ,"+
                        "upperX,upperY,upperZ,elbowX,elbowY,elbowZ,palmX,palmY,palmZ");
                }
                steel=new StreamWriter("PG-Test-steel.csv");
                angles=new StreamWriter("PG-Test-angle.csv");
                angles.WriteLine("frame,external,width,height,fov,cx,cy,cz,fx,fy,fz,ux,uy,uz");
                steel.WriteLine("frame,actor,action,active,attack,trail,contact,mode,weapon,rootX,rootY,rootZ,edgeX,edgeY,edgeZ,tipX,tipY,tipZ,shoulderX,shoulderY,shoulderZ,muzzleX,muzzleY,muzzleZ,"+
                    "age,weight,guardLag,highGuard,turnX,turnY,turnZ,turnW,shiftX,shiftY,shiftZ,basisX,basisY,basisZ,basisW");
                int index=Array.IndexOf(args,"-voyageSurface");
                void Window(string actor,string a,string b)
                {
                    if(!int.TryParse(a,out int start) || !int.TryParse(b,out int end) || start<0 || end<start)
                        throw new ArgumentException("Expected an inclusive frame range for the posed surface");
                    windows.Add((actor,start,end));
                }
                if(index>=0 && index+3<args.Length) Window(args[index+1],args[index+2],args[index+3]);
                index=Array.IndexOf(args,"-voyageSurfaces");
                if(index>=0 && index+1<args.Length)
                    foreach(string window in args[index+1].Split('+'))
                    {
                        var fields=window.Split('/');
                        if(fields.Length!=3) throw new ArgumentException("Expected a list such as C3/120/165+W1/18/30");
                        Window(fields[0],fields[1],fields[2]);
                    }
                hazards=Array.IndexOf(args,"-voyageHazards")>=0;
                if(windows.Count==0 && !hazards) return;
                snapshot=new Mesh {name="PG-Test posed surface",hideFlags=HideFlags.DontSave};
                surfaces=new StreamWriter("PG-Test-surfaces.csv");
                surfaces.WriteLine("frame,actor,part,skinned,readable,vertices,minimumX,minimumY,minimumZ,maximumX,maximumY,maximumZ");
                faces=new StreamWriter("PG-Test-faces.csv");
                faces.WriteLine("frame,actor,part,owner,section,mm,sub,triangle,v0,v1,v2,boneA,boneB,boneC,nearest,spanMM,x,y,z");
                crosses=new StreamWriter("PG-Test-intersections.csv");
                crosses.WriteLine("frame,actor,part,owner,section,metres,faces,firstMM,lastMM,entryX,entryY,entryZ,exitX,exitY,exitZ");
            }

            static string Landmark(Transform t)=>t ? XYZ(t.position) : ",,,";

            // Save the actual camera only once it has been set up. The tide
            // ledger intentionally keeps the captain's own view for every take.
            void SteelView(int frame,Camera camera,bool replay)
            {
                if(angles==null) return;
                var t=camera.transform;
                angles.Write(FormattableString.Invariant($"{frame},{(replay ? 1 : 0)},{camera.pixelWidth},{camera.pixelHeight},{camera.fieldOfView:F5}"));
                angles.WriteLine(XYZ(t.position)+XYZ(t.forward)+XYZ(t.up));
            }

            void ObserveSteel(int frame)
            {
                if(steel==null) return;
                bool inspect=hazards;
                foreach(var w in windows)
                    if(frame>=w.start && frame<=w.end) { inspect=true; break; }
                lines.Clear();
                targets.Clear();
                foreach(var a in actors)
                {
                    bool local=a.Player!=null && a.Id==(int)deck.LocalId;
                    if(inspect && !local)
                    {
                        var name=a.Name;
                        if(hazards) targets.Add((name,a.Body ?? a.Player?.Figure?.Rig));
                        else foreach(var window in windows)
                            if(window.name==name && frame>=window.start && frame<=window.end)
                            {
                                targets.Add((name,a.Body ?? a.Player?.Figure?.Rig));
                                break;
                            }
                    }
                    var t=a.Player!=null ? a.Player.Display?.FilmWeapon : a.Body?.FilmWeapon;
                    if(cradle!=null && !local && a.Player!=null && (!t || !t.gameObject.activeInHierarchy))
                    {
                        var wardrobe=a.Player.Figure?.Rig?.Wardrobe;
                        var kit=wardrobe?.Gear;
                        if(kit!=null && kit.Kit.Musket!=Item.Empty && kit.Stock && kit.Stock.gameObject.activeInHierarchy)
                        {
                            t=kit.Stock;
                            wardrobe.FilmCradle(cradle,frame,a.Name);
                        }
                    }
                    if(!t || !t.gameObject.activeInHierarchy) continue;
                    if(!edges.TryGetValue(t,out var w)) edges.Add(t,w=new Steel(t));
                    if(!w.Blade && !w.shoulder && !w.muzzle) continue;
                    bool tracking=a.Player!=null ? a.Player.Display?.FilmTrail==true : a.Body.FilmTrail;
                    var contact=a.Player!=null ? a.Player.Contact : a.Body.Contact;
                    var mode=local ? "eye" : "world";
                    var mark=!contact.Fresh ? "" : contact.Defending ? "defend" : "strike";
                    steel.Write($"{frame},{a.Name},{Move(a)},{(a.Active ? 1 : 0)},{(a.Attacking ? 1 : 0)},{(tracking ? 1 : 0)},{mark},{mode},{w.name}");
                    steel.Write(XYZ(t.position)+Landmark(w.edge)+Landmark(w.tip)+Landmark(w.shoulder)+Landmark(w.muzzle));
                    steel.Write(FormattableString.Invariant($",{a.Age:F5},{contact.Weight:F5}"));
                    var body=(a.Body ?? a.Player?.Figure?.Rig)?.Wardrobe?.Motion;
                    if(body) body.FilmGuard(steel);
                    else steel.WriteLine(",,,,,,,,,,,,,");
                    // The first-person weapon has its own presentation space.
                    if(!inspect || local) continue;
                    if(w.Blade) lines.Add((a.Name,"edge",w.edge.position,w.tip.position));
                    if(w.shoulder && w.muzzle) lines.Add((a.Name,"stock",w.shoulder.position,w.muzzle.position));
                }
                foreach(var item in targets)
                    if(item.body!=null && item.body.Root && item.body.Root.gameObject.activeInHierarchy &&
                        (!hazards || InspectHazard(frame,item.name,item.body)))
                        InspectSurface(frame,item.name,item.body);
            }

            // Broad phase for finding unexpected touches in repeat battles.
            // An explicit window always wins. Here we only select nearby
            // own blades and friendly weapons, then log all crossings of
            // that actor, including a hostile sword on the same frame.
            bool InspectHazard(int frame,string subject,PirateModel body)
            {
                foreach(var w in windows)
                    if(w.name==subject && frame>=w.start && frame<=w.end) return true;
                body.FilmBody(out var hip,out var neck,out var head,out var right,out var left);
                foreach(var line in lines)
                {
                    if((line.owner[0]=='W')!=(subject[0]=='W')) continue;
                    var a=line.start;
                    var b=line.end;
                    if((a-hip).sqrMagnitude>9f) continue;
                    var u=b-a;
                    var inverse=1/Mathf.Max(.000001f,u.sqrMagnitude);
                    bool Near(Vector3 p,float radius)
                    {
                        var v=p-a;
                        float t=Mathf.Clamp01(Vector3.Dot(v,u)*inverse);
                        return (v-t*u).sqrMagnitude<radius*radius;
                    }
                    if(line.owner==subject && line.section=="stock")
                    {
                        if(Near(head,.202f) || Near(neck,.166f) || Near(hip,.187f) ||
                            Near((2*hip+neck)/3,.165f) || Near((hip+2*neck)/3,.172f)) return true;
                        continue;
                    }
                    if(Near(head,.19f) || Near(neck,.18f) || Near(hip,.20f) ||
                        Near((2*hip+neck)/3,.21f) || Near((hip+2*neck)/3,.21f) ||
                        Near(right,.14f) || Near(left,.14f) || Near((right+left)*.5f,.16f)) return true;
                }
                return false;
            }

            // Bake the dressed, displayed sailor only for the requested
            // frames. No extra render, pose assignment or material change.
            // The FBX convention matches FallTest and the wardrobe preview.
            void InspectSurface(int frame,string subject,PirateModel target)
            {
                var tool=target.FilmWeapon;
                bool water=subject=="C0" && WaterAt(frame,target);
                target.Root.GetComponentsInChildren<Renderer>(false,parts);
                foreach(var r in parts)
                {
                    if(!r.enabled || r.forceRenderingOff || !water && tool && r.transform.IsChildOf(tool)) continue;
                    Mesh mesh;
                    Matrix4x4 transform;
                    bool skin=r is SkinnedMeshRenderer;
                    if(r is SkinnedMeshRenderer skinned)
                    {
                        if(!skinned.sharedMesh) continue;
                        skinned.BakeMesh(snapshot,false);
                        mesh=snapshot;
                        transform=Matrix4x4.TRS(r.transform.position,r.transform.rotation,Vector3.one);
                    }
                    else if(r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var source) && source.sharedMesh)
                    {
                        mesh=source.sharedMesh;
                        transform=r.transform.localToWorldMatrix;
                    }
                    else continue;
                    string part=r.name.Replace(',',' ');
                    surfaces.Write($"{frame},{subject},{part},{(skin ? 1 : 0)},{(mesh.isReadable ? 1 : 0)},{mesh.vertexCount}");
                    if(!mesh.isReadable || mesh.vertexCount==0)
                    {
                        surfaces.WriteLine(XYZ(r.bounds.min)+XYZ(r.bounds.max));
                        continue;
                    }
                    mesh.GetVertices(surfacePoints);
                    var bounds=new Bounds(transform.MultiplyPoint3x4(surfacePoints[0]),Vector3.zero);
                    for(int i=0;i<surfacePoints.Count;i++)
                    {
                        var p=transform.MultiplyPoint3x4(surfacePoints[i]);
                        surfacePoints[i]=p;
                        bounds.Encapsulate(p);
                    }
                    surfaces.WriteLine(XYZ(bounds.min)+XYZ(bounds.max));
                    if(water && bounds.Intersects(wetBounds) &&
                        mesh.name!="Spilling water" && mesh.name!="Bucket water")
                        WetFaces(frame,skin ? "skin" : "prop",part,mesh,surfacePoints);
                    // An explicit C0 surface check at the Jackal gun can
                    // also compare the shoes and the bent knee with the
                    // trucks. Limit this to the requested exposure window.
                    if(subject=="C0" && skin && bounds.min.y<TruckTop && target.Wardrobe &&
                        target.Wardrobe.Motion && target.Wardrobe.Motion.Id is 55 or 56 or 57 or 83 or 84 or 85)
                        foreach(var w in windows)
                            if(w.name==subject && frame>=w.start && frame<=w.end)
                            {
                                BootFaces(frame,part,mesh,(SkinnedMeshRenderer)r);
                                break;
                            }
                    // Save individual hits. Two hands enclosing the same tool
                    // can bracket a long empty span. Label a readable skin by
                    // actual dominant weights and keep nearest joint separate
                    // for imported parts without CPU-readable weight data.
                    Transform[] bones=null;
                    BoneWeight[] weights=null;
                    void Face(string owner,string section,Vector3 point,float mm,int sub,int index)
                    {
                        if(bones==null && r is SkinnedMeshRenderer body)
                        {
                            bones=body.bones;
                            if(body.sharedMesh.isReadable) weights=body.sharedMesh.boneWeights;
                        }
                        string Label(Transform bone)=>bone ? bone.name.Replace(',',' ') : "";
                        string Bone(int j)
                        {
                            if(weights==null || j>=weights.Length) return "";
                            var bw=weights[j];
                            return bw.weight0>0 && (uint)bw.boneIndex0<bones.Length ? Label(bones[bw.boneIndex0]) : "";
                        }
                        var nearest=r.transform;
                        float gap=Vector3.Distance(nearest.position,point);
                        if(bones!=null)
                        {
                            gap=float.MaxValue;
                            foreach(var bone in bones)
                            {
                                if(!bone) continue;
                                float d=Vector3.Distance(bone.position,point);
                                if(d>=gap) continue;
                                gap=d;
                                nearest=bone;
                            }
                        }
                        int x=indices[index],y=indices[index+1],z=indices[index+2];
                        faces.Write(FormattableString.Invariant($"{frame},{subject},{part},{owner},{section},{mm:F3},{sub},{index/3},{x},{y},{z},"));
                        faces.Write(FormattableString.Invariant($"{Bone(x)},{Bone(y)},{Bone(z)},{Label(nearest)},{gap*1000:F3}"));
                        faces.WriteLine(XYZ(point));
                    }
                    foreach(var line in lines)
                    {
                        var delta=line.end-line.start;
                        float length=delta.magnitude;
                        if(length<.0001f) continue;
                        var ray=new Ray(line.start,delta/length);
                        if(!bounds.Contains(line.start) && (!bounds.IntersectRay(ray,out float near) || near>length)) continue;
                        float first=length,last=0;
                        int contacts=0;
                        for(int sub=0;sub<mesh.subMeshCount;sub++)
                        {
                            if(mesh.GetTopology(sub)!=MeshTopology.Triangles) continue;
                            mesh.GetTriangles(indices,sub);
                            for(int i=0;i+2<indices.Count;i+=3)
                            {
                                var a=surfacePoints[indices[i]];
                                var b=surfacePoints[indices[i+1]];
                                var c=surfacePoints[indices[i+2]];
                                float hit=Triangle(ray,a,b,c);
                                if(hit<0 || hit>length) continue;
                                Face(line.owner,line.section,ray.GetPoint(hit),hit*1000,sub,i);
                                contacts++;
                                first=Mathf.Min(first,hit);
                                last=Mathf.Max(last,hit);
                            }
                        }
                        crosses.Write(FormattableString.Invariant($"{frame},{subject},{part},{line.owner},{line.section},{length:F6},{contacts}"));
                        if(contacts==0) crosses.WriteLine(",,,,,,,,");
                        else
                        {
                            crosses.Write(FormattableString.Invariant($",{1000*first:F3},{1000*last:F3}"));
                            crosses.WriteLine(XYZ(ray.GetPoint(first))+XYZ(ray.GetPoint(last)));
                        }
                    }
                }
            }

            // Two-sided center-line intersections. Adjacent faces and layered
            // cloth can give several hits. The span is not penetration depth.
            static float Triangle(Ray ray,Vector3 a,Vector3 b,Vector3 c)
            {
                var ab=b-a;
                var ac=c-a;
                var p=Vector3.Cross(ray.direction,ac);
                float det=Vector3.Dot(ab,p);
                if(Mathf.Abs(det)<1e-10f) return -1;
                var from=ray.origin-a;
                float u=Vector3.Dot(from,p)/det;
                if(u<0 || u>1) return -1;
                var q=Vector3.Cross(from,ab);
                float v=Vector3.Dot(ray.direction,q)/det;
                return v<0 || u+v>1 ? -1 : Vector3.Dot(ac,q)/det;
            }

            // 1.347 in CannonGap.fbx at the visible .79 / 2.158 m scale.
            // Leave a margin for the slight vertical variation in the rim.
            const float TruckTop=.515f;

            // This is a single hired C0 on either broadside. Record each
            // body's face-to-joint map once and the moving joints per frame.
            // The nearest joint remains available for skins that have no
            // readable source weights, independently of the weight labels.
            StreamWriter wheelRig,wheelSkin;
            SkinnedMeshRenderer wheelBody;
            Transform[] wheelBones;
            BoneWeight[] wheelWeights;
            readonly HashSet<(int sub,int triangle)> wheelLabels=new();

            void WheelJoints(int frame,SkinnedMeshRenderer source)
            {
                if(wheelRig==null)
                {
                    wheelRig=new StreamWriter("PG-Test-wheel-joints.csv");
                    wheelRig.WriteLine("frame,id,bone,x,y,z");
                    wheelSkin=new StreamWriter("PG-Test-wheel-skin.csv");
                    wheelSkin.WriteLine("sub,triangle,v0,v1,v2,bone0,bone1,bone2");
                    wheelBody=source;
                    wheelBones=source.bones;
                    if(source.sharedMesh.isReadable) wheelWeights=source.sharedMesh.boneWeights;
                }
                if(source!=wheelBody) return;
                for(int i=0;i<wheelBones.Length;i++)
                {
                    var bone=wheelBones[i];
                    if(bone) wheelRig.WriteLine($"{frame},{i},{bone.name.Replace(',',' ')}"+XYZ(bone.position));
                }
            }

            int WheelRegion(int index)=>wheelWeights!=null && (uint)index<wheelWeights.Length &&
                wheelWeights[index].weight0>0 ? wheelWeights[index].boneIndex0 : -1;

            void BootFaces(int frame,string part,Mesh mesh,SkinnedMeshRenderer source)
            {
                if(boots==null)
                {
                    boots=new StreamWriter("PG-Test-boots.csv");
                    boots.WriteLine("frame,part,sub,triangle,aX,aY,aZ,bX,bY,bZ,cX,cY,cZ");
                }
                if(part=="Body") WheelJoints(frame,source);
                for(int sub=0;sub<mesh.subMeshCount;sub++)
                {
                    if(mesh.GetTopology(sub)!=MeshTopology.Triangles) continue;
                    mesh.GetTriangles(indices,sub);
                    for(int i=0;i+2<indices.Count;i+=3)
                    {
                        var a=surfacePoints[indices[i]];
                        var b=surfacePoints[indices[i+1]];
                        var c=surfacePoints[indices[i+2]];
                        if(a.y>=TruckTop && b.y>=TruckTop && c.y>=TruckTop) continue;
                        boots.WriteLine($"{frame},{part},{sub},{i/3}"+XYZ(a)+XYZ(b)+XYZ(c));
                        if(source!=wheelBody || !wheelLabels.Add((sub,i/3))) continue;
                        int x=indices[i],y=indices[i+1],z=indices[i+2];
                        wheelSkin.WriteLine($"{sub},{i/3},{x},{y},{z},{WheelRegion(x)},{WheelRegion(y)},{WheelRegion(z)}");
                    }
                }
            }

            // Compare the visible leak and pour against the worker as seen
            // this frame. Keep the sparse droplets separate from the stream.
            StreamWriter wetSurface,wetState;
            bool wetCheck;
            Bounds wetBounds;
            readonly List<MeshFilter> wetParts=new();
            readonly List<Vector3> wetPoints=new();

            bool WaterAt(int frame,PirateModel target)
            {
                if(!wetCheck || !deck.damage) return false;
                if(wetState==null)
                {
                    wetState=new StreamWriter("PG-Test-fluid-state.csv");
                    wetState.WriteLine("frame,kind,startX,startY,startZ,endX,endY,endZ,radiusMM,catchX,catchY,catchZ");
                    wetSurface=new StreamWriter("PG-Test-fluid.csv");
                    wetSurface.WriteLine("frame,kind,part,sub,triangle,aX,aY,aZ,bX,bY,bZ,cX,cY,cZ");
                }
                bool valid=false;
                void Flow(Transform owner,bool breach)
                {
                    owner.GetComponentsInChildren<MeshFilter>(false,wetParts);
                    foreach(var filter in wetParts)
                    {
                        var mesh=filter.sharedMesh;
                        if(!mesh || !mesh.isReadable) continue;
                        bool leak=mesh.name=="Water through broken planks";
                        if(leak!=breach) continue;
                        if(!leak && mesh.name!="Spilling water") continue;
                        if(!filter.TryGetComponent<MeshRenderer>(out var renderer) ||
                           !renderer.enabled || renderer.forceRenderingOff) continue;
                        int sides=leak ? 16 : 8;
                        int end=(leak ? 18 : 12)*sides;
                        if(mesh.vertexCount<end+sides) continue;
                        var m=filter.transform.localToWorldMatrix;
                        mesh.GetVertices(wetPoints);
                        for(int j=0;j<wetPoints.Count;j++)
                        {
                            var v=m.MultiplyPoint3x4(wetPoints[j]);
                            wetPoints[j]=v;
                            if(!valid) { wetBounds=new Bounds(v,Vector3.zero); valid=true; }
                            else wetBounds.Encapsulate(v);
                        }
                        Vector3 Centre(int i)
                        {
                            var sum=Vector3.zero;
                            for(int k=0;k<sides;k++) sum+=wetPoints[i+k];
                            return sum/sides;
                        }
                        var kind=leak ? "leak" : "pour";
                        var a=Centre(0);
                        var b=Centre(end);
                        float radius=0;
                        for(int k=0;k<sides;k++) radius=Mathf.Max(radius,Vector3.Distance(b,wetPoints[end+k]));
                        var catchAt=leak ? default :
                            JackalScuppers.Catch(deck,target.Root.position,target.Root.forward);
                        wetState.Write($"{frame},{kind}"+XYZ(a)+XYZ(b)+FormattableString.Invariant($",{1000*radius:F4}"));
                        wetState.WriteLine(catchAt==default ? ",,," : XYZ(catchAt));
                        mesh.GetTriangles(indices,0);
                        for(int i=0;i+2<indices.Count;i+=3)
                        {
                            string part=i<end*6 ? "stream" : "spray";
                            wetSurface.WriteLine($"{frame},{kind},{part},0,{i/3}"+XYZ(wetPoints[indices[i]])+
                                XYZ(wetPoints[indices[i+1]])+XYZ(wetPoints[indices[i+2]]));
                        }
                    }
                }
                // Deck damage and the worker can share a hierarchy. Sample
                // the hull jet and the worker's pour just once each.
                Flow(deck.damage.transform,true);
                Flow(target.Root,false);
                if(!valid)
                {
                    wetState.WriteLine($"{frame},none,,,,,,,,,,");
                    return false;
                }
                wetBounds.Expand(.016f);
                // Extra surfaces for a diagnosis of alternate jet angles.
                if(HasFlag("-voyageFluidWide"))
                    wetBounds.Expand(new Vector3(0,0,1.10f));
                var scuppers=deck.damage.transform.Find("Jackal bailing scuppers");
                if(scuppers)
                {
                    scuppers.GetComponentsInChildren<MeshFilter>(false,wetParts);
                    foreach(var filter in wetParts)
                    {
                        var mesh=filter.sharedMesh;
                        if(!mesh || !mesh.isReadable || !filter.TryGetComponent<Renderer>(out var r) ||
                           !r.enabled || !r.bounds.Intersects(wetBounds)) continue;
                        mesh.GetVertices(wetPoints);
                        var m=filter.transform.localToWorldMatrix;
                        for(int j=0;j<wetPoints.Count;j++) wetPoints[j]=m.MultiplyPoint3x4(wetPoints[j]);
                        WetFaces(frame,"scupper",filter.name.Replace(',',' '),mesh,wetPoints);
                    }
                }
                return true;
            }

            void WetFaces(int frame,string kind,string part,Mesh mesh,List<Vector3> p)
            {
                for(int sub=0;sub<mesh.subMeshCount;sub++)
                {
                    if(mesh.GetTopology(sub)!=MeshTopology.Triangles) continue;
                    mesh.GetTriangles(indices,sub);
                    for(int i=0;i+2<indices.Count;i+=3)
                    {
                        var a=p[indices[i]]; var b=p[indices[i+1]]; var c=p[indices[i+2]];
                        var tri=new Bounds(a,Vector3.zero);
                        tri.Encapsulate(b); tri.Encapsulate(c);
                        if(tri.Intersects(wetBounds))
                            wetSurface.WriteLine($"{frame},{kind},{part},{sub},{i/3}"+XYZ(a)+XYZ(b)+XYZ(c));
                    }
                }
            }

            void EndSteel()
            {
                wetSurface?.Dispose();
                wetState?.Dispose();
                wheelRig?.Dispose();
                wheelSkin?.Dispose();
                boots?.Dispose();
                cradle?.Dispose();
                steel?.Dispose();
                angles?.Dispose();
                surfaces?.Dispose();
                crosses?.Dispose();
                faces?.Dispose();
                if(snapshot) UnityEngine.Object.Destroy(snapshot);
            }
        }
    }

    internal sealed partial class FirearmView
    {
        internal Transform FilmWeapon=>model;
    }
}

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        // Compare the final wrist to both the raw stock pose and the hand
        // pose requested by the rig. The latter may slide along the barrel
        // to allow for a shorter forearm or open to absorb a collision.
        internal void FilmCradle(StreamWriter csv,int frame,string actor)
        {
            for(int i=0;i<2;i++)
            {
                var arm=sleeves[i];
                if(arm==null || !arm.hand) continue;
                var expected=Gear.Hold(i==0);
                var actual=arm.hand.position;
                var final=arm.hold.wrist;
                var raw=expected.wrist;
                var first=Vector3.Distance(actual,raw)*1000;
                var second=Vector3.Distance(actual,final)*1000;
                var turn=Quaternion.Angle(arm.hand.rotation,arm.hold.turn);
                var start=Quaternion.Angle(arm.hand.rotation,expected.turn);
                int clip=Motion ? Motion.Id : -1;
                var u=Gear.Unslung;
                float grasp=!Gear.Reaching ? 0 : i==0 ? EaseBelt(.074f,.56f,u) : EaseBelt(.526f,.962f,u);
                var forward=Gear.Stock.forward;
                var grip=Gear.Stock.position;
                var slide=Vector3.Dot(actual-raw,forward);
                var side=1000*(actual-raw-forward*slide).magnitude;
                var distance=1000*Vector3.Distance(arm.target,actual);
                csv.Write(FormattableString.Invariant($"{frame},{actor},{(i==0 ? "R" : "L")},{Gear.AtRest},{Gear.Unslung:F4},{Gear.CarryWeight:F4},{arm.active},{clip}"));
                csv.Write(FormattableString.Invariant($",{first:F3},{second:F3},{turn:F3},{start:F3},{actual.x:F5},{actual.y:F5},{actual.z:F5}"));
                csv.Write(FormattableString.Invariant($",{final.x:F5},{final.y:F5},{final.z:F5},{raw.x:F5},{raw.y:F5},{raw.z:F5}"));
                csv.Write(FormattableString.Invariant($",{Gear.Reaching},{grasp:F5},{slide*1000:F3},{side:F3},{distance:F3}"));
                csv.Write(FormattableString.Invariant($",{grip.x:F5},{grip.y:F5},{grip.z:F5},{forward.x:F5},{forward.y:F5},{forward.z:F5}"));
                var palm=actual+arm.hand.rotation*arm.pad;
                var upper=arm.upper.position;
                var elbow=arm.fore.position;
                csv.Write(FormattableString.Invariant($",{upper.x:F5},{upper.y:F5},{upper.z:F5},{elbow.x:F5},{elbow.y:F5},{elbow.z:F5}"));
                csv.WriteLine(FormattableString.Invariant($",{palm.x:F5},{palm.y:F5},{palm.z:F5}"));
            }
        }
    }

    internal sealed partial class VoyageMotion
    {
        // An older turn is saved between movements. Only a zero lag means
        // WatchSteel evaluated this pose. The correction is in root space.
        internal void FilmGuard(StreamWriter ledger)
        {
            var q=checkedTurn;
            var p=checkedShift;
            var r=root ? root.rotation : Quaternion.identity;
            ledger.Write(FormattableString.Invariant($",{Time.frameCount-guardedAt},{highGuard:F5},{q.x:F6},{q.y:F6},{q.z:F6},{q.w:F6}"));
            ledger.WriteLine(FormattableString.Invariant($",{p.x:F6},{p.y:F6},{p.z:F6},{r.x:F6},{r.y:F6},{r.z:F6},{r.w:F6}"));
        }
    }

    internal sealed partial class PirateModel
    {
        internal Transform FilmWeapon=>uniform ? (uniform.Held ? uniform.Held.transform : null)
            : blade && blade.gameObject.activeInHierarchy ? blade : musket;
    }
}
#endif
