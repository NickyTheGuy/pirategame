using PirateGame.Shipwright;
using UnityEngine;
using UnityEngine.Rendering;
using Kind=PirateGame.Shipwright.StoreFragments.Kind;
using Object=UnityEngine.Object;

namespace PirateGame.Gunnery
{
    // Each broken fitting keeps a single moving mesh, with the same UVs,
    // paint and lighting as the intact stores. No rigidbodies or blockers.
    internal sealed class StoreDebris
    {
        struct Piece
        {
            internal Vector3 p,v,spin;
            internal Quaternion q;
            internal float floor,drag,phase;
            internal bool probed,down,asleep,spent;
        }

        // Only positions change after the fitting comes apart. Keep the
        // original texture coordinates and colours on a separate stream.
        static readonly VertexAttributeDescriptor[] Layout=
        {
            new(VertexAttribute.Position),
            new(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4,1),
            new(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2,1),
            new(VertexAttribute.TexCoord1,VertexAttributeFormat.UNorm8,4,1)
        };

        readonly Transform root;
        readonly Mesh mesh;
        readonly MeshRenderer display;
        Piece[] bodies;
        Vector3[] points;
        StoreFragments pattern;
        StoreBatch batch;
        Vector3 origin;
        float start,last,scale;
        uint bit;
        int slot;

        internal StoreDebris(Transform root)
        {
            this.root=root;
            mesh=new Mesh{name="Shattered deck fittings"};
            mesh.MarkDynamic();
            root.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            display=root.gameObject.AddComponent<MeshRenderer>();
            display.enabled=false;
        }

        void Bind(StoreFragments art)
        {
            if(art==pattern)return;
            pattern=art;
            bodies=new Piece[art.Parts.Length];
            points=new Vector3[art.Rest.Length];
            mesh.Clear(false);
            mesh.SetVertexBufferParams(points.Length,Layout);
            mesh.SetVertexBufferData(art.Pigment,0,0,points.Length,1);
            mesh.SetIndices(art.Faces,MeshTopology.Triangles,0,false);
            mesh.bounds=new Bounds(Vector3.zero,new Vector3(19,14,19));
        }

        internal void Break(StoreBatch from,int ship,StorePlan.Item item,Vector3 incoming,float now)
        {
            batch=from;
            slot=ship;
            start=last=now;
            scale=item.scale;
            bit=item.bit;
            origin=item.at;
            Bind(from.Fragments(item.kind));
            display.sharedMaterial=from.Renderer.sharedMaterial;
            display.enabled=true;
            uint state=unchecked(item.bit*947u+3571u*(uint)(ship+11)+101u*(uint)(now*100));
            float Pick()
            {
                state=unchecked(1664525*state+1013904223);
                return (state>>8)*(1f/16777216);
            }
            for(int j=0;j<bodies.Length;j++)
            {
                ref readonly var part=ref pattern.Parts[j];
                var offset=item.rotation*part.Centre;
                var outwards=Vector3.ProjectOnPlane(offset,Vector3.up);
                if(outwards.sqrMagnitude<.0025f)
                    outwards=Quaternion.Euler(0,360*Pick(),0)*Vector3.right;
                bool cloth=part.Type==Kind.Cloth;
                bool iron=part.Type==Kind.Hoop;
                float force=iron ? .64f : cloth ? .87f : 1;
                var v=outwards.normalized*(.74f+2.51f*Pick())+incoming*(1.7f+3.3f*Pick())
                    +Vector3.up*(1.01f+3.14f*Pick()+.7f*offset.y);
                var spin=new Vector3(Pick()-.5f,Pick()-.5f,Pick()-.5f);
                bodies[j]=new Piece{p=offset*scale,v=v*force,spin=spin*(iron ? 701 : 1427),
                    q=item.rotation,drag=cloth ? 3.44f : iron ? 1.05f : 1.88f,phase=Pick()*6.28f};
            }
        }

        void Stop()
        {
            batch=null;
            display.enabled=false;
        }

        internal void Close()
        {
            Object.Destroy(mesh);
            Object.Destroy(root.gameObject);
        }

        // Query the actual deck near landing, including a different step
        // or a broken rail. Pieces which clear the gunwale keep falling.
        float Floor(PatrolRange range,Vector3 offset)
        {
            var from=origin+offset;
            from.y=origin.y+.69f;
            RaycastHit hit;
            bool found=slot<0 ? range.JackalHull.HullCover(from,Vector3.down,out hit,2.06f)
                : range.DeckBelow(slot,from,out hit);
            if(found && hit.normal.y>.48f)return hit.point.y-origin.y;
            return offset.x*offset.x+offset.z*offset.z<.72f ? 0 : -18;
        }

        static void Settle(ref Piece b,in StoreFragments.Part part,float dt)
        {
            var normal=b.q*part.Normal;
            if(normal.y<0)normal=-normal;
            var target=Quaternion.FromToRotation(normal,Vector3.up)*b.q;
            b.q=Quaternion.Slerp(b.q,target,Mathf.Min(1,dt*19));
            if(normal.y>.999999f && b.v.sqrMagnitude<.000004f)
            {
                b.v=Vector3.zero;
                b.q=target;
                b.asleep=true;
            }
        }

        static void Move(ref Piece b,in StoreFragments.Part part,float dt,Vector3 breeze)
        {
            if(b.down)
            {
                Settle(ref b,part,dt);
                b.p+=b.v*dt;
                b.v*=Mathf.Max(0,1-7.9f*dt);
                return;
            }
            var gust=part.Type==Kind.Cloth ? breeze : Vector3.zero;
            b.p+=b.v*dt-Vector3.up*(4.905f*dt*dt);
            b.v+=dt*((gust-b.v)*b.drag-Vector3.up*9.81f);
            b.q*=Quaternion.Euler(b.spin*dt);
        }

        internal void Draw(DeckSession deck)
        {
            if(!display.enabled)return;
            var sea=deck.Sea;
            float age=sea.Time-start;
            if(!batch || (batch.Broken&bit)==0 || !batch.gameObject.activeInHierarchy ||
                age<-.08f || age>3.95f)
            {
                Stop();
                return;
            }
            float dt=Mathf.Clamp(sea.Time-last,0,.08f);
            last=sea.Time;
            var home=batch.transform;
            root.SetPositionAndRotation(home.TransformPoint(origin),home.rotation);
            var breeze=home.InverseTransformDirection(Quaternion.Inverse(sea.Rotation)*SeaWind.Current.Velocity)*.12f;
            bool visible=false,changed=false;
            for(int j=0;j<bodies.Length;j++)
            {
                ref var b=ref bodies[j];
                ref readonly var part=ref pattern.Parts[j];
                if(b.spent)continue;
                float fade=age-2.51f-.12f*b.phase;
                if(b.asleep && fade<=0){visible=true;continue;}
                changed=true;
                float size=scale*Mathf.SmoothStep(1,0,fade*1.41f);
                if(b.p.y< -5 || size<=0)
                {
                    // Collapse all triangles in a spent part, even if
                    // another stave in the same mesh is still rolling.
                    System.Array.Clear(points,part.Start,part.End-part.Start);
                    b.spent=true;
                    continue;
                }
                visible=true;
                if(!b.asleep)Move(ref b,part,dt,breeze);
                if(!b.probed && b.v.y<0 && b.p.y<.61f)
                {
                    b.floor=Floor(deck.Range,b.p+b.v*.046f);
                    b.probed=true;
                }
                var placement=Matrix4x4.TRS(b.p,b.q,Vector3.one*size);
                float bottom=float.MaxValue;
                // Let the long strips of canvas cup and curl in the air.
                bool curl=part.Type==Kind.Cloth && !b.down;
                float wave=age*14+b.phase;
                float bow=.112f*Mathf.Clamp01(age*8);
                for(int i=part.Start;i<part.End;i++)
                {
                    var p=pattern.Rest[i];
                    if(curl)p+=part.Normal*(bow*Mathf.Sin(wave+p.z*6.7f));
                    points[i]=placement.MultiplyPoint3x4(p);
                    bottom=Mathf.Min(bottom,points[i].y);
                }
                if(!b.probed || (!b.down && bottom>b.floor))continue;
                // Seat even an angled hoop on its lowest actual vertex.
                float lift=b.floor-bottom;
                b.p.y+=lift;
                for(int i=part.Start;i<part.End;i++)points[i].y+=lift;
                if(b.down || b.v.y>0)continue;
                b.down=b.v.y> -1.57f;
                b.v.y=b.down ? 0 : -b.v.y*(part.Type==Kind.Hoop ? .44f : .26f);
                b.v.x*=.5f;
                b.v.z*=.5f;
                b.spin*=.48f;
            }
            if(!visible){Stop();return;}
            if(changed)
                mesh.SetVertexBufferData(points,0,0,points.Length,0,MeshUpdateFlags.DontRecalculateBounds);
        }
    }
}
