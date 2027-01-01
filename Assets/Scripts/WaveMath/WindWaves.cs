using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Mathematics;
using UnityEngine;

[assembly: InternalsVisibleTo("Assembly-CSharp")]

namespace PirateGame
{
    // The same five wind bands feed buoyancy, the gun solver and the
    // surface shader. Keep the kernel independent of mutable voyage state.
    [BurstCompile]
    internal static class WindWaves
    {
        // Gun strikes and the water surface share the complete wave field.
        // X/Z wave number (rad/m), angular frequency (rad/s), amplitude (m).
        internal static readonly Vector4[] Waves =
        {
            new(0.057f, 0.116f, 1.13f, 1.21f),
            new(-0.071f, 0.166f, 1.33f, 0.61f),
            new(0.244f, 0.12f, 1.633f, 0.38f),
            new(-0.36f, 0.262f, 2.09f, 0.19f)
        };

        // The first two vectors describe slow travelling bends (kx, kz,
        // frequency, phase). Each carrier mixes both bends with its own
        // signed weights and phase. The height bound is still 2.39 metres.
        internal static readonly Vector4[] Shape =
        {
            new(0.0231f, -0.0173f, 0.168f, 0.83f),
            new(0.0097f, 0.0331f, -0.218f, 2.07f),
            new(1.24f, -0.82f, -0.32f),
            new(-1.06f, -1.17f, 1.77f),
            new(0.83f, 1.61f, -2.21f),
            new(-1.83f, 0.63f, -1.45f)
        };

        // Wind bands in sea space. XY is the oriented noise frequency (cells/m),
        // Z the drift (cells/s), W the vertical scale (m). Match Seascape.Vert.
        internal static readonly Vector4[] Wind =
        {
            new(.073f, .064f, .44f, .59f),
            new(.033f, .198f, .65f, .71f),
            new(.225f, .316f, .89f, .46f),
            new(-.291f, .669f, 1.21f, .235f),
            new(.397f, 1.15f, 1.56f, .112f)
        };

        // The Windows Mono player evaluates float expressions at double
        // precision, rounding at stores and call boundaries. Make those
        // boundaries explicit here so Burst produces the same contacts.
        static float Lerp(double a,double b,double t)=>(float)(a+(b-a)*t);
        static float Fade(double f)=>(float)(f*f*f*(f*(f*6-15)+10));

        // The scalar sampler uses one lane per corner. Rows of gunports or
        // bow foam use one lane per point instead, with the very same hash.
        static float4 Gradient(int4 i,int4 j,double4 dx,double4 dz,uint seed)
        {
            uint4 h;
            unchecked
            {
                h=(uint4)i*0x8da6b343u ^ (uint4)j*0xd8163841u ^ seed;
                h^=h>>16;
                h*=0x7feb352du;
                h^=h>>15;
                h*=0x846ca68bu;
                h^=h>>16;
            }
            double4 gx=(float4)(h & 65535u), gz=(float4)(h>>16);
            return (float4)((gx/32768.0-1)*dx+(gz/32768.0-1)*dz);
        }

        static float Perlin(float x,float z,uint seed)
        {
            int i=Mathf.FloorToInt(x), j=Mathf.FloorToInt(z);
            x-=i;
            z-=j;
            float4 n=Gradient(new int4(i,i+1,i,i+1),new int4(j,j,j+1,j+1),
                new float4(x,x-1,x,x-1),new float4(z,z,z-1,z-1),seed);
            float u=Fade(x);
            return Lerp(Lerp(n.x,n.y,u),Lerp(n.z,n.w,u),Fade(z));
        }

        static float4 Lerp(double4 a,double4 b,double4 t)=>(float4)(a+(b-a)*t);
        static float4 Fade(double4 f)=>(float4)(f*f*f*(f*(f*6-15)+10));

        static float4 Perlin(float4 x,float4 z,uint seed)
        {
            int4 i=(int4)math.floor(x), j=(int4)math.floor(z);
            x-=i;
            z-=j;
            float4 u=Fade(x);
            float4 a=Lerp(Gradient(i,j,x,z,seed),Gradient(i+1,j,x-1,z,seed),u);
            float4 b=Lerp(Gradient(i,j+1,x,z-1,seed),Gradient(i+1,j+1,x-1,z-1,seed),u);
            return Lerp(a,b,Fade(z));
        }

        static float4 Row(float4 x,float4 z,float time,float strength,float chop,float4 floor)
        {
            float4 y=new(Swell(x.x,z.x,time,strength),Swell(x.y,z.y,time,strength),
                Swell(x.z,z.z,time,strength),Swell(x.w,z.w,time,strength));
            float4 h=0;
            for(int i=0;i<Wind.Length;i++)
            {
                var band=Wind[i];
                double4 px=x,pz=z;
                float4 u=(float4)(px*band.x+pz*band.y+(double)time*band.z+(double)3.73f*i);
                float4 v=(float4)((pz*band.x-px*band.y)*.58f+(double)8.13f*i+.49f);
                double4 n=Perlin(u,v,unchecked((uint)(i+1)*0x9e3779b9u));
                float4 noise=(float4)(i switch
                {
                    1 => n+.64f*(n*n-.041f),
                    2 => n*(.76f+2.1f*n*n),
                    3 => .7f*n+.83f*((double4)math.sqrt((float4)(n*n+.009f))-.196f),
                    4 => n/(.69f+math.abs(n)),
                    _ => n
                });
                float4 layer=band.w*noise;
                h+=layer;
                if(i==2 && floor.x>float.NegativeInfinity)
                {
                    // The same upper bound as Height. The row starts from
                    // one cutoff and can only raise it as the ports clear.
                    double4 d=h;
                    float4 top=(float4)(d+.63f*d*d-.031f+.4f*((double4)math.abs((float4)(1+1.26f*d))+.252f));
                    if(math.all((double4)y+(double4)top*chop+.0001f<floor))return float.NegativeInfinity;
                }
                x=(float4)(px+(double4)layer*1.21f);
                z=(float4)(pz-(double4)layer*.86f);
            }
            double4 sum=h;
            return (float4)(y+chop*(sum+.63f*sum*sum-.031f));
        }

        // Bend the phase, never the position of the sampling point. This
        // keeps the gun solver, the support points and the wind chop aligned.
        static double Phase(Vector4 w,float x,float z,float t) =>
            (double)w.x*x+(double)w.y*z+(double)w.z*t;

        [BurstCompile(FloatMode=FloatMode.Strict,FloatPrecision=FloatPrecision.High)]
        internal static float Swell(float x,float z,float time,float strength)
        {
            float a=math.sin((float)(Phase(Shape[0],x,z,time)+Shape[0].w));
            float b=math.sin((float)(Phase(Shape[1],x,z,time)+Shape[1].w));
            float y=0;
            for(int i=0;i<Waves.Length;i++)
            {
                var w=Waves[i];
                var mix=Shape[i+2];
                float phase=(float)(Phase(w,x,z,time)+mix.x*a+mix.y*b+mix.z);
                y+=w.w*math.sin(phase);
            }
            return y*strength;
        }

        // One transition into Burst for a whole edge of a bow wave or
        // a sheet of floating cloth. X and Z are in sea coordinates.
        internal static unsafe void Measure(Vector3[] points, float[] rise, int count,
            float time, float swell, float chop)
        {
            if ((uint)count > points.Length || count > rise.Length)
                throw new System.ArgumentOutOfRangeException(nameof(count));
            fixed (Vector3* row = points)
            fixed (float* heights = rise)
                Sample(row, heights, count, time, swell, chop);
        }

        [BurstCompile(FloatMode=FloatMode.Strict,FloatPrecision=FloatPrecision.High)]
        static unsafe void Sample(Vector3* row, float* heights, int count, float time, float swell, float chop)
        {
            int i=0;
            for(;i+4<=count;i+=4)
            {
                float4 x=new(row[i].x,row[i+1].x,row[i+2].x,row[i+3].x);
                float4 z=new(row[i].z,row[i+1].z,row[i+2].z,row[i+3].z);
                var value=Row(x,z,time,swell,chop,float.NegativeInfinity);
                heights[i]=value.x;
                heights[i+1]=value.y;
                heights[i+2]=value.z;
                heights[i+3]=value.w;
            }
            for(;i<count;i++)
            {
                var p = row[i];
                float y = Swell(p.x,p.z,time,swell);
                heights[i] = Height(p.x,p.z,time,y,chop,float.NegativeInfinity);
            }
        }

        // The lower ports share a weather sample. Evaluate a whole row in
        // one native call, still raising the cutoff after each port.
        // Build the quaternion products once per row. The same rounding
        // boundaries as centre + rotation * point matter at the waterline.
        readonly struct BatteryRow
        {
            readonly Vector3 centre;
            readonly double xx,xy,xz,yx,yy,yz,zx,zy,zz;

            internal BatteryRow(Vector3 centre,Quaternion q)
            {
                this.centre=centre;
                float x=q.x*2, y=q.y*2, z=q.z*2;
                float sx=q.x*x, sy=q.y*y, sz=q.z*z;
                float a=q.x*y, b=q.x*z, c=q.y*z;
                float u=q.w*x, v=q.w*y, w=q.w*z;
                xx=1-((double)sy+sz); xy=(double)a-w; xz=(double)b+v;
                yx=(double)a+w; yy=1-((double)sx+sz); yz=(double)c-u;
                zx=(double)b-v; zy=(double)c+u; zz=1-((double)sx+sy);
            }

            internal Vector3 Port(Vector3 p) => centre+new Vector3(
                (float)(xx*p.x+xy*p.y+xz*p.z),
                (float)(yx*p.x+yy*p.y+yz*p.z),
                (float)(zx*p.x+zy*p.y+zz*p.z));
        }

        internal static unsafe float Reserve(Vector3[] row,Vector3 centre,Quaternion rotation,
            float time,float swell,float chop,float level)
        {
            fixed(Vector3* ports=row)return Lift(ports,row.Length,ref centre,ref rotation,time,swell,chop,level);
        }

        [BurstCompile(FloatMode=FloatMode.Strict,FloatPrecision=FloatPrecision.High)]
        static unsafe float Lift(Vector3* ports,int count,ref Vector3 centre,ref Quaternion rotation,
            float time,float swell,float chop,float level)
        {
            var frame=new BatteryRow(centre,rotation);
            float rise=0;
            int i=0;
            for(;i+4<=count;i+=4)
            {
                var a=frame.Port(ports[i]);
                var b=frame.Port(ports[i+1]);
                var c=frame.Port(ports[i+2]);
                var d=frame.Port(ports[i+3]);
                double4 height=new float4(a.y,b.y,c.y,d.y);
                var waves=Row(new float4(a.x,b.x,c.x,d.x),new float4(a.z,b.z,c.z,d.z),
                    time,swell,chop,(float4)(rise+height-level-.71f));
                float4 need=(float4)(level+(double4)waves+.71f-height);
                rise=Mathf.Max(rise,math.cmax(need));
            }
            for(;i<count;i++)
            {
                var p=frame.Port(ports[i]);
                float floor=(float)((double)rise+p.y-level-.71f);
                float y=Swell(p.x,p.z,time,swell);
                float wave=Height(p.x,p.z,time,y,chop,floor);
                rise=Mathf.Max(rise,(float)((double)level+wave+.71f-p.y));
            }
            return rise;
        }

        [BurstCompile(FloatMode=FloatMode.Strict,FloatPrecision=FloatPrecision.High)]
        internal static float Height(float x,float z,float time,float y,float chop,float floor)
        {
            float h = 0;
            for (int i = 0; i < Wind.Length; i++)
            {
                var band = Wind[i];
                double px=x, pz=z, t=time;
                float u = (float)(px*band.x + pz*band.y + t*band.z + (double)3.73f*i);
                float v = (float)((pz*band.x - px*band.y)*.58f + (double)8.13f*i + .49f);
                double n = Perlin(u, v, unchecked((uint)(i+1) * 0x9e3779b9u));
                // Match the wind profile in SeaNoise.hlsl.
                float noise = (float)(i switch
                {
                    1 => n + .64f*(n*n - .041f),
                    2 => n*(.76f + 2.1f*n*n),
                    3 => .7f*n + .83f*(Mathf.Sqrt((float)(n*n+.009f)) - (double).196f),
                    4 => n/(.69f + System.Math.Abs(n)),
                    _ => n
                });
                float layer = band.w * noise;
                h += layer;
                if (i==2 && floor>float.NegativeInfinity)
                {
                    // Gradient components are bounded by 1. The fade
                    // weights give mean absolute offset <= .5 per axis,
                    // hence |n|<=1. The final two bands add at most
                    // .323 + .067 m either way. Bound the convex crest
                    // function at both ends with room for roundoff.
                    double d=h;
                    float top=(float)(d+.63f*d*d-.031f+.4f*(Mathf.Abs((float)(1+1.26f*d))+(double).252f));
                    if(y+(double)chop*top+.0001f<floor) return float.NegativeInfinity;
                }
                // Long waves bend the following, shorter wave fronts.
                x = (float)(px + (double)1.21f * layer);
                z = (float)(pz - (double).86f * layer);
            }
            // Steepen only the combined crest and offset the mean rise.
            double sum=h;
            return (float)(y + chop * (sum + .63f * sum * sum - .031f));
        }
    }
}
