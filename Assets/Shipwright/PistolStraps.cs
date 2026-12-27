using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Shipwright
{
    // A rigid accessory on the reference Chest joint. Both wardrobe paths use
    // this joint. Inspection uses the identical geometry in its bind pose.
    internal sealed partial class PirateModel
    {
        sealed class Mounting
        {
            internal readonly Mesh Leather;
            internal readonly Matrix4x4 Basis;
            internal readonly Matrix4x4[] Seats;
            internal Mounting(Transform shape,int count)
            {
                Leather=shape.GetComponent<MeshFilter>().sharedMesh;
                Basis=shape.localToWorldMatrix;
                Seats=new Matrix4x4[count];
                for(int i=0;i<count;i++)
                {
                    Vector3 Marker(string name) => shape.Find(count+name+i).position;
                    var grip=Marker("Grip");
                    var turn=Quaternion.LookRotation(Marker("Nose")-grip,Marker("Sight")-grip);
                    Seats[i]=Matrix4x4.TRS(grip,turn,Vector3.one);
                }
            }
        }

        // Use the same Third-person gun, grain and grip axes as FirearmView.
        // Cache immutable meshes only. The display never owns a weapon state.
        sealed class Sidearm
        {
            internal readonly MeshFilter[] Parts;
            internal readonly Matrix4x4[] Local;
            internal readonly Material Paint;
            internal readonly Texture Grain;
            internal Sidearm(Item item)
            {
                string path="Pistols/"+ItemArt.FirearmAsset(item);
                Grain=Resources.Load<Texture>(path);
                Paint=Finish();
                Paint.SetTexture("_Grain",Grain);
                var gun=Resources.Load<GameObject>(path+"Far").transform;
                var axis=gun.Find("Forward").position-gun.position;
                var turn=Quaternion.LookRotation(axis,gun.Find("Up").position-gun.position);
                var basis=Matrix4x4.TRS(gun.position,turn,Vector3.one*axis.magnitude).inverse;
                Parts=gun.GetComponentsInChildren<MeshFilter>();
                Local=System.Array.ConvertAll(Parts,p=>basis*p.transform.localToWorldMatrix);
            }
        }

        static readonly Mounting[,] fittings=new Mounting[Names.Length,Inventory.HolsterKeys];
        static readonly System.Collections.Generic.Dictionary<Item,Sidearm> arms=new();
        static Material leather;
        static Material Finish() => new(Resources.Load<Shader>("Pistols/Flintlock")) {
            hideFlags=HideFlags.HideAndDontSave };

        static Mounting Fitting(int type,int count)
        {
            if(fittings[type,count-1]==null)
            {
                var asset=Resources.Load<GameObject>("Straps/"+Names[type]);
                fittings[type,count-1]=new Mounting(asset.transform.Find("Strap"+count),count);
            }
            return fittings[type,count-1];
        }

        static Sidearm PistolFor(Item kind)
        {
            if(!arms.TryGetValue(kind,out var gun)) arms[kind]=gun=new Sidearm(kind);
            return gun;
        }

        static void DrawStrap(int role,ushort strap,Matrix4x4 model,CommandBuffer draw,
            Material shader,MaterialPropertyBlock props)
        {
            int count=strap&7;
            if(count==0) return;
            var fit=Fitting(role,count);
            props.SetFloat("_Saddlery",1);
            props.SetTexture("_MainTex",Texture2D.whiteTexture);
            draw.DrawMesh(fit.Leather,model*fit.Basis,shader,0,0,props);
            for(int i=0;i<count;i++)
            {
                var item=Inventory.Seated(strap,i);
                if(item==Item.Empty) continue;
                var gun=PistolFor(item);
                props.SetTexture("_MainTex",gun.Grain);
                for(int j=0;j<gun.Parts.Length;j++)
                    draw.DrawMesh(gun.Parts[j].sharedMesh,model*fit.Seats[i]*gun.Local[j],shader,0,0,props);
            }
            props.SetFloat("_Saddlery",0);
            props.SetTexture("_MainTex",Texture2D.whiteTexture);
        }

        internal ushort WornStrap { get; private set; }
        Transform carrier;
        GameObject[] seated;

        static void Remove(GameObject part)
        {
            if(!part) return;
            part.SetActive(false);
            Object.Destroy(part);
        }

        Transform Piece(Transform parent,string label,Matrix4x4 basis,Mesh mesh=null,Material paint=null)
        {
            var obj=new GameObject(label) {layer=body.gameObject.layer};
            var t=obj.transform;
            t.SetParent(parent,false);
            t.SetLocalPositionAndRotation(basis.GetColumn(3),basis.rotation);
            t.localScale=basis.lossyScale;
            if(mesh)
            {
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=obj.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=paint;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
            return t;
        }

        void FitStrap(ushort strap)
        {
            if(strap==WornStrap) return;
            int count=strap&7;
            bool change=count!=(WornStrap&7);
            if(change && carrier) Remove(carrier.gameObject);
            if(count>0)
            {
                var fit=Fitting(role,count);
                if(change)
                {
                    if(!leather) leather=Finish();
                    // Derive this offset from the untouched rest rig even if
                    // equipment changes halfway through a crouch or a swing.
                    var reference=Template(role);
                    var bind=System.Array.Find(reference.GetComponentInChildren<SkinnedMeshRenderer>().bones,
                        b=>b.name=="Chest");
                    carrier=Piece(chest.bone,"Pistol strap",bind.worldToLocalMatrix*reference.transform.localToWorldMatrix);
                    Piece(carrier,fit.Leather.name,fit.Basis,fit.Leather,leather);
                    seated=new GameObject[count];
                }
                for(int i=0;i<count;i++)
                {
                    var item=Inventory.Seated(strap,i);
                    if(!change && item==Inventory.Seated(WornStrap,i)) continue;
                    Remove(seated[i]);
                    if(item==Item.Empty) continue;
                    var gun=PistolFor(item);
                    var seat=Piece(carrier,"Seat "+(i+1),fit.Seats[i]);
                    seated[i]=seat.gameObject;
                    for(int j=0;j<gun.Parts.Length;j++)
                        Piece(seat,gun.Parts[j].name,gun.Local[j],gun.Parts[j].sharedMesh,gun.Paint);
                }
            }
            WornStrap=strap;
        }
    }
}
