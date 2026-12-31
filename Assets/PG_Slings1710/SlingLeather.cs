using System;
using System.Collections.Generic;
using UnityEngine;

namespace PG.CrewBases1710 {
// Fit once on dressing. Work in metres in the shared 02U bind pose, even
// when a player changes coats mid-stride. The GPU skins the result normally.
internal sealed class SlingLeather {
    internal const float Scale=.88f;
    static readonly Vector3 centre=new(0,1.24f,.265f);
    internal static Vector3 Seat(Vector3 grip)=>centre+(grip-centre)*Scale;

    readonly Matrix4x4 chest;
    readonly Transform[] bones;
    readonly int upper;
    // Narrow columns keep each sagittal ray local to its strip of clothing.
    readonly List<(Layer cloth,int index)>[] strips=new List<(Layer,int)>[48];
    static int Strip(float x)=>Mathf.Clamp(Mathf.FloorToInt(x*100)+24,0,47);
    sealed class Layer {
        internal Vector3[] points;
        internal int[] faces,remap;
        internal BoneWeight[] weights;
    }

    internal SlingLeather(SkinnedMeshRenderer leather,Matrix4x4 chest) {
        this.chest=chest;
        bones=leather.bones;
        influence=new float[bones.Length];
        upper=Array.FindIndex(bones,t=>t.name=="UpperChest");
        for(int i=0;i<strips.Length;i++)strips[i]=new();
    }
    static void Shape(Mesh mesh,Vector3[] points,string key,float amount) {
        if(key==null || amount==0)return;
        var delta=new Vector3[points.Length];
        mesh.GetBlendShapeFrameVertices(mesh.GetBlendShapeIndex(key),0,delta,null,null);
        for(int i=0;i<points.Length;i++)points[i]+=amount*delta[i];
    }
    internal void Add(SkinnedMeshRenderer garment,float fit) {
        var mesh=garment.sharedMesh;
        var map=Array.ConvertAll(garment.bones,t=>Array.IndexOf(bones,t));
        var frame=chest*mesh.bindposes[Array.IndexOf(map,upper)];
        var v=mesh.vertices;
        Shape(mesh,v,"FemaleFit",fit);
        for(int i=0;i<v.Length;i++)v[i]=frame.MultiplyPoint3x4(v[i]);
        int[] f=mesh.triangles;
        var layer=new Layer {points=v,faces=f,remap=map,weights=mesh.boneWeights};
        for(int i=0;i<f.Length;i+=3) {
            var a=v[f[i]];var b=v[f[i+1]];var c=v[f[i+2]];
            if(a.y<1.16f && b.y<1.16f && c.y<1.16f)continue;
            int lo=Strip(Mathf.Min(a.x,Mathf.Min(b.x,c.x)));
            int hi=Strip(Mathf.Max(a.x,Mathf.Max(b.x,c.x)));
            for(int j=lo;j<=hi;j++)strips[j].Add((layer,i));
        }
    }

    // Transfer the outermost hit's three skin weights by barycentric area.
    // Every layer and the sling use the same skeleton, in FBX-specific order.
    readonly float[] influence;
    void Accumulate(BoneWeight w,float scale,int[] map=null) {
        int Bone(int i)=>map==null ? i : map[i];
        influence[Bone(w.boneIndex0)]+=w.weight0*scale;
        influence[Bone(w.boneIndex1)]+=w.weight1*scale;
        influence[Bone(w.boneIndex2)]+=w.weight2*scale;
        influence[Bone(w.boneIndex3)]+=w.weight3*scale;
    }
    int Strongest(out float weight) {
        int best=0;
        for(int i=1;i<influence.Length;i++)if(influence[i]>influence[best])best=i;
        weight=influence[best]; influence[best]=0;
        return best;
    }
    struct Sample {
        internal float radius,u,v;
        internal Layer cloth;
        internal int face;
    }
    // Bridge small folds rather than pressing the leather into every seam.
    // Cache rays on a 12 mm grid at six degree intervals along the strap.
    readonly Sample[,] profile=new Sample[41,37];
    Sample Trace(int x,int arc) {
        ref var sample=ref profile[x,arc];
        if(sample.radius!=0)return sample;
        var origin=new Vector3((x-20)*.012f,1.285f,0);
        float angle=arc*6*Mathf.Deg2Rad;
        var dir=new Vector3(0,Mathf.Sin(angle),Mathf.Cos(angle));
        float radius=0,u=0,v=0;
        int face=0;
        Layer hit=null;
        foreach(var (cloth,i) in strips[Strip(origin.x)]) {
            var f=cloth.faces;var p=cloth.points;
            var a=p[f[i]];var ab=p[f[i+1]]-a;var ac=p[f[i+2]]-a;
            var h=Vector3.Cross(dir,ac);
            float det=Vector3.Dot(ab,h);
            if(Mathf.Abs(det)<1e-10f)continue;
            var rel=origin-a;
            float b=Vector3.Dot(rel,h)/det;
            if(b<0 || b>1)continue;
            var q=Vector3.Cross(rel,ab);
            float c=Vector3.Dot(dir,q)/det;
            if(c<0 || b+c>1)continue;
            float distance=Vector3.Dot(ac,q)/det;
            if(distance<=radius || distance>.29f)continue;
            radius=distance;hit=cloth;face=i;u=b;v=c;
        }
        sample=new Sample {cloth=hit,face=face,radius=hit==null ? -1 : radius,u=u,v=v};
        return sample;
    }
    float Contact(float x,float angle,float blend,ref BoneWeight skin) {
        Array.Clear(influence,0,influence.Length);
        float col=Mathf.Clamp(x/.012f+20,0,39.999f);
        float arc=Mathf.Clamp(angle/6,0,35.999f);
        float radius=0,total=0;
        for(int j=(int)arc;j<=(int)arc+1;j++)
        for(int i=(int)col;i<=(int)col+1;i++) {
            var sample=Trace(i,j);
            var hit=sample.cloth;
            if(hit==null)continue;
            float w=(1-Mathf.Abs(col-i))*(1-Mathf.Abs(arc-j));
            total+=w;
            radius+=w*sample.radius;
            int face=sample.face;
            Accumulate(hit.weights[hit.faces[face]],blend*w*(1-sample.u-sample.v),hit.remap);
            Accumulate(hit.weights[hit.faces[face+1]],blend*w*sample.u,hit.remap);
            Accumulate(hit.weights[hit.faces[face+2]],blend*w*sample.v,hit.remap);
        }
        if(total<=0)return 0;
        Accumulate(skin,(1-blend)*total);
        int i0=Strongest(out float a0),i1=Strongest(out float a1);
        int i2=Strongest(out float a2),i3=Strongest(out float a3);
        float norm=1/(a0+a1+a2+a3);
        skin=new BoneWeight {boneIndex0=i0,boneIndex1=i1,boneIndex2=i2,boneIndex3=i3,
            weight0=a0*norm,weight1=a1*norm,weight2=a2*norm,weight3=a3*norm};
        return radius/total;
    }
    static float Ramp(float a,float b,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
    static Vector3 Radial(Vector3 p)=>new(0,p.y-1.285f,p.z);
    static float Angle(Vector3 r)=>Mathf.Atan2(r.y,r.z)*Mathf.Rad2Deg;

    internal Mesh Fit(Mesh original,string male,string female,float fit,bool singleCoat) {
        var frame=chest*original.bindposes[upper];
        var local=frame.inverse;
        var vertices=original.vertices;
        var weights=original.boneWeights;
        var sin=new Vector3[vertices.Length];
        var cos=new Vector3[vertices.Length];
        original.GetBlendShapeFrameVertices(original.GetBlendShapeIndex("SwingSin"),0,sin,null,null);
        original.GetBlendShapeFrameVertices(original.GetBlendShapeIndex("SwingCos"),0,cos,null,null);
        var points=original.vertices;
        Shape(original,points,male,1-fit);
        Shape(original,points,female,fit);

        // Retain the thickness and raised brass above the inside of each cut.
        // Measure the inside radius at four degree intervals around the arch.
        var inner=new float[46];
        Array.Fill(inner,float.MaxValue);
        for(int i=0;i<points.Length;i++) {
            var p=points[i]=frame.MultiplyPoint3x4(points[i]);
            if(p.y<1.285f)continue;
            var r=Radial(p);
            int j=Mathf.Clamp(Mathf.RoundToInt(Angle(r)/4),0,45);
            inner[j]=Mathf.Min(inner[j],r.magnitude);
        }
        // Some cuts have no vertices in a narrow slice through the buckle.
        for(int j=1;j<inner.Length;j++)if(inner[j]==float.MaxValue)inner[j]=inner[j-1];
        for(int j=inner.Length-2;j>=0;j--)if(inner[j]==float.MaxValue)inner[j]=inner[j+1];
        for(int j=1;j<inner.Length-1;j++)inner[j]=(inner[j-1]+2*inner[j]+inner[j+1])*.25f;
        for(int i=0;i<points.Length;i++) {
            var p=points[i];
            var basis=frame.MultiplyPoint3x4(vertices[i]);
            var r=Radial(p);
            float angle=Angle(r);
            if(angle< -90)angle+=360;
            float strap=Ramp(14,54,angle)*Ramp(1.16f,1.258f,p.y);
            if(strap>0) {
                float j=Mathf.Clamp(angle/4,0,44.999f);
                float under=Mathf.Lerp(inner[(int)j],inner[(int)j+1],j-(int)j);
                float crest=Ramp(37,80,angle)*Ramp(148,104,angle);
                float x=p.x+Mathf.Clamp(p.x*14,-1,1)*(.011f*crest);
                var origin=new Vector3(x,1.285f,0);
                var dir=r.normalized;
                // The shirt opening is narrower than the load-bearing strip
                // of coat. Span the collar from the shoulder side.
                float support=Mathf.Sign(x)*Mathf.Max(Mathf.Abs(x),.144f*crest);
                float surface=Contact(support,angle,strap,ref weights[i]);
                if(surface>0) {
                    float thickness=Mathf.Clamp(r.magnitude-under,0,.028f);
                    p=Vector3.Lerp(p,origin+dir*(surface+.0028f+Scale*thickness),strap);
                }
            }
            // Scale cases, liners and seats about one centre. Correct both
            // swing deltas so the rigid mouths stay on the guns in a crouch.
            float sleeve=Ramp(.194f,.254f,basis.z)*(1-strap);
            var d=(Seat(basis)-basis)*sleeve;
            // On the fitted captain's coat the single sling's chest clasp
            // catches the support cuff. Lay it lower and closer to the coat
            // with a short falloff into the strap, clear of the pistol seat.
            if(singleCoat && fit>0) {
                var clasp=new Vector3(-.003f,1.392f,.221f);
                float tuck=fit*Ramp(.034f,.017f,(p+d-clasp).magnitude);
                p-=new Vector3(0,.005f,.004f)*tuck;
            }
            vertices[i]=local.MultiplyPoint3x4(p+d);
            sin[i]=(1-strap)*(sin[i]+local.MultiplyVector(new Vector3(0,d.z,-d.y)));
            cos[i]=(1-strap)*(cos[i]+local.MultiplyVector(new Vector3(0,-d.y,-d.z)));
        }
        var result=UnityEngine.Object.Instantiate(original);
        result.name=original.name+" worn";
        result.ClearBlendShapes();
        result.vertices=vertices;
        result.boneWeights=weights;
        result.AddBlendShapeFrame("SwingSin",100,sin,null,null);
        result.AddBlendShapeFrame("SwingCos",100,cos,null,null);
        result.RecalculateBounds();
        return result;
    }
}
}
