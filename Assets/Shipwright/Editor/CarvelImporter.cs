using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEditor.AssetImporters;
using UnityEngine;
using static UnityEngine.Mathf;
using static PirateGame.Shipwright.ShipFinishImporter;

namespace PirateGame.Shipwright
{
    // One shared, seamless material sample and one small deck light map per
    // fitted rig. No extra hull meshes, lights or shadow cameras at sea.
    [ScriptedImporter(3,"carvel")]
    sealed class CarvelImporter : ScriptedImporter
    {
        const string Root="Assets/Shipwright/Resources/";
        const int Width=192, Length=576;
        const float Texels=9.6f;

        public override void OnImportAsset(AssetImportContext ctx)
        {
            var salt=Grain(int.Parse(File.ReadAllText(ctx.assetPath)));
            ctx.AddObjectToAsset("Brightwork",salt);
            ctx.SetMainObject(salt);

            // Same order as the water profiles. The Jackal and the three
            // original patrol FBXs have their own fitted trim and decking.
            const string list="Assets/Resources/Planking.waterlines";
            const string roster=Root+"Dock/Roster.json";
            const string plans=Root+"Warships/Plans.json";
            ctx.DependsOnSourceAsset(list);
            ctx.DependsOnSourceAsset(roster);
            ctx.DependsOnSourceAsset(plans);
            foreach(string part in new[]{"DeckShadeSource","DeckJoinery","DeckCarving","HullFinish","GreatCabin","CabinLights",
                "PortCarving","HullCourses","Editor/StrakeReader","Figureheads","NavalHeads",
                "PirateHeads","SternCarving","WindowReveals","TopCleats","CounterSupports","SparJaws"})
                ctx.DependsOnSourceAsset("Assets/Shipwright/"+part+".cs");
            var keys=File.ReadAllLines(list);
            var fittings=new DeckShadeSource(File.ReadAllText(roster),File.ReadAllText(plans));
            var contacts=new Texture2DArray(Width,Length,keys.Length,TextureFormat.RGBA32,false,true)
                { name="Deck contact shade", wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear };
            for(int slot=0;slot<keys.Length;slot++)
            {
                string key=slot<3 ? "B"+(slot+1) : keys[slot].Trim();
                var pixels=new byte[Width*Length*4];
                if(key!="RedJackal")
                {
                    bool player=key[0]=='P';
                    int tier=key[1]-'0';
                    float quarter=player ? fittings.QuarterHeight(tier) : 2.44f;
                    var levels=new[]{player ? -2.49f : -2.44f,0,quarter,player ? 2*quarter : -4.88f};
                    string folder=Root+(player || slot<3 ? "Dock/" : "Warships/");
                    Bake(ctx,folder,key,levels,pixels,slot<3 || key[0]=='M' ? null : fittings);
                }
                contacts.SetPixelData(pixels,0,slot);
            }
            contacts.Apply(false,true);
            ctx.AddObjectToAsset("Deck shade",contacts);
        }

        static Texture2D Grain(int seed)
        {
            const int size=1024;
            var data=new Color32[size*size];
            var height=new float[size*size];
            for(int y=0,i=0;y<size;y++)
            for(int x=0;x<size;x++,i++)
            {
                float u=x/(float)size,v=y/(float)size;
                float split=Noise(u,v,28,460,seed+3);
                float tooth=Noise(u,v,480,365,seed+11);
                float splitEdge=Clamp01(-split*2.8f-1.21f)*Clamp01(.6f+tooth);
                float grain=Timber(u,v,seed)-.919f+.022f*tooth+.032f*split-.15f*splitEdge;
                float wear=.24f*Noise(u,v,5,4,seed+1)+.138f*Noise(u,v,18,19,seed+4)
                    +.115f*Noise(u,v,74,68,seed+8)+.068f*Noise(u,v,179,212,seed+6)+.116f*tooth;
                height[i]=grain-.045f*Clamp01(3*wear);
                data[i]=new Color(.5f+2.4f*grain,.5f+wear,0,0);
            }
            // Pack grain and flaking paint in RG, the two relief slopes in BA.
            for(int y=0,i=0;y<size;y++)
            for(int x=0;x<size;x++,i++)
            {
                float left=height[y*size+(x+size-1)%size], right=height[y*size+(x+1)%size];
                float above=height[(y+size-1)%size*size+x], below=height[(y+1)%size*size+x];
                data[i].b=(byte)Clamp(128+740*(left-right),0,255);
                data[i].a=(byte)Clamp(128+670*(above-below),0,255);
            }
            var map=new Texture2D(size,size,TextureFormat.RGBA32,true,true)
                {name="Brightwork",filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Repeat,anisoLevel=4};
            map.SetPixelData(data,0);
            map.Apply(true,true);
            return map;
        }

        // Skip every moving span of FleetRig, including the carriages and
        // breeching. Their contact must leave the planks when the guns run in.
        internal static bool[] Movable(string path,int count,bool[] cloth=null)
        {
            var moving=new bool[count];
            using var rig=new BinaryReader(File.OpenRead(path));
            if(rig.ReadInt32()!=count) throw new InvalidDataException(path);
            int rows=rig.ReadInt32();
            for(int row=0;row<rows;row++)
            {
                int start=rig.ReadInt32(),n=rig.ReadInt32(),part=rig.ReadByte();
                rig.BaseStream.Position+=9;
                if(part==101)
                {
                    int edits=rig.ReadInt32();
                    rig.BaseStream.Position+=12L*edits;
                }
                else if(part>=200) rig.BaseStream.Position+=2*n;
                else if(part>=149) rig.BaseStream.Position+=part>=150 && part<170 ? 12 : 8;
                Array.Fill(moving,true,start,n);
                if(cloth!=null && part>=110) Array.Fill(cloth,true,start,n);
            }
            return moving;
        }

        static void Bake(AssetImportContext ctx,string root,string key,float[] floors,byte[] pixels,DeckShadeSource fittings)
        {
            string model=root+key+".bytes", rig=root+"Rig/"+key+".bytes";
            ctx.DependsOnSourceAsset(model);
            ctx.DependsOnSourceAsset(rig);
            using var raw=new GZipStream(File.OpenRead(model),CompressionMode.Decompress);
            using var input=new BinaryReader(raw);
            int count=input.ReadInt32(),indices=input.ReadInt32();
            var moving=Movable(rig,count);
            int far=input.ReadInt32(),size=input.ReadInt32(),layers=input.ReadInt32();
            float water=input.ReadSingle();
            var geometry=input.ReadBytes(count*20);
            var v=new Vector3[count];
            for(int i=0;i<count;i++)
                v[i]=new Vector3(BitConverter.ToSingle(geometry,i*20)*Texels+Width*.5f,
                    BitConverter.ToSingle(geometry,i*20+4),BitConverter.ToSingle(geometry,i*20+8)*Texels+Length*.5f);
            var tri=input.ReadBytes(indices*4);
            Vector3[] pieces=null;
            List<int> corners=null;
            if(fittings!=null)
            {
                ctx.AddObjectToAsset(key,StrakeReader.Read(key,geometry,tri,input,far,size,layers,water));
                fittings.Carve(key,out pieces,out corners);
                for(int i=0;i<pieces.Length;i++)
                {
                    pieces[i].x=pieces[i].x*Texels+Width*.5f;
                    pieces[i].z=pieces[i].z*Texels+Length*.5f;
                }
            }
            var distance=new float[Width*Length];
            for(int floor=0;floor<floors.Length;floor++)
            {
                Array.Fill(distance,25f);
                float low=floors[floor]+.071f, high=low+.31f;
                void Section(Vector3 a,Vector3 b,Vector3 c,bool carving)
                {
                    if(a.y>b.y) (a,b)=(b,a);
                    if(b.y>c.y) (b,c)=(c,b);
                    if(a.y>b.y) (a,b)=(b,a);
                    if(c.y<low || a.y>=high) return;
                    // Only the contact slice on fixed carving. Stay above rugs
                    // and thresholds, and ignore rails rising from a deck below.
                    if(carving && a.y<floors[floor]-.001f) return;
                    if(a.y<low) Trace(a,b,c,low,carving ? 1.15f : 0,distance,carving);
                    if(!carving && c.y>=high) Trace(a,b,c,high,1.52f,distance);
                }
                for(int j=0;j<tri.Length;j+=12)
                {
                    int i=BitConverter.ToInt32(tri,j);
                    if(!moving[i]) Section(v[i],v[BitConverter.ToInt32(tri,j+4)],v[BitConverter.ToInt32(tri,j+8)],false);
                }
                if(corners!=null)
                    for(int j=0;j<corners.Count;j+=3)
                        Section(pieces[corners[j]],pieces[corners[j+1]],pieces[corners[j+2]],true);
                // Two passes of a chamfer distance transform give a narrow
                // dense contact edge and a second, diffuse bounce falloff.
                for(int sign=1;sign>=-1;sign-=2)
                for(int z=sign>0 ? 1 : Length-2;z>0 && z<Length-1;z+=sign)
                for(int x=sign>0 ? 1 : Width-2;x>0 && x<Width-1;x+=sign)
                {
                    int p=z*Width+x,q=p-sign*Width;
                    distance[p]=Min(distance[p],Min(1+Min(distance[p-sign],distance[q]),
                        1.4142f+Min(distance[q-1],distance[q+1])));
                }
                for(int i=0;i<distance.Length;i++)
                {
                    float d=distance[i];
                    pixels[4*i+floor]=(byte)(255*(.62f*Exp(-d*.9f)+.38f*Exp(-d*.27f)));
                }
            }
        }

        static void Trace(Vector3 a,Vector3 b,Vector3 c,float y,float bias,float[] distance,bool soft=false)
        {
            var start=Vector3.Lerp(a,c,InverseLerp(a.y,c.y,y));
            var end=b.y>y ? Vector3.Lerp(a,b,InverseLerp(a.y,b.y,y)) : Vector3.Lerp(b,c,InverseLerp(b.y,c.y,y));
            int steps=Max(1,CeilToInt((end-start).magnitude*(soft ? 2 : 1)));
            for(int j=0;j<=steps;j++)
            {
                var p=Vector3.Lerp(start,end,j/(float)steps);
                // Thin feet can straddle a texel. Seed the four nearest centres
                // with their true distance, keeping the stronger hull contact.
                if(soft)
                {
                    int left=FloorToInt(p.x-.5f), back=FloorToInt(p.z-.5f);
                    for(int row=back;row<=back+1;row++)
                    for(int col=left;col<=left+1;col++)
                    {
                        if(col<0 || col>=Width || row<0 || row>=Length) continue;
                        float dx=col+.5f-p.x,dz=row+.5f-p.z;
                        int index=row*Width+col;
                        distance[index]=Min(distance[index],bias+Sqrt(dx*dx+dz*dz));
                    }
                    continue;
                }
                int x=FloorToInt(p.x), z=FloorToInt(p.z);
                if(x<0 || x>=Width || z<0 || z>=Length) continue;
                distance[z*Width+x]=Min(distance[z*Width+x],bias);
            }
        }
    }
}
