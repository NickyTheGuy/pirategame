using UnityEngine;
using System;
namespace PG.Enemy1710 {
    public sealed class EnemyArmoury : ScriptableObject {
        public EnemyWeapon[] models;
        public EnemyWeapon Find(string id){return Array.Find(models,m=>m.id==id);}
        public EnemyWeapon Find(string family,string finish,string combatGrade){
            return Array.Find(models,m=>m.family==family&&m.finish==finish&&m.combatGrade==combatGrade);
        }
    }
}
