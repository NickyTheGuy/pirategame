using System.Collections.Generic;
using UnityEngine;

namespace PirateGame
{
    // Turned profile in millimetres, along the existing cutlass hand's +Z grip.
    // The captain's glass in JackalGunner.py supplies the proportions and palette.
    internal static class SpyglassModel
    {
        internal const float Aperture=.019f, LipRadius=.026f, EyeOffset=.138f;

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
            float z=seat-3, radius=0;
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
                Turn(seat-3+3*r*r,Aperture*1000*r,glass);
            }
            Turn(seat,LipRadius*1000,gold);
            var lens=indices.ToArray();
            indices.Clear();
            Turn(-130,LipRadius*1000,gold,true); Turn(-128,24,brass);
            Turn(-128,20,bronze); Turn(-125,20,recess);
            Turn(-124,21,gold); Turn(-120,21,brass); Turn(-119,19,bronze);
            Turn(-114,19,recess); Turn(-113,20,gold); Turn(-110,20,brass);
            Turn(-109,18,bronze); Turn(-82,18,brass);
            // Draw tube, fine brass binding and a leather grip.
            Turn(-82,20,recess); Turn(-80,23,gold); Turn(-74,23,brass,true);
            Turn(-72,21,bronze); Turn(-70,21,recess); Turn(-69,22,gold);
            Turn(-66,22,brass); Turn(-64,20,bronze); Turn(-60,20,seam);
            Turn(-58,21,leather); Turn(-53,21,leather); Turn(-52,20,seam);
            Turn(-50,19,bronze); Turn(52,19,leather); Turn(54,22,seam);
            Turn(57,23,gold); Turn(62,23,brass); Turn(64,21,bronze);
            Turn(76,21,brass); Turn(77,24,recess); Turn(80,28,gold);
            Turn(85,28,brass); Turn(87,27,bronze);
            // Broader hide-covered objective, with a double turned lip.
            Turn(91,28,seam); Turn(99,28,leather); Turn(100,29,brass);
            Turn(104,29,gold); Turn(105,28,bronze); Turn(142,28,leather);
            Turn(143,28,seam); Turn(145,32,gold); Turn(149,32,brass);
            Turn(150,31,bronze); Turn(152,33,gold); Turn(164,33,brass,true);
            Turn(167,32,gold); Turn(167,26,brass); Turn(164,25,recess);
            Turn(167,0,glass);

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
