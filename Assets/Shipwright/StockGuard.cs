using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        Transform fightingStock,heel,tip;
        float braceWeight;
        BladeContact steel;
        bool heelFirst;

        internal void GuardStock(Transform stock,float amount,BladeContact contact,bool butt,
            Transform edgeBase,Transform edgeTip)
        {
            fightingStock=stock;
            braceWeight=amount;
            steel=contact;
            heelFirst=butt && !contact.Defending;
            heel=edgeBase;
            tip=edgeTip;
        }

        float LeadArm(Sleeve arm,Transform joint,float weight,bool aiming=false)
        {
            var origin=arm.upper.position;
            float length=Vector3.Distance(origin,arm.fore.position)+Vector3.Distance(arm.fore.position,arm.hand.position);
            float reach=Vector3.Distance(arm.target,origin)/length;
            float lead=Mathf.SmoothStep(0,1,aiming ? Mathf.InverseLerp(.96f,1.09f,reach)
                : Mathf.InverseLerp(.72f,1.05f,reach));
            if(lead*weight>0)
            {
                var shrug=Quaternion.FromToRotation(origin-joint.position,arm.target-joint.position);
                joint.rotation=Quaternion.RotateTowards(Quaternion.identity,shrug,38*lead*weight)*joint.rotation;
                reachingHigh=true;
            }
            return .963f*length;
        }

        // The elbow for a straight wrist lies a forearm behind the palm.
        // Ease the whole stock toward that reach when the grip gets so
        // close that there would be no room to fold the arm.
        Vector3 RoomToBend(Sleeve arm)
        {
            var start=arm.upper.position;
            var aim=arm.hold.turn*arm.palmFrame*Vector3.up;
            var joint=arm.fore.position;
            float upper=Vector3.Distance(joint,start);
            float fore=Vector3.Distance(joint,arm.hand.position);
            var elbow=arm.target-start-aim*fore;
            var outside=transform.TransformDirection(arm.side,-.27f,-.25f);
            var side=Vector3.ProjectOnPlane(elbow+.043f*outside,aim).normalized;
            float cosine=Mathf.Clamp(Vector3.Dot(elbow.normalized,aim),-.48f,.86f);
            var goal=(cosine*aim+Mathf.Sqrt(1-cosine*cosine)*side)*upper;
            return Vector3.ClampMagnitude(goal-elbow,.146f);
        }

        void FitGuard()
        {
            var right=sleeves[0];
            var left=sleeves[1];
            var stock=fightingStock;
            var pivot=stock.position;
            var shaft=stock.forward;
            var local=transform.InverseTransformDirection(shaft);
            float cross=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.75f,.04f,local.z));
            if(cross>0)
            {
                right.hold.wrist=right.target;
                right.hold.Cradle(stock,cross*braceWeight);
                right.target=right.hold.wrist;
            }
            SlideSupport(shaft,Mathf.Clamp01(seated+braceWeight));
            var r=LeadArm(right,torso[5],braceWeight);
            if(seated>0) LeadArm(left,torso[6],seated,true);
            var l=LeadArm(left,torso[6],braceWeight);
            var move=RoomToBend(right)*.56f+RoomToBend(left)*.36f;
            // When winding for a butt strike the stock passes broadside.
            // Swing it clear of the chest before drawing the elbows back.
            float room=Vector3.Dot(left.target+move-left.upper.position,transform.forward);
            move+=transform.forward*(cross*Mathf.Clamp(.274f-room,0,.127f));
            void Within(Sleeve arm,float span)
            {
                var line=arm.target+move-arm.upper.position;
                move+=Vector3.ClampMagnitude(line,span)-line;
            }
            for(int i=0;i<3;i++)
            {
                Within(right,r);
                Within(left,l);
            }
            move*=Mathf.SmoothStep(0,1,braceWeight*1.22f);
            float weight=steel.Weight;
            var turn=Quaternion.identity;
            if(weight>0)
            {
                var mark=steel.Point-pivot;
                var aim=mark-move;
                var along=mark;
                if(!heelFirst && tip)
                {
                    var a=steel.Defending || !heel ? Vector3.zero : heel.position-pivot;
                    var b=tip.position-pivot;
                    var edge=(b-a).normalized;
                    var lateral=Vector3.ProjectOnPlane(a,edge);
                    float d=Mathf.Sqrt(Mathf.Max(0,aim.sqrMagnitude-lateral.sqrMagnitude));
                    along=lateral+edge*Mathf.Clamp(d,Vector3.Dot(a,edge),Vector3.Dot(b,edge));
                }
                var fit=Quaternion.FromToRotation(along,aim);
                move=Vector3.Lerp(move,mark-fit*along,weight);
                turn=Quaternion.Slerp(turn,fit,weight);
            }
            // Recover the heel by dipping the muzzle past the supporting
            // elbow. While in contact turn about the strike, then the lock.
            if(heelFirst && cross>0)
            {
                var front=pivot+move+turn*(left.target-pivot);
                float distance=Vector3.Distance(front,left.upper.position);
                float fold=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,.155f,distance));
                var dip=Quaternion.AngleAxis(19*fold*cross*braceWeight,Vector3.Cross(turn*shaft,-transform.up));
                var axis=(steel.Point-pivot-move)*weight;
                move+=axis-dip*axis;
                turn=dip*turn;
            }
            stock.SetPositionAndRotation(pivot+move,turn*stock.rotation);
            foreach(var arm in sleeves)
            {
                arm.target=arm.hold.wrist=pivot+move+turn*(arm.target-pivot);
                arm.hold.turn=turn*arm.hold.turn;
            }
            var support=left.hold;
            left.RollOnShaft(ref support,stock.position+stock.up*.026f,stock.forward,default,.71f*braceWeight);
            left.hold=support;
            left.target=support.wrist;
        }
    }
}
