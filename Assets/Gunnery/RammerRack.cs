using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Gunnery
{
    // One staff per physical port. The chocks ride the carriage, so the
    // same shaft stays in sight through recoil, a traverse and a change of crew.
    internal sealed class RammerRack
    {
        internal readonly Transform Mount, Staff;
        internal bool Parked => Staff.localPosition.sqrMagnitude<.000001f;
        Vector3 start;
        Quaternion facing,rest,reverse;
        internal Quaternion Stowed => Mount.rotation*reverse;
        Vector3 pivot,hook;
        float withdrawing,depth;

        internal RammerRack(Transform mount,Transform staff)
        {
            Mount=mount;
            Staff=staff;
        }

        internal void Fit(Vector3 pivot,float size=1,bool bow=false,int lane=0)
        {
            this.pivot=pivot;
            rest=GunLoading.Bearing(pivot,out int side,bow,lane);
            reverse=side<0 ? Quaternion.Euler(0,180,0) : Quaternion.identity;
            Mount.localScale=Vector3.one*size;
            Staff.localScale=Vector3.one/size;
            hook=GunLoading.Chocks(side,size);
            Follow(0,0);
            Park();
        }

        internal void Follow(float yaw,float travel)
        {
            var turn=rest*Quaternion.Euler(0,yaw,0);
            Mount.SetLocalPositionAndRotation(pivot+turn*(hook-Vector3.forward*travel),turn*reverse);
        }

        internal void Park()
        {
            Staff.SetLocalPositionAndRotation(Vector3.zero,reverse);
            withdrawing=0;
        }

        internal void Grip(Vector3 point,Quaternion angle,float inserted)
        {
            Staff.SetPositionAndRotation(point,angle);
            depth=inserted*Staff.localScale.x;
            withdrawing=0;
        }

        // A stand-by order or a hit can release a gun in mid-stroke. Clear
        // the muzzle on the current axis before settling back in the chocks.
        internal void Release(float dt)
        {
            if(Parked) return;
            if(withdrawing==0)
            {
                start=Staff.localPosition;
                facing=Staff.localRotation;
            }
            withdrawing+=dt;
            if(withdrawing>=.42f) { Park(); return; }
            float pull=Mathf.SmoothStep(0,1,withdrawing/.16f);
            float across=Mathf.SmoothStep(0,1,(withdrawing-.14f)/.145f);
            float lower=Mathf.SmoothStep(0,1,(withdrawing-.21f)/.21f);
            var at=start+facing*Vector3.forward*(depth*pull);
            at.x*=1-across;
            at.y=(at.y+.52f*lower)*(1-lower);
            at.z*=1-lower;
            Staff.SetLocalPositionAndRotation(at,
                Quaternion.Slerp(facing,reverse,lower));
        }
    }

    // Two shared, instanced meshes across the whole fleet. The firearm
    // finish takes wood grain, paint and metal from a single vertex stream.
    internal sealed class RammerModel
    {
        readonly Material finish;
        readonly MaterialPropertyBlock instances=new();
        readonly Mesh rod,stand;

        internal RammerModel()
        {
            finish=new Material(Resources.Load<Shader>("Pistols/Flintlock")) {
                name="Rammer ash and brass",enableInstancing=SystemInfo.supportsInstancing };
            finish.SetTexture("_Grain",Resources.Load<Texture2D>("JackalPaint/Ash"));
            var points=new List<Vector3>();
            var uv=new List<Vector2>();
            var colours=new List<Color>();
            var triangles=new List<int>();
            var iron=new Color(.084f,.048f,.039f);
            var brass=new Color(.62f,.32f,.09f);
            var ash=new Color(1,1,1,.5f);
            var oak=new Color(.45f,.225f,.135f,.5f);

            void Turn(Vector3 origin,bool vertical,float from,float to,float radius,Color tint,int sides=12,bool across=false)
            {
                void Point(float along,float r,int i)
                {
                    float angle=i*2*Mathf.PI/sides;
                    var p=new Vector3(Mathf.Cos(angle)*r,Mathf.Sin(angle)*r,along);
                    points.Add(origin+(vertical ? new Vector3(p.x,p.z,-p.y) : across ? new Vector3(p.z,p.y,-p.x) : p));
                    colours.Add(tint);
                    uv.Add(new Vector2(along+.56f,.29f*i/sides));
                }
                int n=points.Count;
                for(int i=0;i<sides;i++)
                {
                    Point(from,radius,i);
                    Point(to,radius,i);
                    int a=n+i*2,b=n+((i+1)%sides)*2;
                    triangles.AddRange(new[]{a,b,a+1,b,b+1,a+1});
                }
                for(int end=0;end<2;end++)
                {
                    int first=points.Count;
                    for(int i=0;i<sides;i++)
                        Point(end==0 ? from : to,radius,end==0 ? -i : i);
                    for(int i=2;i<sides;i++) triangles.AddRange(new[]{first,first+i-1,first+i});
                }
            }
            Mesh Build(string name)
            {
                var mesh=new Mesh {name=name};
                mesh.SetVertices(points);
                mesh.SetColors(colours);
                mesh.SetUVs(0,uv);
                mesh.SetTriangles(triangles,0);
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                points.Clear(); colours.Clear(); uv.Clear(); triangles.Clear();
                return mesh;
            }

            const float half=GunLoading.RodLength*.5f;
            Turn(default,false,-half+.108f,half-.037f,.024f,ash);
            Turn(default,false,-half,-half+.108f,.072f,new Color(.81f,.6f,.34f,.22f),16);
            Turn(default,false,-half+.088f,-half+.108f,.073f,iron,16);
            Turn(default,false,-half+.108f,-half+.152f,.041f,brass);
            Turn(default,false,half-.044f,half,.031f,iron);
            Turn(default,false,half-.054f,half-.043f,.029f,brass);
            rod=Build("Ash rammer");
            foreach(float z in new[]{-.246f,.246f})
            {
                var at=Vector3.forward*z;
                Turn(at-Vector3.up*.195f,false,-.211f,.038f,.045f,iron,8,true);
                Turn(at-Vector3.up*.195f,false,.038f,.047f,.023f,brass,8,true);
                Turn(at,true,-.198f,-.034f,.038f,oak,8);
                Turn(at,true,-.101f,-.079f,.046f,brass,8);
                Turn(at,true,-.063f,-.024f,.056f,iron,8);
                foreach(int side in new[]{-1,1})
                    Turn(at+Vector3.right*(side*.041f),true,-.039f,.023f,.012f,brass,8);
            }
            stand=Build("Carriage chocks");
        }

        internal RammerRack Make(Transform deck)
        {
            Transform Fit(Transform parent,Mesh shape)
            {
                var node=new GameObject(shape.name);
                node.transform.SetParent(parent,false);
                node.AddComponent<MeshFilter>().sharedMesh=shape;
                var part=node.AddComponent<MeshRenderer>();
                part.sharedMaterial=finish;
                part.SetPropertyBlock(instances);
                return node.transform;
            }
            var mount=Fit(deck,stand);
            return new RammerRack(mount,Fit(mount,rod));
        }

        internal void Close()
        {
            Object.Destroy(rod);
            Object.Destroy(stand);
            Object.Destroy(finish);
        }
    }
}
