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
        static void QueuePalmProof()
        {
            if (!SessionState.GetBool("CoastalPalmProof",false)) return;
            SessionState.SetBool("CoastalPalmProof",false);
            FindAnyObjectByType<VoyageConnection>().StartCoroutine(CapturePalm());
        }

        static IEnumerator CapturePalm()
        {
            for(int i=0;i<120;i++)
            {
                yield return null;
                var map=FindAnyObjectByType<WindwardMap>();
                if(!map || !map.Flying) continue;
                yield return map.PalmViews();
                EditorApplication.Exit(0);
                yield break;
            }
            Debug.LogError("Windward survey unavailable");
            EditorApplication.Exit(2);
        }

        IEnumerator Film(Transform palm, Vector3 origin)
        {
            const int width=1920,height=1080,fps=30;
            var video=new VideoTrackAttributes {
                width=width,height=height,frameRate=new MediaRational(fps),
                includeAlpha=false,bitRateMode=VideoBitrateMode.High
            };
            string folder="Art/CoastalPalm/";
            bool beach=palm==null;
            bool crowns=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-crownFilm")>=0;
            string path=folder+(crowns ? "PalmDetails.mp4" : beach ? "SanTelmoTen.mp4" : "TradeWinds.mp4");
            var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            var frame=new Texture2D(width,height,TextureFormat.RGBA32,false);
            Time.captureFramerate=fps;
            using(var encoder=new MediaEncoder(path,video))
            {
                for(int shot=crowns ? 2 : 0;shot<(crowns ? 6 : beach ? 4 : 3);shot++)
                {
                    if(!beach)
                    {
                    float heading=shot==0 ? 225 : shot==1 ? 135 : 180;
                    float range=shot==0 ? 11.8f : shot==1 ? 4.3f : 11.3f;
                    var target=origin+Vector3.up*(shot==1 ? 8.1f : 5.35f)
                        +palm.localRotation*Vector3.left*(shot==1 ? 1.7f : 1.25f);
                    var pos=target-Quaternion.Euler(0,heading,0)*Vector3.forward*range;
                    pos.y=shot==1 ? origin.y+5.9f : Floor(new Vector2(pos.x,pos.z))+1.7f;
                    InspectAt(pos,heading,-Mathf.Atan2(target.y-pos.y,range)*Mathf.Rad2Deg);
                    }
                    else BeachCamera(crowns ? shot+2 : shot,0);
                    for(int j=0;j<4;j++) yield return null;
                    int frames=fps*(crowns ? 5 : beach && shot!=2 ? 7 : 5);
                    for(int k=0;k<frames;k++)
                    {
                        if(beach) BeachCamera(crowns ? shot+2 : shot,k/(frames-1f));
                        yield return null;
                        var previous=RenderTexture.active;
                        eye.targetTexture=rt;
                        eye.Render();
                        eye.targetTexture=null;
                        RenderTexture.active=rt;
                        frame.ReadPixels(new Rect(0,0,width,height),0,0);
                        RenderTexture.active=previous;
                        frame.Apply(false);
                        if(!encoder.AddFrame(frame)) throw new IOException("Video encoding failed");
                        if(beach && k%35==0)
                            File.WriteAllBytes((crowns ? "Builds/Detail" : "Builds/Beach")+shot+"-"+k+".png",frame.EncodeToPNG());
                        if(!beach && (k==0 || k==38 || k==86))
                            File.WriteAllBytes("Builds/Wind"+shot+"-"+k+".png",frame.EncodeToPNG());
                        if(k%50==0) Debug.Log("Palm film "+shot+" frame "+k);
                    }
                }
            }
            Time.captureFramerate=0;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(frame);
            Debug.Log("Palm film complete");
        }

        void BeachCamera(int shot,float t)
        {
            Vector3 pos,aim;
            if(shot==6 || shot==7)
            {
                bool low=shot==6;
                aim=low ? new Vector3(-5.05f,6.9f,-7.23f) : new Vector3(2.47f,8.2f,2.82f);
                float angle=low ? Mathf.Lerp(-.75f,.4f,t) : Mathf.Lerp(.48f,1.42f,t);
                pos=aim+new Vector3(Mathf.Sin(angle),0,-Mathf.Cos(angle))*(low ? 1.85f : 4.3f);
                var chart=palms.localPosition+pos;
                pos.y=Floor(new Vector2(chart.x,chart.z))+1.7f;
            }
            else if(shot==4)
            {
                aim=new Vector3(-5.05f,7.14f,-7.23f);
                float angle=Mathf.Lerp(-.65f,.68f,t);
                pos=aim+new Vector3(1.32f*Mathf.Sin(angle),-1.04f,-1.32f*Mathf.Cos(angle));
            }
            else if(shot==5)
            {
                aim=new Vector3(2.47f,9.71f,2.82f);
                float angle=Mathf.Lerp(1.12f,3.18f,t);
                pos=aim+new Vector3(1.15f*Mathf.Sin(angle),-1.13f,-1.15f*Mathf.Cos(angle));
            }
            else if(shot==0)
            {
                pos=Vector3.Lerp(new Vector3(39,19,-31),new Vector3(8,12,-32),t);
                aim=Vector3.Lerp(new Vector3(-12,7,-6),new Vector3(-22,7,-11),t);
            }
            else if(shot==1)
            {
                pos=Vector3.Lerp(new Vector3(14,3.7f,-9),new Vector3(-7,3.7f,-18),t);
                aim=pos+new Vector3(-24,4.6f,2+3*t);
            }
            else if(shot==2)
            {
                aim=new Vector3(-5.05f,7.44f,-7.35f);
                float angle=Mathf.Lerp(-.43f,.76f,t);
                pos=aim+new Vector3(1.13f*Mathf.Sin(angle),-.77f,-1.13f*Mathf.Cos(angle));
            }
            else
            {
                pos=Vector3.Lerp(new Vector3(-35,7,2),new Vector3(-9,9,15),t);
                aim=pos+new Vector3(7,0,-21);
            }
            var angles=Quaternion.LookRotation(aim-pos).eulerAngles;
            InspectAt(palms.localPosition+pos,angles.y,angles.x);
        }

        IEnumerator PalmViews()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-beachFilm")>=0 ||
                System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-crownFilm")>=0)
            {
                yield return Film(null,Vector3.zero);
                yield break;
            }
            palms.gameObject.SetActive(false);
            var tree=Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/CoastalPalm/CoastalPalm.prefab"),land,false);
            var origin=new Vector3(13472,HeightAt(842,1216)-.045f,19456);
            tree.transform.localPosition=origin;
            tree.transform.localRotation=Quaternion.Euler(0,70,0);
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-palmFilm")>=0)
                yield return Film(tree.transform,origin);
            for(int i=0;i<10;i++)
            {
                float yaw=180+45*i;
                float distance=i<8 ? 11.9f : i==8 ? 3.1f : 1.15f;
                Vector3 target=origin+Vector3.up*(i<8 ? 5.38f : i==8 ? 7.45f : 1.7f)
                    +tree.transform.localRotation*Vector3.left*(i<8 ? 1.24f : i==8 ? 1.6f : .24f);
                var pos=target-Quaternion.Euler(0,yaw,0)*Vector3.forward*distance;
                pos.y=Floor(new Vector2(pos.x,pos.z))+1.7f;
                InspectAt(pos,yaw,-Mathf.Atan2(target.y-pos.y,distance)*Mathf.Rad2Deg);
                for(int j=0;j<4;j++) yield return null;
                string name="PalmGame"+i;
                scene.Capture(name, i<=2 || i>=7 ? 3840 : 1920);
                File.Copy("Builds/"+name+".png","Art/CoastalPalm/"+name+".png",true);
                Debug.Log("Captured "+name);
            }
        }
    }
}
#endif
