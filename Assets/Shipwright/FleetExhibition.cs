using System.Collections.Generic;
using PirateGame.Gunnery;
using UnityEngine;
using Object=UnityEngine.Object;

namespace PirateGame.Shipwright
{
    // Peaceful moorings use the same uniforms, weapons and posts as the live
    // watch. Share a baked standing pose per outfit instead of running 900 rigs.
    internal sealed class FleetExhibition
    {
        readonly Dictionary<(string,int,PatrolRange.WatchRole),Transform> poses=new();
        readonly Dictionary<DockModel,Transform> crews=new();
        readonly List<Mesh> baked=new();
        internal int Total {get;private set;}

        Transform Standing(string fleet,int tier,PatrolRange.WatchRole role)
        {
            int grade=(tier-1)/3+1;
            var key=(fleet,grade,role);
            if(poses.TryGetValue(key,out var stored)) return stored;
            var actor=new PirateModel(PirateModel.British(role),null,grade*4+(int)role,
                duty:role,shipTier:tier,fleet:fleet);
            actor.Kit.automaticDistance=false;
            actor.Kit.SetDistant(true);
            actor.Follow(new WatchPose{Action=TaskAtSea.Ready},1,.02f,default,true,
                weapon:role==PatrolRange.WatchRole.Rifleman ? PatrolRange.Firearm(true,grade) : Item.Empty);
            actor.Wardrobe.Resolve();
            var pose=new GameObject(fleet+" "+role).transform;
            pose.gameObject.SetActive(false);
            pose.localScale=actor.Root.localScale;
            float top=float.NegativeInfinity,bottom=float.PositiveInfinity;
            foreach(var r in actor.Root.GetComponentsInChildren<Renderer>())
            {
                if(!r.enabled || r.forceRenderingOff) continue;
                Mesh mesh;
                if(r is SkinnedMeshRenderer skin)
                {
                    if(!skin.sharedMesh) continue;
                    mesh=new Mesh();
                    skin.BakeMesh(mesh,true);
                    baked.Add(mesh);
                }
                else if(r is MeshRenderer && r.TryGetComponent<MeshFilter>(out var filter)) mesh=filter.sharedMesh;
                else continue;
                var part=new GameObject(r.name).transform;
                part.SetParent(pose,false);
                var relative=actor.Root.worldToLocalMatrix*r.transform.localToWorldMatrix;
                part.SetLocalPositionAndRotation(relative.GetColumn(3),relative.rotation);
                part.localScale=relative.lossyScale;
                // The body mask leaves out skin under the uniform. Measure
                // the baked head and boots in the same space, without hats or weapons.
                if(r is SkinnedMeshRenderer && (r.name=="Body" || r.name=="FleetUniform"))
                {
                    var bounds=mesh.bounds;
                    var m=part.localToWorldMatrix;
                    float y=m.MultiplyPoint3x4(bounds.center).y;
                    var e=bounds.extents;
                    float half=Mathf.Abs(m.m10)*e.x+Mathf.Abs(m.m11)*e.y+Mathf.Abs(m.m12)*e.z;
                    if(r.name=="Body")top=y+half;
                    else bottom=y-half;
                }
                part.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                var drawing=part.gameObject.AddComponent<MeshRenderer>();
                drawing.sharedMaterials=r.sharedMaterials;
                drawing.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                if(r.HasPropertyBlock()){
                    var block=new MaterialPropertyBlock();
                    r.GetPropertyBlock(block);
                    drawing.SetPropertyBlock(block);
                }
            }
            float height=top-bottom;
            if(!(height>=1.3f && height<=3))throw new System.InvalidOperationException("Display sailor scale "+height);
            actor.Root.gameObject.SetActive(false);
            Object.Destroy(actor.Root.gameObject);
            return poses[key]=pose;
        }

        internal void Muster(DockModel model,int code,PatrolRange range)
        {
            var deck=new GameObject("Display watch").transform;
            deck.SetParent(model.Root,false);
            deck.gameObject.SetActive(false);
            crews.Add(model,deck);
            var plan=WarshipPlan.Get(code);
            int tier=code%10;
            void Place(Vector3 at,PatrolRange.WatchRole role)
            {
                var pose=Standing(code>10 ? "Spanish" : "British",tier,role);
                var hand=Object.Instantiate(pose,deck,false);
                hand.SetLocalPositionAndRotation(at,Quaternion.Euler(0,role==PatrolRange.WatchRole.Captain ? 0 : at.x<0 ? -90 : 90,0));
                hand.gameObject.SetActive(true);
                Total++;
            }
            if(plan!=null)
                foreach(var post in plan.posts)
                    Place(post.at+Vector3.up*(model.Waterline-plan.water),post.role);
            else
            {
                var watch=range.Watch[(tier-1)*2];
                for(int i=0;i<watch.Length;i++) Place(PatrolRange.Post(tier-1,i),watch[i].Role);
            }
        }

        internal void Show(DockModel model,float range)
        {
            var deck=crews[model].gameObject;
            bool show=range<115;
            if(deck.activeSelf!=show)deck.SetActive(show);
        }

        internal void Dispose()
        {
            foreach(var pose in poses.Values) if(pose) Object.Destroy(pose.gameObject);
            foreach(var mesh in baked) Object.Destroy(mesh);
            crews.Clear();
            poses.Clear();
            baked.Clear();
            Total=0;
        }
    }
}
