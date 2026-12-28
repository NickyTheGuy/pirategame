using System.IO;
using UnityEngine;
using static PirateGame.CombatMotion;

namespace PirateGame
{
    // Optional, local-only art studies. No inventory entries, downloads or bundle dependencies.
    internal static class CombatStudies
    {
        static readonly string[] Family={"Rapier","BoardingAxe","Dagger","Sabre","BoardingPike"};
        static readonly string[] Finish={"Issue","Purchase","Presentation"};
        static string FileAt(int index,int grade)=>Path.Combine(Application.dataPath,"..","CombatStudies",
            Family[index]+"-"+Finish[grade]+".pgm");

        internal static bool Present()
        {
            for(int i=0;i<Family.Length;i++)
                for(int grade=0;grade<3;grade++) if(!File.Exists(FileAt(i,grade))) return false;
            return true;
        }

        internal static void Mount(Transform parent,Weapon tool,int grade)
        {
            using var r=new BinaryReader(File.OpenRead(FileAt((int)tool-(int)Weapon.Rapier,grade)));
            if(r.ReadUInt32()!=0x314d4750) throw new InvalidDataException("Unexpected study version");
            int Count(int max)
            {
                int n=r.ReadInt32();
                return n>=0 && n<=max ? n : throw new InvalidDataException("Invalid study size");
            }
            // glTF +X is the point. Swap X and Z for the game's +Z grip.
            Vector3 Read()
            {
                float x=r.ReadSingle(),y=r.ReadSingle(),z=r.ReadSingle();
                return new(z,y,x);
            }
            int parts=Count(32);
            for(int j=0;j<parts;j++)
            {
                var mat=new Material(Resources.Load<Material>("DeckPaint"));
                int size=Count(1048576);
                if(size>0)
                {
                    var map=new Texture2D(2,2) { name="Rehearsal study" };
                    if(!map.LoadImage(r.ReadBytes(size),true)) throw new InvalidDataException("Study texture");
                    mat.mainTexture=map;
                }
                mat.color=new Color(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle()).gamma;
                mat.SetFloat("_Metallic",r.ReadSingle()*.62f);
                mat.SetFloat("_Smoothness",1-r.ReadSingle());
                int n=Count(65535);
                var v=new Vector3[n]; var normals=new Vector3[n]; var uv=new Vector2[n];
                for(int i=0;i<n;i++) v[i]=Read();
                for(int i=0;i<n;i++) normals[i]=Read();
                for(int i=0;i<n;i++) uv[i]=new(r.ReadSingle(),1-r.ReadSingle());
                var tris=new int[Count(300000)];
                for(int i=0;i<tris.Length;i+=3)
                {
                    tris[i]=r.ReadUInt16(); tris[i+2]=r.ReadUInt16(); tris[i+1]=r.ReadUInt16();
                }
                var mesh=new Mesh { vertices=v,normals=normals,uv=uv,triangles=tris };
                mesh.UploadMeshData(true);
                var part=new GameObject("Fitting");
                part.transform.SetParent(parent,false);
                part.AddComponent<MeshFilter>().sharedMesh=mesh;
                part.AddComponent<MeshRenderer>().sharedMaterial=mat;
            }
            if(r.BaseStream.Position!=r.BaseStream.Length) throw new InvalidDataException("Study data length");
        }
    }
}
