using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Shipwright
{
    // The inventory and Shipwright use the same lit, offscreen character pass.
    internal sealed class OutfitPreview
    {
        RenderTexture target;
        Material finish;
        readonly MaterialPropertyBlock props=new();
        int role=-1;
        ulong worn;
        int face;
        ushort strap;
        float yaw;

        internal void Reset() { role=-1; yaw=164; }
        internal Texture Show(int type,ulong outfit,ushort carrier,int identity)
        {
            if(!target)
            {
                target=new RenderTexture(572,1030,24,RenderTextureFormat.ARGB32) {
                    name="Outfit inspection",antiAliasing=2 };
                finish=new Material(Resources.Load<Shader>("JackalInspection"));
            }
            if(face!=identity || role!=type || worn!=outfit || strap!=carrier || !target.IsCreated())
            {
                face=identity;
                role=type;
                worn=outfit;
                strap=carrier;
                if(!target.IsCreated()) target.Create();
                Draw();
            }
            return target;
        }

        internal void Turn(float dx)
        {
            if(!target || role<0) return;
            yaw-=dx*.72f;
            Draw();
        }

        void Draw()
        {
            var eye=Matrix4x4.Scale(new Vector3(1,1,-1))*Matrix4x4.Translate(new Vector3(0,-.937f,3));
            var projection=Matrix4x4.Ortho(-.615f,.615f,-1.11f,1.11f,.03f,6);
            finish.SetMatrix("_ShipVP",GL.GetGPUProjectionMatrix(projection,true)*eye);
            finish.SetVector("_LightDir",new Vector3(-.38f,.61f,-.72f).normalized);
            using var draw=new CommandBuffer {name="Inspect outfit"};
            draw.SetRenderTarget(target);
            draw.ClearRenderTarget(true,true,Color.clear);
            PirateModel.DrawOutfit(role,worn,face,Matrix4x4.Rotate(Quaternion.Euler(0,yaw,0)),draw,finish,props,strap);
            Graphics.ExecuteCommandBuffer(draw);
        }

        internal void Release()
        {
            if(!target) return;
            target.Release();
            Object.Destroy(target);
            Object.Destroy(finish);
            target=null;
            role=-1;
        }
    }
}
