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
            for(int i=0;i<outfit.Plan.Count;i++)
            {
                int group=outfit.Plan.Group(i);
                var tint=ShipFittings.PirateCanvas;
                tint.a=outfit.Sail(group)!=Part.Empty ? 1 : 0;
                Rig.ShowSheet(i,group,outfit.Damage[i],tint,true);
            }
        }
        readonly Material paint;
        Texture2DArray timber;
        readonly int full, reduced;
        bool distant;
        ShipMesh geometry;

        internal static byte[] Unpack(byte[] source)=>Unpack(source,source.Length,null,0);

        internal static byte[] Unpack(byte[] source,int length,byte[] bytes,int capacity)
        {
            using var zip = new GZipStream(new MemoryStream(source,0,length,false), CompressionMode.Decompress);
            int size=BitConverter.ToInt32(source,length-4);
            if(size<=0)throw new InvalidDataException("Invalid fleet mesh size");
            if(bytes==null || bytes.Length<size)bytes=new byte[Math.Max(size,capacity)];
            for (int i=0,n; i<size; i+=n)
            {
                n=zip.Read(bytes,i,size-i);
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

        // One loader belongs to a single LaunchDisplays enumerator. Read the
        // next file only after the last decode completes. The display being
        // uploaded and the display being decoded use opposite buffers.
        internal sealed class DisplayLoader
        {
            const int MiB=1024*1024;
            // Initial capacities fit the largest British and Spanish exports.
            // Use the actual gzip sizes if a future fitting needs more room.
            readonly byte[][] buffers=new byte[2][];
            readonly Color32[][] marks=new Color32[2][];
            byte[] compressed=new byte[12*MiB];
            int next;

            internal Task<(byte[] data,FleetRig rig)> Decode(string key)
            {
                var asset=Resources.Load<TextAsset>("Dock/"+key);
                if(!asset)throw new FileNotFoundException(key);
                int length;
                try
                {
                    var source=asset.GetData<byte>();
                    length=source.Length;
                    if(compressed.Length<length)compressed=new byte[length];
                    Unity.Collections.NativeArray<byte>.Copy(source,0,compressed,0,length);
                }
                finally { Resources.UnloadAsset(asset); }

                int slot=next;
                next=1-next;
                string path="Dock/Rig/"+key;
                var edits=FleetRig.Source(path);
                return Task.Run(()=>
                {
                    var data=buffers[slot]=Unpack(compressed,length,buffers[slot],(slot==0 ? 35 : 41)*MiB);
                    int count=BitConverter.ToInt32(data,0);
                    if(marks[slot]==null || marks[slot].Length<count)
                        marks[slot]=new Color32[Math.Max(720000,count)];
                    else Array.Clear(marks[slot],0,count);
                    return (data,new FleetRig(path,edits,data,count,marks[slot],sampleCloth:false));
                });
            }
        }

        IEnumerator uploading;
        internal bool Prepare()
        {
            if(uploading==null) return true;
            if(uploading.MoveNext()) return false;
            uploading=null;
            return true;
        }

        internal DockModel(string name,byte[] data,Transform parent,string key,bool collisionOnly=false,FleetRig prepared=null,bool sampleCloth=false)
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
                Rig=new FleetRig("Dock/Rig/"+key,data,count);
                // Skip the display vertices, triangles and textures on a dedicated server.
                stream.BaseStream.Position=start+count*20+(full+reduced)*4+width*width*4*layers;
                Probes=ReadProbes(stream,name,key);
                return;
            }
            mesh=new Mesh {name=name};
            paint=new Material(Resources.Load<Shader>("Dock/Woodwork"));
            Rig=prepared ?? new FleetRig("Dock/Rig/"+key,FleetRig.Source("Dock/Rig/"+key),data,count,sampleCloth:sampleCloth);
            Root=new GameObject(name).transform;
            Root.SetParent(parent,false);
            uploading=Upload(data,count,width,layers,name,prepared!=null);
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
            Probes=ReadProbes(stream,name,key);
        }

        IEnumerator Upload(byte[] data,int count,int width,int layers,string name,bool background)
        {
            int start=24+count*20+(full+reduced)*4;
            geometry=Rig.Bind(paint,data,null,background);
            while(!geometry.Ready)yield return null;
            geometry.Apply(mesh,Root,paint);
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

        static Mesh[] ReadProbes(BinaryReader stream,string name,string key)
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
            DeckJoinery.Get(key)?.Cover.Fit(probes[1]);
            return probes;
        }

        internal void Detail(float range)
        {
            bool far=range>(distant ? 115 : 135);
            if (far==distant) return;
            distant=far;
            if(Stores) Stores.forceRenderingOff = far;
            geometry.Detail(mesh,far);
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
            geometry?.Dispose();
            Rig?.Close();
            Object.Destroy(mesh);
            if(Probes!=null) foreach(var probe in Probes) Object.Destroy(probe);
            Object.Destroy(paint);
            Object.Destroy(timber);
        }
    }
}
