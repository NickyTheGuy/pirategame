using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Gunnery
{
    // A single deck-space mesh batches all simultaneous blades and clashes.
    // Reuse the gun shader's soft falloff for both the edge and its halo.
    public sealed partial class GunEffects
    {
        const float TrailSeconds=.155f;
        sealed class BladePath
        {
            internal Transform Grip;
            internal Item Kind;
            internal readonly List<(float time,Vector3 tip,Vector3 axis)> Points=new(24);
        }

        List<BladePath> paths;
        List<(Vector3 at,float time,bool parry,int key,Quaternion facing)> clashes;
        int clashId;
        internal int Clashes=>clashes?.Count ?? 0;
        internal int TrailSegments { get; private set; }

        internal void Clash(Vector3 at,bool parry,Quaternion facing)
        {
            clashes??=new(8);
            clashes.Add((at,Time.time,parry,++clashId*173,facing));
        }

        // Distances from the mounted grip to the tips of the six weapon meshes.
        internal static Vector3 Tip(Item kind) => kind switch {
            Item.Cutlass=>new(0,.0371f,.676f),
            Item.FineCutlass=>new(0,.0641f,.710f),
            Item.OfficerCutlass=>new(0,.0774f,.724f),
            Item.Musket=>new(.0491f,.0138f,1.588f),
            Item.FineMusket=>new(.0491f,.0138f,1.557f),
            _=>new(.0491f,.0138f,1.586f)
        };

        internal void Trace(Transform grip,Item kind,Transform marker=null)
        {
            paths??=new(6);
            BladePath path=null;
            foreach(var p in paths)
            {
                if(p.Grip==grip) { path=p; break; }
                if(!p.Grip) path=p;
            }
            if(path==null) { path=new BladePath(); paths.Add(path); }
            var points=path.Points;
            var tip=marker ? marker.position : grip.TransformPoint(Tip(kind));
            // Never stitch a new swing, weapon swap or teleport to an old tip.
            if(path.Grip!=grip || path.Kind!=kind || (points.Count>0 &&
                (Time.time-points[^1].time>TrailSeconds || (points[^1].tip-tip).sqrMagnitude>1)))
                points.Clear();
            path.Grip=grip;
            path.Kind=kind;
            if(points.Count==0 || (tip-points[^1].tip).sqrMagnitude>.000025f)
                points.Add((Time.time,tip,(tip-grip.position).normalized));
        }

        internal void ClearMelee()
        {
            paths?.Clear();
            clashes?.Clear();
            TrailSegments=0;
            mesh.Clear();
        }

        internal void DrawMelee(Transform eye,bool sparks,bool trails)
        {
            if(paths==null && clashes==null) return;
            right=eye.right;
            up=eye.up;
            int previous=vertices.Count;
            vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
            TrailSegments=0;
            if(paths!=null) foreach(var path in paths)
            {
                var points=path.Points;
                if(!trails || !path.Grip || !path.Grip.gameObject.activeInHierarchy) points.Clear();
                while(points.Count>0 && Time.time-points[0].time>=TrailSeconds) points.RemoveAt(0);
                if(points.Count==0) path.Grip=null;
                if(points.Count>1) Ribbon(path,eye.position);
            }
            if(clashes!=null) for(int i=clashes.Count-1;i>=0;i--)
            {
                var c=clashes[i];
                float age=Time.time-c.time;
                float life=c.parry ? .23f : .17f;
                if(!sparks || age>=life) { clashes.RemoveAt(i); continue; }
                Flash(c.at,age,life,c.parry,c.key,c.facing);
            }
            if(previous+vertices.Count>0) Upload();
        }

        void Ribbon(BladePath path,Vector3 eye)
        {
            var points=path.Points;
            bool jab=Stack.IsMusket(path.Kind);
            Vector3 last=default;
            for(int i=0;i<points.Count;i++)
            {
                var p=points[i];
                float fresh=Mathf.Sqrt(1-(Time.time-p.time)/TrailSeconds);
                var motion=points[Mathf.Min(i+1,points.Count-1)].tip-points[Mathf.Max(0,i-1)].tip;
                var side=Vector3.Cross(p.tip-eye,motion).normalized;
                if(Vector3.Dot(side,i>0 ? last : -p.axis)<0) side=-side;
                last=side;
                // The tip stays on the bright seam. Widen the translucent part
                // along the steel on cuts, across the point on a straight jab.
                var width=side*(jab ? .085f : .115f)*fresh;
                var inner=jab ? width : width-p.axis*(.43f*fresh);
                int n=vertices.Count;
                Edge(p.tip-width,1,0);
                Edge(p.tip-width*.15f,.27f,.54f*fresh);
                Edge(p.tip,0,fresh);
                Edge(p.tip+width*.21f,.14f,.88f*fresh);
                Edge(p.tip+inner*.44f,.36f,.49f*fresh);
                Edge(p.tip+inner,1,0);
                if(i==0) continue;
                TrailSegments++;
                for(int k=n;k<n+5;k++)
                {
                    indices.Add(k-6); indices.Add(k); indices.Add(k+1);
                    indices.Add(k-6); indices.Add(k+1); indices.Add(k-5);
                }
            }
        }

        void Edge(Vector3 point,float distance,float opacity)
        {
            vertices.Add(point);
            uv.Add(new(distance,0,0));
            colors.Add(new(1.6f-2*distance,2.05f-1.7f*distance,2.55f,opacity));
        }

        void Flash(Vector3 at,float age,float life,bool parry,int key,Quaternion facing)
        {
            float size=parry ? 1.22f : 1;
            float flash=Mathf.Clamp01(1-age/.085f);
            Puff(at,.123f*size,Amber,.72f*flash,0);
            Puff(at,.047f*size,Hot,flash,0);
            for(int i=0;i<(parry ? 18 : 12);i++)
            {
                int j=i+key;
                float burn=1-age/(life*(.55f+.45f*Rand(j+30)));
                if(burn<=0) continue;
                float angle=i*2.4f+Rand(j)*.84f;
                var along=facing*new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),Rand(j+80)-.5f);
                var velocity=along*(1.15f+2.1f*Rand(j+50))+Vector3.up*.5f;
                var point=at+velocity*(age+.009f)+Vector3.down*(age*age*4.905f);
                var tail=(velocity-Vector3.up*(9.81f*age))*(.016f*burn);
                Streak(point,tail,.009f*size,Amber,burn*.72f,0);
                Streak(point+tail*.28f,tail*.8f,.0034f*size,Color.Lerp(Amber,Hot,burn),Mathf.Min(1,3*burn));
            }
        }
    }
}
