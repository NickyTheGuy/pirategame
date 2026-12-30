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
        bool lightOn;
        static readonly int SteelLight=Shader.PropertyToID("_SteelLight");

        void LightSteel(Vector4 spark)
        {
            if(spark.w<=0 && !lightOn) return;
            lightOn=spark.w>0;
            Shader.SetGlobalVector(SteelLight,spark);
        }
        internal int Clashes=>clashes?.Count ?? 0;
        internal int TrailSegments { get; private set; }

        internal void Clash(Vector3 at,bool parry,Quaternion facing)
        {
            clashes??=new(8);
            int key=++clashId*173;
            // Keep the filings in the plane of the passing blade. The
            // direction belongs to this strike even if the camera turns.
            float best=.49f;
            Quaternion angle=facing*Quaternion.AngleAxis(76*Rand(key+33)-38,Vector3.forward);
            if(paths!=null) foreach(var path in paths)
            {
                var points=path.Points;
                if(!path.Grip || points.Count<2) continue;
                var p=points[^1];
                if(Time.time-p.time>.105f) continue;
                var point=p.tip-p.axis*Mathf.Clamp(Vector3.Dot(p.tip-at,p.axis),0,1.16f);
                float distance=(point-at).sqrMagnitude;
                if(distance>=best) continue;
                var velocity=p.tip-points[^2].tip;
                var normal=Vector3.Cross(velocity,p.axis);
                if(normal.sqrMagnitude<.000004f) continue;
                best=distance;
                angle=Quaternion.LookRotation(normal,Vector3.Cross(normal,velocity))*
                    Quaternion.AngleAxis(-32,Vector3.forward);
            }
            clashes.Add((at,Time.time,parry,key,angle));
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
            LightSteel(default);
            paths?.Clear();
            clashes?.Clear();
            TrailSegments=0;
            HideMesh();
        }

        internal void DrawMelee(Transform eye,bool sparks,bool trails)
        {
            if(paths==null && clashes==null) return;
            right=eye.right;
            up=eye.up;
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
            float brightest=0;
            Vector4 spark=default;
            if(clashes!=null) for(int i=clashes.Count-1;i>=0;i--)
            {
                var c=clashes[i];
                float age=Time.time-c.time;
                float life=c.parry ? .23f : .17f;
                if(!sparks || age>=life) { clashes.RemoveAt(i); continue; }
                Flash(c.at,age,life,c.parry,c.key,c.facing);
                float strength=Mathf.Clamp01(1-age/.108f);
                strength*=strength*(c.parry ? 1 : .78f);
                float rank=strength/(.35f+(c.at-eye.position).sqrMagnitude);
                if(rank<=brightest) continue;
                brightest=rank;
                spark=c.at;
                spark.w=strength;
            }
            LightSteel(spark);
            Upload();
        }

        // Hermite interpolation between actual tip samples keeps the outer
        // edge round at low frame rates. Limit both tangents at a change of
        // direction so a stopped parry cannot sweep through its target.
        static Vector3 Tangent(Vector3 span,float seconds,Vector3 chord,float duration)
        {
            if(seconds<=0 || Vector3.Dot(span,chord)<=0) return Vector3.zero;
            return Vector3.ClampMagnitude(span*(duration/seconds),1.55f*chord.magnitude);
        }

        void Ribbon(BladePath path,Vector3 eye)
        {
            var points=path.Points;
            bool jab=Stack.IsMusket(path.Kind);
            var last=-points[0].axis;
            bool first=true;
            float now=Time.time;
            for(int i=1;i<points.Count;i++)
            {
                var a=points[i-1];
                var b=points[i];
                var before=points[Mathf.Max(0,i-2)];
                var after=points[Mathf.Min(i+1,points.Count-1)];
                Vector3 chord=b.tip-a.tip;
                float duration=b.time-a.time;
                float distance=chord.magnitude;
                int steps=Mathf.Clamp(Mathf.CeilToInt(distance/.081f),1,8);
                var start=steps==1 ? chord : Tangent(b.tip-before.tip,b.time-before.time,chord,duration);
                var finish=steps==1 ? chord : Tangent(after.tip-a.tip,after.time-a.time,chord,duration);
                float speed=distance/Mathf.Max(.001f,duration);
                float fast=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,4.2f,speed));
                var next=after.tip-a.tip;
                for(int step=first ? 0 : 1;step<=steps;step++)
                {
                    float t=(float)step/steps;
                    float age=Mathf.Clamp01(1-(now-a.time-duration*t)/TrailSeconds);
                    Vector3 tip,axis,motion;
                    if(step==steps) { tip=b.tip; axis=b.axis; motion=next; }
                    else
                    {
                        float q=1-t;
                        tip=a.tip+chord*(t*t*(1+2*q))+(start*q-finish*t)*(q*t);
                        axis=Vector3.LerpUnclamped(a.axis,b.axis,t).normalized;
                        motion=chord*(6*t*q)+start*(q*(1-3*t))+finish*(t*(3*t-2));
                    }
                    var side=Vector3.Cross(tip-eye,motion).normalized;
                    if(side.sqrMagnitude<.01f) side=last;
                    if(Vector3.Dot(side,last)<0) side=-side;
                    last=side;
                    var width=side*((jab ? .024f : .032f)*age);
                    var inner=jab ? width : width-axis*(.318f*age);
                    float fresh=age*age*(.064f+.936f*fast);
                    float glint=Mathf.Clamp01(1-Mathf.Abs(age-.77f)*6)*fast;
                    int n=vertices.Count;
                    Edge(tip-width,1,0);
                    Edge(tip-width*.16f,.24f,.109f*fresh);
                    Edge(tip,0,(.47f+.26f*glint)*fresh);
                    Edge(tip+width*.18f,.1f,.274f*fresh);
                    Edge(tip+inner*.44f,.4f,.111f*fresh);
                    Edge(tip+inner,1,0);
                    if(first) { first=false; continue; }
                    TrailSegments++;
                    for(int k=n;k<n+5;k++)
                    {
                        indices.Add(k-6); indices.Add(k); indices.Add(k+1);
                        indices.Add(k-6); indices.Add(k+1); indices.Add(k-5);
                    }
                }
            }
        }

        void Edge(Vector3 point,float distance,float opacity)
        {
            vertices.Add(point);
            uv.Add(new(distance,0,0));
            colors.Add(new(1.66f-.97f*distance,1.79f-1.06f*distance,1.96f-1.03f*distance,opacity));
        }

        void Flash(Vector3 at,float age,float life,bool parry,int key,Quaternion facing)
        {
            float size=parry ? 1.22f : 1;
            float flash=Mathf.Clamp01(1-age/.063f);
            var glow=new Color(3.5f,.61f,.08f);
            var tangent=facing*new Vector3(.82f,.56f,0);
            if(flash>0)
            {
                var glint=right*.97f+up*.21f;
                Puff(at,.146f*size,glow,.57f*flash,0);
                Streak(at,glint*((.08f+.17f*flash)*size),.0042f*size,
                    new Color(2.6f,2.84f,3.06f),.85f*flash*flash,0);
                Streak(at,tangent*(.157f*size),.009f*size,Hot,.9f*flash,0);
                Puff(at,.034f*size,Hot,flash,0);
            }
            // Two glancing fans of filings fall away from the crossing blades.
            // A clean parry throws a longer, brighter shower.
            float time=(1-Mathf.Exp(-3.3f*(age+.004f)))/3.3f;
            for(int i=0;i<(parry ? 26 : 17);i++)
            {
                int j=i+key;
                float burn=1-age/(life*(.48f+.52f*Rand(j+30)));
                if(burn<=0) continue;
                float angle=(i%3==1 ? 3.71f : .57f)+(Rand(j)-.5f)*(i%3==2 ? 5.1f : 1.17f);
                var along=facing*new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),.69f*(Rand(j+80)-.5f));
                var velocity=along*((.97f+3.37f*Rand(j+50))*size)+Vector3.up*.49f;
                var point=at+velocity*time+Vector3.down*(age*age*4.905f);
                var tail=(velocity*(1-3.3f*time)-Vector3.up*(9.81f*age))*(.008f+.006f*burn);
                float width=(.0011f+.0017f*Rand(j+140))*size;
                Streak(point-tail*.3f,tail*1.28f,width*2.61f,glow,burn*.69f,0);
                // A dense hot end trails a cooler taper along the tangent.
                Streak(point-tail*.42f,tail*1.42f,width,Color.Lerp(glow,Hot,burn),Mathf.Min(1,3.7f*burn),15);
                if(i%5==0 && burn>.23f)
                    Puff(point-tail*1.38f,width*1.48f,glow,burn*.84f,0);
                if(i<8) Puff(point+tail,2.4f*width,Hot,burn*.76f,0);
            }
        }
    }
}
