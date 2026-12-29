using UnityEngine;

namespace PirateGame.Shipwright
{
    // A small strip of cloth simulated in deck metres. Both faces share a
    // lattice. The hoist stays pinned even when a wave rolls the mast.
    internal sealed class PatrolFlag
    {
        internal const int Width=12, Height=4, Stride=Width+1, Count=Stride*(Height+1);
        readonly float clearance=float.NegativeInfinity;
        const float Step=1f/60;
        readonly Mesh mesh;
        readonly Vector3[] rest, vertices;
        readonly (int cell,float u,float w)[] samples;
        readonly Vector3[] offsets=new Vector3[Count];
        readonly Matrix4x4 local;
        readonly Vector3[] cloth=new Vector3[Count], last=new Vector3[Count], pattern=new Vector3[Count];
        readonly Link[] links;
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
            var uv=mesh.uv;
            samples=new (int,float,float)[uv.Length];
            for (int v=0;v<uv.Length;v++)
            {
                float u=uv[v].x*Width,w=uv[v].y*Height;
                int i=Mathf.Clamp((int)u,0,Width-1),j=Mathf.Clamp((int)w,0,Height-1);
                samples[v]=(j*Stride+i,u-i,w-j);
            }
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
            links=Stitch();
        }

        // The welded ships supply an identical sewing pattern in ship space.
        internal PatrolFlag(Vector3[] grid,float phase,float clearance)
        {
            this.phase=phase;
            this.clearance=clearance;
            grid.CopyTo(pattern,0);
            length=Vector3.Distance(pattern[0],pattern[Width]);
            links=Stitch();
        }

        Link[] Stitch()
        {
            // The sewing pattern and the pinned edge never change. Build the
            // links once in solver order so each pass still pulls the same points.
            var seams=new System.Collections.Generic.List<Link>();
            void Add(int a,int b) => seams.Add(new Link(a,b,Vector3.Distance(pattern[a],pattern[b])));
            for (int j=0;j<=Height;j++)
            for (int i=1;i<=Width;i++)
            {
                int k=j*Stride+i;
                Add(k-1,k);
                if (j>0) { Add(k-Stride,k); Add(k-Stride-1,k); }
                if (j<Height) Add(k+Stride-1,k);
                if (i>1) Add(k-2,k);
            }
            return seams.ToArray();
        }

        readonly struct Link
        {
            internal readonly int A,B;
            internal readonly float Length;
            internal readonly bool Pinned;
            internal Link(int a,int b,float length)
            {
                A=a; B=b; Length=length; Pinned=a%Stride==0;
            }
        }

        void Relax(int passes)
        {
            // Update in place. Share the correction unless the first end is pinned.
            for (int pass=0;pass<passes;pass++)
            for (int i=0;i<links.Length;i++)
            {
                ref readonly var link=ref links[i];
                ref var a=ref cloth[link.A];
                ref var b=ref cloth[link.B];
                // This is the inner loop for every flag on both fleets.
                // Compute one correction for both endpoints. Preserve the
                // original correction order and half-pull on free links.
                float x=b.x-a.x,y=b.y-a.y,z=b.z-a.z;
                float distance=Mathf.Sqrt(x*x+y*y+z*z);
                if (distance<.0001f) continue;
                float pull=1-link.Length/distance;
                x*=pull; y*=pull; z*=pull;
                if (!link.Pinned)
                {
                    x*=.5f; y*=.5f; z*=.5f;
                    a.x+=x; a.y+=y; a.z+=z;
                }
                b.x-=x; b.y-=y; b.z-=z;
            }
        }

        internal bool Due(float now)=>time<0 || now<time || now-time>=Step;

        bool Advance(float now,Quaternion rotation,float speed,float detailRange)
        {
            bool first=time<0 || now<time || now-time>.35f;
            if (first)
            {
                time=now;
                previous=rotation;
                pattern.CopyTo(cloth,0);
                pattern.CopyTo(last,0);
            }
            if (!first && now-time<Step) return false;
            var inverse=Quaternion.Inverse(rotation);
            var delta=inverse*previous;
            previous=rotation;
            var wind=inverse*SeaWind.Current.Velocity-Vector3.forward*speed;
            float flutter = Mathf.Clamp01(wind.magnitude / 8);
            var across=Vector3.Cross(Vector3.up,wind).normalized;
            var down=inverse*Vector3.down;
            // A long model load can reset the clock. Always resolve one step
            // immediately, even if subtracting Step would round the interval down.
            while (first || now-time>=Step)
            {
                if(!first) time+=Step;
                first=false;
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
                        flutter*(across*(19*gust+6*Mathf.Sin(13*time-15*u+phase))+Vector3.up*(7+6*gust));
                    last[k]=p;
                    cloth[k]=p+v*Step+force*(Step*Step);
                    cloth[k]=origin+Vector3.ClampMagnitude(cloth[k]-origin,length*1.12f);
                }
                delta=Quaternion.identity;
                // Keep the fixed step and pinned edge. Small flags need
                // fewer corrections per step, with no catch-up on approach.
                Relax(detailRange < 40 ? 5 : detailRange < 90 ? 3 : 2);
                if(!float.IsNegativeInfinity(clearance))
                    for(int k=0;k<Count;k++)
                        if(k%Stride!=0) cloth[k].y=Mathf.Max(clearance,cloth[k].y);
            }
            // Each cell contributes to many mesh vertices and both sides of the cloth.
            for (int k=0;k<Count;k++) offsets[k]=cloth[k]-pattern[k];
            return true;
        }

        internal bool Write(float now,Quaternion rotation,float speed,Vector4[] grid,int start,float detailRange)
        {
            if(!Advance(now,rotation,speed,detailRange)) return false;
            for(int i=0;i<Count;i++) grid[start+i]=offsets[i];
            return true;
        }

        internal void Wave(float now,Quaternion rotation,float speed,float detailRange=0)
        {
            if(Prepare(now,rotation,speed,detailRange)) Upload();
        }

        internal bool Prepare(float now,Quaternion rotation,float speed,float detailRange)
        {
            if(!Advance(now,rotation,speed,detailRange)) return false;
            for (int v=0;v<vertices.Length;v++)
            {
                var (k,u,w)=samples[v];
                var a=Vector3.Lerp(offsets[k],offsets[k+1],u);
                var b=Vector3.Lerp(offsets[k+Stride],offsets[k+Stride+1],u);
                vertices[v]=rest[v]+local.MultiplyVector(Vector3.Lerp(a,b,w));
            }
            return true;
        }

        internal void Upload()
        {
            mesh.vertices=vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        internal void Close()=>Object.Destroy(mesh);
    }
}
