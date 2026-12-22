using System.Collections.Generic;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame.Gunnery
{
    // Reconstruct the billow from the authored UV lattice, in metres relative to
    // the brig. Only torn canvas replaces the original detailed renderers.
    internal sealed class PatrolCanvas
    {
        static readonly string[] Names = { "flying jib", "Fore course", "Fore topsail", "Main course", "Main topsail", "driver" };
        internal static int Yard(string name)
        {
            if (name.EndsWith("yard"))
                for (int i=1; i<=4; i++)
                    if (name.StartsWith(Names[i])) return i;
            return -1;
        }

        internal static int Panel(string name)
        {
            if (name.StartsWith("Canvas"))
                for (int i = 0; i < Names.Length; i++)
                    if (name.EndsWith(Names[i])) return i;
            return -1;
        }

        const int U = 28, V = 18, W = U * 3, H = V * 3, Stride = W + 1, Count = Stride * (H + 1);
        readonly Vector3[,] cloth = new Vector3[U+1,V+1];
        readonly int panel;

        internal PatrolCanvas(MeshFilter source, int id)
        {
            panel = id;
            var mesh = source.sharedMesh;
            var points = mesh.vertices;
            var uv = mesh.uv;
            var samples = new int[U+1,V+1];
            // First material is linen. Bolt ropes have a separate UV projection.
            foreach (int i in mesh.GetTriangles(0))
            {
                int u = Mathf.RoundToInt(uv[i].x * U), v = Mathf.RoundToInt(uv[i].y * V);
                cloth[u,v] += source.transform.TransformPoint(points[i]);
                samples[u,v]++;
            }
            for (int u = 0; u <= U; u++)
            for (int v = 0; v <= V; v++)
            {
                if (samples[u,v] == 0) throw new System.InvalidOperationException("Missing sail UV in " + source.name);
                cloth[u,v] /= samples[u,v];
            }
        }

        internal Vector3 Sample(float u, float v)
        {
            int x = Mathf.Min(U-1, (int)(u*U)), y = Mathf.Min(V-1, (int)(v*V));
            var a = Vector3.Lerp(cloth[x,y], cloth[x+1,y], u*U-x);
            var b = Vector3.Lerp(cloth[x,y+1], cloth[x+1,y+1], u*U-x);
            return Vector3.Lerp(a, b, v*V-y);
        }

        // Shared scratch buffers. Recut only on an actual change of wound history.
        internal sealed class Cutter
        {
            readonly Vector3[] positions = new Vector3[Count * 2];
            readonly Vector3[] normals = new Vector3[Count * 2];
            readonly Vector2[] tex = new Vector2[Count * 2];
            readonly byte[] cells = new byte[W*H];
            readonly int[] queue = new int[W*H];
            readonly List<int> triangles = new(W*H*12);

            static float Noise(int n)
            {
                uint a = (uint)n * 747796405u + 2891336453u;
                a = (a ^ (a >> 16)) * 2246822519u;
                return ((a ^ (a >> 13)) & 65535) / 65535f;
            }

            static bool Remains(int id, PatrolBrig.Sail state, float u, float v, float noise)
            {
                int stage = state.Hits;
                if (stage == 0) return true;
                // The triangular jib hangs off the forestay. Square canvas and
                // the driver hang from their yards and gaff respectively.
                float depth = id == 0 ? 1-u : 1-v;
                float along = id == 0 ? v : u;
                if (stage >= 3)
                {
                    float strip = along * 13 + id * .71f + .14f * Mathf.Sin(depth*9 + id);
                    int n = Mathf.FloorToInt(strip);
                    float edge = Mathf.Abs(strip-n-.5f) * 2;
                    float length = .23f + .74f * Noise(n+id*73);
                    float taper = Mathf.Pow(edge, 3) * (.38f + .6f * Noise(n+117));
                    float end = length - taper + noise * .11f;
                    if (stage == 4 && depth >= Mathf.Max(0, end - .44f) * .35f + .012f * noise) return false;
                    if (depth > Mathf.Max(end, .12f + noise*.09f)) return false;
                }

                for (int i = 0; i < Mathf.Min(stage,3); i++)
                {
                    uint wound = state.Wound(i);
                    bool direct = (wound >> 16) == id+1;
                    // Tension also rips other cloth on this same rig, at its seams.
                    float a = direct ? ((wound >> 8)&255)/255f : .24f + .52f * Noise(id*5 + i);
                    float b = direct ? (wound&255)/255f : .24f + .52f * Noise(id*12 + i);
                    float size = stage == 1 ? .071f : .153f;
                    if (!direct) size *= .8f;
                    float dx = (u-a) / size, dy = (v-b) / size;
                    if (id == 0) { dx *= Mathf.Max(.23f,1-b); dy *= 1.31f; }
                    else if (id == 2 || id == 4) dx *= 1.36f;
                    dx += dy * (.19f * Mathf.Sin(i*13+id));
                    float radius = 1 + noise*.48f + .16f * Mathf.Sin((dx+dy)*6 + id);
                    // Ragged puncture with long, fine splits following the weave.
                    if (dx*dx + dy*dy*.64f < radius*radius ||
                        Mathf.Abs(dx) < .15f && Mathf.Abs(dy) < 2.2f + noise ||
                        Mathf.Abs(dy) < .085f && Mathf.Abs(dx) < 1.55f) return false;
                }
                return true;
            }

            // Remove islands torn free of the head seam or forestay.
            void Attached(bool jib)
            {
                int tail = 0;
                void Visit(int c)
                {
                    if (cells[c] != 1) return;
                    cells[c] = 2;
                    queue[tail++] = c;
                }
                if (jib) for (int y = 1; y <= H; y++) Visit(y*W-1);
                else for (int x = 0; x < W; x++) Visit((H-1)*W+x);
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

            internal void Cut(PatrolCanvas sail, PatrolBrig.Sail state, Mesh output)
            {
                int id = sail.panel;
                triangles.Clear();
                for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int c = y*W+x;
                    cells[c] = (byte)(Remains(id,state,(x+.5f)/W,(y+.5f)/H,Noise(c+id*871)-.5f) ? 1 : 0);
                }
                Attached(id == 0);
                for (int y = 0; y <= H; y++)
                for (int x = 0; x <= W; x++)
                {
                    int i = y*Stride+x;
                    float u = (x + (x==0 || x==W ? 0 : .78f*(Noise(i)-.5f))) / W;
                    float v = (y + (y==0 || y==H ? 0 : .78f*(Noise(i+92)-.5f))) / H;
                    var point = sail.Sample(u,v);
                    if (state.Hits >= 3)
                    {
                        float depth = id == 0 ? 1-u : 1-v;
                        float along = id == 0 ? v : u;
                        float fold = Mathf.Sin(82*along+id+depth*6);
                        point += depth * new Vector3(.21f*fold,-.18f,.32f*fold);
                        if (id == 0) point.y -= depth*depth*(1-v)*2.8f;
                    }
                    tex[i] = tex[i+Count] = new Vector2(u,v);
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
                        // Smooth the fine weave across the original 28 panels.
                        var t = tex[i];
                        du = sail.Sample(Mathf.Min(1,t.x+1f/U),t.y)-sail.Sample(Mathf.Max(0,t.x-1f/U),t.y);
                    }
                    var normal = Vector3.Cross(du,dv).normalized;
                    normals[i] = normal;
                    normals[i+Count] = -normal;
                    positions[i+Count] -= normal * .014f;
                    if (x == W || y == H || cells[y*W+x] != 2) continue;
                    Face(i, i+1, i+Stride);
                    Face(i+1, i+Stride+1, i+Stride);
                }
                output.Clear();
                output.vertices = positions;
                output.uv = tex;
                output.SetTriangles(triangles,0);
                output.normals = normals;
            }
        }
    }
}
