#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;
using System.Collections;
using System.IO;

namespace PirateGame
{
    internal sealed partial class WindwardMap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void GrassTest()
        {
            if(!SessionState.GetBool("ShoreGrassProof",false)) return;
            SessionState.SetBool("ShoreGrassProof",false);
            FindAnyObjectByType<VoyageConnection>().StartCoroutine(GrassStart());
        }
        static IEnumerator GrassStart()
        {
            for(int i=0;i<100;i++)
            {
                yield return null;
                var map=FindAnyObjectByType<WindwardMap>();
                if(!map || !map.Flying) continue;
                yield return map.GrassViews();
                EditorApplication.Exit(0);
                yield break;
            }
            EditorApplication.Exit(2);
        }
        IEnumerator GrassViews()
        {
            string[] names={"SaltMat","LimeFan","BlueDune","StrawCurl","SeaOats","SandRunner","CopperTips","RibbonGrass","TidalRush","MistPlume","Foxtail","GaleGrass"};
            var random=new System.Random(381);
            float R(float a,float b)=>a+(b-a)*(float)random.NextDouble();
            const int res=768;
            var pixels=new Color[res*res];
            bool painting=false;
            Vector3 Ground(float x,float z)
            {
                var p=new Vector2(13472+x,19456+z);
                float u=p.x/16,v=p.y/16;
                int ix=(int)u,iz=(int)v;
                u-=ix;
                v-=iz;
                float y=HeightAt(ix,iz)*(1-Mathf.Max(u,v))+HeightAt(ix+1,iz+1)*Mathf.Min(u,v)
                    +Mathf.Abs(u-v)*(u>v ? HeightAt(ix+1,iz) : HeightAt(ix,iz+1));
                return new Vector3(p.x,y,p.y);
            }
            var root=new GameObject("Grass review").transform;
            root.SetParent(land,false);
            void Plant(int n,float x,float z,float scale)
            {
                var ob=Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ShoreGrass/"+names[n]+".prefab"),root,false);
                ob.transform.localPosition=Ground(x,z)-Vector3.up*(n==0 || n==5 ? .009f : .017f)*scale;
                ob.transform.localScale=painting ? new Vector3(R(.73f,1.18f),R(.69f,1.17f),R(.78f,1.21f))*scale : Vector3.one;
                float dry=n==3 ? .91f : Mathf.Clamp01(.24f+.24f*Mathf.Sin(x*.67f+z)+R(0,.19f));
                if(painting)
                {
                    int cx=(int)((12+x)*32), cy=(int)((10+z)*32);
                    float radius=32*scale*R(.36f,.63f);
                    int span=Mathf.CeilToInt(radius);
                    for(int j=-span;j<=span;j++)
                    for(int i=-span;i<=span;i++)
                    {
                        if(cx+i<0 || cy+j<0 || cx+i>=res || cy+j>=res) continue;
                        int index=(cy+j)*res+cx+i;
                        float weight=Mathf.Max(0,1-Mathf.Sqrt(i*i+j*j)/radius);
                        var old=pixels[index];
                        pixels[index]=new Color(Mathf.Min(1,old.r+weight*.94f),Mathf.Lerp(old.g,dry,weight),0,1);
                    }
                }
                ob.transform.localRotation=Quaternion.Euler(0,R(0,360),0);
                var props=new MaterialPropertyBlock();
                props.SetFloat("_Dryness",dry);
                props.SetFloat("_WindDelay",.14f*z-.08f*x);
                foreach(var r in ob.GetComponentsInChildren<MeshRenderer>()) r.SetPropertyBlock(props);
            }
            IEnumerator Save(string file,Vector3 pos,Vector3 aim)
            {
                var angles=Quaternion.LookRotation(aim-pos).eulerAngles;
                InspectAt(pos,angles.y,angles.x);
                for(int i=0;i<4;i++) yield return null;
                scene.Capture(file,1920);
                File.Copy("Builds/"+file+".png","Art/ShoreGrass/"+file+".png",true);
            }
            eye.fieldOfView=42;
            for(int n=0;n<names.Length;n++) Plant(n,(5.5f-n)*1.34f,5,1);
            for(int i=0;i<8;i++)
            {
                float t=i*45*Mathf.Deg2Rad;
                yield return Save("GrassView"+i,Ground(11.9f*Mathf.Sin(t),5+11.9f*Mathf.Cos(t))+Vector3.up*1.02f,Ground(0,5)+Vector3.up*.46f);
            }
            for(int n=0;n<names.Length;n++)
            {
                float x=(5.5f-n)*1.34f;
                float h=new[]{.17f,.34f,.68f,.45f,1.15f,.2f,.4f,.6f,.95f,1.15f,.9f,.5f}[n];
                yield return Save(names[n],Ground(x,5+Mathf.Max(.77f,1.78f*h))+Vector3.up*(.25f+h*.37f),Ground(x,5)+Vector3.up*h*.47f);
            }
            root.gameObject.SetActive(false);
            root=new GameObject("Dune pockets").transform;
            root.SetParent(land,false);

            painting=true;
            for(int j=0;j<84;j++)
            {
                float x=R(-10,10),z=R(-4.8f,8);
                if(Mathf.Abs(z-3.7f)<.8f && Mathf.Abs(x)<5) continue;
                float radius=R(.46f,1.75f);
                int count=Mathf.RoundToInt(R(7,21)*radius);
                int dominant=z<0 ? (j%2==0 ? 0 : 3) : random.Next(names.Length);
                for(int k=0;k<count;k++)
                {
                    float angle=R(0,Mathf.PI*2), r=R(.06f,1.12f);
                    float px=x+Mathf.Cos(angle)*r*radius;
                    float pz=z+Mathf.Sin(angle)*r*radius*.69f;
                    if(Mathf.Abs(pz-3.7f)<.74f && Mathf.Abs(px)<5) continue;
                    int n=r>.81f ? 0 : R(0,1)<.68f ? dominant : random.Next(names.Length);
                    Plant(n,px,pz,R(.65f,1.27f)*(1.13f-.46f*r));
                }
            }
            // A low verge, broken by sand channels and taller windward stems.
            for(int k=0;k<98;k++)
            {
                float x=R(-4.6f,4.6f);
                float z=R(1.55f,2.92f);
                float band=.5f+.5f*Mathf.Sin(x*2.6f+z*1.2f);
                if(band<.22f && R(0,1)<.78f) continue;
                int n=z>2.56f ? 0 : k%13==0 ? 4 : random.Next(names.Length);
                Plant(n,x,z,R(.57f,1.15f)*(.63f+.55f*band));
            }
            var mask=new Texture2D(res,res,TextureFormat.RGBA32,true,true){wrapMode=TextureWrapMode.Clamp};
            mask.SetPixels(pixels);
            mask.Apply(true,true);
            coast.SetTexture("_RootMask",mask);
            coast.SetVector("_RootBounds",new Vector4(13460,19446,1f/24,1f/24));
            foreach(string id in new[]{"Thatch","Understory"})
                coast.SetTexture("_"+id,AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ShoreGrass/"+id+".png"));
            coast.EnableKeyword("SHORE_GRASS");
            Debug.Log("Grass preview count "+root.childCount);
            eye.fieldOfView=57;
            yield return Save("Dunes",Ground(4,5)+Vector3.up*1.7f,Ground(.7f,1)+Vector3.up*.5f);
            yield return Save("Blades",Ground(.5f,3.7f)+Vector3.up*.35f,Ground(.2f,2)+Vector3.up*.29f);
            const int width=1920,height=1080,fps=30;
            var video=new VideoTrackAttributes {width=width,height=height,frameRate=new MediaRational(fps),
                includeAlpha=false,bitRateMode=VideoBitrateMode.High};
            var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            var frame=new Texture2D(width,height,TextureFormat.RGBA32,false);
            Time.captureFramerate=fps;
            using(var encoder=new MediaEncoder("Art/ShoreGrass/GrassWalk.mp4",video))
            {
                for(int shot=0;shot<3;shot++)
                {
                    eye.fieldOfView=shot==0 ? 45 : 58;
                    for(int k=-5;k<fps*6;k++)
                    {
                        float t=Mathf.Max(0,k)/(fps*6f-1);
                        Vector3 pos,aim;
                        if(shot==0)
                        {
                            float x=Mathf.Lerp(-2.8f,-.32f,t);
                            pos=Ground(x,3.57f)+Vector3.up*.29f;
                            aim=Ground(x+.35f,2.31f)+Vector3.up*.2f;
                        }
                        else if(shot==1)
                        {
                            float x=Mathf.Lerp(3.1f,-3.35f,t);
                            pos=Ground(x,3.8f)+Vector3.up*1.7f;
                            aim=Ground(x-1.3f,.46f)+Vector3.up*.38f;
                        }
                        else
                        {
                            float x=Mathf.Lerp(-3.9f,2.2f,t);
                            pos=Ground(x,6.7f)+Vector3.up*1.7f;
                            aim=Ground(x+1.5f,.2f)+Vector3.up*1.1f;
                        }
                        var angles=Quaternion.LookRotation(aim-pos).eulerAngles;
                        InspectAt(pos,angles.y,angles.x);
                        yield return null;
                        if(k<0) continue;
                        var prev=RenderTexture.active;
                        eye.targetTexture=rt;
                        eye.Render();
                        eye.targetTexture=null;
                        RenderTexture.active=rt;
                        frame.ReadPixels(new Rect(0,0,width,height),0,0);
                        RenderTexture.active=prev;
                        frame.Apply(false);
                        if(!encoder.AddFrame(frame)) throw new IOException("Grass capture failed");
                        if(k%45==0)
                        {
                            File.WriteAllBytes("Builds/Verge"+shot+"-"+k+".png",frame.EncodeToPNG());
                            Debug.Log("Grass film "+shot+" frame "+k);
                        }
                    }
                }
            }
            Time.captureFramerate=0;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(frame);
            Destroy(mask);
            Debug.Log("Grass film complete");
        }
    }
}
#endif
