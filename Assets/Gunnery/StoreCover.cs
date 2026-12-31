using System.IO;
using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PirateGame.Gunnery
{
    // One probe per type in the range's private physics scene. The asset uses
    // two-sided faces. Keep both windings for rays arriving from either beam.
    internal sealed class StoreCover
    {
        readonly PhysicsScene geometry;
        readonly Mesh[] parts;
        readonly Bounds[] bounds;
        readonly int[] masks;

        internal StoreCover(Scene scene)
        {
            geometry=scene.GetPhysicsScene();
            using var file=new BinaryReader(new MemoryStream(DockModel.Unpack(DockModel.Source("DeckStores"))));
            int layers=file.ReadInt32(), size=file.ReadInt32(), kinds=file.ReadInt32();
            file.BaseStream.Position+=layers*size*size*4;
            parts=new Mesh[kinds];
            bounds=new Bounds[kinds];
            masks=new int[kinds];
            for(int i=0;i<kinds;i++)
            {
                int layer=(StorePlan.Kind)i switch
                {
                    StorePlan.Kind.Barrel=>8, StorePlan.Kind.PinRail=>9, StorePlan.Kind.Canvas=>10, _=>0
                };
                if(layer==0)
                {
                    int vertices=file.ReadInt32(), indices=file.ReadInt32();
                    file.BaseStream.Position+=vertices*20+indices*2;
                    continue;
                }
                var part=parts[i]=DeckStores.ReadPart(file);
                var faces=part.triangles;
                int n=faces.Length;
                System.Array.Resize(ref faces,2*n);
                for(int j=0;j<n;j++) faces[n+j]=faces[n-j-1];
                part.triangles=faces;
                var probe=new GameObject(((StorePlan.Kind)i)+" cover") { layer=layer };
                SceneManager.MoveGameObjectToScene(probe,scene);
                var collider=probe.AddComponent<MeshCollider>();
                collider.sharedMesh=part;
                bounds[i]=part.bounds;
                masks[i]=1<<layer;
            }
        }

        internal void Close()
        {
            foreach(var part in parts) if(part) Object.Destroy(part);
        }

        bool Cast(in StorePlan.Item item,Vector3 start,Vector3 direction,float reach,float radius,
            out RaycastHit hit)
        {
            hit=default;
            int i=(int)item.kind;
            var inverse=Quaternion.Inverse(item.rotation);
            var ray=new Ray(inverse*(start-item.at)/item.scale,inverse*direction);
            float distance=reach/item.scale;
            var box=bounds[i];
            if(radius>0) box.Expand(2*radius/item.scale);
            // A short cannon step can start inside the box but outside the
            // curved staves. Its exit from the box can be several ticks away.
            if(!box.Contains(ray.origin) && (!box.IntersectRay(ray,out float t) || t>distance)) return false;
            if(radius>0)
                return geometry.SphereCast(ray.origin,radius/item.scale,ray.direction,out hit,distance,
                    masks[i],QueryTriggerInteraction.Ignore);
            return geometry.Raycast(ray.origin,ray.direction,out hit,distance,masks[i],QueryTriggerInteraction.Ignore);
        }

        internal PistolSurface Trace(StorePlan plan,uint broken,Vector3 eye,Vector3 direction,
            ref float reach,out Vector3 normal) => Trace(plan,broken,eye,direction,ref reach,out normal,out _);

        internal PistolSurface Trace(StorePlan plan,uint broken,Vector3 eye,Vector3 direction,
            ref float reach,out Vector3 normal,out uint bit)
        {
            bit=0;
            normal=default;
            var surface=PistolSurface.Air;
            foreach(var item in plan.Items)
            {
                if(item.bit==0 || (item.bit&broken)!=0) continue;
                if(!Cast(item,eye,direction,reach,0,out var hit)) continue;
                reach=hit.distance*item.scale;
                normal=item.rotation*hit.normal;
                bit=item.bit;
                surface=item.kind==StorePlan.Kind.Canvas ? PistolSurface.Cloth : PistolSurface.Wood;
            }
            return surface;
        }

        internal uint Smash(StorePlan plan,uint broken,Vector3 from,Vector3 to)
        {
            var travel=to-from;
            float distance=travel.magnitude;
            if(distance<.00001f) return broken;
            var direction=travel/distance;
            foreach(var item in plan.Items)
            {
                if(item.bit==0 || (item.bit&broken)!=0) continue;
                if((from-item.at).sqrMagnitude>(distance+2)*(distance+2)) continue;
                if(Cast(item,from,direction,distance,PatrolRange.Radius,out _)) broken|=item.bit;
            }
            return broken;
        }
    }
}
