using UnityEngine;

namespace PirateGame.Gunnery
{
    // Roll the two pairs of trucks in the prefab's own space. Turning the
    // scaled wheels in deck space would make their contact patches bob.
    internal sealed class GunTackle
    {
        readonly Transform front,rear;
        readonly Mesh ropes;
        const int Segments=12, Sides=6, Half=(Segments+1)*Sides;
        readonly Vector3[] points=new Vector3[Half*2], normals=new Vector3[Half*2];
        static readonly Vector2[] Circle=CrossSection();
        float lastRoll=-1, lastYaw;

        static Vector2[] CrossSection()
        {
            var circle=new Vector2[Sides];
            for(int j=0;j<Sides;j++)
            {
                float angle=2*Mathf.PI*j/Sides;
                circle[j]=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            }
            return circle;
        }

        internal GunTackle(Transform model,MeshRenderer[] pieces,Transform bed,Material paint)
        {
            Transform Axle(float z)
            {
                var axle=new GameObject("Truck axle").transform;
                axle.SetParent(model,false);
                axle.localPosition=new Vector3(0,.678f,z);
                return axle;
            }
            rear=Axle(.014f);
            front=Axle(-2.686f);
            foreach(var part in pieces)
            {
                var p=part.transform;
                if(!p.name.StartsWith("Wheel") && !(p.name.StartsWith("Screw") && Mathf.Abs(p.localPosition.x)>1.5f)) continue;
                var axle=p.localPosition.z < -1.3f ? front : rear;
                p.SetParent(axle,false);
                p.localPosition-=axle.localPosition;
            }

            // Both ropes share one small opaque mesh. A round section keeps the
            // line lit consistently as the gunner or the camera moves around it.
            var rope=new GameObject("Breeching");
            rope.transform.SetParent(bed,false);
            ropes=new Mesh { name="Carriage breeching" };
            ropes.MarkDynamic();
            ropes.vertices=points;
            var indices=new int[2*Segments*Sides*6];
            int k=0;
            for(int half=0;half<2;half++)
            for(int i=0;i<Segments;i++)
            for(int j=0;j<Sides;j++)
            {
                int start=half*Half+i*Sides;
                int a=start+j,b=start+(j+1)%Sides;
                indices[k++]=a; indices[k++]=b; indices[k++]=a+Sides;
                indices[k++]=b; indices[k++]=b+Sides; indices[k++]=a+Sides;
            }
            ropes.triangles=indices;
            rope.AddComponent<MeshFilter>().sharedMesh=ropes;
            var renderer=rope.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=paint;
            var tint=new MaterialPropertyBlock();
            tint.SetColor("_BaseColor",new Color(.58f,.39f,.205f));
            renderer.SetPropertyBlock(tint);
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        internal void Move(float roll,float yaw)
        {
            if(lastRoll==roll && lastYaw==yaw) return;
            lastRoll=roll;
            lastYaw=yaw;
            // The model faces -Z, so positive local X rotation rolls it inboard.
            rear.localRotation=front.localRotation=Quaternion.Euler(roll*Mathf.Rad2Deg/(.67f*GunView.ModelScale.y),0,0);
            var undo=Quaternion.Euler(0,-yaw,0);
            SetLine(0,-1,undo,roll);
            SetLine(Half,1,undo,roll);
            ropes.vertices=points;
            ropes.normals=normals;
            ropes.RecalculateBounds();
        }

        void SetLine(int start,int sign,Quaternion undo,float roll)
        {
            var eye=undo*new Vector3(sign*.78f,-.413f,.64f);
            var ring=new Vector3(sign*.36f,-.332f,-.531f-roll);
            float slack=Mathf.SmoothStep(1,0,roll/.71f);
            var sag=new Vector3(sign*(.085f+.14f*slack),-.32f*slack,0);
            for(int i=0;i<=Segments;i++)
            {
                float u=i/(float)Segments;
                var centre=Vector3.Lerp(ring,eye,u)+4*u*(1-u)*sag;
                var tangent=(eye-ring+4*(1-2*u)*sag).normalized;
                var x=Vector3.Cross(Vector3.up,tangent).normalized;
                var y=Vector3.Cross(tangent,x);
                foreach(var unit in Circle)
                {
                    var normal=x*unit.x+y*unit.y;
                    normals[start]=normal;
                    points[start++]=centre+normal*.024f;
                }
            }
        }

        internal void Close() => Object.Destroy(ropes);
    }

    // All three patrol hulls use the same combined truck and breeching mesh.
    // Keep its material groups and draw calls. Cache the moving vertices once.
    internal sealed class PatrolTrucks
    {
        readonly Mesh mesh;
        readonly Matrix4x4 local;
        readonly Vector3[] points,normals;
        readonly struct Binding
        {
            internal readonly int Index;
            internal readonly Vector3 Rest,Normal;
            internal readonly float Weight;
            internal Binding(int i,Vector3 p,Vector3 n,float weight)
                => (Index,Rest,Normal,Weight)=(i,p,n,weight);
        }
        readonly Binding[] bindings;
        float roll=-1, yaw;

        internal PatrolTrucks(MeshFilter filter,Transform carriage)
        {
            var toGun=carriage.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            local=toGun.inverse;
            // Own the copy explicitly in both the player and the editor drill.
            mesh=Object.Instantiate(filter.sharedMesh);
            filter.sharedMesh=mesh;
            mesh.MarkDynamic();
            var materials=filter.GetComponent<MeshRenderer>().sharedMaterials;
            var cord=new bool[mesh.vertexCount];
            for(int m=0;m<materials.Length;m++)
                if(materials[m].name=="Cord")
                    foreach(int index in mesh.GetIndices(m)) cord[index]=true;
            points=mesh.vertices;
            normals=mesh.normals;
            var moving=new System.Collections.Generic.List<Binding>();
            for(int i=0;i<points.Length;i++)
            {
                var p=toGun.MultiplyPoint3x4(points[i]);
                float side=Mathf.Abs(p.x);
                // The iron eyes at the outer ends of the rope stay on the ship.
                if(cord[i] || side>.65f)
                {
                    float weight=cord[i] ? Mathf.InverseLerp(-.765f,.615f,p.z) : 1;
                    moving.Add(new Binding(i,p,default,weight));
                }
                else if(side>.37f && side<.59f && p.y<-.423f)
                    moving.Add(new Binding(i,p,toGun.MultiplyVector(normals[i]),-1));
            }
            bindings=moving.ToArray();
        }

        internal void Move(float distance,float traverse)
        {
            if(distance==roll && traverse==yaw) return;
            roll=distance;
            yaw=traverse;
            var spin=Matrix4x4.Rotate(Quaternion.Euler(-roll*Mathf.Rad2Deg/.18f,0,0));
            var undo=Quaternion.Euler(0,-yaw,0);
            float lift=Mathf.SmoothStep(0,.26f,roll/.71f);
            // Precompose the two axle rotations and the two anchor offsets
            // once per movement, leaving one transform per moving vertex.
            var rotate=local*spin;
            Vector3 Offset(float z)
            {
                var axle=new Vector3(0,-.607f,z);
                return local.MultiplyVector(axle-spin.MultiplyVector(axle));
            }
            Vector3 Anchor(float side)
            {
                var eye=new Vector3(side,-.433f,.615f);
                return undo*eye-eye+Vector3.forward*distance;
            }
            var aft=Offset(-.557f);
            var fore=Offset(.286f);
            var left=Anchor(-.757f);
            var right=Anchor(.757f);
            foreach(var b in bindings)
            {
                var p=b.Rest;
                if(b.Weight<0)
                {
                    points[b.Index]=rotate.MultiplyPoint3x4(p)+(p.z>0 ? fore : aft);
                    normals[b.Index]=rotate.MultiplyVector(b.Normal);
                }
                else
                {
                    float u=b.Weight;
                    p+=(p.x>0 ? right : left)*u;
                    p.y+=lift*4*u*(1-u);
                    points[b.Index]=local.MultiplyPoint3x4(p);
                }
            }
            mesh.vertices=points;
            mesh.normals=normals;
            mesh.RecalculateBounds();
        }

        internal void Close() => Object.Destroy(mesh);
    }
}
