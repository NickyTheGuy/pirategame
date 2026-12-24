using UnityEngine;

namespace PirateGame.Shipwright
{
    // A small strip of cloth simulated in deck metres. Both faces share a
    // lattice. The hoist stays pinned even when a wave rolls the mast.
    internal sealed class PatrolFlag
    {
        const int Width=12, Height=4, Stride=Width+1, Count=Stride*(Height+1);
        const float Step=1f/60;
        readonly Mesh mesh;
        readonly Vector3[] rest, vertices;
        readonly Vector2[] uv;
        readonly Matrix4x4 local;
        readonly Vector3[] cloth=new Vector3[Count], last=new Vector3[Count], pattern=new Vector3[Count];
        readonly float phase, length;
        float time=-1;
        Quaternion previous;

        internal PatrolFlag(MeshFilter filter, Transform ship, int index, bool pennant)
        {
            mesh=Object.Instantiate(filter.sharedMesh);
            mesh.MarkDynamic();
            filter.sharedMesh=mesh;
            rest=mesh.vertices;
            vertices=new Vector3[rest.Length];
            uv=mesh.uv;
            local=filter.transform.worldToLocalMatrix*ship.localToWorldMatrix;
            phase=index*.79f+(pennant ? .45f : 0);
            var deck=local.inverse;
            for (int j=0;j<=Height;j++)
            for (int i=0;i<=Width;i++)
            {
                var p=new Vector2((float)i/Width,(float)j/Height);
                float nearest=float.MaxValue;
                int k=i+j*Stride;
                for (int v=0;v<uv.Length;v++)
                {
                    float d=(p-uv[v]).sqrMagnitude;
                    if (d>=nearest) continue;
                    nearest=d;
                    pattern[k]=deck.MultiplyPoint3x4(rest[v]);
                }
                last[k]=cloth[k]=pattern[k];
            }
            length=Vector3.Distance(pattern[0],pattern[Width]);
        }

        void Link(int a,int b)
        {
            var delta=cloth[b]-cloth[a];
            float distance=delta.magnitude;
            if (distance<.0001f) return;
            var pull=delta*(1-Vector3.Distance(pattern[a],pattern[b])/distance);
            if (a%Stride==0) cloth[b]-=pull;
            else { cloth[a]+=pull*.5f; cloth[b]-=pull*.5f; }
        }

        internal void Wave(float now,Quaternion rotation,float speed)
        {
            if (time<0 || now<time || now-time>.35f)
            {
                time=now-Step;
                previous=rotation;
                pattern.CopyTo(cloth,0);
                pattern.CopyTo(last,0);
            }
            if (now-time<Step) return;
            var delta=Quaternion.Inverse(rotation)*previous;
            previous=rotation;
            var wind=Quaternion.Inverse(rotation)*new Vector3(7,0,8)-Vector3.forward*speed;
            var across=Vector3.Cross(Vector3.up,wind).normalized;
            var down=Quaternion.Inverse(rotation)*Vector3.down;
            while (now-time>=Step)
            {
                time+=Step;
                for (int k=0;k<Count;k++)
                {
                    float u=(float)(k%Stride)/Width;
                    if (u==0) continue;
                    var origin=pattern[k-k%Stride];
                    var p=origin+delta*(cloth[k]-origin);
                    var v=delta*(cloth[k]-last[k])/Step;
                    var airflow=wind-v;
                    float gust=Mathf.Sin(6*time+phase-7*u+.24f*(k/Stride));
                    var force=airflow*(.32f*airflow.magnitude)+down*9.81f+
                        across*(19*gust+6*Mathf.Sin(13*time-15*u+phase))+Vector3.up*(7+6*gust);
                    last[k]=p;
                    cloth[k]=p+v*Step+force*(Step*Step);
                    cloth[k]=origin+Vector3.ClampMagnitude(cloth[k]-origin,length*1.12f);
                }
                delta=Quaternion.identity;
                for (int pass=0;pass<5;pass++)
                for (int j=0;j<=Height;j++)
                for (int i=1;i<=Width;i++)
                {
                    int k=j*Stride+i;
                    Link(k-1,k);
                    if (j>0) { Link(k-Stride,k); Link(k-Stride-1,k); }
                    if (j<Height) Link(k+Stride-1,k);
                    if (i>1) Link(k-2,k);
                }
            }
            for (int v=0;v<rest.Length;v++)
            {
                float u=uv[v].x*Width,w=uv[v].y*Height;
                int i=Mathf.Clamp((int)u,0,Width-1),j=Mathf.Clamp((int)w,0,Height-1);
                int k=j*Stride+i;
                Vector3 Offset(int n)=>cloth[n]-pattern[n];
                var a=Vector3.Lerp(Offset(k),Offset(k+1),u-i);
                var b=Vector3.Lerp(Offset(k+Stride),Offset(k+Stride+1),u-i);
                vertices[v]=rest[v]+local.MultiplyVector(Vector3.Lerp(a,b,w-j));
            }
            mesh.vertices=vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        internal void Close()=>Object.Destroy(mesh);
    }
}
