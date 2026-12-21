using UnityEngine;
using UnityEngine.Rendering;
using V = System.Numerics.Vector3;

namespace PirateGame.Shipwright
{
    // Draw a private GPU mesh. No scene, gameplay camera, or physics objects required.
    sealed class ShipRenderer : System.IDisposable
    {
        readonly Mesh mesh = new Mesh { name="Inspection sloop", hideFlags=HideFlags.HideAndDontSave };
        readonly Material material;
        RenderTexture target;
        readonly CommandBuffer commands = new CommandBuffer { name="Shipwright inspection" };
        int version = -1, pose = -1;

        public ShipRenderer()
        {
            material = new Material(Resources.Load<Shader>("ShipInspection")) { hideFlags=HideFlags.HideAndDontSave };
        }

        void Resize(Inspection v)
        {
            if(target && target.width==v.Width*2 && target.height==v.Height*2) return;
            if(target) { target.Release(); Release(target); }
            target = new RenderTexture(v.Width*2,v.Height*2,24,RenderTextureFormat.ARGB32)
            {
                name="Shipwright inspection", hideFlags=HideFlags.HideAndDontSave,
                filterMode=FilterMode.Bilinear
            };
        }

        static Vector3 Vec(V p) => new Vector3(p.X,p.Y,p.Z);

        void Upload(ShipModel model)
        {
            int count=model.Faces.Count*3;
            var positions=new Vector3[count];
            var colors=new Color32[count];
            var indices=new int[count];
            int i=0;
            foreach(var face in model.Faces)
            {
                positions[i]=Vec(face.A); positions[i+1]=Vec(face.B); positions[i+2]=Vec(face.C);
                int col=face.Color;
                colors[i]=colors[i+1]=colors[i+2]=new Color32((byte)(col>>16),(byte)(col>>8),(byte)col,255);
                for(int k=0;k<3;k++,i++) indices[i]=i;
            }
            mesh.Clear();
            mesh.indexFormat=count>65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices=positions;
            mesh.colors32=colors;
            mesh.triangles=indices;
        }

        public RenderTexture Render(UpgradeMenu menu)
        {
            var view=menu.Camera;
            Resize(view);
            var model=menu.Vessel;
            model.Sync(menu);
            if(version==model.Version && pose==view.Revision && target.IsCreated()) return target;
            if(version!=model.Version) Upload(model);
            version=model.Version;
            pose=view.Revision;
            if(!target.IsCreated()) target.Create();
            var camera=Matrix4x4.identity;
            Vector4 Row(V axis) => new Vector4(axis.X,axis.Y,axis.Z,-V.Dot(axis,view.Eye));
            camera.SetRow(0,Row(view.Right));
            camera.SetRow(1,Row(view.Up));
            camera.SetRow(2,Row(-view.Forward));
            float fov=2*Mathf.Atan(.5f*view.Height/Inspection.Focal)*Mathf.Rad2Deg;
            var projection=Matrix4x4.Perspective(fov,view.Width/(float)view.Height,.08f,90f);
            material.SetMatrix("_ShipVP",GL.GetGPUProjectionMatrix(projection,true)*camera);
            commands.Clear();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true,true,Color.clear);
            commands.DrawMesh(mesh,Matrix4x4.identity,material,0,0);
            Graphics.ExecuteCommandBuffer(commands);
            return target;
        }

        public void Dispose()
        {
            commands.Release();
            if(target) { target.Release(); Release(target); }
            Release(material); Release(mesh);
        }

        static void Release(Object item)
        {
            if(Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }
    }
}
