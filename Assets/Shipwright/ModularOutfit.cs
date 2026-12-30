using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        // The close meshes have a separate outer sleeve and wrist turnback.
        // Reuse the two original wardrobe atlases. Rectangles are the inset
        // UV islands of the corresponding garments in Crew-Bases.
        static Texture coat,linen;
        internal static Texture SleeveFabric(int style,out Vector4 arm,out Vector4 cuff)
        {
            bool formal=style is 1 or 10;
            if(style>0 && (formal ? !coat : !linen))
                foreach(var piece in Template.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if(piece.name=="Captains-Coat") coat=piece.sharedMaterial.GetTexture("_BaseMap");
                    if(piece.name=="Linen-Rolled") linen=piece.sharedMaterial.GetTexture("_BaseMap");
                    if(coat && linen) break;
                }
            var atlas=formal ? coat : linen;
            if(!atlas || style<=0 || style>=WardrobeItems.Looks.Length)
            {
                arm=new Vector4(0,0,.25f,.25f);
                cuff=new Vector4(.75f,0,.25f,.25f);
                return PirateModel.Clothing(PirateModel.Player,2);
            }
            arm=style switch
            {
                1=>new Vector4(.319f,.271f,.168f,.211f), // captain's wool
                3=>new Vector4(.611f,.813f,.175f,.169f), // tar jacket
                5=>new Vector4(.615f,.615f,.17f,.17f),   // tied linen
                6=>new Vector4(.617f,.014f,.167f,.172f), // workshirt
                8=>new Vector4(.82f,.216f,.16f,.162f),   // physician's coat
                10=>new Vector4(.519f,.013f,.213f,.222f), // full linen
                _=>new Vector4(.216f,.011f,.168f,.174f)  // rolled linen
            };
            cuff=style switch
            {
                1=>new Vector4(.012f,.011f,.191f,.221f), // gold sprigs
                3=>new Vector4(.82f,.013f,.161f,.17f),
                8=>new Vector4(.021f,.815f,.158f,.167f),
                _=>arm
            };
            return atlas;
        }

        internal static void DressGrip(Material grip,ulong attire,ref int last)
        {
            int style=(int)(attire>>4)&15;
            if(style==last) return;
            last=style;
            var atlas=SleeveFabric(style,out var arm,out var cuff);
            grip.SetTexture("_Weave",atlas);
            grip.SetVector("_SleeveUV",arm);
            grip.SetVector("_CuffUV",cuff);
        }
    }

    internal sealed partial class PirateModel
    {
        readonly JackalRig pirate;
        int sleeveFace=-1,sleeveStyle=-1;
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
                if(role==Player && face>=0)
                {
                    int style=(int)(attire>>4)&15;
                    if(sleeveStyle!=style)
                    {
                        sleeveStyle=style;
                        MaterialPropertyBlock cloth=null;
                        if(style>0)
                        {
                            cloth=new MaterialPropertyBlock();
                            var fabric=JackalRig.SleeveFabric(style,out var arm,out var cuff);
                            cloth.SetTexture("_BaseMap",fabric);
                            cloth.SetVector("_SleeveUV",arm);
                            cloth.SetVector("_CuffUV",cuff);
                        }
                        body.SetPropertyBlock(cloth,2);
                    }
                }
                else
                {
                    var props=new MaterialPropertyBlock();
                    props.SetVector("_Worn",new Vector4(worn&1,(worn>>1)&1,(worn>>2)&1,(worn>>3)&1));
                    body.SetPropertyBlock(props);
                }
                if(face>=0 && face!=sleeveFace)
                {
                    sleeveFace=face;
                    var props=new MaterialPropertyBlock();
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
