#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.Media;
using System.Collections;
using System.IO;

namespace PirateGame
{
    internal sealed partial class WindwardMap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void QueueHardwoods()
        {
            if(!SessionState.GetBool("HardwoodProof",false))return;
            SessionState.SetBool("HardwoodProof",false);
            FindAnyObjectByType<VoyageConnection>().StartCoroutine(CaptureHardwoods());
        }
        static IEnumerator CaptureHardwoods()
        {
            for(int i=0;i<300;i++)
            {
                yield return null;
                var map=FindAnyObjectByType<WindwardMap>();
                if(!map || !map.Flying)continue;
                yield return map.HardwoodViews();
                SessionState.SetBool("HardwoodDone",true);
                EditorApplication.ExitPlaymode();
                yield break;
            }
            EditorApplication.Exit(2);
        }
        IEnumerator HardwoodViews()
        {
            const string folder="Art/Hardwood/";
            var origin=new Vector3(13472,0,19456);
            var grove=Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Hardwood/HardwoodGrove.prefab"),land,false).transform;
            grove.localPosition=origin;
            float TerrainAt(Vector3 p)
            {
                float u=p.x*(Width-1)/East,v=p.z*(Height-1)/North;
                int x=(int)u,z=(int)v; u-=x; v-=z;
                return HeightAt(x,z)*(1-Mathf.Max(u,v))+HeightAt(x+1,z+1)*Mathf.Min(u,v)
                       +Mathf.Abs(u-v)*(u>v ? HeightAt(x+1,z) : HeightAt(x,z+1));
            }
            var rand=new System.Random(7081);
            float Range(float a,float b)=>a+(float)rand.NextDouble()*(b-a);
            void Plant(string group,string name,Vector3 p,float scale,float sink)
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/"+group+"/"+name+".prefab");
                var plant=Instantiate(prefab,land,false).transform;
                float y=TerrainAt(p);
                var xSlope=new Vector3(1,TerrainAt(p+Vector3.right)-y,0);
                var zSlope=new Vector3(0,TerrainAt(p+Vector3.forward)-y,1);
                plant.localPosition=new Vector3(p.x,y-sink,p.z);
                plant.localRotation=Quaternion.FromToRotation(Vector3.up,Vector3.Cross(zSlope,xSlope).normalized)*Quaternion.Euler(0,Range(0,360),0);
                plant.localScale=Vector3.one*scale;
            }
            string[] herbs={"ButtonFern","SwordFern","NestFern","PrayerLeaf","CopperFern","SplitLeaf","SilverFern","ArrowLeaf"};
            string[] litter={"RustLeaves","PalmTip","ForkedTwig","ForestFloor","GrapeFall","CurledBark","PalmRibbon"};
            string[] shrubs={"SilverThicket","CoralBloom","BeachGrape","GoldenBell","IndigoBerry"};
            int index=0;
            foreach(Transform tree in grove)
            {
                Vector3 p=tree.localPosition+origin;
                float y=TerrainAt(p);
                float rootRadius=tree.GetComponent<LODGroup>().size*.093f;
                for(int i=0;i<16;i++)
                {
                    float a=i*Mathf.PI/8;
                    y=Mathf.Min(y,TerrainAt(p+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*rootRadius));
                }
                tree.localPosition+=Vector3.up*(y-.045f);
                for(int i=0;i<10;i++)
                {
                    float a=i*2.4f+index;
                    Vector3 ray=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                    Plant("GroundLitter",litter[rand.Next(litter.Length)],p+ray*Range(.58f,2.46f),Range(.8f,1.45f),.002f);
                    if(i<6 && (index!=0 || ray.z>-.54f))
                        Plant("Understory",herbs[rand.Next(herbs.Length)],p+ray*Range(.93f,2.34f),Range(.58f,1.13f),.025f);
                }
                if(index>0)
                    Plant("TropicalShrubs",shrubs[rand.Next(shrubs.Length)],p+Vector3.left*1.85f,Range(.76f,1.21f),.041f);
                index++;
            }
            origin+=grove.GetChild(0).localPosition;
            void View(int shot,float t)
            {
                Vector3 from,aim;
                if(shot==0) {from=Vector3.Lerp(new Vector3(-7,2,-17),new Vector3(4,1.8f,-14),t);aim=new Vector3(0,5,1);}
                else if(shot==1) {from=Vector3.Lerp(new Vector3(-1.8f,1.15f,-3.4f),new Vector3(1.3f,.87f,-2.8f),t);aim=new Vector3(0,.6f,0);}
                else if(shot==2) {from=Vector3.Lerp(new Vector3(-3.1f,3,-5),new Vector3(2,3.8f,-4.8f),t);aim=new Vector3(0,6.3f,0);}
                else {from=Vector3.Lerp(new Vector3(6,2,-10),new Vector3(2,2,-8),t);aim=new Vector3(-2,5.6f,1);}
                var angles=Quaternion.LookRotation(aim-from).eulerAngles;
                InspectAt(origin+from,angles.y,angles.x);
            }
            bool film=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-hardwoodFilm")>=0;
            for(int shot=0;shot<4;shot++)
            {
                View(shot,.5f);
                for(int i=0;i<8;i++)yield return null;
                string label="HardwoodGame"+shot;
                scene.Capture(label,1920);
                File.Copy("Builds/"+label+".png",folder+label+".png",true);
                Debug.Log("Captured "+label);
            }
            if(!film)yield break;
            const int w=1600,h=900,fps=30;
            var track=new VideoTrackAttributes{width=w,height=h,frameRate=new MediaRational(fps),includeAlpha=false,bitRateMode=VideoBitrateMode.High};
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            var frame=new Texture2D(w,h,TextureFormat.RGBA32,false);
            Time.captureFramerate=fps;
            using(var encoder=new MediaEncoder(folder+"HardwoodWalk.mp4",track))
            {
                for(int shot=0;shot<4;shot++)
                {
                    View(shot,0);
                    for(int j=0;j<4;j++)yield return null;
                    for(int k=0;k<120;k++)
                    {
                        View(shot,k/119f);
                        yield return null;
                        var prev=RenderTexture.active;
                        eye.targetTexture=rt;
                        eye.Render();
                        eye.targetTexture=null;
                        RenderTexture.active=rt;
                        frame.ReadPixels(new Rect(0,0,w,h),0,0);
                        RenderTexture.active=prev;
                        frame.Apply(false);
                        if(!encoder.AddFrame(frame)){Debug.LogError("Hardwood video encoding failed"); EditorApplication.Exit(3);yield break;}
                    }
                    Debug.Log("Hardwood shot complete "+shot);
                }
            }
            Time.captureFramerate=0;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(frame);
        }
    }
}
#endif
