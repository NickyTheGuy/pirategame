using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame
{
    internal sealed partial class WindwardMap
    {
        const int Cell=16, TreeBlock=256;

        IslandFlora flora;
        Transform generated;
        Material distant;
        #if UNITY_EDITOR
        void Replant()
        {
            if(!generated || !Application.isPlaying)return;
            generated.gameObject.SetActive(false);
            foreach(var filter in generated.GetComponentsInChildren<MeshFilter>(true))
                if(filter.gameObject.name=="Canopy block" && meshes.Remove(filter.sharedMesh))Destroy(filter.sharedMesh);
            Destroy(generated.gameObject);
            Destroy(distant);
            Destroy(forestMask);
            DrainTiles();
            UpdateRelief(new Vector3(-100,0,-100));
            forest.Clear();
            queuedBlocks.Clear();warmBlocks.Clear();drawBlocks.Clear();
            tops.Clear();blocks.Clear();farBlocks.Clear();groundCards.Clear();
            ClearPlantMaterials();
            Destroy(lowerCards);
            herbs.Clear();
            idleGround.Clear();
            groundOrigin=new(-9999,-9999,-9999);
            live.Clear();
            lastFlora=new Vector3(-9999,-9999,-9999);
            StartFlora();
        }
        #endif
        struct Plant
        {
            public Vector3 point;
            public float scale, yaw, radius;
            public int type;
            public Quaternion tilt;
        }
        struct Dice
        {
            uint bits;
            public Dice(int x,int z,int seed)
            {
                bits=unchecked((uint)x*0x8da6b343u ^ (uint)z*0xd8163841u ^ (uint)seed*0xcb1ab31fu);
                Next();
            }
            public float Next()
            {
                unchecked
                {
                    bits+=0x9e3779b9u;
                    uint h=bits;
                    h=(h^(h>>16))*0x7feb352du;
                    h=(h^(h>>15))*0x846ca68bu;
                    return ((h^(h>>16))>>8)*(1f/16777216);
                }
            }
            public float Range(float lo,float hi)=>lo+(hi-lo)*Next();
            public int Pick(int count)=>(int)(Next()*count);
        }
        readonly Dictionary<int,List<Plant>> forest=new();
        readonly Dictionary<int,List<Plant>> herbs=new();
        readonly Dictionary<long,GameObject> live=new();
        readonly HashSet<long> wanted=new();
        readonly List<long> expired=new();
        Stack<GameObject>[] stock;
        Vector3 lastFlora=new(-9999,-9999,-9999);
        static int Square(int x,int z)=>x+Width*z;
        static float Ramp(float lo,float hi,float value)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(lo,hi,value));
        float Field(float x,float z,float scale)
        {
            return Mathf.PerlinNoise(41+x/scale+(flora.seed&255),83+z/scale+((flora.seed>>8)&255));
        }

        // Exact triangle heights and gradients, including patch boundaries.
        float Surface(float x,float z,out Vector3 normal)
        {
            int i=(int)(x/Cell),j=(int)(z/Cell);
            float u=x/Cell-i,v=z/Cell-j;
            float a=HeightAt(i,j),b=HeightAt(i+1,j+1);
            float e=u>v ? HeightAt(i+1,j):HeightAt(i,j+1);
            normal=(u>v ? new Vector3(a-e,Cell,e-b):new Vector3(e-b,Cell,a-e)).normalized;
            return a+(b-a)*Mathf.Min(u,v)+(e-a)*Mathf.Abs(u-v);
        }
        bool Protected(float x,float z,float radius)
        {
            foreach(var c in flora.clearings)
                if((x-c.x)*(x-c.x)+(z-c.y)*(z-c.y)<(c.z+radius)*(c.z+radius))return true;
            return false;
        }
        float Nearest(float x,float z,int i,int j,out int neighbour,bool skipSelf=false)
        {
            float best=100;
            neighbour=-1;
            for(int v=j-1;v<=j+1;v++)
            for(int u=i-1;u<=i+1;u++)
                if(forest.TryGetValue(Square(u,v),out var list))
                foreach(var tree in list)
                {
                    float dx=x-tree.point.x,dz=z-tree.point.z;
                    if(skipSelf && dx==0 && dz==0)continue;
                    float d=Mathf.Sqrt(dx*dx+dz*dz)-tree.radius;
                    if(d<best){best=d;neighbour=tree.type;}
                }
            return best;
        }
        static void AddPlant(Dictionary<int,List<Plant>> map,int key,Plant item)
        {
            if(!map.TryGetValue(key,out var list))map.Add(key,list=new List<Plant>(4));
            list.Add(item);
        }
        Texture2D forestMask;
        // The bottom grid is 16 m. Sample out to 128 m in eight directions,
        // weighting open easterly fetch. Low inland valleys can still be sheltered.
        void Exposure(int i,int j,out float shore,out float salt)
        {
            shore=salt=0;
            for(int a=0;a<8;a++)
            {
                float x=Mathf.Cos(a*Mathf.PI/4),z=Mathf.Sin(a*Mathf.PI/4);
                for(int r=1;r<=8;r++)
                {
                    int u=Mathf.Clamp(i+Mathf.RoundToInt(x*r),0,Width-1);
                    int v=Mathf.Clamp(j+Mathf.RoundToInt(z*r),0,Height-1);
                    if(HeightAt(u,v)>0)continue;
                    float reach=1-(r-1)*.125f;
                    shore=Mathf.Max(shore,reach);
                    salt+=reach*(1+.67f*x+.29f*z)*.125f;
                    break;
                }
            }
        }
        void GrowCanopy(int i,int j)
        {

            float minUp=Mathf.Cos(flora.maximumSlope*Mathf.Deg2Rad);
            Exposure(i,j,out float sea,out float salt);
            for(int k=0;k<26;k++)
            {
                var dice=new Dice(i,j,unchecked(flora.seed+7331*k));
                float x=(i+dice.Next())*Cell,z=(j+dice.Next())*Cell;
                float h=Surface(x,z,out var n);
                if(h<flora.highWater+.55f||n.y<minUp)continue;
                float moisture=Field(x,z,173), grove=Field(x,z,38);
                float shore=(1-Ramp(3,13,h))*(.26f+.74f*sea);
                float inland=Ramp(2,6,h);
                float shelter=Ramp(.29f,.565f,.46f*moisture+.54f*grove-.12f*salt-.08f*n.x);
                float density=(.009f+.99f*shelter)*Mathf.Lerp(.49f,1,inland)*Ramp(flora.highWater+.55f,flora.highWater+2.2f,h);
                if(dice.Next()>=density*flora.canopy)continue;
                bool palm=dice.Next()<Mathf.Lerp(.038f,.94f,shore)*(.65f+.65f*Field(z,x,78));
                if(!palm && h<3.8f)continue;
                int type=palm ? 10+dice.Pick(10):dice.Pick(10);
                if(!palm && h>12 && shelter>.75f && dice.Next()<.4f)type=dice.Next()<.5f?3:8;
                float scale=dice.Range(.72f,1.17f)*Mathf.Lerp(.83f,1.05f,shelter);
                float radius=(palm?1.81f:Mathf.Clamp(flora.spans[type]*.167f,1.52f,2.94f))*scale;
                if(Protected(x,z,radius)||Nearest(x,z,i,j,out _)<radius)continue;
                float yaw=dice.Next()*360;
                float span=scale*(palm?.32f:flora.spans[type]*.098f);
                float low=h;
                for(int s=0;s<8;s++)
                {
                    float a=s*.78539816f;
                    low=Mathf.Min(low,Surface(x+span*Mathf.Cos(a),z+span*Mathf.Sin(a),out _));
                }
                if(low<flora.highWater)continue;
                var tree=new Plant{point=new Vector3(x,low-.055f,z),yaw=yaw,scale=scale,type=type,radius=radius,tilt=Quaternion.identity};
                AddPlant(forest,Square(i,j),tree);
            }
        }
        // Resolve GPU resources once during loading, before a previously unseen
        // species or detail level can trigger its first upload mid-turn.
        static bool paletteReady;
        void PreparePalette()
        {
            if(paletteReady||!Application.isPlaying)return;
            var sources=new HashSet<Material>();
            var geometry=new HashSet<Mesh>();
            var images=new HashSet<Texture>();
            foreach(var prefab in flora.models)
            {
                if(!prefab)continue;
                foreach(var filter in prefab.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mesh=filter.sharedMesh;
                    if(!mesh||!geometry.Add(mesh)||mesh.vertexCount==0)continue;
                    for(int i=0;i<mesh.vertexBufferCount;i++)mesh.GetNativeVertexBufferPtr(i);
                    mesh.GetNativeIndexBufferPtr();
                }
                foreach(var renderer in prefab.GetComponentsInChildren<MeshRenderer>(true))
                foreach(var mat in renderer.sharedMaterials)
                {
                    if(!mat||!sources.Add(mat))continue;
                    foreach(int id in mat.GetTexturePropertyNameIDs())
                    {
                        var tex=mat.GetTexture(id);
                        if(tex&&images.Add(tex))tex.GetNativeTexturePtr();
                    }
                }
            }
            paletteReady=true;
            Debug.Log($"Prepared vegetation GPU resources for {geometry.Count} meshes and {images.Count} textures");
        }
        void StartFlora()
        {
            flora=Resources.Load<IslandFlora>("WindwardFlora");
            #if UNITY_EDITOR
            if(UnityEditor.SessionState.GetBool("HardwoodProof",false)||UnityEditor.SessionState.GetBool("CoastalPalmProof",false)||UnityEditor.SessionState.GetBool("ShoreGrassProof",false))
                flora=null;
            #endif
            if(!flora || !flora.cards || flora.models.Length!=62)
            {
                flora=null;
                PlaceSanTelmoPalms();
                return;
            }
            var timer=System.Diagnostics.Stopwatch.StartNew();
            generated=new GameObject("Generated island vegetation").transform;
            generated.SetParent(land,false);
            PreparePalette();
            stock=new Stack<GameObject>[flora.models.Length];
            for(int i=0;i<stock.Length;i++)stock[i]=new Stack<GameObject>();
            distant=new Material(flora.cards);
            for(int z=1;z<Height-2;z++)
            for(int x=1;x<Width-2;x++)
            {
                if(HeightAt(x,z)<flora.highWater && HeightAt(x+1,z)<flora.highWater &&
                   HeightAt(x,z+1)<flora.highWater && HeightAt(x+1,z+1)<flora.highWater)continue;
                GrowCanopy(x,z);
            }
            // Interpolate occupancy onto the same vertices as the terrain.
            var shade=new byte[Width*Height];
            lowerCards=new Material(flora.cards);
            lowerCards.mainTexture=Resources.Load<Texture2D>("GroundCards");
            int palmsCount=0,total=0;
            foreach(var list in forest.Values)foreach(var t in list)
            {
                int block=Square((int)t.point.x/TreeBlock,(int)t.point.z/TreeBlock);
                AddPlant(blocks,block,t);
                tops.TryGetValue(block,out float top);
                tops[block]=Mathf.Max(top,t.point.y+flora.spans[t.type]*t.scale+3);
                total++; if(t.type>=10)palmsCount++;
                float u=t.point.x/Cell,v=t.point.z/Cell;
                for(int a=(int)u;a<=(int)u+1;a++)
                for(int b=(int)v;b<=(int)v+1;b++)
                {
                    int at=Square(a,b);
                    float influence=(1-Mathf.Abs(u-a))*(1-Mathf.Abs(v-b));
                    shade[at]=(byte)Mathf.Min(255,shade[at]+Mathf.RoundToInt(influence*(t.type>=10?39:78)));
                }
            }
            forestMask=new Texture2D(Width,Height,TextureFormat.R8,false,true){wrapMode=TextureWrapMode.Clamp};
            forestMask.SetPixelData(shade,0);
            forestMask.Apply(false,true);
            coast.SetTexture("_ForestCover",forestMask);
            coast.SetFloat("_HasCanopy",1);

            #if UNITY_EDITOR
            flora.replant=Replant;
            flora.treeCount=total;
            #endif
            Debug.Log($"Windward vegetation seed {flora.seed}, {total} trees ({palmsCount} palms) in {blocks.Count} blocks, {timer.ElapsedMilliseconds} ms");
        }
        readonly Stack<GameObject> idleGround=new();
        Vector3[] vertices,atlas;
        Vector4[] offsets;
        int[] indices;
        GameObject CanopyPatch(List<Plant> trees,bool small)
        {
            int count=trees.Count;
            if(small)foreach(var t in trees)if(t.type>=38&&t.type<50)count--;
            if(count==0)return null;
            if(vertices==null||vertices.Length<count*4)
            {
                int capacity=Mathf.NextPowerOfTwo(count);
                vertices=new Vector3[capacity*4];
                atlas=new Vector3[capacity*4];
                offsets=new Vector4[capacity*4];
                indices=new int[capacity*6];
            }
            int v=0,f=0;
            foreach(var tree in trees)
            {
                if(small&&tree.type>=38&&tree.type<50)continue;
                int index=small?SpriteIndex(tree.type):tree.type;
                int cols=small?6:5,rows=small?5:4;
                float span=(small?plantWidths[index]:flora.spans[index])*tree.scale;
                for(int k=0;k<4;k++)
                {
                    float u=k%2,w=k/2;
                    vertices[v+k]=tree.point;
                    atlas[v+k]=new Vector3((index%cols+u)/cols,(index/cols+w)/rows,tree.yaw/360f);
                    offsets[v+k]=new Vector4((u-.5f)*span,(w-(small?.06f:.01f))*span,NearLimit(tree),small?(tree.type<28?-170:tree.type<38?-140:-110):(.77f+.14f*tree.scale));
                }
                indices[f++]=v;indices[f++]=v+1;indices[f++]=v+2;
                indices[f++]=v+2;indices[f++]=v+1;indices[f++]=v+3;
                v+=4;
            }
            if(v==0)return null;
            var recycled=small&&idleGround.Count>0?idleGround.Pop():null;
            var mesh=recycled?recycled.GetComponent<MeshFilter>().sharedMesh:new Mesh{name="Canopies"};
            if(recycled)mesh.Clear();
            else if(small)mesh.MarkDynamic();
            mesh.SetVertices(vertices,0,v);
            mesh.SetUVs(0,atlas,0,v);
            mesh.SetTriangles(indices,0,f,0);
            mesh.SetUVs(1,offsets,0,v);
            var bounds=mesh.bounds;
            bounds.Expand(small?12:50);
            mesh.bounds=bounds;
            if(recycled){recycled.SetActive(true);return recycled;}
            if(!small)mesh.UploadMeshData(true);
            meshes.Add(mesh);
            var patch=new GameObject("Canopy block");
            patch.transform.SetParent(generated,false);
            patch.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=patch.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=small?lowerCards:distant;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            return patch;
        }
        readonly int[] palmDebris={1,3,5,9};
        // Index ranges follow the palette in IslandFloraBuilder.
        List<Plant> Ground(int i,int j)
        {
            var result=new List<Plant>();

            if(HeightAt(i,j)<1 && HeightAt(i+1,j)<1 && HeightAt(i,j+1)<1 && HeightAt(i+1,j+1)<1)return result;
            for(int k=0;k<322;k++)
            {
                var dice=new Dice(i,j,unchecked((flora.seed^71381)+5021*k));
                float x=(i+dice.Next())*Cell,z=(j+dice.Next())*Cell;
                float y=Surface(x,z,out var n);
                if(y<flora.highWater || n.y<Mathf.Max(.9f,Mathf.Cos(flora.maximumSlope*Mathf.Deg2Rad)) || Protected(x,z,.8f))continue;
                float near=Nearest(x,z,i,j,out int tree);
                float distance=near+(tree<10?2.62f:1.65f);
                float shade=1-Ramp(-.5f,3.8f,near);
                float dune=1-Ramp(3,7,y);
                float green=Ramp(flora.highWater,flora.highWater+1.9f,y);
                float patch=Ramp(.27f,.68f,.64f*Field(x,z,7)+.36f*Field(x,z,41));
                float size=dice.Range(.65f,1.24f);
                int type;
                if(k<25)
                {
                    if(distance<1.3f || dice.Next()>=flora.bushes*green*patch*(.67f+.27f*shade))continue;
                    type=20+(dice.Next()<dune ? dice.Pick(3):dice.Pick(8));
                }
                else if(k<122)
                {
                    if(distance<.63f || dice.Next()>=flora.groundCover*green*(.14f+patch)*(.24f+1.68f*shade)*(1-.69f*dune))continue;
                    if(k>=89)size*=dice.Range(.4f,.76f);
                    type=28+(dice.Next()<.68f ? Mathf.Clamp((int)(Field(x,z,13)*18)-4,0,9) : dice.Pick(10));
                }
                else if(k<218)
                {
                    if(dice.Next()>=flora.debris*(.012f+1.28f*shade*shade)*(.35f+.65f*green))continue;
                    type=38+dice.Pick(12);
                    if(tree>=10 && dice.Next()<.68f)type=38+palmDebris[dice.Pick(4)];
                    else if(tree<10 && (type==41||type==43||type==47))type=38;
                }
                else
                {
                    if(distance<.7f || dice.Next()>=flora.groundCover*(.09f+patch)*green*(1-.37f*shade))continue;
                    type=50+(dice.Next()<dune?dice.Pick(6):dice.Pick(12));
                }
                int clump=type>=50?4+dice.Pick(5):type<28?1+dice.Pick(3):type<38?2+dice.Pick(4):1;
                for(int m=0;m<clump;m++)
                {
                    float px=x,pz=z;
                    if(m>0)
                    {
                        px+=dice.Range(-1.4f,1.4f);pz+=dice.Range(-1.4f,1.4f);
                        if(px<i*Cell||px>=(i+1)*Cell||pz<j*Cell||pz>=(j+1)*Cell||Protected(px,pz,.8f))continue;
                    }
                    float h=Surface(px,pz,out var up);
                    if(h<flora.highWater||up.y<Mathf.Max(.9f,Mathf.Cos(flora.maximumSlope*Mathf.Deg2Rad)))continue;
                    if(m>0 && Nearest(px,pz,i,j,out _)<(type>=28?-1.61f:-1.12f))continue;
                    float r=type<28?.7f:type<38?.36f*Mathf.Min(1,size):type<50?.09f:.15f;
                    bool open=true;
                    foreach(var item in result)
                    {
                        float dx=px-item.point.x,dz=pz-item.point.z;
                        float separation=(r+item.radius)*.81f;
                        if(dx*dx+dz*dz<separation*separation){open=false;break;}
                    }
                    if(!open)continue;
                    float sink=type<38?.039f:type<50?.003f:.016f;
                    result.Add(new Plant{point=new Vector3(px,Bed(px,pz)-sink,pz),type=type,radius=r,scale=size*dice.Range(.84f,1.12f),
                        tilt=Quaternion.FromToRotation(Vector3.up,type<28?Vector3.Lerp(Vector3.up,up,.46f):up),yaw=dice.Next()*360});
                }
            }
            // Low shoots in the gaps around hardwood bases, with occasional bare trunks.
            if(forest.TryGetValue(Square(i,j),out var canopy))
            foreach(var trunk in canopy)
            {
                if(trunk.type>=10)continue;
                var dice=new Dice((int)(trunk.point.x*10),(int)(trunk.point.z*10),flora.seed);
                if(dice.Next()>.76f*flora.groundCover)continue;
                float angle=dice.Next()*6.28f;
                for(int k=0;k<12;k++)
                {
                    float a=angle+dice.Range(-1.45f,1.45f);
                    float r=dice.Range(.68f,1.82f)*trunk.scale;
                    float x=trunk.point.x+r*Mathf.Cos(a),z=trunk.point.z+r*Mathf.Sin(a);
                    if(Surface(x,z,out var n)<flora.highWater||n.y<Mathf.Max(.9f,Mathf.Cos(flora.maximumSlope*Mathf.Deg2Rad))||Protected(x,z,.4f))continue;
                    var p=new Vector3(x,Bed(x,z)-.019f,z);
                    bool clear=true;
                    foreach(var prior in result)if((prior.point-p).sqrMagnitude<.068f){clear=false;break;}
                    if(clear)result.Add(new Plant{point=p,type=k%3==0?28+dice.Pick(10):50+dice.Pick(12),
                        tilt=Quaternion.FromToRotation(Vector3.up,n),yaw=dice.Next()*360,scale=dice.Range(.33f,.67f),radius=.15f});
                }
            }
            return result;
        }

        readonly List<MeshRenderer> plantRenderers=new(4);
        MaterialPropertyBlock properties;
        readonly Dictionary<Material,Material> plantMaterials=new();
        void ClearPlantMaterials()
        {
            foreach(var mat in plantMaterials.Values)Destroy(mat);
            plantMaterials.Clear();
        }
        void SetupPlant(GameObject go,int type)
        {
            var group=go.GetComponent<LODGroup>();
            var levels=group.GetLODs();
            group.fadeMode=LODFadeMode.CrossFade;
            group.animateCrossFading=false;
            for(int l=0;l<levels.Length-1;l++){
                levels[l].screenRelativeTransitionHeight*=type<20?.59f:.45f;
                levels[l].fadeTransitionWidth=.34f;
            }
            levels[levels.Length-1].screenRelativeTransitionHeight=.0001f;
            group.SetLODs(levels);
            if(type<20)return;
            // Keep the SRP batcher for all ground species. Their imported mesh
            // transforms have the same 100x FBX unit conversion.
            go.GetComponentsInChildren<MeshRenderer>(true,plantRenderers);
            foreach(var r in plantRenderers)
            {
                if(type>=38)r.shadowCastingMode=ShadowCastingMode.Off;
                var src=r.sharedMaterial;
                if(!plantMaterials.TryGetValue(src,out var mat))
                {
                    mat=new Material(src);
                    mat.SetFloat("_PlantRange",-NearLimit(new Plant{type=type,scale=1}));
                    plantMaterials.Add(src,mat);
                }
                r.sharedMaterial=mat;
            }
        }
        int poolCursor;
        void PrimePool()
        {
            // Refill one spare at a time during quiet frames, never a whole
            // arc of objects on the first turn into a dense grove.
            for(int i=0;i<stock.Length;i++)
            {
                int type=poolCursor++%stock.Length;
                if(stock[type].Count>=(type<20?5:12))continue;
                var go=Instantiate(flora.models[type],generated,false);
                go.SetActive(false);
                SetupPlant(go,type);
                stock[type].Push(go);
                break;
            }
        }
        void Activate(long id,Plant plant)
        {
            wanted.Add(id);
            if(live.ContainsKey(id))return;
            int type=plant.type;
            bool fresh=stock[type].Count==0;
            var go=fresh?Instantiate(flora.models[type],generated,false):stock[type].Pop();
            go.transform.localPosition=plant.point;
            go.transform.localRotation=plant.tilt*Quaternion.Euler(0,plant.yaw,0);
            go.transform.localScale=Vector3.one*plant.scale;
            if(fresh)SetupPlant(go,type);
            if(type>=20){go.SetActive(true);live.Add(id,go);return;}
            go.GetComponentsInChildren<MeshRenderer>(true,plantRenderers);
            if(properties==null)properties=new MaterialPropertyBlock();
            properties.Clear();
            properties.SetFloat("_PlantRange",NearLimit(plant));
            var p=plant.point;
            float height=0;
            Vector3 normal=Vector3.up;
            if(type<10)height=Surface(p.x,p.z,out normal);
            else if(type<20)
            {
                properties.SetFloat("_WindDelay",.14f*p.z-.08f*p.x);
                properties.SetFloat("_CrownHeight",plant.scale*Crown[type-10]);
            }
            foreach(var renderer in plantRenderers)
            {
                if(type<10)
                {
                    var slope=new Vector3(-normal.x,0,-normal.z)/normal.y;
                    Matrix4x4 basis=land.worldToLocalMatrix*renderer.localToWorldMatrix;
                    Vector3 g=basis.transpose.MultiplyVector(slope);
                    properties.SetVector("_RootGrade",new Vector4(g.x,g.y,g.z,height-p.y-.067f));
                }
                renderer.SetPropertyBlock(properties);
            }
            go.SetActive(true);
            live.Add(id,go);
        }
        readonly float[] Crown={7.4f,4.1f,7.3f,11f,3f,5.3f,7.1f,8.2f,10.2f,11.8f};
        readonly List<int> oldCells=new();
        Camera vegetationEye;
    }
}
