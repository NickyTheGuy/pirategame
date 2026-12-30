using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        // Both constraints are in the same space as the final animated
        // shoulders. Keep the hand targets on the physical prop.
        void CounterReach()
        {
            if(!sleeves[0].active && !sleeves[1].active) return;
            foreach(var arm in sleeves)
            {
                arm.lead=false;
                if(arm.active) arm.Lead();
            }
            Vector3 Needed()
            {
                var centre=Vector3.zero;
                int count=0;
                foreach(var arm in sleeves)
                {
                    if(!arm.active) continue;
                    var to=arm.target-arm.upper.position;
                    float reach=to.magnitude-(arm.Span-.0065f);
                    if(reach<=0 || to.sqrMagnitude<.001f) continue;
                    centre+=to.normalized*reach;
                    ++count;
                }
                return count>0 ? centre/count : Vector3.zero;
            }
            Vector3 missing=Needed();
            if(missing.sqrMagnitude<.000001f) return;
            var centre=.5f*(sleeves[0].upper.position+sleeves[1].upper.position);
            Motion.Lean(centre,missing);
            Motion.WeightShift(Needed());
        }
    }

    internal sealed partial class VoyageMotion
    {
        internal void Lean(Vector3 centre,Vector3 missing)
        {
            // Turn from the waist, allowing the shoulder to travel without
            // pulling the hand or lengthening either segment of the arm.
            var axis=centre-spine.position;
            if(axis.sqrMagnitude<.01f) return;
            var turn=Quaternion.FromToRotation(axis,axis+missing);
            turn=Quaternion.RotateTowards(Quaternion.identity,turn,12.5f);
            spine.rotation=turn*spine.rotation;
            head.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.Inverse(turn),.65f)*head.rotation;
        }

        internal void WeightShift(Vector3 requestedShift)
        {
            if(requestedShift.sqrMagnitude<1e-7f || airborne) return;
            var leftAt=left.ankle.position;
            var rightAt=right.ankle.position;
            var l=left.ankle.rotation;
            var r=right.ankle.rotation;
            var shift=Vector3.ClampMagnitude(requestedShift,.104f*root.lossyScale.y);
            // Both ankle targets have priority. Intersect the two leg
            // reaches with the proposed shift of body weight.
            void Capacity(Foot leg,Vector3 boot)
            {
                float length=(leg.thigh.position-leg.knee.position).magnitude+(leg.knee.position-boot).magnitude;
                var axis=leg.thigh.position+shift-boot;
                shift+=Vector3.ClampMagnitude(axis,length-.00032f)-axis;
            }
            for(int i=0;i<3;i++) { Capacity(left,leftAt); Capacity(right,rightAt); }
            hips.position+=shift;
            left.Fit(leftAt,l,root.forward-.17f*root.right);
            right.Fit(rightAt,r,root.forward+.17f*root.right);
            if((Plants&1)!=0) Drift=Mathf.Max(Drift,(left.ankle.position-leftAt).magnitude);
            if((Plants&2)!=0) Drift=Mathf.Max(Drift,(right.ankle.position-rightAt).magnitude);
        }
    }
}
