using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class VoyageMotion
    {
        int watchFit=-1;
        int watchBend=-2;
        int boundElbow=-1;
        Vector3 elbowAt;
        Vector3 priorReach,priorBend;
        int supportSample=-10;
        Vector3 supportElbow,supportAxis,supportPlane;
        int patrolSample=-10,patrolGrip=-10;
        bool patrolRaised;
        float patrolAge,patrolAlong;
        Vector3 patrolStart,patrolPoint;
        Quaternion patrolTurn,patrolBasis;
        Vector3 stockAllowance;
        Vector3 lockReturn;
        int lockSample=-1;
        float triggerRelease=-1;
        float triggerArc,triggerAge;
        Vector3 triggerPoint;
        Quaternion triggerTurn;
        int uprightSample=-10;
        float uprightAge,uprightDepth,uprightRoll,uprightGrip;
        int lowerSample=-10;
        float lowerAge;
        float guardLift;
        float watchPole;
        internal float SupportStop=>!Observer && reload<=0 && (watchFit==serial || contact.Fresh ||
            boundElbow==serial) && Id is 24 or 29 or 30 or 31 or FlinchL ? .163f : .145f;

        // A second cut can arrive while the first one is still pressed
        // against the barrel. Share the sudden turn with a short draw
        // through the bind. Every candidate still crosses its exact mark.
        void ShortGuard(Vector3 mark,Vector3 heel,Vector3 barrel,Vector3 prior,Quaternion before,
            ref Vector3 point,ref Quaternion turn)
        {
            if(Id is not (29 or 31 or FlinchL) || !model.Kit || action!=TaskAtSea.Block || !RifleGrip) return;
            var end=prior+before*barrel;
            var oldTip=point+turn*barrel;
            float tipStep=(oldTip-end).magnitude;
            float length=barrel.magnitude;
            if(length<.45f) return;
            float station=Vector3.Dot(mark-point,turn*barrel)/length;
            if(station<.11f || station>length*.89f) return;
            // Only lead the next cut while the previous bind is already
            // seated. Turn the barrel about that point, not the trigger.
            float here=Vector3.Dot(mark-prior,before*barrel)/(length*length);
            var across=Vector3.zero;
            float lead=0;
            bool held=(prior+before*barrel*Mathf.Clamp01(here)-mark).sqrMagnitude<.072f*.072f &&
                model.HomeDeck.CrossingChop(model,mark,out across,out lead);
            if(!held && (Id!=29 || tipStep<.325f || Quaternion.Angle(before,turn)<9)) return;
            var R=map["RightUpperArm"].position;
            var L=map["LeftUpperArm"].position;
            var trigger=GrippedGun.rotation*HandShape.Musket.wrist;
            var support=GrippedGun.rotation*HandShape.Support.wrist;
            float allowR=Mathf.Max(.423f,Vector3.Distance(R,point+turn*trigger));
            float allowL=Mathf.Max(.423f,Vector3.Distance(L,point+turn*support));
            var oldHeel=point+turn*heel;
            float inverse=1/(barrel-heel).sqrMagnitude;
            float Gap(Vector3 centre,Vector3 from,Vector3 span)
            {
                var to=centre-from;
                return (to-span*Mathf.Clamp01(Vector3.Dot(to,span)*inverse)).magnitude;
            }
            float travel=(point-prior).magnitude;
            float room=Mathf.Min(.24f,travel+.036f);
            float best=1.7f*travel*travel+.52f*tipStep*tipStep;
            var choose=turn;
            var take=point;
            var offer=before;
            if(held)
            {
                if(Vector3.Dot(turn*barrel,across)<0) across=-across;
                var into=Quaternion.FromToRotation(turn*barrel,across);
                float cap=Mathf.Min(8,dt*294)*Ramp(.107f,.022f,lead);
                offer=Quaternion.RotateTowards(Quaternion.identity,into,cap)*turn;
                room=Mathf.Min(.121f,travel+.048f);
                best=1;
            }
            for(int i=1;i<=9;i++)
            {
                float u=held ? (10-i)/9f : i/12f;
                var q=Quaternion.Slerp(turn,offer,u);
                var along=q*barrel/length;
                float closest=Vector3.Dot(mark-prior,along);
                float shift=.13f*(length-Vector3.Dot(before*barrel,along));
                float slide=held ? station : Mathf.Clamp(closest+shift,station-.054f,station+.054f);
                var hand=mark-along*slide;
                float step=Vector3.Distance(hand,prior);
                if(step>room || (hand-point).sqrMagnitude>.075f*.075f) continue;
                float tip=Vector3.Distance(hand+q*barrel,end);
                if(tip>tipStep+(held ? .052f : -.014f)) continue;
                float score=held ? 1-u : 1.7f*step*step+.52f*tip*tip+.39f*(hand-point).sqrMagnitude;
                if(score>=best || Vector3.Distance(R,hand+q*trigger)>allowR ||
                    Vector3.Distance(L,hand+q*support)>allowL) continue;
                var a=hand+q*heel;
                var edge=q*(barrel-heel);
                bool clear=true;
                foreach(var body in limits)
                {
                    float distance=Gap(body.centre,a,edge);
                    if(distance>=body.radius+.014f ||
                        distance>=Gap(body.centre,oldHeel,oldTip-oldHeel)-.002f) continue;
                    clear=false;
                    break;
                }
                if(!clear) continue;
                best=score;
                choose=q;
                take=hand;
                if(held) break;
            }
            point=take;
            turn=choose;
        }

        // At full extension, swinging the barrel across both outstretched
        // arms folds the wrists back over the sleeves. Keep the barrel on
        // the support side. WatchSteel still puts the heel on the hit.
        Quaternion CheckButtArc(Quaternion aim,Quaternion priorTurn,Quaternion turn,
            Vector3 anchor,Vector3 butt,Vector3 span)
        {
            var rear=Quaternion.Inverse(root.rotation)*(aim*Vector3.forward);
            float reach=Vector3.Dot(anchor-root.position,root.forward);
            bool leverage=Id==28 && StockBlow>.91f;
            if(rear.z>-.53f && !leverage) return aim;
            // With the firing hand a little higher on the fore-end,
            // let the far palm stay to the left of its own shoulder.
            float outside=leverage ? Mathf.Lerp(22,18,Ramp(1.04f,1.34f,reach)) :
                Mathf.Lerp(11,3.9f,Ramp(1.04f,1.22f,reach));
            float yaw=Mathf.Atan2(rear.x,-rear.z)*Mathf.Rad2Deg;
            float offer=Mathf.Clamp(yaw+outside,0,26)*Ramp(.82f,.95f,reach)*Ramp(-.50f,-.70f,rear.z);
            var inv=Quaternion.Inverse(turn);
            var heel=inv*butt;
            var edge=inv*span;
            var hand=HandShape.Blow.wrist;
            hand.z=HandShape.Musket.wrist.z+(leverage ? .261f : .199f);
            var shoulder=map["RightUpperArm"].position;
            float invLength=1/span.sqrMagnitude;
            var chosen=aim;
            float best=float.MaxValue;
            float Crowd(Quaternion q)
            {
                float value=0;
                var line=q*edge;
                foreach(var body in limits)
                {
                    var side=body.centre-anchor;
                    float along=Vector3.Dot(side,line)*invLength;
                    if(along<.1f) continue;
                    float space=(line*Mathf.Min(along,1)-side).magnitude;
                    float overlap=Mathf.Max(0,body.radius+.014f-space);
                    value+=8*overlap*overlap;
                }
                return value;
            }
            int tries=offer<.01f ? 0 : 8;
            for(int i=0;i<=tries;i++)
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
                score+=Crowd(q);
                if(score>=best) continue;
                chosen=q;
                best=score;
            }
            // The heel is already on the confirmed mark. A second pitch
            // correction here can whip the far hand across the shoulder
            // while the heel barely moves. Follow the prior bearing where
            // both arms and the sailors alongside leave room.
            if(Id is 31 or FlinchL || reach<.44f || StockBlow<.87f) return chosen;
            var settle=Quaternion.RotateTowards(priorTurn,chosen,dt*159);
            if(Quaternion.Angle(settle,chosen)<.2f) return chosen;
            var support=HandShape.Support.wrist;
            support.z=.510f;
            var other=map["LeftUpperArm"].position;
            var follow=chosen;
            best=float.MaxValue;
            for(int i=0;i<=5;i++)
            {
                var q=Quaternion.Slerp(settle,chosen,i*.2f);
                var wrist=anchor+q*(hand-heel);
                var far=anchor+q*(support-heel);
                float length=Vector3.Distance(far,other);
                float stretch=Mathf.Max(0,Vector3.Distance(wrist,shoulder)-.47f);
                float outsideArm=Mathf.Max(0,Mathf.Max(.119f-length,length-.446f));
                float change=Quaternion.Angle(priorTurn,q)*.00265f;
                float score=change*change+3*stretch*stretch+4*outsideArm*outsideArm;
                if(score>=best) continue;
                score+=Crowd(q);
                if(score>=best) continue;
                follow=q;
                best=score;
            }
            return follow;
        }

        // Before the ships are joined there is no live steel solver. A
        // sentry at the top of a flight still has to lower the musket from
        // port arms to a guard and carry it back into the march.
        internal bool PortArms(Transform rifle)
        {
            if(Observer || !model.Kit || !model.HomeDeck || model.HomeDeck.ActionAboard.Bridged ||
                reload>0 || contact.Fresh || draw<.91f || !root.parent ||
                action is not (TaskAtSea.Walk or TaskAtSea.Block) || Id is not (50 or 29))
                return false;
            // The body can still be in the V29 release when the hand
            // control has already gone back to its marching grip.
            bool raised=action==TaskAtSea.Walk;
            bool adjacent=patrolSample==serial-1 && previousSteel==rifle && steelAt==Time.frameCount-1;
            if(!adjacent) patrolAge=.243f;
            else if(raised!=patrolRaised)
            {
                // Start from the unseated position. The shoulder relief
                // is applied once to each side of this transition.
                patrolStart=patrolPoint;
                patrolTurn=patrolBasis;
                patrolAge=0;
            }
            patrolRaised=raised;
            patrolSample=serial;
            patrolAge+=dt;
            bool transit=patrolAge<.243f;
            if(transit)
            {
                float carry=Ramp(0,.243f,patrolAge);
                var place=root.position+root.rotation*patrolStart;
                var turn=root.rotation*patrolTurn;
                rifle.SetPositionAndRotation(Vector3.Lerp(place,rifle.position,carry),
                    Quaternion.Slerp(turn,rifle.rotation,carry));
            }
            var basis=Quaternion.Inverse(root.rotation);
            patrolPoint=basis*(rifle.position-root.position);
            patrolBasis=basis*rifle.rotation;
            // Once the gangway lands, the first live guard starts at
            // the same measured grip. RecordGrip captures the final fit.
            RememberSteel(rifle);
            return transit;
        }

        int braceFrame=-10,windFrame=-10;
        float braceStock,windSlide;
        internal float PortSupport(float along,Vector3 reach,Vector3 barrel,float span)
        {
            bool winding=windFrame==serial-1;
            if((action==TaskAtSea.Circle || winding && action==TaskAtSea.ButtStrike) &&
                !Observer && model.Kit && reload<=0 && draw>.91f && !contact.Fresh && along>.34f)
            {
                // A cross-body wind-up can trap the support elbow
                // above the wrist. Feed the wood through the palm
                // and carry that grip into the start of a butt strike.
                float crowd=Ramp(.325f,.15f,reach.magnitude);
                float ahead=Ramp(-.025f,.034f,Vector3.Dot(reach,barrel));
                float offer=Mathf.Clamp(.578f-along,0,.14f);
                float ease=Ramp(.23f,.025f,StockBlow);
                windSlide=Mathf.MoveTowards(winding ? windSlide : 0,offer*crowd*ahead*ease,dt*2.18f);
                if(action==TaskAtSea.Circle || windSlide>0) windFrame=serial;
                return along+Mathf.Min(offer,windSlide);
            }
            if(action==TaskAtSea.Recoil && !Observer && model.Kit &&
                reload<=0 && draw>.91f && !contact.Fresh && along>.34f)
            {
                // On a high return the fore-end can pass directly over
                // the supporting shoulder. Open that elbow by feeding
                // the hand toward the band before it folds onto itself.
                float crowd=Ramp(.257f,.048f,reach.magnitude);
                float ahead=Ramp(-.066f,.006f,Vector3.Dot(reach,barrel));
                return along+Mathf.Clamp(.541f-along,0,.125f)*crowd*ahead;
            }
            bool guard=(action==TaskAtSea.Block || action==TaskAtSea.Dodge && model.Contact.Defending &&
                model.Contact.Weight>0) && !Observer && model.Kit &&
                reload<=0 && draw>.91f && StockBlow<=0;
            if(patrolSample!=serial && !guard) return along;
            if(guard && !contact.Fresh && braceFrame==serial)
            {
                // A visible downswing gives the forward hand time to
                // shorten its purchase before the blade arrives.
                along=Mathf.Lerp(along,Mathf.Min(along,.331f),braceStock);
            }
            // Feed the timber through the support palm. Keep the moving
            // wrist inside the reach sphere even if the shoulder turns
            // across the barrel and the regular grip would snap inward.
            float place=along;
            if(patrolGrip==serial-1)
            {
                float start=guard ? Mathf.Max(patrolAlong,SupportStop) : patrolAlong;
                place=Mathf.MoveTowards(start,along,1.24f*dt);
                float k=Vector3.Dot(reach,barrel);
                float branch=Mathf.Sqrt(Mathf.Max(0,span*span-reach.sqrMagnitude+k*k));
                place=along+Mathf.Clamp(place-along,Mathf.Min(0,-k-branch),Mathf.Max(0,-k+branch));
            }
            // A cut that lands on the support palm should ride the
            // timber instead. Keep the hand behind it and above the lock.
            if(guard && model.Contact.Fresh && model.Contact.Defending)
            {
                float crossing=Vector3.Dot(model.Contact.Point-GrippedGun.position,barrel);
                if(model.Contact.Opponent || crossing>.345f && Mathf.Abs(crossing-place)<.082f)
                    place=Mathf.Min(place,Mathf.Max(crossing-.156f,Mathf.Max(SupportStop,place-.155f)));
            }
            patrolAlong=place;
            patrolGrip=serial;
            return patrolAlong;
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
                if(reload<=0 && (contact.Defending || Id is 24 or 26 or 27))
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
            bool uprightExit=uprightSample==serial-1 && reload<=0 && uprightAge<.285f && StockBlow<=0;
            if(!sight && !uprightExit && Id is not (15 or DodgeL or DodgeB or 24 or 26 or 27 or 28 or 29 or 31 or FlinchL or 50))
                return Vector3.zero;
            var right=root.right;
            var forward=root.forward;
            var barrel=rifle.forward;
            bool dip=Id is 15 or DodgeL or DodgeB;
            bool recoilGuard=Id is (31 or FlinchL) && !sight && StockBlow<=0 &&
                action is (TaskAtSea.Fence or TaskAtSea.Dodge or TaskAtSea.ButtStrike);
            float room=0;
            var ready=Ramp(.48f,.92f,Vector3.Dot(barrel,forward));
            var shift=Vector3.zero;
            float pole;
            if(!sight)
            {
                if(dip)
                {
                    // As the head passes under the musket, make room
                    // for the collar without changing the direction of
                    // the steel or letting the trigger palm leave it.
                    var gap=neck.position-rifle.position-.018f*rifle.up;
                    var offset=Vector3.ProjectOnPlane(gap,barrel);
                    float along=Vector3.Dot(gap,barrel);
                    float offer=Ramp(-.43f,-.29f,along)*Ramp(.84f,.56f,along);
                    var away=Quaternion.Inverse(root.rotation)*-offset+new Vector3(.045f,-.016f,.02f);
                    shift=away.normalized*(offer*Mathf.Clamp(.132f-offset.magnitude,0,.11f));
                    // A broadside guard in a low dodge can fold the
                    // sleeve around the heel. If the neck is already
                    // clear, lower the lock and bring the shoulder through.
                    var wrist=rifle.position+rifle.rotation*HandShape.Musket.wrist;
                    float crossing=Ramp(.68f,.95f,-Vector3.Dot(barrel,right));
                    float level=Ramp(.49f,.225f,Mathf.Abs(Vector3.Dot(barrel,root.up)));
                    float extended=Ramp(.219f,.298f,Vector3.Dot(wrist-shoulder,forward));
                    room=crossing*level*extended*Ramp(.143f,.184f,offset.magnitude);
                    shift+=new Vector3(.045f,-.055f,-.026f)*room;
                }
                else if(recoilGuard)
                {
                    // A flinch draws the torso sharply back while the low
                    // guard stays out in front. Keep both palms seated and
                    // gather the lock toward the belt with the shoulders.
                    var wrist=rifle.position+rifle.rotation*HandShape.Musket.wrist;
                    float across=Ramp(.43f,.69f,-Vector3.Dot(barrel,right));
                    float extend=Ramp(.219f,.309f,Vector3.Dot(wrist-shoulder,forward));
                    float clear=Vector3.ProjectOnPlane(chest.position-rifle.position,barrel).magnitude;
                    float roomToDraw=Ramp(.196f,.308f,clear);
                    shift=new Vector3(.038f,.012f,-.108f)*(across*extend*roomToDraw);
                }
                else if(Id==29)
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
            if(uprightExit)
            {
                // When a guard rushes during loading, the stock still
                // stands on end. Keep the blade beyond the cheek as the
                // butt comes off the boards and the support slides down.
                uprightAge+=dt;
                uprightSample=serial;
                float back=uprightDepth-Vector3.Dot(rifle.position-root.position,forward);
                shift.z=Mathf.Max(shift.z,Mathf.Clamp(back,0,.137f)*Ramp(.185f,.038f,uprightAge));
            }
            // Turning away while the gun is still at the cheek can take
            // the lock behind the shoulder. Bring it round the outside
            // of the coat as the watch lowers it into a moving guard.
            bool lowering=Id==51 && action==TaskAtSea.Walk && reload<=0 && shot>.052f;
            if(lowering) lowerAge=0;
            else if(lowerSample==serial-1 && (Id is 50 or 29) && lowerAge<.20f)
            {
                lowerAge+=dt;
                lowering=true;
            }
            if(lowering)
            {
                float ahead=Vector3.Dot(rifle.position-shoulder,forward);
                float tucked=Ramp(.186f,-.047f,ahead)*Ramp(.20f,.05f,lowerAge);
                shift+=new Vector3(.112f,-.009f,.124f)*tucked;
                lowerSample=serial;
            }
            guardLift=watchFit==serial-1 && (dip || Id==29)
                ? Mathf.MoveTowards(guardLift,room,dt*17) : room;
            if(watchFit==serial-1 && reload<=0)
            {
                bool gather=recoilGuard || Id is (28 or 31 or FlinchL) && stockAllowance.z<0;
                stockAllowance=sight || uprightExit || lowering || dip || gather || Id is 24 or 29 ?
                    Vector3.MoveTowards(stockAllowance,shift,dt*(dip || gather ? 2.56f : 1.66f)) : Vector3.zero;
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
            if(watchFit!=serial) return;
            bool gather=Id is (24 or 29) && !contact.Fresh && StockBlow<=0;
            if(!gather && guardLift<=0 && Id is not (15 or DodgeL or DodgeB)) return;
            // As the torso ducks behind the lock, the difference between
            // the two arm lengths can exceed the shoulder-to-wrist span.
            // Draw the clavicle back before that bend circle disappears.
            float span=Vector3.Distance(arm.position,target);
            var amount=gather ? Ramp(.182f,.055f,span) : Ramp(.196f,.064f,span);
            if(amount<=0 && guardLift<=0) return;
            var collar=arm.parent;
            var bone=arm.position-collar.position;
            // A returning guard can cross the collar from above or
            // below. Retract it straight back in that narrow interval
            // so the elbow stays on one side of the moving grip.
            var away=amount<=0 ? root.rotation*new Vector3(-.02f,.07f,.114f) :
                gather ? root.rotation*new Vector3(-.026f,-.031f,-.156f) :
                .112f*root.up-.132f*root.forward;
            var turn=Quaternion.FromToRotation(bone,bone+away);
            var lift=Quaternion.RotateTowards(Quaternion.identity,turn,amount>0 ? 34*amount : 33*guardLift);
            collar.rotation=lift*collar.rotation;
        }

        // At a second bind the barrel can swap sides of the arm inside
        // one frame. The usual elbow guide then follows the old side
        // through the wood. Search the free bend circle, keeping the
        // shoulders, palms and both weapon contacts untouched.
        Vector3 ClearForearm(Vector3 axis,Vector3 pivot,float radius,Vector3 pole,
            Vector3 target,Quaternion wrist,bool right)
        {
            if(!contact.Fresh || !contact.Defending || action!=TaskAtSea.Block ||
                Id is not (29 or 31 or FlinchL) || radius<.027f || !RifleGrip) return pole;
            var gun=GrippedGun;
            var origin=gun.position;
            var forward=gun.forward;
            var up=gun.up;
            var shoulder=map[right ? "RightUpperArm" : "LeftUpperArm"].position;
            // The trigger cuff passes above the comb. The left sleeve
            // stays on the longer, narrower fore-end.
            var comb=origin+.005f*gun.right+.042f*up-.097f*forward;
            var cross=Vector3.Cross(axis,pole);
            var palm=wrist*Vector3.up;
            float Gap(Vector3 p)
            {
                var from=p-origin;
                float z=Vector3.Dot(from,forward);
                // The comb falls away from the axis behind the lock.
                float y=Mathf.Lerp(-.047f,.022f,Mathf.InverseLerp(-.24f,0,z));
                return (from-forward*Mathf.Clamp(z,-.322f,1)-up*y).magnitude;
            }
            float cost=float.MaxValue;
            var choice=pole;
            int steps=right ? 18 : 30;
            for(int i=0;i<=steps;i++)
            {
                int step=(i+1)/2*(i%2==0 ? 1 : -1);
                float a=step*(5*Mathf.Deg2Rad);
                var dir=Mathf.Cos(a)*pole+Mathf.Sin(a)*cross;
                var elbow=pivot+dir*radius;
                var arm=target-elbow;
                float d=Mathf.Min(Gap(elbow),Gap(Vector3.Lerp(shoulder,elbow,.68f)));
                d=Mathf.Min(d,Mathf.Min(Gap(elbow+.39f*arm),Gap(elbow+.58f*arm)));
                float through=Mathf.Max(0,.089f-d);
                var sleeve=elbow+.74f*arm;
                float gap=Gap(sleeve);
                if(right) gap=Mathf.Min(gap,Vector3.Distance(sleeve,comb));
                float cuff=Mathf.Max(0,.070f-gap);
                if(i==0 && through<.002f && cuff<.002f) return pole;
                float inv=1/Mathf.Max(.001f,arm.sqrMagnitude);
                float Crowding(Vector3 point,float margin)
                {
                    var v=point-elbow;
                    var near=arm*Mathf.Clamp(Vector3.Dot(v,arm)*inv,0,.77f);
                    return Mathf.Max(0,margin-(v-near).magnitude);
                }
                float shirt=Crowding(chest.position,.167f);
                float face=Crowding(head.position,.159f);
                float bend=Mathf.Max(0,(Vector3.Angle(palm,arm)-56)/43);
                float penalty=900*through*through+630*cuff*cuff+280*shirt*shirt+285*face*face+
                    .15f*(1-Mathf.Cos(a))+.32f*bend*bend;
                if(penalty>=cost) continue;
                choice=dir;
                cost=penalty;
            }
            return choice;
        }

        // A close parry can point the whole left arm along its natural
        // elbow guide. Projecting that guide anew then flips the sleeve
        // from one side of the barrel to the other. Follow the previous
        // elbow about the current arm axis, keeping the fore-end fixed.
        internal Vector3 SupportBend(Vector3 axis,Vector3 pivot,float radius,Vector3 preferred,
            Vector3 target,Quaternion wrist)
        {
            if(Observer || !model.Kit || draw<.91f || reload>0 || radius<.01f ||
                patrolSample!=serial && Id is not (15 or DodgeL or DodgeB or 24 or 26 or 27 or 28 or 29 or 30 or 31 or FlinchL))
                return preferred;
            bool follow=supportSample==serial-1;
            var prior=preferred;
            if(follow)
            {
                var old=Vector3.ProjectOnPlane(root.TransformPoint(supportElbow)-pivot,axis);
                var carry=Quaternion.FromToRotation(root.rotation*supportAxis,axis);
                var plane=carry*(root.rotation*supportPlane);
                prior=(.86f*old.normalized+.14f*plane).normalized;
            }
            var cross=Vector3.Cross(axis,prior);
            var fingers=wrist*Vector3.up;
            var natural=root.rotation*new Vector3(-1,-.88f,-.48f).normalized;
            float guide=.35f-.29f*Ramp(.74f,.98f,Mathf.Abs(Vector3.Dot(natural,axis)));
            var rifle=GrippedGun;
            var timber=rifle.position+.022f*rifle.up;
            var forward=rifle.forward;
            float Wood(Vector3 point,float margin)
            {
                var away=point-timber;
                float along=Mathf.Clamp(Vector3.Dot(away,forward),-.24f,.93f);
                return Mathf.Max(0,margin-(away-along*forward).magnitude);
            }
            var shirt=map["Chest"].position;
            var collar=chest.position;
            var face=head.position;
            float rate=Mathf.Clamp(Mathf.Rad2Deg*3.95f/radius,620,1530);
            float turn=follow ? Mathf.Min(180,dt*rate) : 180;
            int steps=follow ? 6 : 12;
            float best=float.MaxValue;
            var bend=preferred;
            for(int i=-steps;i<=steps;i++)
            {
                float angle=i*(Mathf.Deg2Rad*turn/steps);
                var candidate=Mathf.Cos(angle)*prior+Mathf.Sin(angle)*cross;
                var elbow=pivot+candidate*radius;
                var fore=target-elbow;
                float inv=1/Mathf.Max(.001f,fore.sqrMagnitude);
                float Gap(Vector3 point,float margin)
                {
                    float u=Mathf.Clamp(Vector3.Dot(point-elbow,fore)*inv,0,.83f);
                    return Mathf.Max(0,margin-Vector3.Distance(elbow+fore*u,point));
                }
                float flex=Vector3.Dot(fingers,fore)*Mathf.Sqrt(inv);
                float fold=Mathf.Max(0,.51f-flex);
                float seam=Mathf.Max(Gap(shirt,.181f),Gap(collar,.171f));
                float cheek=Gap(face,.18f);
                float sleeve=Wood(elbow,.102f),cuff=Wood(elbow+.52f*fore,.075f);
                float score=guide*(1-Vector3.Dot(candidate,preferred))+.105f*(1-flex)+
                    3.75f*fold*fold+410*seam*seam+184*cheek*cheek+380*sleeve*sleeve+720*cuff*cuff;
                if(follow) score+=.19f*(1-Vector3.Dot(candidate,prior));
                if(score>=best) continue;
                bend=candidate;
                best=score;
            }
            bend=ClearForearm(axis,pivot,radius,bend,target,wrist,false);
            supportSample=serial;
            supportElbow=root.InverseTransformPoint(pivot+radius*bend);
            var invRoot=Quaternion.Inverse(root.rotation);
            supportAxis=invRoot*axis;
            supportPlane=invRoot*bend;
            return bend;
        }

        internal Vector3 StockBend(Vector3 axis,Vector3 pivot,float radius,Vector3 preferred,
            Vector3 target,Quaternion wrist)
        {
            // The firing hand is already seated while the guard lifts
            // the lock from the belt. Guide its elbow from the first
            // moving frame, before the stock is high enough for the cheek.
            bool drawing=!Observer && model.Kit && draw<.91f && reload<=0 &&
                Id is (50 or 51) && action==TaskAtSea.Aim;
            if(watchFit!=serial && boundElbow!=serial && !drawing || radius<.01f) return preferred;
            // Retain the bend through a flinch or a change of guard. The
            // palm fixes one end of the forearm, so move the free end only
            // along its anatomical circle. Never rotate the barrel here.
            var prior=Vector3.ProjectOnPlane(root.TransformPoint(elbowAt)-pivot,axis);
            bool follow=watchBend==serial-1 && prior.sqrMagnitude>.0004f;
            bool recoil=Id==24 || Id==28 && Progress>.5f;
            float transfer=StockBlow;
            float pass=0;
            if(recoil && transfer>0)
            {
                // On a deflected butt the recovering trigger hand rolls
                // over the barrel. Start the elbow outboard before the
                // wrist comes back around. The other hand stays seated.
                var outside=Vector3.ProjectOnPlane(root.right+.29f*root.up,axis);
                float offer=Ramp(.994f,.794f,transfer)*Ramp(.001f,.085f,transfer);
                if(outside.sqrMagnitude>.016f)
                {
                    preferred=Vector3.Slerp(preferred,outside.normalized,offer);
                    pass=offer;
                }
                if(follow)
                {
                    // Here the wrist can cross the entire width of the
                    // coat. Carry the bend with the moving reach axis or
                    // the old elbow point lands on the opposite side.
                    var move=Quaternion.FromToRotation(root.rotation*priorReach,axis);
                    var carried=move*(root.rotation*priorBend);
                    float take=Ramp(.994f,.81f,transfer)*Ramp(.009f,.205f,transfer);
                    prior=Vector3.Slerp(prior.normalized,carried,take);
                }
            }
            bool round=lowerSample==serial || uprightSample==serial && reload<=0;
            if(round && transfer<=0)
            {
                // While the hand is free the stock turns through the
                // shoulder line. Carry the last elbow direction across
                // the moving plane before it can fold into the breast.
                var rest=root.rotation*new Vector3(1,-.88f,-.48f);
                var outboard=Vector3.ProjectOnPlane(rest,axis);
                if(outboard.sqrMagnitude>.01f)
                    preferred=Vector3.Lerp(preferred,outboard.normalized,.84f).normalized;
                if(follow)
                {
                    var carry=Vector3.ProjectOnPlane(root.rotation*priorBend,axis);
                    if(carry.sqrMagnitude>.01f)
                        prior=Vector3.Lerp(prior.normalized,carry.normalized,.81f);
                }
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
                rate=Mathf.Clamp(Mathf.Rad2Deg*5.1f/radius,1320,1760);
            if(round) rate=Mathf.Clamp(Mathf.Rad2Deg*4.2f/radius,720,2100);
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
                if(round || recoil || boundElbow==serial ||
                    Id is 15 or DodgeL or DodgeB or 26 or 27 or 29 or 31 or FlinchL or 50 or 51 or 52)
                {
                    bool gathered=Id==24 && stockAllowance.sqrMagnitude>.0064f;
                    float stock=Gap(near,gathered ? .059f : .071f);
                    float grip=Gap(neckOfStock,gathered ? .043f : .055f);
                    score+=3680*stock*stock+2110*grip*grip;
                }
                if(pass>0) score+=.415f*pass*(1-Vector3.Dot(candidate,preferred));
                if(follow) score+=.129f*(1-Vector3.Dot(candidate,reference));
                if(score>=best) continue;
                bend=candidate;
                best=score;
            }
            bend=ClearForearm(axis,pivot,radius,bend,target,wrist,true);
            watchBend=serial;
            elbowAt=root.InverseTransformPoint(pivot+radius*bend);
            priorReach=Quaternion.Inverse(root.rotation)*axis;
            priorBend=Quaternion.Inverse(root.rotation)*bend;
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
            uprightSample=-10;
            if(!Observer && reload>.352f && reload<.924f)
            {
                var gun=GrippedGun;
                if(Vector3.Dot(gun.forward,root.up)>.59f)
                {
                    uprightSample=serial;
                    uprightAge=0;
                    uprightDepth=Vector3.Dot(gun.position-root.position,root.forward);
                    var clasp=Quaternion.Inverse(gun.rotation)*(map["LeftHand"].position-gun.position);
                    uprightGrip=clasp.z;
                    clasp.z=0;
                    var first=HandShape.Support.wrist;
                    first.z=0;
                    var pin=Vector3.up*.024f;
                    uprightRoll=Vector3.SignedAngle(first-pin,clasp-pin,Vector3.forward);
                    // Turn out round the far side of the band. The shorter
                    // inward roll traps the support sleeve against the stock.
                    if(uprightRoll>90) uprightRoll-=360;
                    triggerAge=reload;
                }
            }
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

        // A rush can cancel a reload with the working hand still above
        // the lock. Keep the sleeve's roll continuous as the grip changes.
        internal bool CarrySleeve=>!Observer && model.Kit && reload<=0 &&
            (uprightSample==serial || Id is 15 or DodgeL or DodgeB or 26 or 27 or 28 or 29 or 31 or FlinchL);

        internal float FreeTrigger
        {
            get
            {
                if(reload>0 || contact.Fresh) return 0;
                if(uprightSample==serial)
                    return Ramp(.056f,.106f,uprightAge)*Ramp(.262f,.192f,uprightAge);
                // During a flinch the trigger hand is clear of the stock
                // as it circles back from the fore-end. Let that wrist
                // follow the forearm until the fingers touch the lock.
                if(Observer || !model.Kit || action!=TaskAtSea.ButtStrike ||
                    Id is not (31 or FlinchL) || age<=DeckSession.ContactTime(action)) return 0;
                float slide=StockBlow;
                return Ramp(.094f,.272f,slide)*Ramp(.762f,.558f,slide);
            }
        }

        int returningPalm=-10;
        // Follow the stock from the current grip, after any shoulder
        // adjustment and before either collar has been solved.
        internal void ReceiveStock(Transform gun,ref Vector3 trigger,ref HandHold right,
            ref Vector3 support,ref HandHold left)
        {
            if(Observer || reload>0 || !model.Kit || !root.parent || right.shape!=HandShape.Musket)
                return;
            if(action==TaskAtSea.ButtStrike && !contact.Fresh && age>DeckSession.ContactTime(action))
            {
                // A withdrawn shoulder can pull the returning sleeve
                // over the lock. Lift the free wrist until the elbow
                // has passed, including the first frame out of flinch.
                if(Id is 31 or FlinchL) returningPalm=serial;
                if(returningPalm>=serial-1)
                {
                    float pass=StockBlow;
                    trigger+=gun.up*(.053f*Ramp(.056f,.18f,pass)*Ramp(.395f,.22f,pass));
                    trigger+=gun.right*(.005f*Ramp(.012f,.078f,pass)*Ramp(.182f,.102f,pass));
                }
            }
            if(action==TaskAtSea.ButtStrike && (Id is 31 or FlinchL) && !(contact.Fresh && contact.Defending))
            {
                // An impact can take the shoulder back while the heel is
                // already committed. Take a longer grip along the timber,
                // keeping the heel and both ends of the barrel in place.
                var lever=gun.forward;
                float depth=Vector3.Dot(gun.position-.32f*lever-root.position,root.forward);
                float offer=Ramp(.58f,.965f,depth)*Ramp(.56f,.945f,StockBlow);
                // A low hit beyond the shoulder's normal reach needs
                // both hands farther along the fore-end, still in order.
                float span=Vector3.Distance(map["RightUpperArm"].position,trigger+lever*(.205f*offer));
                float reserve=.107f*offer*Ramp(1.135f,1.264f,depth)*Ramp(.404f,.489f,span);
                support+=lever*reserve;
                float room=Mathf.Max(0,Vector3.Dot(support-trigger,lever)-.13f);
                trigger+=lever*Mathf.Min(room,.205f*offer+reserve);
                return;
            }
            if(Id==28 && StockBlow>.88f && !(contact.Fresh && contact.Defending))
            {
                float length=Vector3.Distance(map["RightUpperArm"].position,trigger);
                float move=.085f*Ramp(.35f,.448f,length)*Ramp(.88f,.988f,StockBlow);
                float room=Mathf.Max(0,Vector3.Dot(support-trigger,gun.forward)-.13f);
                trigger+=gun.forward*Mathf.Min(room,move);
                return;
            }
            if(contact.Fresh) return;
            if((Id==24 || Id==28 && Progress>.5f) && StockBlow>0)
            {
                // While ungripped, the palm passes in front of the cheek
                // on its way over the lock. Neither seated grip moves.
                float release=StockBlow;
                float space=Mathf.Clamp(.198f-Vector3.Dot(trigger-head.position,root.forward),0,.139f);
                var across=root.forward;
                across+=gun.up*Mathf.Max(0,.15f-Vector3.Dot(across,gun.up));
                trigger+=across*(space*Ramp(.893f,.797f,release)*Ramp(.355f,.68f,release));
                return;
            }
            if(uprightSample!=serial || left.shape!=HandShape.Support)
                return;
            // Keep the supporting palm wrapped as it rolls down from the
            // raised band. A straight line here cuts through the timber.
            float t=uprightAge;
            float loose=Ramp(.243f,.03f,t);
            // With a reversed grip, wait for the muzzle to come down
            // before rolling the thumb back under the fore-end.
            float lag=Ramp(-170,-202,uprightRoll)*Ramp(.086f,.154f,t)*Ramp(.26f,.213f,t);
            if(loose>0 || lag>0)
            {
                var grip=HandShape.Support;
                var spin=Quaternion.AngleAxis(uprightRoll*loose-49*lag,Vector3.forward);
                var pin=Vector3.up*.024f;
                var clasp=pin+spin*(grip.wrist-pin);
                clasp.z=Mathf.Lerp(uprightGrip,Vector3.Dot(support-gun.position,gun.forward),Ramp(0,.17f,t));
                support=gun.position+gun.rotation*clasp;
                left.turn=gun.rotation*spin*grip.turn;
                left.foreBrace=uprightRoll<-180 ? Ramp(.243f,.185f,t) : Ramp(.17f,.02f,t);
            }
            // The working hand clears the barrel before coming down the
            // right side. Close the trigger only on the last short arc.
            float take=Ramp(0,.205f,t);
            float open=Ramp(.278f,.205f,t);
            if(open<=0) return;
            var start=root.position+root.parent.rotation*chargePosition;
            var first=HandShape.Musket;
            var seat=gun.position+gun.rotation*(first.wrist+new Vector3(.066f,.004f,-.004f)*open);
            var wrist=Quaternion.Slerp(first.turn,Quaternion.Euler(0,-4,-4)*first.turn,open);
            var fan=root.rotation*new Vector3(.184f,.025f,.045f);
            trigger=Vector3.Lerp(start,seat,take)+fan*(4*take*(1-take));
            trigger+=gun.rotation*new Vector3(.062f,.004f,0)*FreeTrigger;
            right.turn=Quaternion.Slerp(root.parent.rotation*chargeTurn,gun.rotation*wrist,take);
            right.pull=0;
            right.load=Ramp(.115f,.015f,t);
            right.open=.81f*Ramp(0,.039f,t);
            right.packet=triggerAge<.488f ? 1 : 0;
            right.rod=1-right.packet;
            right.blow=.246f*open;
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
