using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class VoyageMotion
    {
        Transform shortSteel;
        Item bladeKind;
        int bladeFrame=-1;
        Pose waitingGuard;
        float bare,bladeTake;
        bool leavingLeather;
        internal bool DrawingSteel=>bladeKind!=Item.Empty && bare<1 && bare>0;
        internal bool BeltTransfer=>DrawingSteel && bare<.42f;

        // The display and the belt use the very same weapon frame. Save
        // the last guard in sailor space before the public equipment state
        // changes. Both directions can reverse while the point is in leather.
        internal void OfferBlade(Transform hilt)
        {
            shortSteel=hilt;
            bladeFrame=Time.frameCount;
        }

        float edgeRoll;
        int rollFrame=-2;

        // Roll the palm on the grip without moving the steel. Let the
        // elbow come under a raised guard instead of folding the wrist.
        internal void TurnGrip(Transform hilt,ref HandHold hold)
        {
            if(!model.HomeDeck || !model.HomeDeck.ActionAboard.Bridged || !chest) return;
            var axis=hilt.forward;
            var fore=hilt.position-map["RightUpperArm"].position;
            var into=Vector3.ProjectOnPlane(fore,axis);
            var palm=Vector3.ProjectOnPlane(hold.turn*Vector3.up,axis);
            float desired=Vector3.SignedAngle(palm,into,axis);
            desired=Mathf.Clamp(desired*.86f,-62,62)*Ramp(.038f,.21f,into.magnitude)*
                Ramp(44,87,Vector3.Angle(fore,hold.turn*Vector3.up));
            if(rollFrame!=Time.frameCount-1) edgeRoll=0;
            rollFrame=Time.frameCount;
            edgeRoll=Mathf.MoveTowards(edgeRoll,desired,Time.deltaTime*735);
            var roll=Quaternion.AngleAxis(edgeRoll,axis);
            hold.wrist=hilt.position+roll*(hold.wrist-hilt.position);
            hold.turn=roll*hold.turn;
        }

        Vector3 fileShift;
        Quaternion fileTurn=Quaternion.identity;
        int fileFrame=-2;
        float fileGuard;

        // A remote player's hilt is fitted by the display, not the watch.
        // Check its actual edge before fitting the arm. The view through
        // the player's own eyes and the authority's hit clock stay separate.
        internal void GuardInCompany(Transform hilt,Transform heel,Transform tip,
            float freedom,bool striking,in BladeContact bind)
        {
            if(!model.HomeDeck || !model.HomeDeck.ActionAboard.Bridged || !heel || !tip || !chest) return;
            var point=hilt.position;
            var lead=heel.position-point;
            var line=tip.position-heel.position;
            if(line.sqrMagnitude<.0025f) return;
            limits.Clear();
            model.HomeDeck.Neighbours(this,false);
            float inv=1/line.sqrMagnitude;
            float crowd=0;
            foreach(var v in limits)
            {
                var at=heel.position+line*Mathf.Clamp01(Vector3.Dot(v.centre-heel.position,line)*inv);
                crowd=Mathf.Max(crowd,Ramp(.34f,.064f,(v.centre-at).magnitude-v.radius));
            }
            if(fileFrame!=Time.frameCount-1)
            {
                fileGuard=0;
                fileTurn=Quaternion.identity;
                fileShift=Vector3.zero;
            }
            fileFrame=Time.frameCount;
            float step=Mathf.Min(Time.deltaTime,.05f);
            fileGuard=Mathf.MoveTowards(fileGuard,crowd,step*(crowd>fileGuard ? 9 : 3.2f));
            var local=hilt.parent;
            var axis=local.rotation;
            var up=axis*new Vector3(-.045f,.984f,.173f);
            var ready=local.TransformPoint(.236f,1.232f,.281f);
            var lift=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(line,up),fileGuard);
            var tuck=Vector3.ClampMagnitude(ready-point,.28f)*fileGuard;
            var turn=Quaternion.RotateTowards(axis*fileTurn*Quaternion.Inverse(axis),lift,step*620);
            var shift=Vector3.MoveTowards(axis*fileShift,tuck,step*2.52f);
            // An elbow can still move across a raised guard. Prefer a small
            // rotation at the hilt to pushing the arm out of its socket.
            // Keep the struck point fixed through the hit stop. On release
            // let the hilt follow through sooner than the blade can fall back
            // through a sleeve. The guard must not erase an active cut.
            bool pinned=bind.Fresh;
            var fixedPoint=heel.position+line*Mathf.Clamp01(Vector3.Dot(bind.Point-heel.position,line)*inv);
            var pivot=pinned ? fixedPoint : point;
            var basis=point-pivot;
            turn=Quaternion.Slerp(Quaternion.identity,turn,freedom);
            shift*=freedom;
            Surround(this,true);
            for(int pass=0;pass<6;pass++)
            {
                var start=pivot+shift+turn*(basis+lead);
                var span=turn*line;
                float depth=.0005f;
                Vector3 arm=default,move=default;
                foreach(var v in limits)
                {
                    var near=start+span*Mathf.Clamp01(Vector3.Dot(v.centre-start,span)*inv);
                    var gap=near-v.centre;
                    // Leave room for the hat brim and coat hem beyond the
                    // body. The wearer's own shoulder stays on its measured fit.
                    float overlap=v.radius+(v.owner ? .025f : .046f)-gap.magnitude;
                    if(overlap<=depth) continue;
                    depth=overlap;
                    arm=near-pivot-shift;
                    move=gap.normalized*overlap;
                }
                if(depth<=.0005f) break;
                if(arm.sqrMagnitude>.0004f)
                {
                    var roll=Quaternion.FromToRotation(arm,arm+.86f*move);
                    var next=Quaternion.RotateTowards(Quaternion.identity,roll*turn,
                        pinned ? 12 : striking ? Mathf.Lerp(20,54,freedom) : 96);
                    if(pinned && (next*basis-basis).sqrMagnitude>.072f*.072f)
                        next=Quaternion.RotateTowards(Quaternion.identity,next,
                            2*Mathf.Asin(Mathf.Min(1,.036f/basis.magnitude))*Mathf.Rad2Deg);
                    move-=next*Quaternion.Inverse(turn)*arm-arm;
                    turn=next;
                }
                if(!pinned)
                    shift=Vector3.ClampMagnitude(shift+move,striking ? .072f+.078f*freedom : .277f);
            }
            fileShift=Quaternion.Inverse(axis)*shift;
            fileTurn=Quaternion.Inverse(axis)*turn*axis;
            hilt.SetPositionAndRotation(pivot+shift+turn*basis,turn*hilt.rotation);
        }

        internal void DrawSteel()
        {
            var kit=model.Wardrobe.Gear.Kit;
            bool armed=bladeFrame==requested && drawnOn==requested && Stack.IsCutlass(held) &&
                shortSteel && shortSteel.gameObject.activeInHierarchy && kit.BladeDrawn;
            bool put=bladeKind!=Item.Empty && kit.Cutlass==bladeKind && !kit.Busy &&
                workStamp!=serial && model.Wardrobe.Gear.Blade;
            if(health.Disabled || !clips[17] || !armed && !put)
            {
                bare=0;
                bladeKind=Item.Empty;
                return;
            }
            leavingLeather=armed;
            if(armed)
            {
                bladeKind=held;
                waitingGuard=new Pose(root.InverseTransformPoint(shortSteel.position),
                    Quaternion.Inverse(root.rotation)*shortSteel.rotation);
            }
            // Combat is never queued behind the costume. Clear the point
            // during the gather, before either the guard or the attack lands.
            float duration=armed ? .696f : .662f;
            if(armed && (guard>0 || remain>0 || contact.Fresh)) bare=1;
            else if(armed && attack>0) bare=Mathf.Max(bare,Ramp(0,.144f,cut));
            bare=Mathf.MoveTowards(bare,armed ? 1 : 0,dt/duration);
            if(bare<=0) bladeKind=Item.Empty;
            bladeTake=Ramp(.052f,.334f,bare);
        }

        // Put the off shoulder behind the grip and clear the forward thigh.
        void AcrossBelt()
        {
            if(!DrawingSteel) return;
            var roll=root.up;
            float brace=Ramp(.073f,.36f,bare)-Ramp(.52f,.94f,bare);
            spine.rotation=Quaternion.AngleAxis(-14*brace,roll)*spine.rotation;
            chest.rotation=Quaternion.AngleAxis(-11*brace,roll)*chest.rotation;
            neck.rotation=Quaternion.AngleAxis(13*brace,roll)*neck.rotation;
        }

        internal void PassGuard()
        {
            if(!DrawingSteel || !Active) return;
            var gear=model.Wardrobe.Gear;
            var caseAt=gear.Sheath;
            var blade=leavingLeather ? shortSteel : gear.Blade;
            if(!blade || !caseAt) return;
            // The leather is curved from the throat to the chape. Follow
            // that curve out, lifting the hilt rather than pivoting a buried
            // tip through the wearer's thigh.
            float pocket=Ramp(.205f,.431f,bare)-Ramp(.704f,.949f,bare);
            float pull=Ramp(.331f,.728f,bare);
            float clear=Ramp(.724f,1,bare);
            var original=caseAt.rotation;
            var axis=Quaternion.AngleAxis(11*pocket,root.up)*original*Quaternion.Euler(6*pocket,0,0);
            var belt=caseAt.position+root.rotation*new Vector3(-.012f,-.026f,-.034f)*pocket;
            caseAt.SetPositionAndRotation(belt,axis);
            float distance=.666f*pull;
            var rising=belt+axis*new Vector3(0,.15f*distance*(distance+.253f),-distance);
            var lead=axis*Quaternion.Euler(17.2f*distance,0,0);
            var point=root.TransformPoint(waitingGuard.position);
            var ready=root.rotation*waitingGuard.rotation;
            // Once the point clears, sweep it out along the free side.
            // Pass through point-down to keep the edge out of the chest.
            var swing=root.rotation*Quaternion.Euler(38,57,-16);
            var high=Vector3.Lerp(rising,point,clear);
            high+=root.rotation*new Vector3(.043f,.016f,.093f)*(4*clear*(1-clear));
            var turn=Quaternion.Slerp(Quaternion.Slerp(lead,swing,clear),
                Quaternion.Slerp(swing,ready,clear),clear);
            blade.SetPositionAndRotation(high,turn);
            var grasp=model.Wardrobe.BladeHold(blade,true,Grasp.Edge,.28f+.32f*pull*(1-clear));
            Grip(true,grasp,bladeTake);
        }
    }
}
