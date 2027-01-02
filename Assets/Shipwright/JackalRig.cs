using System.Collections.Generic;
using System.Linq;
using PG.CrewBases1710;
using PirateGame.Gunnery;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Shipwright
{
    // Deck movement, tools and gun IK finish first. The twelve 02U helpers run at 10000.
    [DefaultExecutionOrder(9900)]
    internal sealed partial class JackalRig : MonoBehaviour
    {
        static GameObject source;
        CrewWardrobe clothes;
        PistolSling sling;
        internal FriendlyCarry Gear { get; private set; }

        internal void ShowStrap(ushort visible)
        {
            if (!sling && (visible&7)!=0) sling=PistolSling.Attach(clothes);
            if (!sling) return;
            if(sling.Appearance!=visible) TrackSeat(sling.Appearance,visible);
            sling.Apply(visible);
        }
        // Three trunk bones plus six per side. Bind once in parent-first
        // order and read the mapping in place for every animated crewman.
        readonly (Transform from,Transform to,Quaternion offset)[] joints=
            new (Transform,Transform,Quaternion)[3+2*6];
        Transform hips,driverHips;
        internal DeckGait Gait { get; private set; }
        internal VoyageMotion Motion { get; set; }

        // Every third-person weapon uses the wearer's skinned arm and fingers.
        // The elbow can move on a circle about the shoulder-to-wrist
        // axis. Keep the selected point outside the head on that circle.
        internal static Vector3 ClearHead(Vector3 axis,Vector3 pole,Vector3 head,float radius)
        {
            if(radius<=.001f) return pole;
            var toward=Vector3.ProjectOnPlane(head,axis);
            float span=toward.magnitude;
            if(span<=.001f) return pole;
            toward/=span;
            float limit=(head.sqrMagnitude+radius*radius-.17f*.17f)/(2*radius*span);
            if(Vector3.Dot(pole,toward)<=limit) return pole;
            var tangent=Vector3.Cross(axis,toward);
            float side=Mathf.Sign(Vector3.Dot(tangent,pole));
            limit=Mathf.Max(-1,limit);
            return toward*limit+tangent*(side*Mathf.Sqrt(1-limit*limit));
        }

        // Move along the elbow's bend circle, leaving the wrist and hand
        // fixed. A projected tangent fades at either extreme without a flip.
        internal static Vector3 Settle(Vector3 axis,Vector3 pole,Vector3 up)
        {
            var tangent=Vector3.Cross(axis,pole);
            return (pole-0.315f*Vector3.Dot(up,tangent)*tangent).normalized;
        }

        sealed class Sleeve
        {
            internal Transform upper,fore,hand;
            internal Transform body;
            internal bool patrol;
            internal Transform blade;
            internal Pose hilt;
            internal float freeRoll,highCut;
            internal BladeContact bind;
            internal float side;
            internal PlayerHand fingers;
            internal Quaternion palmFrame;
            internal Vector3 pad;

            // A round shaft permits a roll around it. The elbow of a straight
            // wrist traces a circle as that grip rolls. Intersect the circle
            // with the upper arm's reach and choose the lower of the two bends.
            internal void RollOnShaft(ref HandHold grip,Vector3 centre,Vector3 shaft,Vector3 down,float tool=0)
            {
                var palm=grip.turn*palmFrame*Vector3.up;
                var reach=upper.position-centre;
                var bent=grip.wrist-centre-palm*Vector3.Distance(fore.position,hand.position);
                var towards=Vector3.ProjectOnPlane(reach,shaft);
                var radial=Vector3.ProjectOnPlane(bent,shaft);
                float distance=towards.magnitude;
                float radius=radial.magnitude;
                if(distance<.01f || radius<.01f) return;
                float offset=Vector3.Dot(reach-bent,shaft);
                float cosine=(towards.sqrMagnitude+radial.sqrMagnitude+offset*offset-
                    (upper.position-fore.position).sqrMagnitude)/(2*distance*radius);
                var under=Vector3.Cross(shaft,towards);
                // Ease through the tangent when the two solutions meet.
                if(tool>0) cosine=.5f*(cosine+1-Mathf.Sqrt((1-cosine)*(1-cosine)+.04f));
                float angle=Mathf.Acos(Mathf.Clamp(cosine,-1,1))*Mathf.Rad2Deg;
                float bearing=Vector3.SignedAngle(radial,towards,shaft);
                float roll=bearing+Mathf.Sign(Vector3.Dot(under,down))*angle;
                if(tool>0)
                {
                    // The smaller tool turns over between draws. Use the
                    // nearer elbow and ease through the ambiguous centre.
                    roll=(bearing-Mathf.Clamp(bearing/38,-1,1)*angle)*tool;
                    roll*=Mathf.SmoothStep(1,0,Mathf.InverseLerp(140,180,Mathf.Abs(bearing)));
                }
                var turn=Quaternion.AngleAxis(Mathf.Clamp(Mathf.DeltaAngle(0,roll),-83,83),shaft);
                grip.wrist=centre+turn*(grip.wrist-centre);
                grip.turn=turn*grip.turn;
            }

            // Fit the palm to the actual 02U knuckles. A wrapped grip's
            // reference point lies on the shaft, ahead of an open hand.
            internal void FitPalm(Transform middle,Transform index,Transform little,bool right)
            {
                var up=middle.position-hand.position;
                var across=(index.position-little.position)*(right ? 1 : -1);
                var normal=Vector3.Cross(up,across).normalized;
                palmFrame=Quaternion.Inverse(hand.rotation)*Quaternion.LookRotation(normal,up);
                pad=Quaternion.Inverse(hand.rotation)*(up*.61f+normal*.019f);
            }
            internal HandHold hold;
            internal Quaternion foreInHand;
            internal Vector3 target,restFore,restHand;
            internal Vector3 anchor;
            // A change of wrist angle moves the heel of the palm. Measure the
            // grip on the handle in both frames before comparing in world space.
            internal float Gap => Vector3.Distance(hand.position+hand.rotation*anchor,
                target+hold.turn*anchor);
            bool adjusted;
            internal bool active;
            internal int joinedFrame=-1;
            internal bool lead,tool;
            int guidedFrame=-1;
            Vector3 guidedElbow,rollDirection,armDirection;
            int rollFrame=-2;
            Quaternion lastRoll,armRoll;
            internal float Span => (upper.position-fore.position).magnitude+(fore.position-hand.position).magnitude;
            // Rotate the clavicle through its natural arc before the elbow
            // goes straight. Fade in before the nominal span is exhausted.
            internal void Lead()
            {
                var collar=upper.parent;
                var across=upper.position-collar.position;
                var grip=target-collar.position;
                float span=Span;
                if(span<=.05f || across.sqrMagnitude<.0001f || grip.sqrMagnitude<.0001f) return;
                float fraction=(upper.position-target).magnitude/span;
                float amount=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.858f,1.12f,fraction));
                // A hanging arm is already near full length. Let the shoulder
                // lead only as the left hand takes the weight of the glass.
                if(hold.shape==HandShape.Objective) amount*=1-hold.open;
                if(amount<=0) return;
                var q=Quaternion.FromToRotation(across,grip);
                collar.rotation=Quaternion.RotateTowards(Quaternion.identity,q,31*amount)*collar.rotation;
            }
            internal float working,toolReach,sighting;
            internal Vector3 centre,shaft;
            // A cock or pouch is a point of contact. The hand can pivot
            // freely about it until a length of rod or paper constrains it.
            internal void TakeAtPoint(ref HandHold grip,float weight,Vector3 pole)
            {
                var origin=upper.position;
                var reach=centre-origin;
                float length=reach.magnitude;
                if(length<.001f) return;
                var axis=reach/length;
                var bent=grip.wrist-centre-grip.turn*palmFrame*Vector3.up*Vector3.Distance(fore.position,hand.position);
                float a=Vector3.Distance(origin,fore.position);
                float along=Mathf.Clamp((a*a+length*length-bent.sqrMagnitude)/(2*length),-a,a);
                float height=Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                var from=origin+along*axis+Vector3.ProjectOnPlane(pole,axis).normalized*height;
                var face=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(bent,from-centre),weight);
                grip.wrist=centre+face*(grip.wrist-centre);
                grip.turn=face*grip.turn;
            }
            internal Quaternion startUpper,startFore,startHand;
            internal void RememberArm()
            {
                startUpper=upper.localRotation;
                startFore=fore.localRotation;
                startHand=hand.localRotation;
            }
            internal void Raise(float lift)
            {
                upper.localRotation=Quaternion.Slerp(startUpper,upper.localRotation,lift);
                fore.localRotation=Quaternion.Slerp(startFore,fore.localRotation,lift);
                hand.localRotation=Quaternion.Slerp(startHand,hand.localRotation,lift);
                fingers.Open(lift);
            }
            internal void Restore()
            {
                if(!adjusted) return;
                fore.localPosition=restFore;
                hand.localPosition=restHand;
                fingers.RestoreThumb();
                adjusted=false;
            }
            // Select the free elbow angle on a two-link arm without
            // changing either bone length or moving the grip. Stay on the
            // previous side of the bend circle through a rod inversion.
            Vector3 Guide(Vector3 axis,Vector3 pivot,float radius,Vector3 desired,float strike,
                float cycle,Vector3 chest,Vector3 face)
            {
                var parent=upper.parent.parent;
                Vector3 pole=desired;
                if(radius>.008f)
                {
                    Vector3 reference=desired;
                    bool continuous=guidedFrame==Time.frameCount-1;
                    if(continuous)
                    {
                        var previous=parent.TransformPoint(guidedElbow)-pivot;
                        var along=Vector3.ProjectOnPlane(previous,axis);
                        if(along.sqrMagnitude>.0001f) reference=along.normalized;
                        else continuous=false;
                    }
                    var across=Vector3.Cross(axis,reference);
                    var palm=hold.turn*Vector3.up;
                    var alongArm=target-pivot-reference*radius;
                    var tight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.59f,.17f,Vector3.Dot(palm,alongArm.normalized)));
                    float speed=strike>0 ? 1280 : Mathf.Lerp(644,1275,tight);
                    float step=continuous ? Mathf.Min(160,Mathf.Max(3,Time.deltaTime*speed)) : 180;
                    float score=float.MaxValue;
                    float limit=cycle>0 ? .203f : .185f;
                    for(int i=-10;i<=10;i++)
                    {
                        float angle=step*(i*.1f)*Mathf.Deg2Rad;
                        var candidate=reference*Mathf.Cos(angle)+across*Mathf.Sin(angle);
                        var mid=pivot+candidate*radius;
                        var lower=target-mid;
                        float flex=Vector3.Dot(palm,lower.normalized);
                        float Clearance(Vector3 centre,float safe)
                        {
                            float where=Vector3.Dot(centre-mid,lower)/Mathf.Max(.001f,lower.sqrMagnitude);
                            var close=mid+lower*Mathf.Clamp(where,0,.83f);
                            return Mathf.Max(0,safe-Vector3.Distance(close,centre));
                        }
                        float jacket=Clearance(chest,limit);
                        float cheek=Clearance(face,strike>0 ? .207f : .181f);
                        float wrist=Mathf.Max(0,.61f-flex);
                        float effort=.195f*(1-Vector3.Dot(candidate,desired))+.067f*(1-flex)+
                            2.75f*wrist*wrist+152*jacket*jacket+311*cheek*cheek;
                        if(continuous) effort+=.072f*(1-Vector3.Dot(reference,candidate));
                        if(effort>=score) continue;
                        score=effort;
                        pole=candidate;
                    }
                }
                guidedElbow=parent.InverseTransformPoint(pivot+pole*radius);
                guidedFrame=Time.frameCount;
                return pole;
            }
            float FitLoadingHand(out float relaxed)
            {
                float take=1;
                float engage=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.91f,toolReach));
                if(engage>0)
                {
                    var wrapped=hold;
                    float rod=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.185f,.233f,working))-
                        Mathf.SmoothStep(0,1,Mathf.InverseLerp(ReloadBeat.Stowed,.936f,working));
                    if(rod>0) RollOnShaft(ref wrapped,centre,shaft,default,engage*rod);
                    if(rod<1) TakeAtPoint(ref wrapped,engage*(1-rod),
                        body.TransformDirection(hold.shape==HandShape.Musket ? 1 : -1,-1,-.41f));
                    target+=wrapped.wrist-hold.wrist;
                    hold.turn=wrapped.turn;
                }
                if(hold.shape==HandShape.Support && patrol)
                {
                    take=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.035f,Mathf.Min(working,1-working)));
                    target=Vector3.Lerp(hand.position,target,take);
                    hold.turn=Quaternion.Slerp(hand.rotation,hold.turn,take);
                }
                relaxed=Mathf.Clamp01((hold.open-.2f)*1.85f)*(1-engage)*take;
                if(hold.shape==HandShape.Musket) relaxed*=hold.load;
                return take;
            }

            Vector3 ElbowPole(Vector3 arm,Vector3 axis,Vector3 elbowBias,float weight,float relaxed,float take)
            {
                // Use the animated elbow as the bend plane, including during reloads.
                var bend=weight<=0 ? arm.normalized : weight>=1 ? elbowBias.normalized :
                    Vector3.Lerp(arm.normalized,elbowBias.normalized,weight);
                var pole=Vector3.ProjectOnPlane(bend,axis).normalized;
                if(patrol && weight==0)
                {
                    // The original deck motion can still be at port arms when
                    // the ramrod crosses the face. Keep the elbow outside the coat.
                    var outboard=body.right*side-.88f*body.up-.48f*body.forward;
                    var open=Vector3.ProjectOnPlane(outboard,axis);
                    if(open.sqrMagnitude>.02f) pole=open.normalized;
                }
                if(pole.sqrMagnitude<.5f) pole=Vector3.ProjectOnPlane(-upper.root.up,axis).normalized;
                if(!lead && hold.action.form==Grasp.None && hold.shape!=null && hold.shape!=HandShape.Load)
                {
                    // Aiming lifts the trigger elbow. Inspections bring it back
                    // beside the ribs. Follow the line to the middle knuckle,
                    // retaining the animated bend when looking down that line.
                    var heel=Vector3.ProjectOnPlane(-(hold.turn*palmFrame*Vector3.up),axis);
                    float outboard=hold.shape==HandShape.Musket || hold.shape==HandShape.Pistol ? .305f : .185f;
                    if(working>0)
                    {
                        float angle=Vector3.SignedAngle(pole,heel,axis);
                        float follow=Mathf.SmoothStep(0,1,heel.magnitude/.26f);
                        pole=Quaternion.AngleAxis(angle*follow*(1-relaxed),axis)*pole;
                        if(take<1) pole=Vector3.Slerp(Vector3.ProjectOnPlane(arm,axis).normalized,pole,take);
                    }
                    else pole=(heel+pole*outboard).normalized;
                    if(sighting>0)
                    {
                        // Don't trade a straight wrist for turning the palm
                        // over against the sleeve. Measure from thumb-up on
                        // the elbow hinge, facing out at the lock and down
                        // under the front of the stock.
                        var handFrame=hold.turn*palmFrame;
                        var radial=Quaternion.FromToRotation(handFrame*Vector3.up,axis)*
                            (handFrame*Vector3.right*side);
                        float turnOut=hold.shape==HandShape.Pistol ? 74 : 109;
                        var brace=Quaternion.AngleAxis(turnOut*side,axis)*radial;
                        pole=Vector3.Slerp(pole,brace,sighting);
                    }
                }
                if(hold.action.form!=Grasp.None && hold.action.form!=Grasp.Free)
                {
                    var desired=Vector3.ProjectOnPlane(-(hold.turn*Vector3.up),axis);
                    // Draw the elbow under the heel of the palm. Near full
                    // extension the bend circle shrinks naturally to zero.
                    var offset=Vector3.ProjectOnPlane(hold.action.elbowOffset,axis);
                    pole=(pole*.4f+desired+offset).normalized;
                    if(hold.action.settle) pole=Settle(axis,pole,Vector3.up);
                }
                return pole;
            }

            int lastGunFrame=-2;
            Vector3 gunPole,gunAxis;
            // When the hands exchange tools, the two possible elbow arcs
            // can trade places. Carry the bend plane across the shoulder
            // swing. Keep the wrist destination and both bone lengths.
            Transform poleFrame;
            internal Vector3 RoundGun(Transform deck,Vector3 axis,Vector3 pole,float radius)
            {
                if(poleFrame==deck && lastGunFrame==Time.frameCount-1 && radius>.014f)
                {
                    var prior=Quaternion.FromToRotation(deck.rotation*gunAxis,axis)*(deck.rotation*gunPole);
                    float angle=Vector3.SignedAngle(prior,pole,axis);
                    float travel=Time.deltaTime*Mathf.Lerp(1100,675,Mathf.InverseLerp(.025f,.155f,radius));
                    pole=Quaternion.AngleAxis(Mathf.Clamp(angle,-travel,travel),axis)*prior;
                    pole=Vector3.ProjectOnPlane(pole,axis).normalized;
                }
                poleFrame=deck;
                lastGunFrame=Time.frameCount;
                var inv=Quaternion.Inverse(deck.rotation);
                gunAxis=inv*axis;
                gunPole=inv*pole;
                return pole;
            }

            internal void Join(Vector3 elbowBias,float weight=1,float strike=0,float cycle=0,
                Vector3 chest=default,Vector3 face=default,float elbowTurn=0,Vector3 rodPole=default,float highRod=0,
                VoyageMotion watch=null,float unstrap=0,float relaxed=0,bool grasp=true,Transform battery=null)
            {
                if(!active) return;
                if(lead) Lead();
                float take=working>0 ? FitLoadingHand(out relaxed) : 1;
                upper.GetPositionAndRotation(out var start,out var turn);
                var reach=target-start;
                float d=reach.magnitude;
                if(d<.001f) return;
                var jointAt=fore.position;
                var arm=jointAt-start;
                float a=arm.magnitude;
                float b=Vector3.Distance(jointAt,hand.position);
                var axis=reach/d;
                var pole=ElbowPole(arm,axis,elbowBias,weight,relaxed,take);
                float scale=Mathf.Max(1,d/(a+b));
                a*=scale;b*=scale;
                float along=Mathf.Clamp((a*a-b*b+d*d)/(2*d),-a,a);
                var pivot=start+along*axis;
                float radius=Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
                if((tool || strike>0 || cycle>0) && radius>.012f)
                {
                    // A tool fixes the palm. Move the elbow along its
                    // anatomical circle if the wrist would fold backwards.
                    var fingers=hold.turn*Vector3.up;
                    float angle=Vector3.Angle(fingers,target-(pivot+radius*pole));
                    float relief=Mathf.SmoothStep(0,1,Mathf.InverseLerp(39,86,angle));
                    if(relief>0)
                    {
                        var toward=Vector3.ProjectOnPlane(-fingers,axis);
                        if(toward.sqrMagnitude>.01f)
                        {
                            var angleToPalm=Vector3.SignedAngle(pole,toward,axis);
                            if(!tool)
                            {
                                // At the far side of a stock turn the desired
                                // pole can wrap through 180 degrees. Avoid a
                                // change of elbow side at the antipode.
                                float across=Mathf.InverseLerp(180,146,Mathf.Abs(angleToPalm));
                                relief*=Mathf.Max(strike,cycle)*Mathf.SmoothStep(0,1,across);
                            }
                            pole=Quaternion.AngleAxis(Mathf.Clamp(angleToPalm,-71,71)*relief,axis)*pole;
                        }
                    }
                }
                if(cycle>0 || strike>0)
                    pole=Guide(axis,pivot,radius,pole,strike,cycle,chest,face);
                else if(unstrap>0)
                {
                    // Bring this elbow under the passing stock before
                    // pronation. The first and last samples return to
                    // the gait without crossing the opposite bend plane.
                    var down=Vector3.ProjectOnPlane(elbowBias,axis);
                    if(down.sqrMagnitude>.025f)
                        pole=Vector3.Slerp(pole,down.normalized,unstrap).normalized;
                }
                // Keeping the rammer high opens the right elbow. Carry
                // it to the far side of the hand before driving the rod.
                if(highRod>0)
                {
                    var outside=Vector3.ProjectOnPlane(rodPole,axis);
                    if(outside.sqrMagnitude>.001f)
                        pole=Quaternion.AngleAxis(highRod*Vector3.SignedAngle(pole,outside,axis),axis)*pole;
                }
                if(elbowTurn!=0) pole=Quaternion.AngleAxis(elbowTurn,axis)*pole;
                if(watch && patrol)
                    pole=side>0 ? watch.StockBend(axis,pivot,radius,pole,target,hold.turn)
                        : watch.SupportBend(axis,pivot,radius,pole,target,hold.turn);
                if(hold.action.form!=Grasp.None)
                    pole=ClearHead(axis,pole,hold.action.face-pivot,radius);
                if(battery) pole=RoundGun(battery,axis,pole,radius);
                var elbow=pivot+radius*pole;
                upper.rotation=Quaternion.FromToRotation(arm,elbow-start)*turn;
                // Share pronation over the arm. Applying the whole turn at
                // the elbow can collapse the skin when the palm faces up.
                var lower=target-elbow;
                var action=hold.action;
                if(unstrap>0 && hold.open>.001f)
                {
                    // Turn a free hand with its forearm right up to the
                    // catch. On contact it uses the actual grip unchanged.
                    var facing=hold.turn*Vector3.up;
                    float bendAngle=Vector3.Angle(facing,lower);
                    if(bendAngle>61)
                    {
                        var trial=Quaternion.FromToRotation(facing,lower)*hold.turn;
                        var weightOff=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.001f,.051f,hold.open));
                        hold.turn=Quaternion.Slerp(hold.turn,trial,weightOff*(1-61/bendAngle));
                    }
                }
                if(watch && patrol && side>0 && watch.FreeTrigger>0)
                {
                    // On an interrupted charge the firing palm is clear
                    // of the gun. Let it follow the forearm until it is
                    // time to close on the trigger again.
                    var facing=hold.turn*Vector3.up;
                    float bendAngle=Vector3.Angle(facing,lower);
                    if(bendAngle>64)
                    {
                        var neutralHand=Quaternion.FromToRotation(facing,lower)*hold.turn;
                        float amount=watch.FreeTrigger*(1-64/bendAngle);
                        hold.turn=Quaternion.Slerp(hold.turn,neutralHand,amount);
                    }
                }
                if(relaxed>0)
                {
                    var fingers=hold.turn*palmFrame*Vector3.up;
                    hold.turn=Quaternion.Slerp(Quaternion.identity,
                        Quaternion.FromToRotation(fingers,lower),relaxed)*hold.turn;
                }
                if(action.form==Grasp.Free || hold.open>0 && action.form!=Grasp.None)
                {
                    var alignedHand=Quaternion.FromToRotation(hold.turn*Vector3.up,lower)*hold.turn;
                    hold.turn=Quaternion.Slerp(hold.turn,alignedHand,
                        action.form==Grasp.Free ? 1-action.brace : hold.open);
                }
                fore.GetPositionAndRotation(out var joint,out var rotation);
                var neutral=Quaternion.FromToRotation(hand.position-joint,lower)*rotation;
                var aligned=Quaternion.FromToRotation(hold.turn*Vector3.up,lower)*hold.turn*foreInHand;
                var twist=Vector3.SignedAngle(neutral*Vector3.forward,aligned*Vector3.forward,lower);
                // Fade the shared turn near a full inversion so crossing the
                // signed-angle boundary cannot snap the sleeve by 115 degrees.
                twist*=Mathf.SmoothStep(1,0,Mathf.InverseLerp(125,180,Mathf.Abs(twist)));
                upper.rotation=Quaternion.AngleAxis(.32f*twist,elbow-start)*upper.rotation;
                // Slide the joints for overreach. Never stretch gripping fingers.
                // Keep the lining on the forearm when the palm turns over.
                // Limit cloth twist without limiting the wrist or its fingers.
                var roll=action.form!=Grasp.None ? Quaternion.AngleAxis(-.12f*twist,lower)*aligned :
                    patrol && lead ? Quaternion.AngleAxis(.61f*twist,lower)*neutral :
                    Quaternion.AngleAxis(-.27f*twist,lower)*aligned;
                if(cycle>0 || strike>0 || watch && patrol && watch.CarrySleeve)
                {
                    // Transport the previous sleeve around the changing axis
                    // before sharing the new pronation with the wrist. At the
                    // cap the arm can invert within a single stroke.
                    var torso=upper.parent.parent.rotation;
                    if(rollFrame==Time.frameCount-1 && lower.sqrMagnitude>.001f)
                    {
                        var priorArm=Quaternion.FromToRotation(torso*armDirection,elbow-start)*torso*armRoll;
                        upper.rotation=Quaternion.RotateTowards(priorArm,upper.rotation,Time.deltaTime*(strike>0 ? 1100 : 682));
                        var prior=Quaternion.FromToRotation(torso*rollDirection,lower)*torso*lastRoll;
                        roll=Quaternion.RotateTowards(prior,roll,Time.deltaTime*(strike>0 ? 1270 : 836));
                    }
                    armDirection=Quaternion.Inverse(torso)*(elbow-start).normalized;
                    armRoll=Quaternion.Inverse(torso)*upper.rotation;
                    rollDirection=Quaternion.Inverse(torso)*lower.normalized;
                    lastRoll=Quaternion.Inverse(torso)*roll;
                    rollFrame=Time.frameCount;
                }
                anchor=default;
                fore.SetPositionAndRotation(elbow,roll);
                hand.SetPositionAndRotation(target,hold.turn);
                joinedFrame=Time.frameCount;
                adjusted=true;
                if(grasp) fingers.Close(hold,patrol);
            }
        }
        readonly Sleeve[] sleeves=new Sleeve[2];
        float handsUp=-1;
        // Weapon grips are solved on the visible sleeves after retargeting.
        // Blend from that last grip, even during a reload or bayonet thrust.
        internal void HandsUp(float lift)
        {
            if(lift>=0 && handsUp<0)
                foreach(var sleeve in sleeves) sleeve.RememberArm();
            handsUp=lift;
        }
        internal void JoinWeapon(bool right,HandHold hold)
        {
            if(right) braceWeight=0;
            var sleeve=sleeves[right ? 0 : 1];
            sleeve.anchor=default;
            sleeve.target=hold.wrist;
            sleeve.hold=hold;
            sleeve.active=true;
            sleeve.working=0;
            sleeve.sighting=0;
            sleeve.blade=null;
        }
        internal float BladePressure;
        internal bool RightBlade;
        internal HandHold BladeHold(Transform grip,bool right,Grasp form,float pressure)
        {
            var frame=grip.rotation*Quaternion.Euler(90,0,0);
            var hold=CombatActor.FitHilt(default,form,right,grip.position,frame,pressure,
                sleeves[right ? 0 : 1].upper.position);
            hold.action.hilt=grip;
            hold.action.settle=true;
            hold.action.face=transform.TransformPoint(0,1.65f,.05f);
            hold.action.elbowOffset=transform.TransformDirection(right ? -.12f : .12f,-.52f,-.28f);
            hold.action.pressure=pressure;
            return hold;
        }

        internal void Sight(Transform stock,bool longArm,float amount)
        {
            sleeves[0].sighting=amount;
            if(!longArm || amount<=0) return;
            // Let the supporting hand roll on the fore-end as the elbow
            // comes underneath. Leave the trigger grip fixed to the lock.
            var arm=sleeves[1];
            arm.sighting=amount;
            var pivot=stock.TransformPoint(0,.026f,.393f);
            var roll=Quaternion.AngleAxis(17*amount,stock.forward);
            arm.target=arm.hold.wrist=pivot+roll*(arm.hold.wrist-pivot);
            arm.hold.turn=roll*arm.hold.turn;
        }
        internal void LoadingTool(bool right,float phase,Vector3 centre,Vector3 axis)
        {
            var arm=sleeves[right ? 0 : 1];
            arm.working=phase;
            arm.toolReach=arm.hold.load;
            arm.centre=centre;
            arm.shaft=axis;
        }
        bool reachingHigh;
        void LiftCollar(Sleeve arm,Transform collar)
        {
            if(!arm.active) return;
            if(arm.sighting>0 && arm.hold.shape==HandShape.Musket)
            {
                var span=arm.upper.position-collar.position;
                var shrug=Quaternion.FromToRotation(span,span+arm.body.TransformDirection(0,.093f,-.04f));
                collar.rotation=Quaternion.Slerp(Quaternion.identity,shrug,arm.sighting)*collar.rotation;
                reachingHigh=true;
            }
            if(arm.working<=0) return;
            var reach=arm.centre-arm.upper.position;
            float lift=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.06f,.355f,Vector3.Dot(reach,transform.up)));
            if(lift<=0) return;
            var roll=Quaternion.FromToRotation(arm.upper.position-collar.position,arm.centre-collar.position);
            collar.rotation=Quaternion.RotateTowards(Quaternion.identity,roll,38*lift*arm.hold.load)*collar.rotation;
            reachingHigh=true;
        }

        Transform gun;
        float seated;
        Vector3 gripAtDraw,pocketAtDraw;
        Transform[] torso;
        Quaternion[] aimed;

        internal void LowerMusket(Item kind,Transform grip,float cradle,bool interrupted)
        {
            if(Gear.Kit.Musket!=kind || Gear.Kit.Busy) return;
            // A stock strike slides both hands forward. A bayonet thrust
            // can also have pulled the support hand back along the wood.
            float Slide(int i,HandShape shape)
            {
                var arm=sleeves[i];
                if(!arm.active || arm.joinedFrame<Time.frameCount-1) return 0;
                var hold=new HandHold(shape,grip);
                if(i==0 && cradle>0) hold.Cradle(grip,cradle);
                return Vector3.Dot(arm.hand.position-hold.wrist,grip.forward);
            }
            Gear.Lower(grip,cradle,new Vector2(interrupted ? 0 : Slide(0,HandShape.Musket),Slide(1,HandShape.Support)),
                interrupted ? sleeves[0].hand : null);
            for(int i=0;i<torso.Length;i++) aimed[i]=torso[i].localRotation;
        }

        internal void SeatMusket(Transform grip,float amount,Transform heel,float aiming,float recoil)
        {
            gun=grip;
            buttPoint=heel;
            shoulderAim=aiming;
            shoulderKick=.028f*recoil;
            gripAtDraw=grip.position;
            pocketAtDraw=ShoulderPocket;
            seated=amount;
        }
        internal void FreeArm(bool right)
        {
            braceWeight=0;
            var arm=sleeves[right ? 0 : 1];
            arm.active=false;
            arm.blade=null;
            arm.working=arm.sighting=0;
            seated=0;
        }

        // Solve after the hips, chest and collars but before either arm. The
        // shoulder pocket moves with the wearer even on a step into a crouch.
        internal Vector3 ShoulderPocket
        {
            get
            {
                var origin=Vector3.Lerp(sleeves[0].upper.position,sleeves[1].upper.position,.24f);
                bool female=clothes.Character.female;
                // Follow the cheek as the head comes down to the sights,
                // keeping the heel outside the collar on either cut of coat.
                float across=Vector3.Dot(torso[4].position-origin,transform.right);
                float x=Mathf.Clamp(across+(female ? .117f : .124f),-.002f,.034f);
                return origin+transform.TransformDirection(x,female ? .041f : .035f,female ? .033f : .036f);
            }
        }

        void FitStock()
        {
            Vector3 shift=(ShoulderPocket-pocketAtDraw)*seated;
            gun.position=gripAtDraw+shift;
            foreach(var arm in sleeves) arm.target=arm.hold.wrist+shift;
            if(Motion && Motion.Active) return;
            // The transition to guard also uses this stock. Slide just
            // once so the support grip never jumps back to the lock.
            if(braceWeight>0) return;
            SlideSupport(gun.forward,seated);
            // When sighting overhead, follow the barrel with the front
            // shoulder once the support hand reaches the end of its slide.
            LeadArm(sleeves[1],torso[6],seated,true);
        }

        void SlideSupport(Vector3 forward,float amount,float limit=.184f)
        {
            // Slide the supporting palm along the wood instead of lengthening
            // the forearm to meet a fixed marker at the far end of its reach.
            var left=sleeves[1];
            var start=left.upper.position;
            float span=.96f*(Vector3.Distance(start,left.fore.position)+Vector3.Distance(left.fore.position,left.hand.position));
            var reach=left.target-start;
            float along=Vector3.Dot(reach,forward);
            var lateral=reach-forward*along;
            float room=Mathf.Sqrt(Mathf.Max(0,span*span-lateral.sqrMagnitude));
            left.target-=forward*(amount*Mathf.Clamp(along-room,0,limit));
        }
        float supportAlong;
        int lastSlide=-2;
        void CradleSupport(float amount)
        {
            var shaft=Gear.Stock;
            SlideSupport(shaft.forward,amount);
            // A bent elbow can suddenly make the whole fore-end available.
            // Ease the palm back out along the wood, still allowing the
            // inward motion required to stay inside the arm's reach.
            if(amount<.97f) return;
            var left=sleeves[1];
            float along=Vector3.Dot(left.target-shaft.position,shaft.forward);
            if(lastSlide==Time.frameCount-1)
            {
                float excess=Mathf.Max(0,along-supportAlong-Time.deltaTime*1.166f);
                left.target-=shaft.forward*excess;
                along-=excess;
            }
            supportAlong=along;
            lastSlide=Time.frameCount;
        }
        internal bool Joined(bool right)
        {
            var s=sleeves[right ? 0 : 1];
            return s.active && s.hand.localScale==Vector3.one && s.Gap<.002f;
        }
        // Test the visible joints independently of the target markers. Bend
        // measures the line to the knuckles. Twist measures the turn still
        // left at the cuff after accounting for the bend and the bind pose.
        internal void MeasureWrist(bool right,ref float bend,ref float twist)
        {
            var arm=sleeves[right ? 0 : 1];
            if(!arm.active) return;
            var fore=arm.hand.position-arm.fore.position;
            var turn=arm.hand.rotation;
            bend=Mathf.Max(bend,Vector3.Angle(fore,turn*arm.palmFrame*Vector3.up));
            var aligned=Quaternion.FromToRotation(arm.hand.up,fore)*turn*arm.foreInHand;
            twist=Mathf.Max(twist,Mathf.Abs(Vector3.SignedAngle(arm.fore.forward,aligned*Vector3.forward,fore)));
        }
        Vector3 hipOffset;
        internal ulong Attire { get; private set; }
        internal int Face { get; private set; }=-1;
        internal CrewWardrobe Clothes => clothes;
        internal Dictionary<string,SkinnedMeshRenderer> Parts {get;private set;}
        GarmentFlex flex;

        // A late activation can miss both clothing callbacks this frame.
        internal void DressNow()
        {
            if(flex)flex.DressNow();
        }

        bool outside;
        internal bool Hidden => outside;

        // A patrol wardrobe owns these renderers. Keep the outfit, wounds,
        // animation and hand targets live even while the skin is out of frame.
        internal void OutsideView(bool hidden)
        {
            if(outside==hidden) return;
            outside=hidden;
            if(flex)flex.OutsideView(hidden);
            foreach(var part in Parts.Values)
                if(!hidden || part.enabled) part.forceRenderingOff=hidden || part==hair || part==beard;
            if(strands) strands.forceRenderingOff=hidden;
            if(kit && kit.enabled)
            {
                kit.forceRenderingOff=hidden;
                if(!hidden)foreach(var piece in kitParts)piece.forceRenderingOff=true;
            }
        }
        Dictionary<string,CrewWardrobe.Piece> items;
        Dictionary<string,CrewWardrobe.Look> looks;
        readonly List<string> worn=new();

        static GameObject Template => source ? source : source=Resources.Load<GameObject>("Wardrobe/CrewBases1710");
        internal static Texture HandSkin(int face) =>
            Template.GetComponent<CrewWardrobe>().portraits[face].GetTexture("_BaseMap");

        // Share one finish per imported material across every sailor on
        // deck. Only the spawned wardrobe changes, never the source assets
        // or the portrait renderer used in the inventory.
        static readonly Dictionary<Material,Material> fabrics=new();
        static Shader watch;
        static Material DeckMaterial(Material source)
        {
            if(!source || source.shader==watch) return source;
            if(fabrics.TryGetValue(source,out var material) && material) return material;
            if(!source.HasProperty("_BaseMap") || source.shader.name!="Universal Render Pipeline/Lit") return source;
            material=new Material(watch) {name=source.name, hideFlags=HideFlags.HideAndDontSave};
            material.CopyPropertiesFromMaterial(source);
            material.shaderKeywords=null;
            if(source.IsKeywordEnabled("_NORMALMAP"))
                material.EnableKeyword(source.IsKeywordEnabled("_OCCLUSIONMAP") ? "_CREW_LINEN" : "_NAVAL_WOOL");
            fabrics[source]=material;
            return material;
        }

        void DeckMaterials(bool patrol)
        {
            if(!watch) watch=Resources.Load<Shader>("WatchCloth");
            if(!watch || !watch.isSupported) return;
            foreach(var part in Parts.Values) part.sharedMaterial=DeckMaterial(part.sharedMaterial);
            var skin=clothes.portraits;
            for(int i=0;i<skin.Length;i++) skin[i]=DeckMaterial(skin[i]);
            clothes.maleSkin=DeckMaterial(clothes.maleSkin);
            clothes.femaleSkin=DeckMaterial(clothes.femaleSkin);
            if(!patrol) return;
            var uniform=GetComponent<PG.Enemy1710.EnemyOutfit>();
            foreach(var issue in uniform.roster.outfits) issue.cloth=DeckMaterial(issue.cloth);
        }

        static GameObject fleetTemplate,crewTemplate,tradeTemplate;
        static GarmentBones patterns;
        static JackalRig Spawn(bool patrol=false,bool crew=false,bool trade=false)
        {
            if(!patterns)patterns=GarmentBones.Create();
            // The merchant wears separate fitted pieces on the EnemyCrew
            // master. Keep its actual wardrobe and the naval weapon anchors.
            if(trade && !tradeTemplate)
            {
                tradeTemplate=Instantiate(Resources.Load<GameObject>("EnemyCrew"),patterns.Shelf,false);
                patterns.Prepare(tradeTemplate,tradeTemplate.GetComponent<PG.Enemy1710.EnemyOutfit>().clothing);
            }
            if(patrol && !trade && !fleetTemplate)
            {
                // Build an inactive source once, before any wardrobe Awake runs.
                fleetTemplate=Instantiate(Resources.Load<GameObject>("EnemyCrew"),patterns.Shelf,false);
                var outfit=fleetTemplate.GetComponent<PG.Enemy1710.EnemyOutfit>();
                fleetTemplate.GetComponent<CrewWardrobe>().PrepareUniform(outfit.clothing.name);
                patterns.Prepare(fleetTemplate,outfit.clothing);
            }
            if(!patrol && !crewTemplate)
            {
                crewTemplate=Instantiate(Template,patterns.Shelf,false);
                patterns.Prepare(crewTemplate);
            }
            var go=Instantiate(trade ? tradeTemplate : patrol ? fleetTemplate : crewTemplate,patterns.Shelf,false);
            var w=go.GetComponent<CrewWardrobe>();
            if(patrol && !trade)w.UseUniform(fleetTemplate.GetComponent<CrewWardrobe>());
            w.ShareBody=crew;
            go.transform.SetParent(null,false);
            var rig=go.AddComponent<JackalRig>();
            rig.clothes=w;
            rig.Parts=go.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(r=>r.name);
            rig.items=w.Library.items.ToDictionary(x=>x.id);
            rig.looks=w.Library.looks.ToDictionary(x=>x.id);
            return rig;
        }

        internal static JackalRig Create(SkinnedMeshRenderer driver,Transform parent,bool patrol,bool crew,bool trade=false)
        {
            var rig=Spawn(patrol,crew,trade);
            rig.DeckMaterials(patrol);
            rig.transform.SetParent(parent,false);
            rig.Bind(driver);
            if(crew || patrol)rig.hairStyles=patterns.Hair;
            if(crew && (!patrol || trade))rig.kits=patterns.Kits;
            foreach(var sleeve in rig.sleeves) sleeve.patrol=patrol;
            rig.FitArmContours(true);
            return rig;
        }

        internal void Wear(ulong suit,int face)
        {
            Gear.Equip(new WeaponKit(suit));
            suit&=WeaponKit.Clothes;
            if(Attire==suit && Face==face) return;
            if(face!=Face) clothes.SelectIdentity(clothes.Library.identities[face].id);
            Face=face;
            Attire=suit;
            worn.Clear();
            for(int i=0;i<4;i++)
            {
                int style=(int)(suit>>(4*i))&15;
                if(style==0) continue;
                var look=looks[WardrobeItems.Looks[style]];
                foreach(string id in look.items)
                    if(items[id].bundle==17+i) worn.Add(id);
            }
            for(int i=0;i<Inventory.AccessoryCount;i++)
            {
                string item=WardrobeItems.Piece((Item)(byte)(suit>>(16+8*i)));
                if(item!=null) worn.Add(item);
            }
            clothes.Replace(worn,clothes.Character.female?1:0);
        }

        void Bind(SkinnedMeshRenderer old)
        {
            flex=GetComponent<GarmentFlex>();
            var src=old.bones.ToDictionary(t=>t.name);
            var dst=clothes.Surface.bones.ToDictionary(t=>t.name);
            Gait=new DeckGait(transform.parent,dst,src);
            torso=new[]{dst["Spine"],dst["Chest"],dst["UpperChest"],dst["Neck"],dst["Head"],
                dst["RightShoulder"],dst["LeftShoulder"]};
            aimed=new Quaternion[torso.Length];
            faceBasis=Quaternion.Inverse(torso[4].rotation)*transform.parent.rotation;
            int n=0;
            void Track(string a,string b,string childA=null,string childB=null)
            {
                var from=src[a];var to=dst[b];
                var align=childA==null ? Quaternion.identity :
                    Quaternion.FromToRotation(dst[childB].position-to.position,src[childA].position-from.position);
                joints[n++]=(from,to,Quaternion.Inverse(from.rotation)*align*to.rotation);
            }
            hips=dst["Hips"];driverHips=src["Hips"];
            Gear=new FriendlyCarry(transform,hips,dst["UpperChest"],dst["RightUpperArm"],dst["LeftLowerLeg"]);
            hipOffset=hips.localPosition-hips.parent.InverseTransformPoint(driverHips.position);
            Track("Hips","Hips");
            Track("Chest","Spine");
            Track("Neck","Neck");
            // Determine sides spatially. The reference FBX and 02U label their arms differently.
            foreach(var arm in new[]{"L","R"})
            {
                string side=Vector3.Dot(src["Arm"+arm].position-driverHips.position,
                    dst["LeftUpperArm"].position-dst["RightUpperArm"].position)>0 ? "Left" : "Right";
                Track("Arm"+arm,side+"UpperArm","Fore"+arm,side+"LowerArm");
                Track("Fore"+arm,side+"LowerArm","Hand"+arm,side+"Hand");
                // Keep the hand's longitudinal axis in line with the forearm.
                var hand=dst[side+"Hand"];
                var align=Quaternion.FromToRotation(hand.position-dst[side+"LowerArm"].position,
                    src["Hand"+arm].position-src["Fore"+arm].position);
                var fore=dst[side+"LowerArm"];
                sleeves[arm=="L" ? 0 : 1]=new Sleeve {upper=dst[side+"UpperArm"],fore=fore,hand=hand,body=transform.parent,side=arm=="L" ? 1 : -1,
                    fingers=new PlayerHand(dst,side),foreInHand=Quaternion.Inverse(hand.rotation)*fore.rotation,
                    restFore=fore.localPosition,restHand=hand.localPosition};
                sleeves[arm=="L" ? 0 : 1].FitPalm(dst[side+"MiddleProximal"],dst[side+"IndexProximal"],
                    dst[side+"LittleProximal"],side=="Right");
                // IK slides joints for reach. It never scales them.
                dst[side+"UpperArm"].localScale=fore.localScale=hand.localScale=Vector3.one;
                var wrist=src["Hand"+arm];
                joints[n++]=(wrist,hand,Quaternion.Inverse(wrist.rotation)*align*hand.rotation);
                Track("Leg"+arm,side+"UpperLeg","Shin"+arm,side+"LowerLeg");
                Track("Shin"+arm,side+"LowerLeg","Shoe"+arm,side+"Foot");
                Track("Shoe"+arm,side+"Foot");
            }
        }

        int resolvedFrame=-1;
        internal void HoldPose()
        {
            // A skipped animation tick still displays the previous corrected pose.
            resolvedFrame=Time.frameCount;
        }

        // One deterministic solve per rehearsal sample, including paused scrubbing.
        internal void BeginRehearsal(in CombatMotion.Pose pose)
        {
            resolvedFrame=Time.frameCount;
            foreach(var sleeve in sleeves) sleeve.Restore();
            Gait.Rehearse(pose);
        }

        internal void EndRehearsal(Vector3 elbow)
        {
            sleeves[0].Join(transform.TransformDirection(elbow),1);
            sleeves[1].Join(transform.TransformDirection(-1,-.86f,-.52f),1);
            FinishArms(sleeves[0].active,sleeves[1].active);
        }

        int skinFrames;

        void LateUpdate()
        {
            if(resolvedFrame!=Time.frameCount) Resolve();
            else FitDeckWear();
            // Prepare the skinned buffers for the worn outfit on its first
            // active frame, even behind the camera. Otherwise a turn across
            // a crowded deck can create hundreds of buffers in one draw.
            if(skinFrames<2 && driverHips)
            {
                bool first=skinFrames++==0;
                foreach(var part in Parts.Values)
                {
                    if(first)
                    {
                        if(part.enabled)part.updateWhenOffscreen=true;
                    }
                    else if(part.updateWhenOffscreen)
                    {
                        part.updateWhenOffscreen=false;
                        part.localBounds=CrewWardrobe.CrewBounds;
                    }
                }
            }
        }

        // A watch reactivated in GunView.LateUpdate can miss Unity's current
        // callback list. Apply its complete pose before the first camera draw.
        internal void Resolve()
        {
            if(!driverHips) return;
            FitDeckWear();
            resolvedFrame=Time.frameCount;
            if(priming.Weight<=0) linstock?.Hide();
            bool working=tool && tool.gameObject.activeSelf;
            if(working || workDeck || Gear.DrawingBlade) CancelPistol();
            PreparePistolPose();
            if(Motion)
            {
                Motion.DrawSteel();
                if(Motion.DrawingSteel) FreeArm(true);
            }
            // Release a previous grip before the free gait animates each digit.
            // Doing it afterwards overwrites the first free frame with a stiff hand.
            foreach(var sleeve in sleeves)
            {
                sleeve.Restore();
                if(!sleeve.active) sleeve.fingers.Relax();
            }
            bool free=!sleeves[0].active && !sleeves[1].active;
            bool authored=Motion && Motion.Render();
            bool fitted=authored && Motion.StudyActive && !MovingPistol;

            foreach(var sleeve in sleeves)
            {
                // Generic clips key the fingers as well as the arm. They
                // invalidate last frame's closed grip even on the watch.
                if(authored) sleeve.fingers.AfterSample();
                sleeve.lead=authored && seated<=0;
                sleeve.tool=authored && Motion.Id is 42 or VoyageMotion.PlankL or 55 or 56 or 57 or 58 or 59 or
                    VoyageMotion.LoadL or VoyageMotion.RamL or VoyageMotion.HeaveL;
            }
            if(!authored || Motion.BedFit>0)
            {
                if(authored) Motion.SaveLanding();
                else Gait.RestoreTorso(turnedToBelt || reachingHigh);
                reachingHigh=false;
                hips.localPosition=hips.parent.InverseTransformPoint(driverHips.position)+hipOffset;
                for(int i=0;i<joints.Length;i++)
                {
                    ref readonly var link=ref joints[i];
                    link.to.rotation=link.from.rotation*link.offset;
                }
                if(authored) Motion.FitLanding();
                else Gait.Apply(free && !LoweringPistol,Face);
            }
            turnedToBelt=MovingPistol;
            if(groundWeight>0)
            {
                float ground=groundWeight;
                if(authored) groundWeight*=Motion.BedFit;
                SettleOnDeck();
                groundWeight=ground;
            }
            if(MovingPistol) TurnToBelt();
            if(handsUp>=0)
                foreach(var sleeve in sleeves) sleeve.Raise(handsUp);
            if(seated>0 && gun) FitStock();
            bool lookout=glassFrame==Time.frameCount && free && !working && !MovingPistol &&
                (!authored || Motion.Id==59 || Motion.FreeCarry);
            if(!lookout && glass) glass.gameObject.SetActive(false);
            bool carrying=toolFrame==Time.frameCount && free && !working && !MovingPistol &&
                (!authored || Motion.FreeCarry);
            if(!carrying) handTool?.Select(Item.Empty);
            Gear.Pose(!lookout && !carrying && free && (authored ? Motion.FreeCarry : Gait.Active),clothes.Worn.ContainsKey("Coat"),
                authored ? Motion.Crouch : Gait.Crouch,sling && sling.Capacity>0,
                MovingPistol ? 1-transfer : -1,authored && (Motion.TakingBottle || Motion.BeltTransfer) && free,
                authored && Motion.KeepStock && free,authored ? Motion.TightHatch : 0,authored && Motion.UnderLip,
                authored ? default : Gait.Idle);
            if(MovingPistol)
            {
                FitPistol();
                FinishArms(true,sleeves[1].active || sleeves[1].joinedFrame==Time.frameCount);
                return;
            }
            if(fitted)
            {
                // The sampled wrist, fingers and the moving rod form a single pose.
                // An additional reach to the generic hand sockets would undo it.
                Motion.FinishMusket();
                Motion.RecordGrip();
                FitArmContours(true);
                CheckMusketPose();
                return;
            }
            if(free && !gun && handsUp<0) Gear.ClearRecoveringArm(sleeves[0].upper,sleeves[0].fore,sleeves[0].hand);
            EaseLoadingHand();
            LiftCollar(sleeves[0],torso[5]);
            LiftCollar(sleeves[1],torso[6]);
            if(braceWeight>0) FitGuard();
            float carry=Gear.CarryWeight;
            float rightCatch=1,leftCatch=1;
            if(Gear.Reaching)
            {
                // Ease into this frame's gait, including changes in crouch or stride.
                if(carry<1)
                    for(int i=0;i<torso.Length;i++)
                        torso[i].localRotation=Quaternion.Slerp(aimed[i],torso[i].localRotation,carry);
                // The trigger hand takes the weight first. Close the
                // support hand only as the fore-end passes the shoulder.
                // Use the actual free gait, including the last frames of
                // a recovery, as the start of each reach.
                float Catch(bool right)
                {
                    float u=Gear.Unslung;
                    float t=right ? EaseBelt(.089f,FriendlyCarry.CatchStock,u) : EaseBelt(.526f,.962f,u);
                    var arm=sleeves[right ? 0 : 1];
                    var hold=Gear.Hold(right);
                    if(t<1)
                    {
                        var lift=transform.TransformDirection(right ? new Vector3(.063f,.011f,.086f) :
                            new Vector3(-.046f,.038f,.095f));
                        hold.wrist=Vector3.Lerp(arm.hand.position,hold.wrist,t)+lift*(4*t*(1-t));
                        if(right && hold.shape==HandShape.Carry)
                        {
                            // The stock sweeps through the antipode of
                            // the idle hand. Lead with the thumb as the
                            // elbow goes out. Finish on the exact socket.
                            var outboard=transform.rotation*Quaternion.LookRotation(
                                new Vector3(-.43f,.327f,-.61f),new Vector3(.38f,-.706f,.52f));
                            var opening=Quaternion.Slerp(arm.hand.rotation,outboard,EaseBelt(.082f,.322f,u));
                            hold.turn=Quaternion.Slerp(opening,hold.turn,EaseBelt(.293f,FriendlyCarry.CatchStock,u));
                        }
                        else hold.turn=Quaternion.Slerp(arm.hand.rotation,hold.turn,t);
                        hold.load=hold.open=1-t;
                    }
                    if(t>0) JoinWeapon(right,hold);
                    return t;
                }
                rightCatch=Catch(true);
                leftCatch=Catch(false);
                // The shoulder has already eased into the current stance.
                // Keep sliding along the fore-end until it fits this frame.
                if((authored || carry<1) && leftCatch>0)
                    CradleSupport(leftCatch*(authored ? 1 : 1-carry));
            }
            else if(Gear.DrawingBlade && Gear.Blade && !sleeves[RightBlade ? 0 : 1].blade)
                JoinWeapon(RightBlade,BladeHold(Gear.Blade,RightBlade,Grasp.Edge,BladePressure));
            if(working) WorkTool();
            if(workDeck)
            {
                float brace=Mathf.Max(loading.Grip,loading.Push);
                if(brace>0)
                {
                    // The staff rests in the chocks now. Follow the deck
                    // pose at contact, easing back to the clip on release.
                    foreach(var arm in sleeves) arm.lead=false;
                    for(int i=0;i<torso.Length;i++) aimed[i]=torso[i].localRotation;
                    Gait.RestoreTorso(true);
                    var crouch=hips.parent.InverseTransformPoint(driverHips.position)+hipOffset;
                    hips.localPosition=Vector3.Lerp(hips.localPosition,crouch,brace);
                    ref readonly var pelvis=ref joints[0];
                    hips.rotation=Quaternion.Slerp(hips.rotation,pelvis.from.rotation*pelvis.offset,brace);
                    ref readonly var spine=ref joints[1];
                    spine.to.rotation=spine.from.rotation*spine.offset;
                    for(int i=0;i<torso.Length;i++)
                        torso[i].localRotation=Quaternion.Slerp(aimed[i],torso[i].localRotation,brace);
                }
                // Plant the boots after moving the pelvis. The rack and
                // muzzle are a stride apart, including during withdrawal.
                MakeRoomForShot();
                BraceForRecoil();
                if(authored && Motion.ServingGun) Motion.PlantBattery();
                else Gait.Serve(workDeck,workPost,loading);
                // The brace and recoil move the hips after the carry pass.
                // Re-seat both cases without advancing the grip a second time.
                Gear.FitBelt(clothes.Worn.ContainsKey("Coat"),authored ? Motion.Crouch : Gait.Crouch,loading.Across);
                // A rigid staff has two constraints. Obtain both from the
                // same pose before either elbow or wrist is solved.
                var ramRight=WorkGun(1);
                var ramLeft=WorkGun(-1);
                if(authored && brace==0 && (ramRight!=Vector3.zero || ramLeft!=Vector3.zero)) CounterReach();
                if(ramRight!=Vector3.zero) { sleeves[0].Join(ramRight,battery:workDeck); FreeArm(true); }
                if(ramLeft!=Vector3.zero) { sleeves[1].Join(ramLeft,battery:workDeck); FreeArm(false); }
                workDeck=null;
            }
            bool temporaryRight=false,temporaryLeft=false;
            if(lookout)
            {
                temporaryRight=true;
                temporaryLeft=Lookout(authored ? Motion.Crouch : Gait.Crouch);
            }
            else if(carrying)
            {
                temporaryRight=true;
                PoseTool(authored ? Motion.Crouch : Gait.Crouch);
            }
            if(!authored && gun && seated>0 && braceWeight<=0) FinishShoulder();
            if(authored && Motion.DrawingSteel) Motion.PassGuard();
            if(authored && Motion.Take(true,sleeves[0].hand,out var rightHold,
                Gear.Reaching && sleeves[0].active && Motion.BeltTransfer ? sleeves[0].hold : null))
            {
                JoinWeapon(true,rightHold);
                temporaryRight=true;
            }
            if(authored && Motion.Take(false,sleeves[1].hand,out var leftHold,
                Gear.Reaching && sleeves[1].active && Motion.TakingBottle ? sleeves[1].hold : null))
            {
                JoinWeapon(false,leftHold);
                temporaryLeft=true;
            }
            if(authored && sleeves[0].active)
                Motion.TakeStock(ref sleeves[0].target,ref sleeves[0].hold);
            if(sleeves[0].active && sleeves[0].blade) FitBlade(sleeves[0],torso[5]);
            if(sleeves[1].active && sleeves[1].blade) FitBlade(sleeves[1],torso[6]);
            // Keep the resting elbows tucked even at the peak of a running arm swing.
            if(authored && (!Gear.Reaching || Gear.Unslung<1))
                CounterReach();
            if(authored && Motion.Id==40) SeatGrapple();
            float bias=Gear.Reaching ? 1 : seated;
            float strike=authored && Motion.RifleGrip ? Motion.StockBlow : 0;
            float cycle=authored ? Motion.LoadRelief : 0;
            float unstrap=authored && Gear.Reaching && sleeves[0].active &&
                sleeves[0].hold.shape==HandShape.Carry ?
                EaseBelt(.161f,.34f,Gear.Unslung)*(1-EaseBelt(.486f,.728f,Gear.Unslung)) : 0;
            var chestAt=cycle+strike>0 ? Motion.ChestPoint : default;
            var faceAt=cycle+strike>0 ? Motion.FacePoint : default;
            var rightPlane=Vector3.Lerp(new Vector3(1,-.85f,-.35f),new Vector3(1.21f,-1,-1.13f),carry);
            rightPlane=Vector3.Lerp(rightPlane,new Vector3(.085f,-.41f,-1),unstrap);
            if(sleeves[0].active)
                sleeves[0].Join(bias<=0 ? default : transform.TransformDirection(rightPlane),
                    bias*rightCatch,strike,cycle,chestAt,faceAt,authored ? Motion.OpenElbow : 0,
                    authored ? transform.TransformDirection(Motion.RodDirection) : default,authored ? Motion.HighRod : 0,
                    authored && Motion.RifleGrip ? Motion : null,unstrap);
            if(sleeves[1].active)
                sleeves[1].Join(bias<=0 ? default : transform.TransformDirection(Vector3.Lerp(
                    new Vector3(-.18f,-1,-.23f),Gear.SupportElbow,carry)),bias*leftCatch,strike,cycle,chestAt,faceAt,
                    watch:authored && Motion.RifleGrip ? Motion : null,
                    battery:loadingPistol ? transform : null);
            FinishArms(sleeves[0].active || sleeves[0].joinedFrame==Time.frameCount,
                sleeves[1].active || sleeves[1].joinedFrame==Time.frameCount);
            if(authored) Motion.RecordGrip();
            // These grips are solved after locomotion and last for this frame only.
            if(Gear.Reaching || Gear.DrawingBlade && RightBlade || temporaryRight) FreeArm(true);
            if(Gear.Reaching || Gear.DrawingBlade && !RightBlade || working || temporaryLeft) FreeArm(false);
        }

        // The 02U skeleton has a different wrist origin from the movement rig.
        // Reach the actual shaft in deck space after the pose has been copied.
        GunLoading loading;
        Transform workDeck;
        Vector3 workPost;
        internal void AtGun(Transform deck,Vector3 post,in GunLoading pose)
        {
            workDeck=deck;
            workPost=post;
            loading=pose;
            Prime(pose.Match(deck));
        }

        // Give the charge room between the worker and the muzzle. Set the
        // weight on the outside boot and uncoil as the ball leaves the palm.
        void MakeRoomForShot()
        {
            float t=loading.Time;
            if(t<1.065f) return;
            float Ease(float start,float end)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));
            float load=Ease(1.065f,1.50f)-.76f*Ease(1.79f,2.30f)-.24f*Ease(2.30f,2.69f);
            var facing=workDeck.rotation*loading.Facing;
            var lift=workDeck.up;
            if(loading.Pirate && t>6.5f)
            {
                // Let the knees take the drop during runout. The base
                // stroke supplies most of the forward lean.
                var shoulder=Ease(6.705f,6.932f)-Ease(7.73f,7.95f);
                var side=facing*Vector3.right;
                torso[0].rotation=Quaternion.AngleAxis(10*shoulder,side)*torso[0].rotation;
                torso[3].rotation=Quaternion.AngleAxis(-5*shoulder,side)*torso[3].rotation;
                return;
            }
            // Clear the powder box and the hanging fuse on the way to the rack.
            if(loading.Pirate && t>2.32f && t<3.08f)
                hips.position-=facing*Vector3.forward*(.162f*(Ease(2.32f,2.58f)-Ease(2.657f,3.08f)));
            if(t>2.69f) return;
            hips.position+=load*(-.184f*(facing*Vector3.forward)+.019f*lift);
            // The default stance arrives more upright. Lean into the scoop
            // before the ball leaves the rack so the elbow can stay bent.
            float scoop=!Motion && loading.Pirate ? Ease(1.16f,1.395f)-Ease(1.445f,1.68f) : 0;
            var pitch=Quaternion.AngleAxis(-18.5f*load+13*scoop,facing*Vector3.right);
            torso[0].rotation=pitch*torso[0].rotation;
            torso[3].rotation=Quaternion.AngleAxis(12*load,facing*Vector3.right)*torso[3].rotation;
        }

        internal Vector3 ShaftContact(bool right)
        {
            var arm=sleeves[right ? 0 : 1];
            var shape=arm.hold.shape ?? HandShape.Load;
            var offset=shape.wrist;
            var basis=shape.turn;
            if(!right) { offset.x=-offset.x; basis.y=-basis.y; basis.z=-basis.z; }
            return arm.hand.position-arm.hand.rotation*Quaternion.Inverse(basis)*offset;
        }

        internal Vector3 PalmContact(bool right)
        {
            var s=sleeves[right ? 0 : 1];
            return s.hand.position+s.hand.rotation*s.pad;
        }

        Vector3 WorkGun(int sign)
        {
            bool right=sign>0;
            var arm=sleeves[right ? 0 : 1];
            bool lead=sign==-loading.Side;
            float t=loading.Time;
            float Ramp(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            float cup=lead ? 1-Ramp(2.32f,2.98f) : 0;
            float weight=lead ? Ramp(1.146f,GunLoading.Offer-.054f) : Ramp(2.32f,2.754f);
            weight*=1-Ramp(GunLoading.SetDown+.05f,GunLoading.SetDown+.178f);
            // Lift the reaching wrist over the near fall before scooping the ball.
            float guard=lead ? Ramp(.95f,1.24f)-Ramp(1.26f,1.51f) : 0;
            float loose=lead ? Ramp(2.32f,2.54f)-Ramp(2.68f,3.04f)
                             : Ramp(.76f,1.32f)-Ramp(2.52f,3.04f);
            float over=Ramp(6.55f,6.682f)-Ramp(6.764f,6.932f);
            if(weight<=0 && loading.Push<=0 && guard<=0 && loose<=0 && over<=0) return default;
            var axis=workDeck.rotation*loading.Axis;
            var along=axis*Vector3.forward*(-sign*loading.Side);
            var forward=workDeck.rotation*loading.Facing*Vector3.forward;
            var up=workDeck.up;
            // Use the posed shoulders, including the turn around the carriage.
            var outside=Vector3.ProjectOnPlane(arm.upper.position-sleeves[right ? 1 : 0].upper.position,up).normalized;
            var ahead=Vector3.Cross(outside,up)*sign;
            var low=outside*.56f-up-ahead*.26f;
            var bore=workDeck.rotation*loading.PushForward;
            var across=workDeck.rotation*loading.PushAxis*loading.Side;
            // The left hand closes over the shaft and the right scoops
            // underneath. Both thumbs point the same way along the staff.
            var approach=right ? -up : up;
            var facing=Quaternion.LookRotation(Vector3.ProjectOnPlane(forward-approach*.32f,along),right ? -along : along);
            var point=workDeck.TransformPoint(loading.Handle(sign));
            float open=1-Mathf.InverseLerp(GunLoading.OpenHand,100,loading.Fingers(sign));
            point+=approach*(.055f*open+.085f*(1-weight));
            // Fit the 48 mm rammer until the palm switches to the heave.
            var grip=HandHold.Wrapped(point,facing,right,loading.Push>0 ? HandShape.Load : HandShape.Staff);
            if(weight>0 && cup<1)
            {
                var aligned=grip;
                arm.RollOnShaft(ref aligned,point,along,-up);
                float roll=Ramp(2.806f,3.029f)-Ramp(6.50f,6.67f);
                grip.wrist=Vector3.Lerp(grip.wrist,aligned.wrist,roll);
                grip.turn=Quaternion.Slerp(grip.turn,aligned.turn,roll);
            }
            float release=Ramp(GunLoading.SetDown,GunLoading.SetDown+.053f);
            grip.open=Mathf.Max(.82f*open,.95f*release);
            grip.staff=Ramp(2.86f,3.135f)-Ramp(6.559f,6.647f);
            if(cup>0)
            {
                var ball=workDeck.TransformPoint(loading.Ball);
                var under=Quaternion.LookRotation(forward+up*.06f,-along);
                var lift=HandHold.Wrapped(ball,under,right,HandShape.Shot);
                // Aim the hand and forearm together around the shot center.
                // The elbow follows the cup as it moves past the muzzle.
                var previous=arm.centre;
                arm.centre=ball;
                arm.TakeAtPoint(ref lift,1,low);
                arm.centre=previous;
                grip.wrist=Vector3.Lerp(grip.wrist,lift.wrist,cup);
                grip.turn=Quaternion.Slerp(grip.turn,lift.turn,cup);
                // Roll out of the cup with loose fingers before taking the staff.
                if(cup>=.50f) { grip.shape=HandShape.Shot; grip.load=0; }
                grip.open=Mathf.Lerp(grip.open,0,cup)+.6f*4*cup*(1-cup);
                grip.open=Mathf.Clamp01(grip.open);
            }
            grip.wrist=Vector3.Lerp(arm.hand.position+up*(.185f*guard),grip.wrist,weight);
            if(loading.Pirate)
            {
                // Clear the chocks on the way in and out. The lower
                // hand travels around the near side before turning up.
                var clear=right ? across : up;
                grip.wrist+=clear*.023f*(Ramp(2.56f,2.787f)-Ramp(2.889f,3.133f));
                grip.wrist+=(across*(lead ? .043f : .008f)+clear*.031f)*
                    (Ramp(2.806f,3.004f)-Ramp(3.139f,3.31f));
                grip.wrist+=(across*(lead ? .019f : .023f)+clear*(lead ? .049f : .012f))*
                    (Ramp(6.5f,6.558f)-Ramp(6.573f,6.65f));
            }
            grip.turn=Quaternion.Slerp(arm.hand.rotation,grip.turn,weight);
            // Carry the loose hand in front of the ribs. Once the ball is seated,
            // withdraw the other hand on its own side on the way to the rack.
            if(loose>0)
            {
                var rest=arm.upper.position+ahead*.225f+outside*.045f-up*.208f;
                grip.wrist=Vector3.Lerp(grip.wrist,rest,loose);
                var free=Quaternion.LookRotation(-approach-outside*.4f,ahead)*Quaternion.Inverse(arm.palmFrame);
                grip.turn=Quaternion.Slerp(grip.turn,free,loose);
                // Keep the cupping hand in front of the muzzle until it
                // has cleared the rim on the way back to the rack.
                if(lead)
                {
                    grip.wrist+=bore*(.09f*(Ramp(2.33f,2.43f)-Ramp(2.46f,2.61f)))
                        +across*(.15f*(Ramp(2.32f,2.48f)-Ramp(2.52f,2.79f)));
                }
            }
            if(over>0)
            {
                // Let both hands clear the chocks before coming over the axle.
                var free=arm.upper.position+ahead*.174f+outside*.05f-up*.251f;
                grip.wrist=Vector3.Lerp(grip.wrist,free,over);
                var releaseTurn=right ? Quaternion.LookRotation(-outside,ahead) : Quaternion.LookRotation(-up,bore-.4f*across);
                grip.turn=Quaternion.Slerp(grip.turn,releaseTurn*Quaternion.Inverse(arm.palmFrame),over);
            }
            grip.open=Mathf.Lerp(1,grip.open,weight);
            if(loading.Push>0)
            {
                var cheek=workDeck.TransformPoint(loading.Cheek(sign));
                // On a horizontal cheek, turn the fingers toward the contact
                // from each shoulder. Leave room outside the ribs for the elbow.
                var reachAcross=Vector3.ProjectOnPlane(cheek-arm.upper.position,up).normalized-outside*.45f;
                var palm=loading.Pirate ? Quaternion.LookRotation(bore*.19f-up,reachAcross) :
                    Quaternion.LookRotation(bore+up*(lead ? .43f : .98f),cheek-arm.upper.position);
                if(arm.tool)
                {
                    // Preserve the spread thumb and pressure fingers of
                    // this heave, including the mirror on the other cheek.
                    grip.authored=loading.Push;
                }
                else if(loading.Pirate) grip.press=loading.Push;
                var rotation=palm*Quaternion.Inverse(arm.palmFrame);
                var wrist=cheek-rotation*arm.pad;
                float push=loading.Push;
                // Round the wheel with the low hand before the palm settles.
                bool overWheel=lead && loading.Pirate;
                float arcWidth=overWheel ? .022f : lead ? .012f : .05f;
                var arc=outside*arcWidth+up*(overWheel ? .085f : .076f);
                grip.wrist=Vector3.Lerp(grip.wrist,wrist,push)+arc*(4*push*(1-push));
                grip.turn=Quaternion.Slerp(grip.turn,rotation,push);
                grip.open=Mathf.Lerp(grip.open,1,push);
            }
            // Keep a free reach inside the sleeve's span on the first
            // approach to the shot and while stepping away from the staff.
            if((weight<1 || t<GunLoading.Offer || t>2.33f && t<3.36f || t>6.5f) && loading.Push<1)
            {
                var reach=grip.wrist-arm.upper.position;
                float length=Vector3.Distance(arm.upper.position,arm.fore.position)+
                    Vector3.Distance(arm.fore.position,arm.hand.position);
                grip.wrist=arm.upper.position+Vector3.ClampMagnitude(reach,length);
            }
            JoinWeapon(right,grip);
            // Fold the leading elbow back towards the butt as the hands
            // cross the muzzle. Apply the bend to the visible arm after retargeting.
            float tuck=lead ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(.34f,.91f,loading.Drive)) : 0;
            var pole=-forward*(.79f-.33f*tuck)-up*(.53f+.36f*tuck)
                +transform.right*(sign*Mathf.Lerp(.67f,-.73f,tuck));
            // The lower naval riser sits beside the breech button.
            if(!loading.Pirate && lead && loading.Push>0)
                pole+=Vector3.Cross(up,bore)*(.84f*loading.Side*loading.Push);
            var fingers=grip.turn*arm.palmFrame*Vector3.up;
            var straight=grip.wrist-fingers*Vector3.Distance(arm.hand.position,arm.fore.position);
            var bend=straight-arm.upper.position;
            pole=Vector3.Lerp(pole.normalized,bend.normalized,weight*(1-loading.Push));
            pole=Vector3.Lerp(pole,low,Mathf.Max(loose,over));
            if(loading.Pirate) pole=Vector3.Lerp(pole,outside*1.6f-up-ahead*.3f,loading.Push);
            // A square wrist on the underhand grip can draw the elbow
            // through the ribs as the rammer swings across the chest.
            // Orbit the elbow about the shoulder-to-wrist line, keeping
            // the grip fixed and leaving the deep tamp alone.
            float turnOut=right ? 48f*grip.staff*Mathf.SmoothStep(0,1,
                Mathf.InverseLerp(.035f,.175f,-Vector3.Dot(bend,outside))) : 0;
            if(!arm.tool || turnOut>0)
            {
                float engaged=Mathf.Clamp01(weight+guard+loose+over+loading.Push);
                arm.Join(pole,engaged,elbowTurn:turnOut,
                    relaxed:engaged*(1-loading.Push)*(1-weight),battery:workDeck);
                FreeArm(right);
                return default;
            }
            return pole;
        }

        internal float ContactError(bool right)
        {
            var s=sleeves[right ? 0 : 1];
            return s.active ? s.Gap : 0;
        }
        internal Vector3 PalmAxis(bool right) => sleeves[right ? 0 : 1].hand.up;
        internal Vector3 PalmAt(bool right) => sleeves[right ? 0 : 1].hand.position;

        // Keep separate baked meshes for simultaneous ship inspection draws.
        // A second figure can be rendered in the same command buffer as the first.
        static JackalRig mannequin;
        static readonly Dictionary<int,JackalPortrait> portraits=new();
        sealed class JackalPortrait
        {
            internal ulong Attire=ulong.MaxValue;
            internal int Capacity=-1;
            internal readonly List<(Mesh mesh,Texture texture,Color tint)> parts=new();
        }

        internal static void Inspect(ulong attire,int face,Matrix4x4 model,CommandBuffer draw,
            Material shader,MaterialPropertyBlock props,ushort strap=0)
        {
            if(!mannequin)
            {
                mannequin=Spawn();
                mannequin.gameObject.name="Wardrobe inspection";
                var bones=mannequin.clothes.Surface.bones.ToDictionary(b=>b.name);
                mannequin.Gear=new FriendlyCarry(mannequin.transform,bones["Hips"],bones["UpperChest"],bones["RightUpperArm"],bones["LeftLowerLeg"]);
                foreach(string side in new[]{"Left","Right"})
                {
                    var arm=bones[side+"UpperArm"];
                    var fore=bones[side+"LowerArm"];
                    float sign=Mathf.Sign(arm.position.x);
                    arm.rotation=Quaternion.FromToRotation(fore.position-arm.position,
                        new Vector3(.29f*sign,-1,0))*arm.rotation;
                    fore.rotation=Quaternion.AngleAxis(-9,Vector3.right)*fore.rotation;
                }
                mannequin.gameObject.SetActive(false);
            }
            if(!portraits.TryGetValue(face,out var portrait)) portraits.Add(face,portrait=new JackalPortrait());
            // Cache the clothes and leather by cut. The weapons are drawn separately
            // so drawing or changing a pistol doesn't rebake every garment.
            int count=strap&7;
            mannequin.gameObject.SetActive(true);
            mannequin.Wear(attire,face);
            mannequin.Gear.Pose(false,mannequin.clothes.Worn.ContainsKey("Coat"),0,count>0);
            attire&=WeaponKit.Clothes;
            mannequin.ShowStrap(strap);
            if(portrait.Attire!=attire || portrait.Capacity!=count)
            {
                foreach(var part in portrait.parts) Destroy(part.mesh);
                portrait.parts.Clear();
                void Bake(SkinnedMeshRenderer r)
                {
                    if(!r.enabled || r.forceRenderingOff) return;
                    var mesh=new Mesh {name="Wardrobe preview "+r.name,hideFlags=HideFlags.DontSave};
                    r.BakeMesh(mesh,false);
                    // BakeMesh(false) yields metres. These FBX renderers have a 100x unit conversion.
                    var matrix=Matrix4x4.TRS(r.transform.position,r.transform.rotation,Vector3.one);
                    var points=mesh.vertices;var normals=mesh.normals;
                    for(int i=0;i<points.Length;i++)
                    {
                        points[i]=matrix.MultiplyPoint3x4(points[i]);
                        normals[i]=matrix.MultiplyVector(normals[i]);
                    }
                    mesh.vertices=points;mesh.normals=normals;
                    mesh.RecalculateBounds();
                    if(r==mannequin.clothes.Surface && (mesh.bounds.size.y<1.4f || mesh.bounds.size.y>2.1f))
                        Debug.LogError("Wardrobe portrait outside inspection scale "+mesh.bounds);
                    portrait.parts.Add((mesh,r.sharedMaterial.GetTexture("_BaseMap"),
                        r==mannequin.sling?.Leather ? r.sharedMaterial.GetColor("_BaseColor") : Color.white));
                }
                foreach(var r in mannequin.Parts.Values) Bake(r);
                if(count>0) Bake(mannequin.sling.Leather);
                portrait.Attire=attire;
                portrait.Capacity=count;
            }
            foreach(var piece in portrait.parts)
            {
                props.SetVector("_Paint",piece.tint);
                props.SetTexture("_MainTex",piece.texture);
                draw.DrawMesh(piece.mesh,model,shader,0,0,props);
            }
            props.SetVector("_Paint",Color.white);
            props.SetFloat("_Saddlery",1);
            foreach(var item in mannequin.GetComponentsInChildren<PG.Enemy1710.EnemyWeapon>())
            {
                foreach(var piece in item.parts)
                {
                    var paint=piece.GetComponent<MeshRenderer>().sharedMaterial;
                    var grain=paint.GetTexture("_Grain");
                    props.SetTexture("_MainTex",grain ? grain : Texture2D.whiteTexture);
                    draw.DrawMesh(piece.sharedMesh,model*piece.transform.localToWorldMatrix,shader,0,0,props);
                }
            }
            props.SetFloat("_Saddlery",0);
            mannequin.Gear.Inspect(model,draw,shader,props);
            props.SetVector("_Paint",Color.white);
            props.SetTexture("_MainTex",Texture2D.whiteTexture);
            mannequin.gameObject.SetActive(false);
        }
    }
}
