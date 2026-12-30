using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        NearRum nearRum;
        internal bool CarryingRum => nearRum.Draw>0 && bottle?.Visible==true;

        // The patient, the live aim and the treatment clock stay authoritative.
        // Cache only the local wrists. An interrupted pour stops dispensing on
        // its tick, then both hands withdraw from where the player saw them.
        struct NearRum
        {
            internal float Draw;
            float lastTime,returning,open;
            Vector3 drink,free;
            Quaternion turn,palm;

            internal void Hold(Transform eye,float time,bool stowing,ref Vector3 grip,ref Quaternion hand)
            {
                if(time>.26f) Draw=1;
                else Draw=Mathf.MoveTowards(Draw,stowing ? 0 : 1,Time.deltaTime/(stowing ? .18f : .24f));
                if(time<lastTime && (time==0 || lastTime-time>.2f)) returning=1;
                lastTime=time;
                returning=Mathf.MoveTowards(returning,0,Time.deltaTime/.246f);
                float settle=Mathf.SmoothStep(0,1,returning);
                if(settle>0)
                {
                    grip=Vector3.Lerp(grip,eye.TransformPoint(drink),settle);
                    hand=Quaternion.Slerp(hand,eye.rotation*turn,settle);
                }
                if(time>0)
                {
                    drink=eye.InverseTransformPoint(grip);
                    turn=Quaternion.Inverse(eye.rotation)*hand;
                }
                float down=Mathf.SmoothStep(1,0,Draw);
                float sweep=4*down*(1-down);
                grip+=eye.TransformVector(-.056f*down+.031f*sweep,-.536f*down,-.087f*down+.017f*sweep);
                hand=Quaternion.AngleAxis(19*down-6*sweep,eye.forward)*hand;
            }

            internal void ReleasePalm(PirateModel arms,Transform eye,float time)
            {
                var wrist=arms.handL.bone;
                float ease=Mathf.SmoothStep(0,1,returning)*Draw;
                if(ease>0)
                {
                    wrist.position=Vector3.Lerp(wrist.position,eye.TransformPoint(free),ease);
                    wrist.rotation=Quaternion.Slerp(wrist.rotation,eye.rotation*palm,ease);
                    arms.SetGrip(arms.slapGrip,Mathf.Lerp(arms.GripWeight(arms.slapGrip),open,ease));
                }
                if(time>0)
                {
                    free=eye.InverseTransformPoint(wrist.position);
                    palm=Quaternion.Inverse(eye.rotation)*wrist.rotation;
                    open=arms.GripWeight(arms.slapGrip);
                }
            }
        }
    }
}
