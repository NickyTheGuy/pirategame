using System;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace PirateGame
{
    // Project the intact planking at import time, using the same original
    // surfaces as the gun tests. The array holds metres of half-beam at each
    // station and height, so a heeled ship cuts an asymmetric waterline.
    [ScriptedImporter(2,"waterlines")]
    sealed class WaterlineImporter : ScriptedImporter
    {
        const int Columns = 512, Rows = 128;
        const float Length = 60, Depth = 14;
        const string Root = "Assets/Shipwright/Resources/";

        static void Raster(float[] profile, Vector3[] v, int[] triangles)
        {
            for (int i=0; i<v.Length; i++)
                v[i]=new Vector3((v[i].z/Length+.5f)*(Columns-1),-v[i].y/Depth*(Rows-1),v[i].x);
            for (int i=0; i<triangles.Length; i+=3)
            {
                var a=v[triangles[i]];
                var b=v[triangles[i+1]];
                var c=v[triangles[i+2]];
                int left=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.x,Mathf.Min(b.x,c.x))));
                int right=Mathf.Min(Columns-1,Mathf.FloorToInt(Mathf.Max(a.x,Mathf.Max(b.x,c.x))));
                int top=Mathf.Max(0,Mathf.CeilToInt(Mathf.Min(a.y,Mathf.Min(b.y,c.y))));
                int low=Mathf.Min(Rows-1,Mathf.FloorToInt(Mathf.Max(a.y,Mathf.Max(b.y,c.y))));
                b-=a; c-=a;
                float area=b.x*c.y-b.y*c.x;
                if (Mathf.Abs(area)<.00001f) continue;
                for (int y=top; y<=low; y++)
                for (int x=left; x<=right; x++)
                {
                    float u=((x-a.x)*c.y-(y-a.y)*c.x)/area;
                    float w=((y-a.y)*b.x-(x-a.x)*b.y)/area;
                    if (u<-.0001f || w<-.0001f || u+w>1.0001f) continue;
                    ref float width=ref profile[y*Columns+x];
                    width=Mathf.Max(width,Mathf.Abs(a.z+b.z*u+c.z*w));
                }
            }
        }

        static void Classic(AssetImportContext ctx,string name,float[] widths)
        {
            bool jackal=name=="RedJackal";
            string path=jackal ? "Assets/Resources/RedJackal.fbx" : Root+"Patrol/"+name+".fbx";
            ctx.DependsOnArtifact(path);
            var root=AssetDatabase.LoadAssetAtPath<GameObject>(path).transform;
            // Same reference marks as ShipFittings.Jackal and PatrolRange.Model.
            // The width is unsigned so port/starboard mirroring is harmless.
            var forward=jackal ? -Mathf.Sign(root.Find("Socket_Helm").position.z)*Vector3.forward
                               : root.Find("BowCheck").position.normalized;
            var beam=jackal ? Vector3.right : root.Find("BeamCheck").position.normalized;
            foreach (var part in root.GetComponentsInChildren<MeshFilter>())
            {
                var n=part.name;
                if (!n.EndsWith("strakes") && !n.EndsWith("shell") && !n.EndsWith("open gunports") &&
                    !n.EndsWith("bulwarks") && !n.StartsWith("Transom") && !n.Contains("solid stern")) continue;
                var mesh=part.sharedMesh;
                var points=mesh.vertices;
                var world=part.transform.localToWorldMatrix;
                for (int i=0;i<points.Length;i++)
                {
                    var p=world.MultiplyPoint3x4(points[i]);
                    points[i]=new Vector3(Vector3.Dot(p,beam),p.y,Vector3.Dot(p,forward));
                }
                Raster(widths,points,mesh.triangles);
            }
        }

        static void Fitted(AssetImportContext ctx,string key,float[] widths)
        {
            string path=Root+(key[0]=='P' ? "Dock/" : "Warships/")+key+".bytes";
            ctx.DependsOnSourceAsset(path);
            using var gzip=new GZipStream(File.OpenRead(path),CompressionMode.Decompress);
            using var input=new BinaryReader(gzip);
            int count=input.ReadInt32(), full=input.ReadInt32(), far=input.ReadInt32();
            int size=input.ReadInt32(), layers=input.ReadInt32();
            input.ReadSingle();
            // Pass over the visual mesh and fabric in bounded chunks. Only
            // the first collision surface is planking, excluding loose gear.
            var bytes=new byte[65536];
            int skip=count*20+(full+far)*4+size*size*layers*4;
            while(skip>0)
            {
                int n=gzip.Read(bytes,0,Math.Min(skip,bytes.Length));
                if (n==0) throw new EndOfStreamException(key);
                skip-=n;
            }
            var vertices=new Vector3[input.ReadInt32()];
            var indices=new int[input.ReadInt32()];
            for(int i=0;i<vertices.Length;i++)
                vertices[i]=new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
            for(int i=0;i<indices.Length;i++) indices[i]=input.ReadInt32();
            Raster(widths,vertices,indices);
        }

        public override void OnImportAsset(AssetImportContext ctx)
        {
            var keys=File.ReadAllLines(ctx.assetPath);
            var texture=new Texture2DArray(Columns,Rows,keys.Length,TextureFormat.RHalf,false,true)
                { name="Fleet waterlines", filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp };
            for (int index=0;index<keys.Length;index++)
            {
                string key=keys[index].Trim();
                var widths=new float[Columns*Rows];
                if(index<3 || key=="RedJackal") Classic(ctx,key,widths);
                else Fitted(ctx,key,widths);
                // Bridge gunports and seams between planks. Stop at the keel,
                // leaving the sea visible under a pitching bow or transom.
                for(int x=0;x<Columns;x++)
                {
                    int previous=-1;
                    for(int y=0;y<Rows;y++)
                    {
                        float w=widths[y*Columns+x];
                        if(w<=.12f) continue;
                        float from=previous<0 ? w : widths[previous*Columns+x];
                        for(int k=previous+1;k<y;k++)
                            widths[k*Columns+x]=Mathf.Lerp(from,w,(k-previous)/(float)(y-previous));
                        previous=y;
                    }
                }
                if (widths[Columns/2]<1.5f) throw new InvalidDataException("Missing waterline for "+key);
                var pixels=new ushort[widths.Length];
                for(int i=0;i<widths.Length;i++)
                    pixels[i]=Mathf.FloatToHalf(Mathf.Max(0,widths[i]-.042f));
                texture.SetPixelData(pixels,0,index);
            }
            // The bow spray uses these same cross sections on the CPU.
            texture.Apply(false,false);
            ctx.AddObjectToAsset("Waterlines",texture);
            ctx.SetMainObject(texture);
        }
    }
}
