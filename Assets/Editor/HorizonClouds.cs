using System;
using System.Threading.Tasks;
using static System.MathF;

namespace PirateGame
{
    // The low trade-wind cumulus needs height and self-shadow even when seen
    // nearly edge-on. Integrate a cylindrical volume in the importer. Only
    // opacity and premultiplied sunlight go into the player (two bytes/texel).
    static class HorizonClouds
    {
        internal const int Width = 4096, Height = 384;
        const int Depth = 64, Layer = Width * Depth;
        const float DepthScale = 3.5f; // horizontal pixels per depth sample

        static void Lobe(byte[] field, float x, float y, float z, float rx, float ry, float rz)
        {
            int left = (int)Floor(x - rx), right = (int)Ceiling(x + rx);
            for (int j = Math.Max(0,(int)(y-ry)); j <= Math.Min(Height-1,y+ry); j++)
            for (int k = Math.Max(0,(int)(z-rz)); k <= Math.Min(Depth-1,z+rz); k++)
            {
                float v = (j-y)/ry, w = (k-z)/rz;
                float h = 1-v*v-w*w;
                if (h <= 0) continue;
                int row = j*Layer+k*Width;
                for (int i = left; i <= right; i++)
                {
                    float u = (i-x)/rx;
                    int p = row + (i & (Width-1));
                    float mass = 255*(h-u*u);
                    if (mass > field[p]) field[p] = (byte)mass;
                }
            }
        }

        // A periodic lattice erodes each shell at four different scales.
        internal static float Noise(byte[] table, float x, float y, float z)
        {
            int i=(int)x, j=(int)y, k=(int)z;
            x-=i; y-=j; z-=k;
            x*=x*(3-2*x); y*=y*(3-2*y); z*=z*(3-2*z);
            int a=i&63, b=(i+1)&63;
            float Line(int row) => table[row+a]*(1-x) + table[row+b]*x;
            float Slice(int s)
            {
                int row=(s&63)*4096;
                return Line(row+64*(j&63))*(1-y)+Line(row+64*((j+1)&63))*y;
            }
            return (Slice(k)*(1-z)+Slice(k+1)*z)/255-.5f;
        }

        internal static byte[] Bake(int seed)
        {
            var rng = new Random(seed);
            float Rand() => (float)rng.NextDouble();
            var field = new byte[Layer*Height];
            // Each bank has a common condensation level. Build broad bases
            // first, then rising cells with smaller shoulders on their edges.
            for (int g=0; g<21; g++)
            {
                float width = g<9 ? 138+136*Rand() : 40+77*Rand();
                float x = g<9 ? (g+.73f*Rand())*Width/9 : Rand()*Width;
                float y = 14+Rand()*(g<9 ? 37 : 68);
                float tall = g<9 ? 74+172*Rand() : 24+44*Rand();
                float peak = .95f*Rand()-.47f;
                for (int i=0; i<13; i++)
                {
                    float t=2*Rand()-1, c=x+t*width, z=19+25*Rand();
                    float h = (23+tall*Exp(-5*(t-peak)*(t-peak)))*(.51f+.55f*Rand());
                    float r = 20+width*(.09f+.25f*Rand());
                    Lobe(field,c,y+.23f*h,z,r,.32f*h,r/DepthScale);
                    Lobe(field,c,y+.58f*h,z,r*.8f,.58f*h,r*.28f);
                    for (int n=0; n<10; n++)
                    {
                        float theta=6.2832f*Rand(), size=r*(.24f+.43f*Rand());
                        float u=Rand()*.79f+.16f;
                        Lobe(field,c+.57f*r*Cos(theta),y+u*h,z+.16f*r*Sin(theta),
                            size,Min(.25f*h,size*1.07f),size/DepthScale);
                    }
                }
            }
            var noise = new byte[64*64*64];
            rng.NextBytes(noise);
            Parallel.For(0, Height, y =>
            {
                for (int k=0; k<Depth; k++)
                for (int x=0; x<Width; x++)
                {
                    int i=y*Layer+k*Width+x;
                    if (field[i]==0) continue;
                    float z=k*DepthScale;
                    float N(float scale) => Noise(noise,x/scale,y/scale,z/scale);
                    float v=field[i]/255f-.48f+1.10f*N(64)+.77f*N(32)+.57f*N(16)+.41f*N(8)+.25f*N(4);
                    field[i]=(byte)(255*Min(1,Max(0,v*2.4f)));
                }
            });

            // March sunlight down one horizontal slice at a time, in the same
            // 132 degree bearing and 38 degree elevation as the voyage light.
            var dx = new float[Width];
            var dz = new float[Width];
            for (int x=0; x<Width; x++)
            {
                float a = (132-x*(360f/Width))*(PI/180);
                dx[x]=1.28f*Sin(a);
                dz[x]=1.28f*Cos(a)/DepthScale;
            }
            var above = new float[Layer];
            var next = new float[Layer];
            Array.Fill(above,1f);
            var rg = new byte[Width*Height*2];
            var through = new float[Width];
            var light = new float[Width];
            for (int y=Height-1; y>=0; y--)
            {
                Array.Fill(through,1f);
                Array.Clear(light,0,Width);
                for (int z=0; z<Depth; z++)
                for (int x=0; x<Width; x++)
                {
                    int p=z*Width+x;
                    int xx=(x+(int)Floor(dx[x]))&(Width-1);
                    int zz=z+(dz[x]<0 ? -1 : 0);
                    float u=dx[x]-Floor(dx[x]), v=dz[x]-Floor(dz[x]);
                    float Row(int k) => k<0 || k>=Depth ? 1 :
                        above[k*Width+xx]*(1-u)+above[k*Width+((xx+1)&(Width-1))]*u;
                    float sun=Row(zz)*(1-v)+Row(zz+1)*v;
                    float density=field[y*Layer+p]/255f;
                    next[p]=sun*(1-.105f*density);
                    if (density<=0) continue;
                    float a=through[x]*(.24f*density);
                    light[x]+=a*(.70f*sun+.30f*Sqrt(sun));
                    through[x]-=a;
                }
                for(int x=0; x<Width; x++)
                {
                    int p=(y*Width+x)*2;
                    rg[p]=(byte)(255*(1-through[x])+.5f);
                    rg[p+1]=(byte)(255*light[x]+.5f);
                }
                (above,next)=(next,above);
            }
            return rg;
        }
    }
}
