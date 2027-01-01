using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckView
    {
        // Same camera, sun and wave phase for the paired waterline photos.
        // Keep draw order and all surface effects identical in both shots.
        internal void CaptureOpaque(string name)
        {
            var saved=shallows;
            var depth=ocean.GetTexture("_BeforeSeaDepth") as RenderTexture;
            Debug.Log($"PG-Test shallow light {ocean.GetFloat("_ShallowLight")} queue {ocean.renderQueue} depth {depth}");
            if(depth)
            {
                var previous=RenderTexture.active;
                var sample=new Texture2D(depth.width,depth.height,TextureFormat.RFloat,false,true);
                try
                {
                    RenderTexture.active=depth;
                    sample.ReadPixels(new Rect(0,0,depth.width,depth.height),0,0,false);
                    var values=sample.GetPixelData<float>(0);
                    int close=0;
                    float low=1,high=0;
                    foreach(var raw in values)
                    {
                        float d=SystemInfo.usesReversedZBuffer ? raw : 1-raw;
                        low=Mathf.Min(d,low);
                        high=Mathf.Max(d,high);
                        if(d>.002f && d<.04f) close++;
                    }
                    Debug.Log($"PG-Test distance sample {depth.width}x{depth.height} range {low:F6} to {high:F6} near {close}");
                }
                finally { RenderTexture.active=previous; Destroy(sample); }
            }
            try
            {
                shallows=null;
                Capture(name,1920);
            }
            finally { shallows=saved; }
        }

        // Fleet rig drill only. Render the actual ocean with the ships hidden.
        // A dry interior leaves the clear colour visible. Test both the live
        // swell and a crest raised above the rail so every station is covered.
        internal bool CheckWaterline(int display=-1)
        {
            var sea=session.Sea;
            var centre=Vector3.zero;
            var rotation=Quaternion.identity;
            var hull=HullWaterline.Player(session.Vessel,WaterlineOffset);
            int slice=FleetWater.Player(session.PirateTier);
            if(display>=0)
            {
                var ship=exhibits[display].mooring;
                var pose=ship.At(sea.Time);
                centre=sea.ToDeck(pose.position);
                rotation=Quaternion.Inverse(sea.Rotation)*pose.rotation;
                hull=HullWaterline.Patrol(ship);
                slice=FleetWater.Navy(ship);
            }

            var profile=fleetWater.Section(slice);
            // Check measured planking at the ports independently of the
            // rendered cut. A rope used to pull these sections in by >1 m.
            if(slice==3 && profile.Width(-9.804f,-1.874f)<3.65f) return false;
            if((slice==8 || slice==17) && profile.Width(-5.46f,-1.764f)<7) return false;

            const int size=384, layer=31;
            const float altitude=48;
            float step=hull.Length*1.25f/size;
            var camera=new GameObject("PG-Test waterline").AddComponent<Camera>();
            camera.enabled=false;
            camera.orthographic=true;
            camera.orthographicSize=size*.5f*step;
            camera.aspect=1;
            camera.cullingMask=1<<layer;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.magenta;
            camera.allowMSAA=false;
            camera.allowHDR=false;
            camera.transform.SetPositionAndRotation(centre+rotation*Vector3.up*altitude,
                rotation*Quaternion.Euler(90,0,0));
            var target=RenderTexture.GetTemporary(size,size,24,RenderTextureFormat.ARGB32);
            var image=new Texture2D(size,size,TextureFormat.RGBA32,false);
            var old=RenderTexture.active;
            var position=surface.position;
            int through=0,inside=0,gaps=0,outside=0;
            try
            {
                // Isolate sea tiles from the sky, bilge, spray and damage effects.
                foreach(Transform tile in surface) tile.gameObject.layer=layer;
                camera.targetTexture=target;
                for(int pass=0;pass<2;pass++)
                {
                    bool raised=pass==1;
                    if(raised) surface.position=position+rotation*Vector3.up*20;
                    // An overhead view can see a trough under the keel.
                    // Limit the live pass to depths with protected timber.
                    float depth=raised ? 0 : 1-hull.Level;
                    camera.farClipPlane=altitude+depth;
                    camera.Render();
                    RenderTexture.active=target;
                    image.ReadPixels(new Rect(0,0,size,size),0,0,false);
                    var pixels=image.GetPixelData<Color32>(0);
                    for(int row=0;row<size;row++)
                    {
                        float z=(row+.5f-size*.5f)*step;
                        float width=profile.Width(z,0);
                        if(width<.4f) continue;
                        // Only count positions inside every cross section
                        // between the far plane and the deck.
                        for(float y=0;y<depth;y+=14f/127)
                            width=Mathf.Min(width,profile.Width(z,-y));
                        width=Mathf.Min(width,profile.Width(z,-depth));
                        for(int col=0;col<size;col++)
                        {
                            float x=Mathf.Abs((col+.5f-size*.5f)*step);
                            var c=pixels[row*size+col];
                            bool dry=c.r>210 && c.g<50 && c.b>210;
                            if(x<width-.05f) { inside++; if(!dry) through++; }
                            if(raised && x>width+.11f && x<width+.30f) { outside++; if(dry) gaps++; }
                        }
                    }
                }
            }
            finally
            {
                surface.position=position;
                foreach(Transform tile in surface) tile.gameObject.layer=surface.gameObject.layer;
                camera.targetTexture=null;
                RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(target);
                Destroy(image);
                Destroy(camera.gameObject);
            }
            Debug.Log($"PG-Test hull slice {slice} water inside {through}/{inside} exterior gaps {gaps}/{outside}");
            return inside>1000 && outside>100 && through==0 && gaps==0;
        }
    }
}
