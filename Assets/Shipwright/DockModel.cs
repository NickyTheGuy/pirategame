using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace PirateGame.Shipwright
{
    // See Tools/BakeDock.py. A ship takes one draw, even with hundreds of carvings.
    internal sealed class DockModel : IDisposable
    {
        internal readonly Transform Root;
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
                    holes[j].w=1.4f;
                }
                paint.SetVectorArray(key+"Cuts",holes);
            }
        }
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
            var asset=Resources.Load<TextAsset>("Dock/"+key);
            if (!asset) throw new FileNotFoundException(key);
            var bytes=asset.bytes;
            Resources.UnloadAsset(asset);
            return bytes;
        }

        internal DockModel(string name,byte[] data,Transform parent,bool collisionOnly=false)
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
                // Skip the display vertices, triangles and textures on a dedicated server.
                stream.BaseStream.Position=start+count*20+(full+reduced)*4+width*width*4*layers;
                Probes=ReadProbes(stream,name);
                return;
            }
            mesh=new Mesh {name=name};
            mesh.SetVertexBufferParams(count,
                new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
                new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float16,2));
            mesh.SetVertexBufferData(data,start,0,count*20);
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
            paint=new Material(Resources.Load<Shader>("Dock/Woodwork"));
            paint.SetTexture("_Cloth",timber);
            Root=new GameObject(name).transform;
            Root.SetParent(parent,false);
            Root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            Root.gameObject.AddComponent<MeshRenderer>().sharedMaterial=paint;
            if(reduced!=0) return;
            mesh.UploadMeshData(true);
            stream.BaseStream.Position=start;
            Probes=ReadProbes(stream,name);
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
            if(Probes!=null) foreach(var probe in Probes) Object.Destroy(probe);
            Object.Destroy(paint);
            Object.Destroy(timber);
        }
    }
}
