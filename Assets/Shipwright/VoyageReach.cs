using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        internal Transform ButtHeel=>stockEnd;
        internal Transform ButtPoint=>edgeTip;
        int heelFrame=-10;
        float heelAge;
        Vector3 heelLead;

        // Wind the butt into the measured line of the committed attack.
        // The eventual impact may be off-axis. Only the authority can
        // author that correction, and a miss continues along this line.
        void PresentButt(float t,float distance)
        {
            float hit=DeckSession.ContactTime(TaskAtSea.ButtStrike);
            float reach=Ease(t,hit-.206f,hit-.052f)-Ease(t,hit+.03f,hit+.237f);
            if(reach<=0) return;
            FindEdge();
            if(!stockEnd) return;
            var point=Root.position+Root.up*1.25f+Root.forward*Mathf.Clamp(distance-.21f,.48f,1.08f);
            // The opponent can still be moving across the line of attack.
            // Follow the visible shoulder or guard during the wind-up,
            // keeping the existing target-free strike if the lane empties.
            float follow=Ease(t,hit-.227f,hit-.055f)*(1-Ease(t,hit+.021f,hit+.182f));
            var aim=Vector3.zero;
            if(Contact.Fresh && !Contact.Defending)
                aim=Contact.Point-point;
            else if(t<=hit && HomeDeck && HomeDeck.FindApproach(this,TaskAtSea.ButtStrike,out var mark))
                aim=mark-point;
            var local=Quaternion.Inverse(Root.rotation)*Vector3.ClampMagnitude(aim,.458f);
            if(heelFrame==Time.frameCount-1 && t>=heelAge && t-heelAge<.07f)
                local=Vector3.MoveTowards(heelLead,local,2.84f*(t-heelAge));
            heelLead=local;
            heelFrame=Time.frameCount;
            heelAge=t;
            point+=Root.rotation*local*follow;
            var heel=stockEnd.position-stock.position;
            var angle=Quaternion.FromToRotation(heel,point-stock.position);
            var turn=Quaternion.RotateTowards(Quaternion.identity,angle,39*reach);
            var delta=point-(stock.position+turn*heel);
            float room=.212f+Mathf.Min(.229f,local.magnitude)*follow;
            stock.SetPositionAndRotation(stock.position+Vector3.ClampMagnitude(delta,room)*reach,turn*stock.rotation);
        }
    }

    internal sealed partial class JackalRig
    {
        // Both constraints are in the same space as the final animated
        // shoulders. Keep the hand targets on the physical prop.
        int heelSettleAt=-5;
        float heelSettle;

        // If a flinch withdraws the shoulder during an unguarded heel
        // strike, turn the whole gun around the actual point of contact.
        // The two palms stay fixed on the wood. Ease the correction out
        // over the release so the returning tip cannot flick backwards.
        void EaseHeel(Transform rifle)
        {
            if(!rifle || !sleeves[0].active || !Motion.InterruptedButt) return;
            var right=sleeves[0];
            var left=sleeves[1];
            var heel=Motion.ButtAnchor;
            var toHand=right.target-heel;
            var toArm=right.upper.position-heel;
            float span=right.Span-.0065f;
            float product=toHand.magnitude*toArm.magnitude;
            if(product<.001f || span<=0) return;
            float cosine=(toHand.sqrMagnitude+toArm.sqrMagnitude-span*span)/(2*product);
            float allowance=Mathf.Acos(Mathf.Clamp(cosine,-1,1))*Mathf.Rad2Deg;
            float angle=Vector3.Angle(toHand,toArm)-allowance;
            if(heelSettleAt==Time.frameCount-1)
                angle=Mathf.Max(angle,heelSettle-120*Time.deltaTime);
            if(angle<.01f) return;
            var axis=Vector3.Cross(toHand,toArm);
            if(axis.sqrMagnitude<.000001f) return;
            angle=Mathf.Min(angle,9);
            var turn=Quaternion.AngleAxis(angle,axis);
            var support=heel+turn*(left.target-heel);
            if(Vector3.Distance(support,left.upper.position)>left.Span-.0065f ||
                !Motion.ClearHeel(heel,turn)) return;
            rifle.SetPositionAndRotation(heel+turn*(rifle.position-heel),turn*rifle.rotation);
            foreach(var arm in sleeves)
            {
                arm.target=heel+turn*(arm.target-heel);
                arm.hold.turn=turn*arm.hold.turn;
            }
            heelSettle=angle;
            heelSettleAt=Time.frameCount;
        }

        void CounterReach()
        {
            if(!sleeves[0].active && !sleeves[1].active) return;
            var rifle=Motion.RifleGrip && sleeves[1].active ? Motion.GrippedGun : null;
            if(rifle && seated<=0 && sleeves[0].active)
            {
                rifle.GetPositionAndRotation(out var prior,out var turn);
                if(Motion.PortArms(rifle))
                {
                    var carry=rifle.rotation*Quaternion.Inverse(turn);
                    foreach(var arm in sleeves)
                    {
                        arm.target=rifle.position+carry*(arm.target-prior);
                        arm.hold.turn=carry*arm.hold.turn;
                    }
                }
                var allowance=Motion.SetWatchStock(rifle,sleeves[0].upper.position);
                allowance=Motion.ShareSight(rifle,allowance);
                if(allowance!=Vector3.zero)
                {
                    rifle.position+=allowance;
                    foreach(var arm in sleeves) arm.target+=allowance;
                }
            }
            void Slide()
            {
                if(!rifle) return;
                // Stay forward of the lock. The fore-end has usable timber
                // between the firing grip and the first barrel band.
                float along=Vector3.Dot(sleeves[1].target-rifle.position,rifle.forward);
                float right=Vector3.Dot(sleeves[0].target-rifle.position,rifle.forward);
                SlideSupport(rifle.forward,1,Mathf.Clamp(along-Mathf.Max(Motion.SupportStop,right+.128f),0,.29f));
            }
            void FitForeEnd()
            {
                var support=sleeves[1];
                if(!rifle || support.hold.shape!=HandShape.Support) return;
                // The timber changes section at the pan. Keep the heel clear
                // of the brass and retain the thumb as the stock slides.
                float along=Vector3.Dot(support.target-rifle.position,rifle.forward);
                float seatedAt=Motion.PortSupport(along,support.target-support.upper.position,
                    rifle.forward,support.Span-.0065f);
                support.target+=rifle.forward*(seatedAt-along);
                along=seatedAt;
                float k=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.185f,.145f,along));
                if(Motion.LoadingRifle)
                {
                    float EaseAlong(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,along));
                    var frame=support.hold.turn*Quaternion.Inverse(HandShape.Support.turn);
                    float roll=Vector3.SignedAngle(rifle.up,frame*Vector3.up,rifle.forward);
                    var spin=Quaternion.AngleAxis(roll*EaseAlong(.222f,.301f),Vector3.forward);
                    var pivot=new Vector3(0,.024f,0);
                    var point=Vector3.Lerp(HandShape.Support.wrist,HandShape.Lock.wrist,k);
                    point=pivot+spin*(point-pivot);
                    point.z=along;
                    point.y+=.00205f*EaseAlong(.738f,.784f)*EaseAlong(.871f,.828f)
                        +.00091f*EaseAlong(.474f,.500f)*EaseAlong(.550f,.529f);
                    support.target=rifle.position+rifle.rotation*point;
                    support.hold.turn=rifle.rotation*spin*Quaternion.Slerp(HandShape.Support.turn,HandShape.Lock.turn,k);
                    support.hold.nearLock=k;
                    support.hold.foreBrace=EaseAlong(.191f,.271f);
                    return;
                }
                if(k<=0) return;
                var basis=support.hold.turn*Quaternion.Inverse(HandShape.Support.turn);
                support.target+=basis*((HandShape.Lock.wrist-HandShape.Support.wrist)*k);
                support.hold.turn=basis*Quaternion.Slerp(HandShape.Support.turn,HandShape.Lock.turn,k);
                support.hold.nearLock=k;
            }
            if(seated>=.975f && gun)
            {
                // The pocket is a moving constraint as the collar rotates.
                // Re-seat the butt against it before sliding the support grip.
                if(rifle)
                {
                    Slide();
                    sleeves[1].Lead();
                    FitStock();
                    Slide();
                    var support=sleeves[1];
                    float gap=(support.target-support.upper.position).magnitude-support.Span;
                    if(gap>.001f)
                    {
                        Motion.AimAcross(gap);
                        FitStock();
                        Slide();
                    }
                }
                else SlideSupport(gun.forward,seated);
                FitForeEnd();
                return;
            }
            if(rifle && Motion.StockBlow>0)
            {
                // Release the trigger to strike with the heel. Slide both
                // palms towards the barrel before the heel comes forward.
                var reach=Motion.StockBlow;
                var arm=sleeves[0];
                float r=Mathf.Clamp01(reach/.246f);
                float u=Mathf.InverseLerp(.246f,1,reach);
                var first=HandShape.Musket;
                var lifted=first.wrist+new Vector3(.066f,.004f,-.004f);
                var end=HandShape.Blow.wrist;
                end.z=first.wrist.z+(Motion.Observer ? .206f : .199f);
                float SlideTo(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,u));
                var point=Vector3.Lerp(lifted,end,SlideTo(.2f,.86f));
                point.y=Mathf.Lerp(lifted.y,end.y,u);
                point.z=Mathf.Lerp(lifted.z,end.z,SlideTo(0,.79f));
                point.x+=.015f*SlideTo(0,.067f)*SlideTo(.395f,.208f)-.014f*SlideTo(.555f,.835f)*SlideTo(1,.893f);
                if(Motion.Observer) point.x+=.045f*SlideTo(.071f,.46f)*SlideTo(.93f,.67f);
                point.y+=.149f*4*u*(1-u)*SlideTo(0,.202f)*SlideTo(1,.78f);
                arm.target+=rifle.rotation*(Vector3.Lerp(first.wrist,point,r)-first.wrist);
                var release=Quaternion.Euler(0,-4,-4)*first.turn;
                arm.hold.turn=rifle.rotation*Quaternion.Slerp(Quaternion.Slerp(first.turn,release,r),
                    HandShape.Blow.turn,SlideTo(0,.85f));
                arm.hold.blow=reach;
                arm.hold.pull=0;
                sleeves[1].target+=rifle.forward*((Motion.Observer ? .102f : .068f)*reach);
            }
            Slide();
            if(rifle && sleeves[0].active)
            {
                Motion.ReceiveStock(rifle,ref sleeves[0].target,ref sleeves[0].hold,
                    ref sleeves[1].target,ref sleeves[1].hold);
                Motion.EvadeStock(sleeves[0].upper,sleeves[0].target);
            }
            foreach(var arm in sleeves)
            {
                arm.lead=false;
                if(arm.active) arm.Lead();
            }
            if(rifle && Motion.Observer && Motion.StockBlow>0)
            {
                // Let the collarbone follow the butt as it rolls past the
                // cheek. In the compressed side of the strike there is barely
                // a forearm between the support hand and its own shoulder.
                var across=sleeves[1];
                float gap=Vector3.Distance(across.target,across.upper.position);
                float crowd=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.281f,.19f,gap));
                var turn=Motion.StockShoulders;
                var left=across.upper.parent;
                var right=sleeves[0].upper.parent;
                left.rotation=Quaternion.AngleAxis(crowd*turn.y,transform.up)*left.rotation;
                right.rotation=Quaternion.AngleAxis(-turn.x,transform.up)*right.rotation;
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
            if(missing.sqrMagnitude<.000001f) { FitForeEnd(); EaseHeel(rifle); return; }
            var centre=.5f*(sleeves[0].upper.position+sleeves[1].upper.position);
            Motion.Lean(centre,missing);
            Motion.WeightShift(Needed());
            // On the way to and from a thrust, let the stock settle against
            // both wrists. Keep impacts and the live shot in their own frame.
            var prop=Motion.GrippedGun;
            if(prop && prop.gameObject.activeInHierarchy && Motion.Cradle>0)
            {
                // The two wrists can ask for opposing corrections while a
                // rifleman ducks. Project onto both arm reaches rather than
                // averaging their errors and leaving one elbow stretched.
                var shift=Vector3.zero;
                for(int pass=0;pass<4;pass++)
                    for(int i=1;i>=0;i--)
                    {
                        var arm=sleeves[i];
                        if(!arm.active) continue;
                        var delta=arm.target+shift-arm.upper.position;
                        shift+=Vector3.ClampMagnitude(delta,arm.Span-.0065f)-delta;
                    }
                shift=Vector3.ClampMagnitude(shift,Motion.Id==32 ? .252f : .135f)*Motion.Cradle;
                prop.position+=shift;
                foreach(var arm in sleeves)
                    if(arm.active) arm.target+=shift;
                Slide();
            }
            FitForeEnd();
            EaseHeel(rifle);
        }
    }

    internal sealed partial class VoyageMotion
    {
        internal bool InterruptedButt=>!Observer && action==TaskAtSea.ButtStrike &&
            Id is (31 or FlinchL) && model.Kit && model.ButtHeel && model.ButtPoint &&
            !(contact.Fresh && contact.Defending) && StockBlow>.22f;
        internal Vector3 ButtAnchor=>model.ButtHeel.position;
        internal bool ClearHeel(Vector3 pivot,Quaternion turn)
        {
            if(guardedAt!=Time.frameCount) return false;
            var line=model.ButtPoint.position-pivot;
            float inverse=1/Mathf.Max(.001f,line.sqrMagnitude);
            var next=turn*line;
            foreach(var body in limits)
            {
                var to=body.centre-pivot;
                float u=Vector3.Dot(to,next)*inverse;
                if(u<.1f) continue;
                float gap=(next*Mathf.Min(1,u)-to).magnitude;
                if(gap>=body.radius+.014f) continue;
                float old=(line*Mathf.Clamp01(Vector3.Dot(to,line)*inverse)-to).magnitude;
                if(gap<old-.003f) return false;
            }
            return true;
        }
        internal float StockBlow
        {
            get
            {
                if(drawnOn==requested && stock && attack>0)
                {
                    float t=blow.PoseAge(DeckSession.ThrustSeconds-attack,DeckSession.ContactDelay);
                    return Ramp(.002f,.127f,t)*Ramp(.531f,.232f,t);
                }
                if(action==TaskAtSea.ButtStrike)
                {
                    float t=blow.PoseAge(age,DeckSession.ContactTime(TaskAtSea.ButtStrike));
                    return Ramp(.095f,.353f,t)*Ramp(.698f,.47f,t);
                }
                if(action==TaskAtSea.Recoil && !contact.Defending && model.StockDeflected)
                    return contact.Weight;
                return 0;
            }
        }
        internal bool Observer=>drawnOn==requested;
        internal bool LoadingRifle=>reload>0 && RifleGrip;
        internal float HighRod=>LoadingRifle
            ? Ramp(.465f,.486f,reload)-Ramp(.524f,.536f,reload)
              +Ramp(.653f,.689f,reload)-Ramp(.788f,.82f,reload) : 0;
        internal Vector3 RodDirection=>reload<.58f
            ? Vector3.Lerp(new Vector3(.86f,.22f,.84f),new Vector3(.25f,-1,.09f),
                Ramp(.478f,.507f,reload))
            : new Vector3(.85f,0,1);
        internal float OpenElbow
        {
            get
            {
                if(watchFit==serial) return watchPole;
                if(drawnOn==requested && stock && attack>0)
                {
                    float t=blow.PoseAge(DeckSession.ThrustSeconds-attack,DeckSession.ContactDelay);
                    return -7*(Ramp(.065f,.096f,t)-Ramp(.105f,.118f,t))+
                        28*(Ramp(.415f,.477f,t)-Ramp(.522f,.599f,t));
                }
                if(LoadingRifle)
                {
                    float Band(float a,float b,float c,float d)=>Ramp(a,b,reload)-Ramp(c,d,reload);
                    return -6*Band(.42f,.44f,.452f,.474f)
                           -6*Band(.886f,.903f,.906f,.911f)
                           -61*Band(.914f,.924f,.928f,.941f);
                }
                return reload>0 && Stack.IsFirearm(held) && !Stack.IsMusket(held)
                    ? 21*(Ramp(.326f,.372f,reload)-Ramp(.914f,.941f,reload)) : 0;
            }
        }
        internal Vector2 StockShoulders
        {
            get
            {
                float t=blow.PoseAge(DeckSession.ThrustSeconds-attack,DeckSession.ContactDelay);
                return new Vector2(16*Ramp(.058f,.102f,t)*Ramp(.158f,.121f,t),
                    18*Ramp(.125f,.16f,t)*Ramp(.31f,.19f,t));
            }
        }
        internal float LoadRelief=>reload>0 && Stack.IsFirearm(held) ?
            Ramp(.024f,.095f,reload)*Ramp(.98f,.925f,reload) : 0;
        internal Vector3 ChestPoint=>chest.position;
        internal Vector3 FacePoint=>head.position+root.forward*.062f;
        internal void AimAcross(float gap)
        {
            // Advance the support side while the firing shoulder gives
            // ground. Recover the sight line with the neck and head.
            float turn=Mathf.Clamp(gap*218,0,18);
            spine.rotation=Quaternion.AngleAxis(turn*.6f,root.up)*spine.rotation;
            chest.rotation=Quaternion.AngleAxis(turn*.4f,root.up)*chest.rotation;
            neck.rotation=Quaternion.AngleAxis(-turn*.4f,root.up)*neck.rotation;
            head.rotation=Quaternion.AngleAxis(-turn*.6f,root.up)*head.rotation;
        }
        internal float Cradle=>Stack.IsFirearm(held) && !Stack.IsCutlass(held)
            ? (1-contact.Weight)*Ramp(.098f,.23f,shot) : 0;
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
            if(Id==58 && steering && workStamp==serial)
                helmReach=Vector3.ClampMagnitude(helmReach+Quaternion.Inverse(root.rotation)*shift,.063f);
            left.Fit(leftAt,l,root.forward-.17f*root.right);
            right.Fit(rightAt,r,root.forward+.17f*root.right);
            if((Plants&1)!=0) Drift=Mathf.Max(Drift,(left.ankle.position-leftAt).magnitude);
            if((Plants&2)!=0) Drift=Mathf.Max(Drift,(right.ankle.position-rightAt).magnitude);
        }
    }
}
