using PirateGame.Shipwright;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Gunnery
{
    // A point on the actual struck object at the moment of contact. Ship -1
    // is our deck. A rotating gun uses its bore frame instead of deck space.
    internal struct ImpactAnchor : INetworkSerializeByMemcpy
    {
        internal int Ship, Barrel, Code, Generation;
        internal uint Store;
        internal Vector3 Point, Normal;
        internal bool Present => Normal.sqrMagnitude>.5f;

        internal static ImpactAnchor At(FirearmContact hit,Ocean.Frame frame,PatrolRange range,
            GunBattery battery,int tier)
        {
            if(hit.Surface is not (PistolSurface.Wood or PistolSurface.Metal or PistolSurface.Cloth))
                return default;
            var mark=new ImpactAnchor { Ship=hit.Ship, Barrel=hit.Barrel, Store=hit.Store,
                Point=hit.Point, Normal=hit.Normal, Code=tier };
            if(hit.Ship>=0)
            {
                ref var ship=ref range.Brigs[hit.Ship];
                var pose=ship.At(frame.Time);
                var inverse=Quaternion.Inverse(pose.rotation);
                mark.Code=ship.Code;
                mark.Generation=ship.Generation;
                mark.Point=inverse*(frame.ToWorld(hit.Point)-pose.position);
                mark.Normal=inverse*(frame.Rotation*hit.Normal);
            }
            else if(hit.Barrel>=0)
            {
                ref var gun=ref battery.Guns[hit.Barrel];
                var inverse=Quaternion.Inverse(battery.Axis(hit.Barrel,gun.Traverse,gun.Elevation));
                mark.Point=inverse*(hit.Point-battery.Centre(hit.Barrel));
                mark.Normal=inverse*hit.Normal;
            }
            return mark;
        }
    }

    public sealed partial class GunView
    {
        // Cosmetic only. Pool across the whole voyage, independent of the
        // shooter's weapon and the short-lived smoke and splinter effects.
        const int MarkLimit=48;
        sealed class Imprint
        {
            internal MeshRenderer Display;
            internal ImpactAnchor Hit;
            internal HullDamage Hull;
            internal float ShowAt;
        }
        readonly Imprint[] imprints=new Imprint[MarkLimit];
        Material impactMaterial;
        MaterialPropertyBlock impactPaint;
        int nextMark;
        internal int ImpactCount { get; private set; }
        internal ImpactAnchor LatestImpact => imprints[(nextMark+MarkLimit-1)%MarkLimit].Hit;
        internal Transform LatestStamp => imprints[(nextMark+MarkLimit-1)%MarkLimit].Display.transform;

        Transform Receiver(in ImpactAnchor hit)
        {
            if(hit.Ship>=0)
            {
                ref var state=ref session.Range.Brigs[hit.Ship];
                return state.Code==hit.Code && state.Generation==hit.Generation &&
                    (state.BrokenStores&hit.Store)==0 ? brigs[hit.Ship].ship : null;
            }
            if(session.PirateTier!=hit.Code || (session.Range.JackalHull.BrokenStores&hit.Store)!=0)
                return null;
            // The player deck is already the presentation frame. The imported
            // Jackal mesh has its own axis correction, unlike the patrol roots.
            if(hit.Barrel<0)return transform;
            return hit.Barrel<mounts.Length && session.Battery.Installed(hit.Barrel) ?
                mounts[hit.Barrel].pivot : null;
        }

        internal void MarkImpact(in ImpactAnchor hit,PistolSurface surface,bool musket)
        {
            if(hit.Ship>=brigs.Length || hit.Ship< -1 || !hit.Present)return;
            var root=Receiver(hit);
            if(!root)return;
            if(!impactMaterial)
            {
                impactMaterial=new Material(Resources.Load<Shader>("FlintlockImpact"));
                impactPaint=new MaterialPropertyBlock();
            }
            var slot=imprints[nextMark]??=new Imprint();
            nextMark=(nextMark+1)%MarkLimit;
            if(!slot.Display)
            {
                var node=Node(root,"Flintlock impact").gameObject;
                node.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                slot.Display=node.AddComponent<MeshRenderer>();
                slot.Display.sharedMaterial=impactMaterial;
                slot.Display.shadowCastingMode=ShadowCastingMode.Off;
                slot.Display.receiveShadows=false;
            }
            var stamp=slot.Display.transform;
            stamp.SetParent(root,false);
            // Splinters follow the run of deck planks and the hull strakes.
            bool strake=hit.Point.y<1.5f && Mathf.Abs(hit.Normal.x)>.68f;
            var up=strake || Mathf.Abs(hit.Normal.y)>.8f ? Vector3.forward : Vector3.up;
            stamp.SetLocalPositionAndRotation(hit.Point,Quaternion.LookRotation(hit.Normal,up));
            // The moving gun uses a conservative box around its turned barrel.
            stamp.localScale=new Vector3(.32f,.32f,hit.Barrel>=0 ? .38f : .084f);
            float seed=Mathf.Repeat(Vector3.Dot(hit.Point,new Vector3(57.3f,91.7f,13.1f)),31);
            float kind=surface==PistolSurface.Metal ? 1 : surface==PistolSurface.Cloth ? 2 : 0;
            bool fitted=hit.Ship<0 ? !session.OnJackal : session.Range.Brigs[hit.Ship].Plan!=null;
            float projection=hit.Barrel>=0 ? 1 : hit.Store!=0 || surface==PistolSurface.Cloth || fitted ? -1 : 0;
            impactPaint.SetVector("_Strike",new Vector4(seed,musket ? .014f : .011f,kind,projection));
            slot.Display.SetPropertyBlock(impactPaint);
            slot.Display.enabled=false;
            slot.Hit=hit;
            slot.Hull=session.Hull;
            slot.ShowAt=Time.time+GunEffects.FlashAt;
            ImpactCount++;
        }

        void UpdateImpacts()
        {
            if(!impactMaterial)return;
            foreach(var slot in imprints)
            {
                if(slot==null || slot.Hull==null)continue;
                if(!slot.Display || !session.Playing || session.Hull!=slot.Hull ||
                    slot.Display.transform.parent!=Receiver(slot.Hit))
                {
                    if(slot.Display)slot.Display.enabled=false;
                    slot.Hull=null;
                }
                else if(!slot.Display.enabled && Time.time>=slot.ShowAt)slot.Display.enabled=true;
            }
        }

        void CloseImpacts()
        {
            foreach(var slot in imprints)
                if(slot!=null && slot.Display) Destroy(slot.Display.gameObject);
            if(impactMaterial)Destroy(impactMaterial);
        }
    }
}
