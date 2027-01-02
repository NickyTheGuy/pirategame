using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // The renderer and the voyage authority read the same ship-local placements.
    internal sealed class StorePlan
    {
        internal enum Kind { Barrel, Pail, Coil, PinRail, Canvas, Tools, Shot }
        internal readonly struct Item
        {
            internal readonly Kind kind;
            internal readonly Vector3 at;
            internal readonly Quaternion rotation;
            internal readonly float scale;
            internal readonly uint bit;

            internal Item(BinaryReader file,int slot)
            {
                kind=(Kind)file.ReadInt32();
                at=new Vector3(file.ReadSingle(),file.ReadSingle(),file.ReadSingle());
                rotation=Quaternion.Euler(0,file.ReadSingle(),0);
                scale=file.ReadSingle();
                bit=0;
                if(kind is Kind.Barrel or Kind.Canvas or Kind.PinRail)
                {
                    if(slot>=32) throw new InvalidDataException("Too many breakable stores on one deck");
                    bit=1u<<slot;
                }
            }
        }

        // A cask is round. Long fittings have a straight side with rounded ends
        // so a sailor can slide along the bundle without catching between circles.
        readonly struct Footprint
        {
            readonly Vector3 centre, axis;
            readonly float half, radius, reach;
            internal readonly uint bit;

            internal Footprint(Item item,float length,float width)
            {
                centre=item.at;
                bit=item.bit;
                axis=item.rotation*(item.kind==Kind.Canvas ? Vector3.forward : Vector3.right);
                half=(length-width)*.5f*item.scale;
                radius=width*.5f*item.scale+CharacterBody.Radius;
                reach=half+radius;
            }

            internal float Start=>centre.z-reach-.01f;
            internal float End=>centre.z+reach+.01f;
            internal float Height=>centre.y;
            internal bool Overlaps(float z)=>Mathf.Abs(centre.z-z)<=reach+Strip*.5f+.01f;

            internal bool Blocks(Vector3 from,Vector3 to)
            {
                // Use the walking level, including short steps and jumps. Never
                // cast a blocker down through a deck into the room below it.
                if(Mathf.Abs(from.y-centre.y)>.9f ||
                   Mathf.Min(from.z,to.z)>centre.z+reach || Mathf.Max(from.z,to.z)<centre.z-reach ||
                   Mathf.Min(from.x,to.x)>centre.x+reach || Mathf.Max(from.x,to.x)<centre.x-reach) return false;
                if(half==0) return CharacterBody.Blocks(from,to,centre,radius);

                var start=from-centre;
                var step=to-from;
                start.y=step.y=0;
                float along=Vector3.Dot(start,axis);
                var nearest=start-axis*Mathf.Clamp(along,-half,half);
                if(step.sqrMagnitude<1e-10f) return nearest.sqrMagnitude<radius*radius;
                if(Vector3.Dot(nearest,step)>=0) return false; // allow escape following a forced pose

                // The closest approach is either to an end cap or to the side.
                var side=start-axis*along;
                var across=step-axis*Vector3.Dot(step,axis);
                float t=across.sqrMagnitude<1e-10f ? 0 : Mathf.Clamp01(-Vector3.Dot(side,across)/across.sqrMagnitude);
                if(Mathf.Abs(along+t*Vector3.Dot(step,axis))<=half && (side+across*t).sqrMagnitude<radius*radius)
                    return true;
                return CharacterBody.Blocks(from,to,centre-axis*half,radius) ||
                       CharacterBody.Blocks(from,to,centre+axis*half,radius);
            }
        }

        internal readonly Item[] Items;
        readonly Footprint[] solids;
        const float Strip=2;
        readonly Footprint[][] nearby;
        readonly float low,high,stern;
        // Merchant deck loads and dunnage are part of the fitted model.
        static readonly StorePlan fitted=new();
        StorePlan() { Items=System.Array.Empty<Item>(); }
        StorePlan(BinaryReader file)
        {
            Items=new Item[file.ReadInt32()];
            var shapes=new List<Footprint>();
            for(int i=0;i<Items.Length;i++)
            {
                var item=Items[i]=new Item(file,shapes.Count);
                // Dimensions in metres before the individual fitting's scale.
                switch(item.kind)
                {
                    case Kind.Barrel: shapes.Add(new Footprint(item,.77f,.77f)); break;
                    case Kind.PinRail: shapes.Add(new Footprint(item,1.12f,.32f)); break;
                    case Kind.Canvas: shapes.Add(new Footprint(item,1.56f,.56f)); break;
                }
            }
            solids=shapes.ToArray();
            if(solids.Length==0)return;
            float bow=float.MinValue;
            stern=low=float.MaxValue;
            high=float.MinValue;
            foreach(var shape in solids)
            {
                low=Mathf.Min(low,shape.Height-.91f);
                high=Mathf.Max(high,shape.Height+.91f);
                stern=Mathf.Min(stern,shape.Start);
                bow=Mathf.Max(bow,shape.End);
            }
            nearby=new Footprint[Mathf.Max(1,Mathf.CeilToInt((bow-stern)/Strip))][];
            for(int i=0;i<nearby.Length;i++)
            {
                float centre=stern+(i+.5f)*Strip;
                nearby[i]=System.Array.FindAll(solids,s=>s.Overlaps(centre));
            }
        }

        internal bool Blocks(Vector3 from,Vector3 to,uint broken=0)
        {
            if(nearby==null || from.y<low || from.y>high)return false;
            int row=Mathf.FloorToInt((from.z-stern)/Strip);
            // Never shortcut a sweep across strip boundaries.
            var candidates=solids;
            if(row==Mathf.FloorToInt((to.z-stern)/Strip))
            {
                if((uint)row>=nearby.Length)return false;
                candidates=nearby[row];
            }
            foreach(var shape in candidates)
                if((shape.bit&broken)==0 && shape.Blocks(from,to)) return true;
            return false;
        }

        // Navy numbers match PatrolBrig.Code. Pirates occupy a separate row.
        static readonly StorePlan[] plans=new StorePlan[30];
        static StorePlan()
        {
            using var file=new BinaryReader(new MemoryStream(DockModel.Source("Stowage")));
            for(int n=file.ReadInt32();n>0;n--)
                plans[Index(new string(file.ReadChars(2)))]=new StorePlan(file);
        }
        static int Index(string key) => (key[0]=='P' ? 20 : key[0]=='S' ? 10 : 0)+(key[1]-'0');
        internal static StorePlan Get(string key) => key[0]=='M' ? fitted : plans[Index(key)];
        internal static StorePlan Pirate(int tier) => plans[20+tier];
        internal static StorePlan Navy(int code) => code>=WarshipPlan.FirstMerchant ? fitted : plans[code];
    }
}
