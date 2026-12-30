using Unity.Netcode;
using UnityEngine;

namespace PirateGame
{
    // Quantize a shot line in the sailor's own frame. Height zero means intact.
    // At 50+ damage only one bullet can remain in a living 100 HP sailor.
    internal readonly struct BulletMark
    {
        readonly byte height, bearing, across;
        internal bool Present => height!=0;
        internal int Key => height | bearing<<8 | across<<16;
        internal Vector3 Outward => Quaternion.Euler(0,bearing*(360f/256),0)*Vector3.forward;
        internal Vector3 Centre => Vector3.up*(height/128f) +
            Vector3.Cross(Vector3.up,Outward)*((across-128)/400f);
        // Approximate the surface from the centre line. The flinch follows
        // the hurt side in body space, independently of the push along travel.
        internal Vector3 Stagger(float weight)
        {
            if(!Present || weight==0) return default;
            var point=Centre+Outward*.16f;
            float low=Mathf.InverseLerp(1.6f,.75f,point.y);
            return new Vector3(Mathf.Clamp(point.x/.165f,-1,1),low,
                Mathf.Clamp(point.z/.16f,-1,1))*weight;
        }

        internal BulletMark(Vector3 entry,Vector3 travel)
        {
            var outward=new Vector3(-travel.x,0,-travel.z);
            if(outward.sqrMagnitude<.001f) outward=Vector3.forward;
            outward.Normalize();
            float depth=Mathf.Max(0,Vector3.Dot(outward,entry)-.14f);
            float advance=Mathf.Min(.23f,depth/Mathf.Max(.1f,-Vector3.Dot(outward,travel)));
            height=(byte)Mathf.Clamp(Mathf.RoundToInt((entry.y+advance*travel.y)*128),1,255);
            bearing=(byte)(Mathf.RoundToInt(Mathf.Atan2(outward.x,outward.z)*(128/Mathf.PI)) & 255);
            across=(byte)Mathf.Clamp(128+Mathf.RoundToInt(Vector3.Dot(Vector3.Cross(Vector3.up,outward),entry)*400),0,255);
        }
    }

    // Default is a healthy sailor. Only the voyage authority advances this clock.
    internal struct CharacterHealth : INetworkSerializeByMemcpy
    {
        internal const int Maximum = 100, CannonDamage = 90;
        internal const float StunSeconds = 2.5f, RespawnSeconds = 10;
        const float ThrowMetres = 2;
        internal const float ThrowSeconds = .36f;
        // Keep the old four-byte budget for damage in every crew/fleet snapshot.
        // Damage uses 0..100. The high bit distinguishes a short stagger
        // from a cannon throw without growing every sailor snapshot.
        const byte StaggerFlag=128, DamageMask=127;
        const float StaggerSeconds=.28f, GuardSeconds=.18f, ShoveMetres=.34f;
        byte wounds;
        internal BulletMark Bullet;
        Vector2 direction;
        internal float Remaining { get; private set; }
        internal int HP => Maximum - (wounds & DamageMask);
        internal bool Staggered => (wounds & StaggerFlag)!=0;
        internal bool Dead => HP == 0;
        internal bool Disabled => Dead || Remaining > 0;
        internal float FallenFor => Dead ? RespawnSeconds-Remaining : 0;
        internal Vector3 Travel => new(direction.x,0,direction.y);

        // Travel points into the victim, in the same deck frame as facing.
        internal static int MeleeDamage(int points,bool guarding,float facing,Vector3 travel)
        {
            travel.y=0;
            if(!guarding || Vector3.Dot(Quaternion.Euler(0,facing,0)*Vector3.forward,-travel.normalized)<.5f)
                return points;
            return Mathf.RoundToInt(points*.75f);
        }

        // While standing, the otherwise idle cannon/fall vector carries the
        // direction and seconds left in a melee reaction. No stun or extra bytes.
        const float FlinchSeconds=.32f, PushSeconds=.14f, PushMetres=.24f;
        internal void MeleeHit(int points,Vector3 travel,float across=0)
        {
            Damage(points,travel);
            if(Disabled || points<=0) return;
            var line=new Vector2(travel.x,travel.z);
            direction=(line+new Vector2(line.y,-line.x)*across).normalized*FlinchSeconds;
        }

        // Read the pose phase from the same replicated clock as the shove.
        // No display state needs to travel with a sailor.
        internal float ReactionAge => Disabled ?
            (Staggered ? StaggerSeconds : StunSeconds)-Remaining : FlinchSeconds-direction.magnitude;

        internal Vector3 Flinch
        {
            get
            {
                if(Disabled || direction==Vector2.zero) return default;
                float age=ReactionAge;
                float weight=Mathf.SmoothStep(0,1,age/.08f)*Mathf.SmoothStep(1,0,(age-.08f)/.24f);
                return Travel.normalized*weight;
            }
        }

        internal Vector3 StepMelee(float dt,bool knockback)
        {
            if(Disabled || direction==Vector2.zero) return default;
            float before=direction.magnitude;
            float after=Mathf.Max(0,before-dt);
            var line=Travel/before;
            direction*=after/before;
            if(!knockback) return default;
            float Left(float t) => Mathf.Clamp01((t-FlinchSeconds+PushSeconds)/PushSeconds);
            float a=Left(before), b=Left(after);
            return line*(PushMetres*(a*a-b*b));
        }

        internal void Damage(int points,Vector3 travel=default)
        {
            if (Dead || points <= 0) return;
            wounds += (byte)Mathf.Min(HP,points);
            if (Dead)
            {
                wounds=Maximum;
                Remaining = RespawnSeconds;
                // Reuse the impulse bearing for the fall. Step never pushes a dead sailor.
                direction = new Vector2(travel.x,travel.z).normalized;
            }
        }

        // A stock blow can interrupt a swing even at 1 HP. A second blow
        // cannot extend an existing stun or replace a heavier cannon throw.
        internal void ButtStrike(bool guarding,float facing,Vector3 travel)
        {
            const int damage=15;
            int hit=MeleeDamage(damage,guarding,facing,travel);
            Damage(Mathf.Min(HP-1,hit));
            if(Disabled) return;
            wounds|=StaggerFlag;
            Remaining=hit<damage ? GuardSeconds : StaggerSeconds;
            direction=new Vector2(travel.x,travel.z).normalized;
        }

        // Surrender ends any stagger or shove without healing the survivor.
        internal void StandDown()
        {
            if(Dead) return;
            wounds&=DamageMask;
            Remaining=0;
            direction=default;
        }

        internal void Revive()
        {
            if(!Dead) return;
            this=default;
            wounds=Maximum-50;
        }

        internal void CannonHit(Vector3 localTravel)
        {
            Damage(CannonDamage,localTravel);
            if (Dead) return;
            wounds&=DamageMask;
            Remaining = StunSeconds;
            direction = new Vector2(localTravel.x,localTravel.z).normalized;
        }

        // Integrate a decelerating impulse. Actual travel is limited by the same
        // obstacles as walking. Each ship decides whether to replace its dead.
        internal Vector3 Step(float dt)
        {
            float before = Remaining;
            Remaining = before <= dt+.0001f ? 0 : before-dt;
            if (Dead || before == 0) return default;
            if(Staggered)
            {
                var shove=Travel*(ShoveMetres*(before*before-Remaining*Remaining)/(StaggerSeconds*StaggerSeconds));
                // The blade reaction reuses this field once the stagger ends.
                if(Remaining==0)
                {
                    wounds&=DamageMask;
                    direction=default;
                }
                return shove;
            }
            float Left(float clock) => Mathf.Clamp01(1 - (StunSeconds - clock) / ThrowSeconds);
            float a = Left(before), b = Left(Remaining);
            var delta=Travel*(ThrowMetres*(a*a-b*b));
            if(Remaining==0) direction=default;
            return delta;
        }
    }

    internal static class CharacterBody
    {
        internal const float Radius = .29f, Height = 1.8f;

        // Allow for the shoulders and the small sway between footfalls. Keep
        // the projectile hit radius separate from walking clearance.
        internal const float Spacing=.64f;

        // On the Jackal a drop through the open end of the hatch starts
        // more than one body height above the hold. Reserve the column
        // until the descending sailor has both feet down. Elsewhere a
        // solid floor continues to separate people at different levels.
        internal static bool BlocksHatch(Vector3 from,Vector3 to,Vector3 feet,float clearance=Spacing)
        {
            if(Blocks(from,to,feet,clearance)) return true;
            if(Mathf.Max(from.y,to.y)>feet.y-Height || !DeckLayout.Opening(feet.x,feet.z)) return false;
            feet.y=Mathf.Min(feet.y,DeckLayout.Stair(feet.z));
            return Blocks(from,to,feet,clearance);
        }

        internal static bool Blocks(Vector3 from, Vector3 to, Vector3 feet,float clearance=Spacing)
        {
            // Most pairs on crowded decks are nowhere near this stride.
            // Reject only beyond both endpoints, with slack for roundoff.
            float pad=clearance+.01f;
            if ((from.z>feet.z+pad && to.z>feet.z+pad) || (from.z<feet.z-pad && to.z<feet.z-pad) ||
                (from.x>feet.x+pad && to.x>feet.x+pad) || (from.x<feet.x-pad && to.x<feet.x-pad)) return false;
            if(Mathf.Min(from.y,to.y)>=feet.y+Height || Mathf.Max(from.y,to.y)<=feet.y-Height) return false;
            var offset=new Vector2(from.x-feet.x,from.z-feet.z);
            var step=new Vector2(to.x-from.x,to.z-from.z);
            float lengthSquared=step.sqrMagnitude;
            if(lengthSquared<1e-10f) return offset.sqrMagnitude<clearance*clearance;
            // Sweep the whole step, including throws. An overlapping spawn
            // may move out, but never through the other sailor to get out.
            float approach=-Vector2.Dot(offset,step);
            if(approach<=0) return false;
            var nearest=offset+step*Mathf.Min(1,approach/lengthSquared);
            return nearest.sqrMagnitude<clearance*clearance;
        }
    }
}
