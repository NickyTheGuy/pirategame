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
            StreamWriter steel,surfaces,crosses,angles;
            readonly List<(string name,int start,int end)> windows=new();
            readonly List<(string name,PirateModel body)> targets=new();
            bool hazards;
            Mesh snapshot;
            readonly List<Vector3> surfacePoints=new(5000);
            readonly List<int> indices=new(18000);

            void StartSteel(string[] args)
            {
                steel=new StreamWriter("PG-Test-steel.csv");
                angles=new StreamWriter("PG-Test-angle.csv");
                angles.WriteLine("frame,external,width,height,fov,cx,cy,cz,fx,fy,fz,ux,uy,uz");
                steel.WriteLine("frame,actor,action,active,attack,trail,contact,mode,weapon,rootX,rootY,rootZ,edgeX,edgeY,edgeZ,tipX,tipY,tipZ,shoulderX,shoulderY,shoulderZ,muzzleX,muzzleY,muzzleZ");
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
                    if(!t || !t.gameObject.activeInHierarchy) continue;
                    if(!edges.TryGetValue(t,out var w)) edges.Add(t,w=new Steel(t));
                    if(!w.Blade && !w.shoulder && !w.muzzle) continue;
                    bool tracking=a.Player!=null ? a.Player.Display.FilmTrail : a.Body.FilmTrail;
                    var contact=a.Player!=null ? a.Player.Contact : a.Body.Contact;
                    var mode=local ? "eye" : "world";
                    var mark=!contact.Fresh ? "" : contact.Defending ? "defend" : "strike";
                    steel.Write($"{frame},{a.Name},{Move(a)},{(a.Active ? 1 : 0)},{(a.Attacking ? 1 : 0)},{(tracking ? 1 : 0)},{mark},{mode},{w.name}");
                    steel.WriteLine(XYZ(t.position)+Landmark(w.edge)+Landmark(w.tip)+Landmark(w.shoulder)+Landmark(w.muzzle));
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
                    if((line.owner[0]=='W')!=(subject[0]=='W') ||
                        line.owner==subject && line.section=="stock") continue;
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
                target.Root.GetComponentsInChildren<Renderer>(false,parts);
                foreach(var r in parts)
                {
                    if(!r.enabled || r.forceRenderingOff || tool && r.transform.IsChildOf(tool)) continue;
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

            void EndSteel()
            {
                steel?.Dispose();
                angles?.Dispose();
                surfaces?.Dispose();
                crosses?.Dispose();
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
    internal sealed partial class PirateModel
    {
        internal Transform FilmWeapon=>uniform ? (uniform.Held ? uniform.Held.transform : null)
            : blade && blade.gameObject.activeInHierarchy ? blade : musket;
    }
}
#endif
