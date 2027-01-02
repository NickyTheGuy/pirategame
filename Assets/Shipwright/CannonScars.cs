using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PirateGame.Shipwright
{
    // Classic patrol models use cut meshes with shared paint. The fitted
    // fleet shades its breaks directly in StrikeWood. Never bridge a gap
    // with an opaque patch or give the extra surface detail a collider.
    internal sealed class CannonScars
    {
        const int Limit=32;
        readonly MeshRenderer[] marks=new MeshRenderer[Limit];
        readonly MaterialPropertyBlock paint=new();
        readonly Transform root;
        Material material;

        internal CannonScars(Transform model)=>root=model;

        internal void Show(List<PlankDamage.Break> cuts)
        {
            int used=0;
            for(int i=cuts.Count-1;i>=0 && used<Limit;i--)
            {
                var cut=cuts[i];
                // Upper rails already lose whole boards, right up to the cap.
                if(cut.notch.Rail) continue;
                var renderer=marks[used];
                if(!renderer)
                {
                    if(!material) material=new Material(Resources.Load<Shader>("CannonScar"));
                    var patch=new GameObject("Cannon splinters");
                    patch.transform.SetParent(root,false);
                    patch.AddComponent<MeshFilter>().sharedMesh=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
                    renderer=marks[used]=patch.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial=material;
                    renderer.shadowCastingMode=ShadowCastingMode.Off;
                    renderer.receiveShadows=false;
                }
                used++;
                var t=renderer.transform;
                t.SetLocalPositionAndRotation(cut.point,cut.axes);
                t.localScale=new Vector3(2*cut.Width+1.34f,2*cut.Height+.62f,.36f);
                var grain=TimberVariation.Grain(cut.seed,cut.point);
                paint.SetVector("_Bore",new Vector4(cut.Width,cut.Height,grain.x,grain.y));
                renderer.SetPropertyBlock(paint);
                renderer.enabled=true;
            }
            for(int i=used;i<Limit && marks[i];i++) marks[i].enabled=false;
        }

        internal void Close()
        {
            foreach(var mark in marks) if(mark) Object.Destroy(mark.gameObject);
            if(material) Object.Destroy(material);
        }
    }
}
