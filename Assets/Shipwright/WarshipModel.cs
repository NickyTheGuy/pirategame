using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PirateGame.Shipwright
{
    // See Tools/BakeWarships.py. A ship takes one draw, even with hundreds of carvings.
    internal sealed class WarshipModel : IDisposable
    {
        internal readonly Transform Root;
        internal readonly FleetRig Rig;
        internal readonly float Waterline;
        readonly Mesh mesh;
        internal readonly Mesh[] Probes;
        Texture2D exclusion;
        internal void DryHold(Material sea,WarshipPlan plan)
        {
            float bottom=-.25f;
            foreach(var deck in plan.decks) bottom=Mathf.Min(bottom,deck.y-.25f);
            if(!exclusion) exclusion=FleetWater.Shell(Probes[0],plan.length,bottom);
            FleetWater.Bind(sea,exclusion,"_PrizeWidths","_PrizeBounds",plan.length,bottom);
        }
        internal void Draw(in PatrolBrig ship,float range)
        {
            Detail(range);
            if(ship.Fore.Hits==fore && ship.Aft.Hits==aft) return;
            fore=ship.Fore.Hits;
            aft=ship.Aft.Hits;
            void Damage(string name,PatrolBrig.Sail sail)
            {
                var holes=new Vector4[4];
                for(int i=0;i<sail.Hits;i++)
                {
                    uint h=sail.Wound(i);
                    holes[i]=new Vector4((h>>16)-65,(h>>8&255)*.5f-12,(h&255)*.5f-64,1.55f);
                }
                paint.SetVectorArray(name+"Cuts",holes);
                paint.SetColor(name+"Cloth",sail.Health>0 ? Color.white : Color.clear);
            }
            Damage("_Fore",ship.Fore);
            Damage("_Main",ship.Aft);
        }
        int fore=-1,aft=-1;
        readonly Material paint;
        readonly Texture2DArray timber;
        readonly int full, reduced;
        bool distant;

        internal static byte[] Unpack(byte[] source)
        {
            using var zip = new GZipStream(new MemoryStream(source), CompressionMode.Decompress);
            var bytes = new byte[BitConverter.ToInt32(source,source.Length-4)];
            for (int i=0,n; i<bytes.Length; i+=n)
            {
                n=zip.Read(bytes,i,bytes.Length-i);
                if (n==0) throw new InvalidDataException("Truncated fleet mesh");
            }
            return bytes;
        }

        internal static byte[] Source(string key)
        {
            var asset=Resources.Load<TextAsset>("Warships/"+key);
            if (!asset) throw new FileNotFoundException(key);
            var bytes=asset.bytes;
            Resources.UnloadAsset(asset);
            return bytes;
        }

        internal WarshipModel(string name,byte[] data,Transform parent)
        {
            using var stream=new BinaryReader(new MemoryStream(data));
            int count=stream.ReadInt32();
            full=stream.ReadInt32();
            reduced=stream.ReadInt32();
            int width=stream.ReadInt32(), layers=stream.ReadInt32();
            Waterline=stream.ReadSingle();
            int start=24;
            Root=new GameObject(name).transform;
            Root.SetParent(parent,false);
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            {
                // The server only needs the four collision surfaces.
                start+=count*20+(full+reduced)*4+layers*width*width*4;
            }
            else
            {
                mesh=new Mesh {name=name};
                paint=new Material(Resources.Load<Shader>("Warships/Woodwork"));
                Rig=new FleetRig("Warships/Rig/"+name,paint,mesh,data,count,WarshipPlan.Get((name[0]=='S' ? 10 : 0)+name[1]-'0'));
                start+=count*20;
                mesh.SetIndexBufferParams(full+reduced,IndexFormat.UInt32);
                mesh.SetIndexBufferData(data,start,0,(full+reduced)*4);
                start+=(full+reduced)*4;
                mesh.subMeshCount=1;
                mesh.SetSubMesh(0,new SubMeshDescriptor(0,full));
                mesh.RecalculateBounds();
                timber=new Texture2DArray(width,width,layers,TextureFormat.RGBA32,true,false)
                    {name=name,anisoLevel=4,wrapMode=TextureWrapMode.Repeat};
                for(int j=0;j<layers;j++)
                {
                    timber.SetPixelData(data,0,j,start);
                    start+=width*width*4;
                }
                timber.Apply(true,true);
                paint.SetTexture("_Cloth",timber);
                Root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                Root.gameObject.AddComponent<MeshRenderer>().sharedMaterial=paint;
            }

            stream.BaseStream.Position=start;
            Probes=new Mesh[4];
            for(int i=0;i<Probes.Length;i++)
            {
                int n=stream.ReadInt32(),indices=stream.ReadInt32();
                if(n==0) continue;
                var probe=Probes[i]=new Mesh {name=name+" target "+i};
                probe.SetVertexBufferParams(n,new VertexAttributeDescriptor(VertexAttribute.Position));
                probe.SetVertexBufferData(stream.ReadBytes(n*12),0,0,n*12);
                probe.SetIndexBufferParams(indices,IndexFormat.UInt32);
                probe.SetIndexBufferData(stream.ReadBytes(indices*4),0,0,indices*4);
                probe.subMeshCount=1;
                probe.SetSubMesh(0,new SubMeshDescriptor(0,indices));
                probe.RecalculateBounds();
            }
        }

        internal void Detail(float range)
        {
            bool far=range>(distant ? 115 : 135);
            if (far==distant) return;
            distant=far;
            mesh.SetSubMesh(0,far ? new SubMeshDescriptor(full,reduced) : new SubMeshDescriptor(0,full));
            paint.SetFloat("_Distant",far ? 1 : 0);
        }

        public void Dispose()
        {
            if(Root)
            {
                Root.gameObject.SetActive(false);
                Object.Destroy(Root.gameObject);
            }
            Object.Destroy(mesh);
            Object.Destroy(exclusion);
            if(Probes!=null) foreach(var probe in Probes) Object.Destroy(probe);
            Object.Destroy(paint);
            Object.Destroy(timber);
        }
    }
}
