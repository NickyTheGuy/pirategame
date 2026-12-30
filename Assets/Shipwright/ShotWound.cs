using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using PirateGame.Gunnery;

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        SkinnedMeshRenderer Surface => uniform ? uniform.clothing : pirate ? pirate.Clothes.Surface : body;
        ShotWound stain;
        ShotWound cutA,cutB,cutC;
        int firstCut,secondCut,thirdCut;
        bool showingCuts;
        BulletMark struck;
        PatrolRange.Stroke struckStroke;
        internal bool Wounded => stain && stain.gameObject.activeSelf && stain.Ready;
        internal int VisibleCuts => (cutA && cutA.Visible ? 1 : 0)+(cutB && cutB.Visible ? 1 : 0)+
            (cutC && cutC.Visible ? 1 : 0);

        // Boarder marks are cosmetic, reconstructed from the reliable contact.
        // A report can arrive before the first damaged health snapshot.
        PatrolRange.BladeWounds boardingCuts;
        bool woundedBoarder;
        internal void MarkBoarder(Vector3 at,Vector3 incoming,PatrolRange.Stroke stroke)
        {
            var local=Quaternion.Inverse(Root.rotation);
            boardingCuts.Add(new PatrolRange.BladeMark { Stroke=stroke,
                Line=new BulletMark(local*(at-Root.position),local*incoming.normalized) });
        }

        internal void ShowBoarderCuts(in CharacterHealth health,bool show)
        {
            if(!boardingCuts.First.Line.Present) return;
            if(health.HP<CharacterHealth.Maximum) woundedBoarder=true;
            else if(woundedBoarder)
            {
                woundedBoarder=false;
                boardingCuts=default;
            }
            ShowCuts(boardingCuts,show);
        }

        internal void ShowCuts(in PatrolRange.BladeWounds cuts,bool show)
        {
            // Most of the watch has no new wounds this frame. Check all
            // three identities since the last slot can be overwritten.
            static int Key(PatrolRange.BladeMark mark) => mark.Line.Key | ((int)mark.Stroke<<24);
            int a=Key(cuts.First),b=Key(cuts.Second),c=Key(cuts.Third);
            if(firstCut==a && secondCut==b && thirdCut==c && showingCuts==show) return;
            firstCut=a;
            secondCut=b;
            thirdCut=c;
            showingCuts=show;
            struck=cuts.Latest;
            struckStroke=cuts.Third.Stroke!=PatrolRange.Stroke.None ? cuts.Third.Stroke :
                cuts.Second.Stroke!=PatrolRange.Stroke.None ? cuts.Second.Stroke : cuts.First.Stroke;
            Cut(ref cutA,cuts.First,show);
            Cut(ref cutB,cuts.Second,show);
            Cut(ref cutC,cuts.Third,show);
        }

        void Cut(ref ShotWound patch,PatrolRange.BladeMark mark,bool show)
        {
            if(!mark.Line.Present)
            {
                if(patch && patch.gameObject.activeSelf) patch.gameObject.SetActive(false);
                return;
            }
            if(!patch)
            {
                var node=new GameObject("Blade wound");
                node.transform.SetParent(Surface.transform,false);
                patch=node.AddComponent<ShotWound>();
            }
            patch.Show(Surface,Root,mark.Line,mark.Stroke);
            patch.Visible=show;
        }

        internal void ShowWound(BulletMark mark)
        {
            if(!mark.Present)
            {
                if(stain && stain.gameObject.activeSelf) stain.gameObject.SetActive(false);
                return;
            }
            if(!stain)
            {
                var node=new GameObject("Shot through");
                node.transform.SetParent(Surface.transform,false);
                stain=node.AddComponent<ShotWound>();
            }
            stain.Show(Surface,Root,mark);
        }
    }

    // The authority hits a capsule. Find the nearest actual garment or skin
    // along that line in the bind pose, once, independent of the client's
    // animation phase. Copy only nearby faces with their original bone weights.
    internal sealed class ShotWound : MonoBehaviour
    {
        // Wounds are built synchronously on the main thread. Share temporary
        // geometry buffers across the fleet. Each scar keeps its own patch.
        sealed class Projection
        {
            internal readonly List<Vector3> vertices=new(), pos=new(), uv=new();
            internal readonly List<BoneWeight> weights=new(), skin=new();
            internal readonly List<int> faces=new(), section=new(), indices=new();
            internal Vector3[] points=System.Array.Empty<Vector3>();
            internal int[] remap=System.Array.Empty<int>();

            internal void Read(Mesh mesh)
            {
                mesh.GetVertices(vertices);
                mesh.GetBoneWeights(weights);
                int count=mesh.subMeshCount;
                if(count>0) mesh.GetTriangles(faces,0);
                else faces.Clear();
                for(int i=1;i<count;i++)
                {
                    mesh.GetTriangles(section,i);
                    faces.AddRange(section);
                }
                if(points.Length<vertices.Count)
                {
                    points=new Vector3[vertices.Count];
                    remap=new int[vertices.Count];
                }
                else System.Array.Clear(remap,0,vertices.Count);
                pos.Clear(); uv.Clear(); skin.Clear(); indices.Clear();
            }
        }
        static readonly Projection scratch=new();

        Mesh patch;
        Material blood;
        SkinnedMeshRenderer coat;
        internal bool Visible
        {
            get=>gameObject.activeSelf && coat.enabled && Ready;
            set { if(coat.enabled!=value) coat.enabled=value; }
        }
        int key;
        internal BulletMark Mark { get; private set; }
        internal bool Ready => patch && patch.vertexCount>0 && blood && blood.shader.isSupported;

        void OnDestroy()
        {
            if(patch) Destroy(patch);
            if(blood) Destroy(blood);
        }

        static Vector3 Edge(Vector3 a,Vector3 b)
        {
            var d=b-a;
            float t=-(a.x*d.x+a.y*d.y)/Mathf.Max(1e-10f,d.x*d.x+d.y*d.y);
            return a+d*Mathf.Clamp01(t);
        }

        // Project onto a triangle in the plane looking down the shot. A
        // grazing capsule hit can be just outside the rendered silhouette.
        static Vector3 Contact(Vector3 a,Vector3 b,Vector3 c,Vector3 n)
        {
            float u=(b.x*c.y-b.y*c.x)/n.z;
            float v=(c.x*a.y-c.y*a.x)/n.z;
            if(u>=0 && v>=0 && u+v<=1) return new Vector3(0,0,a.z*u+b.z*v+c.z*(1-u-v));
            var p=Edge(a,b);
            var q=Edge(b,c);
            var r=Edge(c,a);
            if(Miss(q)<Miss(p)) p=q;
            return Miss(r)<Miss(p) ? r : p;
        }

        static float Miss(Vector3 p) => p.x*p.x+p.y*p.y;

        internal void Show(SkinnedMeshRenderer source,Transform root,BulletMark mark,
            PatrolRange.Stroke stroke=PatrolRange.Stroke.None)
        {
            bool cut=stroke!=PatrolRange.Stroke.None;
            int identity=mark.Key | ((int)stroke<<24);
            if(gameObject.activeSelf && key==identity) return;
            gameObject.SetActive(true);
            var hitAt=Time.time+(cut ? 0 : GunEffects.FlashAt);
            Mark=mark;
            if(key==identity)
            {
                blood.SetFloat("_HitAt",hitAt);
                return;
            }
            key=identity;
            var mesh=source.sharedMesh;
            if(!patch)
            {
                patch=new Mesh { name="Wound on "+mesh.name };
                coat=gameObject.AddComponent<SkinnedMeshRenderer>();
                coat.bones=source.bones;
                coat.rootBone=source.rootBone;
                coat.shadowCastingMode=ShadowCastingMode.Off;
                coat.receiveShadows=false;
                blood=new Material(Resources.Load<Shader>("ShotWound"));
                coat.sharedMaterial=blood;
                coat.sharedMesh=patch;
                coat.localBounds=source.localBounds;
            }
            patch.Clear();
            scratch.Read(mesh);
            var vertices=scratch.vertices;
            var weights=scratch.weights;
            var faces=scratch.faces;
            var local=Matrix4x4.Scale(root.localScale)*root.worldToLocalMatrix*source.transform.localToWorldMatrix;
            var projection=Quaternion.Inverse(Quaternion.LookRotation(mark.Outward));
            var impact=mark.Centre;
            var points=scratch.points;
            float front=float.NegativeInfinity;
            for(int i=0;i<vertices.Count;i++)
            {
                var point=projection*(local.MultiplyPoint3x4(vertices[i])-impact);
                points[i]=point;
                if(point.z>front) front=point.z;
            }

            float best=float.MaxValue;
            float reach=float.PositiveInfinity;
            var centre=Vector3.zero;
            for(int i=0;i<faces.Count;i+=3)
            {
                var a=points[faces[i]];
                var b=points[faces[i+1]];
                var c=points[faces[i+2]];
                // Even the frontmost point cannot beat the current contact
                // outside this square. Keep crossing edges and grazing hits.
                if((a.y>reach && b.y>reach && c.y>reach) || (a.y< -reach && b.y< -reach && c.y< -reach) ||
                   (a.x>reach && b.x>reach && c.x>reach) || (a.x< -reach && b.x< -reach && c.x< -reach)) continue;
                var n=Vector3.Cross(b-a,c-a);
                if(n.z<1e-9f) continue;
                var p=Contact(a,b,c,n);
                float distance=Miss(p)+.001f*(.3f-p.z);
                if(distance>=best) continue;
                best=distance;
                centre=p;
                reach=Mathf.Sqrt(Mathf.Max(0,best+.001f*(front-.3f)))+.002f;
            }
            // Project across seams, buttons and folds without colouring the
            // opposite side. The fragment shader trims the patch to its edge.
            var pos=scratch.pos;
            var skin=scratch.skin;
            var uv=scratch.uv;
            var indices=scratch.indices;
            var remap=scratch.remap;
            var region=new Bounds(centre-Vector3.up*.045f,cut ? new Vector3(.45f,.54f,.28f) :
                new Vector3(.26f,.36f,.28f));
            var low=region.min-Vector3.one*.001f;
            var high=region.max+Vector3.one*.001f;
            for(int i=0;i<faces.Count;i+=3)
            {
                var a=points[faces[i]];
                var b=points[faces[i+1]];
                var c=points[faces[i+2]];
                if((a.y<low.y && b.y<low.y && c.y<low.y) || (a.y>high.y && b.y>high.y && c.y>high.y) ||
                   (a.x<low.x && b.x<low.x && c.x<low.x) || (a.x>high.x && b.x>high.x && c.x>high.x)) continue;
                if(Vector3.Cross(b-a,c-a).z<=0) continue;
                var bounds=new Bounds(a,Vector3.zero);
                bounds.Encapsulate(b);
                bounds.Encapsulate(c);
                if(!region.Intersects(bounds)) continue;
                for(int j=0;j<3;j++)
                {
                    int k=faces[i+j];
                    if(remap[k]==0)
                    {
                        pos.Add(vertices[k]);
                        skin.Add(weights[k]);
                        uv.Add(points[k]-centre);
                        remap[k]=pos.Count;
                    }
                    indices.Add(remap[k]-1);
                }
            }
            patch.SetVertices(pos);
            patch.SetUVs(0,uv);
            patch.SetBindposes(mesh.GetBindposes());
            patch.boneWeights=skin.ToArray();
            patch.SetTriangles(indices,0);
            blood.SetFloat("_Seed",mark.Key%137);
            blood.SetFloat("_Stroke",(int)stroke);
            blood.SetFloat("_HitAt",hitAt);
        }
    }
}
