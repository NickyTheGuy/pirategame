using System;
using UnityEngine;

namespace PirateGame
{
    // The fitted fleet is authored in metres. Each berth and wheel is checked
    // against the exported planks by Tools/CheckBerths.py.
    [Serializable]
    internal sealed class PirateHull
    {
        [Serializable] sealed class Roster { public PirateHull[] ships=null; }
        static PirateHull[] all;
        internal static PirateHull At(int tier) =>
            (all ??= JsonUtility.FromJson<Roster>(Resources.Load<TextAsset>("Dock/Roster").text).ships)[tier-1];

        public int tier, guns, hires, sectionHP, cargo;
        public string[] defaults;
        public string title, kind;
        public float length, beam, speed, acceleration, halfTurn, fullTurn;
        public Vector3 spawn, helm, chest;
        public float[] masts;
        public Vector3[] cannons, rooms;
        [NonSerialized] Shipwright.DeckJoinery joinery;
        internal Shipwright.DeckJoinery Joinery=>joinery??=new Shipwright.DeckJoinery(this);
        [NonSerialized] FleetSupport support;
        internal FleetSupport Support=>support??=new FleetSupport(this);
        public float quarter, forecastle, stern, belly;

        // Clear of the fitted bays and the foot of the companionway.
        internal int Planks => tier==1 ? 1 : tier<=4 ? 2 : tier<=7 ? 3 : 4;
        internal Vector3 Shelf => tier switch {
            // On the two narrowest hulls the fitted rooms close both
            // sides of the ladder. Keep the receiving rack forward of it.
            2=>new(1.93f,-2.49f,1.52f), 3=>new(1.59f,-2.49f,4.23f),
            4=>new(1.94f,-2.49f,2.56f), 5=>new(2.26f,-2.49f,2.72f),
            6=>new(2.72f,-2.49f,-.5f), 7=>new(2.57f,-2.49f,-.46f),
            8=>new(3.14f,-2.49f,3.54f), _=>new(3.86f,-2.49f,4.54f) };
        // Port receiving shelves run fore and aft. One new two-high
        // column per tier, outside the stair, room and sea chest approaches.
        internal Vector3 PortShelf => tier switch {
            2=>new(-1.93f,-2.49f,1.52f), 3=>new(-1.67f,-2.49f,4.23f),
            4=>new(-2.16f,-2.49f,5.99f), 5=>new(-1.88f,-2.49f,5.73f),
            6=>new(-2.72f,-2.49f,-.5f), 7=>new(-2.57f,-2.49f,-.46f),
            8=>new(-3.14f,-2.49f,4.45f), _=>new(-3.86f,-2.49f,5.44f) };
        internal float QuarterHeight => tier==9 ? helm.y*.5f : helm.y;
        internal Vector3 Wheel => helm+Vector3.forward*.683f;
        internal bool Near(Vector3 feet) => Mathf.Abs(feet.y-helm.y)<.05f &&
            (feet-Wheel).sqrMagnitude < 2f*2f;
        internal bool LookingAtWheel(Transform eye) =>
            new Bounds(Wheel+Vector3.up*1.03f,new Vector3(1.66f,1.98f,.85f))
                .IntersectRay(new Ray(eye.position,eye.forward));

        // Same stations as the fitted shell, including the pink's narrow stern.
        static readonly float[] Sections={-.5f,-.468f,-.403f,-.32f,-.22f,-.13f,0,.133f,.237f,.307f,.379f,.427f,.475f,.5f};
        float[] widths;
        internal float HalfWidth(float z,float height=0)
        {
            widths ??= new[]{stern,stern+.118f,tier==6 ? .654f : Mathf.Max(.743f,stern+.108f),
                belly*.92f,belly,.99f,1,.98f,belly,.83f,.687f,.487f,.237f,.046f};
            float t=z/length;
            int i=1;
            while (i<Sections.Length-1 && t>Sections[i]) i++;
            float w=Mathf.Lerp(widths[i-1],widths[i],Mathf.InverseLerp(Sections[i-1],Sections[i],t));
            return w*beam*.5f*Mathf.Max(.774f,1-Mathf.Max(height,0)*.037f);
        }
    }

    // Keep floor and jump height separate: the main deck continues *under*
    // the quarterdeck on the larger hulls, and T9 has another flight on top.
    internal sealed class PirateWalk
    {
        internal const float Hold=-2.49f;
        readonly PirateHull hull;
        readonly Shipwright.FleetFit fit;
        readonly float q, hatch, foot, command;
        internal BoardingDeck Crossing;
        float floor, vertical;
        internal float Air { get; private set; }
        internal bool Airborne=>vertical!=0 || vault.Active;
        QuarterVault vault;
        internal System.Func<Vector3,Vector3,bool> Blocked;
        internal PirateHull Hull=>hull;
        internal float Command=>command;
        internal bool OnStairs(Vector3 p) =>
            Mathf.Abs(p.x)<.6f && p.z>=hatch && p.z<=foot ||
            Mathf.Abs(p.x+1.336f)<.545f && p.z>=hull.quarter && p.z<=hull.quarter+2.967f ||
            hull.tier==9 && Mathf.Abs(p.x+1.371f)<.56f && p.z>=command && p.z<=command+3.177f;
        byte pressed;
        internal PirateWalk(PirateHull ship,float? landing=null,Shipwright.FleetFit fittings=null)
        {
            hull=ship;
            fit=fittings;
            floor=landing ?? ship.spawn.y;
            q=ship.QuarterHeight;
            hatch=ship.tier==2 ? -4.788f : ship.tier<6 ? -1.435f : .029f*ship.length;
            foot=hatch+(ship.tier==2 ? 3.277f : ship.tier<6 ? 3.28f : 3.328f);
            command=-ship.length*.338f;
        }

        // Clients have positions for the whole crew, but only the
        // authority owns their movement state.
        internal float Surface(Vector3 feet)=>Height(feet.x,feet.z,feet.y);

        float Height(float x,float z,float floor)
        {
            if (Mathf.Abs(x)<.60f && z>=hatch && z<=foot)
                return Mathf.Lerp(0,Hold,Mathf.InverseLerp(hatch,foot,z));
            if (floor<-.001f) return z<=hatch && floor>-.3f ? 0 : Hold;
            if (hull.tier<5) return q*Mathf.InverseLerp(hull.quarter+1.075f,hull.quarter,z);
            if (hull.tier==9 && floor>=q-.01f)
            {
                if (Mathf.Abs(x+1.371f)<.56f && z>=command && z<=command+3.177f)
                    return Mathf.Lerp(2*q,q,(z-command)/3.177f);
                if (z<=command && floor>q*1.5f) return 2*q;
            }
            if (Mathf.Abs(x+1.336f)<.545f && z>=hull.quarter && z<=hull.quarter+2.967f)
                return q*Mathf.InverseLerp(hull.quarter+2.967f,hull.quarter,z);
            if (hull.tier>=8 && Mathf.Abs(x-1.34f)<.546f && z<=hull.forecastle && z>=hull.forecastle-2.967f)
                return q*Mathf.InverseLerp(hull.forecastle-2.967f,hull.forecastle,z);
            return floor>q*.5f && (z<=hull.quarter || z>=hull.forecastle) ? q : 0;
        }

        internal bool Clear(float x,float z,float y,Vector3? from=null) =>
            Mathf.Abs(y-floor)<=.34f && ClearOnLevel(x,z,y,from);

        // A carrier taking a sideways step can be on a different deck from
        // the captain. Use that sailor's level, independent of the camera.
        internal bool ClearOnLevel(float x,float z,float y,Vector3? from=null,bool leaveGun=false)
        {
            if(!ClearFittings(x,z,y,leaveGun ? from : null)) return false;
            var at=new Vector3(x,y,z);
            return !Shipwright.StorePlan.Pirate(hull.tier).Blocks(from ?? at,at,fit?.BrokenStores ?? 0);
        }

        // Static for a given outfit. A broadside can still open passages
        // through the breakable stores without moving a mast or a carriage.
        internal bool ClearFittings(float x,float z,float y,Vector3? leaving=null)
        {
            if (z<-.5f*hull.length+.38f || z>.46f*hull.length ||
                Mathf.Abs(x)>hull.HalfWidth(z,y)-(y<0 ? 1.04f : .48f)) return false;
            if (y<0)
            {
                if (z<-(hull.tier==6 ? .334f : .357f)*hull.length+.48f || z>hull.length*.355f-.48f) return false;
                var rack=hull.Shelf;
                if(Mathf.Abs(z-rack.z)<1.54f && Mathf.Abs(x-rack.x)<.61f) return false;
                var port=hull.PortShelf;
                if(hull.tier>1 && Mathf.Abs(z-port.z)<(hull.tier-1)*Shipwright.PrizeHold.Pitch*.5f+.27f &&
                    Mathf.Abs(x-port.x)<.61f) return false;
                for(int i=0;i<hull.rooms.Length;i++)
                {
                    if(fit?.Room(i)==Shipwright.Part.Empty) continue;
                    var room=hull.rooms[i];
                    if (Mathf.Abs(z-room.z)<1.39f && x*Mathf.Sign(room.x)>Mathf.Abs(room.x)-.92f) return false;
                }
            }
            if(hull.Joinery.Blocks(x,z,y)) return false;
            if (Mathf.Abs(x)<.33f+hull.beam*.032f)
                foreach(float mast in hull.masts) if(Mathf.Abs(z-mast)<.29f+hull.beam*.032f) return false;
            for(int i=0;i<hull.cannons.Length;i++)
            {
                if(fit?.Gun(i)==Shipwright.Part.Empty) continue;
                var cannon=hull.cannons[i];
                if (Mathf.Abs(y-cannon.y)<.41f && Mathf.Abs(z-cannon.z)<.66f &&
                    x*Mathf.Sign(cannon.x)>Mathf.Abs(cannon.x)-.75f)
                {
                    // On approach to a rack the last authored step may
                    // start inside the padding of a carriage. Only permit
                    // escape along its length, away from the same gun.
                    if(!leaving.HasValue) return false;
                    var old=leaving.Value;
                    if(old.x*Mathf.Sign(cannon.x)<=Mathf.Abs(cannon.x)-.75f ||
                        (old.z-cannon.z)*(z-old.z)<=0) return false;
                }
            }
            if(Mathf.Abs(y-hull.helm.y)<=.1f && Mathf.Abs(x)<=.72f && Mathf.Abs(z-hull.Wheel.z)<=.39f) return false;
            return true;
        }

        void Move(ref Vector3 p,float x,float z)
        {
            var span=Crossing;
            // Sweep each part of the stride in the same frame as crew
            // traffic, including on the pitched deck across a gangway.
            // A clear floor alone may still have a sailor standing on it.
            var from=new Vector3(p.x,floor+Air,p.z);
            if(span.Fight.Bridged)
            {
                // A commissioned ship can have several floors at the same x/z.
                var next=new Vector3(x,floor,z);
                bool away=span.Away(new Vector3(p.x,floor,p.z));
                if(span.Fight.Recalling && span.Home(p) && !span.Home(next)) return;
                if((away || Mathf.Abs(floor)<.02f) && span.Floor(next,out float landing))
                {
                    if(Mathf.Abs(landing-floor)>.36f) return;
                    if(Blocked?.Invoke(from,new Vector3(x,landing+Air,z))==true) return;
                    p.x=x;
                    p.z=z;
                    floor=landing;
                    return;
                }
                if(away && (!span.Home(p) || Mathf.Abs(floor)>.28f)) return;
            }
            float y=Height(x,z,floor);
            if(!Clear(x,z,y,new Vector3(p.x,floor,p.z))) return;
            if(Blocked?.Invoke(from,new Vector3(x,y+Air,z))==true) return;
            p.x=x;
            p.z=z;
            floor=y;
        }

        internal void Step(ref Vector3 p,Vector3 direction,byte buttons,float dt,Vector3 impulse)
        {
            bool crouch=(buttons & DeckLayout.Crouch)!=0;
            bool leap=!crouch && (buttons & ~pressed & DeckLayout.Jump)!=0;
            pressed=buttons;
            float factor=crouch ? DeckLayout.CrouchFactor : (buttons & DeckLayout.Sprint)!=0 ? DeckLayout.SprintFactor : 1;
            var delta=direction*(dt*DeckLayout.Speed*factor)+impulse;
            bool riding=Crossing.Away(p);
            if(riding && Crossing.Floor(p-Vector3.up*Air,out float surface)) floor=surface;
            bool grounded=p.y<=floor+.001f || riding && vertical==0;
            if(vault.Step(ref p,direction,grounded && leap,dt,Crossing,this,Blocked))
            {
                floor=p.y;
                vertical=Air=0;
                return;
            }
            Move(ref p,p.x+delta.x,p.z);
            Move(ref p,p.x,p.z+delta.z);
            if(grounded)
            {
                p.y=floor;
                bool top=riding ? Crossing.There(p).y>=-.04f : floor>=0;
                vertical=leap && top ? 5.2f : 0;
            }
            vertical-=20*dt;
            p.y=Mathf.Max(floor,p.y+vertical*dt);
            if(p.y==floor) vertical=0;
            Air=p.y-floor;
        }
    }
}
