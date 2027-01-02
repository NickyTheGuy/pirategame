using UnityEngine;
using PG.CrewBases1710;

namespace PirateGame.Shipwright
{
    // Registry follows the commission, never the length band, berth or gun crew.
    internal enum Registry : byte { English, Spanish, French, Dutch }

    internal static class MerchantCrew
    {
        internal static Registry Nation(int code)=>code switch
        {
            24 or 25 or 34 or 35 or 38 or 39 or 48 or 49 => Registry.Spanish,
            23 or 30 or 31 or 43 => Registry.French,
            20 or 36 or 37 or 46 or 47 => Registry.Dutch,
            _ => Registry.English
        };

        internal static string Tongue(Registry nation)=>nation switch
        {
            Registry.Spanish=>"es", Registry.French=>"fr", Registry.Dutch=>"nl", _=>"en"
        };

        internal sealed class Person
        {
            internal readonly string Name,Face,Hair,Beard;
            internal readonly string[] Clothes;
            internal readonly Color Cloth,Trim;
            internal Person(string name,string face,string hair,string beard,string clothes,int cloth,int trim)
            {
                Name=name;Face=face;Hair=hair;Beard=beard;
                Clothes=clothes.Split(' ');
                Cloth=Dye(cloth);Trim=Dye(trim);
            }
            static Color Dye(int hex)=>new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);
        }

        // Use the work cuts, aprons and tools skinned to 02U. Keep the shirt
        // and waistcoat pairs together so their existing inner cuts still fit.
        internal static readonly Person[][] Roll={
            new Person[]{
                new("Thomas Ward","Ralph","Pewter-Queue","Short-Beard","Round-Felt Linen-Full Tar-Jacket Spotted-Kerchief Broad-Belt Moss-Breeches Dark-Hose Buckle-Shoes Guinea-Fob",0xc2dbee,0x506987),
                new("Ned Pike","Edmund","Wheat-Sweep",null,"Monmouth-Cap Linen-Rolled Silk-Neckerchief Coiled-Line Striped-Slops Work-Shoes Olive-Sash",0xffe2bd,0x985747),
                new("Jonas Field","Jonas","Chestnut-Crop","Anchor-Beard","Olive-Workshirt Pitch-Apron Bib-Chisels Broad-Belt Walnut-Breeches Oat-Hose Buckle-Shoes",0xb5ccd7,0xbfa978),
                new("Will Fry","Kit","Short-Curls","Waxed-Tips","Green-Headcloth Linen-Tied Buff-Waistcoat Coal-Breeches Dark-Hose Buckle-Shoes Brass-Rule",0xe2dfd1,0x879ebb),
                new("Bess Cole","Bridget","Chestnut-Coils",null,"Linen-Rolled Carpenters-Vest Half-Apron Canvas-Slops Work-Shoes Loop-Chisels Black-Sash",0xc6dfee,0xd49975)
            },
            new Person[]{
                new("Diego Ríos","Kit","Raven-Waves","Waxed-Tips","Cocked-Felt Linen-Tied Buff-Waistcoat Silk-Neckerchief Gold-Sash Coal-Breeches Dark-Hose Buckle-Shoes Guinea-Pendant",0xffefc7,0xb0543f),
                new("Alonso Vera","Jonas","Short-Curls","Short-Beard","Yellow-Headcloth Linen-Rolled Spotted-Kerchief Striped-Slops Work-Shoes Coiled-Line Hoop-Left",0xffcfac,0xe7a558),
                new("Baltasar Gil","Ralph","Powder-Grey","Salt-Beard","Round-Felt Olive-Workshirt Broad-Belt Pitch-Apron Bib-Chisels Ochre-Slops Oat-Hose Buckle-Shoes",0xf1d0a9,0x985e43),
                new("Mateo Paz","Edmund","Chestnut-Crop",null,"Linen-Rolled Gunners-Jerkin Gold-Sash Moss-Breeches Dark-Hose Work-Shoes Fuse-Line",0xffebda,0xb37c51),
                new("Inés Vega","Nell","Copper-Knot",null,"Green-Headcloth Linen-Rolled Half-Apron Black-Sash Adze-Loop Canvas-Slops Work-Shoes",0xffd7af,0xe5ba7f)
            },
            new Person[]{
                new("Étienne Le Roy","Jonas","Tied-Locks","Forked-Goatee","Surgeons-Tricorn Linen-Cropped Surgery-Waistcoat Ivory-Cravat Watch-Chain Walnut-Breeches Linen-Hose Buckle-Shoes",0xe7edf8,0x97bfe2),
                new("Luc Martin","Kit","Dark-Waves",null,"Round-Felt Linen-Rolled Carpenters-Vest Black-Sash Canvas-Slops Work-Shoes Block-Tackle",0xfff5ce,0x7493b8),
                new("Rémy Picard","Edmund","Fair-Curls",null,"Yellow-Headcloth Linen-Full Tar-Jacket Spotted-Kerchief Ochre-Slops Oat-Hose Buckle-Shoes",0xadd7f3,0xeeae80),
                new("Yves Le Goff","Ralph","Silver-Queue","Sea-Foam","Monmouth-Cap Olive-Workshirt Pitch-Apron Oak-Mallet Broad-Belt Walnut-Breeches Oat-Hose Buckle-Shoes",0xbedaf3,0x938879),
                new("Anne Morel","Alice","Flax-Braid",null,"Linen-Tied Buff-Waistcoat Silk-Neckerchief Guinea-Fob Moss-Breeches Dark-Hose Buckle-Shoes",0xf9edd2,0x74a8cf)
            },
            new Person[]{
                new("Pieter de Wit","Edmund","Auburn-Locks","Anchor-Beard","Round-Felt Linen-Tied Buff-Waistcoat Silk-Neckerchief Reading-Spectacles Guinea-Fob Coal-Breeches Oat-Hose Buckle-Shoes",0xffedc8,0xb57548),
                new("Jan Vos","Ralph","Pewter-Queue","Sea-Foam","Monmouth-Cap Linen-Rolled Gunners-Jerkin Broad-Belt Canvas-Slops Work-Shoes Hoop-Right",0xd4e9d8,0xb9a875),
                new("Willem Smit","Kit","Tied-Locks","Waxed-Tips","Linen-Rolled Carpenters-Vest Half-Apron Loop-Chisels Adze-Loop Walnut-Breeches Dark-Hose Buckle-Shoes",0xf4d6ae,0x85b19f),
                new("Dirk Bakker","Jonas","Short-Curls","Short-Beard","Green-Headcloth Linen-Full Tar-Jacket Broad-Belt Ochre-Slops Oat-Hose Buckle-Shoes Block-Tackle",0xd4e6cc,0xd98d57),
                new("Lijsbeth Kok","Joan","Silver-Chignon",null,"Round-Felt Linen-Rolled Spotted-Kerchief Olive-Sash Coiled-Line Striped-Slops Work-Shoes",0xe2e5c0,0xc58e58)
            }
        };

        internal static Person Pick(int code,int post)
        {
            var roll=Roll[(int)Nation(code)];
            // A and B carry different mates. The master stays by the helm.
            return roll[post==0 ? 0 : 1+(post-1+2*(code&1))%4];
        }

        static readonly int baseDye=Shader.PropertyToID("_BaseColor");
        internal static Person Dress(JackalRig rig,int code,int post)
        {
            var person=Pick(code,post);
            var w=rig.Clothes;
            w.SelectIdentity(person.Face);
            w.Restyle(person.Hair,person.Beard);
            w.Replace(person.Clothes,w.Fit);
            var dye=new MaterialPropertyBlock();
            foreach(var piece in w.Library.items)
            {
                if(!w.Worn.TryGetValue(piece.slot,out string id) || id!=piece.id)continue;
                var item=rig.Parts[id];
                if(piece.slot is not ("Shirt" or "Waistcoat" or "Hat" or "Coat" or "Sash" or "Neckwear" or "Apron")) continue;
                var tint=piece.slot=="Shirt" ? person.Cloth : person.Trim;
                if(post>=5)tint=Color.Lerp(tint,post<9 ? new Color(.4f,.58f,.55f) : new Color(.76f,.47f,.31f),.55f);
                item.GetPropertyBlock(dye);
                dye.SetColor(baseDye,tint);
                item.SetPropertyBlock(dye);
            }
            return person;
        }
    }
}
