using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        Transform tool;
        bool bailing;
        float stroke,toolAngle;

        internal void TakeTool(Transform prop,bool bucket,float beat,float angle)
        {
            tool=prop;
            bailing=bucket;
            stroke=beat;
            toolAngle=angle;
        }

        // Choose the elbow from the visible palm and forearm. When the
        // forearm is nearly straight leave the bend toward the outside.
        void WorkArm(bool right,HandHold grip,float take=1,bool grasp=true)
        {
            var arm=sleeves[right ? 0 : 1];
            var line=grip.turn*arm.palmFrame*Vector3.up;
            var elbow=grip.wrist-line*Vector3.Distance(arm.hand.position,arm.fore.position);
            var pole=elbow-arm.upper.position+transform.TransformDirection(arm.side,-1,-.38f)*.016f;
            grip.turn=Quaternion.Slerp(arm.hand.rotation,grip.turn,take);
            grip.wrist=Vector3.Lerp(arm.hand.position,grip.wrist,take);
            if(take<1)
            {
                var start=arm.upper.position;
                float span=Vector3.Distance(start,arm.fore.position)+Vector3.Distance(arm.fore.position,arm.hand.position);
                grip.wrist=start+Vector3.ClampMagnitude(grip.wrist-start,span);
            }
            JoinWeapon(right,grip);
            arm.Join(pole,take,grasp:grasp);
            FreeArm(right);
        }

        void WorkTool()
        {
            var arm=sleeves[1];
            var origin=arm.upper.position;
            float upper=Vector3.Distance(origin,arm.fore.position);
            float fore=Vector3.Distance(arm.fore.position,arm.hand.position);
            if(!bailing)
            {
                // Lead with the elbow, then let the mallet head swing past
                // the knuckles. Build out from the actual sleeve lengths.
                var swing=transform.rotation*Quaternion.Euler(toolAngle,-12+9*stroke,0);
                var hold=HandHold.Wrapped(Vector3.zero,swing,false);
                var down=transform.TransformDirection(-.18f,-1,.04f+.58f*stroke);
                var elbow=origin+down.normalized*upper;
                var follow=transform.TransformDirection(Quaternion.Euler(-5+22*stroke,-4,0)*Vector3.forward);
                var aim=hold.turn*arm.palmFrame*Vector3.up;
                var wrist=elbow+Vector3.RotateTowards(aim,follow,(6+18*stroke)*Mathf.Deg2Rad,0)*fore;
                tool.SetPositionAndRotation(wrist-hold.wrist,swing);
                hold.wrist=wrist;
                WorkArm(false,hold);
                return;
            }

            float tip=toolAngle/94;
            var heading=transform.rotation*Quaternion.Euler(0,-43*tip,0);
            var turn=heading*Quaternion.Euler(toolAngle,0,0);
            var bar=heading*Vector3.right;
            // Raise the bail out in front before tipping. Its base swings
            // back toward the waist as the lip turns over.
            var point=transform.position+transform.TransformDirection(-.246f-.066f*stroke,
                1.164f-.76f*stroke,.425f+.085f*(1-stroke));
            var forward=heading*Vector3.forward-transform.up*(.3f+1.21f*stroke);
            var grip=HandHold.Wrapped(point,Quaternion.LookRotation(forward,bar),false);
            arm.RollOnShaft(ref grip,point,bar,default,1);
            var reach=grip.wrist-origin;
            var shift=Vector3.ClampMagnitude(reach,.97f*(upper+fore))-reach;
            grip.wrist+=shift;
            tool.SetPositionAndRotation(point+shift+turn*Vector3.up*(.004f*tool.lossyScale.y),turn);
            WorkArm(false,grip);

            float steady=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.01f,.64f,tip));
            if(steady<=0) return;
            var free=sleeves[0];
            var rim=tool.TransformPoint(.135f,-.258f,0);
            var palm=Quaternion.LookRotation(-bar,transform.forward)*Quaternion.Inverse(free.palmFrame);
            var support=new HandHold {turn=palm,wrist=rim-palm*free.pad};
            free.centre=rim;
            free.TakeAtPoint(ref support,1,transform.TransformDirection(1,-1,-.55f));
            WorkArm(true,support,steady,false);
        }
    }
}
