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

        internal bool Ready=>packing==null || packing.IsCompleted;

        internal ShipMesh(byte[] data,Color32[] tags,HorizonRig.Layout layout,GateLining gate,bool background)
        {
            buffers=Mesh.AllocateWritableMeshData(1);
            try
            {
                var target=buffers[0];
                if(background)packing=Task.Run(()=>Pack(target,data,tags,layout,gate));
                else Pack(target,data,tags,layout,gate);
                pending=true;
            }
            catch
            {
                buffers.Dispose();
                throw;
            }
        }

        void Pack(Mesh.MeshData target,byte[] data,Color32[] tags,HorizonRig.Layout layout,GateLining gate)
        {
            // Display tags are a scratch array shared by successive hulls.
            // Only the current header describes the number of live vertices.
            int count=System.BitConverter.ToInt32(data,0);
            if(layout.total!=0)layout.Mark(tags);
            target.SetVertexBufferParams(count+(gate?.Corners ?? 0),
                new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
                new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float16,2),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1,VertexAttributeFormat.UNorm8,4,1));
            NativeArray<byte>.Copy(data,24,target.GetVertexData<byte>(),0,count*20);
            NativeArray<Color32>.Copy(tags,0,target.GetVertexData<Color32>(1),0,count);
            int shared=gate?.Indices ?? 0;
            layout.Upload(target,data,24+count*20,shared);
            gate?.Append(target,count,layout.near);

            // SetSubMesh computes the exact used range and bounds, including
            // the oak gate shared by the two sets of indices. Save both once.
            target.subMeshCount=1;
            if(layout.total>0)
            {
                target.SetSubMesh(0,new SubMeshDescriptor(layout.near,layout.total+shared));
                distant=target.GetSubMesh(0);
            }
            target.SetSubMesh(0,new SubMeshDescriptor(0,layout.near+shared));
            close=target.GetSubMesh(0);
        }

        const MeshUpdateFlags Prepared=MeshUpdateFlags.DontValidateIndices|MeshUpdateFlags.DontRecalculateBounds;

        internal void Apply(Mesh mesh)
        {
            packing?.GetAwaiter().GetResult();
            packing=null;
            Mesh.ApplyAndDisposeWritableMeshData(buffers,mesh,Prepared);
            pending=false;
            mesh.bounds=close.bounds;
        }

        internal void Detail(Mesh mesh,bool far)=>mesh.SetSubMesh(0,far ? distant : close,Prepared);

        public void Dispose()
        {
            // A canceled relief or a dock closed mid-load can still be writing.
            if(!pending)return;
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
