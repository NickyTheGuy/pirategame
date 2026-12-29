using System;
using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PirateGame.Shipwright
{
    // See Tools/BakeDock.py. A ship takes one draw, even with hundreds of carvings.
    internal sealed class DockModel : IDisposable
    {
        internal readonly Transform Root;
        internal readonly FleetRig Rig;
        internal MeshRenderer Stores;
        internal readonly float Waterline;
        readonly Mesh mesh;
        internal readonly Mesh[] Probes;
        internal void Cloth(FleetFit outfit)
        {
            for(int i=0;i<2;i++)
            {
                var tint=ShipFittings.Canvas(outfit.Sail(i));
                tint.a=outfit.Sail(i)!=Part.Empty && outfit.Damage[i].Health>0 ? 1 : 0;
                string key=i==0 ? "_Main" : "_Fore";
                paint.SetColor(key+"Cloth",tint);
                var holes=new Vector4[4];
                for(int j=0;j<outfit.Damage[i].Hits;j++)
                {
                    holes[j]=outfit.Tears[i,j];
                    holes[j].w=TornCanvas.Pirate;
                }
                paint.SetVectorArray(key+"Cuts",holes);
            }
        }
        readonly Material paint;
        Texture2DArray timber;
        readonly int full, reduced;
        bool distant;
        int horizon;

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
            var asset=Resources.Load<TextAsset>("Dock/"+key);
            if (!asset) throw new FileNotFoundException(key);
            var bytes=asset.bytes;
            Resources.UnloadAsset(asset);
            return bytes;
        }

        // Decode the display hull and its vertex bindings together off the
        // main thread. Both source assets are read on the Unity thread.
        internal static Task<(byte[] data,FleetRig rig)> DecodeDisplay(string key)
        {
            var compressed=Source(key);
            string path="Dock/Rig/"+key;
            var edits=FleetRig.Source(path);
            return Task.Run(()=>
            {
                var data=Unpack(compressed);
                return (data,new FleetRig(path,edits,data,BitConverter.ToInt32(data,0)));
            });
        }

        IEnumerator uploading;
        internal bool Prepare()
        {
            if(uploading==null) return true;
            if(uploading.MoveNext()) return false;
            uploading=null;
            return true;
        }

        internal DockModel(string name,byte[] data,Transform parent,string key,bool collisionOnly=false,FleetRig prepared=null)
        {
            using var stream=new BinaryReader(new MemoryStream(data));
            int count=stream.ReadInt32();
            full=stream.ReadInt32();
            reduced=stream.ReadInt32();
            int width=stream.ReadInt32(), layers=stream.ReadInt32();
            Waterline=stream.ReadSingle();
            int start=24;
            if(collisionOnly)
            {
                Rig=new FleetRig("Dock/Rig/"+key,null,null,data,count);
                // Skip the display vertices, triangles and textures on a dedicated server.
                stream.BaseStream.Position=start+count*20+(full+reduced)*4+width*width*4*layers;
                Probes=ReadProbes(stream,name);
                return;
            }
            mesh=new Mesh {name=name};
            paint=new Material(Resources.Load<Shader>("Dock/Woodwork"));
            Rig=prepared ?? new FleetRig("Dock/Rig/"+key,FleetRig.Source("Dock/Rig/"+key),data,count);
            Root=new GameObject(name).transform;
            Root.SetParent(parent,false);
            uploading=Upload(data,count,width,layers,name);
            if(prepared!=null)
            {
                Root.gameObject.SetActive(false);
                return;
            }
            // Player ships need the whole deck, guns and probes immediately.
            while(!Prepare()){}
            if(reduced!=0) return;
            mesh.UploadMeshData(true);
            stream.BaseStream.Position=start+count*20+full*4+width*width*4*layers;
            Probes=ReadProbes(stream,name);
        }

        IEnumerator Upload(byte[] data,int count,int width,int layers,string name)
        {
            int start=24;
            Rig.Bind(paint,mesh,data,null);
            // On smaller ships the two buffers fit into one frame together.
            bool large=count>300000;
            if(large) yield return null;
            start+=count*20;
            horizon=Rig.UploadIndices(mesh,data,start,full,reduced);
            yield return null;
            start+=(full+reduced)*4;
            mesh.subMeshCount=1;
            mesh.SetSubMesh(0,new SubMeshDescriptor(0,full));
            if(large) yield return null;
            mesh.RecalculateBounds();
            // Transfer the moored ship during its staged preparation. Several
            // berths can enter the view together on a turn while boarding.
            // Keep the buffers readable for subsequent detail changes.
            if(reduced!=0) mesh.UploadMeshData(false);
            yield return null;
            timber=new Texture2DArray(width,width,layers,TextureFormat.RGBA32,true,false)
                {name=name,anisoLevel=4,wrapMode=TextureWrapMode.Repeat};
            for(int j=0;j<layers;j++)
            {
                timber.SetPixelData(data,0,j,start);
                start+=width*width*4;
            }
            yield return null;
            timber.Apply(true,true);
            paint.SetTexture("_Cloth",timber);
            Root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            Root.gameObject.AddComponent<MeshRenderer>().sharedMaterial=paint;
        }

        static Mesh[] ReadProbes(BinaryReader stream,string name)
        {
            var probes=new Mesh[4];
            for(int i=0;i<probes.Length;i++)
            {
                int n=stream.ReadInt32(),indices=stream.ReadInt32();
                var probe=probes[i]=new Mesh {name=name+" target "+i};
                probe.SetVertexBufferParams(n,new VertexAttributeDescriptor(VertexAttribute.Position));
                probe.SetVertexBufferData(stream.ReadBytes(n*12),0,0,n*12);
                probe.SetIndexBufferParams(indices,IndexFormat.UInt32);
                probe.SetIndexBufferData(stream.ReadBytes(indices*4),0,0,indices*4);
                probe.subMeshCount=1;
                probe.SetSubMesh(0,new SubMeshDescriptor(0,indices));
                probe.RecalculateBounds();
            }
            return probes;
        }

        internal void Detail(float range)
        {
            bool far=range>(distant ? 115 : 135);
            if (far==distant) return;
            distant=far;
            if(Stores) Stores.forceRenderingOff = far;
            mesh.SetSubMesh(0,far ? new SubMeshDescriptor(full,horizon) : new SubMeshDescriptor(0,full));
            paint.SetFloat("_Distant",far ? 1 : 0);
        }

        public void Dispose()
        {
            uploading=null;
            if(Root)
            {
                Root.gameObject.SetActive(false);
                Object.Destroy(Root.gameObject);
            }
            Rig?.Close();
            Object.Destroy(mesh);
            if(Probes!=null) foreach(var probe in Probes) Object.Destroy(probe);
            Object.Destroy(paint);
            Object.Destroy(timber);
        }
    }
}
