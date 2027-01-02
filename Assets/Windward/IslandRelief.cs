using UnityEngine;
using System.Collections.Generic;
using UnityEngine.Rendering;
using System.Threading.Tasks;

namespace PirateGame
{
    internal sealed partial class WindwardMap
    {
        // A finer triangulation of the same chart diagonals, centred on the viewer.
        const int Steps=128;
        const float Step=8f/Steps;
        Material fragmentsMaterial;
        #if UNITY_EDITOR
        Vector3 shellFocus,rootFocus;
        #endif
        readonly Dictionary<Vector2Int,GameObject> reliefTiles=new();
        readonly Stack<GameObject> spareTiles=new();
        readonly List<Vector2Int> staleTiles=new();
        // A single worker produces numeric buffers only. Unity objects are
        // created on the main thread, at most one tile per rendered frame.
        // One producer, one staging buffer. Mesh upload copies into native
        // storage before the next task starts, including after a teleport.
        readonly ReliefData tileBuffer=new();
        Task<ReliefData> nextTile;
        Vector2Int pendingTile;
        sealed class ReliefData
        {
            public Vector3[] vertices;
            public Vector2[] uv;
            public Vector3[] chartNormals, normals;
            public int[] indices;
            public Color32[] contact;
            public BeachMesh bits;
            #if UNITY_EDITOR
            public Vector3 shell;
            #endif
        }
        void DrainTiles()
        {
            foreach(var job in preparing.Values)job.GetAwaiter().GetResult();
            preparing.Clear();
            pendingGround.Clear();
            if(nextTile!=null)nextTile.GetAwaiter().GetResult();
            nextTile=null;
        }
        float Relief(float x,float z)
        {
            float hollow=Ramp(.54f,.81f,Field(x,z,.51f));
            return .061f*(Field(x,z,1.19f)-.5f)+.029f*(Field(z,x,.22f)-.5f)
                +.013f*(Field(x,z,.099f)-.5f)-.053f*hollow;
        }
        float Bed(float x,float z)
        {
            float a=Mathf.Floor(x/Step)*Step,b=Mathf.Floor(z/Step)*Step;
            float u=(x-a)/Step,v=(z-b)/Step;
            float h=Relief(a,b),k=Relief(a+Step,b+Step);
            float mid=u>v?Relief(a+Step,b):Relief(a,b+Step);
            return Surface(x,z,out _)+h+(k-h)*Mathf.Min(u,v)+(mid-h)*Mathf.Abs(u-v);
        }
        // Populate the initial footprint before the first presented frame.
        // Use independent staging data per worker, then resume single tile updates.
        void PrimeRelief(Vector3 view)
        {
            if(nextTile!=null||reliefTiles.Count!=0||view.x<32||view.z<32||view.x>East-32||view.z>North-32||
               Mathf.Abs(view.y-Surface(view.x,view.z,out _))>=18)return;
            if(!fragmentsMaterial)fragmentsMaterial=new Material(Resources.Load<Shader>("WindwardDebris"));
            int x=Mathf.RoundToInt(view.x/8),z=Mathf.RoundToInt(view.z/8);
            var tiles=new ReliefData[36];
            Parallel.For(0,tiles.Length,new ParallelOptions{MaxDegreeOfParallelism=6},k=>
                tiles[k]=PrepareRelief(x-3+k%6,z-3+k/6,new ReliefData()));
            for(int k=0;k<tiles.Length;k++)
            {
                var p=new Vector2Int(x-3+k%6,z-3+k/6);
                reliefTiles.Add(p,UploadRelief(tiles[k],p.x,p.y));
            }
        }
        void UpdateRelief(Vector3 view)
        {
            int i=Mathf.RoundToInt(view.x/8),j=Mathf.RoundToInt(view.z/8);
            bool on=i>=2&&j>=2&&i<(Width-1)*2-2&&j<(Height-1)*2-2
                && Mathf.Abs(view.y-Surface(view.x,view.z,out _))<18;
            if(nextTile!=null&&nextTile.IsCompleted)
            {
                var data=nextTile.GetAwaiter().GetResult();
                nextTile=null;
                if(on&&Mathf.Abs(pendingTile.x-i)<=3&&Mathf.Abs(pendingTile.y-j)<=3)
                    reliefTiles.Add(pendingTile,UploadRelief(data,pendingTile.x,pendingTile.y));
            }
            staleTiles.Clear();
            foreach(var pair in reliefTiles)
            {
                var p=pair.Key;
                if(on&&p.x>=i-3&&p.x<i+3&&p.y>=j-3&&p.y<j+3)continue;
                pair.Value.SetActive(false);
                spareTiles.Push(pair.Value);
                staleTiles.Add(p);
            }
            foreach(var p in staleTiles)reliefTiles.Remove(p);
            if(!on){coast.SetVector("_NearBed",Vector4.zero);return;}
            if(!fragmentsMaterial)fragmentsMaterial=new Material(Resources.Load<Shader>("WindwardDebris"));
            float missing=24;
            Vector2Int nearest=default;
            for(int y=j-3;y<j+3;y++)for(int x=i-3;x<i+3;x++)
            {
                if(x<1||y<1||x>=2*(Width-1)-1||y>=2*(Height-1)-1)continue;
                var key=new Vector2Int(x,y);
                if(reliefTiles.ContainsKey(key))continue;
                float dx=Mathf.Max(0,Mathf.Abs(x*8+4-view.x)-4);
                float dz=Mathf.Max(0,Mathf.Abs(y*8+4-view.z)-4);
                float d=Mathf.Sqrt(dx*dx+dz*dz);
                if(d<missing){missing=d;nearest=key;}
            }
            // Never clip away the underlying chart until its replacement exists.
            float radius=Mathf.Clamp(missing-.1f,0,16f);
            coast.SetVector("_NearBed",new Vector4(view.x,view.z,radius,0));
            fragmentsMaterial.SetVector("_NearBed",new Vector4(view.x,view.z,radius,0));
            if(nextTile==null&&missing<24)
            {
                pendingTile=nearest;
                nextTile=Task.Run(()=>PrepareRelief(nearest.x,nearest.y,tileBuffer));
            }
        }
        ReliefData PrepareRelief(int tx,int tz,ReliefData data)
        {
            const int stride=Steps+1;
            float ox=tx*8,oz=tz*8;
            var v=data.vertices??new Vector3[stride*stride];
            var uv=data.uv??new Vector2[v.Length];
            // The 8 m tiles align with the same diagonal as the 16 m chart.
            var cn=data.chartNormals??=new Vector3[v.Length];
            int gx=tx/2,gz=tz/2;
            var sw=ChartNormal(gx,gz);
            var ne=ChartNormal(gx+1,gz+1);
            var se=ChartNormal(gx+1,gz);
            var nw=ChartNormal(gx,gz+1);
            var t=data.indices??new int[Steps*Steps*6];
            int f=0;
            for(int j=0;j<=Steps;j++)for(int i=0;i<=Steps;i++)
            {
                float x=ox+Step*i,z=oz+Step*j;
                int k=i+j*stride;
                float h=Relief(x,z);
                v[k]=new Vector3(x,Surface(x,z,out _)+h,z);
                uv[k]=new Vector2(1,h);
                float a=x/Cell-gx,b=z/Cell-gz;
                cn[k]=sw+(ne-sw)*Mathf.Min(a,b)+(a>b?se-sw:nw-sw)*Mathf.Abs(a-b);
                if(i*j==0)continue;
                t[f++]=k-stride-1;t[f++]=k-1;t[f++]=k;
                t[f++]=k-stride-1;t[f++]=k;t[f++]=k-stride;
            }


            var bits=data.bits??new BeachMesh();
            bits.points.Clear();bits.wood.Clear();bits.colors.Clear();bits.tris.Clear();
            #if UNITY_EDITOR
            data.shell=default;
            #endif
            var rng=new Dice(tx,tz,flora.seed^85161);
            for(int k=0;k<66;k++)
            {
                float x=ox+8*rng.Next(),z=oz+8*rng.Next();
                float h=Surface(x,z,out var normal);
                if(h<.45f||normal.y<.9f||Protected(x,z,.1f))continue;
                float beach=1-Ramp(2.6f,5,h);
                float pocket=Ramp(.29f,.72f,Field(z,x,2.1f));
                if(rng.Next()>.13f+.66f*pocket+.13f*beach)continue;
                int count=1+rng.Pick(4);
                for(int m=0;m<count;m++)
                {
                    float a=x+rng.Range(-.29f,.29f),b=z+rng.Range(-.29f,.29f);
                    var p=new Vector3(a,Bed(a,b),b);
                    var q=Quaternion.FromToRotation(Vector3.up,normal)*Quaternion.Euler(rng.Range(-9,9),rng.Next()*360,0);
                    if(rng.Next()<.135f*beach)
                    {
                        #if UNITY_EDITOR
                        var focus=new Vector3(13464,2,19445);
                        if((p-focus).sqrMagnitude<(data.shell-focus).sqrMagnitude)data.shell=p;
                        #endif
                        bits.Shell(p,q,ref rng);
                    }
                    else bits.Stone(p,q,ref rng);
                }
            }

            // Derive central differences on the worker. Sample a one-vertex
            // apron so lighting matches even where two terrain tiles meet.
            var normals=data.normals??=new Vector3[v.Length];
            for(int j=0;j<=Steps;j++)for(int i=0;i<=Steps;i++)
            {
                int k=i+j*stride;
                var p=v[k];
                float left=i==0?Bed(p.x-Step,p.z):v[k-1].y;
                float right=i==Steps?Bed(p.x+Step,p.z):v[k+1].y;
                float behind=j==0?Bed(p.x,p.z-Step):v[k-stride].y;
                float ahead=j==Steps?Bed(p.x,p.z+Step):v[k+stride].y;
                normals[k]=new Vector3(left-right,2*Step,behind-ahead).normalized;
            }

            // Bake contact into the fine surface at a subset of each object's vertices.
            var contact=data.contact??new Color32[v.Length];
            for(int k=0;k<v.Length;k++)contact[k]=new Color32(255,255,255,255);
            for(int k=0;k<bits.points.Count;k+=7)
            {
                Vector3 p=bits.points[k];

                int cx=Mathf.RoundToInt((p.x-ox)/Step),cz=Mathf.RoundToInt((p.z-oz)/Step);
                const int radius=1;
                for(int z=Mathf.Max(0,cz-radius);z<=Mathf.Min(Steps,cz+radius);z++)
                for(int x=Mathf.Max(0,cx-radius);x<=Mathf.Min(Steps,cx+radius);x++)
                {
                    int index=z*stride+x;
                    float falloff=(v[index]-p).sqrMagnitude/.005f;
                    byte shade=(byte)(255-96*Mathf.Clamp01(1-falloff));
                    if(contact[index].r>shade)contact[index]=new Color32(shade,shade,shade,255);
                }
            }
            data.vertices=v;data.uv=uv;data.indices=t;data.contact=contact;data.bits=bits;
            return data;
        }
        GameObject UploadRelief(ReliefData data,int tx,int tz)
        {
            #if UNITY_EDITOR
            var focus=new Vector3(13464,2,19445);
            if((data.shell-focus).sqrMagnitude<(shellFocus-focus).sqrMagnitude)shellFocus=data.shell;
            if(forest.TryGetValue(Square(tx/2,tz/2),out var trees))
            foreach(var tree in trees)
            {
                var target=new Vector3(13452,6,19477);
                if(tree.type<10&&(tree.point-target).sqrMagnitude<(rootFocus-target).sqrMagnitude)rootFocus=tree.point;
            }
            #endif
            // Recycle dynamic buffers with a fixed grid topology.
            bool fresh=spareTiles.Count==0;
            var tile=fresh?new GameObject("Sediment"):spareTiles.Pop();
            Mesh mesh;
            if(fresh)
            {
                tile.transform.SetParent(land,false);
                mesh=new Mesh{name="Fine sediment"};
                mesh.MarkDynamic();
                Attach(tile,mesh,coast,false);
            }
            else mesh=tile.GetComponent<MeshFilter>().sharedMesh;
            mesh.vertices=data.vertices;
            mesh.SetUVs(2,data.uv);
            mesh.SetUVs(1,data.chartNormals);
            if(fresh)mesh.triangles=data.indices;
            else mesh.RecalculateBounds();
            mesh.colors32=data.contact;
            mesh.normals=data.normals;
            var bits=data.bits;
            var detail=tile.transform.childCount>0?tile.transform.GetChild(0).gameObject:null;
            if(detail)detail.SetActive(bits.tris.Count>0);
            if(bits.tris.Count>0)
            {
                Mesh m;
                if(!detail)
                {
                    detail=new GameObject("Beach fragments");
                    detail.transform.SetParent(tile.transform,false);
                    m=new Mesh{name="Shore fragments",indexFormat=IndexFormat.UInt32};
                    m.MarkDynamic();
                    Attach(detail,m,fragmentsMaterial,false);
                }
                else {m=detail.GetComponent<MeshFilter>().sharedMesh;m.Clear();}
                m.SetVertices(bits.points);m.SetColors(bits.colors);m.SetUVs(0,bits.wood);
                m.SetTriangles(bits.tris,0);
                m.RecalculateNormals();
            }
            tile.SetActive(true);
            return tile;
        }
        void Attach(GameObject obj,Mesh m,Material mat,bool shadows)
        {
            meshes.Add(m);
            obj.AddComponent<MeshFilter>().sharedMesh=m;
            var r=obj.AddComponent<MeshRenderer>();
            r.sharedMaterial=mat;
            r.shadowCastingMode=shadows?ShadowCastingMode.On:ShadowCastingMode.Off;
        }

        sealed class BeachMesh
        {
            public readonly List<Vector3> points=new();
            public readonly List<Color> colors=new();
            public readonly List<Vector3> wood=new();
            public readonly List<int> tris=new();
            public void Add(Vector3 point,Color col,int i,int j,int n,bool loop=true,Vector3 grain=default)
            {
                int k=points.Count;
                points.Add(point);colors.Add(col);wood.Add(grain);
                if(i==0||(!loop&&j==0))return;
                int a=j==0?k+n-1:k-1;
                tris.Add(a-n);tris.Add(k-n);tris.Add(k);
                tris.Add(a-n);tris.Add(k);tris.Add(a);
            }
            public void Stone(Vector3 p,Quaternion q,ref Dice dice)
            {
                float s=dice.Next(),r=.014f+.067f*s*s;
                float h=dice.Range(.32f,.86f),w=dice.Range(.54f,.99f);
                Color tint=Color.Lerp(new Color(.046f,.041f,.036f),new Color(.47f,.366f,.24f),dice.Next());
                if(dice.Next()<.26f)tint=Color.Lerp(tint,new Color(.2f,.225f,.215f),.76f);
                for(int i=0;i<=6;i++)for(int j=0;j<20;j++)
                {
                    float y=-Mathf.Cos(i*Mathf.PI/6),a=j*Mathf.PI*.1f;
                    float b=Mathf.Pow(Mathf.Max(.00001f,1-y*y),.43f)*(1+.05f*Mathf.Sin(3*a+7*h)+.035f*Mathf.Cos(5*a+y));
                    var v=new Vector3(b*Mathf.Cos(a)+.14f*y,h*(y-.24f),-w*b*Mathf.Sin(a));
                    Add(p+q*(r*v),tint*(.66f+.44f*y)*dice.Range(.86f,1.12f),i,j,20);
                }
            }
            public void Shell(Vector3 p,Quaternion q,ref Dice dice)
            {
                float s=dice.Range(.056f,.129f);
                float seed=dice.Next()*40;
                int ribs=15+dice.Pick(6);
                Color cream=new Color(.86f,.72f,.52f);
                Color pigment=Color.Lerp(new Color(.19f,.045f,.048f),new Color(.64f,.26f,.085f),Mathf.Repeat(seed,1));
                // A convex valve, with small hinge ears, rounded ribs and a rolled lip.
                const int across=97;
                for(int i=0;i<=23;i++)for(int j=0;j<across;j++)
                {
                    float u=Mathf.Min(1,i/21f),v=j/(across-1f);
                    float a=(.5f-v)*2.62f;
                    float rib=Mathf.Cos(v*ribs*Mathf.PI*2);
                    float ear=Mathf.Pow(Mathf.Abs(2*v-1),2)*(1-Ramp(0,.24f,u));
                    float radius=.036f+u*(.974f+.013f*rib+.008f*Mathf.Sin(a*17+seed));
                    float x=radius*Mathf.Sin(a)*.75f+ear*(.5f-v)*.33f;
                    float z=radius*Mathf.Cos(a)+.12f*u*Mathf.Abs(a)+ear*.047f;
                    float crown=Mathf.Pow(Mathf.Max(0,1-4*(u-.5f)*(u-.5f)),.77f);
                    float y=.295f*crown*Mathf.Cos(a*1.11f)+(.016f+.011f*u)*rib*Ramp(.04f,.4f,u)+.018f;
                    if(i>21){y-=.024f*(i-21);x*=.994f;z*=.994f;}
                    float stain=Mathf.PerlinNoise(seed+v*17,u*9)+.085f*Mathf.Sin(u*47+seed);
                    Color c=Color.Lerp(cream,pigment,Ramp(.44f,.69f,stain)*(.98f-.34f*u));
                    if(i>=21)c=Color.Lerp(c,cream,.65f);
                    Add(p+q*(s*new Vector3(x,y,z-.48f)),c*(.89f+.11f*rib),i,j,across,false,new Vector3(u,v,-1));
                }
            }
        }
    }
}
