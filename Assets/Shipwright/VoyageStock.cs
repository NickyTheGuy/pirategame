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
        Vector3 lockReturn;
        int lockSample=-1;
        float triggerRelease=-1;
        float triggerArc,triggerAge;
        Vector3 triggerPoint;
        Quaternion triggerTurn;
        float watchPole;
        internal float SupportStop=>watchFit==serial && Id is 24 or 29 or 30 or 31 or FlinchL ? .163f : .145f;

        // At full extension, swinging the barrel across both outstretched
        // arms folds the wrists back over the sleeves. Keep the barrel on
        // the support side. WatchSteel still puts the heel on the hit.
        Quaternion CheckButtArc(Quaternion aim,Quaternion priorTurn,Quaternion turn,
            Vector3 anchor,Vector3 butt,Vector3 span)
        {
            var rear=Quaternion.Inverse(root.rotation)*(aim*Vector3.forward);
            if(rear.z>-.53f) return aim;
            float reach=Vector3.Dot(anchor-root.position,root.forward);
            float outside=Mathf.Lerp(11,3.9f,Ramp(1.04f,1.22f,reach));
            float yaw=Mathf.Atan2(rear.x,-rear.z)*Mathf.Rad2Deg;
            float offer=Mathf.Clamp(yaw+outside,0,26)*Ramp(.82f,.95f,reach);
            if(offer<.01f) return aim;
            var inv=Quaternion.Inverse(turn);
            var heel=inv*butt;
            var edge=inv*span;
            var hand=HandShape.Blow.wrist;
            hand.z=HandShape.Musket.wrist.z+.199f;
            var shoulder=map["RightUpperArm"].position;
            float invLength=1/span.sqrMagnitude;
            var chosen=aim;
            float best=float.MaxValue;
            for(int i=0;i<=8;i++)
            {
                float angle=offer*i/8;
                var q=Quaternion.AngleAxis(angle,root.up)*aim;
                var wrist=anchor+q*(hand-heel);
                float extra=Mathf.Max(0,(wrist-shoulder).magnitude-.475f);
                float fold=(offer-angle)*.0035f;
                float motion=Quaternion.Angle(priorTurn,q)*.00135f;
                float score=fold*fold+motion*motion+extra*extra;
                if(score>=best) continue;
                // Only the heel makes contact. Keep the rest of the stock
                // and the steel point clear of the surrounding sailors.
                var line=q*edge;
                foreach(var body in limits)
                {
                    var side=body.centre-anchor;
                    float along=Vector3.Dot(side,line)*invLength;
                    if(along<.1f) continue;
                    float space=(line*Mathf.Min(along,1)-side).magnitude;
                    float overlap=Mathf.Max(0,body.radius+.014f-space);
                    score+=8*overlap*overlap;
                }
                if(score>=best) continue;
                chosen=q;
                best=score;
            }
            return chosen;
        }

        // The fitted watch coat is thicker than the original gunner's sleeve.
        // Measure the actual weapon after the guard turn, before the supporting
        // hand slides along the fore-end. Keep the barrel parallel to its aim.
        internal Vector3 SetWatchStock(Transform rifle,Vector3 shoulder)
        {
            if(watchFit==serial || lockSample==serial || Observer || !model.Kit || draw<.91f)
                return Vector3.zero;
            if(contact.Fresh || contact.Defending && contact.Pressure>0)
            {
                // The bind determines the gun and both wrists. Only the
                // trigger elbow can yield around that fixed reach line.
                if(!contact.Fresh && contact.Defending && reload<=0)
                    boundElbow=serial;
                return Vector3.zero;
            }
            if(Id==54 && reload>.973f)
            {
                // After closing the jaws a flinch may have put the head
                // over the returning stock. Start making room for the cheek
                // before aim takes over, after both tool contacts have ended.
                float outboard=Mathf.Max(Vector3.Dot(head.position-rifle.position,root.right)+.138f,
                    Vector3.Dot(neck.position-rifle.position,root.right)+.129f);
                float follow=Ramp(.973f,.994f,reload)*Ramp(.48f,.92f,Vector3.Dot(rifle.forward,root.forward));
                lockReturn=root.right*(Mathf.Clamp(outboard,0,.105f)*follow);
                lockSample=serial;
                return lockReturn;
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
                else if(Id==24 && contact.Weight<=0)
                {
                    // On the return the lock can be driven behind the
                    // trigger shoulder. Ease it across and ahead with both
                    // palms once the bind has released, before the wrist
                    // folds back against its own forearm.
                    var offset=rifle.position-shoulder;
                    float outside=Ramp(.034f,.137f,Vector3.Dot(offset,right));
                    float close=Ramp(.157f,.022f,Vector3.Dot(offset,forward));
                    float across=Ramp(.086f,.482f,Vector3.Dot(barrel,forward));
                    float settle=Ramp(.937f,.634f,Progress);
                    shift=new Vector3(-.109f,-.024f,.126f)*(outside*close*across*settle);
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
                stockAllowance=sight || Id is 24 or 29 ?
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
            bool recoil=Id==24 || Id==28 && Progress>.5f;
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
                if(recoil || boundElbow==serial || Id is 29 or 50)
                {
                    bool gathered=Id==24 && stockAllowance.sqrMagnitude>.0064f;
                    float stock=Gap(near,gathered ? .059f : .071f);
                    float grip=Gap(neckOfStock,gathered ? .043f : .055f);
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

        // The incoming wrist will receive the shoulder fit after the
        // transfer. Store its departure before that same offset is applied.
        Vector3 ChargeOrigin(Vector3 hand)
        {
            // FirearmView.SeatLock is back on the trigger path for the
            // last .015 of the release clock. Record where that hand
            // actually left the path before the aim order takes over.
            float phase=(1-reload)*.059f/.037f;
            triggerRelease=lockSample==serial && phase<=.015f ? Ramp(0,.015f,phase) : -1;
            triggerArc=0;
            if(!Observer && reload<.036f)
            {
                // A rush can interrupt the first release, before the
                // hand has touched the jaws. Retrace that short arc in
                // the gun's own frame while it turns into the guard.
                triggerAge=reload;
                triggerRelease=Ramp(0,.015f,reload);
                triggerArc=Ramp(.015f,.036f,reload);
                var gun=GrippedGun;
                var inv=Quaternion.Inverse(gun.rotation);
                triggerPoint=inv*(hand-gun.position);
                triggerTurn=inv*map["RightHand"].rotation;
            }
            return hand-root.position-(lockSample==serial ? lockReturn : Vector3.zero);
        }

        bool SeatTrigger(ref Vector3 wrist,ref HandHold hold)
        {
            // At either end of a reload the trigger fingers can follow
            // their contact path. A tool in hand needs the full transfer.
            if(triggerRelease<0 || Observer || hold.shape!=HandShape.Musket || StockBlow>0) return false;
            float back=.085f*triggerArc;
            float open=triggerRelease*Ramp(back+.073f,back,takingStock);
            if(open>0)
            {
                var gun=GrippedGun;
                var grip=HandShape.Musket;
                var point=grip.wrist+new Vector3(.066f,.004f,-.004f)*open;
                var turn=Quaternion.Slerp(grip.turn,Quaternion.Euler(0,-4,-4)*grip.turn,open);
                float away=0;
                if(takingStock<back)
                {
                    float blend=Ramp(back,0,takingStock);
                    point=Vector3.Lerp(point,triggerPoint,blend);
                    turn=Quaternion.Slerp(turn,triggerTurn,blend);
                    away=triggerArc*blend;
                    hold.open=.74f;
                    hold.load=away*Ramp(.009f,.059f,triggerAge);
                }
                wrist=gun.position+gun.rotation*point;
                hold.turn=gun.rotation*turn;
                hold.blow=.246f*open*(1-away);
                hold.pull=0;
            }
            return true;
        }
    }
}
