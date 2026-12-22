using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Gunnery
{
    // Local +Z faces out of the side, +X follows the planking. Fractures run
    // along the grain, with independent breaks at the seams between courses.
    internal static class HullScar
    {
        static readonly string[] Colors = { "0B0812", "2C1617", "693324", "B66B35", "FFBC67" };

        internal static void Build(GameObject root, Material paint, int seed)
        {
            var random = new System.Random(seed + 140);
            float Pick(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
            var vertices = new List<Vector3>();
            var faces = new List<int>[Colors.Length];
            var materials = new Material[Colors.Length];
            for (int i=0; i<Colors.Length; i++)
            {
                faces[i] = new List<int>();
                materials[i] = paint;
            }

            void Triangle(int shade, Vector3 a, Vector3 b, Vector3 c)
            {
                if (Vector3.Cross(b-a,c-a).z < 0) (a,b) = (b,a);
                int j = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
                faces[shade].Add(j); faces[shade].Add(j+1); faces[shade].Add(j+2);
            }

            const int count = 32;
            float width = Pick(.22f,.29f), height = Pick(.21f,.27f);
            var throat = new Vector3[count];
            var rim = new Vector3[count];
            var broken = new Vector3[count];
            float offset = Pick(-.08f,.08f);
            var centre = new Vector3(offset,-.022f,.022f);
            for (int i=0; i<count; i++)
            {
                float angle = (i+Pick(-.24f,.24f))*2*Mathf.PI/count;
                var radial = new Vector3(width*Mathf.Cos(angle),height*Mathf.Sin(angle),0);
                float radius = Pick(.81f,1.11f);
                throat[i] = centre*.55f + radial*radius*.78f + Vector3.forward*.012f;
                rim[i] = radial*radius + Vector3.forward*Pick(.038f,.058f);
                broken[i] = radial*(radius+Pick(.14f,.49f)) + Vector3.forward*Pick(.025f,.071f);
            }
            for (int i=0; i<count; i++)
            {
                int j = (i+1)%count;
                Triangle(0,centre,throat[i],throat[j]);
                Triangle(1,throat[i],rim[i],rim[j]);
                Triangle(i%3==0 ? 0 : 1,throat[i],throat[j],rim[j]);
                int shade = rim[i].y > 0 ? 2 : 3;
                Triangle(shade,rim[i],broken[i],broken[j]);
                Triangle(2,rim[i],rim[j],broken[j]);

                // Sheared paint and thin cracks follow the planks. A handful of
                // larger splinters kick out from the rim, catching the sunlight.
                float sign = Mathf.Sign(rim[i].x);
                if (Mathf.Abs(rim[i].x) < width*.35f || Pick(0,1)<.2f) continue;
                var rootEdge = Vector3.Lerp(broken[i],broken[j],.5f);
                var tip = rootEdge + new Vector3(sign*Pick(.09f,.47f),Pick(-.044f,.044f),-.008f);
                var ridge = Vector3.Lerp(rootEdge,tip,.46f) + Vector3.up*Pick(-.022f,.022f);
                Triangle(1,broken[i],broken[j],ridge);
                Triangle(1,rootEdge,ridge,tip);
                if (i%2==0)
                {
                    var tooth = rim[i] + new Vector3(-sign*Pick(.03f,.13f),Pick(-.035f,.035f),Pick(.035f,.116f));
                    var ridgeTop = rootEdge + Vector3.forward*.053f;
                    Triangle(3,broken[i],ridgeTop,tooth);
                    Triangle(4,broken[j],ridgeTop,tooth);
                    Triangle(3,broken[i],ridgeTop,ridge);
                    Triangle(2,broken[j],ridgeTop,ridge);
                }
                else Triangle(3,broken[i],rim[i],ridge);
            }
            var mesh = new Mesh { name = "Fractured oak" };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = faces.Length;
            for (int i=0; i<faces.Length; i++) mesh.SetTriangles(faces[i],i);
            mesh.RecalculateNormals();
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            var props = new MaterialPropertyBlock();
            for (int i=0; i<Colors.Length; i++)
            {
                ColorUtility.TryParseHtmlString("#"+Colors[i],out var tint);
                props.SetColor("_BaseColor",tint);
                renderer.SetPropertyBlock(props,i);
            }
        }
    }
}
