using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGame
{
    // Solo chart. The horizon and islands move into deck space just like the practice brigs.
    internal sealed partial class WindwardMap : MonoBehaviour
    {
        const int Width = 3001, Height = 2001, Patch = 64;
        const float East = 48000, North = 32000, Bearing = 282;
        static readonly Vector2 Start = new(15680,19328);
        static readonly Quaternion ChartRotation = Quaternion.Euler(0,Bearing,0);
        short[] bottom;
        Material coast;
        Texture2D chart, sounding;
        internal Texture2D Sounding => sounding;
        internal static Vector4 ChartBasis => new(Start.x, Start.y, Mathf.Cos(Bearing*Mathf.Deg2Rad), Mathf.Sin(Bearing*Mathf.Deg2Rad));
        DeckSession deck;
        Transform land;
        readonly System.Collections.Generic.List<Mesh> meshes = new();

        internal sealed class Banks
        {
            internal readonly short[] Bottom = new short[Width*Height];
            internal readonly byte[] Depths = new byte[Width*Height];
            internal readonly System.Collections.Generic.List<Grove> Trees = new();
            internal readonly System.Collections.Generic.List<(int x, int z, Vector3[] vertices, Vector3[] normals, int[] faces)> Patches = new();
        }

        internal static Task<Banks> Prepare()
        {
            var source = Resources.Load<TextAsset>("WindwardBottom").bytes;
            return Task.Run(() => Decode(source));
        }

        static Banks Decode(byte[] source)
        {
            var bytes = new byte[Width*Height*2];
            using(var stream = new GZipStream(new MemoryStream(source),CompressionMode.Decompress))
            {
                int offset=0;
                while(offset<bytes.Length)
                {
                    int n=stream.Read(bytes,offset,bytes.Length-offset);
                    if(n==0) throw new InvalidDataException("Incomplete Windward seabed");
                    offset+=n;
                }
            }
            var banks = new Banks();
            System.Buffer.BlockCopy(bytes,0,banks.Bottom,0,bytes.Length);
            // Preserve five metres above the wet line so bilinear filtering
            // reaches the actual shoreline. Reef shading saturates below 34m.
            for(int i=0;i<banks.Bottom.Length;i++) banks.Depths[i]=(byte)Mathf.Clamp(25-banks.Bottom[i]/2,0,255);
            for(int z=0;z<Height-1;z+=Patch)
            for(int x=0;x<Width-1;x+=Patch) BuildPatch(banks,x,z);
            GrowCoast(banks);
            return banks;
        }

        internal void Load(DeckSession session, Banks banks = null)
        {
            deck=session;
            chart=Resources.Load<Texture2D>("WindwardChart");
            banks ??= Decode(Resources.Load<TextAsset>("WindwardBottom").bytes);
            bottom=banks.Bottom;
            sounding=new Texture2D(Width,Height,TextureFormat.R8,true,true){wrapMode=TextureWrapMode.Clamp};
            sounding.SetPixelData(banks.Depths,0);
            sounding.Apply(true,true);
            coast=new Material(Resources.Load<Shader>("WindwardLand"));
            foreach(string layer in new[]{"Sand","Grass","Rock","Dirt"})
                coast.SetTexture("_"+layer,Resources.Load<Texture2D>("Windward"+layer));
            land=new GameObject("Windward Banks VII").transform;
            land.SetParent(transform,false);
            for(int i=0;i<banks.Patches.Count;i++)
            {
                var patch=banks.Patches[i];
                InstallPatch(patch.x,patch.z,patch.vertices,patch.normals,patch.faces,i);
            }
            PlantCoast(banks);
            Debug.Log($"Windward ready: {banks.Patches.Count} coastal patches, starting depth {-Floor(Start):F1} m");
        }

        readonly System.Collections.Generic.List<MeshRenderer> banksInView=new();
        Material walkBed, sailingBed;
        bool islandDetail;
        void SetIslandDetail(bool active)
        {
            if(islandDetail==active)return;
            if(active&&!walkBed)
            {
                sailingBed=coast;
                walkBed=new Material(Resources.Load<Shader>("IslandBed"));
                foreach(string layer in new[]{"_Sand","_Grass","_Rock","_Dirt"})
                    walkBed.SetTexture(layer,sailingBed.GetTexture(layer));
                coast=walkBed;
                StartFlora();
            }
            islandDetail=active;
            scene.SetWalkShore(active);
            coast=active?walkBed:sailingBed;
            coast.SetFloat("_Survey",Flying?1:0);
            foreach(var bank in banksInView)bank.sharedMaterial=coast;
            if(trees)trees.SetActive(!active);
            if(generated)generated.gameObject.SetActive(active);
            foreach(var tile in reliefTiles.Values)tile.SetActive(active);
            if(active)lastFlora=new Vector3(-9999,-9999,-9999);
        }
        float HeightAt(int x,int z)=>HeightAt(bottom,x,z);
        Vector3 ChartNormal(int u,int v)
        {
            float dx=HeightAt(Mathf.Max(u-1,0),v)-HeightAt(Mathf.Min(u+1,Width-1),v);
            float dz=HeightAt(u,Mathf.Max(v-1,0))-HeightAt(u,Mathf.Min(v+1,Height-1));
            return new Vector3(dx,2*Cell,dz).normalized;
        }
        static float HeightAt(short[] depths,int x,int z) => depths[(Height-1-z)*Width+x]*.1f;
        static void BuildPatch(Banks banks,int x,int z)
        {
            float HeightAt(int u,int v) => WindwardMap.HeightAt(banks.Bottom,u,v);
            int w=Mathf.Min(Patch+1,Width-x),h=Mathf.Min(Patch+1,Height-z);
            bool visible=false;
            for(int j=0;j<h&&!visible;j++)for(int i=0;i<w;i++)
                if(HeightAt(x+i,z+j)>-3){visible=true;break;}
            if(!visible)return;
            var vertices=new Vector3[w*h];
            var normals=new Vector3[w*h];
            var faces=new int[(w-1)*(h-1)*6];
            int f=0;
            for(int j=0;j<h;j++)for(int i=0;i<w;i++)
            {
                int v=j*w+i;
                vertices[v]=new Vector3((x+i)*East/(Width-1),HeightAt(x+i,z+j),(z+j)*North/(Height-1));
                // Use the neighbouring patch too, so the slope masks meet across mesh boundaries.
                int u=x+i, vNorth=z+j;
                float dx=HeightAt(Mathf.Max(u-1,0),vNorth)-HeightAt(Mathf.Min(u+1,Width-1),vNorth);
                float dz=HeightAt(u,Mathf.Max(vNorth-1,0))-HeightAt(u,Mathf.Min(vNorth+1,Height-1));
                normals[v]=new Vector3(dx*(Width-1)/(2*East),1,dz*(Height-1)/(2*North)).normalized;
                if(i==0||j==0)continue;
                faces[f++]=v-w-1;faces[f++]=v-1;faces[f++]=v;
                faces[f++]=v-w-1;faces[f++]=v;faces[f++]=v-w;
            }
            banks.Patches.Add((x,z,vertices,normals,faces));
        }

        void InstallPatch(int x,int z,Vector3[] vertices,Vector3[] normals,int[] faces,int slice)
        {
            var mesh=new Mesh{name=$"Bank {x},{z}",vertices=vertices,triangles=faces};
            mesh.normals=normals;
            var atlas=new Vector3[vertices.Length];
            for(int i=0;i<vertices.Length;i++)
                atlas[i]=new Vector3((vertices[i].x-x*Spacing)/TileMetres,(vertices[i].z-z*Spacing)/TileMetres,slice);
            mesh.SetUVs(0,atlas);
            // Unity can substitute UV0 when another UV channel is missing.
            // The sailing atlas wraps at bank edges. It must never displace
            // the chart or select the detailed terrain clipping branch.
            mesh.SetUVs(2,new Vector2[vertices.Length]);
            mesh.UploadMeshData(true);
            meshes.Add(mesh);
            var patch=new GameObject(mesh.name);
            patch.transform.SetParent(land,false);
            patch.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=patch.AddComponent<MeshRenderer>();
            banksInView.Add(renderer);
            renderer.sharedMaterial=coast;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        internal void Follow(Ocean.Frame sea)
        {
            var rotation=Quaternion.Inverse(sea.Rotation)*ChartRotationInverse;
            land.SetPositionAndRotation(sea.ToDeck(new Vector3(0,Ocean.Level,0))-rotation*new Vector3(Start.x,0,Start.y),rotation);
        }
        static readonly Quaternion ChartRotationInverse=Quaternion.Inverse(ChartRotation);
        static Vector2 Locate(Vector2 sea)
        {
            Vector3 v=ChartRotation*new Vector3(sea.x,0,sea.y);
            return Start+new Vector2(v.x,v.z);
        }
        float Floor(Vector2 p)
        {
            float HeightAt(int x,int z) => WindwardMap.HeightAt(bottom,x,z);
            if(p.x<1||p.y<1||p.x>=East-1||p.y>=North-1)return 1;
            float u=p.x*(Width-1)/East,v=p.y*(Height-1)/North;
            int i=(int)u,j=(int)v;
            return Mathf.Lerp(Mathf.Lerp(HeightAt(i,j),HeightAt(i+1,j),u-i),
                Mathf.Lerp(HeightAt(i,j+1),HeightAt(i+1,j+1),u-i),v-j);
        }
        // A nearby dry sample locates the surf. An edge of the chart does
        // not count as an island, even though it limits sailing.
        internal Vector3 NearestShore(Vector2 position,float radius)
        {
            var here=Locate(position);
            const float step=East/(Width-1);
            int x=Mathf.RoundToInt(here.x/step),z=Mathf.RoundToInt(here.y/step);
            int cells=Mathf.CeilToInt(radius/step);
            float best=radius*radius;
            Vector3 offset=default;
            for(int j=Mathf.Max(0,z-cells);j<=Mathf.Min(Height-1,z+cells);j++)
            for(int i=Mathf.Max(0,x-cells);i<=Mathf.Min(Width-1,x+cells);i++)
            {
                if(HeightAt(bottom,i,j)<0) continue;
                var delta=new Vector3(i*step-here.x,0,j*step-here.y);
                if(delta.sqrMagnitude>=best) continue;
                offset=delta;
                best=delta.sqrMagnitude;
            }
            return ChartRotationInverse*offset;
        }

        internal bool TouchingBottom { get; private set; }
        internal void CheckShore(Vector2 previous,ref Sailing.State ship,PirateHull hull=null)
        {
            TouchingBottom=false;
            var centre=Locate(ship.Position);
            float a=(ship.Heading+Bearing)*Mathf.Deg2Rad;
            var forward=new Vector2(Mathf.Sin(a),Mathf.Cos(a));
            var side=new Vector2(forward.y,-forward.x);
            for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)
            {
                float bow=hull?.length*.48f ?? 10f, beam=hull?.beam*.5f ?? 3f;
                var point=centre+forward*(bow*i)+side*(beam*j);
                if(Floor(point) < -2.5f)continue;
                TouchingBottom=point.x>=1 && point.y>=1 && point.x<East-1 && point.y<North-1;
                // Leave the wheel, canvas and turn rate alone so the crew can turn off a shoal.
                ship.Position=previous;
                return;
            }
        }
        bool CanShowChart => deck && deck.IsSolo && deck.Playing && !deck.MenuVisible &&
            !deck.Shipyard.IsOpen && Keyboard.current!=null;
        internal bool ChartVisible => CanShowChart && Keyboard.current.mKey.isPressed;

        void OnGUI()
        {
            if(!CanShowChart) return;
            if(!ChartVisible)
            {
                if(Flying) SurveyHelp();
                return;
            }
            float w=Mathf.Min(Screen.width*.93f,Screen.height*1.395f), h=w*2/3;
            var r=new Rect((Screen.width-w)/2,(Screen.height-h)/2,w,h);
            GUI.DrawTexture(r,chart);
            var ship=deck.SailingSnapshot;
            var p=Flying ? new Vector2(observer.x,observer.z) : Locate(ship.Position);
            var c=new Vector2(r.x+w*p.x/East,r.yMax-h*p.y/North);
            var matrix=GUI.matrix;
            var color=GUI.color;
            GUIUtility.RotateAroundPivot(Flying ? yaw : ship.Heading+Bearing,c);
            GUI.color=Color.black;GUI.DrawTexture(new Rect(c.x-6,c.y-12,12,20),Texture2D.whiteTexture);
            GUI.color=Color.yellow;GUI.DrawTexture(new Rect(c.x-4,c.y-10,8,16),Texture2D.whiteTexture);
            GUI.color=Color.white;GUI.DrawTexture(new Rect(c.x-2,c.y-14,4,6),Texture2D.whiteTexture);
            GUI.matrix=matrix;GUI.color=color;
        }
        void OnDestroy()
        {
            DrainTiles();
            #if UNITY_EDITOR
            if(flora)flora.replant=null;
            #endif
            ClearPlantMaterials();
            if(lowerCards)Destroy(lowerCards);
            if(distant)Destroy(distant);
            if(forestMask)Destroy(forestMask);
            if(fragmentsMaterial)Destroy(fragmentsMaterial);
            if(walkBed)Destroy(walkBed);
            foreach(var mesh in meshes)Destroy(mesh);
            if (groveInk) Destroy(groveInk);
            Destroy(foliage);
            Destroy(shade);
            Destroy(sounding);
            Destroy(sailingBed?sailingBed:coast);
        }
    }
}
