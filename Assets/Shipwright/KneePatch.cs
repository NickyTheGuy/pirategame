using System;
using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // The slops and coal breeches have a rigid knee repair. Its four
    // corners follow the bend, leaving the leather inside the leg and the
    // separate stitches in mid-air. Fit the same repair to the trouser
    // surface once on the shared, inactive copy. No per-frame mesh writes.
    internal static class KneePatch
    {
        const int Columns=6, Rows=7;
        const float Millimetres=100000f; // mesh coordinates before the FBX's 100x transform

        internal static void Fit(Mesh mesh,BoneWeight[] weights,string partName)
        {
            bool coal=partName=="Coal-Breeches";
            if((!coal && partName!="Striped-Slops") || mesh.vertexCount!=(coal ? 4136 : 5210) || mesh.subMeshCount!=1 ||
                mesh.blendShapeCount!=1 || mesh.GetBlendShapeIndex("FemaleFit")!=0 ||
                mesh.GetBlendShapeFrameCount(0)!=1)return;

            // Each 02U repair has an 86-vertex leather panel and 14
            // stitches at a different offset in its own cloth atlas.
            int leather=coal ? 2867 : 3544, firstFace=coal ? 4415 : 5000;
            int thread=leather+86, end=thread+420;
            float front=coal ? 109 : 131;
            float rise=coal ? 0 : 18;
            var index=mesh.triangles;
            var pos=mesh.vertices;
            var uv=mesh.uv;
            var normal=mesh.normals;
            var tangent=mesh.tangents;
            int count=pos.Length;
            if(index.Length!=(coal ? 5668 : 6484)*3 || uv.Length!=count || tangent.Length!=count || normal.Length!=count)return;
            // Fail closed on a reordered import. Only the isolated panel and
            // its fourteen stitches may reference this range.
            var candidates=new List<int>();
            for(int i=0;i<index.Length;i+=3)
            {
                bool patch=i>=firstFace*3 && i<(firstFace+60)*3;
                for(int j=i;j<i+3;j++)
                {
                    int k=index[j];
                    if((k>=leather && k<thread)!=patch)return;
                    if(k>=thread && k<end && (pos[k].y*Millimetres>1-front || pos[k].z<.0055f || pos[k].z>.0066f))return;
                }
                int a=index[i],b=index[i+1],c=index[i+2];
                if(a>=leather && a<end || pos[a].y>=0 || pos[b].y>=0 || pos[c].y>=0)continue;
                if(Mathf.Max(pos[a].x,Mathf.Max(pos[b].x,pos[c].x))<.0007f ||
                   Mathf.Min(pos[a].x,Mathf.Min(pos[b].x,pos[c].x))>.0018f)continue;
                candidates.Add(i);
            }

            // Replace the 60 faces of the bevelled slab with 30 flexible
            // quads in the same atlas region. The edges sit down on the cloth.
            var bottomLeft=uv[leather+11];var bottomRight=uv[leather+13];
            var topLeft=uv[leather+15];var topRight=uv[leather+17];
            var fit=new Vector3[count];var dn=new Vector3[count];var dt=new Vector3[count];
            mesh.GetBlendShapeFrameVertices(0,0,fit,dn,dt);
            float strength=mesh.GetBlendShapeFrameWeight(0,0);
            var blend=new float[mesh.bindposeCount];
            var fitted=(BoneWeight[])weights.Clone();
            for(int k=leather;k<end;k++)
            {
                bool panel=k<thread;
                var p=pos[k]*Millimetres;
                float gap;
                if(panel)
                {
                    if(k>=leather+Columns*Rows)continue;
                    int x=(k-leather)%Columns,y=(k-leather)/Columns;
                    float u=x/(Columns-1f),v=y/(Rows-1f);
                    p.x=123+89*(u-.5f);
                    p.z=(606+rise)+114*(v-.5f);
                    uv[k]=Vector2.Lerp(Vector2.Lerp(bottomLeft,bottomRight,u),Vector2.Lerp(topLeft,topRight,u),v);
                    bool rim=x==0 || x==Columns-1 || y==0 || y==Rows-1;
                    gap=rim ? 2.6f : 7.5f;
                }
                else
                {
                    p.x=123+.90f*(p.x-123);
                    p.z=(606+rise)+.96f*(p.z-606);
                    // Set the thread through the leather itself.
                    gap=-2.35f-.88f*(p.y+front);
                }

                // Project along the front axis onto the outermost cloth
                // triangle and inherit its skin influences and second fit.
                float depth;
                Vector3Int face;
                Vector3 bary;
                if(!panel)
                {
                    // The leather spans several cloth folds. Thread must follow
                    // its three supporting corners even when the shin turns.
                    depth=LeatherDepth(p,out face,out bary);
                }
                else
                {
                    int hit=-1;
                    depth=float.PositiveInfinity;
                    bary=default;
                    foreach(int i in candidates)
                    {
                        var a=pos[index[i]]*Millimetres;
                        var b=pos[index[i+1]]*Millimetres-a;
                        var c=pos[index[i+2]]*Millimetres-a;
                        var d=p-a;
                        float det=b.x*c.z-b.z*c.x;
                        if(Mathf.Abs(det)<1e-5f)continue;
                        float v=(d.x*c.z-d.z*c.x)/det,w=(d.z*b.x-d.x*b.z)/det;
                        if(v<0 || w<0 || v+w>1)continue;
                        float y=a.y+v*b.y+w*c.y;
                        if(y>=depth)continue;
                        hit=i;depth=y;bary=new Vector3(1-v-w,v,w);
                    }
                    if(hit<0)return;
                    face=new Vector3Int(index[hit],index[hit+1],index[hit+2]);
                }
                p.y=depth-gap;
                pos[k]=p/Millimetres;
                Array.Clear(blend,0,blend.Length);
                fit[k]=dn[k]=dt[k]=Vector3.zero;
                if(panel){normal[k]=Vector3.zero;tangent[k]=Vector4.zero;}
                for(int j=0;j<3;j++)
                {
                    int n=face[j];
                    float f=bary[j];
                    fit[k]+=fit[n]*f;dn[k]+=dn[n]*f;dt[k]+=dt[n]*f;
                    if(panel){normal[k]+=normal[n]*f;tangent[k]+=tangent[n]*f;}
                    var skin=fitted[n];
                    blend[skin.boneIndex0]+=skin.weight0*f; blend[skin.boneIndex1]+=skin.weight1*f;
                    blend[skin.boneIndex2]+=skin.weight2*f; blend[skin.boneIndex3]+=skin.weight3*f;
                }
                if(panel)
                {
                    normal[k].Normalize();
                    var axis=((Vector3)tangent[k]).normalized;
                    tangent[k]=new Vector4(axis.x,axis.y,axis.z,Mathf.Sign(tangent[k].w));
                }
                fitted[k]=Strongest(blend);
            }
            int next=firstFace*3;
            for(int row=0;row<Rows-1;row++)
            for(int col=0;col<Columns-1;col++)
            {
                int a=leather+row*Columns+col;
                index[next++]=a;index[next++]=a+Columns+1;index[next++]=a+Columns;
                index[next++]=a;index[next++]=a+1;index[next++]=a+Columns+1;
            }
            Array.Copy(fitted,weights,count);
            Vector3[] seat=null;
            if(!coal)
            {
                SoftenSeat(pos,index,weights,blend);
                // Keep the seat relaxation independent of local gathers.
                seat=(Vector3[])pos.Clone();
            }

            // Press the gathers under the repair. The folds at the shin
            // and outside seam roll inward during a deep bend. Feather
            // the pressure a few millimetres past the edge on those sides.
            float upper=coal ? 669 : 664;
            for(int i=0;i<count;i++)
            {
                if(i>=leather && i<end)continue;
                var p=pos[i]*Millimetres;
                float z=p.z-rise;
                if(p.y>=-35 || p.x<=78.5f || p.x>=173 || z<=547 || z>=upper)continue;
                float shin=Mathf.InverseLerp(580,554,z);
                float pressure=Mathf.Min(Mathf.InverseLerp(547,549,z),Mathf.InverseLerp(upper,663,z));
                pressure=Mathf.Min(pressure,Mathf.InverseLerp(173,169.5f,p.x));
                float inset=(coal ? 5 : 4)+1.5f*shin+2*Mathf.Max(0,p.x-167.5f);
                float depth=LeatherDepth(p,out _,out _);
                pos[i].y+=pressure*Mathf.Clamp(depth+inset-p.y,0,10.5f+1.5f*shin)/Millimetres;
            }
            mesh.ClearBlendShapes();
            mesh.vertices=pos;mesh.uv=uv;mesh.normals=normal;mesh.tangents=tangent;
            mesh.triangles=index;
            mesh.AddBlendShapeFrame("FemaleFit",strength,fit,dn,dt);
            if(!coal && blend.Length==18)
            {
                PG.CrewBases1710.TrouserFold.Add(mesh,seat,index,weights);
                // Keep the relaxed seat as the target for the two folds.
                // Ease the weight transitions separately in the aft panels.
                EaseBack(seat,weights,blend);
            }

            // Interpolate the two triangles of the same grid cell, using
            // the diagonal along which we joined the leather above.
            float LeatherDepth(Vector3 p,out Vector3Int face,out Vector3 bary)
            {
                float u=Mathf.InverseLerp(78.5f,167.5f,p.x)*(Columns-1);
                float v=Mathf.InverseLerp(549,663,p.z-rise)*(Rows-1);
                int x=Mathf.Min((int)u,Columns-2),y=Mathf.Min((int)v,Rows-2);
                u-=x;v-=y;
                int k=leather+y*Columns+x;
                face=new Vector3Int(k,k+Columns+1,k+(u>=v ? 1 : Columns));
                bary=new Vector3(1-Mathf.Max(u,v),Mathf.Min(u,v),Mathf.Abs(u-v));
                return Millimetres*(bary.x*pos[face.x].y+bary.y*pos[face.y].y+bary.z*pos[face.z].y);
            }
        }

        // The back of the slops jumps from almost no pelvis influence to
        // 100% in one row. Spread the load across the seat and inseam.
        // Work on the inactive template once, preserving both rest shapes.
        static void SoftenSeat(Vector3[] pos,int[] index,BoneWeight[] weights,float[] blend)
        {
            // Match exact duplicate positions so UV splits cannot tear.
            var welded=new Dictionary<Vector3,int>();
            var map=new int[pos.Length];
            Array.Fill(map,-1);
            for(int i=0;i<pos.Length;i++)
            {
                if(pos[i].z<.0065f)continue;
                if(!welded.TryGetValue(pos[i],out int id))welded.Add(pos[i],id=welded.Count);
                map[i]=id;
            }
            int width=blend.Length;
            var skin=new float[welded.Count*width];
            var sum=new float[skin.Length];
            var amount=new float[welded.Count];
            var total=new float[welded.Count];
            for(int i=0;i<map.Length;i++)
            {
                int id=map[i];
                if(id<0)continue;
                float height=pos[i].z*Millimetres;
                // Leave the repair, both knees and the top cap alone.
                amount[id]=.83f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(706,772,height))
                    *Mathf.SmoothStep(0,1,Mathf.InverseLerp(1110,1048,height));
                int start=id*width;
                var w=weights[i];
                skin[start+w.boneIndex3]=w.weight3;skin[start+w.boneIndex2]=w.weight2;
                skin[start+w.boneIndex1]=w.weight1;skin[start+w.boneIndex0]=w.weight0;
            }
            var seen=new HashSet<(int,int)>();
            var edges=new List<(int a,int b,float weight)>();
            for(int i=0;i<index.Length;i+=3)
            for(int j=0;j<3;j++)
            {
                int u=index[i+j],v=index[i+(j+1)%3];
                int a=map[u],b=map[v];
                if(a<0 || b<0 || a==b || !seen.Add(a<b ? (a,b) : (b,a)))continue;
                float weight=1f/Mathf.Max(2f,(pos[u]-pos[v]).magnitude*Millimetres);
                total[a]+=weight;total[b]+=weight;
                edges.Add((a*width,b*width,weight));
            }
            // Two short passes keep the striped panels flexible without
            // pulling the waistband down the leg. Prune only at the end.
            for(int pass=0;pass<2;pass++)
            {
                Array.Clear(sum,0,sum.Length);
                foreach(var (a,b,weight) in edges)
                for(int j=0;j<width;j++)
                {
                    sum[a+j]+=skin[b+j]*weight;
                    sum[b+j]+=skin[a+j]*weight;
                }
                for(int id=0;id<total.Length;id++)
                {
                    if(amount[id]<=0 || total[id]<=0)continue;
                    int start=id*width;
                    for(int j=start;j<start+width;j++)
                        skin[j]=Mathf.Lerp(skin[j],sum[j]/total[id],amount[id]);
                }
            }
            for(int i=0;i<map.Length;i++)
            {
                int id=map[i];
                if(id<0 || amount[id]<=0 || total[id]<=0)continue;
                Array.Copy(skin,id*width,blend,0,width);
                weights[i]=Strongest(blend);
            }
        }

        // Striped-Slops only. The rolled hem and the back of the thigh
        // meet on a deep lunge. Spread that bend across the three knee
        // helpers instead of crushing one band of cloth between them.
        static void EaseBack(Vector3[] pos,BoneWeight[] weights,float[] blend)
        {
            float Ease(float a,float b,float v)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,v));
            for(int i=0;i<pos.Length;i++)
            {
                var p=pos[i]*Millimetres;
                if(p.y<=8)continue;
                float knee=Ease(462,528,p.z)*Ease(661,599,p.z)*Ease(8,67,p.y);
                float seat=.5f*Ease(888,984,p.z)*Ease(1108,1048,p.z)*Ease(13,75,p.y);
                if(knee+seat<=0)continue;
                Array.Clear(blend,0,blend.Length);
                var w=weights[i];
                blend[w.boneIndex0]+=w.weight0;blend[w.boneIndex1]+=w.weight1;
                blend[w.boneIndex2]+=w.weight2;blend[w.boneIndex3]+=w.weight3;
                if(knee>0)
                {
                    // Palette order per leg is thigh, shin, then 1/4, 1/2 and 3/4.
                    int thigh=p.x<0 ? 2 : 7;
                    float turn=4*Mathf.InverseLerp(730,397,p.z);
                    int j=Mathf.Min((int)turn,3);
                    for(int k=0;k<blend.Length;k++)blend[k]*=1-knee;
                    blend[thigh+(j==0 ? 0 : j+1)]+=knee*(1-(turn-j));
                    blend[thigh+(j==3 ? 1 : j+2)]+=knee*(turn-j);
                }
                else
                {
                    // Let the top two striped rows share the pull on the
                    // pelvis instead of stretching at the waistband seam.
                    if(blend[0]>.99999f)continue;
                    float pelvis=Mathf.Lerp(blend[0],Mathf.InverseLerp(984,1113,p.z),seat);
                    float scale=(1-pelvis)/(1-blend[0]);
                    for(int k=1;k<blend.Length;k++)blend[k]*=scale;
                    blend[0]=pelvis;
                }
                weights[i]=Strongest(blend);
            }
        }

        static BoneWeight Strongest(float[] values)
        {
            int a=0,b=0,c=0,d=0;
            float x=0,y=0,z=0,w=0;
            for(int i=0;i<values.Length;i++)
            {
                float v=values[i];
                if(v<=w)continue;
                d=i;w=v;
                if(w>z){(c,d)=(d,c);(z,w)=(w,z);}
                if(z>y){(b,c)=(c,b);(y,z)=(z,y);}
                if(y>x){(a,b)=(b,a);(x,y)=(y,x);}
            }
            float sum=x+y+z+w;
            return new BoneWeight{boneIndex0=a,boneIndex1=b,boneIndex2=c,boneIndex3=d,
                weight0=x/sum,weight1=y/sum,weight2=z/sum,weight3=w/sum};
        }
    }
}
