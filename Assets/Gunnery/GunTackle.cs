using UnityEngine;

namespace PirateGame.Gunnery
{
    // Roll the two pairs of trucks in the prefab's own space. Turning the
    // scaled wheels in deck space would make their contact patches bob.
    internal sealed class GunTackle
    {
        internal readonly Transform Model,Front,Rear;
        readonly Mesh ropes;
        const int Segments=12, Sides=6, Half=(Segments+1)*Sides;
        readonly Vector3[] points=new Vector3[Half*2], normals=new Vector3[Half*2];
        static readonly Vector2[] Circle=CrossSection();
        float lastRoll=-1, lastYaw;
        Vector2 lastSnap;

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

        internal GunTackle(Transform model,Transform bed,Material paint)
        {
            Transform Axle(Vector3 position)
            {
                var axle=new GameObject("Truck axle").transform;
                axle.SetParent(model,false);
                axle.localPosition=position;
                return axle;
            }
            Model=model;
            Rear=Axle(CarriageModel.Rear);
            Front=Axle(CarriageModel.Front);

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

        internal void Move(float roll,float yaw,Vector2 snap=default)
        {
            if(lastRoll==roll && lastYaw==yaw && lastSnap.Equals(snap)) return;
            // Traverse and rope vibration don't turn either axle.
            if(lastRoll!=roll)
                Rear.localRotation=Front.localRotation=Quaternion.Euler(roll*Mathf.Rad2Deg/(.67f*GunView.ModelScale.y),0,0);
            lastSnap=snap;
            lastRoll=roll;
            lastYaw=yaw;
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
            var pulse=new Vector3(.34f*sign,1,0);
            var gradient=pulse*(lastSnap.y-lastSnap.x);
            sag+=pulse*lastSnap.x;
            for(int i=0;i<=Segments;i++)
            {
                float u=i/(float)Segments;
                var bend=sag+u*gradient;
                float weight=4*u*(1-u);
                var centre=Vector3.Lerp(ring,eye,u)+weight*bend;
                var tangent=(eye-ring+4*(1-2*u)*bend+weight*gradient).normalized;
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

        internal bool CheckEnds()
        {
            float saved=lastRoll,angle=lastYaw;
            var snap=lastSnap;
            Vector3 Centre(int first)
            {
                Vector3 sum=default;
                for(int i=0;i<Sides;i++) sum+=points[first+i];
                return sum/Sides;
            }
            bool ok=true;
            foreach(float yaw in new[]{-27f,0,27f})
            foreach(float roll in new[]{0,.71f,1.32f,0})
            {
                Move(roll,yaw,GunLoading.Snap(.21f));
                foreach(int side in new[]{-1,1})
                {
                    int first=side<0 ? 0 : Half;
                    ok&=Vector3.Distance(Centre(first),new Vector3(side*.36f,-.332f,-.531f-roll))<.001f;
                    var eye=Quaternion.Euler(0,yaw,0)*Centre(first+Half-Sides);
                    ok&=Vector3.Distance(eye,new Vector3(side*.78f,-.413f,.64f))<.001f;
                }
            }
            Move(Mathf.Max(0,saved),angle,snap);
            return ok;
        }

        internal void Close() => Object.Destroy(ropes);
    }

    // The three original patrols have separate truck and side-tackle meshes.
    // Both ride the carriage. Counter the carriage pose at each fixed block
    // and deck coil, and blend the rope rings between their two fittings.
    internal sealed class PatrolTrucks
    {
        readonly Mesh mesh;
        readonly Matrix4x4 local;
        readonly Vector3[] points,normals;
        readonly struct Binding
        {
            internal readonly int Index;
            internal readonly Vector3 Rest,Normal;
            internal readonly float Weight,Arc,Bend;
            internal Binding(int i,Vector3 p,Vector3 n,float weight)
            {
                (Index,Rest,Normal,Weight)=(i,p,n,weight);
                Arc=4*weight*(1-weight);
                Bend=weight>0 && weight<1 ? Mathf.Sin(Mathf.PI*weight) : 0;
            }
        }
        readonly Binding[] bindings,wheels,strop;
        readonly bool tackles;
        float roll=-1, yaw, pitch;
        Vector2 vibration;

        internal PatrolTrucks(MeshFilter filter,Transform carriage,bool tackles=false)
        {
            this.tackles=tackles;
            var toGun=carriage.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            local=toGun.inverse;
            mesh=Object.Instantiate(filter.sharedMesh);
            filter.sharedMesh=mesh;
            mesh.MarkDynamic();
            var materials=filter.GetComponent<MeshRenderer>().sharedMaterials;
            var cord=new bool[mesh.vertexCount];
            for(int m=0;m<materials.Length;m++)
                if(materials[m].name.StartsWith("Cord"))
                    foreach(int index in mesh.GetIndices(m)) cord[index]=true;
            points=mesh.vertices;
            normals=mesh.normals;
            var moving=new System.Collections.Generic.List<Binding>();
            var rolling=new System.Collections.Generic.List<Binding>();
            var tilting=new System.Collections.Generic.List<Binding>();
            for(int i=0;i<points.Length;i++)
            {
                var p=toGun.MultiplyPoint3x4(points[i]);
                float side=Mathf.Abs(p.x);
                if(tackles)
                {
                    // Two blocks, three falls, a tail to a coil on deck
                    // and a short strop up to the button on the breech.
                    float weight;
                    if(p.z<-.63f)
                    {
                        if(!cord[i]) continue; // Seizing at the carriage.
                        weight=Mathf.InverseLerp(.457f,0,side);
                        tilting.Add(new Binding(i,p,default,weight));
                        continue;
                    }
                    if(p.z>.38f || p.y<-.73f) weight=1;
                    else if(cord[i] && p.y<-.37f) weight=Mathf.InverseLerp(-.338f,-.758f,p.y);
                    else if(cord[i])
                    {
                        float u=((side-.495f)*.458f+(p.z+.23f)*.546f)/(.458f*.458f+.546f*.546f);
                        weight=Mathf.Clamp01(Mathf.Round(7*u)/7);
                    }
                    else if(side>.7f) weight=1;
                    else continue;
                    moving.Add(new Binding(i,p,default,weight));
                }
                else if(cord[i] || side>.65f)
                {
                    // Quantize by whole tube rings so the end cap cannot shear.
                    float u=cord[i] ? Mathf.Round(12*Mathf.InverseLerp(-.765f,.615f,p.z))/12 : 1;
                    moving.Add(new Binding(i,p,default,u));
                }
                else if(GunLoading.Truck(p.y,p.z,1)!=0)
                    rolling.Add(new Binding(i,p,toGun.MultiplyVector(normals[i]),-1));
            }
            bindings=moving.ToArray();
            wheels=rolling.ToArray();
            strop=tilting.ToArray();
            Move(0,0);
        }

        internal void Move(float distance,float traverse,float elevation=0,Vector2 snap=default)
        {
            bool rolling=distance!=roll;
            bool pulling=rolling || traverse!=yaw || (!tackles && !vibration.Equals(snap));
            bool tilting=tackles && (roll<0 || pitch!=elevation);
            if(!pulling && !tilting) return;
            vibration=snap;
            roll=distance;
            yaw=traverse;
            pitch=elevation;

            // Only recoil spins a wheel. The strop over the breech follows
            // pitch alone. Moving one must not rewrite the other's vertices.
            if(rolling && wheels.Length!=0)
            {
                var spin=Matrix4x4.Rotate(Quaternion.Euler(-roll*Mathf.Rad2Deg/GunLoading.Radius,0,0));
                var rotate=local*spin;
                Vector3 Offset(float z)
                {
                    var axle=new Vector3(0,GunLoading.Height,z);
                    return local.MultiplyVector(axle-spin.MultiplyVector(axle));
                }
                var aft=Offset(GunLoading.Rear);
                var fore=Offset(GunLoading.Front);
                foreach(var b in wheels)
                {
                    points[b.Index]=rotate.MultiplyPoint3x4(b.Rest)+(b.Rest.z>0 ? fore : aft);
                    normals[b.Index]=rotate.MultiplyVector(b.Normal);
                }
                mesh.normals=normals;
            }
            if(tilting)
            {
                var raise=Quaternion.Euler(-pitch,0,0);
                float xx=raise.x*(raise.x*2),wx=raise.w*(raise.x*2);
                double turn=1.0-xx;
                for(int i=0;i<strop.Length;i++)
                {
                    ref readonly var b=ref strop[i];
                    var p=b.Rest;
                    var lifted=new Vector3(p.x,(float)(turn*p.y-(double)wx*p.z),(float)((double)wx*p.y+turn*p.z));
                    points[b.Index]=local.MultiplyPoint3x4(Vector3.Lerp(p,lifted,b.Weight));
                }
            }
            if(pulling)
            {
                var undo=Quaternion.Euler(0,-yaw,0);
                float tight=Mathf.SmoothStep(0,1,roll/.71f);
                // Traverse has only a Y component. Keep the same quaternion
                // products and float rounding as the full vector multiply.
                float yy=undo.y*(undo.y*2),wy=undo.w*(undo.y*2);
                double turn=1.0-yy;
                for(int i=0;i<bindings.Length;i++)
                {
                    ref readonly var b=ref bindings[i];
                    float u=b.Weight;
                    var p=b.Rest;
                    var fixedEnd=new Vector3((float)(turn*p.x+(double)wy*p.z),p.y,
                        (float)(turn*p.z-(double)wy*p.x)+distance);
                    p=Vector3.Lerp(p,fixedEnd,u);
                    if(!tackles && u>0 && u<1)
                    {
                        float hand=Mathf.Sign(b.Rest.x);
                        float radial=hand*b.Rest.x-(.458f+.299f*u);
                        float arc=b.Arc;
                        p.x=hand*Mathf.Max(.646f+radial,hand*p.x+(.16f-.09f*tight)*arc);
                        p.y+=(.045f+.207f*tight)*b.Bend+arc*Mathf.Lerp(snap.x,snap.y,u);
                    }
                    points[b.Index]=local.MultiplyPoint3x4(p);
                }
            }
            mesh.vertices=points;
            mesh.RecalculateBounds();
        }

        internal bool CheckEnds()
        {
            float saved=roll,angle=yaw,lift=pitch;
            var snap=vibration;
            var inverse=local.inverse;
            int tied=0,free=0,between=0;
            foreach(float turn in new[]{-27f,27f})
            {
                Move(.71f,turn,0,GunLoading.Snap(.21f));
                foreach(var b in bindings)
                {
                    if(b.Weight>0 && b.Weight<1) { between++; continue; }
                    var p=inverse.MultiplyPoint3x4(points[b.Index]);
                    if(b.Weight==1)
                    {
                        p=Quaternion.Euler(0,turn,0)*(p-Vector3.forward*.71f);
                        tied++;
                    }
                    else free++;
                    if(Vector3.Distance(p,b.Rest)>.001f) return false;
                }
            }
            Move(saved,angle,lift,snap);
            Debug.Assert(tied>0 && free>0 && between>0,$"Tackle {mesh.name} anchors {tied} moving {free} falls {between}");
            return tied>0 && free>0 && between>0;
        }

        internal void Close() => Object.Destroy(mesh);
    }
}
