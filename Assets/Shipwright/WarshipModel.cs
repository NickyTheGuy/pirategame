using System;
using System.Collections;
using System.Threading.Tasks;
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
        internal FleetRig Rig {get;private set;}
        internal float Waterline {get;private set;}
        Mesh mesh;
        internal readonly Mesh[] Probes=new Mesh[4];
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
        Material paint;
        Texture2DArray timber;
        int full, reduced;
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

        IEnumerator building;
        bool immediate;

        internal WarshipModel(string key)
        {
            Root=new GameObject(key).transform;
            Root.gameObject.SetActive(false);
            building=Build(key);
        }

        internal bool Prepare()
        {
            if(building==null)return true;
            if(building.MoveNext())return false;
            building=null;
            return true;
        }

        // Initial deployment, late joins and a missed deadline always bind
        // synchronously. No partially prepared ship can enter the simulation.
        internal void Finish()
        {
            immediate=true;
            while(!Prepare()){}
        }

        IEnumerator Build(string name)
        {
            string path="Warships/"+name;
            TextAsset asset=null;
            if(!immediate)
            {
                var request=Resources.LoadAsync<TextAsset>(path);
                while(!immediate && !request.isDone)yield return null;
                if(request.isDone)asset=request.asset as TextAsset;
            }
            if(!asset)asset=Resources.Load<TextAsset>(path);
            if(!asset)throw new FileNotFoundException(path);
            var bytes=asset.bytes;
            Resources.UnloadAsset(asset);
            bool graphics=SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null;
            string key="Warships/Rig/"+name;
            var edits=graphics ? FleetRig.Source(key) : null;
            (byte[],FleetRig) Decode()
            {
                var raw=Unpack(bytes);
                return (raw,graphics ? new FleetRig(key,edits,raw,BitConverter.ToInt32(raw,0)) : null);
            }
            byte[] data;
            if(immediate)(data,Rig)=Decode();
            else
            {
                var decode=Task.Run(Decode);
                while(!immediate && !decode.IsCompleted)yield return null;
                (data,Rig)=decode.GetAwaiter().GetResult();
            }
            bytes=edits=null;
            using var stream=new BinaryReader(new MemoryStream(data));
            int count=stream.ReadInt32();
            full=stream.ReadInt32();
            reduced=stream.ReadInt32();
            int width=stream.ReadInt32(), layers=stream.ReadInt32();
            Waterline=stream.ReadSingle();
            int start=24;
            if(!graphics)
            {
                // The server only needs the four collision surfaces.
                start+=count*20+(full+reduced)*4+layers*width*width*4;
            }
            else
            {
                mesh=new Mesh {name=name};
                paint=new Material(Resources.Load<Shader>("Warships/Woodwork"));
                Rig.Bind(paint,mesh,data,WarshipPlan.Get((name[0]=='S' ? 10 : 0)+name[1]-'0'));
                yield return null;
                start+=count*20;
                mesh.SetIndexBufferParams(full+reduced,IndexFormat.UInt32);
                mesh.SetIndexBufferData(data,start,0,(full+reduced)*4);
                start+=(full+reduced)*4;
                mesh.subMeshCount=1;
                mesh.SetSubMesh(0,new SubMeshDescriptor(0,full));
                mesh.RecalculateBounds();
                yield return null;
                timber=new Texture2DArray(width,width,layers,TextureFormat.RGBA32,true,false)
                    {name=name,anisoLevel=4,wrapMode=TextureWrapMode.Repeat};
                for(int j=0;j<layers;j++)
                {
                    timber.SetPixelData(data,0,j,start);
                    start+=width*width*4;
                    if((j&7)==7)yield return null;
                }
                yield return null;
                timber.Apply(true,true);
                paint.SetTexture("_Cloth",timber);
                Root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                Root.gameObject.AddComponent<MeshRenderer>().sharedMaterial=paint;
            }

            stream.BaseStream.Position=start;
            for(int i=0;i<Probes.Length;i++)
            {
                yield return null;
                int n=stream.ReadInt32(),indices=stream.ReadInt32();
                if(n==0) continue;
                var probe=Probes[i]=new Mesh {name=name+" target "+i};
                probe.SetVertexBufferParams(n,new VertexAttributeDescriptor(VertexAttribute.Position));
                probe.SetVertexBufferData(data,(int)stream.BaseStream.Position,0,n*12);
                stream.BaseStream.Position+=n*12;
                probe.SetIndexBufferParams(indices,IndexFormat.UInt32);
                probe.SetIndexBufferData(data,(int)stream.BaseStream.Position,0,indices*4);
                stream.BaseStream.Position+=indices*4;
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
            (building as IDisposable)?.Dispose();
            building=null;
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
