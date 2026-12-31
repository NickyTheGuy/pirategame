using System.Collections.Generic;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // The visible decks can lag the two simulation poses differently.
        // Read the nearby *displayed* bodies for the last inches of a guard.
        // These figures are never consulted to resolve a hit or damage.
        internal void Cover(VoyageMotion body,bool navy)
        {
            if(!fight.Bridged) return;
            float now=SailingSnapshot.Seconds;
            if(navy)
            {
                for(int i=0;i<Watch.Poses.Length;i++)
                {
                    ref var hand=ref Watch.Poses[i];
                    if(hand.Recruit==0 || hand.Health.Disabled || !Cutting(hand.Action)) continue;
                    body.Incoming(displayHands.Body(i),hand.Action,now-hand.ActionStart);
                }
                foreach(var player in crew.Values)
                {
                    if(player.Health.Disabled || player.Weapon.Thrust<=0) continue;
                    bool sword=Stack.IsCutlass(player.Weapon.Kind);
                    float until=player.Weapon.Thrust-(sword ? CutSeconds-CutContact : ThrustSeconds-ContactDelay);
                    var toward=Quaternion.Euler(0,player.Pose.Yaw,0)*Vector3.forward;
                    body.Incoming(player.Pose.Feet,toward,until,sword ? 1.893f : 2.32f);
                }
                return;
            }
            var guns=GetComponent<GunView>();
            if(!guns) return;
            var hands=Range.Watch[fight.Ship];
            for(int i=0;i<hands.Length;i++)
            {
                ref var guard=ref hands[i];
                if(guard.Health.Disabled || !(Cutting(guard.Action) || Stabbing(guard.Action))) continue;
                body.Incoming(guns.WatchModel(fight.Ship,i),guard.Action,now-guard.ActionStart);
            }
        }

        // Read the raised guard on the incoming line during the last
        // part of a swing. A player may still let go or step away. Only
        // the separate combat cue can turn this approach into a bind.
        internal bool ReadGuard(Transform source,float distance,out Vector3 at)
        {
            at=default;
            if(!fight.Bridged) return false;
            float best=0;
            foreach(var pair in crew)
            {
                var player=pair.Value;
                if(player.Health.Disabled || !player.Weapon.Guarding ||
                    player.Display is not { Visible:true } held) continue;
                var toward=Vector3.ProjectOnPlane(player.Pose.Feet-source.position,Vector3.up);
                float gap=toward.magnitude;
                if(gap<.47f || gap>distance) continue;
                toward/=gap;
                float ready=Vector3.Dot(toward,source.forward);
                var facing=Quaternion.Euler(0,player.Pose.Yaw,0)*Vector3.forward;
                if(ready<.816f || Vector3.Dot(-toward,facing)<.55f) continue;
                float score=ready-.12f*gap;
                if(score<=best) continue;
                var mark=held.GuardPoint(Stack.IsCutlass(player.Weapon.Kind) && player.Weapon.Remaining>0);
                float height=Vector3.Dot(source.up,mark-source.position);
                if(height<.725f || height>1.92f) continue;
                at=mark;
                best=score;
            }
            return best>0;
        }

        // A defender can close the last foot during the warning. Shorten
        // only the approaching diagonal on the side that now has a body
        // inside the basket. Never predict damage or snap to an opponent.
        internal float InsideMeasure(Transform source)
        {
            if(!fight.Bridged) return 0;
            var guns=GetComponent<GunView>();
            if(!guns) return 0;
            var guards=Range.Watch[fight.Ship];
            float fold=0;
            for(int i=0;i<guards.Length;i++)
            {
                if(guards[i].Health.Disabled) continue;
                var target=guns.WatchModel(fight.Ship,i);
                if(!target?.Root) continue;
                var d=target.Root.position-source.position;
                if(d.sqrMagnitude>1.36f) continue;
                var local=Quaternion.Inverse(source.rotation)*d;
                if(local.z<.38f || Mathf.Abs(local.y)>.38f) continue;
                float across=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.53f,.22f,Mathf.Abs(local.x)));
                fold=Mathf.Max(fold,Mathf.Clamp(.949f-local.z,0,.143f)*across);
            }
            return fold;
        }

        internal void Neighbours(VoyageMotion owner,bool navy,bool passing=false)
        {
            if(!fight.Bridged) return;
            if(navy)
            {
                var guns=GetComponent<GunView>();
                if(!guns) return;
                int count=Range.Watch[fight.Ship].Length;
                for(int j=0;j<count;j++) owner.See(guns.WatchModel(fight.Ship,j));
                // An opponent passing the captain should turn a loose
                // point away from the face. Leave aimed shots, attacks
                // and actual parries on their own line.
                if(passing && eyes && crew.TryGetValue(LocalId,out var captain) &&
                    ((eyes.transform.position-captain.Pose.Eye).sqrMagnitude<.25f ||
                    captain.Health.Disabled && (eyes.transform.position-captain.Pose.Feet).sqrMagnitude<4))
                    owner.PassEye(eyes.transform.position);
                return;
            }
            for(int j=0;j<Watch.Poses.Length;j++)
                if(Watch.Poses[j].Recruit!=0) owner.See(displayHands.Body(j));
            foreach(var pair in crew)
            {
                var player=pair.Value;
                // The first-person model can be hidden. Guard the captain's
                // actual eye and chest in the same space as the visible crew.
                if(pair.Key!=LocalId) owner.See(player.Figure?.Rig,true);
                else if(!player.Health.Disabled)
                {
                    var head=player.Pose.Eye;
                    if(eyes && (eyes.transform.position-head).sqrMagnitude<.25f)
                        head=eyes.transform.position;
                    var forward=Quaternion.Euler(0,player.Pose.Yaw,0)*Vector3.forward;
                    owner.SeeCaptain(player.Pose.Feet,head,forward);
                    if(player.Weapon.Guarding && player.Display is { Visible:true } held)
                        owner.PassBasket(held.GuardBasket);
                }
                else if(eyes && (eyes.transform.position-player.Pose.Feet).sqrMagnitude<4)
                {
                    // The view is still live after the captain goes down.
                    // Keep passing blades out of it while the crew closes.
                    owner.PassEye(eyes.transform.position);
                }
            }
        }
    }
}

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        int strikeFrame=-1;
        float strikeStart, sampleAge;
        float StrikeStart(float start,float now,float dt)
        {
            // The hull runs a few samples behind the action clock. A parry
            // arrives on the action clock, so let the wrist get there on
            // that same beat. Interpolate the 50 Hz samples between ticks.
            float present=HomeDeck.SailingSnapshot.Seconds;
            float age=Mathf.Max(0,Mathf.Clamp(present,now,now+.15f)-start);
            if(strikeFrame==Time.frameCount-1 && strikeStart==start)
                age=Mathf.Clamp(sampleAge+dt,age,age+Time.fixedDeltaTime*.82f);
            strikeFrame=Time.frameCount;
            strikeStart=start;
            sampleAge=age;
            return now-age;
        }

        internal Vector2 CloseBind(Vector3 right,Vector3 up,PirateModel defender)
        {
            FindEdge();
            var edgePoint=edgeTip && edgeBase ? Vector3.Lerp(edgeBase.position,edgeTip.position,.47f)-Root.position :
                Root.right*.21f+up*1.34f;
            float across=Vector3.Dot(right,edgePoint);
            // A close backcut comes in from the left. Its centre can
            // cross the line just before contact while the fore-end is
            // still braced on that side. Meet the offered wood through
            // the approach and the bind, until the blade is clearly past.
            if(across>0 && across<.15f && lastSwing==TaskAtSea.Backcut &&
                !uniform && defender.uniform && defender.MusketDrawn)
            {
                defender.FindEdge();
                if(defender.edgeTip)
                {
                    var rest=Vector3.Lerp(defender.musket.position,defender.edgeTip.position,.25f);
                    // When the two sides are nearly even, favour the
                    // blade that is already coming through the cut.
                    across+=.75f*Vector3.Dot(right,rest-Root.position);
                }
            }
            float side=Mathf.Sign(across);
            float height=Mathf.Clamp(Vector3.Dot(up,edgePoint),1.168f,1.48f);
            return new Vector2(side,height);
        }

        internal Vector3 StrongOfGuard(Vector3 mark,float drift)
        {
            FindEdge();
            if(!BladeDrawn)
            {
                // An infantry guard receives the cut along the fore-end
                // and barrel. The stock behind the trigger is not a guard.
                if(!stock || !stock.gameObject.activeInHierarchy || !edgeTip) return mark;
                var along=edgeTip.position-stock.position;
                float place=Vector3.Dot(mark-stock.position,along)/Mathf.Max(.0001f,along.sqrMagnitude);
                var catchAt=stock.position+along*Mathf.Clamp(place,.16f,.82f);
                return Vector3.MoveTowards(mark,catchAt,drift);
            }
            if(!edgeBase || !edgeTip || !edgeTip.gameObject.activeInHierarchy) return mark;
            // Pick a place on the blade that is already covering this
            // side. A guard may lead the authoritative hull in a turn.
            var baseAt=edgeBase.position;
            var span=edgeTip.position-baseAt;
            float u=Vector3.Dot(mark-baseAt,span)/Mathf.Max(.0001f,span.sqrMagnitude);
            var near=baseAt+span*Mathf.Clamp(u,.06f,.85f);
            return Vector3.MoveTowards(mark,near,drift);
        }

        internal Vector3 MeetStock(Vector3 mark)
        {
            // In close quarters the last few inches of the heel continue
            // into the block. A point chosen on the other side of the lock
            // would spin the whole barrel around the trigger in one frame.
            if(lastSwing==TaskAtSea.ButtStrike && stock && stock.gameObject.activeInHierarchy &&
                stockEnd && (stockEnd.position-mark).sqrMagnitude<.86f*.86f)
                return Vector3.MoveTowards(stockEnd.position,mark,.116f);
            if(lastSwing is TaskAtSea.Thrust or TaskAtSea.LowThrust && edgeBase && edgeTip)
            {
                var steel=edgeTip.position-edgeBase.position;
                float part=Vector3.Dot(mark-edgeBase.position,steel)/Mathf.Max(.001f,steel.sqrMagnitude);
                var at=edgeBase.position+steel*Mathf.Clamp(part,.07f,.97f);
                if((at-mark).sqrMagnitude<.72f*.72f)
                    return Vector3.MoveTowards(mark,at,Mathf.Min(.166f,(mark-at).magnitude*.48f));
            }
            return mark;
        }

        internal void DrawInAxe(TaskAtSea task,float age,float distance)
        {
            if(!edge || !blade || !uniform || !uniform.Held || uniform.Held.family!="Axe" ||
                !DeckSession.Cutting(task) || distance<.1f || distance>=1.19f) return;
            float hit=DeckSession.ContactTime(task);
            float t=Impact.PoseAge(age,hit);
            float check=Ease(t,hit-.29f,hit-.025f)*(1-Ease(t,hit+.056f,hit+.248f));
            float shorten=Mathf.Clamp(1.139f-distance,0,.284f);
            blade.position-=Root.forward*(shorten*check);
        }

        internal void CheckSteel(VoyageMotion body,TaskAtSea action,float age)
        {
            if(!HomeDeck || !HomeDeck.ActionAboard.Bridged) return;
            bool longArm=uniform && !edge && musket && stock && stock.gameObject.activeInHierarchy;
            if(!longArm && !BladeDrawn) return;
            FindEdge();
            if(!edgeTip || !edgeBase) return;
            var grip=longArm ? stock : blade;
            var basePoint=longArm && stockEnd ? stockEnd : edgeBase;
            bool combat=Fighting(action) || action==TaskAtSea.Rise || uniform && BladeDrawn ||
                longArm && action==TaskAtSea.Walk;
            if(body.WatchSteel(grip,basePoint,edgeBase,edgeTip,longArm,action,age,combat) && uniform)
                SeatWatchHands(0,0);
        }
    }

    internal sealed partial class VoyageMotion
    {
        readonly struct GuardVolume
        {
            internal readonly Vector3 centre;
            internal readonly float radius;
            internal readonly bool owner,loadingElbow;
            internal GuardVolume(Vector3 c,float r,bool self,bool loading=false)
            { centre=c; radius=r; owner=self; loadingElbow=loading; }
        }
        readonly List<GuardVolume> limits=new(64);
        float highGuard;
        int guardedAt=-10;
        Quaternion checkedTurn=Quaternion.identity;
        Vector3 checkedShift;
        Transform previousSteel;
        Vector3 lastPosition;
        Quaternion lastTurn;

        internal void PassBasket(Vector3 basket)
        {
            if((basket-root.position).sqrMagnitude<2.6f*2.6f)
                limits.Add(new GuardVolume(basket,.181f,false));
        }

        Vector3 passingEye;
        int eyeAt=-5;
        Quaternion previousStep=Quaternion.identity;
        int freeGuardFrame=-5;

        internal void PassEye(Vector3 eye)
        {
            if((eye-root.position).sqrMagnitude>=3*3) return;
            passingEye=eye;
            eyeAt=Time.frameCount;
            limits.Add(new GuardVolume(eye,.291f,false));
        }

        internal void SeeCaptain(Vector3 feet,Vector3 eye,Vector3 forward)
        {
            if((feet-root.position).sqrMagnitude>2.56f*2.56f) return;
            limits.Add(new GuardVolume(eye,.235f,false));
            // The captain also occupies the space in front of the eyes
            // with the sword hand. Let a raised guard pass to either side.
            limits.Add(new GuardVolume(eye+forward*.193f,.211f,false));
            limits.Add(new GuardVolume(eye+forward*.397f,.176f,false));
            limits.Add(new GuardVolume(eye+forward*.363f-Vector3.up*.194f,.157f,false));
            limits.Add(new GuardVolume(Vector3.Lerp(feet,eye,.849f),.224f,false));
            limits.Add(new GuardVolume(Vector3.Lerp(feet,eye,.65f),.216f,false));
            limits.Add(new GuardVolume(Vector3.Lerp(feet,eye,.46f),.207f,false));
        }

        internal void See(PirateModel other,bool player=false)
        {
            if(other==null || other==model || !other.Root || !other.Root.gameObject.activeInHierarchy ||
                (other.Root.position-root.position).sqrMagnitude>2.56f*2.56f) return;
            var body=other.Wardrobe?.Motion;
            if(!body || !body.chest) return;
            Surround(body,false);
            if(!player) return;
            // A fellow captain can trade away the coat or hat separately.
            // Only allow for the brim and sash on the formal pieces worn.
            var suit=other.Wardrobe.Attire;
            if(((int)suit&15) is 1 or 10)
                limits.Add(new GuardVolume(body.neck.position+body.root.up*.245f,.289f,false));
            if(((int)(suit>>4)&15) is 1 or 10)
                limits.Add(new GuardVolume(Vector3.Lerp(body.hips.position,body.chest.position,.43f),.263f,false));
        }

        void Surround(VoyageMotion body,bool self)
        {
            var up=body.root.up;
            Vector3 cap=body.head.position+up*.062f+body.root.forward*.026f;
            var shoulder=body.chest.position;
            var seat=body.hips.position;
            void Sphere(Vector3 p,float r)=>limits.Add(new GuardVolume(p,r,self));
            Sphere(cap,self ? .167f : .198f);
            Sphere(body.head.position+up*.026f+body.root.forward*.086f,self ? .147f : .166f);
            Sphere(body.neck.position+up*.066f,self ? .146f : .165f);
            Sphere(shoulder,self ? .168f : .202f);
            Sphere(Vector3.Lerp(shoulder,seat,.45f),self ? .157f : .20f);
            Sphere(seat,self ? .151f : .188f);
            // A raised free arm can cross the middle of the owner's own
            // guard. Include both spans, especially the cuff above the hand.
            void Arm(string upper,string lower,string hand)
            {
                var a=body.map[upper].position;
                var b=body.map[lower].position;
                var c=body.map[hand].position;
                Sphere(a,.116f);
                if(!self) Sphere(Vector3.Lerp(shoulder,a,.58f),.148f);
                Sphere(Vector3.Lerp(a,b,.49f),.102f);
                limits.Add(new GuardVolume(b,.095f,self,body.action==TaskAtSea.LoadMusket));
                if(!self && body.elbowAtFrame==Time.frameCount-1 && !model.Contact.Fresh &&
                    (DeckSession.Cutting(action) || DeckSession.Stabbing(action) || action is TaskAtSea.Fence or TaskAtSea.Block))
                {
                    var lead=lower=="LeftLowerArm" ? body.leftLead : body.rightLead;
                    if(lead.sqrMagnitude>.000196f) Sphere(b+lead,.109f);
                }
                Sphere(Vector3.Lerp(b,c,.45f),.085f);
                Sphere(Vector3.Lerp(b,c,.78f),.08f);
                Sphere(c,.085f);
                // A half-open hand reaches well past its wrist, especially
                // when the off arm comes out to steady a dodge.
                if(!self) Sphere(c+body.map[hand].up*.079f,.071f);
            }
            if(!self || body.model.BladeDrawn) Arm("LeftUpperArm","LeftLowerArm","LeftHand");
            if(self) return;
            Arm("RightUpperArm","RightLowerArm","RightHand");
            void Thigh(string top,string lower)
            {
                var knee=body.map[lower].position;
                Sphere(Vector3.Lerp(seat,knee,.72f),.134f);
                // The knee can swing sideways while the hip stays back.
                // Follow the outside of the trousers along the actual leg.
                Sphere(Vector3.Lerp(body.map[top].position,knee,.36f),.137f);
            }
            Thigh("LeftUpperLeg","LeftLowerLeg");
            Thigh("RightUpperLeg","RightLowerLeg");
        }

        int steelAt=-10;
        TaskAtSea priorGuard;
        float inReady;
        float takingStock;
        bool leftCharge;
        Quaternion chargeTurn;
        Vector3 chargePosition;

        internal void TakeStock(ref Vector3 wrist,ref HandHold hold)
        {
            if(steelAt!=Time.frameCount || !leftCharge || reload>0 || !root.parent || !RifleGrip) return;
            float reach=Ramp(0,.162f,takingStock);
            if(SeatTrigger(ref wrist,ref hold)) return;
            var origin=root.position+root.parent.rotation*chargePosition;
            var fan=root.rotation*new Vector3(.084f,.013f,.024f);
            wrist=Vector3.Lerp(origin,wrist,reach)+fan*(4*reach*(1-reach));
            hold.turn=Quaternion.Slerp(root.parent.rotation*chargeTurn,hold.turn,reach);
            hold.open=Mathf.Max(hold.open,Ramp(.04f,.31f,reach)*Ramp(.982f,.513f,reach));
        }
        internal void RememberSteel(Transform grip)
        {
            if(!grip || !root || !root.parent) return;
            var inv=Quaternion.Inverse(root.parent.rotation);
            lastPosition=inv*(grip.position-root.position);
            lastTurn=inv*grip.rotation;
            previousSteel=grip;
            steelAt=Time.frameCount;
            highGuard=0;
            checkedTurn=Quaternion.identity;
            checkedShift=Vector3.zero;
        }

        // Later members of a file can still carry the preceding pose
        // while this weapon is being drawn. Lead a moving elbow by one
        // sample when the owner has yet to be fitted in this frame.
        int elbowAtFrame=-10;
        Vector3 lastLeftElbow,lastRightElbow,leftLead,rightLead;

        void ReadElbows()
        {
            var l=map["LeftLowerArm"].position;
            var r=map["RightLowerArm"].position;
            if(elbowAtFrame==Time.frameCount-1)
            {
                leftLead=Vector3.ClampMagnitude(l-lastLeftElbow,.116f);
                rightLead=Vector3.ClampMagnitude(r-lastRightElbow,.116f);
            }
            else leftLead=rightLead=Vector3.zero;
            lastLeftElbow=l;
            lastRightElbow=r;
            elbowAtFrame=Time.frameCount;
        }

        int cantFrame=-5;
        float cant;
        Quaternion uncant;
        // Give the wrist room on a high or cross-body guard by turning
        // the lock with the palms. Pivot around the line to the bayonet
        // so a held blade stays at the same point on the fore-end.
        Quaternion EaseWrist(Quaternion pose,Vector3 origin,Vector3 toPoint)
        {
            if(Observer || !model.Kit || reload>0 || draw<.91f || StockBlow>0 ||
                uprightSample>=serial-1 || action is not (TaskAtSea.Block or TaskAtSea.Fence) ||
                toPoint.sqrMagnitude<.25f) return pose;
            var grip=HandShape.Musket;
            var reach=origin+pose*grip.wrist-map["RightUpperArm"].position;
            var palm=pose*grip.turn*Vector3.up;
            float span=reach.magnitude;
            // Subtract the bend available at the elbow. Centred grips
            // and downward strokes keep their original presentation.
            float excess=Vector3.Angle(palm,reach)-Mathf.Acos(Mathf.Clamp01(span/.475f))*Mathf.Rad2Deg;
            float pressure=Ramp(39,72,excess);
            float cross=Ramp(.24f,.55f,Vector3.Dot(-root.right,toPoint.normalized));
            float target=23*pressure*cross*(action==TaskAtSea.Fence ? 1 : Ramp(.43f,.365f,span));
            float prior=cantFrame==Time.frameCount-1 ? cant : 0;
            cant=Mathf.MoveTowards(prior,target,dt*311);
            if(cant<.001f) return pose;
            cantFrame=Time.frameCount;
            var roll=Quaternion.AngleAxis(cant,toPoint);
            uncant=Quaternion.Inverse(roll);
            return roll*pose;
        }

        internal void RecordGrip()
        {
            if(steelAt!=Time.frameCount || !previousSteel || !root.parent) return;
            ReadElbows();
            // Count the small adjustment made by the shoulder and hand
            // fit when leaving a reload or drawing up into a guard.
            var inv=Quaternion.Inverse(root.parent.rotation);
            lastPosition=inv*(previousSteel.position-root.position);
            // Keep the extra roll out of the next blade approach.
            lastTurn=inv*(cantFrame==Time.frameCount ? uncant*previousSteel.rotation : previousSteel.rotation);
            if(reload>0 && RifleGrip)
            {
                var hand=map["RightHand"];
                chargePosition=inv*ChargeOrigin(hand.position);
                chargeTurn=inv*hand.rotation;
                takingStock=0;
                leftCharge=true;
            }
        }

        Quaternion elbowGuard=Quaternion.identity;
        int elbowGuardFrame=-10;

        int elbowSweep=-10;
        Vector3 elbowPoint,elbowBase;

        // On the way into the last two steps the forearm may turn faster
        // than the root. Test the actual arc of the three joints together.
        // A pivot at the elbow alone misses the last handspan of the edge.
        Quaternion ApproachGuard(Transform shoulder,Transform elbow,Transform wrist,
            Transform heel,Transform tip,Quaternion desired,float step)
        {
            var basis=root.rotation;
            var inverse=Quaternion.Inverse(basis);
            var origin=root.position;
            var deck=root.parent.rotation;
            var target=basis*desired*inverse;
            var held=basis*elbowGuard*inverse;
            bool follow=elbowSweep==Time.frameCount-1;
            var lastHeel=origin+deck*elbowBase;
            var lastTip=origin+deck*elbowPoint;
            var top=shoulder.position;
            var middle=elbow.position;
            var end=wrist.position;
            var foot=heel.position;
            var point=tip.position;
            var invSpan=1/Mathf.Max(.001f,(point-foot).sqrMagnitude);
            float best=float.PositiveInfinity;
            var take=target;
            var baseAt=foot;
            var tipAt=point;
            float Cost(Quaternion candidate)
            {
                var q1=Quaternion.Slerp(Quaternion.identity,candidate,.33f);
                var q2=Quaternion.Slerp(Quaternion.identity,candidate,.51f);
                var q3=Quaternion.Slerp(Quaternion.identity,candidate,.25f);
                Vector3 At(Vector3 p)=>top+q1*((middle-top)+q2*((end-middle)+q3*(p-end)));
                var a=At(foot);
                var b=At(point);
                var span=b-a;
                float depth=0;
                foreach(var v in limits)
                {
                    var near=a+span*Mathf.Clamp01(Vector3.Dot(v.centre-a,span)*invSpan);
                    depth=Mathf.Max(depth,v.radius+.071f-(v.centre-near).magnitude);
                }
                float weight=Quaternion.Angle(candidate,target);
                float effort=Quaternion.Angle(candidate,held);
                float cost=depth*depth*17+.000007f*weight*weight+.000003f*effort*effort;
                if(follow) cost+=.081f*(b-lastTip).sqrMagnitude+.05f*(a-lastHeel).sqrMagnitude;
                if(cost<best) { best=cost; take=candidate; baseAt=a; tipAt=b; }
                return depth;
            }
            float d=Cost(target);
            if(d>0)
            {
                Cost(held);
                var dir=(point-end).normalized;
                var axis=Vector3.Cross(dir,Mathf.Abs(Vector3.Dot(dir,root.up))<.89f ? root.up : root.forward).normalized;
                var cross=Vector3.Cross(dir,axis);
                // The neighbouring shoulder can enter the sweep from
                // either side. Retain the clear side across frames.
                float radius=Mathf.Clamp(step*1010,8,24);
                for(int k=0;k<12;k++)
                {
                    float a=k*Mathf.PI/6;
                    var turn=axis*Mathf.Cos(a)+cross*Mathf.Sin(a);
                    for(int amount=1;amount<=2;amount++)
                    {
                        var q=Quaternion.AngleAxis(radius*amount*.5f,turn)*held;
                        Cost(Quaternion.RotateTowards(Quaternion.identity,q,63));
                    }
                }
            }
            elbowSweep=Time.frameCount;
            elbowBase=Quaternion.Inverse(deck)*(baseAt-origin);
            elbowPoint=Quaternion.Inverse(deck)*(tipAt-origin);
            return inverse*take*basis;
        }

        // The approved approach follows its own wrist. Bend that arm
        // as a unit when a moving ally is about to cross the point.
        // Never turn the weapon alone or change the cut's contact pose.
        internal void GuardElbow(PirateModel actor,Transform shoulder,Transform elbow,Transform wrist,
            Transform heel,Transform tip,bool available,float step,bool passing)
        {
            if(!heel || !tip || !actor.HomeDeck || !actor.HomeDeck.ActionAboard.Bridged || !root) return;
            if(elbowGuardFrame!=Time.frameCount-1) elbowGuard=Quaternion.identity;
            elbowGuardFrame=Time.frameCount;
            var goal=Quaternion.identity;
            if(available)
            {
                limits.Clear();
                actor.HomeDeck.Neighbours(this,actor.Kit,passing);
                var pivot=Vector3.Lerp(shoulder.position,elbow.position,.73f);
                var from=heel.position-pivot;
                var line=tip.position-heel.position;
                float length=Mathf.Max(.001f,line.sqrMagnitude);
                for(int n=0;n<5;n++)
                {
                    var span=goal*line;
                    var a=pivot+goal*from;
                    float depth=.001f;
                    var by=Vector3.zero;
                    var at=Vector3.zero;
                    foreach(var v in limits)
                    {
                        var closest=a+span*Mathf.Clamp01(Vector3.Dot(v.centre-a,span)/length);
                        var away=closest-v.centre;
                        float keep=v.radius+.086f-away.magnitude;
                        if(keep<=depth) continue;
                        at=closest-pivot;
                        by=away.normalized*keep;
                        depth=keep;
                    }
                    if(depth<=.001f) break;
                    goal=Quaternion.RotateTowards(Quaternion.identity,
                        Quaternion.FromToRotation(at,at+by)*goal,55);
                }
                goal=Quaternion.Inverse(root.rotation)*goal*root.rotation;
            }
            var turn=Quaternion.RotateTowards(elbowGuard,goal,Mathf.Max(.5f,step*(available ? 574 : 496)));
            elbowGuard=available && limits.Count>0 ? ApproachGuard(shoulder,elbow,wrist,heel,tip,turn,step) : turn;
            var change=root.rotation*elbowGuard*Quaternion.Inverse(root.rotation);
            if(Mathf.Abs(change.w)>.999999f) return;
            shoulder.rotation=Quaternion.Slerp(Quaternion.identity,change,.33f)*shoulder.rotation;
            elbow.rotation=Quaternion.Slerp(Quaternion.identity,change,.51f)*elbow.rotation;
            wrist.rotation=Quaternion.Slerp(Quaternion.identity,change,.25f)*wrist.rotation;
        }

        float threat;
        Vector3 covering;
        // Read a visible wind-up in front of us. It can lift the guard
        // before a late block but never stops an incoming hit or predicts
        // the result. A feint or a miss still draws this small response.
        internal void Incoming(Vector3 feet,Vector3 forward,float until,float distance)
        {
            if(until>.225f || until<-.015f) return;
            var across=root.position-feet;
            if(Mathf.Abs(across.y)>.628f) return;
            across.y=0;
            float span=across.magnitude;
            if(span<.43f || span>distance) return;
            var line=across/span;
            float weight=Ramp(.225f,.028f,until)*Ramp(.658f,.913f,Vector3.Dot(forward,line))*
                Ramp(.137f,.76f,-Vector3.Dot(root.forward,line));
            if(weight<=threat) return;
            // The captain can still turn away. Open the fore-end to the
            // incoming side without assuming that the block will succeed.
            threat=weight;
            covering=root.position+root.up*1.45f+root.forward*.45f;
        }

        internal void Incoming(PirateModel opponent,TaskAtSea stroke,float elapsed)
        {
            if(!opponent?.Root) return;
            float until=DeckSession.ContactTime(stroke)-elapsed;
            if(until>.25f || until<-.015f) return;
            var source=opponent.Root;
            var across=Vector3.ProjectOnPlane(root.position-source.position,source.up);
            float span=across.magnitude;
            if(span<.48f || span>2.32f) return;
            var line=across/span;
            float angle=Vector3.Dot(source.forward,line);
            bool catching=action==TaskAtSea.Guard;
            float weight=Ramp(.245f,.061f,until)*Ramp(.674f,.93f,angle)*
                Ramp(catching ? -.46f : .124f,catching ? .506f : .80f,-Vector3.Dot(root.forward,line));
            if(weight<=threat) return;
            var side=Vector3.Cross(source.up,line);
            var at=root.position+root.up*1.346f-line*.418f;
            if(stroke==TaskAtSea.Chop && model.Kit && RifleGrip && action==TaskAtSea.Block)
            {
                braceFrame=serial;
                braceStock=weight*Ramp(.139f,.036f,until);
            }
            if(stroke==TaskAtSea.Slash && opponent.Pilot && opponent.Pilot.Posing)
            {
                float bind=Mathf.Clamp(Vector3.Dot(source.forward,across)-.396f,.916f,1.224f);
                float y=Mathf.Lerp(1.16f,1.555f,Mathf.InverseLerp(.903f,1.405f,bind));
                float x=Mathf.Clamp(Vector3.Dot(source.right,across)*.42f,-.204f,.204f);
                // A slash across a raised musket can trap
                // the sword hand against the fore-end. Open the space on
                // approach while the blade is still descending.
                float room=model.MusketDrawn && !opponent.Kit ? Ramp(.084f,.14f,x)*Ramp(.012f,.044f,until) : 0;
                at=source.position+source.rotation*new Vector3(x+.082f*room,y,bind);
            }
            else if(stroke==TaskAtSea.ButtStrike)
            {
                at=source.position+source.up*1.283f+source.forward*Mathf.Clamp(span-.237f,.49f,1.05f);
            }
            else if(DeckSession.Cutting(stroke) && span<1.11f)
            {
                float x=Mathf.Lerp(.304f,.172f,Mathf.InverseLerp(.75f,1.11f,span));
                at=source.position+line*Mathf.Max(.415f,span*.599f)+source.up*1.296f+
                    side*(stroke==TaskAtSea.Backcut ? -x : x);
            }
            // In a close quarter a descending chop can already be coming
            // through on the far side. Turn an uncommitted barrel toward
            // the observed blade before the parry, leaving the bind alone.
            if(stroke==TaskAtSea.Chop && action==TaskAtSea.Block && Id==29 && model.Kit &&
                RifleGrip && !model.Contact.Fresh && model.Contact.Weight<=0 && until<.135f &&
                span<1.18f && angle*span<1.105f && opponent.CloseBind(side,source.up,model).x<0)
            {
                float depth=angle*span;
                float x=Mathf.Lerp(.304f,.172f,Mathf.InverseLerp(.75f,1.11f,depth));
                var far=source.position+line*Mathf.Max(.415f,depth*.599f)+source.up*1.305f-side*x;
                at=Vector3.Lerp(at,far,Ramp(.135f,.038f,until));
            }
            if(DeckSession.Stabbing(stroke) && stroke!=TaskAtSea.ButtStrike)
                at=root.position+root.up*1.45f-line*.55f;
            threat=weight;
            covering=at;
        }

        // Ease into a narrower vertical guard when filing past an ally.
        // The same hand stays on the hilt. At a confirmed block, steer
        // about the actual crossing of the two blades instead of the hand.
        float fileLift;
        bool returnSight;
        Vector3 fileSlide;
        int fileSample=-10,sightSample=-10;
        Transform sightHeel,sightTip;

        // Clear the final bore, after the cheek has settled on the wood.
        // Moving the gun before the cheek fit made the latter undo the
        // correction. Both hands move with it. Never change a shot's axis.
        internal Vector3 ShareSight(Transform grip,Vector3 fit)
        {
            if(fileSample!=Time.frameCount || fileLift>.01f || !sightHeel || !sightTip ||
                previousSteel!=grip || model.Contact.Fresh) return fit;
            var a=sightHeel.position+fit;
            var span=sightTip.position+fit-a;
            float length=span.magnitude;
            if(length<.2f) return fit;
            if(sightSample!=serial-1) fileSlide=Vector3.zero;
            var space=root.parent.rotation;
            var prior=space*fileSlide;
            var axis=span/length;
            var slide=Vector3.zero;
            var right=root.right;
            // A stable side of the gap keeps the muzzle from stepping
            // back through a supporting hand as the two ranks turn.
            for(int pass=0;pass<3;pass++)
            {
                float deepest=.001f;
                var shift=Vector3.zero;
                foreach(var v in limits)
                {
                    if(v.owner) continue;
                    float s=Vector3.Dot(v.centre-a,axis);
                    if(s<.22f || s>length+.24f) continue;
                    var gap=a+axis*Mathf.Min(s,length)+slide-v.centre;
                    float d=gap.magnitude;
                    float need=v.radius+.038f-d;
                    if(need<=deepest) continue;
                    var avoid=gap+prior*Ramp(.128f,0,d);
                    if(avoid.sqrMagnitude<.0001f) avoid=right;
                    deepest=need;
                    shift=avoid.normalized*need;
                }
                if(shift==Vector3.zero) break;
                slide=Vector3.ClampMagnitude(slide+shift,.109f);
                // The stock stays outside its owner's cheek and jaw.
                float inside=Vector3.Dot(grip.position+fit+slide-head.position,right);
                if(inside<.132f) slide+=right*Mathf.Min(.132f-inside,Mathf.Max(0,-Vector3.Dot(slide,right)));
            }
            // A raised elbow can sweep down across a level barrel. The jaw
            // prevents sliding inboard. Stay above the sleeve as it passes,
            // keeping the existing bore direction, grip fit and speed limit.
            if(model.Kit && Id==51 && action==TaskAtSea.Aim && reload<=0 && shot>.11f && inReady>.18f)
            {
                var side=Vector3.Cross(root.up,axis).normalized;
                var up=Vector3.Cross(axis,side);
                float above=0;
                foreach(var v in limits)
                {
                    if(v.owner || !v.loadingElbow) continue;
                    var offset=v.centre-a;
                    float along=Vector3.Dot(offset,axis);
                    if(along<.45f || along>1.13f) continue;
                    float x=Vector3.Dot(offset,side);
                    float y=Vector3.Dot(offset,up);
                    float passOver=Ramp(.204f,.109f,Mathf.Abs(x))*Ramp(.126f,.083f,y);
                    above=Mathf.Max(above,Mathf.Min(.134f,y+v.radius+.032f)*passOver);
                }
                if(above>Vector3.Dot(slide,up) && above>0)
                    slide=Vector3.Lerp(slide,up*above,Ramp(0,.036f,above));
            }
            sightSample=serial;
            var travel=Vector3.MoveTowards(prior,slide,dt*(slide.sqrMagnitude>prior.sqrMagnitude ? 1.91f : 1.1f));
            fileSlide=Quaternion.Inverse(space)*travel;
            return fit+travel;
        }

        // At the two ends of loading, a level barrel can pass straight
        // through the head of a sailor stepping in front. Lift the fore-end
        // above the file as a unit with its support hand and lock. Leave
        // the vertical charging stroke, rod and shot on their own paths.
        bool PassFile(Transform grip,Transform butt,Transform point,TaskAtSea task)
        {
            if(draw<.92f || model.Contact.Fresh || reload<=0 && task!=TaskAtSea.Aim) return false;
            // A new aim order can arrive before the guard has come
            // off the lock. Keep the same clearance during that overlap.
            float load=reload<=0 ? (Id==29 ? Ramp(.35f,.212f,inReady) : 0) : Mathf.Max(
                Ramp(.108f,.254f,shot)*Ramp(.427f,.353f,reload),Ramp(.88f,.939f,reload));
            if(reload>0 && load<=0 && shot>.12f) return false;
            // The last hand change can coincide with an order to turn.
            // Carry the same clearance through that brief transition,
            // after the rod returns and only until the lock is seated.
            bool passing=reload<=0 && task==TaskAtSea.Aim && leftCharge && shot>.11f &&
                steelAt==Time.frameCount-1;
            if(passing) load=Mathf.Max(load,Ramp(.17f,.139f,takingStock));
            var start=grip.position;
            var a=butt.position;
            var span=point.position-a;
            var axis=span.normalized;
            var right=Vector3.Cross(root.up,axis).normalized;
            var forward=Vector3.Cross(right,root.up);
            var barrelUp=Vector3.Cross(axis,right);
            float length=span.magnitude;
            if(length<.2f || right.sqrMagnitude<.5f) return false;
            limits.Clear();
            model.HomeDeck.Neighbours(this,model.Kit);
            if(fileSample!=Time.frameCount-1) fileLift=0;
            fileSample=Time.frameCount;
            sightHeel=butt;
            sightTip=point;
            // A high lift can outlast the hand change by several frames.
            // Let it settle at the same angular pace, including after
            // takingStock finishes. A real shot cancels it immediately.
            bool lowering=returnSight && reload<=0 && task==TaskAtSea.Aim && shot>.11f && fileLift>0;
            returnSight=passing || lowering;
            if(load<=0 && !lowering){fileLift=0;return false;}
            float sweep=0,priorPitch=0;
            if(passing)
            {
                var previous=root.parent.rotation*lastTurn*Quaternion.Inverse(grip.rotation)*axis;
                sweep=Mathf.Clamp(-Vector3.Dot(right,previous)*2.35f,-.61f,.61f);
                priorPitch=Mathf.Asin(Mathf.Clamp(Vector3.Dot(previous,root.up),-1,1))*Mathf.Rad2Deg;
            }
            float lift=0;
            foreach(var v in limits)
            {
                float s=Vector3.Dot(v.centre-a,axis);
                if(s<.31f || s>length+.29f) continue;
                var gap=a+axis*Mathf.Min(s,length)-v.centre;
                float sideways=Vector3.Dot(gap,right);
                // Use the nearer edge of the upcoming swept lane. This
                // only anticipates shoulders on the side turning in.
                float width=Mathf.Abs(sideways);
                if(sweep*sideways<0) width=Mathf.Max(0,width-Mathf.Abs(sweep)*s);
                float shoulder=v.radius+.024f;
                if(width>shoulder+.185f) continue;
                var reach=v.centre-start;
                float ahead=Vector3.Dot(reach,forward);
                float below=Vector3.Dot(gap,barrelUp);
                if(ahead<.15f || below>shoulder+.04f || below<-.55f && !passing) continue;
                // At close quarters measure the tangent from the hand
                // rather than using a small-angle estimate at the deck.
                float along=Vector3.Dot(reach,axis);
                float height=Vector3.Dot(reach,barrelUp);
                float distance=Mathf.Sqrt(along*along+height*height);
                float radius=shoulder+.037f-Vector3.Dot(a-start,barrelUp);
                float need=(Mathf.Atan2(height,Mathf.Max(.135f,along))+
                    Mathf.Asin(Mathf.Clamp(radius/Mathf.Max(.15f,distance),0,.86f)))*Mathf.Rad2Deg;
                float anticipation=Ramp(shoulder+.185f,shoulder,width)*
                    Ramp(length+.29f,length+.095f,s)*Ramp(.15f,.29f,ahead);
                lift=Mathf.Max(lift,Mathf.Min(passing ? 68 : 51,need)*anticipation);
            }
            if(passing && lift>0)
            {
                // The shoulder is already lowering. Limit the actual
                // barrel pitch, not just its changing offset from aim.
                float pitch=Mathf.Asin(Mathf.Clamp(Vector3.Dot(axis,root.up),-1,1))*Mathf.Rad2Deg;
                float target=Mathf.Min(43,pitch+lift*load);
                float next=Mathf.MoveTowards(priorPitch,target,dt*373);
                fileLift=Mathf.Clamp(next-pitch,0,68);
            }
            else
            {
                float pace=returnSight ? 396 : lift>fileLift ? 315 : 164;
                fileLift=Mathf.MoveTowards(fileLift,lift*load,dt*pace);
            }
            if(fileLift<.005f) return false;
            grip.rotation=Quaternion.AngleAxis(-fileLift,right)*grip.rotation;
            return true;
        }

        // While turning round with a long arm, the wrist follows the
        // order more quickly than the point. Check the intermediate arc
        // in the displayed deck frame. If a sailor is inside that arc,
        // bring the fore-end up before taking it across the next file.
        int wheelFrame=-10;
        float wheelLift;
        Quaternion WheelPast(Quaternion prior,Quaternion target,Quaternion step,Vector3 held,Vector3 goal,
            Vector3 from,Vector3 span,float speed)
        {
            if(wheelFrame!=Time.frameCount-1) wheelLift=0;
            wheelFrame=Time.frameCount;
            var shown=prior*span;
            var axis=shown.normalized;
            float pitch=Vector3.Dot(axis,root.up);
            float raise=0;
            // A walking turn can continue at each frame, sweeping a
            // shoulder before the lag grows to a full guard reversal.
            float trigger=action==TaskAtSea.Walk ? .911f : .68f;
            if(pitch<.97f && Vector3.Dot(shown,target*span)<trigger*span.sqrMagnitude)
            {
                float inverse=1/span.sqrMagnitude;
                // Sample from the current grip toward the intended grip.
                // Only the forward part of the shaft needs lifting here.
                for(int i=1;i<6 && raise<.99f;i++)
                {
                    float u=i/6f;
                    var q=Quaternion.Slerp(prior,target,u);
                    var a=Vector3.Lerp(held,goal,u)+q*from;
                    var line=q*span;
                    foreach(var v in limits)
                    {
                        if(v.owner) continue;
                        var d=v.centre-a;
                        float t=Vector3.Dot(d,line)*inverse;
                        if(t<.41f || t>1.22f) continue;
                        var gap=d-line*Mathf.Min(t,1);
                        float room=v.radius+.19f;
                        if(gap.sqrMagnitude>room*room) continue;
                        raise=Mathf.Max(raise,Ramp(room,v.radius+.046f,gap.magnitude));
                    }
                }
            }
            raise*=Ramp(.97f,.52f,pitch);
            wheelLift=Mathf.MoveTowards(wheelLift,raise,dt*(raise>wheelLift ? 24 : 10));
            if(wheelLift<.001f) return step;
            // Keep the fore-end in front of the body while changing
            // sides. A straight vertical lift can send the wrists around
            // the long side of a near half-turn as the barrel comes down.
            var lane=root.up+root.forward*.72f+(target*span.normalized)*.51f;
            var up=Quaternion.FromToRotation(axis,lane)*prior;
            var lifted=Quaternion.RotateTowards(prior,up,dt*speed);
            return Quaternion.Slerp(step,lifted,.94f*wheelLift);
        }

        // The rear hand drives the heel as the bayonet sweeps behind the
        // shoulder. Tilt the rigid weapon around that same heel to clear a
        // second file. Release before contact so the attack and its bind
        // still use the original impact frame and the original lever.
        int reverseFrame=-10;
        float reverseLift;
        bool ClearReverse(Transform grip,Transform heel,Transform tip,float since)
        {
            float until=DeckSession.ContactTime(TaskAtSea.ButtStrike)-since;
            if(until<=.012f || draw<.92f || reload>0 || model.Contact.Fresh) return false;
            var baseAt=heel.position;
            var line=tip.position-baseAt;
            var horizontal=Vector3.ProjectOnPlane(line,root.up);
            if(horizontal.sqrMagnitude<.25f) return false;
            if(reverseFrame!=Time.frameCount-1) reverseLift=0;
            reverseFrame=Time.frameCount;
            var forward=horizontal.normalized;
            var right=Vector3.Cross(root.up,forward);
            float length=line.magnitude;
            float tilt=Mathf.Atan2(Vector3.Dot(line,root.up),horizontal.magnitude);
            float need=0;
            limits.Clear();
            model.HomeDeck.Neighbours(this,model.Kit);
            foreach(var v in limits)
            {
                var d=v.centre-baseAt;
                float ahead=Vector3.Dot(d,forward);
                if(ahead<.62f || ahead>length+.25f) continue;
                float side=Mathf.Abs(Vector3.Dot(d,right));
                float edge=v.radius+.06f;
                if(side>edge+.51f) continue;
                float high=Vector3.Dot(d,root.up);
                float distance=Mathf.Sqrt(ahead*ahead+high*high);
                float arc=Mathf.Atan2(high,ahead)+Mathf.Asin(Mathf.Min(.7f,edge/distance))-tilt;
                float weight=Ramp(edge+.51f,edge+.05f,side)*Ramp(length+.25f,length+.02f,distance);
                need=Mathf.Max(need,Mathf.Min(27,arc*Mathf.Rad2Deg)*weight);
            }
            reverseLift=Mathf.MoveTowards(reverseLift,need,dt*(need>reverseLift ? 312 : 167));
            float amount=reverseLift*Ramp(.012f,.13f,until);
            if(amount<.01f) return false;
            var turn=Quaternion.AngleAxis(-amount,right);
            grip.SetPositionAndRotation(baseAt+turn*(grip.position-baseAt),turn*grip.rotation);
            return true;
        }

        // When the heel binds close in, a small correction at the hand
        // throws the bayonet a long way across the next file. Prefer to
        // finish the blow at its approach angle if the far end is blocked.
        // Every option turns about the same confirmed point on the stock.
        Quaternion HoldHeel(Quaternion aim,Quaternion prior,Quaternion turn,Vector3 anchor,
            Vector3 butt,Vector3 span)
        {
            if(Id!=28 || Vector3.Dot(anchor-root.position,root.forward)>.701f) return aim;
            var inv=Quaternion.Inverse(turn);
            var edge=inv*span;
            float inverse=1/span.sqrMagnitude;
            float Crowd(Vector3 line,bool crewOnly)
            {
                float cost=0;
                foreach(var v in limits)
                {
                    if(crewOnly && v.owner) continue;
                    var side=v.centre-anchor;
                    float at=Vector3.Dot(side,line)*inverse;
                    if(at<.135f || at>1.24f) continue;
                    float reach=v.radius+(v.owner ? .009f : .064f);
                    var d=side-line*Mathf.Min(at,1);
                    if(d.sqrMagnitude>=reach*reach) continue;
                    float depth=reach-d.magnitude;
                    cost+=depth*depth;
                }
                return cost;
            }
            var chosen=aim;
            if(Crowd(aim*edge,true)<.00008f) return aim;
            var held=prior*edge;
            var hand=HandShape.Blow.wrist;
            hand.z=HandShape.Musket.wrist.z+(StockBlow>.91f ? .261f : .199f);
            var relative=hand-inv*butt;
            var shoulder=map["RightUpperArm"].position;
            float best=float.MaxValue;
            for(int i=-5;i<=5;i++)
            {
                var q=Quaternion.Slerp(prior,i<0 ? turn : aim,Mathf.Abs(i)*.2f);
                var line=q*edge;
                float reach=(anchor+q*relative-shoulder).magnitude;
                float stretch=Mathf.Max(0,reach-.578f);
                float cost=12*Crowd(line,false)+.108f*(line-held).sqrMagnitude+
                    .025f*(line-span).sqrMagnitude+8*stretch*stretch;
                if(cost>=best) continue;
                chosen=q;
                best=cost;
            }
            return chosen;
        }

        internal bool WatchSteel(Transform grip,Transform heel,Transform edgeStart,Transform tip,bool rifle,
            TaskAtSea task,float since,bool combat)
        {
            if(Observer || health.Dead || !grip || !tip.gameObject.activeInHierarchy) return false;
            bool attack=DeckSession.Cutting(task) || DeckSession.Stabbing(task);
            bool adjacent=grip==previousSteel && steelAt==Time.frameCount-1;
            inReady=adjacent && priorGuard==task ? inReady+dt : 0;
            priorGuard=task;
            if(leftCharge && reload<=0)
            {
                takingStock+=dt;
                if(!adjacent || takingStock>=.162f || model.Contact.Fresh) leftCharge=false;
            }
            // The order to aim can interrupt a march with an old task
            // timestamp. Time the shoulder from the displayed change.
            // The butt has priority up to impact. On recovery the long
            // barrel sweeps back across the file and needs its clear lane.
            bool driving=task==TaskAtSea.ButtStrike && since<DeckSession.ContactTime(task)+.071f;
            if(rifle && (draw<.92f || reload>0 || driving && !model.Contact.Fresh ||
                shot>=0 && shot<.052f || task==TaskAtSea.Aim))
            {
                bool yielded=PassFile(grip,heel,tip,task);
                bool change=rifle && reload<=0 && !model.Contact.Fresh &&
                    (task==TaskAtSea.ButtStrike && since<.329f ||
                    task==TaskAtSea.Aim && inReady<.175f && shot>.052f) && adjacent;
                if(change)
                {
                    var basis=root.parent.rotation;
                    var held=root.position+basis*lastPosition;
                    float follow=Ramp(.094f,.173f,task==TaskAtSea.Aim ? inReady : since);
                    var to=Vector3.MoveTowards(held,grip.position,4.24f*dt);
                    // When the back of the file turns into a blow, the
                    // bayonet has farther to go than the planted hand.
                    // Give it the rest of the wind-up to catch the wrist.
                    float catchUp=driving ? Mathf.Lerp(.072f*Ramp(.041f,.138f,since),1,
                        Ramp(.254f,.325f,since)) : follow;
                    var angle=Quaternion.RotateTowards(basis*lastTurn,grip.rotation,(driving ? 716 : 814)*dt);
                    grip.SetPositionAndRotation(Vector3.Lerp(to,grip.position,follow),
                        Quaternion.Slerp(angle,grip.rotation,catchUp));
                }
                if(driving && ClearReverse(grip,heel,tip,since)) yielded=true;
                RememberSteel(grip);
                return change || yielded;
            }
            var inv=Quaternion.Inverse(root.rotation);
            var deck=root.parent.rotation;
            Vector3 start=grip.position;
            var turn=grip.rotation;
            var a=heel.position;
            var b=tip.position;
            var line=b-a;
            if(line.sqrMagnitude<.0025f) return false;
            limits.Clear();
            if(combat) Surround(this,true);
            if(combat && rifle)
            {
                var arm=map["RightUpperArm"].position;
                limits.Add(new GuardVolume(arm,.136f,true));
                limits.Add(new GuardVolume(map["LeftUpperArm"].position,.12f,true));
            }
            if(combat) model.HomeDeck.Neighbours(this,model.Kit,!attack && model.Contact.Weight<=0);
            bool continued=previousSteel==grip && steelAt==Time.frameCount-1;
            steelAt=Time.frameCount;
            guardedAt=Time.frameCount;
            float press=model.Contact.Weight;
            float close=0;
            float invLen=1/line.sqrMagnitude;
            foreach(var v in limits)
            {
                if(v.owner) continue;
                var near=a+line*Mathf.Clamp01(Vector3.Dot(v.centre-a,line)*invLen);
                float gap=(near-v.centre).magnitude-v.radius;
                close=Mathf.Max(close,Ramp(.307f,.074f,gap));
            }
            if(!continued) highGuard=0;
            highGuard=Mathf.MoveTowards(highGuard,close,dt*(close>highGuard ? 10 : 4.8f));
            float ready=1;
            if(attack)
            {
                float hit=DeckSession.ContactTime(task);
                ready=Mathf.Max(Ramp(.159f,0,since),Ramp(hit+.048f,hit+.206f,since));
            }
            // Keep the exchange at the belt. A point still entering or
            // leaving leather may turn aside but cannot go to high guard.
            float gather=ready*highGuard*(1-press)*Ramp(.60f,1,draw);
            var offset=Vector3.zero;
            var delta=Quaternion.identity;
            if(gather>0)
            {
                var upright=root.rotation*(rifle ? new Vector3(-.18f,.92f,.35f) :
                    new Vector3(-.08f,.96f,.27f));
                var q=Quaternion.FromToRotation(line,upright);
                delta=Quaternion.Slerp(Quaternion.identity,q,gather);
                var post=root.position+root.rotation*(rifle ? new Vector3(.166f,1.13f,.265f) :
                    new Vector3(.209f,1.231f,.279f));
                offset=Vector3.ClampMagnitude(post-start,.22f)*gather;
            }
            if(combat && !attack && press<.25f && draw>.92f && task!=TaskAtSea.Recoil)
            {
                threat=0;
                model.HomeDeck.Cover(this,model.Kit);
                if(threat>.001f)
                {
                    float raised=task==TaskAtSea.Guard ? 1 : DeckSession.Blocking(task) ? .964f : .644f;
                    float cover=raised*threat*(1-press);
                    // A musket receives an edge on the fore-end. Turning
                    // the entire stave about the butt delays the catch.
                    var guard=rifle ? b-start : line;
                    var into=Quaternion.FromToRotation(guard,covering-start);
                    into=Quaternion.RotateTowards(Quaternion.identity,into,task==TaskAtSea.Guard ? 91 : 66);
                    var along=into*guard;
                    var heelAt=rifle ? start : start+into*(a-start);
                    var place=Mathf.Clamp(Vector3.Dot(covering-heelAt,along)/Mathf.Max(.001f,guard.sqrMagnitude),
                        rifle ? .151f : .095f,.865f);
                    var pressIn=Vector3.ClampMagnitude(covering-(heelAt+place*along),task==TaskAtSea.Guard ? .343f : .205f);
                    delta=Quaternion.Slerp(delta,into,cover);
                    offset=Vector3.Lerp(offset,pressIn,cover);
                }
            }
            var guardLine=press>0 && !model.Contact.Defending ? model.Contact.Opponent : null;
            if(combat && attack && !model.Contact.Fresh && press<=0 && task!=TaskAtSea.ButtStrike &&
                !(task==TaskAtSea.Slash && model.Pilot && model.Pilot.Posing))
            {
                float until=DeckSession.ContactTime(task)-since;
                if(until>=0 && until<.162f && model.HomeDeck.FindApproach(model,task,out var mark,out guardLine))
                {
                    // A thrust can meet steel only with the point.
                    // For a cut, allow the contact to travel down the edge.
                    float meet=Ramp(.162f,.012f,until);
                    var from=delta*(a-start);
                    var span=delta*line;
                    var to=mark-(start+offset);
                    float part=rifle ? 1 : Mathf.Clamp(Vector3.Dot(to-from,span)*invLen,.10f,.89f);
                    var swing=Quaternion.FromToRotation(from+span*part,to);
                    var turnIn=Quaternion.Slerp(Quaternion.identity,Quaternion.RotateTowards(Quaternion.identity,
                        swing,rifle ? 26 : 38),meet);
                    var lean=Vector3.ClampMagnitude(to-turnIn*(from+span*part),rifle ? .164f : .205f);
                    offset+=lean*meet;
                    delta=turnIn*delta;
                }
            }
            var anchor=model.Contact.Fresh ? model.Contact.Point : start;
            bool pinned=model.Contact.Fresh;
            // Preserve release continuity while the guard or a retreat
            // moves clear. Do not delay the next committed contact.
            if(continued && !pinned && combat)
            {
                float speed=attack ? 1320 : task==TaskAtSea.Guard ? 910 : 565;
                var previous=root.rotation*checkedTurn*inv;
                delta=Quaternion.RotateTowards(previous,delta,speed*dt);
                offset=Vector3.MoveTowards(root.rotation*checkedShift,offset,dt*(attack || task==TaskAtSea.Guard ? 2.85f : 1.25f));
            }
            float maxTurn=pinned ? 41 : attack ? 56 : 87;
            for(int pass=0;pass<6;pass++)
            {
                var origin=anchor+offset+delta*(a-anchor);
                var span=delta*line;
                float depth=.0005f;
                Vector3 at=default,away=default;
                foreach(var v in limits)
                {
                    var nearest=origin+span*Mathf.Clamp01(Vector3.Dot(v.centre-origin,span)*invLen);
                    var gap=nearest-v.centre;
                    float d=gap.magnitude;
                    float correction=v.radius+.019f-d;
                    if(correction<=depth) continue;
                    depth=correction;
                    at=nearest;
                    away=d>.001f ? gap/d : root.forward;
                }
                if(depth<=.0005f) break;
                var arm=at-anchor-offset;
                var length=arm.magnitude;
                float share=pinned ? 1 : Ramp(.06f,.42f,length)*.89f;
                var move=away*depth;
                if(length>.016f)
                {
                    var steer=Quaternion.FromToRotation(arm,arm+move*share);
                    var q=Quaternion.RotateTowards(Quaternion.identity,steer*delta,maxTurn);
                    move-=q*Quaternion.Inverse(delta)*arm-arm;
                    delta=q;
                }
                if(!pinned) offset=Vector3.ClampMagnitude(offset+move,rifle ? .125f : .166f);
            }
            var point=anchor+offset+delta*(start-anchor);
            // A change of guard can replace the original pose all at once.
            // Limit the actual edge in the deck frame, independently of
            // changes in the underlying pose or in an opponent's bearing.
            if(continued)
            {
                var priorTurn=deck*lastTurn;
                var priorPoint=root.position+deck*lastPosition;
                float speed=attack ? 1275 : task==TaskAtSea.Guard ? 932 : rifle ? 517 : draw<1 ? 914 : 682;
                float pace=attack ? 4.9f : task==TaskAtSea.Guard ? 4.72f : rifle ? 2.85f : draw<1 ? 5.31f : 3.55f;
                // On an interrupted reload the heel is still down by the
                // boots. Lift the lock past the knee before turning the
                // point forward, giving both elbows time to fold in.
                if(rifle && !attack && !pinned && uprightSample==serial-1 && uprightAge<.285f)
                {
                    float height=Vector3.Dot(priorPoint-root.position,root.up);
                    float low=Ramp(.94f,.49f,height);
                    speed=Mathf.Lerp(speed,462,low);
                    pace=Mathf.Lerp(pace,4.12f,low);
                    float side=Vector3.Dot(point-root.position,root.right);
                    point+=root.right*(low*Ramp(.355f,.55f,height)*Mathf.Clamp(.192f-side,0,.092f));
                }
                // After freeing the cheek, bring the point up first. A
                // lateral turn at sight height sweeps the neighbouring file.
                if(rifle && task==TaskAtSea.Rise && inReady<.166f && !pinned)
                {
                    var shown=priorTurn*Quaternion.Inverse(turn)*line;
                    var lift=Quaternion.FromToRotation(shown,root.up)*priorTurn;
                    var hold=Quaternion.RotateTowards(priorTurn,lift,dt*460);
                    float liftFirst=Ramp(.158f,.025f,inReady)*Ramp(.034f,.48f,highGuard);
                    delta=Quaternion.Slerp(delta*turn,hold,liftFirst)*Quaternion.Inverse(turn);
                }
                var aim=Quaternion.RotateTowards(priorTurn,delta*turn,dt*speed);
                if(!pinned)
                {
                    if(rifle && !attack && combat && press<=0 && task is TaskAtSea.Circle or
                        TaskAtSea.Rise or TaskAtSea.Walk or TaskAtSea.GuardStep)
                    {
                        var local=Quaternion.Inverse(turn);
                        aim=WheelPast(priorTurn,delta*turn,aim,priorPoint,point,local*(a-start),local*line,speed);
                    }
                    point=Vector3.MoveTowards(priorPoint,point,dt*pace);
                    delta=aim*Quaternion.Inverse(turn);
                }
                else if(!rifle || model.Contact.Defending || task!=TaskAtSea.ButtStrike && !model.StockDeflected)
                {
                    // Let the bind run along the steel. Test the closest
                    // meeting for each angle between this wrist's travel
                    // and the keyed impact. Every candidate still crosses
                    // the confirmed point, even on the first held frame.
                    float best=float.MaxValue;
                    var take=point;
                    var choice=delta;
                    var reach=map["RightUpperArm"].position;
                    var follow=Vector3.MoveTowards(priorPoint,point,pace*dt);
                    // For a thrust only the iron beyond the socket can
                    // touch. The heel is a clearance probe, never a hit.
                    var baseAt=rifle && model.Contact.Defending ? Vector3.zero : edgeStart.position-start;
                    var cover=b-start-baseAt;
                    float invSpan=1/Mathf.Max(.0001f,cover.sqrMagnitude);
                    var first=aim*Quaternion.Inverse(turn);
                    var radius=anchor-follow;
                    var shaft=first*cover;
                    float along=Mathf.Clamp01(Vector3.Dot(radius-first*baseAt,shaft)*invSpan);
                    var aimed=first*(baseAt+cover*along);
                    var turnTo=aimed.sqrMagnitude>.001f && radius.sqrMagnitude>.001f ?
                        Quaternion.FromToRotation(aimed,radius)*first : first;
                    var before=priorTurn*Quaternion.Inverse(turn);
                    for(int key=-8;key<=8;key++)
                    {
                        var q=Quaternion.Slerp(first,key<0 ? turnTo : delta,Mathf.Abs(key)/8f);
                        var at=follow+q*baseAt;
                        var span=q*cover;
                        float place=Mathf.Clamp01(Vector3.Dot(anchor-at,span)*invSpan);
                        var wrist=follow+(anchor-(at+span*place));
                        float stretch=Mathf.Max(0,(wrist-reach).magnitude-.581f);
                        var hop=(wrist-priorPoint)+(q*(b-start)-before*(b-start));
                        var cost=(wrist-priorPoint).sqrMagnitude+.115f*(wrist-point).sqrMagnitude+
                            .133f*hop.sqrMagnitude+.00022f*key*key+5*stretch*stretch;
                        if(cost>=best) continue;
                        var origin=wrist+q*(a-start);
                        var edge=q*line;
                        foreach(var volume in limits)
                        {
                            var near=origin+edge*Mathf.Clamp01(Vector3.Dot(volume.centre-origin,edge)*invLen);
                            float depth=Mathf.Max(0,volume.radius-(near-volume.centre).magnitude);
                            cost+=5*depth*depth;
                        }
                        if(cost>=best) continue;
                        best=cost;
                        take=wrist;
                        choice=q;
                    }
                    point=take;
                    delta=choice;
                    if(rifle && model.Contact.Defending)
                    {
                        ShortGuard(anchor,a-start,cover,priorPoint,before,ref point,ref delta);
                        // Withdraw the stock along its own axis. That leaves
                        // space for the supporting hand without breaking contact.
                        if(model.Contact.Opponent)
                        {
                            var axis=(delta*cover).normalized;
                            float station=Vector3.Dot(anchor-point,axis);
                            point-=axis*Mathf.Clamp(.395f-station,0,.118f);
                        }
                    }
                }
                else
                {
                    // The rigid heel is the point of impact. Keep the same
                    // angle through the hit stop, even when the parry has
                    // already replaced the action with the recoil.
                    aim=CheckButtArc(aim,priorTurn,turn,anchor,a-start,line);
                    aim=HoldHeel(aim,priorTurn,turn,anchor,a-start,line);
                    delta=aim*Quaternion.Inverse(turn);
                    point=anchor-delta*(a-start);
                }
            }
            if(continued && !pinned && combat && !attack && rifle && eyeAt==Time.frameCount)
            {
                // Do not choose a new side of the face on each frame of
                // a dodge. Limit a reversal in deck space, then do the
                // last body and eye clearance against the resulting line.
                var origin=point+delta*(a-start);
                var span=delta*line;
                var near=origin+span*Mathf.Clamp01(Vector3.Dot(passingEye-origin,span)*invLen);
                if(freeGuardFrame==Time.frameCount-1 && (near-passingEye).sqrMagnitude<.84f*.84f)
                {
                    var prior=deck*lastTurn;
                    var follow=prior*previousStep;
                    var wanted=delta*turn;
                    var damped=Quaternion.RotateTowards(follow,wanted,Mathf.Max(.8f,dt*dt*8700));
                    var final=Quaternion.RotateTowards(wanted,damped,Mathf.Min(7,dt*377));
                    delta=Quaternion.RotateTowards(prior,final,dt*524)*Quaternion.Inverse(turn);
                }
            }
            if(!pinned && combat)
            {
                // The head can move across a restrained guard when a
                // dodge or a cancelled reload moves the shoulders first.
                for(int j=0;j<3 && j<limits.Count;j++)
                {
                    var v=limits[j];
                    var origin=point+delta*(a-start);
                    var span=delta*line;
                    var at=origin+span*Mathf.Clamp01(Vector3.Dot(v.centre-origin,span)*invLen);
                    var gap=at-v.centre;
                    float need=v.radius+.005f-gap.magnitude;
                    if(need<=0) continue;
                    var move=Vector3.ClampMagnitude(gap.normalized*need,rifle ? .064f : .094f);
                    var arm=at-point;
                    var q=Quaternion.RotateTowards(Quaternion.identity,
                        Quaternion.FromToRotation(arm,arm+.81f*move),rifle ? 6 : 11);
                    point+=move-(q*arm-arm);
                    delta=q*delta;
                }
            }
            if(combat && !pinned && (!rifle || task is TaskAtSea.Walk or TaskAtSea.Rise or
                TaskAtSea.Fence or TaskAtSea.Block or TaskAtSea.Circle or TaskAtSea.GuardStep or
                TaskAtSea.Rush or TaskAtSea.Charge or TaskAtSea.Dodge || attack))
            {
                // Rate limiting a guard can put it back inside a sleeve.
                // Resolve residuals in the same deck frame, sharing the
                // last few centimetres between the wrist and the edge.
                float relative=attack ? since-DeckSession.ContactTime(task) : 0;
                bool free=press<=0 && (!attack || relative<-.093f) || relative>.13f;
                for(int pass=0;pass<(free ? 3 : 1);pass++)
                {
                    var origin=point+delta*(a-start);
                    var span=delta*line;
                    Vector3 shift=default,lever=default;
                    float worst=.001f;
                    bool ally=false;
                    foreach(var v in limits)
                    {
                        if(v.owner && (rifle || pass>0)) continue;
                        var near=origin+span*Mathf.Clamp01(Vector3.Dot(v.centre-origin,span)*invLen);
                        var gap=near-v.centre;
                        float depth=v.radius+(free && !v.owner ? .024f : 0)-gap.magnitude;
                        if(depth<=worst) continue;
                        worst=depth;
                        lever=near-point;
                        shift=gap.normalized*Mathf.Min(depth,.082f);
                        ally=!v.owner;
                    }
                    if(worst<=.001f) break;
                    // The cuff and upper sleeve can overlap each other
                    // around a bent elbow. Recheck the nearer one while
                    // tapering the correction. Never prolong a live bind.
                    var q=lever.sqrMagnitude>.005f ? Quaternion.RotateTowards(Quaternion.identity,
                        Quaternion.FromToRotation(lever,lever+shift*.78f),pass==0 ? 5 : 2) : Quaternion.identity;
                    point+=Vector3.ClampMagnitude(shift-(q*lever-lever),pass==0 ? .036f : .018f);
                    delta=q*delta;
                    if(!ally) break;
                }
            }
            // Charging immediately out of a double parry can sweep the
            // bayonet across the swordsman's face before the thrust begins.
            // Keep the pitch, and ease just the early turn past his head.
            if(continued && combat && rifle && (task==TaskAtSea.Thrust && since<.08f || task==TaskAtSea.Block) &&
                press>0 && model.Contact.Opponent)
            {
                var tipLine=delta*(b-start);
                var headAt=model.Contact.Opponent.FacePoint-point;
                float at=Vector3.Dot(headAt,tipLine)/tipLine.sqrMagnitude;
                float radius=pinned ? .316f : .37f;
                if(at>.53f && at<1.16f && (headAt-tipLine*at).sqrMagnitude<radius*radius)
                {
                    var prior=deck*lastTurn*Quaternion.Inverse(turn)*(b-start);
                    float yaw=Vector3.SignedAngle(Vector3.ProjectOnPlane(prior,root.up),
                        Vector3.ProjectOnPlane(tipLine,root.up),root.up);
                    float step=(pinned ? 72 : 30)*dt;
                    var ease=Quaternion.AngleAxis(Mathf.Clamp(yaw,-step,step)-yaw,root.up);
                    if(pinned) point=anchor+ease*(point-anchor);
                    delta=ease*delta;
                }
            }
            if(continued && !pinned && combat && rifle && !attack)
            {
                previousStep=Quaternion.Inverse(deck*lastTurn)*delta*turn;
                freeGuardFrame=Time.frameCount;
            }
            lastPosition=Quaternion.Inverse(deck)*(point-root.position);
            lastTurn=Quaternion.Inverse(deck)*delta*turn;
            previousSteel=grip;
            checkedShift=inv*(point-start);
            checkedTurn=inv*delta*root.rotation;
            // Turn an inside backcut over the musket instead of driving
            // the far end into the guard's face. Ease off after the bind.
            bool backcut=guardLine && task==TaskAtSea.Backcut && !rifle;
            if(backcut)
            {
                var blade=delta*line;
                var baseAt=point+delta*(a-start);
                var pivot=pinned ? anchor : baseAt+blade*.125f;
                float depth=Vector3.Dot(guardLine.FacePoint-baseAt,blade)*invLen;
                float danger=(baseAt+blade*Mathf.Clamp01(depth)-guardLine.FacePoint).magnitude;
                float t=since-DeckSession.ContactTime(task);
                float away=Ramp(-.108f,-.039f,t)*Ramp(.124f,.042f,t)*Ramp(.39f,.205f,danger);
                var up=guardLine.root.up;
                var glance=Quaternion.AngleAxis(-35*away,up)*Quaternion.AngleAxis(20*away,Vector3.Cross(blade,up));
                point=pivot+glance*(point-pivot);
                delta=glance*delta;
            }
            var fitted=delta*turn;
            if(rifle && combat) fitted=EaseWrist(fitted,point,delta*(b-start));
            if(checkedShift.sqrMagnitude<.00000001f && Mathf.Abs(delta.w)>.9999999f &&
                cantFrame!=Time.frameCount && !backcut) return false;
            grip.SetPositionAndRotation(point,fitted);
            return true;
        }
    }
}
