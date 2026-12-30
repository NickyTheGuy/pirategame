using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Follow water from the wet lip to the current bilge. Only the mouth
    // and the splash follow the planking. The arc falls with sea gravity.
    internal sealed class LeakJet
    {
        const int Sides=16, Rings=19, Drops=42;
        const int Core=Sides*Rings, Shell=(Rings-1)*Sides*6;
        static readonly int[] Faces=Topology();
        readonly List<Vector3> vertices=new(Core+5*Drops), normals=new(Core+5*Drops);
        readonly List<Vector4> flow=new(Core+5*Drops);
        readonly Mesh mesh=new() { name="Water through broken planks" };
        readonly Transform origin;
        readonly MeshRenderer renderer;

        internal LeakJet(Transform source,Material water)
        {
            origin=source;
            mesh.MarkDynamic();
            source.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            source.gameObject.layer=LayerMask.NameToLayer("Water");
            renderer=source.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=water;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // The skin and droplets use a single transparent draw. Only the
        // number of droplets changes, so reuse the same prefix of indices.
        static int[] Topology()
        {
            var triangles=new int[Shell+18*Drops];
            int cursor=0;
            void Tri(int a,int b,int c)
            {
                triangles[cursor++]=a; triangles[cursor++]=b; triangles[cursor++]=c;
            }
            for(int j=1;j<Rings;j++)
                for(int i=0;i<Sides;i++)
                {
                    int k=(j-1)*Sides+i,l=(j-1)*Sides+(i+1)%Sides;
                    Tri(k,l,l+Sides); Tri(k,l+Sides,k+Sides);
                }
            for(int i=Core;i<Core+5*Drops;i+=5)
                for(int j=0;j<3;j++)
                {
                    int a=i+j+1,b=i+(j+1)%3+1;
                    Tri(i,b,a); Tri(i+4,a,b);
                }
            return triangles;
        }

        void Drop(Vector3 p,Vector3 axis,float width,float stretch,float time,float foam)
        {
            var cross=Vector3.Cross(axis,Mathf.Abs(axis.z)<.92f ? Vector3.forward : Vector3.up).normalized;
            var other=Vector3.Cross(axis,cross);
            void Point(Vector3 n,float scale=1)
            {
                vertices.Add(p+n*(scale*width));
                normals.Add(n);
                flow.Add(new Vector4(n.x,time,n.y,-foam));
            }
            Point(-axis,stretch);
            Point(cross);
            Point(-.5f*cross+.8660254f*other);
            Point(-.5f*cross-.8660254f*other);
            Point(axis,stretch);
        }

        internal void Draw(float time,float severity,HoldWater water,HullDamage.Hole cut,Plane[] frustum,
            float covered,float seated)
        {
            float fill=cut.Fill,opening=cut.Radius;
            var start=origin.position-origin.up*(opening*(1-fill));
            // Water still enters at full rate behind the loose patch. Show
            // the runoff at the lower edge of the .165 m brace. Preserve
            // the original trajectory when the carpenter takes it away.
            var lip=origin.position-origin.up*.096f+origin.forward*.057f;
            start=Vector3.Lerp(start,lip,seated);
            float gap=start.y-water.Height(start);
            float exposed=gap+opening*fill;
            var normal=origin.forward;
            float head=Mathf.Max(0,cut.Depth+opening*(1-fill));
            var stream=Vector2.zero;
            if(gap<.28f)
            {
                float spread=Mathf.Clamp(.38f+1.28f*severity+.53f*Mathf.Sqrt(head)+.38f*gap,.31f,2.48f);
                stream=new Vector2(normal.x,normal.z).normalized*(spread*Mathf.Clamp01(1-gap/.28f));
            }
            if(gap<=0)
            {
                water.Feed(cut.Index,start,severity*severity,stream);
                renderer.enabled=false;
                return;
            }

            // Use the pressure head over the centre of the submerged part.
            // The leak, repair, damage and water amounts remain authoritative.
            var vertical=water.Vertical;
            float speed=.58f*severity+Mathf.Min(2.67f,Mathf.Sqrt(19.62f*head)*.84f);
            float rise=Mathf.Clamp(normal.y,-.31f,.18f)+.05f;
            var velocity=(Vector3.ProjectOnPlane(normal,Vector3.up).normalized+Vector3.up*rise)*speed;
            velocity=Vector3.Lerp(velocity,normal*.144f-vertical*1.136f,covered);
            var g=vertical*4.905f;
            // Use the same sloping, heaving surface as the bilge shader.
            Vector3 Path(float t) => start+(velocity-g*t)*t;
            float Flight(float level)
            {
                float d=start.y-level+.018f;
                return d>0 ? (velocity.y+Mathf.Sqrt(velocity.y*velocity.y+4*g.y*d))/(2*g.y) : 0;
            }
            float duration=Flight(water.Level);
            duration=Flight(water.Height(Path(duration)));
            duration=Flight(water.Height(Path(duration)));
            var splash=Path(duration);
            water.Feed(cut.Index,splash,severity*severity,stream);
            var bounds=new Bounds(start,Vector3.one*(opening*3.2f));
            bounds.Encapsulate(new Bounds(splash,Vector3.one*.95f));
            renderer.enabled=GeometryUtility.TestPlanesAABB(frustum,bounds);
            if(!renderer.enabled) return;

            vertices.Clear(); normals.Clear(); flow.Clear();
            var local=origin.worldToLocalMatrix;
            float clock=time+.61f*cut.Index;
            float spray=severity*Mathf.Clamp01(exposed/.1f);
            float jetWidth=Mathf.Lerp(1,.31f,covered);
            float radius=.52f*Mathf.Min(.21f,opening)*severity*jetWidth;
            opening*=jetWidth;
            for(int j=0;j<Rings;j++)
            {
                float f=Mathf.Max(0,(j-2f)/(Rings-3));
                float t=f*duration;
                float advect=clock-t;
                var centre=local.MultiplyPoint3x4(Path(t));
                var speedNow=velocity-g*(2*t);
                var axis=local.MultiplyVector(speedNow).normalized;
                var up=Vector3.Cross(axis,Vector3.right).normalized;
                var across=Vector3.Cross(up,axis);
                if(j<2)
                {
                    // Stay attached to the actual wound even as the
                    // visible ribbon spills down under the patch.
                    centre.y= -cut.Radius*(1-fill)-(j==1 ? .046f*seated : 0);
                    centre.z=j==0 ? -.098f : Mathf.Lerp(-.071f,.019f,seated);
                    up=Vector3.up; across=Vector3.right;
                }
                else
                {
                    centre+=radius*f*(across*(.33f*Mathf.Sin(24*advect)+.21f*Mathf.Cos(47*advect))+
                        up*(.37f*Mathf.Sin(31*advect)+.16f*Mathf.Sin(63*advect)));
                }
                float r=radius*Mathf.Sqrt(speed/Mathf.Max(.18f,speedNow.magnitude))*
                    (1+.111f*Mathf.Cos(23*advect)+.079f*Mathf.Sin(38*advect));
                for(int i=0;i<Sides;i++)
                {
                    float a=2*Mathf.PI*i/Sides+.55f*f;
                    float sin=Mathf.Sin(a),cos=Mathf.Cos(a);
                    float wave=1+.16f*Mathf.Sin(3*a-19*advect)+.105f*Mathf.Sin(5*a-37*advect)
                        +f*.17f*Mathf.Cos(7*a+49*advect);
                    float x=j==0 ? opening*1.45f*Mathf.Sqrt(fill) : j==1 ? opening*.88f*severity*wave : r*1.29f*wave;
                    float y=j==0 ? opening*fill : Mathf.Min(opening*fill,j==1 ? opening*.74f*severity*wave : r*wave);
                    vertices.Add(centre+up*(y*sin)+across*(x*cos));
                    normals.Add((up*(sin*1.23f)+across*cos).normalized);
                    flow.Add(new Vector4(cos,advect,sin,f));
                }
            }

            for(int i=0;i<Drops;i++)
            {
                float f=Mathf.Repeat(clock*(3.15f+i%4*.4f)+.381f*i,1);
                var outwards=new Vector3(Mathf.Cos(i*2.4f),0,Mathf.Sin(i*2.4f));
                bool falling=i%3==0 && duration>0;
                var p=falling ? Path(f*duration)+outwards*(radius*(.94f+1.72f*f))-vertical*(f*f*.061f)
                    : splash+outwards*(f*(.188f+.032f*(i%4))*severity)+velocity*(.034f*f);
                if(!falling) p.y=water.Height(p)+.008f+(i%2==0 ? (.27f+.041f*(i%5))*f*(1-f) : 0);
                if(falling && p.y<water.Height(p)) continue;
                var v=falling ? velocity-g*(2*duration*f) : outwards+vertical*(1-2*f);
                float r=(falling ? .009f : .02f)*(1-.75f*f)*spray;
                Drop(local.MultiplyPoint3x4(p),local.MultiplyVector(v).normalized,r,
                    falling ? 2.47f : 1.18f,clock-f,falling ? .42f : .88f);
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0,flow);
            mesh.SetTriangles(Faces,0,Shell+18*((vertices.Count-Core)/5),0);
        }

        internal void Close() => Object.Destroy(mesh);
    }
}
