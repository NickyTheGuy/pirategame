using System;
using UnityEngine;
using PirateGame.Gunnery;

namespace PirateGame.Shipwright
{
    // Blender plans in metres. The open waist is always y=0. Both the
    // authority and clients use the same station order for a commission.
    [Serializable]
    internal sealed class WarshipPlan
    {
#pragma warning disable 0649
        [Serializable] class Book { public WarshipPlan[] plans; }
        [Serializable] internal struct Post { public Vector3 at; public int deck; public PatrolRange.WatchRole role; }
        [Serializable] internal struct Gun { public Vector3 at; public int hand,side; public bool bow; public float scale; [NonSerialized] public int lane; }
        [Serializable] internal struct Stair
        {
            public float x,start,end,top,bottom;
            internal Vector3 Rim => new(x,top,start);
            internal Vector3 Foot => new(x,bottom,end);
            internal float Height(float z) => Mathf.Lerp(top,bottom,Mathf.InverseLerp(start,end,z));
        }
        [Serializable] internal struct Box { public float x,z,w,l; }
        [Serializable] internal class Deck
        {
            public int id;
            public float y,start,end,first,step;
            public float[] width;
            public Box[] boxes;
            internal float Rail(float z)
            {
                float f=Mathf.Clamp((z-first)/step,0,width.Length-1.001f);
                return Mathf.Lerp(width[(int)f],width[(int)f+1],f-(int)f);
            }
        }
        public int code;
        public string key,title;
        public float gate,length,beam,water;
        public Deck[] decks;
        public Stair[] stairs;
        public Post[] posts;
        public Gun[] guns;
#pragma warning restore 0649
        internal Vector2[] sections;
        internal Deck waist;
        internal int firstRifle;
        internal Vector3[] working;

        // Mooring posts alternate between the rails. The mirrored position
        // sometimes belongs to a rifleman or shipwright. Leave them their
        // station and find the closest free footing beside the same breech.
        void PlaceGunners()
        {
            working=new Vector3[guns.Length];
            for(int i=0;i<guns.Length;i++)
            {
                var g=guns[i];
                // Prefer the open side of the tackle. A musketeer often
                // stands in just one of the two gaps beside a weather gun.
                if(!g.bow)
                {
                    float Space(int side)
                    {
                        float gap=.85f;
                        var point=g.at-Vector3.forward*(g.side*side*1.18f);
                        point.y-=.79f*g.scale;
                        foreach(var man in posts)
                        {
                            if(man.role==PatrolRange.WatchRole.Gunner || Mathf.Abs(man.at.y-point.y)>.5f) continue;
                            gap=Mathf.Min(gap,Vector3.Distance(point,man.at));
                        }
                        foreach(var gun in guns)
                        {
                            if(gun.at==g.at || gun.side!=g.side || Mathf.Abs(gun.at.y-g.at.y)>.5f) continue;
                            gap=Mathf.Min(gap,Mathf.Abs(point.z-gun.at.z)-.92f);
                        }
                        return gap;
                    }
                    int side=g.at.z>0 ? g.side : -g.side;
                    guns[i].lane=Space(-side)>Space(side)+.12f ? -side : side;
                }
                var home=posts[g.hand].at;
                home.x=g.side*Mathf.Abs(home.x);
                if(g.bow) home=new Vector3(g.at.x,0,g.at.z-1.87f);
                working[i]=home;
                for(int k=0;k<=80;k++)
                {
                    int ring=(k+7)/8;
                    float angle=k*Mathf.PI/4;
                    var at=home+new Vector3(-g.side*Mathf.Cos(angle),0,Mathf.Sin(angle))*(ring*.14f);
                    if(!Floor(at,out float y) || Mathf.Abs(y-at.y)>.01f) continue;
                    bool clear=true;
                    for(int j=0;j<posts.Length;j++)
                    {
                        if(posts[j].role==PatrolRange.WatchRole.Gunner || g.bow && j==1)continue;
                        if(CharacterBody.Blocks(at,at,posts[j].at,.79f)){clear=false;break;}
                    }
                    if(!clear)continue;
                    working[i]=at;
                    break;
                }
            }
        }
        internal float Rail => waist.Rail(gate);
        internal float Aisle => Mathf.Max(1.08f,Rail-2.62f);
        // The ship's berth only identifies the formation slot. Its actual
        // gun positions determine where the extra planks can land.
        float[] crossings;
        internal float Crossing(int index) => crossings[index];
        void PlaceCrossings()
        {
            crossings=new float[4];
            for(int i=0;i<crossings.Length;i++)
            {
                float centre=gate+(i-2)*2.95f;
                crossings[i]=centre;
                for(int j=0;j<35;j++)
                {
                    float z=centre+j*.05f*(j%2==0 ? -1 : 1);
                    if(waist.Rail(z)<Aisle+.35f) continue;
                    bool blocked=false;
                    foreach(var box in waist.boxes)
                        if(Mathf.Abs(box.x)+box.w*.5f+.06f>Aisle && Mathf.Abs(box.z-z)<box.l*.5f+.19f)
                        { blocked=true; break; }
                    if(blocked) continue;
                    crossings[i]=z;
                    break;
                }
            }
        }
        internal float Rise => Ocean.Level-water;
        internal FleetSupport Support {get;private set;}
        internal float Span => Mathf.Max(2.2f,(Rise-Boarding.RailHeight)*1.65f+.65f);
        static WarshipPlan[] library;
        internal static WarshipPlan Get(int id)
        {
            if(id<4) return null;
            if(library==null)
            {
                library=new WarshipPlan[20];
                foreach(var p in JsonUtility.FromJson<Book>(Resources.Load<TextAsset>("Warships/Plans").text).plans)
                {
                    library[p.code]=p;
                    p.Support=new FleetSupport(p);
                    p.waist=Array.Find(p.decks,d=>d.id==1);
                    p.PlaceCrossings();
                    p.PlaceGunners();
                    p.firstRifle=Array.FindIndex(p.posts,h=>h.role==PatrolRange.WatchRole.Rifleman);
                    p.sections=new Vector2[8];
                    for(int i=0;i<8;i++){
                        float z=p.length*(i-3.5f)/8;
                        p.sections[i]=new Vector2(z,Mathf.Min(p.beam*.5f,p.waist.Rail(z)+.22f));
                    }
                }
            }
            return library[id];
        }

        // Follow the nearest continuous floor. Repeated flights go down at
        // the same longitudinal position, so never choose by x/z alone.
        internal bool Floor(Vector3 at,out float y,bool avoid=true)
        {
            float gap=1.14f;
            y=0;
            if(Mathf.Abs(at.z-gate)<.58f && Mathf.Abs(at.y)<.68f &&
                Mathf.Abs(at.x)<Rail+.36f && Mathf.Abs(at.x)>Rail-1.4f) return true;
            foreach(var s in stairs)
            {
                if(Mathf.Abs(at.x-s.x)>.66f || (at.z-s.start)*(at.z-s.end)>0) continue;
                float level=s.Height(at.z);
                float delta=Mathf.Abs(at.y-level);
                if(delta<.44f){y=level;return true;}
            }
            bool found=false;
            foreach(var d in decks)
            {
                float dist=Mathf.Abs(at.y-d.y);
                if(dist>=gap || at.z<d.start+.14f || at.z>d.end-.14f || Mathf.Abs(at.x)>d.Rail(at.z)-.29f) continue;
                bool blocked=false;
                if(avoid) foreach(var box in d.boxes)
                    if(Mathf.Abs(at.x-box.x)<box.w*.5f+.06f && Mathf.Abs(at.z-box.z)<box.l*.5f+.06f)
                    {blocked=true;break;}
                if(blocked) continue;
                foreach(var s in stairs)
                    if(Mathf.Abs(at.x-s.x)<.65f && d.y==s.top && (at.z-s.start)*(at.z-s.end)<0)
                        blocked=true;
                if(blocked) continue;
                y=d.y;
                gap=dist;
                found=true;
            }
            return found;
        }
    }
}
