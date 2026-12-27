using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        readonly JackalRig pirate;
        int sleeveFace=-1;
        internal byte Worn { get; private set; }
        internal JackalRig Wardrobe => pirate;

        internal void Dress(byte worn,ushort strap=0,ulong attire=0,int face=-1)
        {
            Worn=worn;
            if(pirate)
            {
                if(face<0)
                {
                    face=role==Player ? WardrobeItems.PlayerFace((uint)Recruit) : role;
                    for(int i=0;i<4;i++) if((worn&(1<<i))!=0) attire|=1UL<<(i*4);
                }
                pirate.Wear(attire,face);
            }
            else if(Jackal(role))
            {
                // The standalone first-person sleeve mesh has its own grip shapes.
                var props=new MaterialPropertyBlock();
                props.SetVector("_Worn",new Vector4(worn&1,(worn>>1)&1,(worn>>2)&1,(worn>>3)&1));
                body.SetPropertyBlock(props);
                if(face>=0 && face!=sleeveFace)
                {
                    sleeveFace=face;
                    props.Clear();
                    props.SetTexture("_HandSkin",JackalRig.HandSkin(face));
                    props.SetFloat("_MatchHands",1);
                    body.SetPropertyBlock(props,1);
                }
            }
            FitStrap(strap);
        }

        internal static void DrawOutfit(int role,ulong attire,int face,Matrix4x4 model,CommandBuffer draw,
            Material shader,MaterialPropertyBlock props,ushort strap)
        {
            props.SetVector("_Worn",Vector4.zero);
            JackalRig.Inspect(attire,face,model,draw,shader,props,strap);
        }
    }
}
