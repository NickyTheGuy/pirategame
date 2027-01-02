using System.Collections.Generic;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame.Gunnery
{
    // Reconstruct the billow from the authored UV lattice, in metres relative to
    // the brig. Only torn canvas replaces the original detailed renderers.
    internal sealed class PatrolCanvas
    {
        internal static int Panel(string name) => name switch {
            "Canvas | Jib" => 0, "Canvas | Fore course" => 1, "Canvas | Fore topsail" => 2,
            "Canvas | Main course" or "Canvas | Gaff mainsail" => 3,
            "Canvas | Main topsail" => 4, "Canvas | Spritsail" => 5, _ => -1
        };

        internal static int Lines(string name)
        {
            if (name.StartsWith("Jib |")) return 0;
            if (name.StartsWith("Fore course |")) return 1;
            if (name.StartsWith("Fore topsail |") && !name.Contains("yard,")) return 2;
            if (name.StartsWith("Main course |") || name.StartsWith("Main | bolt")) return 3;
            if (name.StartsWith("Main topsail |") && !name.Contains("yard,")) return 4;
            return -1;
        }

        const int W = 84, H = 54, Stride = W+1, Count = Stride * (H+1);
        readonly Vector3[,] cloth;
        readonly int panel, columns, rows;

        internal PatrolCanvas(MeshFilter source, int id)
        {
            panel = id;
            var mesh = source.sharedMesh;
            var points = mesh.vertices;
            var uv = mesh.uv;
            // Recover each authored lattice, including the two Jackal sails and the
            // narrower jib. Both faces of a solidified sail map to the same lattice.
            var us = new HashSet<int>();
            var vs = new HashSet<int>();
            foreach (var p in uv)
            {
                us.Add(Mathf.RoundToInt(p.x * 4096));
                vs.Add(Mathf.RoundToInt(p.y * 4096));
            }
            columns = us.Count-1;
            rows = vs.Count-1;
            if (columns<1 || rows<1 || columns>128 || rows>128)
                throw new System.InvalidOperationException("Bad canvas UV grid on "+source.name);
            cloth = new Vector3[columns+1,rows+1];
            var samples = new int[columns+1,rows+1];
            for (int i=0; i<points.Length; i++)
            {
                int u = Mathf.RoundToInt(uv[i].x * columns), v = Mathf.RoundToInt(uv[i].y * rows);
                cloth[u,v] += source.transform.TransformPoint(points[i]);
                samples[u,v]++;
            }
            for (int u=0; u<=columns; u++)
            for (int v=0; v<=rows; v++)
            {
                if (samples[u,v]==0) throw new System.InvalidOperationException("Missing UV on "+source.name);
                cloth[u,v] /= samples[u,v];
            }
        }

        internal Vector3 Sample(float u, float v)
        {
            u = Mathf.Clamp01(u)*columns;
            v = Mathf.Clamp01(v)*rows;
            int x = Mathf.Min(columns-1,(int)u), y = Mathf.Min(rows-1,(int)v);
            var a = Vector3.Lerp(cloth[x,y],cloth[x+1,y],u-x);
            var b = Vector3.Lerp(cloth[x,y+1],cloth[x+1,y+1],u-x);
            return Vector3.Lerp(a,b,v-y);
        }

        // Shared scratch buffers. Recut only on an actual change of wound history.
        internal sealed class Cutter
        {
            readonly Vector3[] positions = new Vector3[Count * 2];
            readonly Vector3[] normals = new Vector3[Count * 2];
            readonly Vector3[] tex = new Vector3[Count * 2];
            readonly byte[] cells = new byte[W*H];
            readonly int[] queue = new int[W*H];
            readonly List<int> triangles = new(W*H*12);

            static float Noise(int n)
            {
                uint a = (uint)n * 747796405u + 2891336453u;
                a = (a ^ (a >> 16)) * 2246822519u;
                return ((a ^ (a >> 13)) & 65535) / 65535f;
            }

            // Each logged impact pulls the weave in its own direction.
            // Resolve the pattern once per recut, shared by both faces.
            readonly struct Puncture
            {
                readonly float a,b,size,slant,cross,stretch,phase,warp,weft;

                internal Puncture(int id,int stage,uint wound,int index)
                {
                    bool direct=(wound>>16)==id+1;
                    a=direct ? ((wound>>8)&255)/255f : .24f+.52f*Noise(id*5+index);
                    b=direct ? (wound&255)/255f : .24f+.52f*Noise(id*12+index);
                    size=(stage==1 ? .071f : .153f)*(direct ? 1 : .8f);
                    int seed=(int)wound+id*719+index*173;
                    slant=.78f*(Noise(seed)-.5f);
                    cross=.44f*(Noise(seed+1)-.5f);
                    stretch=.87f+.26f*Noise(seed+2);
                    phase=2*Mathf.PI*Noise(seed+3);
                    warp=1.22f*(Noise(seed+4)-.5f);
                    weft=.9f*(Noise(seed+5)-.5f);
                }

                internal bool Open(int id,float u,float v,float noise)
                {
                    // A ball through a furled bundle cuts through every wrap.
                    if(id==5 && Mathf.Abs(u-a)<size*.72f) return true;
                    float dx=(u-a)/size, dy=(v-b)/size;
                    if(id==0) { dx*=Mathf.Max(.23f,1-b); dy*=1.31f; }
                    else if(id==2 || id==4) dx*=1.36f;
                    if(Mathf.Abs(dx)>3 || Mathf.Abs(dy)>3.4f) return false;
                    float x=dx+dy*slant, y=dy+dx*cross;
                    float radius=1+noise*.48f+.16f*Mathf.Sin((x+y)*6+phase);
                    float wide=x/stretch, high=dy*stretch;
                    return wide*wide+high*high*.64f<radius*radius ||
                        Mathf.Abs(x)<.15f && Mathf.Abs(dy)<2.2f+noise+(dy>0 ? warp : -warp) ||
                        Mathf.Abs(y)<.085f && Mathf.Abs(dx)<1.55f+(dx>0 ? weft : -weft);
                }
            }

            readonly Puncture[] holes=new Puncture[3];

            bool Remains(int id,int stage,float u,float v,float noise,bool boom,int seed,float strips)
            {
                if (stage == 0) return true;
                // Tear away from the edge that stays on the spar or stay.
                float depth = id == 0 ? 1-u : boom ? v : 1-v;
                float along = id == 0 ? v : u;
                if (stage >= 3)
                {
                    float strip = along * strips + id * .71f + .14f * Mathf.Sin(depth*9 + id);
                    int n = Mathf.FloorToInt(strip);
                    float edge = Mathf.Abs(strip-n-.5f) * 2;
                    float length = .23f + .74f * Noise(n+id*73) + .24f*(Noise(n+seed)-.5f);
                    float taper = Mathf.Pow(edge, 3) * (.38f + .6f * Noise(n+117) + .24f*(Noise(n+seed+117)-.5f));
                    float end = length - taper + noise * .11f;
                    if (stage == 4 && depth >= Mathf.Max(0, end - .44f) * .35f + .012f * noise) return false;
                    if (depth > Mathf.Max(end, .12f + noise*.09f)) return false;
                }

                for(int i=0;i<Mathf.Min(stage,3);i++)
                    if(holes[i].Open(id,u,v,noise)) return false;
                return true;
            }

            // Remove islands torn free of the head seam or forestay.
            void Attached(bool jib,bool boom)
            {
                int tail = 0;
                void Visit(int c)
                {
                    if (cells[c] != 1) return;
                    cells[c] = 2;
                    queue[tail++] = c;
                }
                if (jib) for (int y = 1; y <= H; y++) Visit(y*W-1);
                else for (int x = 0; x < W; x++) Visit(boom ? x : (H-1)*W+x);
                for (int i = 0; i < tail; i++)
                {
                    int c = queue[i];
                    if (c%W > 0) Visit(c-1);
                    if (c%W < W-1) Visit(c+1);
                    if (c >= W) Visit(c-W);
                    if (c < W*(H-1)) Visit(c+W);
                }
            }

            void Face(int a, int b, int c)
            {
                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                triangles.Add(c+Count); triangles.Add(b+Count); triangles.Add(a+Count);
            }

            internal void Cut(PatrolCanvas sail, PatrolBrig.Sail state, Mesh output, Matrix4x4? toFold=null)
            {
                int id = sail.panel;
                bool boom=toFold.HasValue && id==3;
                int stage=state.Hits;
                for(int i=0;i<Mathf.Min(stage,3);i++)
                    holes[i]=new Puncture(id,stage,state.Wound(i),i);
                int seed=id*871+(int)state.Wound(0);
                float strips=12.6f+.8f*Noise(seed+47);
                triangles.Clear();
                for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int c = y*W+x;
                    cells[c] = (byte)(Remains(id,stage,(x+.5f)/W,(y+.5f)/H,Noise(c+seed)-.5f,boom,seed,strips) ? 1 : 0);
                }
                Attached(id == 0,boom);
                for (int y = 0; y <= H; y++)
                for (int x = 0; x <= W; x++)
                {
                    int i = y*Stride+x;
                    float u = (x + (x==0 || x==W ? 0 : .78f*(Noise(i)-.5f))) / W;
                    float v = (y + (y==0 || y==H ? 0 : .78f*(Noise(i+92)-.5f))) / H;
                    var point = sail.Sample(u,v);
                    if (state.Hits >= 3)
                    {
                        float depth = id == 0 ? 1-u : boom ? v : 1-v;
                        float along = id == 0 ? v : u;
                        float fold = Mathf.Sin(2*Mathf.PI*strips*along+id+depth*6);
                        point += depth * new Vector3(.21f*fold,-.18f,.32f*fold);
                        if (id == 0) point.y -= depth*depth*(1-v)*2.8f;
                    }
                    // Only shade points on a torn cell boundary. Nothing outside
                    // the grid counts as a cut. Keep both windings identical.
                    int c = y*W+x;
                    bool cut = state.Hits > 0 && (
                        (x<W && y<H && cells[c]!=2) ||
                        (x>0 && y<H && cells[c-1]!=2) ||
                        (x<W && y>0 && cells[c-W]!=2) ||
                        (x>0 && y>0 && cells[c-W-1]!=2));
                    float fray = cut ? .60f+.40f*Noise(i+seed+478) : 0;
                    tex[i] = tex[i+Count] = new Vector3(u,v,fray);
                    positions[i] = positions[i+Count] = point;
                }
                for (int y = 0; y <= H; y++)
                for (int x = 0; x <= W; x++)
                {
                    int i = y*Stride+x;
                    var du = positions[x<W ? i+1 : i]-positions[x>0 ? i-1 : i];
                    var dv = positions[y<H ? i+Stride : i]-positions[y>0 ? i-Stride : i];
                    // Separate the two faces so physics cooking retains both windings.
                    if (state.Hits < 3)
                    {
                        // Smooth the fine weave across the original panels.
                        var t = tex[i];
                        du = sail.Sample(Mathf.Min(1,t.x+1f/sail.columns),t.y)-sail.Sample(Mathf.Max(0,t.x-1f/sail.columns),t.y);
                    }
                    var normal = Vector3.Cross(du,dv).normalized;
                    normals[i] = normal;
                    normals[i+Count] = -normal;
                    positions[i+Count] -= normal * .014f;
                    if (x == W || y == H || cells[y*W+x] != 2) continue;
                    Face(i, i+1, i+Stride);
                    Face(i+1, i+Stride+1, i+Stride);
                }
                if(toFold is Matrix4x4 local)
                {
                    for(int i=0;i<positions.Length;i++)
                    {
                        positions[i]=local.MultiplyPoint3x4(positions[i]);
                        normals[i]=local.MultiplyVector(normals[i]);
                    }
                }
                output.Clear();
                output.vertices = positions;
                output.SetUVs(0,tex);
                output.SetTriangles(triangles,0);
                output.normals = normals;
            }
        }
    }
}
