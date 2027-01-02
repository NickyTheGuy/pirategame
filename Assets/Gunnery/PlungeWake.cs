using UnityEngine;
using PirateGame.Shipwright;

namespace PirateGame.Gunnery
{
    public sealed partial class GunEffects
    {
        // A sinking hull cannot use the dry interior mask. Follow the
        // planks and rig as they cross the moving sea instead. A contact
        // releases once, then stays behind on the sea as the ship drops.
        enum Entry : byte { Rail, Vent, Mast, Yard }

        struct Crossing
        {
            internal Vector3 Local,At,Out;
            internal Entry Kind;
            internal float LastGap,Time,Power;
            internal bool Entered,Shroud;
        }

        sealed class Plunge
        {
            internal readonly Crossing[] Points=new Crossing[48];
            internal readonly int Slice;
            internal int Count;
            internal float Progress,Previous;

            internal Plunge(HullWaterline shape,FleetWater.Profile section,MastState masts)
            {
                Slice=section.Slice;
                var plan=Slice>=WarshipPlan.FirstTradeSlice ? WarshipPlan.MerchantAt(Slice) : Slice<18 ? WarshipPlan.Get(Slice+(Slice<9?1:2)) : null;
                void Add(Vector3 p,Entry kind,bool shroud=false)
                {
                    Points[Count++]=new Crossing { Local=p,Kind=kind,Time=-10,Shroud=shroud };
                }
                float Deck(float z)
                {
                    if(plan!=null)
                    {
                        float level=0;
                        foreach(var deck in plan.decks)
                            if(deck.y>level && z>=deck.start && z<=deck.end) level=deck.y;
                        return level;
                    }
                    if(shape.Fitted!=null)
                        return z<shape.Fitted.quarter ? shape.Fitted.QuarterHeight : z>.33f*shape.Length ? shape.Foredeck : 0;
                    return z<-.27f*shape.Length ? .45f : 0;
                }
                for(int i=0;i<8;i++)
                {
                    float z=shape.Middle+shape.Length*((i+.5f)/8-.5f);
                    float x=section.Width(z,0);
                    float rim=Deck(z)+.71f;
                    Add(new Vector3(-x,rim,z),Entry.Rail);
                    Add(new Vector3( x,rim,z),Entry.Rail);
                }
                for(int i=-2;i<=2;i++)
                {
                    float z=shape.Middle+shape.Length*i*.15f;
                    Add(new Vector3((i%2)*.11f*shape.Beam,Deck(z),z),Entry.Vent);
                }

                int mast=0;
                foreach(var spar in FleetSpars.On(Slice))
                {
                    if(masts.Hits(mast++)==4) continue;
                    for(int i=0;i<5;i++)
                        Add(Vector3.Lerp(spar.Foot,spar.Head,.13f+i*.209f),Entry.Mast,
                            i==(spar.Yard.x>0 ? 3 : 2));
                    if(spar.Yard.x<=0) continue;
                    var y=spar.Yard;
                    Add(new Vector3(-.84f*y.x,y.y,y.z+.26f*y.x),Entry.Yard);
                    Add(new Vector3(.84f*y.x,y.y,y.z-.26f*y.x),Entry.Yard);
                }
            }
        }

        Plunge plunge;

        void Foundering(Pose pose,HullWaterline shape,FleetWater.Profile section,
            Ocean.Frame sea,float sinking,SurfaceWaves waves,bool reset,FleetRig rig,Color mainsail)
        {
            float distance=(pose.position-sea.Origin).sqrMagnitude;
            if(sinking<=0 || distance>230*230)
            {
                plunge=null;
                return;
            }
            if(plunge!=null && (reset || plunge.Slice!=section.Slice || sinking<plunge.Progress-.05f)) plunge=null;
            if(plunge==null && sinking>=1) return;
            bool joining=plunge==null;
            plunge??=new Plunge(shape,section,WaterMasts);
            float now=sea.Time;
            float dt=now-plunge.Previous;
            plunge.Previous=now;
            plunge.Progress=sinking;
            float mass=Mathf.Clamp(Mathf.Sqrt(shape.Beam/7),.78f,1.39f);
            var inverse=Quaternion.Inverse(sea.Rotation);
            var wind=SeaWind.Current.Velocity*.105f;
            bool far=distance>104*104;

            for(int k=0;k<plunge.Count;k++)
            {
                ref var e=ref plunge.Points[k];
                if(!e.Entered)
                {
                    var at=pose.position+pose.rotation*e.Local;
                    float level=Ocean.Level+Ocean.Rise(at,now);
                    float gap=at.y-level;
                    float rate=dt>.0001f && !joining ? (e.LastGap-gap)/dt : 2;
                    e.LastGap=gap;
                    if(gap>0) continue;
                    e.Entered=true;
                    // Do not replay the old deck disappearing for a spectator
                    // who arrived midway through the loss.
                    if(joining && sinking>.09f && gap<-.6f) continue;
                    e.At=new Vector3(at.x,level,at.z);
                    e.Time=now;
                    float scale=e.Kind switch { Entry.Vent=>1.31f, Entry.Rail=>1, Entry.Yard=>.93f, _=>.63f };
                    e.Power=scale*mass*(.65f+.54f*Mathf.Clamp01(rate*.19f));
                    Vector3 normal=e.Kind==Entry.Vent ? Vector3.up :
                        e.Kind==Entry.Mast ? Vector3.forward : Vector3.right*Mathf.Sign(e.Local.x);
                    e.Out=Vector3.ProjectOnPlane(pose.rotation*normal,Vector3.up).normalized;
                    waves.Strike(e.At,Mathf.Min(1.47f,e.Power*.78f),e.Kind==Entry.Vent ? 2.26f : 1.49f);
                    if(e.Kind==Entry.Rail && (k%3==1 || k%5==0))
                        waves.Wreckage.FloatFree(e.At,e.Out,now,section.Slice,k);
                    if(e.Shroud || e.Kind==Entry.Yard)
                    {
                        // A spare batten tangled in the shrouds and the
                        // ends of the yards surface separately. Leave
                        // the standing rig in place for incoming shots.
                        var cloth=rig?.SailColour(e.Local)??(mainsail.a>0 ? Ivory*mainsail : Ivory);
                        waves.Wreckage.CastOff(e.At,e.Out,now,section.Slice,k,e.Power,e.Shroud,cloth);
                    }
                }
                float t=now-e.Time;
                if(t<0 || t>2.18f) continue;
                seed=4171*section.Slice+k*211;
                Escape(e,t,inverse,sea,wind,far);
            }
        }

        // The escaping air peaks just after a hatch goes under. A yard
        // throws a lower fan of water. The lighter droplets travel farther
        // downwind, and the froth stays with the sea after they fall back.
        void Escape(in Crossing hit,float age,Quaternion inverse,Ocean.Frame sea,Vector3 wind,bool far)
        {
            bool vent=hit.Kind==Entry.Vent;
            bool deck=vent || hit.Kind==Entry.Rail;
            float power=hit.Power;
            if(age>=(vent ? 2.18f : 1.43f)) return;
            var root=hit.At;
            root.y=Ocean.Level+Ocean.Rise(root,sea.Time);
            var origin=inverse*(root-sea.Origin);
            var foam=new Color(.79f,1,1.02f);
            var salt=new Color(.35f,.71f,.72f);
            int count=far ? 19 : vent ? 73 : deck ? 52 : 33;
            for(int i=0;i<count;i++)
            {
                float offset=Rand(i+202);
                float delay=offset*offset*(vent ? 1.03f : .27f);
                float t=age-delay;
                if(t<=0) continue;
                float h=Rand(i+76);
                float speed=(1.43f+h*3.57f)*Mathf.Sqrt(power)*(vent ? 1.19f : .83f);
                float height=(speed-4.905f*t)*t;
                if(height<-.12f) continue;
                float phase=Rand(i+41)*6.283185f;
                var radial=new Vector3(Mathf.Cos(phase),0,Mathf.Sin(phase));
                var velocity=radial*((.72f+1.76f*Rand(i+17))*power)+hit.Out*(vent ? .22f : 1.31f);
                var off=radial*(.081f+power*.19f*offset)+(velocity+wind*(.74f*t))*t;
                off.y+=height;
                var p=origin+inverse*off;
                float alpha=Mathf.Clamp01(t*21)*Mathf.Clamp01(.28f+3.26f*height);
                if(i%4==0)
                {
                    float r=power*(.19f+.37f*Rand(i+150)+.32f*t);
                    Puff(p,r,Color.Lerp(salt,foam,h),alpha*(.33f-.16f*t));
                }
                else
                {
                    var travel=velocity+Vector3.up*(speed-9.81f*t)+wind*(1.48f*t);
                    float width=(.006f+.031f*Rand(i+238))*Mathf.Min(1.26f,power);
                    Streak(p,inverse*travel*(.024f+.014f*offset),width,foam,alpha*.92f);
                }
            }
        }
    }
}
