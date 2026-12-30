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
