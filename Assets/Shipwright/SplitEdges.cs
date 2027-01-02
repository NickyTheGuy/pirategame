using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace PirateGame.Shipwright
{
    // The outer wale, inner lining and rail can be different distances
    // apart on every hull. Trace both faces of each split in the fixed
    // shot mesh, bridging only surviving wood. Never span an open gunport.
    internal sealed class SplitEdges
    {
        readonly Mesh mesh;
        readonly List<Vector3> points=new();
        readonly List<Color32> colours=new();
        readonly List<Vector4> tags=new();
        readonly List<int> indices=new();
        readonly Renderer renderer;
        static readonly Color32 Bark=new(78,41,21,0), Amber=new(179,105,56,0),
            Shade=new(49,25,14,0), Ivory=new(251,194,115,0);
        static readonly Vector4 Split=new(148/255f,1,0,0);

        internal SplitEdges(Transform root,Material paint)
        {
            mesh=new Mesh{name="Shattered strakes",indexFormat=IndexFormat.UInt32};
            mesh.MarkDynamic();
            var t=new GameObject(mesh.name).transform;
            t.SetParent(root,false);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            renderer=t.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=paint;
        }

        void Corner(Vector3 p,Color32 colour)
        {
            indices.Add(points.Count);
            points.Add(p);
            colours.Add(colour);
            tags.Add(Split);
        }

        void Strip(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 first,Color32 last)
        {
            int i=points.Count;
            Corner(a,first); Corner(b,first); Corner(d,last);
            indices.Add(i); indices.Add(i+2);
            Corner(c,last);
        }

        void Thorn(Vector3 foot,Vector3 end,Vector3 up,Vector3 side)
        {
            var a=foot+up;
            var b=foot-up+side;
            var c=foot-up-side;
            Corner(a,Amber); Corner(b,Ivory); Corner(end,Ivory);
            Corner(c,Bark); Corner(a,Amber); Corner(end,Ivory);
            Corner(b,Bark); Corner(c,Shade); Corner(end,Amber);
        }

        struct Edge
        {
            internal Vector3 front,back,lip;
            internal float chip;
            internal bool present;
        }

        static Edge Sample(BrokenTimber cut,Collider skin,float along,float height,int side,int row,Vector2 grain)
        {
            var loc=cut.Point+cut.Along*along+Vector3.up*height;
            var face=cut.Face;
            Vector3 outside=loc,inside=loc-face*.25f;
            if(skin)
            {
                float d=cut.Depth;
                if(!skin.Raycast(new Ray(loc+face*d,-face),out var outer,2*d)) return default;
                outside=outer.point;
                if(skin.Raycast(new Ray(loc-face*d,face),out var inner,2*d))
                    inside=inner.point;
                float depth=Mathf.Clamp(Vector3.Dot(outside-inside,face),.045f,cut.Rail ? .55f : .46f);
                inside=outside-face*depth;
            }
            var fibre=cut.Along*side;
            float hand=side<0 ? grain.x : grain.y;
            float chip=.5f+.32f*Mathf.Cos(row*(1.48f+hand)+13*hand)
                +.18f*Mathf.Sin(4.63f*row+8*grain.y);
            float tooth=.018f+.022f*chip;
            return new Edge{front=outside+face*.012f+fibre*.016f,
                lip=outside-face*(.018f+.018f*chip)-fibre*tooth,
                back=inside-face*.007f+fibre*.014f,chip=chip,present=true};
        }

        internal void Draw(List<BrokenTimber> cuts,Collider skin)
        {
            points.Clear(); colours.Clear(); indices.Clear(); tags.Clear();
            foreach(var cut in cuts)
            {
                if(!cut.Through) continue;
                var grain=TimberVariation.Grain(cut.Seed,cut.Point);
                for(int side=-1;side<=1;side+=2)
                {
                    var last=default(Edge);
                    for(int j=0;j<=BrokenTimber.Rows;j++)
                    {
                        var rim=cut.Rim(j);
                        float y=Mathf.Lerp(cut.Low,cut.High,j/(float)BrokenTimber.Rows);
                        var edge=Sample(cut,skin,side==1 ? rim.y : rim.x,y,side,j,grain);
                        if(edge.present)
                        {
                            foreach(var other in cuts)
                            {
                                if(other.Seed==cut.Seed || (other.Point-edge.front).sqrMagnitude>4) continue;
                                if(other.Clear(edge.front,0)) {edge.present=false;break;}
                            }
                        }
                        if(last.present && edge.present && Mathf.Abs(Vector3.Dot(last.front-edge.front,cut.Face))<.32f)
                        {
                            var tip=Color32.Lerp(Amber,Ivory,edge.chip*edge.chip);
                            Strip(last.front,edge.front,last.lip,edge.lip,tip,Amber);
                            Strip(last.lip,edge.lip,last.back,edge.back,Bark,Shade);
                            // Only the proudest fibres peel away from the bevel.
                            if(edge.chip>.56f && edge.chip>last.chip)
                            {
                                float curl=Mathf.Sin(j*2.34f+grain.x*13+grain.y*side*5);
                                float length=(cut.Rail ? .096f : .036f)*(1+.74f*curl);
                                var a=(last.lip+edge.lip)*.5f;
                                var tipOffset=cut.Face*(.04f+.027f*edge.chip)+Vector3.up*(.029f*curl);
                                Thorn(a,a-cut.Along*(side*length)+tipOffset,
                                    Vector3.up*(cut.Rail ? .027f : .011f),cut.Face*.022f);
                            }
                        }
                        last=edge;
                    }
                }
            }
            mesh.Clear(false);
            renderer.enabled=points.Count!=0;
            if(!renderer.enabled) return;
            mesh.SetVertices(points);
            mesh.SetColors(colours);
            mesh.SetUVs(1,tags);
            mesh.SetTriangles(indices,0);
        }

        internal void Clear()=>renderer.enabled=false;
        internal void Close()=>Object.Destroy(mesh);
    }
}
