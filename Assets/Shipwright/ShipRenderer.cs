using UnityEngine;
using PirateGame.Gunnery;
using System.Collections.Generic;
using UnityEngine.Rendering;
using V = System.Numerics.Vector3;

namespace PirateGame.Shipwright
{
    // Draw a private GPU mesh. No scene, gameplay camera, or physics objects required.
    sealed class ShipRenderer : System.IDisposable
    {
        readonly Material hull;
        readonly Mesh ends;
        readonly MaterialPropertyBlock props = new();
        readonly List<Piece> pieces = new();
        readonly List<Mesh> shaped = new();
        readonly ShipFinish finish = new();
        readonly MeshRenderer[] cannon = Resources.Load<GameObject>("DeckCannon").GetComponentsInChildren<MeshRenderer>();
        static readonly Matrix4x4 Chart = Matrix4x4.Scale(new Vector3(1,1,-1))*Matrix4x4.Rotate(Quaternion.Euler(0,90,0));
        sealed class Piece
        {
            public Mesh mesh;
            public string name;
            public Matrix4x4 matrix;
            public bool kit;
            public Texture[] maps;
            public Color[] colors;
        }
        RenderTexture target;
        readonly CommandBuffer commands = new CommandBuffer { name="Shipwright inspection" };
        int version = -1, pose = -1;

        public ShipRenderer()
        {
            hull = new Material(Resources.Load<Shader>("JackalInspection")) { hideFlags=HideFlags.HideAndDontSave };
            ends=new DeckCarving("P1").EndMesh("P1",inspection:true);
            shaped.Add(ends);
            Read("RedJackal",false);
            Read("JackalFittings",true);
            AddTrim("Jackal",false);
            foreach (var part in Refit.Choices(Berth.LowerDeck)) AddTrim(part.ToString(),true);
        }

        void AddTrim(string name, bool room)
        {
            pieces.Add(new Piece { name=name, kit=room, mesh=finish.Detail(name), matrix=Chart,
                maps=new[] {finish.Inlay.mainTexture}, colors=new[] {Color.white} });
        }

        void Read(string name,bool kit)
        {
            var root=Resources.Load<GameObject>(name).transform;
            var align=ShipFittings.Align(root);
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
            {
                var mats=r.sharedMaterials;
                var frame=align*r.localToWorldMatrix;
                var filter=r.GetComponent<MeshFilter>();
                var carved=kit ? null : ClassicPlanking.Shape(filter,mats,frame);
                if(carved) shaped.Add(carved);
                var p=new Piece { name=r.name, kit=kit, mesh=carved ? carved : filter.sharedMesh,
                    matrix=Chart*frame, maps=new Texture[mats.Length], colors=new Color[mats.Length] };
                for (int i=0;i<mats.Length;i++)
                {
                    var mat=mats[i];
                    var finishPaint=ShipFinish.IsGun(r.name) ? null :
                        finish.Paint(r.name=="Weather deck - hatch opening" ? "Deck "+mat.name : mat.name);
                    if (finishPaint)
                    {
                        p.maps[i]=finishPaint.mainTexture;
                        p.colors[i]=finishPaint.color;
                        continue;
                    }
                    var texture=Resources.Load<Texture2D>("JackalPaint/"+mat.name);
                    p.maps[i]=texture ? texture : Texture2D.whiteTexture;
                    p.colors[i]=texture ? Color.white : mat.color;
                }
                pieces.Add(p);
            }
        }

        void DrawShip(UpgradeMenu menu, Matrix4x4 vp)
        {
            bool inside=menu.View.Interior;
            hull.SetMatrix("_ShipVP",vp);
            hull.SetVector("_LightDir", (Vec(menu.View.Up)*.78f - Vec(menu.View.Right)*.47f
                - Vec(menu.View.Forward)*.62f).normalized);
            hull.SetFloat("_Cut",inside ? 1 : 0);
            if (!inside)
            {
                DrawCannons(menu.Plan);
                props.SetFloat("_Saddlery",1);
                props.SetTexture("_MainTex",Texture2D.whiteTexture);
                props.SetVector("_Paint",Vector4.one);
                commands.DrawMesh(ends,Chart,hull,0,0,props);
                props.SetFloat("_Saddlery",0);
            }
            foreach (var p in pieces)
            {
                if (inside && !p.kit && (!ShipFittings.Inside(p.name) ||
                    (!menu.View.Hull && p.name!=ShipFittings.Workshop))) continue;
                if (!ShipFittings.Visible(p.name,p.kit,menu.Plan,out var tint)) continue;
                for(int i=0;i<p.maps.Length;i++)
                {
                    props.SetTexture("_MainTex",p.maps[i]);
                    var color=p.colors[i]*tint;
                    props.SetVector("_Paint",QualitySettings.activeColorSpace==ColorSpace.Linear ? color.linear : color);
                    commands.DrawMesh(p.mesh,p.matrix,hull,i,0,props);
                }
            }
        }

        void DrawCannons(Refit plan)
        {
            var model = Matrix4x4.TRS(GunView.ModelOffset,GunView.ModelFacing,GunView.ModelScale);
            props.SetVector("_Paint",Color.white);
            props.SetTexture("_MainTex",cannon[0].sharedMaterial.mainTexture);
            for (int i=0; i<GunBattery.Count; i++)
            {
                var gun = plan[Refit.Gun(i)];
                if (gun == Part.Empty) continue;
                var mount = Chart * Matrix4x4.TRS(GunBattery.Pivot(i),GunBattery.Bore(i,0,0),Vector3.one);
                var barrel = mount * Matrix4x4.TRS(Vector3.zero,Quaternion.Euler(-10.6f,0,0),
                    GunView.BoreScale(ShipFittings.BarrelScale(gun))) * Matrix4x4.Rotate(Quaternion.Inverse(GunView.RestPitch));
                foreach (var part in cannon)
                {
                    var pose = GunView.BarrelPart(part.name) ? barrel : mount;
                    commands.DrawMesh(part.GetComponent<MeshFilter>().sharedMesh,
                        pose * model * part.localToWorldMatrix,hull,0,0,props);
                }
            }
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

        void DrawCrew(ShipModel model,bool inspect,Matrix4x4 vp,Inspection v)
        {
            hull.SetMatrix("_ShipVP",vp);
            hull.SetVector("_LightDir",(Vec(v.Up)*.7f-Vec(v.Right)*.43f-Vec(v.Forward)*.75f).normalized);
            hull.SetFloat("_Cut",0);
            props.SetVector("_Paint",Color.white);
            foreach(var figure in model.Figures)
            {
                var matrix=Matrix4x4.TRS(Vec(figure.feet),Quaternion.LookRotation(Vec(figure.forward)),
                    inspect ? new Vector3(-1,1,1)*1.065f : Vector3.one*.92f);
                PirateModel.DrawOutfit((int)figure.role,figure.outfit,figure.face,matrix,commands,hull,props,figure.strap);
            }
        }

        public RenderTexture Render(UpgradeMenu menu)
        {
            var view=menu.Camera;
            Resize(view);
            var model=menu.Vessel;
            model.Sync(menu);
            if(version==model.Version && pose==view.Revision && target.IsCreated()) return target;
            version=model.Version;
            pose=view.Revision;
            if(!target.IsCreated()) target.Create();
            var camera=Matrix4x4.identity;
            Vector4 Row(V axis) => new Vector4(axis.X,axis.Y,axis.Z,-V.Dot(axis,view.Eye));
            camera.SetRow(0,Row(view.Right));
            camera.SetRow(1,Row(view.Up));
            camera.SetRow(2,Row(-view.Forward));
            float fov=2*Mathf.Atan(.5f*view.Height/Inspection.Focal)*Mathf.Rad2Deg;
            var projection=Matrix4x4.Perspective(fov,view.Width/(float)view.Height,.08f,220f);
            var vp=GL.GetGPUProjectionMatrix(projection,true)*camera;
            commands.Clear();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true,true,Color.clear);
            if (!menu.ManagingCrew) DrawShip(menu,vp);
            DrawCrew(model,menu.ManagingCrew,vp,view);
            Graphics.ExecuteCommandBuffer(commands);
            return target;
        }

        public void Dispose()
        {
            commands.Release();
            foreach(var mesh in shaped) Release(mesh);
            if(target) { target.Release(); Release(target); }
            Release(hull);
        }

        static void Release(Object item)
        {
            if(Application.isPlaying) Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }
    }
}
