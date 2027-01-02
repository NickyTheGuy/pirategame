using UnityEngine;
using PG.Enemy1710;
using System.Collections.Generic;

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
            internal readonly string Cut,Name,Face,Hair,Beard;
            internal readonly bool Hat;
            internal readonly int Mask;
            internal Person(string cut,string name,string face,string hair,string beard,bool hat,int mask)
            {
                Cut=cut;Name=name;Face=face;Hair=hair;Beard=beard;Hat=hat;Mask=mask;
            }
        }

        // All 20 patterns come from Tools/TradeTailor.py. The body, hair,
        // poses and armoury stay on the master. The clothes are exclusive.
        internal static readonly Person[][] Roll={
            new Person[]{
                new("Trade00","Thomas Ward","Ralph","Pewter-Queue","Short-Beard",true,247),
                new("Trade01","Ned Pike","Edmund","Wheat-Sweep",null,true,241),
                new("Trade02","Jonas Field","Jonas","Chestnut-Crop","Anchor-Beard",false,241),
                new("Trade03","Will Fry","Kit","Short-Curls","Waxed-Tips",true,247),
                new("Trade04","Bess Cole","Bridget","Chestnut-Coils",null,true,247)},
            new Person[]{
                new("Trade10","Diego Ríos","Kit","Raven-Waves","Waxed-Tips",true,247),
                new("Trade11","Alonso Vera","Jonas","Short-Curls","Short-Beard",true,241),
                new("Trade12","Baltasar Gil","Ralph","Powder-Grey","Salt-Beard",true,241),
                new("Trade13","Mateo Paz","Edmund","Chestnut-Crop",null,false,247),
                new("Trade14","Inés Vega","Nell","Copper-Knot",null,true,241)},
            new Person[]{
                new("Trade20","Étienne Le Roy","Jonas","Tied-Locks","Forked-Goatee",true,247),
                new("Trade21","Luc Martin","Kit","Dark-Waves",null,false,241),
                new("Trade22","Rémy Picard","Edmund","Fair-Curls",null,true,241),
                new("Trade23","Yves Le Goff","Ralph","Silver-Queue","Sea-Foam",true,247),
                new("Trade24","Anne Morel","Alice","Flax-Braid",null,true,247)},
            new Person[]{
                new("Trade30","Pieter de Wit","Edmund","Auburn-Locks","Anchor-Beard",true,247),
                new("Trade31","Jan Vos","Ralph","Pewter-Queue","Sea-Foam",true,241),
                new("Trade32","Willem Smit","Kit","Tied-Locks","Waxed-Tips",true,241),
                new("Trade33","Dirk Bakker","Jonas","Short-Curls","Short-Beard",true,247),
                new("Trade34","Lijsbeth Kok","Joan","Silver-Chignon",null,true,247)}
        };

        internal static Person Pick(int code,int post)
        {
            var roll=Roll[(int)Nation(code)];
            return roll[post==0 ? 0 : 1+(post-1+2*(code&1))%4];
        }

        static readonly Dictionary<string,SkinnedMeshRenderer> patterns=new();
        static Material homespun;
        static void Load()
        {
            if(homespun)return;
            patterns.Clear();
            var source=Resources.Load<GameObject>("MerchantCuts");
            foreach(var r in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))patterns.Add(r.name,r);
            var atlas=Resources.Load<Texture2D>("TradeWeave");
            if(!atlas || patterns.Count!=20)throw new System.InvalidOperationException("Missing merchant tailoring");
            homespun=new Material(Resources.Load<Shader>("WatchCloth")){
                name="Merchant homespun",hideFlags=HideFlags.HideAndDontSave};
            homespun.SetTexture("_BaseMap",atlas);
            homespun.SetFloat("_Smoothness",.17f);
        }

        static readonly string[] otherFaces={"Kit","Edmund","Jonas","Ralph"};
        static readonly string[] otherHair={"Short-Curls","Powder-Grey","Dark-Waves","Fair-Curls","Auburn-Locks"};
        static readonly string[] otherBeards={"Forked-Goatee","Sea-Foam",null,"Waxed-Tips","Salt-Beard"};
        internal static Person Dress(JackalRig rig,int code,int post)
        {
            Load();
            var person=Pick(code,post);
            var w=rig.Clothes;
            int extra=(post+code)%otherHair.Length;
            w.SelectIdentity(post<5 ? person.Face : otherFaces[(post+post/4+code)%otherFaces.Length]);
            w.Restyle(post<5 ? person.Hair : otherHair[extra],post<5 ? person.Beard : otherBeards[extra]);
            var source=patterns[person.Cut];
            var outfit=rig.GetComponent<EnemyOutfit>();
            var bones=new Dictionary<string,Transform>();
            foreach(var bone in w.Surface.bones)bones[bone.name]=bone;
            var binding=source.bones;
            for(int i=0;i<binding.Length;i++)binding[i]=bones[binding[i].name];
            outfit.Tailor(person.Cut,person.Mask,person.Hat,source.sharedMesh,homespun,binding);
            return person;
        }
    }
}
