using System.Collections.Generic;
using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // A station fitting. Only the live match needs its own effect mesh.
    internal sealed class Linstock
    {
        const float Reach=.95f;
        static Mesh woodwork;
        static Material finish;
        static Camera viewer;
        readonly Transform root,staff;
        readonly GunEffects flame;
        readonly float phase;
        internal Vector3 Tip=>staff.TransformPoint(0,0,Reach);
        internal bool Visible=>root && root.gameObject.activeInHierarchy;

        internal Linstock(Transform parent)
        {
            if(!woodwork) woodwork=Build();
            if(!finish)
            {
                finish=new Material(Resources.Load<Shader>("Pistols/Flintlock")) {
                    name="Black iron and ash",enableInstancing=SystemInfo.supportsInstancing };
                finish.SetTexture("_Grain",Resources.Load<Texture2D>("JackalPaint/Ash"));
            }
            root=new GameObject("Linstock").transform;
            root.SetParent(parent,false);
            flame=root.gameObject.AddComponent<GunEffects>();
            staff=new GameObject("Staff and slow match").transform;
            staff.SetParent(root,false);
            staff.gameObject.AddComponent<MeshFilter>().sharedMesh=woodwork;
            staff.gameObject.AddComponent<MeshRenderer>().sharedMaterial=finish;
            phase=Mathf.Repeat(Vector3.Dot(parent.position,new Vector3(.43f,.71f,.31f)),5);
            Hide();
        }

        internal void Hide()
        {
            if(root.gameObject.activeSelf) root.gameObject.SetActive(false);
        }

        internal void Pose(Vector3 grip,Vector3 tip,Vector3 up,float ignition)
        {
            var span=tip-grip;
            float distance=span.magnitude;
            if(distance<.01f) { Hide(); return; }
            if(!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            // The match end stays exactly on the vent even when the sailor
            // slides a hand down the staff. Keep the diameter in world units.
            root.SetPositionAndRotation(tip,Quaternion.identity);
            root.localScale=Vector3.one/root.parent.lossyScale.x;
            if(Vector3.Cross(span/distance,up).sqrMagnitude<.0001f)
                up=Mathf.Abs(span.z)<.9f*distance ? Vector3.forward : Vector3.right;
            staff.SetLocalPositionAndRotation(-span,Quaternion.LookRotation(span,up));
            staff.localScale=new Vector3(1,1,distance/Reach);
            if(!Visible) return;
            if(!viewer || !viewer.isActiveAndEnabled) viewer=Camera.main;
            if(viewer) flame.DrawMatch(viewer.transform,Time.time+phase,Mathf.Clamp01(ignition));
        }

        // Swept cross sections in millimetres. As on the rammer, the vertex
        // alpha chooses between wood grain, flat cloth and reflective metal.
        static Mesh Build()
        {
            var vertices=new List<Vector3>();
            var colours=new List<Color>();
            var uv=new List<Vector2>();
            var indices=new List<int>();
            void Sweep(Color tint,int sides,params Vector4[] rings)
            {
                Vector3 across=default;
                for(int j=0;j<rings.Length;j++)
                {
                    Vector3 centre=rings[j];
                    var tangent=((Vector3)(rings[Mathf.Min(j+1,rings.Length-1)]-rings[Mathf.Max(j-1,0)])).normalized;
                    if(j==0) across=Mathf.Abs(tangent.x)>.9f ? Vector3.up : Vector3.right;
                    across=Vector3.ProjectOnPlane(across,tangent).normalized;
                    var other=Vector3.Cross(tangent,across);
                    int first=vertices.Count;
                    for(int i=0;i<sides;i++)
                    {
                        float a=i*Mathf.PI*2/sides;
                        var radial=Mathf.Cos(a)*across+Mathf.Sin(a)*other;
                        vertices.Add((centre+radial*rings[j].w)*.001f);
                        colours.Add(tint);
                        uv.Add(new Vector2(.12f+centre.z*.001f,.18f+.08f*Mathf.Cos(a)));
                        if(j==0) continue;
                        int p=first+i,q=first+(i+1)%sides;
                        indices.Add(p-sides); indices.Add(q-sides); indices.Add(p);
                        indices.Add(p); indices.Add(q-sides); indices.Add(q);
                    }
                }
            }
            void Band(float start,float end,float radius,Color tint)
                => Sweep(tint,12,new(0,0,start-1,10),new(0,0,start,radius),
                    new(0,0,end,radius),new(0,0,end+1,10));
            Color ash=new(.93f,.74f,.53f,.5f), brass=new(.72f,.35f,.084f),
                iron=new(.095f,.081f,.075f), leather=new(.17f,.054f,.019f,.22f),
                cord=new(.62f,.43f,.23f,.22f), charred=new(.075f,.033f,.018f,.22f);
            Sweep(ash,12,new(0,0,-102,0),new(0,0,-100,12),new(0,0,110,12),
                new(0,0,750,10),new(0,0,792,11));
            Band(-99,-86,15,iron);
            Band(-86,-81,14,brass);
            Band(-68,68,13,leather);
            Band(-71,-66,14,brass);
            Band(66,71,14,brass);
            Band(728,735,12,brass);
            Band(740,794,15,iron);
            Band(744,751,16,brass);
            Band(785,791,16,brass);
            // Two forged cheeks curl around a cross-pin supporting the match.
            for(int sign=-1;sign<=1;sign+=2)
                Sweep(iron,8,new(sign*7,0,781,7),new(sign*10,0,807,7),
                    new(sign*24,3,832,6),new(sign*23,12,854,8),
                    new(sign*14,22,866,6),new(sign*11,24,866,0));
            Sweep(brass,10,new(-33,11,853,0),new(-31,11,853,6),
                new(31,11,853,6),new(33,11,853,0));
            Sweep(cord,10,new(-15,20,799,0),new(-15,22,804,7),
                new(-7,36,826,8),new(0,28,853,10),new(0,31,887,9),
                new(0,26,913,8),new(0,18,926,8));
            Sweep(charred,10,new(0,21,920,9),new(0,12,938,8),new(0,3,947,7),new(0,0,950,0));
            var mesh=new Mesh { name="Gunner's linstock" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}

namespace PirateGame.Gunnery
{
    public sealed partial class GunEffects
    {
        // The emitter sits at the live end of the cord. The much larger
        // vent jet and detached grains come from the cannon's own discharge.
        internal void DrawMatch(Transform eye,float t,float ignition)
        {
            float range=(eye.position-transform.position).sqrMagnitude;
            if(range>64*64) { HideMesh(); return; }
            right=eye.right;
            up=eye.up;
            vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
            var breeze=SeaWind.Current.Velocity*.013f;
            float flicker=Mathf.Sin(21*t)+.57f*Mathf.Sin(48*t);
            var rise=Vector3.up+breeze+right*(.13f*Mathf.Sin(16*t));
            var length=.047f+.006f*flicker+.032f*ignition;
            var tongue=rise*length;
            if(range<24*24)
            {
                for(int i=0;i<4;i++)
                {
                    float f=Mathf.Repeat(t*1.87f+i*.25f,1);
                    var drift=Vector3.up*(.069f+.205f*f)+breeze*(.46f*f*f)
                        +right*(.026f*f*Mathf.Sin(t*9-i));
                    Puff(drift,.024f+.067f*f,new(.69f,.65f,.59f),.22f*(1-f));
                }
                for(int i=0;i<3;i++)
                {
                    float f=Mathf.Repeat(t*(2.3f+i*.39f)+i*.37f,1);
                    var path=rise*(.072f+.12f*f)+right*((i-1)*.051f*f);
                    Streak(path,path*.039f,.0019f,Hot,(1-f)*.93f);
                }
            }
            Puff(tongue*.44f,.091f+.058f*ignition,Amber,.49f+.24f*ignition,0);
            Streak(tongue*.81f,tongue,.025f+.013f*ignition,Amber,.98f,14);
            Streak(tongue*.42f,tongue*.57f,.014f,Hot,1,14);
            Puff(Vector3.zero,.022f+.023f*ignition,Hot,1,0);
            Upload();
        }
    }
}
