using System;
using System.Threading.Tasks;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Shipwright
{
    // The ship enters the scene as one complete mesh. Build and validate both
    // ranges in writable mesh data so a relief hull can do this on a worker.
    internal sealed class ShipMesh : IDisposable
    {
        Mesh.MeshDataArray buffers;
        Task packing;
        SubMeshDescriptor close, distant;
        bool pending;
        Vector4[] glow;
        Vector4 stations;
        ShipGlass windows;
        MeshRenderer glass;

        internal bool Ready=>packing==null || packing.IsCompleted;

        internal ShipMesh(byte[] data,Color32[] tags,HorizonRig.Layout layout,GateLining gate,bool background,DeckJoinery plan,float waist)
        {
            buffers=Mesh.AllocateWritableMeshData(1);
            try
            {
                var target=buffers[0];
                var courses=plan?.Naval?.Merchant==true ? null : HullCourses.For(plan);
                if(background)packing=Task.Run(()=>Pack(target,data,tags,layout,gate,plan,waist,courses));
                else Pack(target,data,tags,layout,gate,plan,waist,courses);
                pending=true;
            }
            catch
            {
                buffers.Dispose();
                throw;
            }
        }

        void Pack(Mesh.MeshData target,byte[] data,Color32[] tags,HorizonRig.Layout layout,GateLining gate,DeckJoinery plan,float waist,HullCourses courses)
        {
            // Display tags are a scratch array shared by successive hulls.
            // Only the current header describes the number of live vertices.
            int count=System.BitConverter.ToInt32(data,0);
            if(layout.total!=0)layout.Mark(tags);
            var carving=plan?.Naval?.Merchant==true ? null : plan==null ? DeckCarving.ClassicDisplay(data,layout) : new DeckCarving(plan,waist);
            if(courses is not null) carving.Planking(courses,plan);
            carving?.RigLeads(data,tags,layout);
            carving?.RemoveFalseDoors(data,layout);
            carving?.CutWindows(data,tags,layout);
            windows=carving?.glass;
            if(plan!=null && plan.Spacing>0)
            {
                glow=carving.glow;
                stations=new Vector4(plan.Station(plan.Pirate==null ? 0 : 1),1/(3*plan.Spacing),0,0);
            }
            int extra=carving?.indices.Count ?? 0;
            target.SetVertexBufferParams(count+(gate?.Corners ?? 0)+(carving?.vertices.Count ?? 0),
                new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
                new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float16,2),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1,VertexAttributeFormat.UNorm8,4,1));
            NativeArray<byte>.Copy(data,24,target.GetVertexData<byte>(),0,count*20);
            NativeArray<Color32>.Copy(tags,0,target.GetVertexData<Color32>(1),0,count);
            int shared=gate?.Indices ?? 0;
            int first=0,remove=0;
            carving?.OriginalHead(layout.near,out first,out remove);
            layout.Upload(target,data,24+count*20,shared+extra,first,remove);
            carving?.OmitWindows(target.GetIndexData<int>(),first,remove);
            layout.near-=remove;
            if(extra>0)
            {
                var points=target.GetVertexData<DeckCarving.Vertex>();
                var spans=target.GetVertexData<Color32>(1);
                for(int i=0;i<carving.vertices.Count;i++)
                {
                    points[count+i]=carving.vertices[i];
                    spans[count+i]=carving.normals[i];
                }
                var indices=target.GetIndexData<int>();
                for(int i=0;i<extra;i++) indices[layout.near+i]=count+carving.indices[i];
            }
            gate?.Append(target,count+(carving?.vertices.Count ?? 0),layout.near+extra);

            // SetSubMesh computes the exact used range and bounds, including
            // the oak gate shared by the two sets of indices. Save both once.
            target.subMeshCount=1;
            if(layout.total>0)
            {
                target.SetSubMesh(0,new SubMeshDescriptor(layout.near+extra,layout.total+shared));
                distant=target.GetSubMesh(0);
            }
            target.SetSubMesh(0,new SubMeshDescriptor(0,layout.near+extra+shared));
            close=target.GetSubMesh(0);
        }

        const MeshUpdateFlags Prepared=MeshUpdateFlags.DontValidateIndices|MeshUpdateFlags.DontRecalculateBounds;

        internal void Apply(Mesh mesh,Transform root,Material paint)
        {
            packing?.GetAwaiter().GetResult();
            packing=null;
            Mesh.ApplyAndDisposeWritableMeshData(buffers,mesh,Prepared);
            pending=false;
            mesh.bounds=close.bounds;
            if(glow!=null)
            {
                paint.SetVector("_Riders",stations);
                paint.SetVectorArray("_BerthLights",glow);
                glow=null;
            }
            glass=windows?.Fit(root);
        }

        internal void Detail(Mesh mesh,bool far)
        {
            if(glass) glass.forceRenderingOff=far;
            mesh.SetSubMesh(0,far ? distant : close,Prepared);
        }

        public void Dispose()
        {
            // A canceled relief or a dock closed mid-load can still be writing.
            if(!pending)
            {
                windows?.Dispose();
                return;
            }
            try { packing?.GetAwaiter().GetResult(); }
            finally
            {
                packing=null;
                buffers.Dispose();
                pending=false;
            }
        }
    }
}
