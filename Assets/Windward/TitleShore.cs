using System.Collections.Generic;
using UnityEngine;

namespace PirateGame
{
    internal sealed partial class WindwardMap
    {
        GameObject grove;
        Material groveInk;

        // A few groups of wind-bent palms on the actual beaches of the two
        // nearest cays. They belong only to the title illustration.
        internal void ShowTitleShore(bool visible)
        {
            if(trees) trees.SetActive(!visible);
            if(coast) coast.SetFloat("_Title",visible ? 1 : 0);
            if (grove) { grove.SetActive(visible); return; }
            if (!visible) return;
            var points = new List<Vector3>();
            var ink = new List<Color>();
            var indices = new List<int>();
            var random = new System.Random(718);
            float Pick(float a,float b) => Mathf.Lerp(a,b,(float)random.NextDouble());
            void Stroke(Vector3 a, Vector3 b, float start, float end, float tone, float wind = 0)
            {
                int i = points.Count;
                Vector3 normal = Vector3.Cross(new Vector3(.34f,0,-.94f),b-a).normalized;
                points.Add(a-normal*start);
                points.Add(a+normal*start);
                points.Add(b-normal*end);
                points.Add(b+normal*end);
                for(int j=0;j<4;j++) ink.Add(new Color(tone,wind,0,1));
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i+1); indices.Add(i+3); indices.Add(i+2);
            }
            void Palm(float x, float z, float height, float lean)
            {
                float y = Floor(new Vector2(x,z));
                if (y < .6f) return;
                var root = new Vector3(x,y-.75f,z);
                var curve = new Vector3(lean,0,Pick(-.24f,.24f));
                var crown = root;
                for (int k=1;k<=10;k++)
                {
                    float t = k*.1f;
                    var next = root + height*(t*Vector3.up + curve*(t*(1.8f-.8f*t)));
                    Stroke(crown,next,.29f-.12f*t,.27f-.12f*t,Pick(.035f,.105f));
                    crown = next;
                }
                // Stagger the stems around the crown. Each pinnate leaf has a
                // curved spine with tapered blades hanging from either side.
                for (int j=0;j<12;j++)
                {
                    float angle = j*2.4f + Pick(-.19f,.19f);
                    var dir = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    var side = Vector3.Cross(dir,Vector3.up);
                    float reach = height*Pick(.27f,.42f);
                    float rise = Pick(.35f,1.1f)-.047f*j;
                    float tone = Pick(.025f,.19f);
                    var last = crown;
                    for (int k=1;k<=11;k++)
                    {
                        float t = k/11f;
                        var tip = crown + reach*t*(dir+Vector3.up*(rise-.84f*t));
                        Stroke(last,tip,.13f-.09f*t,.1f-.07f*t,tone,.28f);
                        if (k>1)
                        {
                            float size = reach*Pick(.16f,.28f)*Mathf.Sin(t*2.92f);
                            for (int sign=-1;sign<=1;sign+=2)
                                Stroke(last,last + size*(dir*.38f+side*(sign*.75f)-Vector3.up),.17f,.015f,tone,1);
                        }
                        last = tip;
                    }
                }
            }
            // Scatter low, broken clumps around the roots. Each cluster
            // follows the beach elevation, leaving runs of bare sand.
            void Thicket(float x, float z, float spread, int count)
            {
                for (int n=0;n<count;n++)
                {
                    var p = new Vector2(x+Pick(-spread,spread),z+Pick(-5,5));
                    float ground = Floor(p);
                    if (ground < .35f) continue;
                    float radius = Pick(.7f,2.6f);
                    var root = new Vector3(p.x,ground-.4f,p.y);
                    var top = root + Vector3.up*(radius*Pick(.68f,1.5f));
                    int first = points.Count;
                    points.Add(top);
                    ink.Add(new Color(.17f,0,0));
                    for (int k=0;k<10;k++)
                    {
                        float angle = k*(Mathf.PI*.2f);
                        var rim = new Vector3(Mathf.Sin(angle),Pick(-.25f,.25f),Mathf.Cos(angle));
                        points.Add(root+radius*rim);
                        ink.Add(new Color(Pick(.028f,.25f),0,0));
                        indices.Add(first);
                        indices.Add(first+1+k);
                        indices.Add(first+1+(k+1)%10);
                    }
                }
            }
            Palm(5938,25886,11, .26f);
            Palm(5930,25882,15, .08f);
            Palm(5923,25875,9,-.39f);
            Palm(5887,25880,19,-.33f);
            Palm(5893,25878,14, .19f);
            Palm(5880,25871,12,-.48f);
            Palm(5865,25848,11, .25f);
            Palm(5861,25851,16,-.21f);
            for (int i=0;i<22;i++)
                Palm(Pick(6040,6280),Pick(25335,25410),Pick(8,16),Pick(-.45f,.45f));
            Thicket(5929,25884,14,34);
            Thicket(5887,25877,13,41);
            Thicket(5862,25851,16,27);
            Thicket(5831,25831,24,45);
            Thicket(6178,25362,102,76);

            var mesh = new Mesh { name = "Windward title shore" };
            mesh.SetVertices(points);
            mesh.SetColors(ink);
            mesh.SetTriangles(indices,0);
            mesh.UploadMeshData(true);
            meshes.Add(mesh);
            grove = new GameObject(mesh.name);
            grove.transform.SetParent(land,false);
            grove.AddComponent<MeshFilter>().sharedMesh = mesh;
            groveInk = new Material(Resources.Load<Shader>("TitleShore"));
            grove.AddComponent<MeshRenderer>().sharedMaterial = groveInk;
        }
    }
}
