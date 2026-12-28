using PG.CrewBases1710;
using PG.Enemy1710;
using UnityEngine;

namespace PirateGame
{
    // Four clothing nibbles and five accessory bytes leave the top byte free.
    // Encode only the three base slots. Extra pistols keep their own seat IDs.
    internal readonly struct WeaponKit
    {
        internal const ulong Clothes=(1UL<<56)-1;
        readonly byte bits;
        internal WeaponKit(ulong look) => bits=(byte)(look>>56);
        // The top pair distinguishes free hands, a task, and an empty belt
        // holster or scabbard while its weapon is in the player's hand.
        internal bool Busy => bits>=64;
        internal bool BeltDrawn => bits>>6==2;
        internal bool BladeDrawn => bits>>6==3;
        internal Item Pistol => PistolAt(bits&3);
        internal Item Musket => ((bits>>2)&3) switch {
            1=>Item.Musket, 2=>Item.FineMusket, 3=>Item.OfficerMusket, _=>Item.Empty };
        internal Item Cutlass => ((bits>>4)&3) switch {
            1=>Item.Cutlass, 2=>Item.FineCutlass, 3=>Item.OfficerCutlass, _=>Item.Empty };
        internal static Item PistolAt(int grade) => grade switch {
            1=>Item.Flintlock, 2=>Item.FineFlintlock, 3=>Item.OfficerFlintlock, _=>Item.Empty };

        internal static int Grade(Item item) => item switch {
            Item.Flintlock or Item.Musket or Item.Cutlass=>1,
            Item.FineFlintlock or Item.FineMusket or Item.FineCutlass=>2,
            Item.OfficerFlintlock or Item.OfficerMusket or Item.OfficerCutlass=>3,
            _=>0 };

        // The same metre scale in both cameras, on the belt and in the rack.
        internal const float PistolScale=Shipwright.PirateModel.BodyScale*SlingLeather.Scale;
        internal static readonly Vector3 PistolOffset=new Vector3(0,.016f,.071f)*(1-PistolScale);
        static EnemyArmoury rack;
        static readonly EnemyWeapon[] models=new EnemyWeapon[9];
        internal static EnemyWeapon Model(Item kind)
        {
            int grade=Grade(kind);
            if(grade==0) throw new System.ArgumentOutOfRangeException(nameof(kind));
            int group=Stack.IsMusket(kind) ? 1 : Stack.IsCutlass(kind) ? 2 : 0;
            ref var model=ref models[3*group+grade-1];
            if(model) return model;
            if(!rack) rack=Resources.Load<EnemyArmoury>("FriendlyArmoury");
            string family=group==1 ? "Musket" : group==2 ? "Cutlass" : "Pistol";
            string finish=grade==1 ? "Service" : grade==2 ? "Fine" : "Officer";
            model=rack.Find(family,finish,finish);
            if(!model) throw new System.InvalidOperationException($"Missing {family} {finish}");
            return model;
        }

        static Transform staging;
        internal static EnemyWeapon Mount(Item kind,Transform parent,bool distant)
        {
            // The fleet preview samples a non-legacy clip on enable. Friendly
            // guns use the live shot and reload clocks instead. Disable the
            // sampler before its first activation, without editing the prefab.
            if(!staging)
            {
                staging=new GameObject("Armoury staging").transform;
                staging.gameObject.SetActive(false);
            }
            var item=Object.Instantiate(Model(kind),staging,false);
            item.enabled=false;
            item.SetDistant(distant);
            item.transform.SetParent(parent,false);
            return item;
        }
    }

    internal sealed partial class Inventory
    {
        internal ulong Look(int drawn=-1,bool busy=false)
        {
            int Visible(int slot) => drawn==slot ? 0 : WeaponKit.Grade(slots[slot].Kind);
            int action=drawn==Pistol ? 2 : drawn==Melee ? 3 : busy || drawn>=0 ? 1 : 0;
            int bits=Visible(Pistol)|(Visible(Rifle)<<2)|(Visible(Melee)<<4)|(action<<6);
            return Attire|((ulong)bits<<56);
        }
    }
}
