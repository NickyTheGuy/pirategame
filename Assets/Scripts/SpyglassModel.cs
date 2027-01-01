using System.Collections.Generic;
using UnityEngine;

namespace PirateGame
{
    // Turned profile in millimetres. The grip is at zero, with the small
    // eyepiece toward the player (-Z) and the wide objective out to sea (+Z).
    internal static class SpyglassModel
    {
        internal const float Aperture=.0085f, LipRadius=.0125f, EyeOffset=.138f;

        internal static Mesh Build()
        {
            const int sides=80;
            var vertices=new List<Vector3>();
            var normals=new List<Vector3>();
            var colours=new List<Color>();
            var indices=new List<int>();
            Color gold=new(.98f,.53f,.106f), brass=new(.70f,.29f,.052f),
                bronze=new(.28f,.094f,.022f), recess=new(.042f,.017f,.009f),
                leather=new(.235f,.063f,.021f,.5f), seam=new(.088f,.022f,.009f,.5f),
                glass=new(.009f,.069f,.088f);

            float seat=-EyeOffset*1000;
            // Keep the edge slope used by the refraction shader as the lens scales.
            float sag=Aperture*1000*.158f;
            float z=seat-sag, radius=0;
            void Turn(float end,float outer,Color tint,bool fluted=false)
            {
                int first=vertices.Count;
                for(int i=0;i<sides;i++)
                {
                    float a=i*(2*Mathf.PI/sides);
                    var radial=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                    var normal=(radial*(end-z)+Vector3.back*(outer-radius)).normalized;
                    float light=fluted && i%2==0 ? .38f : 1;
                    Color colour=new(tint.r*light,tint.g*light,tint.b*light,tint.a);
                    vertices.Add((radial*radius+Vector3.forward*z)*.001f);
                    vertices.Add((radial*outer+Vector3.forward*end)*.001f);
                    normals.Add(normal); normals.Add(normal);
                    colours.Add(colour); colours.Add(colour);
                    int j=first+i*2, next=first+(i+1)%sides*2;
                    if(radius>0) { indices.Add(j); indices.Add(next); indices.Add(j+1); }
                    if(outer>0) { indices.Add(j+1); indices.Add(next); indices.Add(next+1); }
                }
                z=end;
                radius=outer;
            }

            // The glass edge and the whole front lip lie in one plane. Both use
            // the lens shader so the same turned brass continues into the scan.
            for(int j=1;j<=8;j++)
            {
                float r=j/8f;
                Turn(seat-sag*(1-r*r),Aperture*1000*r,glass);
            }
            Turn(seat,LipRadius*1000,gold);
            var lens=indices.ToArray();
            indices.Clear();
            Turn(-133,LipRadius*1000,gold,true); Turn(-132,11,brass);
            Turn(-132,9,bronze); Turn(-129,9,recess);
            Turn(-128,10,gold); Turn(-102,10,brass);
            // Stepped draw tubes flare toward the unchanged leather handhold.
            Turn(-102,12,recess); Turn(-101,14,gold); Turn(-97,14,brass,true);
            Turn(-96,13,bronze); Turn(-66,13,brass);
            Turn(-66,16,recess); Turn(-64,19,gold); Turn(-60,19,brass,true);
            Turn(-59,18,bronze); Turn(-54,18,brass); Turn(-52,19,seam);
            Turn(52,19,leather); Turn(54,22,seam);
            Turn(57,23,gold); Turn(62,23,brass); Turn(64,21,bronze);
            Turn(76,21,brass); Turn(77,24,recess); Turn(80,28,gold);
            Turn(85,28,brass); Turn(87,27,bronze);
            // Broader hide-covered objective, with a double turned lip.
            Turn(91,28,seam); Turn(99,28,leather); Turn(100,29,brass);
            Turn(104,29,gold); Turn(105,28,bronze); Turn(142,28,leather);
            Turn(158,28,seam); Turn(162,33,gold); Turn(166,33,brass);
            Turn(167,32,bronze); Turn(172,37,leather); Turn(182,37,leather);
            Turn(184,40,gold); Turn(197,40,brass,true);
            Turn(200,39,gold); Turn(200,33,brass); Turn(197,32,recess);
            Turn(200,0,glass);

            var mesh=new Mesh { name="Brass and hide spyglass" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colours);
            mesh.subMeshCount=2;
            mesh.SetTriangles(indices,0);
            mesh.SetTriangles(lens,1);
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
