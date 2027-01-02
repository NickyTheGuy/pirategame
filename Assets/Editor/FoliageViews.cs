using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using PirateGame;
using System.IO;

public static class FoliageViews
{
    // Run from batch mode in a spare scene. The two atlases use four columns
    // of angles by two rows. Keep the pivot in the same place at every angle.
    public static void Bake()
    {
        var config=Resources.Load<IslandFlora>("WindwardFlora");
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        var sun=new GameObject("Sun").AddComponent<Light>();
        sun.type=LightType.Directional;
        sun.transform.rotation=Quaternion.Euler(38,-48,0);
        sun.color=new Color(1,.88f,.7f);
        sun.intensity=2.1f;
        RenderSettings.sun=sun;
        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.65f,.71f,.81f);
        var cam=new GameObject("Atlas").AddComponent<Camera>();
        cam.orthographic=true;
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=Color.black;
        cam.allowHDR=false;
        cam.aspect=1;
        cam.farClipPlane=80;
        var widths=File.ReadAllText("Art/IslandFlora/GroundSizes.txt").Trim().Split(',');
        foreach(bool small in new[]{false,true})
        {
            int cols=small?6:5,rows=small?5:4,n=small?96:192;
            var dst=new Texture2D(cols*4*n,rows*2*n,TextureFormat.RGBA32,false);
            // Resolve four binary silhouette samples ourselves. A black MSAA
            // resolve cannot distinguish a partly covered leaf from a dark one.
            int side=n*2;
            var samples=new Texture2D(side,side,TextureFormat.RGBA32,false);
            var tile=new Color32[n*n];
            var rt=RenderTexture.GetTemporary(side,side,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,1);
            cam.targetTexture=rt;
            for(int index=0;index<cols*rows;index++)
            {
                int type=small?(index<18?20+index:32+index):index;
                float span=small?float.Parse(widths[index].TrimEnd('f'),System.Globalization.CultureInfo.InvariantCulture):config.spans[index];
                var model=Object.Instantiate(config.models[type],Vector3.zero,Quaternion.identity);
                var group=model.GetComponent<LODGroup>();
                group.ForceLOD(0);
                foreach(var r in model.GetComponentsInChildren<MeshRenderer>())
                {
                    var props=new MaterialPropertyBlock();
                    props.SetFloat("_WindStrength",0);
                    r.SetPropertyBlock(props);
                }
                cam.orthographicSize=.5f*span;
                cam.transform.position=new Vector3(0,span*(small?.44f:.49f),-32);
                for(int a=0;a<8;a++)
                {
                    model.transform.rotation=Quaternion.Euler(0,45*a,0);
                    cam.Render();
                    RenderTexture.active=rt;
                    samples.ReadPixels(new Rect(0,0,side,side),0,0,false);
                    var src=samples.GetPixels32();
                    for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                    {
                        Color sum=Color.clear;
                        for(int j=0;j<4;j++)
                        {
                            var c=src[(2*y+j/2)*side+2*x+j%2];
                            if(c.r+c.g+c.b<=9)continue;
                            c.a=255;
                            sum+=((Color)c).linear;
                        }
                        // Store premultiplied linear RGB through the sRGB encoder.
                        tile[y*n+x]=(sum*.25f).gamma;
                    }
                    dst.SetPixels32((index%cols+a%4*cols)*n,(index/cols+a/4*rows)*n,n,n,tile);
                    RenderTexture.active=null;
                }
                Object.DestroyImmediate(model);
            }
            cam.targetTexture=null;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(samples);
            var pixels=dst.GetPixels32();
            int painted=0;
            for(int k=0;k<pixels.Length;k++)
            {
                if(pixels[k].a>0)painted++;
            }
            if(painted<pixels.Length/100||painted>pixels.Length*.92f)throw new System.Exception("Invalid foliage coverage "+painted);
            dst.SetPixels32(pixels);dst.Apply();
            var path="Builds/"+(small?"LowViews":"TreeViews")+".png";
            File.WriteAllBytes(path,dst.EncodeToPNG());
            Debug.Log($"Baked {path} coverage {(float)painted/pixels.Length}");
            Object.DestroyImmediate(dst);
        }
    }
}
