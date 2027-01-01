using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class VoyageMotion
    {
        // Observers reuse the same interpolated attack, reload and pressure
        // clocks as the weapon prop, including a hit between network snapshots.
        int drawnOn=-1;
        Item held;
        float draw,guard,remain,attack,shot,reload,cut;
        bool reverse,second,stock;
        MeleeImpact blow;
        BladeContact contact;
        float aim,knee,dodgeStep,dodgeGather,previousDraw;
        int dodge;
        bool axe,returning;
        TaskAtSea before;
        Transform handWeapon;
        int weaponOn=-1;

        internal void WeaponGrip(Transform grip,FirearmView display,float pitch)
        {
            weaponOn=Time.frameCount;
            handWeapon=grip;
            rifleDisplay=display;
            riflePitch=pitch;
        }
        internal Transform GrippedGun=>drawnOn==requested ?
            weaponOn==requested ? handWeapon : null : model.DeckGun;
        internal bool RifleGrip=>Stack.IsMusket(held) && GrippedGun && GrippedGun.gameObject.activeInHierarchy;

        internal void Weapon(Item kind,float drawn,float brace,float sinceShot,float cycle,
            float shoulder,float crouched,bool isAxe,float pitch)
        {
            if(drawnOn==requested) return;
            riflePitch=pitch;
            held=kind; draw=drawn; guard=brace; remain=attack=cut=0;
            axe=isAxe; shot=sinceShot; reload=cycle; aim=shoulder; knee=crouched;
            blow=model.Impact; contact=model.Contact;
        }

        internal void Drawn(Item kind,float drawn,float brace,float timeLeft,float thrust,
            float sinceShot,float cycle,float cutAge,bool backhand,bool pair,bool butt,
            in MeleeImpact result,in BladeContact bindContact)
        {
            drawnOn=Time.frameCount;
            held=kind; draw=drawn; guard=brace; remain=timeLeft;
            attack=thrust; shot=sinceShot; reload=cycle; cut=cutAge;
            reverse=backhand; second=pair; stock=butt;
            aim=1; knee=0; axe=false;
            blow=result; contact=bindContact;
        }

        static float Strike(float seconds,float hit,float recovery) =>
            seconds<hit ? .5f*Mathf.Clamp01(seconds/hit) :
                .5f+.5f*Mathf.Clamp01((seconds-hit)/recovery);

        int FootGuard(out float u)
        {
            if(!moving || airborne || landTime>0 || duck>.05f || plank || ladder || onFlight || Mathf.Abs(slope)>.26f)
                return Locomotion(out u);
            if(Mathf.Abs(direction.x)>(gait is 14 or CircleL ? .57f : .69f))
                return Cycle(direction.x>0 ? 14 : CircleL,1.12f,.37f,out u);
            if(direction.z<-.16f) return Cycle(Retreat,1.10f,.54f,out u);
            if(action is TaskAtSea.Charge or TaskAtSea.Rush || speed>2.65f)
                return Cycle(16,2.10f,.393f,out u);
            return Cycle(13,1.10f,.54f,out u);
        }

        int WithStep(int id,bool alert=false)
        {
            if(!clips[id]) return 0;
            if(moving || duck>.04f || airborne || landTime>0 || ladder || Mathf.Abs(pivot)>2.5f)
                layer=alert ? FootGuard(out layerU) : Locomotion(out layerU);
            return id;
        }

        int Evade(out float u)
        {
            if(action==TaskAtSea.Dodge && before!=TaskAtSea.Dodge || fresh || dodge==0)
            {
                dodge=direction.z<-.65f ? DodgeB : direction.x<0 ? DodgeL : 15;
                dodgeStep=0;
            }
            if(action==TaskAtSea.Dodge)
            {
                dodgeStep+=step;
                dodgeGather=.204f;
                u=.1f+.54f*Mathf.Clamp01(dodgeStep/(.75f*root.lossyScale.y));
            }
            else
            {
                dodgeGather=Mathf.Max(0,dodgeGather-dt);
                u=Mathf.Lerp(.1f+.54f*Mathf.Clamp01(dodgeStep/(.75f*root.lossyScale.y)),1,
                    Ramp(.204f,0,dodgeGather));
            }
            return dodge;
        }

        int Combat(out float u)
        {
            int choice=PlayWeapon(out u);
            before=action;
            return choice;
        }
        int PlayWeapon(out float u)
        {
            u=0;
            bool observer=drawnOn==requested;
            bool blade=Stack.IsCutlass(held);
            bool longArm=Stack.IsMusket(held);
            bool shooting=Stack.IsFirearm(held) && !blade;
            bool lower=draw<previousDraw;
            if(draw!=previousDraw) returning=lower;
            previousDraw=draw;
            bool swing=DeckSession.Cutting(action) || DeckSession.Stabbing(action);
            bool fight=action is TaskAtSea.Guard or TaskAtSea.Fence or TaskAtSea.Circle or
                TaskAtSea.Rush or TaskAtSea.Charge or TaskAtSea.GuardStep or TaskAtSea.Block;
            if(action==TaskAtSea.Dodge || dodgeGather>0 && fight && !moving && guard<.25f)
                return Evade(out u);
            dodgeGather=0;
            if(action==TaskAtSea.Recoil)
            {
                u=age/.8f;
                return WithStep(24,true);
            }
            if(swing || observer && (attack>0 || !contact.Defending && contact.Fresh))
            {
                float hit=observer ? blade ? DeckSession.CutContact : DeckSession.ContactDelay :
                    DeckSession.ContactTime(action);
                float sample=observer ? blade ? cut : DeckSession.ThrustSeconds-attack : age;
                float recovery=observer ? (blade ? DeckSession.CutSeconds : DeckSession.ThrustSeconds)-hit :
                    DeckSession.Cutting(action) ? .29f : .37f;
                u=Strike(observer && blow.Parried ? sample : blow.PoseAge(sample,hit),hit,recovery);
                int swingId=observer ? blade ? (reverse ? 19 : 18)+(second ? 2 : 0) : stock ? 28 : 26 :
                    action switch {
                        TaskAtSea.ButtStrike=>28, TaskAtSea.LowThrust=>27, TaskAtSea.Thrust=>26,
                        _ when axe=>25, TaskAtSea.Chop=>20, TaskAtSea.Backcut=>19, _=>18 };
                // The short, forced half-step starts inside the committed
                // stroke. Retain the braced knee until the heel comes away.
                if(!observer && swingId==28 && u>.38f && u<.76f && speed<1.45f) return 28;
                return WithStep(swingId,true);
            }
            if(!observer && action==TaskAtSea.Guard && !longArm)
            {
                // A hire times the rising edge to meet an incoming strike
                // at .24 s. Carry it a little farther under the impact.
                u=.49f*Ramp(-.052f,.24f,age)+.13f*contact.Pressure;
                return WithStep(23,true);
            }
            if(observer && blade && remain>0)
            {
                // Highest point of a timed guard coincides with the opening
                // of the existing parry window, then follow the deflection.
                u=Strike(DeckSession.ParrySeconds-remain,.06f,DeckSession.ParrySeconds-.06f);
                if(contact.Defending) u=Mathf.Lerp(u,.5f,contact.Weight);
                return WithStep(23,true);
            }
            if(DrawingSteel)
            {
                u=leavingLeather ? bare*.5f : 1-bare*.5f;
                return WithStep(17,true);
            }
            if(action==TaskAtSea.Rise || action==TaskAtSea.Kneel)
            {
                u=action==TaskAtSea.Rise ? .65f+.35f*(1-knee) :
                    .40f*knee+.25f*Ramp(Boarding.LowerSeconds,Boarding.LowerSeconds+.68f,age);
                return 30;
            }
            if(guard>.005f || DeckSession.Blocking(action) || contact.Pressure>.005f)
            {
                bool bracing=DeckSession.Blocking(action) || observer && guard>0;
                u=bracing ? .42f*guard+.12f*contact.Pressure : 1-.32f*guard;
                return WithStep(longArm ? 29 : 22,true);
            }
            if(fight || blade)
            {
                if(draw<.998f && blade)
                {
                    u=returning ? 1-draw*.5f : .5f*draw;
                    return WithStep(17,true);
                }
                if(moving && !longArm) return FootGuard(out u);
                u=.5f+.022f*Mathf.Sin(clock*tempo*2.4f+persona);
                return WithStep(longArm ? 29 : 17,true);
            }
            if(model.Wardrobe.MovingPistol)
            {
                float belt=model.Wardrobe.BeltPhase;
                u=model.Wardrobe.ReturningBelt ? 1-.5f*belt : .5f*belt;
                return WithStep(model.Wardrobe.SparePistol ? 44 : 43);
            }
            if(shooting) return Firelock(longArm,observer,out u);
            return 0;
        }

        int Firelock(bool longArm,bool observer,out float u)
        {
            if(reload>0 && shot>.135f)
            {
                if(longArm)
                {
                    if(reload<.32f) { u=reload/.32f; return WithStep(52); }
                    if(reload<ReloadBeat.Ram) { u=Mathf.InverseLerp(.32f,ReloadBeat.Ram,reload); return WithStep(53); }
                    u=Mathf.InverseLerp(ReloadBeat.Ram,1,reload);
                    return WithStep(54);
                }
                if(reload<.143f) { u=reload/.143f; return WithStep(46); }
                if(reload<ReloadBeat.Charged) { u=Mathf.InverseLerp(.143f,ReloadBeat.Charged,reload); return WithStep(47); }
                if(reload<ReloadBeat.Lift) { u=Mathf.InverseLerp(ReloadBeat.Charged,ReloadBeat.Lift,reload); return WithStep(48); }
                u=Mathf.InverseLerp(ReloadBeat.Lift,1,reload);
                return WithStep(49);
            }
            if(shot>.55f && (draw<1 || !observer && aim<.35f))
            {
                u=returning ? 1-.5f*draw : .5f*draw;
                return WithStep(longArm ? 50 : observer && !model.Wardrobe.Gear.Kit.BeltDrawn ? 44 : 43);
            }
            u=shot<=.55f ? Mathf.Lerp(.50f,.92f,shot/.55f) : .20f+.245f*aim;
            return WithStep(longArm ? 51 : 45);
        }
    }
}
