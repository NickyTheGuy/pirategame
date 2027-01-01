using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Gunnery
{
    // All 53 fittings on DeckCannon use the same material. Share the geometry
    // of each rigid assembly across the battery. The two barrel pieces still
    // pivot separately from the carriage and keep their fitted trunnion pose.
    internal sealed class CarriageModel
    {
        internal static readonly Vector3 Rear=new(0,.678f,.014f), Front=new(0,.678f,-2.686f);

        sealed class Assembly
        {
            readonly List<CombineInstance> fittings=new();
            readonly List<Bounds> bounds=new();
            internal readonly Mesh mesh=new();

            internal void Add(MeshRenderer part,Vector3 axle)
            {
                var t=part.transform;
                var source=part.GetComponent<MeshFilter>().sharedMesh;
                var local=Matrix4x4.TRS(t.localPosition-axle,t.localRotation,t.localScale);
                fittings.Add(new CombineInstance { mesh=source, transform=local });
                bounds.Add(part.localBounds);
            }

            internal void Build(string name,Mesh trim)
            {
                // Decorative work is not another target for the aiming ray.
                fittings.Add(new CombineInstance { mesh=trim, transform=Matrix4x4.identity });
                mesh.name=name;
                mesh.CombineMeshes(fittings.ToArray());
                fittings.RemoveAt(fittings.Count-1);
                mesh.UploadMeshData(true);
            }

            internal MeshRenderer Draw(Transform parent,Material material)
            {
                var item=parent.gameObject;
                item.AddComponent<MeshFilter>().sharedMesh=mesh;
                var part=item.AddComponent<MeshRenderer>();
                part.sharedMaterial=material;
                return part;
            }

            // Target the old per-fitting world AABBs, including the open gaps
            // between wheels. The drawing bounds alone fill in those gaps.
            internal bool Hit(Ray ray,Transform parent)
            {
                var world=parent.localToWorldMatrix;
                for(int i=0;i<bounds.Count;i++)
                {
                    var box=bounds[i];
                    var m=world*fittings[i].transform;
                    var e=box.extents;
                    box.center=m.MultiplyPoint3x4(box.center);
                    box.extents=new Vector3(
                        Mathf.Abs(m.m00)*e.x+Mathf.Abs(m.m01)*e.y+Mathf.Abs(m.m02)*e.z,
                        Mathf.Abs(m.m10)*e.x+Mathf.Abs(m.m11)*e.y+Mathf.Abs(m.m12)*e.z,
                        Mathf.Abs(m.m20)*e.x+Mathf.Abs(m.m21)*e.y+Mathf.Abs(m.m22)*e.z);
                    if(box.IntersectRay(ray))return true;
                }
                return false;
            }

            internal void Close()=>Release(mesh);
        }

        readonly Assembly stock=new(), front=new(), rear=new();
        readonly List<MeshRenderer> bore=new();
        readonly Material iron;
        readonly Mesh[] castings=new Mesh[3];
        readonly int barrelIndex;
        static void Release(Mesh mesh)
        {
            if(Application.isPlaying) Object.Destroy(mesh);
            else Object.DestroyImmediate(mesh);
        }
        readonly MaterialPropertyBlock instances;

        internal CarriageModel()
        {
            var parts=Resources.Load<GameObject>("DeckCannon").GetComponentsInChildren<MeshRenderer>();
            iron=parts[0].sharedMaterial;
            // URP would otherwise prefer one SRP Batcher draw per fitting.
            // An empty block selects instancing without overriding the paint.
            if(iron.enableInstancing && SystemInfo.supportsInstancing)
                instances=new MaterialPropertyBlock();
            foreach(var part in parts)
            {
                var pos=part.transform.localPosition;
                if(GunView.BarrelPart(part.name))
                {
                    if(part.name=="Cannon") barrelIndex=bore.Count;
                    bore.Add(part);
                }
                else if(part.name.StartsWith("Wheel") || (part.name.StartsWith("Screw") && Mathf.Abs(pos.x)>1.5f))
                {
                    if(pos.z < -1.3f) front.Add(part,Front);
                    else rear.Add(part,Rear);
                }
                else stock.Add(part,Vector3.zero);
            }
            var hardware=new GunFinish();
            hardware.Cheeks();
            var cheeks=hardware.Make();
            stock.Build("Gun carriage",cheeks);
            Release(cheeks);
            hardware=new GunFinish();
            hardware.Trucks();
            var trucks=hardware.Make();
            front.Build("Muzzle trucks",trucks);
            rear.Build("Breech trucks",trucks);
            Release(trucks);
        }

        // The three fittings share an authored trunnion and differ in
        // girth. Keep the original mesh and its targeting bounds intact.
        Mesh Casting(Vector3 scale)
        {
            int index=scale.y<1 ? 0 : scale.y>1 ? 2 : 1;
            if(castings[index]) return castings[index];
            var barrel=bore[barrelIndex];
            var source=barrel.GetComponent<MeshFilter>().sharedMesh;
            var detail=new GunFinish();
            detail.Barrel(index==0,index==2);
            var bands=detail.Make();
            var mesh=new Mesh { name=index==0 ? "Swivel gun" : index==2 ? "Carronade" : "Long gun" };
            mesh.CombineMeshes(new[] {
                new CombineInstance { mesh=source,transform=Matrix4x4.identity },
                new CombineInstance { mesh=bands,transform=barrel.transform.worldToLocalMatrix }
            });
            mesh.bounds=source.bounds;
            mesh.UploadMeshData(true);
            Release(bands);
            return castings[index]=mesh;
        }

        internal void Refit(MeshRenderer[] guns,Vector3 scale)
        {
            guns[barrelIndex].GetComponent<MeshFilter>().sharedMesh=Casting(scale);
        }

        internal void Inspect(CommandBuffer commands,Matrix4x4 carriage,Matrix4x4 barrel,Vector3 scale,
            Material hull,MaterialPropertyBlock props)
        {
            props.SetTexture("_MainTex",iron.mainTexture);
            commands.DrawMesh(stock.mesh,carriage,hull,0,0,props);
            commands.DrawMesh(front.mesh,carriage*Matrix4x4.Translate(Front),hull,0,0,props);
            commands.DrawMesh(rear.mesh,carriage*Matrix4x4.Translate(Rear),hull,0,0,props);
            for(int i=0;i<bore.Count;i++)
            {
                var piece=bore[i];
                var mesh=i==barrelIndex ? Casting(scale) : piece.GetComponent<MeshFilter>().sharedMesh;
                commands.DrawMesh(mesh,barrel*piece.localToWorldMatrix,hull,0,0,props);
            }
        }

        internal MeshRenderer[] Fit(GunTackle tackle,Transform barrel)
        {
            stock.Draw(tackle.Model,iron).SetPropertyBlock(instances);
            front.Draw(tackle.Front,iron).SetPropertyBlock(instances);
            rear.Draw(tackle.Rear,iron).SetPropertyBlock(instances);
            var parts=new MeshRenderer[bore.Count];
            for(int i=0;i<parts.Length;i++)
            {
                parts[i]=Object.Instantiate(bore[i],tackle.Model,false);
                parts[i].transform.SetParent(barrel,true);
                parts[i].SetPropertyBlock(instances);
            }
            return parts;
        }

        internal bool Hit(Ray ray,GunTackle tackle,MeshRenderer[] barrel)
        {
            foreach(var part in barrel)
                if(part.bounds.IntersectRay(ray))return true;
            return stock.Hit(ray,tackle.Model) || front.Hit(ray,tackle.Front) || rear.Hit(ray,tackle.Rear);
        }

        internal void Close()
        {
            stock.Close();
            front.Close();
            rear.Close();
            foreach(var mesh in castings) if(mesh) Release(mesh);
        }
    }
}
