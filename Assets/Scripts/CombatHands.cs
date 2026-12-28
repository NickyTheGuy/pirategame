using PirateGame.Shipwright;
using UnityEngine;
using static PirateGame.CombatMotion;
using static UnityEngine.Mathf;

namespace PirateGame
{
    internal sealed partial class CombatActor
    {
        // A low incoming cut passes underneath the catch. Keep its original
        // bend plane through the release to avoid rolling over the wrist.
        internal static bool LowerElbow(Weapon tool,Move m,bool lead) =>
            (tool==Weapon.Cutlass || tool>=Weapon.Rapier) &&
            m.Action is not (Kind.Measure or Kind.Brace) &&
            (lead || m.Line!=4 || m.Action is not (Kind.Parry or Kind.Emergency));

        static float Ramp(float start,float end,float t)=>SmoothStep(0,1,InverseLerp(start,end,t));
        static float Beat(float t,float hit,float width=.14f)
            =>Ramp(hit-width,hit,t)*(1-Ramp(hit+.025f,hit+1.38f*width,t));

        // The pad pressure anticipates contact and falls away more slowly.
        // Work entirely in clip time so pausing and scrubbing stay reversible.
        static float Squeeze(Move move,float t)
        {
            float strike=move.Power==0 ? .345f : .56f;
            return move.Action switch {
                Kind.Cut or Kind.Short=>Beat(t,strike),
                Kind.Thrust=>Beat(t,.35f),
                Kind.Link=>Max(Beat(t,.21f,.105f),Beat(t,.565f,.12f)),
                Kind.Chain=>Max(Beat(t,.23f),Beat(t,.73f)),
                Kind.Riposte=>Max(Beat(t,.27f),Beat(t,move.Power==0 ? .59f : .71f)),
                Kind.Lock=>Ramp(.17f,.3f,t)*(1-Ramp(.66f,.86f,t)),
                Kind.Style when move.Line==1=>Max(Beat(t,.21f),Beat(t,.64f)),
                Kind.Style or Kind.Finish=>Beat(t,move.Tool==Weapon.Axe ? .55f : .355f,.18f),
                Kind.Toss=>Beat(t,.285f),
                Kind.Guard or Kind.WeaponGuard or Kind.Stance=>Beat(t,.41f,.33f)*.66f,
                _=>Beat(t,.437f,.177f)
            };
        }

        static HandAction Gesture(in CombatMotion.Pose p,Move move,float t,bool lead,float force)
        {
            var a=new HandAction {form=Grasp.Free,pressure=.5f*(1-p.Open)+.13f*force,
                spread=Max(0,p.Open-.69f)*.8f,brace=.145f};
            float close=1-p.Open;
            if(!lead)
            {
                a.spread+=.49f*Beat(t,.56f);
                if(move.Action==Kind.Rally && move.Line==8) a.spread=Ramp(.33f,.73f,t);
                return a;
            }
            switch(move.Action)
            {
                case Kind.Seize: case Kind.Disarm when move.Line==0: case Kind.Grapple:
                case Kind.Pull: case Kind.Throw: case Kind.Shield:
                    a.hook=close;
                    a.spread=Max(Beat(t,.14f,.09f),Beat(t,.79f))*.89f;
                    if(move.Action==Kind.Grapple && move.Line==1)
                    {
                        a.hook*=1-Ramp(.43f,.56f,t);
                        a.spread=Max(a.spread,Beat(t,.59f,.15f));
                    }
                    break;
                case Kind.Shove: case Kind.Rail: case Kind.Mast: case Kind.Cannon: case Kind.Tackle:
                    a.spread=Ramp(.08f,.27f,t)*(1-Ramp(.67f,.96f,t));
                    a.brace+=.22f*a.spread;
                    break;
                case Kind.Distract:
                    a.pinch=close; a.hook=close*.75f; a.spread=Beat(t,.48f,.136f);
                    break;
                case Kind.Elbow: case Kind.BackElbow: case Kind.Shoulder:
                    a.pressure=close; break;
                case Kind.Stance when move.Line==9:
                    a.pinch=Ramp(.02f,.26f,t)*(1-Ramp(.73f,.98f,t)); a.hook=.5f*a.pinch;
                    break;
                case Kind.Stance when move.Line is 6 or 7:
                    a.pressure=.34f+.39f*force; break;
                case Kind.Rally when move.Line is 3 or 8:
                    a.spread=Ramp(.25f,.68f,t); break;
                case Kind.Rally when move.Line==1: case Kind.Kick: case Kind.Slip: case Kind.Step:
                    a.spread=.12f+.69f*force; break;
                case Kind.Wound: case Kind.Recoil: case Kind.Miss: case Kind.Late:
                    a.pressure=.21f+.66f*force; a.spread=.56f*Beat(t,.63f); break;
                default:
                    a.spread+=.33f*force; break;
            }
            return a;
        }

        internal static bool Broadside(Move m,bool lead)=>
            m.Action is Kind.Stock or Kind.WeaponGuard || m.Action==Kind.Point && m.Line==3 ||
            m.Action==Kind.Style && m.Line==1 || !lead && m.Action==Kind.PointParry && m.Line==2;

        internal Vector3 StockCentre=>Grip.position-Grip.forward*.026f-Grip.up*.01f;

        internal static HandShape HandProfile(Weapon w)=>w switch {
            Weapon.Axe or Weapon.Pike=>PlayerHand.Haft,
            Weapon.Rapier or Weapon.Sabre=>PlayerHand.Point,
            _=>PlayerHand.Edge
        };

        HandHold Hilt(HandHold old,Grasp form,bool right,Vector3 centre,Quaternion frame,float force,float? fitted=null) =>
            FitHilt(old,form,right,centre,frame,force,(right ? Shoulder : OffShoulder).position,fitted);

        internal static HandHold FitHilt(HandHold old,Grasp form,bool right,Vector3 centre,Quaternion frame,
            float force,Vector3 shoulder,float? fitted=null)
        {
            var shape=form==Grasp.Wide ? PlayerHand.Wide : form==Grasp.Point ? PlayerHand.Point : form==Grasp.Haft ? PlayerHand.Haft : PlayerHand.Edge;
            var offset=shape.wrist;
            var turn=shape.turn;
            if(!right) { offset.x=-offset.x; turn.y=-turn.y; turn.z=-turn.z; }
            var approach=centre-shoulder;
            var local=Quaternion.Inverse(frame)*approach.normalized;
            // Bias the curve towards the open side of a knuckle bow.
            // Projecting instead of taking atan2 avoids a 360 degree jump
            // on a straight thrust. A loose grip yields before the beat.
            float bend=Ramp(0,.82f,-local.z);
            float roll=fitted ?? Clamp((105+16*force)*local.x-95*bend,-111,56);
            frame*=Quaternion.Euler(0,roll,0);
            old.turn=frame*turn;
            old.wrist=centre+frame*offset;
            old.action.form=form;
            return old;
        }

        internal static Vector3 CollarShift(Vector3 toHand,Vector3 aim)
        {
            float fold=Ramp(65,116,Vector3.Angle(toHand,aim));
            return (toHand-.19f*aim).normalized*(fold*.055f);
        }

        void Reseat(ref HandHold h,bool right)
        {
            var upper=right ? Shoulder : OffShoulder;
            var span=right ? Span : OffSpan;
            // Ease a folded grip forward at the collar before the elbow solve.
            if(right && h.action.form!=Grasp.Free)
                upper.position+=CollarShift(h.wrist-upper.position,h.turn*Vector3.up);
            // Ease into the second collar turn. Switching it on at full
            // reach could move the entire arm several centimetres in one frame.
            var joint=right ? collar : offCollar;
            var rest=joint.rotation;
            float reach=(upper.position-h.wrist).magnitude/span;
            if(reach>.83f)
            {
                LeadShoulder(joint,upper,h.wrist,span);
                joint.rotation=Quaternion.Slerp(rest,joint.rotation,Ramp(.83f,1.015f,reach));
            }
            h.wrist+=Limit(upper.position,h.wrist,span);
            h.action.face=Head.position+.05f*Vector3.up;
            Rig.JoinWeapon(right,h);
        }

        // Resolve after blade crossings so that a parry can move the sword
        // without resetting the fingers or disturbing the other actor.
        internal void Hands(in CombatMotion.Pose p,Move m,float t,bool lead,float roll)
        {
            if(p.Tool==Weapon.Empty) return;
            float force=Squeeze(m,t);
            var right=originalRight;
            var left=originalLeft;
            var frame=Grip.rotation*Quaternion.Euler(90,0,0);
            switch(p.Tool)
            {
                case Weapon.Musket when Broadside(m,lead):
                    var across=frame*Quaternion.Euler(0,80,0);
                    right=Hilt(right,Grasp.Wide,true,StockCentre,across,force,roll);
                    // Seat the rear knuckles clear of the wood as the stock
                    // rolls across the chest. Keep the signet on the finger.
                    right.wrist+=Grip.rotation*new Vector3(.005f,.006f,-.003f);
                    left=Hilt(left,Grasp.Haft,false,Grip.position+Grip.up*.022f+Grip.forward*(p.Support+.032f),across,force);
                    left.action.pressure=.16f+.84f*force;
                    // Keep the support elbow under the raised stock.
                    if(lead && (m.Action==Kind.WeaponGuard || m.Action==Kind.Point))
                        left.action.elbowOffset=p.Facing*new Vector3(.36f,-.54f,.18f);
                    break;
                case Weapon.Musket:
                    right.action.form=Grasp.Stock;
                    right.action.elbowOffset=Grip.up+.91f*Grip.right;
                    var pitch=Quaternion.AngleAxis(-12,Grip.up);
                    right.wrist=Grip.position+pitch*(right.wrist-Grip.position)+.003f*Grip.right;
                    right.turn=pitch*right.turn;
                    left.wrist+=Grip.up*.007f;
                    left.action=new HandAction {form=Grasp.ForeEnd,pressure=.24f+.76f*force};
                    break;
                case Weapon.Pistol:
                    right.action.form=Grasp.Lock;
                    if(m.Action==Kind.Toss)
                    {
                        // Let the fingers leave the lock on the open side
                        // before the airborne pistol starts to tumble.
                        float peel=Ramp(.404f,.454f,t)*(1-Ramp(.47f,.63f,t));
                        right.wrist+=p.Facing*new Vector3(.06f,0,-.052f)*peel;
                    }
                    if(m.Action==Kind.Whip)
                    {
                        // Roll around the angled pistol butt as the barrel
                        // turns broadside. Keep the index out of the bow.
                        var pivot=Quaternion.AngleAxis(-5*force,Grip.up-.32f*Grip.forward);
                        right.turn=pivot*right.turn;
                        right.wrist=Grip.position+pivot*(right.wrist-Grip.position)+.0025f*force*Grip.right;
                    }
                    break;
                case Weapon.Bottle: right.action.form=Grasp.Neck; break;
                default:
                    // Track the empty palm during a drop, without following
                    // the spun prop. Reconstruct its old clipped reach.
                    var centre=Grip.position;
                    if(p.Air>0)
                    {
                        frame=hand.rotation*Quaternion.Euler(90,0,0);
                        centre=right.wrist-hand.rotation*Quaternion.Euler(90,0,0)*HandShape.Load.wrist;
                    }
                    var form=p.Tool switch {
                        Weapon.Axe or Weapon.Pike=>Grasp.Haft,
                        Weapon.Rapier or Weapon.Sabre=>Grasp.Point,
                        _=>Grasp.Edge
                    };
                    right=Hilt(right,form,true,centre,frame,force,roll);
                    if(p.Tool==Weapon.Pike)
                    {
                        left=Hilt(left,form,false,centre+Grip.forward*.496f,frame*Quaternion.Euler(0,80,0),force);
                        left.action.pressure=.24f+.76f*force;
                    }
                    break;
            }
            if(m.Action==Kind.Swap && p.Release>0)
            {
                // Both holster poses pass through the same open palm. The
                // prop change happens inside the fully released interval.
                float drawTime=p.Tool==Weapon.Cutlass ? Ramp(.1f,1,p.Release) : p.Release;
                right.wrist=Vector3.Lerp(right.wrist,p.At(new Vector3(.48f,.98f,.12f)),drawTime);
                var blade=frame*Quaternion.Euler(0,roll,0)*PlayerHand.Edge.turn;
                var draw=Quaternion.Slerp(blade,Grip.rotation*HandShape.Pistol.turn,.5f);
                right.turn=Quaternion.Slerp(right.turn,draw,drawTime);
            }
            if(p.Tool==Weapon.Cutlass && p.Release>0)
            {
                // Withdraw on the open side before the knuckles unfold.
                var pull=frame*Quaternion.Euler(0,roll,0);
                float lift=Ramp(0,.26f,p.Release);
                right.open=Ramp(0,1,p.Release);
                if(m.Action==Kind.Swap) lift*=1-Ramp(.44f,1,p.Release);
                right.wrist+=pull*new Vector3(.128f,0,-.054f)*lift;
                if(m.Action==Kind.Disarm && !lead)
                    right.wrist-=p.Facing*Vector3.forward*(.11f*Ramp(.32f,.98f,p.Release));
            }
            // On the low right attack, carry the elbow under the cheek
            // throughout the windup instead of changing sides at the temple.
            if(!lead && m.Line==3 && m.Action is Kind.Parry or Kind.Emergency)
                right.action.elbowOffset=p.Facing*new Vector3(0,-.4f,-.4f);
            if(m.Action==Kind.Chain)
                right.action.elbowOffset=p.Facing*ChainOffset;
            right.action.settle=LowerElbow(p.Tool,m,lead);
            right.action.pressure=.24f+.76f*force;
            right.action.spread=m.Action==Kind.Swap ? .12f : m.Action==Kind.Toss ? .38f+.62f*Beat(t,.5f) : .84f;
            if(left.action.form==Grasp.None)
            {
                left.action=Gesture(p,m,t,lead,force);
                // Fold the off hand under the jaw on the elbow strike.
                // Keep the arm outside the other sailor as the hold turns.
                if(lead && m.Action==Kind.Elbow)
                    left.wrist+=p.Facing*new Vector3(-.19f,-.145f,.024f)*(1-p.Open);
                if(lead && m.Action is Kind.Throw or Kind.Shield)
                    left.wrist+=p.Facing*new Vector3(-.119f,-.173f,-.074f)*Beat(t,.604f,.111f);
                if(lead && m.Action==Kind.Stance && m.Line==9)
                    left.wrist+=.028f*Grip.up;
                var direction=(Rig.PalmAt(false)-OffElbow.position).normalized;
                var facing=p.Facing*Quaternion.Euler(32,-9,0);
                var carry=Quaternion.FromToRotation(facing*Vector3.forward,direction)*facing;
                float push=InverseLerp(.145f,.365f,left.action.brace);
                left.turn=carry*Quaternion.LookRotation(Vector3.up,Vector3.forward)*
                    Quaternion.Euler(0,Lerp(-18+force*26,-80,push),-39-114*left.action.brace);
            }
            Shoulder.localRotation=upperRest; OffShoulder.localRotation=offUpperRest;
            Elbow.localRotation=lowerRest; OffElbow.localRotation=offLowerRest;
            Reseat(ref right,true); Reseat(ref left,false);
            Rig.EndRehearsal(p.Elbow);
            DressCuffs(p.Tool==Weapon.Musket);
        }
    }
}
