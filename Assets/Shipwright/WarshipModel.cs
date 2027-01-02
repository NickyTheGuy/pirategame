using System;
using System.Collections;
using System.Threading.Tasks;
using System.IO;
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
        internal readonly Mesh[] Probes;
        readonly SailPlan sails;
        internal void Draw(in PatrolBrig ship,float range,HullDamage damage,Collider skin)
        {
            Detail(range);
            Rig.ShowCuts(damage,Root,skin,ship.Plan);
            for(int p=0;p<sails.Count;p++)
                Rig.ShowSheet(p,sails.Group(p),ship.Cloth(p),Color.white,false);
        }
        GameObject[] freight;
        internal void Cargo(in PatrolBrig ship,bool transferred,float range)
        {
            bool visible=!transferred && range<90;
            if(freight==null && !visible) return;
            var bays=ship.Plan.freight;
            freight??=new GameObject[bays.Length];
            for(int i=0;i<freight.Length;i++)
            {
                bool show=visible && (ship.Unloaded&(1UL<<i))==0;
                if(!freight[i] && show)
                {
                    var item=Object.Instantiate(Resources.Load<GameObject>("Cargo/"+bays[i].kind),Root,false);
                    item.transform.localPosition=bays[i].at;
                    item.transform.localRotation=Quaternion.Euler(0,bays[i].yaw,0);
                    freight[i]=item;
                }
                if(freight[i] && freight[i].activeSelf!=show)freight[i].SetActive(show);
            }
        }
        Material paint;
        Texture2DArray timber;
        ShipMesh geometry;
        bool distant;

        // Keep at most one decode workspace for the whole patrol. Only the
        // main thread lends and returns it. Simultaneous arrivals get their
        // own storage until all uploads from the previous decode are done.
        internal sealed class Loader
        {
            Buffers spare;
            internal void Clear()=>spare=null;

            internal Buffers Take()
            {
                var workspace=spare;
                spare=null;
                return workspace??new Buffers();
            }

            internal void Return(Buffers workspace)
            {
                if(spare==null || workspace.Data.Length>spare.Data.Length)spare=workspace;
            }
        }

        internal sealed class Buffers
        {
            byte[] packed;
            int length;
            Color32[] marks;
            internal byte[] Data { get; private set; }
            internal int Size => BitConverter.ToInt32(packed,length-4);

            internal void Read(TextAsset asset)
            {
                try
                {
                    var source=asset.GetData<byte>();
                    length=source.Length;
                    if(packed==null || packed.Length<length)packed=new byte[length];
                    Unity.Collections.NativeArray<byte>.Copy(source,0,packed,0,length);
                }
                finally { Resources.UnloadAsset(asset); }
            }

            internal byte[] Decode() => Data=DockModel.Unpack(packed,length,Data,0);

            internal Color32[] Tags(int count)
            {
                if(marks==null || marks.Length<count)marks=new Color32[count];
                else Array.Clear(marks,0,count);
                return marks;
            }
        }

        IEnumerator building;
        bool immediate;

        internal WarshipModel(string key,Loader loader=null)
        {
            sails=SailPlan.On(WarshipPlan.Named(key).Slice);
            Probes=new Mesh[2+sails.Count];
            Root=new GameObject(key).transform;
            Root.gameObject.SetActive(false);
            building=Build(key,loader??new Loader());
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

        IEnumerator Build(string name,Loader loader)
        {
            string path="Warships/"+name;
            bool graphics=SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null;
            string key="Warships/Rig/"+name;
            var rig=!immediate && graphics ? Resources.LoadAsync<TextAsset>(key) : null;
            TextAsset asset=null;
            if(!immediate)
            {
                var request=Resources.LoadAsync<TextAsset>(path);
                while(!immediate && !request.isDone)yield return null;
                if(request.isDone)asset=request.asset as TextAsset;
            }
            if(!asset)asset=Resources.Load<TextAsset>(path);
            if(!asset)throw new FileNotFoundException(path);
            var buffers=loader.Take();
            buffers.Read(asset);
            // Avoid copying the two source assets in a single simulation frame.
            if(rig!=null && !immediate)
            {
                do { yield return null; } while(!immediate && !rig.isDone);
            }
            var edits=graphics ? FleetRig.Source(key,rig!=null && rig.isDone ? rig.asset as TextAsset : null) : null;
            var plan=WarshipPlan.Named(name);
            GateLining gate=null;
            FleetRig Decode()
            {
                var raw=buffers.Decode();
                if(plan.code is 11 or 12 or 13) gate=new GateLining(raw,plan,graphics);
                if(!graphics)return null;
                int vertices=BitConverter.ToInt32(raw,0);
                return new FleetRig(key,edits,raw,vertices,buffers.Tags(vertices));
            }
            if(immediate) Rig=Decode();
            else
            {
                var decode=Task.Run(Decode);
                while(!immediate && !decode.IsCompleted)yield return null;
                Rig=decode.GetAwaiter().GetResult();
            }
            edits=null;
            var data=buffers.Data;
            using var stream=new BinaryReader(new MemoryStream(data,0,buffers.Size,false));
            int count=stream.ReadInt32();
            int full=stream.ReadInt32(), reduced=stream.ReadInt32();
            int width=stream.ReadInt32(), layers=stream.ReadInt32();
            Waterline=stream.ReadSingle();
            int start=24;
            if(!graphics)
            {
                // The server only needs the collision surfaces.
                start+=count*20+(full+reduced)*4+layers*width*width*4;
            }
            else
            {
                mesh=new Mesh {name=name};
                paint=new Material(Resources.Load<Shader>("Warships/Woodwork"));
                geometry=Rig.Bind(paint,data,plan,!immediate,gate);
                while(!immediate && !geometry.Ready)yield return null;
                geometry.Apply(mesh,Root,paint);
                start+=count*20+(full+reduced)*4;
                // Pay the initial transfer while preparing the relief ship.
                // Detail switches still need the CPU copy of the indices.
                mesh.UploadMeshData(false);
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
            int panel=0;
            for(int i=0;i<4;i++)
            {
                yield return null;
                int n=stream.ReadInt32(),indices=stream.ReadInt32();
                if(i>=2)
                {
                    int first=panel;
                    while(panel<sails.Count && sails.Group(panel)==i-2) panel++;
                    SplitSheets(plan,data,(int)stream.BaseStream.Position,n,indices,first,panel-first);
                    stream.BaseStream.Position+=n*12+indices*4;
                    continue;
                }
                if(n==0) continue;
                var probe=Probes[i]=new Mesh {name=name+" target "+i};
                var trim=i==0 ? gate : null;
                probe.SetVertexBufferParams(n+(trim?.Corners ?? 0),new VertexAttributeDescriptor(VertexAttribute.Position));
                probe.SetVertexBufferData(data,(int)stream.BaseStream.Position,0,n*12);
                stream.BaseStream.Position+=n*12;
                trim?.AddProbeVertices(probe,n);
                probe.SetIndexBufferParams(indices+(trim?.Indices ?? 0),IndexFormat.UInt32);
                probe.SetIndexBufferData(data,(int)stream.BaseStream.Position,0,indices*4);
                stream.BaseStream.Position+=indices*4;
                probe.subMeshCount=1;
                trim?.AddIndices(probe,indices);
                probe.SetSubMesh(0,new SubMeshDescriptor(0,indices+(trim?.Indices ?? 0)));
                probe.RecalculateBounds();
                if(i==1 && !plan.Merchant) plan.Joinery.Cover.Fit(probe);
            }
            // Never return on cancellation. A background decode or geometry
            // task can still own the arrays when the enumerator is disposed.
            loader.Return(buffers);
        }

        // Merchant panels use individual grid sizes. A naval probe still has
        // identical grids within each group. Preserve the same rebasing rules.
        void SplitSheets(WarshipPlan plan,byte[] data,int start,int n,int indices,int first,int count)
        {
            string name=plan.key;
            if(count==0 && n==0 && indices==0) return;
            if(count==0 || n==0 || indices==0 || !plan.Merchant && (n%count!=0 || indices%count!=0))
                throw new InvalidDataException(name+" sail grids");
            int offset=0,cursor=0,at=start+n*12;
            var triangles=System.Runtime.InteropServices.MemoryMarshal.Cast<byte,int>(data.AsSpan(at,indices*4));
            for(int p=0;p<count;p++)
            {
                int points=plan.Merchant ? plan.vertices[first+p] : n/count;
                int size=plan.Merchant ? plan.indices[first+p] : indices/count;
                for(int j=cursor;j<cursor+size;j++)
                {
                    triangles[j]-=offset;
                    if((uint)triangles[j]>=(uint)points) throw new InvalidDataException(name+" sail index");
                }
                var probe=Probes[2+first+p]=new Mesh {name=name+" sail "+(first+p)};
                probe.SetVertexBufferParams(points,new VertexAttributeDescriptor(VertexAttribute.Position));
                probe.SetVertexBufferData(data,start+offset*12,0,points*12);
                probe.SetIndexBufferParams(size,IndexFormat.UInt32);
                probe.SetIndexBufferData(data,at+cursor*4,0,size*4);
                probe.subMeshCount=1;
                probe.SetSubMesh(0,new SubMeshDescriptor(0,size));
                probe.RecalculateBounds();
                cursor+=size;
                offset+=points;
            }
            if(cursor!=indices || offset!=n) throw new InvalidDataException(name+" panel lengths");
        }

        internal void Detail(float range)
        {
            bool far=range>(distant ? 115 : 135);
            if (far==distant) return;
            distant=far;
            geometry.Detail(mesh,far);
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
            geometry?.Dispose();
            Rig?.Close();
            Object.Destroy(mesh);
            if(Probes!=null) foreach(var probe in Probes) Object.Destroy(probe);
            Object.Destroy(paint);
            Object.Destroy(timber);
        }
    }
}
