using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace PirateGame.Shipwright
{
    [ScriptedImporter(2,"rangeindex")]
    sealed class HorizonImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            var table=ScriptableObject.CreateInstance<HorizonRig>();
            var ships=new List<HorizonRig.Layout>();
            float high=float.Parse(File.ReadAllText(ctx.assetPath),System.Globalization.CultureInfo.InvariantCulture);
            foreach(string fleet in new[]{"Dock","Warships"})
            foreach(string navy in new[]{"B","S"})
            for(int tier=1;tier<=9;tier++)
            {
                if(fleet=="Warships" && navy=="B" && tier<=3) continue; // Original patrol FBXs.
                ships.Add(Bake(ctx,fleet,navy+tier,high));
            }
            const string profiles="Assets/Resources/Planking.waterlines";
            ctx.DependsOnSourceAsset(profiles);
            foreach(var id in File.ReadAllLines(profiles))
                if(id.StartsWith("M")) ships.Add(Bake(ctx,"Warships",id.Trim(),high));
            table.ships=ships.ToArray();
            ctx.AddObjectToAsset("Distant rigging",table);
            ctx.SetMainObject(table);
        }

        static HorizonRig.Layout Bake(AssetImportContext ctx,string fleet,string id,float high)
        {
            string path="Assets/Shipwright/Resources/"+fleet+"/";
            string model=path+id+".bytes",rig=path+"Rig/"+id+".bytes";
            ctx.DependsOnSourceAsset(model);
            ctx.DependsOnSourceAsset(rig);
            using var source=new GZipStream(File.OpenRead(model),CompressionMode.Decompress);
            using var input=new BinaryReader(source);
            int count=input.ReadInt32(),near=input.ReadInt32(),far=input.ReadInt32();
            input.ReadInt64(); // texture size and slice count
            float water=input.ReadSingle();
            var cloth=new bool[count];
            CarvelImporter.Movable(rig,count,cloth);
            var v=input.ReadBytes(count*20);
            int[] ix=new int[near+far];
            Buffer.BlockCopy(input.ReadBytes(ix.Length*4),0,ix,0,ix.Length*4);

            // Each bake contains thousands of distinct pieces. Join corners
            // only along the source triangle edges, never by proximity.
            int[] parent=new int[count];
            for(int i=0;i<count;i++) parent[i]=i;
            int Root(int i)
            {
                while(parent[i]!=i) i=parent[i]=parent[parent[i]];
                return i;
            }
            for(int i=0;i<near;i+=3)
            {
                int a=Root(ix[i]);
                parent[Root(ix[i+1])]=a;
                parent[Root(ix[i+2])]=a;
            }
            var lo=new Vector3[count];
            var hi=new Vector3[count];
            var flags=new bool[count];
            for(int i=0;i<count;i++)
            {
                int root=parent[i]=Root(i);
                var p=new Vector3(BitConverter.ToSingle(v,i*20),BitConverter.ToSingle(v,i*20+4),BitConverter.ToSingle(v,i*20+8));
                if(!flags[root]) { lo[root]=hi[root]=p; flags[root]=true; }
                else { lo[root]=Vector3.Min(lo[root],p); hi[root]=Vector3.Max(hi[root],p); }
                cloth[root]|=cloth[i] || v[i*20+15]>=64;
            }

            // Keep the original topology on cloth, shrouds and stays. Weld
            // fittings at the hull as before. Leave off the smallest separate
            // blocks, which otherwise flash as quarter-metre triangles.
            byte[] use=new byte[count];
            for(int i=0;i<count;i++)
            {
                if(parent[i]!=i) continue;
                var size=hi[i]-lo[i];
                float width=Mathf.Max(size.x,Mathf.Max(size.y,size.z));
                if(cloth[i]) use[i]=1;
                else if(width>.62f) use[i]=hi[i].y>water+high ? (byte)1 : (byte)2;
            }
            var detail=new List<int>();
            var runs=new List<int>();
            int total=0;
            for(int i=0;i<count;i++)
                if(use[parent[i]]==1) Include(detail,i,1);
            for(int i=0;i<ix.Length;i+=3)
                if(use[parent[ix[i]]]==(i<near ? 1 : 2))
                {
                    Include(runs,i,3);
                    total+=3;
                }
            if(total==0) throw new InvalidDataException(model);
            return new HorizonRig.Layout {key=fleet+"/Rig/"+id, near=near, far=far, total=total,
                strands=detail.ToArray(), triangles=runs.ToArray()};
        }

        static void Include(List<int> list,int start,int length)
        {
            if(list.Count>0 && list[^2]+list[^1]==start) list[^1]+=length;
            else {list.Add(start);list.Add(length);}
        }
    }
}
