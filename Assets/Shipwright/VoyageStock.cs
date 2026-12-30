using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class VoyageMotion
    {
        int watchFit=-1;
        int watchBend=-2;
        int boundElbow=-1;
        Vector3 elbowAt;
        Vector3 stockAllowance;
        float watchPole;
        internal float SupportStop=>watchFit==serial && Id is 24 or 29 or 30 or 31 or FlinchL ? .163f : .145f;

        // The fitted watch coat is thicker than the original gunner's sleeve.
        // Measure the actual weapon after the guard turn, before the supporting
        // hand slides along the fore-end. Keep the barrel parallel to its aim.
        internal Vector3 SetWatchStock(Transform rifle,Vector3 shoulder)
        {
            if(watchFit==serial || Observer || !model.Kit || draw<.91f)
                return Vector3.zero;
            if(contact.Fresh || contact.Defending && contact.Pressure>0)
            {
                // The bind determines the gun and both wrists. Only the
                // trigger elbow can yield around that fixed reach line.
                if(!contact.Fresh && contact.Defending && reload<=0)
                    boundElbow=serial;
                return Vector3.zero;
            }
            // The first smoke frame also starts the reload clock. Let the
            // cheek release as the shoulder yields, before taking a round.
            bool release=reload>0 && reload<.023f && Id is 51 or 52 && watchFit==serial-1;
            if(reload>0 && !release) return Vector3.zero;
            bool sight=release || Id is 30 or 51 || Id is 31 or FlinchL &&
                action is TaskAtSea.Aim or TaskAtSea.Rise or TaskAtSea.Kneel;
            if(!sight && Id is not (15 or DodgeL or DodgeB or 24 or 26 or 27 or 28 or 29 or 31 or FlinchL or 50))
                return Vector3.zero;
            var right=root.right;
            var forward=root.forward;
            var barrel=rifle.forward;
            var ready=Ramp(.48f,.92f,Vector3.Dot(barrel,forward));
            var shift=Vector3.zero;
            float pole;
            if(!sight)
            {
                if(Id==29)
                {
                    // With a close opponent, the barrel can already be across
                    // the chest. Only bring the lock out of a collapsed guard.
                    float ahead=Vector3.Dot(rifle.position-shoulder,forward);
                    float carry=Mathf.Clamp(.091f-ahead,0,.148f)*(.36f+.64f*ready);
                    shift=new Vector3(.155f,-.244f,1)*carry;
                }
                // The butt sweeps across the forearm as the rifle turns.
                // Open the elbow about the reach axis, keeping the palm on
                // the trigger. Committed thrusts only get elbow relief.
                var sweep=Ramp(.105f,.745f,-Vector3.Dot(barrel,right));
                pole=Mathf.Lerp(Id is 26 or 27 or 28 or 29 ? 21 : 0,74,sweep);
                if(Id==28) pole*=Ramp(.135f,0,StockBlow);
            }
            else
            {
                // During a kneel the head moves independently of the bore.
                // Follow the cheek vertically, including the gun's elevation.
                var fromGrip=head.position-rifle.position;
                var toCheek=Vector3.ProjectOnPlane(fromGrip,barrel);
                float across=Mathf.Max(Vector3.Dot(fromGrip,right)+.138f,
                    Vector3.Dot(neck.position-rifle.position,right)+.129f);
                float high=Vector3.Dot(toCheek,root.up)+.032f;
                shift=new Vector3(Mathf.Clamp(across,0,.105f),Mathf.Clamp(high,-.104f,.052f),0)*ready;
                pole=29*ready;
                if(release)
                {
                    float recoil=Ramp(.023f,.011f,reload);
                    shift*=recoil;
                    pole*=recoil;
                }
            }
            if(watchFit==serial-1 && reload<=0)
            {
                stockAllowance=sight || Id==29 ?
                    Vector3.MoveTowards(stockAllowance,shift,dt*1.66f) : Vector3.zero;
                watchPole=Mathf.MoveTowards(watchPole,pole,dt*534);
            }
            else
            {
                stockAllowance=shift;
                watchPole=pole;
            }
            watchFit=serial;
            return root.rotation*stockAllowance;
        }

        internal void EvadeStock(Transform arm,Vector3 target)
        {
            if(watchFit!=serial || Id is not (15 or DodgeL or DodgeB)) return;
            // As the torso ducks behind the lock, the difference between
            // the two arm lengths can exceed the shoulder-to-wrist span.
            // Draw the clavicle back before that bend circle disappears.
            var amount=Ramp(.196f,.064f,Vector3.Distance(arm.position,target));
            if(amount<=0) return;
            var collar=arm.parent;
            var bone=arm.position-collar.position;
            var away=.112f*root.up-.132f*root.forward;
            var turn=Quaternion.FromToRotation(bone,bone+away);
            var lift=Quaternion.RotateTowards(Quaternion.identity,turn,34*amount);
            collar.rotation=lift*collar.rotation;
        }

        internal Vector3 StockBend(Vector3 axis,Vector3 pivot,float radius,Vector3 preferred,
            Vector3 target,Quaternion wrist)
        {
            if(watchFit!=serial && boundElbow!=serial || radius<.01f) return preferred;
            // Retain the bend through a flinch or a change of guard. The
            // palm fixes one end of the forearm, so move the free end only
            // along its anatomical circle. Never rotate the barrel here.
            var prior=Vector3.ProjectOnPlane(root.TransformPoint(elbowAt)-pivot,axis);
            bool follow=watchBend==serial-1 && prior.sqrMagnitude>.0004f;
            bool recoil=Id==24;
            float transfer=StockBlow;
            if(recoil && transfer>0)
            {
                // On a deflected butt the recovering trigger hand rolls
                // over the barrel. Start the elbow outboard before the
                // wrist comes back around. The other hand stays seated.
                var outside=Vector3.ProjectOnPlane(root.right+.29f*root.up,axis);
                float offer=Ramp(.994f,.794f,transfer)*Ramp(.001f,.085f,transfer);
                if(outside.sqrMagnitude>.016f)
                    preferred=Vector3.Slerp(preferred,outside.normalized,offer);
            }
            var reference=follow ? prior.normalized : preferred;
            var across=Vector3.Cross(axis,reference);
            var fingers=wrist*Vector3.up;
            var gun=GrippedGun;
            var near=gun.position-.10f*gun.forward-.018f*gun.up;
            var heel=gun.position-.236f*gun.forward-.055f*gun.up;
            var neckOfStock=gun.position-.065f*gun.forward-.012f*gun.up;
            var shirt=chest.position;
            var face=head.position;
            var bend=preferred;
            float best=float.MaxValue;
            float rate=transfer>0 ? 1320 : 830;
            if(recoil && transfer>0)
                rate=Mathf.Clamp(Mathf.Rad2Deg*4.63f/radius,1320,1760);
            float limit=follow ? Mathf.Min(180,dt*rate) : 180;
            int steps=follow ? 6 : 12;
            for(int i=-steps;i<=steps;i++)
            {
                float theta=i*(Mathf.Deg2Rad*limit/steps);
                var candidate=Mathf.Cos(theta)*reference+Mathf.Sin(theta)*across;
                var mid=pivot+candidate*radius;
                var fore=target-mid;
                float inv=1/Mathf.Max(.001f,fore.sqrMagnitude);
                float Gap(Vector3 point,float gap)
                {
                    float where=Vector3.Dot(point-mid,fore)*inv;
                    var closest=mid+fore*Mathf.Clamp(where,0,.83f);
                    return Mathf.Max(0,gap-Vector3.Distance(closest,point));
                }
                float flex=Vector3.Dot(fingers,fore)*Mathf.Sqrt(inv);
                float fold=Mathf.Max(0,.54f-flex);
                float cloth=Gap(shirt,.168f), cheek=Gap(face,.167f);
                float butt=Gap(heel,.072f), lockSide=Gap(near,.061f);
                float score=.28f*(1-Vector3.Dot(candidate,preferred))+.047f*(1-flex)
                    +2.4f*fold*fold+163*cloth*cloth+250*cheek*cheek+
                    355*butt*butt+412*lockSide*lockSide;
                if(recoil || boundElbow==serial)
                {
                    float stock=Gap(near,.071f), grip=Gap(neckOfStock,.055f);
                    score+=3680*stock*stock+2110*grip*grip;
                }
                if(follow) score+=.129f*(1-Vector3.Dot(candidate,reference));
                if(score>=best) continue;
                bend=candidate;
                best=score;
            }
            watchBend=serial;
            elbowAt=root.InverseTransformPoint(pivot+radius*bend);
            return bend;
        }
    }
}
