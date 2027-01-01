#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // CarvelImporter runs before the fleet is available via Resources.Load.
    // Build the same carving in waist coordinates from its source plans, without
    // touching the live fleet, crew positions or the cached combat plans.
    public sealed class DeckShadeSource
    {
        [Serializable] sealed class Roster { public PirateHull[] ships=null; }
        [Serializable] sealed class Book { public WarshipPlan[] plans=null; }
        readonly PirateHull[] ships;
        readonly WarshipPlan[] plans;

        public DeckShadeSource(string roster,string book)
        {
            ships=JsonUtility.FromJson<Roster>(roster).ships;
            plans=JsonUtility.FromJson<Book>(book).plans;
        }

        public float QuarterHeight(int tier)=>ships[tier-1].QuarterHeight;

        public void Carve(string key,out Vector3[] vertices,out List<int> indices)
        {
            int tier=key[1]-'0';
            DeckJoinery plan;
            if(key[0]=='P') plan=ships[tier-1].Joinery;
            else
            {
                var hull=Array.Find(plans,p=>p.key==key);
                if(hull==null) throw new ArgumentException("No deck plan for "+key);
                hull.waist=Array.Find(hull.decks,d=>d.id==1);
                hull.quarter=Array.Find(hull.decks,d=>d.id==2);
                plan=new DeckJoinery(hull);
            }
            var carving=new DeckCarving(plan,0);
            vertices=new Vector3[carving.vertices.Count];
            for(int i=0;i<vertices.Length;i++) vertices[i]=carving.vertices[i].p;
            indices=carving.indices;
        }
    }
}
#endif
