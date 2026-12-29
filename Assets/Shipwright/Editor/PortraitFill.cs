using System;
using UnityEditor;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // The eight wardrobe portraits share a rotated face island. Lift its
    // darker tones under the brim once, before compression and mip generation.
    sealed class PortraitFill : AssetPostprocessor
    {
        void OnPostprocessTexture(Texture2D texture)
        {
            if(!assetPath.StartsWith("Assets/Shipwright/Wardrobe/Face_",StringComparison.Ordinal)
                || !assetPath.EndsWith(".png",StringComparison.Ordinal)) return;

            int width=texture.width, height=texture.height;
            var pixels=texture.GetPixels32();
            for(int y=(int)(height*.16f);y<height*.44f;y++)
            for(int x=(int)(width*.60f);x<width*.79f;x++)
            {
                float u=((x+.5f)/width-.694f)*11.5f;
                float v=((y+.5f)/height-.302f)*7.6f;
                float mask=1-u*u-v*v;
                if(mask<=0)continue;
                int i=y*width+x;
                var p=pixels[i];
                if(p.a==0)continue;
                float gain=1+mask*(.30f-.19f*p.r/255f);
                pixels[i]=new Color32(Scale(p.r,gain),Scale(p.g,gain),Scale(p.b,gain),p.a);
            }
            texture.SetPixels32(pixels);
            texture.Apply(true,false);
        }

        static byte Scale(byte channel,float gain) =>
            (byte)Mathf.Min(255,Mathf.RoundToInt(channel*gain));
    }
}
