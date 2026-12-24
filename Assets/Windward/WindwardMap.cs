using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGame
{
    // Solo chart. The horizon and islands move into deck space just like the practice brigs.
    internal sealed class WindwardMap : MonoBehaviour
    {
        const int Width = 3600, Height = 2400, Patch = 96;
        const float East = 24000, North = 16000, Bearing = 282;
        static readonly Vector2 Start = new(9300,7040);
        static readonly Quaternion ChartRotation = Quaternion.Euler(0,Bearing,0);
        short[] bottom;
        Material coast;
        Texture2D chart, sounding;
        internal Texture2D Sounding => sounding;
        internal static Vector4 ChartBasis => new(Start.x, Start.y, Mathf.Cos(Bearing*Mathf.Deg2Rad), Mathf.Sin(Bearing*Mathf.Deg2Rad));
        DeckSession deck;
        Transform land;
        readonly System.Collections.Generic.List<Mesh> meshes = new();

        internal void Load(DeckSession session)
        {
            deck=session;
            chart=Resources.Load<Texture2D>("WindwardChart");
            var bytes = new byte[Width*Height*2];
            using(var stream = new GZipStream(new MemoryStream(Resources.Load<TextAsset>("WindwardBottom").bytes),CompressionMode.Decompress))
            {
                int offset=0;
                while(offset<bytes.Length)
                {
                    int n=stream.Read(bytes,offset,bytes.Length-offset);
                    if(n==0) throw new InvalidDataException("Incomplete Windward seabed");
                    offset+=n;
                }
            }
            bottom=new short[Width*Height];
            System.Buffer.BlockCopy(bytes,0,bottom,0,bytes.Length);
            var depths=new byte[bottom.Length];
            for(int i=0;i<bottom.Length;i++)depths[i]=(byte)Mathf.Clamp(-bottom[i]/2,0,255);
            sounding=new Texture2D(Width,Height,TextureFormat.R8,true,true){wrapMode=TextureWrapMode.Clamp};
            sounding.SetPixelData(depths,0);
            sounding.Apply(true,true);
            coast=new Material(Resources.Load<Shader>("WindwardLand"));
            land=new GameObject("Windward Banks III").transform;
            land.SetParent(transform,false);
            for(int z=0;z<Height-1;z+=Patch)
            for(int x=0;x<Width-1;x+=Patch) BuildPatch(x,z);
            Debug.Log($"Windward ready: {meshes.Count} coastal patches, starting depth {-Floor(Start):F1} m");
        }

        float HeightAt(int x,int z) => bottom[(Height-1-z)*Width+x]*.1f;
        void BuildPatch(int x,int z)
        {
            int w=Mathf.Min(Patch+1,Width-x),h=Mathf.Min(Patch+1,Height-z);
            bool visible=false;
            for(int j=0;j<h&&!visible;j++)for(int i=0;i<w;i++)
                if(HeightAt(x+i,z+j)>-3){visible=true;break;}
            if(!visible)return;
            var vertices=new Vector3[w*h];
            var faces=new int[(w-1)*(h-1)*6];
            int f=0;
            for(int j=0;j<h;j++)for(int i=0;i<w;i++)
            {
                int v=j*w+i;
                vertices[v]=new Vector3((x+i)*East/(Width-1),HeightAt(x+i,z+j),(z+j)*North/(Height-1));
                if(i==0||j==0)continue;
                faces[f++]=v-w-1;faces[f++]=v-1;faces[f++]=v;
                faces[f++]=v-w-1;faces[f++]=v;faces[f++]=v-w;
            }
            var mesh=new Mesh{name=$"Bank {x},{z}",vertices=vertices,triangles=faces};
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            meshes.Add(mesh);
            var patch=new GameObject(mesh.name);
            patch.transform.SetParent(land,false);
            patch.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=patch.AddComponent<MeshRenderer>();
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
            if(p.x<1||p.y<1||p.x>=East-1||p.y>=North-1)return 1;
            float u=p.x*(Width-1)/East,v=p.y*(Height-1)/North;
            int i=(int)u,j=(int)v;
            return Mathf.Lerp(Mathf.Lerp(HeightAt(i,j),HeightAt(i+1,j),u-i),
                Mathf.Lerp(HeightAt(i,j+1),HeightAt(i+1,j+1),u-i),v-j);
        }
        internal void CheckShore(Vector2 previous,ref Sailing.State ship)
        {
            var centre=Locate(ship.Position);
            float a=(ship.Heading+Bearing)*Mathf.Deg2Rad;
            var forward=new Vector2(Mathf.Sin(a),Mathf.Cos(a));
            var side=new Vector2(forward.y,-forward.x);
            for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)
            {
                if(Floor(centre+forward*(10*i)+side*(3*j)) < -2.5f)continue;
                // Leave the wheel, canvas and turn rate alone so the crew can turn off a shoal.
                ship.Position=previous;
                return;
            }
        }
        void OnGUI()
        {
            if(!deck || !deck.IsSolo || !deck.Playing || deck.DrawingVisible || deck.Shipyard.IsOpen ||
               Keyboard.current==null || !Keyboard.current.mKey.isPressed)return;
            float w=Mathf.Min(Screen.width*.93f,Screen.height*1.395f), h=w*2/3;
            var r=new Rect((Screen.width-w)/2,(Screen.height-h)/2,w,h);
            GUI.DrawTexture(r,chart);
            var ship=deck.SailingSnapshot;
            var p=Locate(ship.Position);
            var c=new Vector2(r.x+w*p.x/East,r.yMax-h*p.y/North);
            var matrix=GUI.matrix;
            var color=GUI.color;
            GUIUtility.RotateAroundPivot(ship.Heading+Bearing,c);
            GUI.color=Color.black;GUI.DrawTexture(new Rect(c.x-6,c.y-12,12,20),Texture2D.whiteTexture);
            GUI.color=Color.yellow;GUI.DrawTexture(new Rect(c.x-4,c.y-10,8,16),Texture2D.whiteTexture);
            GUI.color=Color.white;GUI.DrawTexture(new Rect(c.x-2,c.y-14,4,6),Texture2D.whiteTexture);
            GUI.matrix=matrix;GUI.color=color;
        }
        void OnDestroy()
        {
            foreach(var mesh in meshes)Destroy(mesh);
            Destroy(sounding);
            Destroy(coast);
        }
    }
}
