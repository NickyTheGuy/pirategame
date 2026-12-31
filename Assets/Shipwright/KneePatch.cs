using System;
using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // The 02U slops have a rigid repair spanning the right knee. Its four
    // corners follow the bend, leaving the leather inside the leg and the
    // separate stitches in mid-air. Fit the same repair to the trouser
    // surface once on the shared, inactive copy. No per-frame mesh writes.
    internal static class KneePatch
    {
        // Original FBX islands in the single indexed cloth submesh.
        const int Leather=3544, Thread=3630, End=4050, FirstFace=5000;
        const int Columns=6, Rows=7;
        const float Millimetres=100000f; // mesh coordinates before the FBX's 100x transform

        internal static void Fit(Mesh mesh,BoneWeight[] weights,string partName)
        {
            if(partName!="Striped-Slops" || mesh.vertexCount!=5210 || mesh.subMeshCount!=1 ||
                mesh.blendShapeCount!=1 || mesh.GetBlendShapeIndex("FemaleFit")!=0 ||
                mesh.GetBlendShapeFrameCount(0)!=1)return;

            var index=mesh.triangles;
            var pos=mesh.vertices;
            var uv=mesh.uv;
            var normal=mesh.normals;
            var tangent=mesh.tangents;
            int count=pos.Length;
            if(index.Length!=6484*3 || uv.Length!=count || tangent.Length!=count || normal.Length!=count)return;
            // Fail closed on a reordered import. Only the isolated panel and
            // its fourteen stitches may reference this range.
            var candidates=new List<int>();
            for(int i=0;i<index.Length;i+=3)
            {
                bool patch=i>=FirstFace*3 && i<(FirstFace+60)*3;
                for(int j=i;j<i+3;j++)
                {
                    int k=index[j];
                    if((k>=Leather && k<Thread)!=patch)return;
                    if(k>=Thread && k<End && (pos[k].y>-.0013f || pos[k].z<.0055f || pos[k].z>.0066f))return;
                }
                int a=index[i],b=index[i+1],c=index[i+2];
                if(a>=Leather && a<End || pos[a].y>=0 || pos[b].y>=0 || pos[c].y>=0)continue;
                if(Mathf.Max(pos[a].x,Mathf.Max(pos[b].x,pos[c].x))<.0007f ||
                   Mathf.Min(pos[a].x,Mathf.Min(pos[b].x,pos[c].x))>.0018f)continue;
                candidates.Add(i);
            }

            // Replace the 60 faces of the bevelled slab with 30 flexible
            // quads in the same atlas region. The edges sit down on the cloth.
            var bottomLeft=uv[3555];var bottomRight=uv[3557];
            var topLeft=uv[3559];var topRight=uv[3561];
            var fit=new Vector3[count];var dn=new Vector3[count];var dt=new Vector3[count];
            mesh.GetBlendShapeFrameVertices(0,0,fit,dn,dt);
            float strength=mesh.GetBlendShapeFrameWeight(0,0);
            var blend=new float[mesh.bindposeCount];
            var fitted=(BoneWeight[])weights.Clone();
            for(int k=Leather;k<End;k++)
            {
                bool panel=k<Thread;
                var p=pos[k]*Millimetres;
                float gap;
                if(panel)
                {
                    if(k>=Leather+Columns*Rows)continue;
                    int x=(k-Leather)%Columns,y=(k-Leather)/Columns;
                    float u=x/(Columns-1f),v=y/(Rows-1f);
                    p.x=123+89*(u-.5f);
                    p.z=624+114*(v-.5f);
                    uv[k]=Vector2.Lerp(Vector2.Lerp(bottomLeft,bottomRight,u),Vector2.Lerp(topLeft,topRight,u),v);
                    gap=x==0 || x==Columns-1 || y==0 || y==Rows-1 ? 2.2f : 6.5f;
                }
                else
                {
                    p.x=123+.90f*(p.x-123);
                    p.z=624+.96f*(p.z-606);
                    gap=6.1f-.88f*(p.y+131);
                }

                // Project along the front axis onto the outermost cloth
                // triangle and inherit its skin influences and second fit.
                int hit=-1;
                float depth=float.PositiveInfinity;
                Vector3 bary=default;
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
                p.y=depth-gap;
                pos[k]=p/Millimetres;
                Array.Clear(blend,0,blend.Length);
                fit[k]=dn[k]=dt[k]=Vector3.zero;
                if(panel){normal[k]=Vector3.zero;tangent[k]=Vector4.zero;}
                for(int j=0;j<3;j++)
                {
                    int n=index[hit+j];
                    float f=bary[j];
                    fit[k]+=fit[n]*f;dn[k]+=dn[n]*f;dt[k]+=dt[n]*f;
                    if(panel){normal[k]+=normal[n]*f;tangent[k]+=tangent[n]*f;}
                    var skin=weights[n];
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
            int next=FirstFace*3;
            for(int row=0;row<Rows-1;row++)
            for(int col=0;col<Columns-1;col++)
            {
                int a=Leather+row*Columns+col;
                index[next++]=a;index[next++]=a+Columns+1;index[next++]=a+Columns;
                index[next++]=a;index[next++]=a+1;index[next++]=a+Columns+1;
            }
            Array.Copy(fitted,weights,count);
            SoftenSeat(pos,index,weights,blend);
            mesh.ClearBlendShapes();
            mesh.vertices=pos;mesh.uv=uv;mesh.normals=normal;mesh.tangents=tangent;
            mesh.triangles=index;
            mesh.AddBlendShapeFrame("FemaleFit",strength,fit,dn,dt);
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
