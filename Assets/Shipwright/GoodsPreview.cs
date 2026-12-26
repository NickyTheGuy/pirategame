using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Shipwright
{
    // Draw the actual imported mesh offscreen only on selection or drag.
    // No inspection objects or lights enter the world camera.
    internal sealed class GoodsPreview
    {
        RenderTexture target;
        Item current;
        Mesh mesh;
        Material material;
        Quaternion basis;
        float pitch,yaw;

        internal Texture Select(Item item)
        {
            if(item==current && target && target.IsCreated()) return target;
            var model=Resources.Load<GameObject>("Goods/"+item);
            var filter=model.GetComponentInChildren<MeshFilter>();
            mesh=filter.sharedMesh;
            material=filter.GetComponent<MeshRenderer>().sharedMaterial;
            basis=Quaternion.Euler(0,180,0)*filter.transform.rotation;
            current=item;
            (pitch,yaw)=item switch {
                Item.RumBottle=>(-12f,10f),
                Item.Sapphire or Item.Ruby or Item.Emerald=>(-57f,19f),
                Item.MusketAmmo=>(-19f,21f),
                Item.PistolAmmo=>(-19f,-21f),
                Item.Linen=>(-27f,32f),
                Item.Planks=>(-30f,-29f),
                Item.Tobacco=>(-17f,10f),
                Item.Coins=>(-34f,14f),
                _=>(-29f,9f)
            };
            if(!target)
            {
                target=new RenderTexture(768,768,24,RenderTextureFormat.ARGB32) {
                    name="Rack inspection",antiAliasing=4
                };
            }
            if(!target.IsCreated()) target.Create();
            Draw();
            return target;
        }

        internal void Turn(Vector2 delta)
        {
            if(!target) return;
            yaw-=delta.x*.7f;
            pitch=Mathf.Clamp(pitch-delta.y*.5f,-88,88);
            Draw();
        }

        void Draw()
        {
            var rotation=Quaternion.AngleAxis(pitch,Vector3.right)*Quaternion.AngleAxis(yaw,Vector3.up)*basis;
            var bounds=mesh.bounds;
            float scale=1/bounds.extents.magnitude;
            var model=Matrix4x4.TRS(-(rotation*bounds.center)*scale,rotation,Vector3.one*scale);
            var view=Matrix4x4.Scale(new Vector3(1,1,-1))*Matrix4x4.Translate(Vector3.forward*3);
            var projection=Matrix4x4.Ortho(-1,1,-1,1,.01f,8);
            using var draw=new CommandBuffer {name="Inspect goods"};
            draw.SetRenderTarget(target);
            draw.ClearRenderTarget(true,true,Color.clear);
            draw.SetViewProjectionMatrices(view,projection);
            if(current is Item.Ruby or Item.Emerald or Item.Sapphire) draw.DrawMesh(mesh,model,material,0,1);
            draw.DrawMesh(mesh,model,material,0,0);
            Graphics.ExecuteCommandBuffer(draw);
        }

        internal void Release()
        {
            if(!target) return;
            target.Release();
            Object.Destroy(target);
            target=null;
            mesh=null;
            material=null;
            current=Item.Empty;
        }
    }
}
