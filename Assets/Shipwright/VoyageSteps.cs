using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        // Arriving crew can still be in their running clip while the
        // presentation root rounds the heel of a ready gun.
        internal bool ShipGunner=>role==JackalGunner;
        internal Gunnery.GunLoading ReadyPost=>onStation && previousLoad.Pirate &&
            previousLoad.Time>=Gunnery.GunCycle.Reload ? previousLoad : default;
    }

    internal sealed partial class VoyageMotion
    {
        Pose deck,received;
        int support,requestedSupport,receivedOn=-1;
        float surface;
        bool supported,plank,ladder;
        float tread,rungWeight;
        internal float TightHatch {get; private set;}
        internal bool UnderLip {get; private set;}
        Vector3 previousFeet,direction=Vector3.forward,gravity;
        float bearing,yawRate,pivot,turnWait;
        float stepAge,travelled,stopAge,speed,step,dz,slope;
        float airTime,landTime,phase,stride,stance;
        float runOn,landingStride,landingSpeed,split;
        bool leadRight,matchLaunch;
        bool moving;
        int gait;

        // For attackers the simulation pose can still be relative to the
        // home ship. Store anchors on the ship under the boot, not the parent.
        void Support(in Pose localDeck,int which,float height)
        {
            received=localDeck;
            receivedOn=Time.frameCount;
            requestedSupport=which;
            surface=height;
        }

        void SelectDeck()
        {
            // The fleet exhibition also borrows a detached sailor to bake its statues.
            var frame=role==PirateModel.Player || !root.parent ? Pose.identity :
                new Pose(root.parent.position,root.parent.rotation);
            int was=support;
            var previous=deck;
            supported=receivedOn==requested;
            support=supported ? requestedSupport : 0;
            deck=supported ? received.GetTransformedBy(frame) : frame;
            BearWeight(frame);
            if(was!=support && !fresh)
            {
                // Follow the same travelling foot through both ends of
                // the bridge. Rebase the last sample without losing its
                // lead, velocity or the blended pose on the former deck.
                var change=Quaternion.Inverse(deck.rotation);
                previousFeet=change*(previous.position+previous.rotation*previousFeet-deck.position);
                var front=change*previous.rotation*Quaternion.Euler(0,bearing,0)*Vector3.forward;
                bearing=Mathf.Atan2(front.x,front.z)*Mathf.Rad2Deg;
                Plants=0;
            }
            plank=support is 1 or 3 or 4;
            if(plank || was is 1 or 3 or 4) slope=0;
            if(supported && !health.Dead)
            {
                // The weapon's contact fit uses this transform too. Turning
                // the body after fitting the edge would move a parry off its mark.
                var normal=nearSpan ? frame.rotation*farUp*Vector3.up : deck.rotation*Vector3.up;
                // Smooth horizontal motion can lag the swell. Take the
                // supporting height from the sampled ship or gangway.
                float height=Vector3.Dot(root.position-deck.position,normal);
                if(!nearSpan && Mathf.Abs(surface-height)<.19f) root.position+=normal*(surface-height);
                root.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(root.forward,normal),normal);
            }
        }

        void StepOnDeck()
        {
            var inv=Quaternion.Inverse(deck.rotation);
            var feet=inv*(root.position-deck.position);
            // The Red Jackal uses a smooth collision ramp. Its nine physical
            // rungs and two landings are much steeper than the fleet stairs.
            // A rendered route rounds the two lips after the authority has
            // cleared them. Keep the trailing boot on its tread until that
            // foot steps clear of the timber, then ease back to level travel.
            bool arrived=feet.y>-.22f && feet.z>=2.80f || feet.y<DeckLayout.Hold+.28f && feet.z<=1.75f;
            float line=Mathf.Lerp(DeckLayout.Hold,0,(feet.z-1.55f)/1.39f);
            bool jackal=role is <=3 or PirateModel.Player && (!model.HomeDeck || model.HomeDeck.OnJackal);
            ladder=jackal && support==0 && !airborne && Mathf.Abs(feet.x)<.706f &&
                feet.z>1.296f && feet.z<3.223f && Mathf.Abs(feet.y-line)<(arrived ? .165f : .094f) &&
                (Mathf.Abs(feet.y-line)>.002f || feet.z>=1.55f && feet.z<=2.94f ||
                 Mathf.Abs(feet.z-previousFeet.z)>Mathf.Max(.002f,.22f*Mathf.Abs(feet.x-previousFeet.x)) ||
                 ladder && moving);
            // A loaded carrier can turn across the hold while still
            // inside the stair footprint. Release the tread when the
            // rendered hips reach deck level and travel becomes lateral.
            if(ladder && Id is 65 or CarryChest && feet.y<DeckLayout.Hold+.003f &&
                feet.z<1.50f && Mathf.Abs(feet.x-previousFeet.x)>1.5f*Mathf.Abs(feet.z-previousFeet.z))
                ladder=false;
            ReadFlight(feet);
            // Raise the musket before the opening, then bring it back
            // to port under the low ceiling. On the return, swing it up
            // only when facing into the open well.
            float heading=(inv*root.forward).z;
            UnderLip=jackal && feet.y<-1.55f && heading<0;
            TightHatch=0;
            if(jackal && support==0 && Mathf.Abs(feet.x)<.735f)
            {
                // Let height drive the outward sweep. A sailor who stops on
                // the last two treads must not finish the arc into the deck.
                if(heading<0 && feet.z>1.53f && feet.z<4.09f)
                    TightHatch=Mathf.InverseLerp(-2.14f,-1.744f,feet.y);
                else if(feet.y>-1.61f && feet.z>1.53f && feet.z<4.09f ||
                    feet.y<=-1.61f && feet.z>.934f && feet.z<2.22f && heading>.77f)
                    TightHatch=1;
            }
            if(ladder)
            {
                tread=feet.y< -2.025f ? Mathf.InverseLerp(DeckLayout.Hold,-2.025f,feet.y) :
                    feet.y>-.143f ? 9+Mathf.InverseLerp(-.143f,0,feet.y) : 1+(feet.y+2.025f)/.23525f;
                tread+=.5f*(Ramp(2.94f,3.153f,feet.z)-Ramp(1.55f,1.345f,feet.z));
            }
            var front=inv*root.forward;
            float yaw=Mathf.Atan2(front.x,front.z)*Mathf.Rad2Deg;
            var upright=model.HomeDeck ? Quaternion.Inverse(model.HomeDeck.Sea.Rotation)*Vector3.up : Vector3.up;
            gravity=Quaternion.Inverse(root.rotation)*upright;
            if(fresh || (feet-previousFeet).sqrMagnitude>1.44f)
            {
                fresh=true;
                previousFeet=feet;
                bearing=yaw;
                yawRate=slope=speed=stepAge=stopAge=travelled=pivot=turnWait=airTime=landTime=0;
                direction=Vector3.forward;
                gait=0;
                moving=false;
            }
            Vector3 delta=feet-previousFeet;
            previousFeet=feet;
            float turn=Mathf.DeltaAngle(bearing,yaw);
            bearing=yaw;
            dz=delta.y;
            delta.y=0;
            step=delta.magnitude;
            if(dt<=0) return;
            float rate=Mathf.Min(step/dt,8);
            float damp=1-Mathf.Exp(-17*dt);
            yawRate=Mathf.Lerp(yawRate,Mathf.Clamp(turn/dt,-370,370),damp);
            speed=Mathf.Lerp(speed,rate,damp);
            if(step>.001f)
            {
                var local=Quaternion.Euler(0,-yaw,0)*delta/step;
                direction=Vector3.Dot(direction,local)<-.2f ? local :
                    Vector3.Lerp(direction,local,1-Mathf.Exp(-27*dt)).normalized;
            }
            float incline=!airborne && step>.0001f && !plank && !nearSpan ? Mathf.Clamp(dz/step,-1.4f,1.4f) : 0;
            slope=ladder || patrolFloor || onFlight ? 0 : Mathf.Lerp(slope,incline,1-Mathf.Exp(-12*dt));
            if(airborne)
            {
                if(airTime<=0)
                {
                    leadRight=phase>=.25f && phase<.75f;
                    matchLaunch=false;
                }
                split=Ramp(.44f,1.88f,speed);
                landingSpeed=speed;
                landingStride=Mathf.Clamp(.237f*speed,.69f,1.42f)*
                    (1-.38f*Ramp(.15f,.86f,Mathf.Abs(direction.x)));
                runOn=0;
                landTime=0;
                airTime+=dt;
            }
            else
            {
                if(airTime>0) landTime=.28f;
                else if(landTime>0) runOn+=step;
                airTime=0;
                landTime=Mathf.Max(0,landTime-dt);
            }

            bool wasMoving=moving;
            // Idle at a blocked destination even while the player still holds a key.
            moving=rate>.31f || speed>(moving ? .14f : .39f) && rate>.039f;
            if(moving)
            {
                if(!wasMoving) stepAge=travelled=0;
                stepAge+=dt;
                travelled+=step;
                stopAge=0;
                pivot=turnWait=0;
            }
            else
            {
                if(wasMoving) stopAge=travelled>.24f ? .255f : 0;
                stopAge=Mathf.Max(0,stopAge-dt);
                if(Mathf.Abs(turn)>.03f && Mathf.Abs(turn/dt)>8)
                {
                    if(turn*pivot<0 || Mathf.Abs(pivot)>=89.99f) pivot=0;
                    pivot=Mathf.Clamp(pivot+turn,-90,90);
                    turnWait=.103f;
                }
                else
                {
                    turnWait-=dt;
                    if(turnWait<=0) pivot=0;
                }
            }
        }

        int Cycle(int id,float length,float fraction,out float u)
        {
            stride=length;
            stance=fraction;
            bool reverse=id==SideL || id==CircleL;
            if(gait!=id)
            {
                if(reverse!=(gait==SideL || gait==CircleL)) phase=Mathf.Repeat(phase+.5f,1);
                gait=id;
            }
            if(!fresh && footSample==serial-1 && support==0 && !nearSpan)
            {
                if((feetId==6 && feetU<.5f || feetId==11) && id is 2 or 3 or 4 or 5)
                {
                    // The launch can interrupt a much older gait at any
                    // phase. Match the boot already accepting body weight
                    // to the incoming clip's measured mid-stance.
                    var loaded=Plants==1 ? left : right;
                    var point=loaded.last.GetTransformedBy(deck).position;
                    float ahead=Vector3.Dot(point-root.position,root.forward);
                    float centre=id switch {2=>.246f,3=>.15f,4=>.096f,_=>.067f};
                    phase=centre+(loaded==left ? .5f : 0)-(ahead+step)/(length*root.lossyScale.y);
                }
                else if(id==Retreat && feetId is >=17 and <=28)
                {
                    // The sword recovery can start a retreat from a long
                    // guard. Match the right boot to its first back step
                    // instead of blending both boots across the deck.
                    var point=right.last.GetTransformedBy(deck).position;
                    float ahead=Vector3.Dot(point-root.position,root.forward)-step;
                    phase=Mathf.Clamp(.0625f+(ahead/root.lossyScale.y+.258f)/length,0,.22f);
                }
                else if((feetId is 1 or 6 || feetId==8 && stepAge<.08f) && id is 7 or SideL)
                    phase=.806f;
            }
            phase=Mathf.Repeat(phase+step/(stride*root.lossyScale.y),1);
            u=phase;
            return id;
        }

        int Locomotion(out float u)
        {
            if(airborne || landTime>0)
            {
                // The authority launches immediately. Fold the legs into the first
                // few centimetres of ascent, then extend them before actual contact.
                u=airborne ? (airTime<.064f ? .07f+.13f*airTime/.064f :
                    Mathf.Lerp(.20f,.72f,(airTime-.064f)/.44f)) : 1-landTime;
                return 11;
            }
            if(ladder)
            {
                float advance=Vector3.Dot(direction,Quaternion.Inverse(root.rotation)*(deck.rotation*Vector3.forward));
                gait=dz<-.001f || Mathf.Abs(dz)<=.001f && (moving ? advance<-.1f : gait==Down) ? Down : 10;
                float ahead=Mathf.Repeat(.5f*tread-.25f,1);
                phase=u=gait==Down ? Mathf.Repeat(.50f-ahead,1) : ahead;
                stride=.2143f; stance=.5f;
                return gait;
            }
            if(onFlight && stairsMix>.04f && (moving || stairSpeed>.097f))
            {
                gait=dz<-.001f || Mathf.Abs(dz)<=.001f && gait!=10 ? Down : 10;
                float p=Mathf.Repeat(.5f*board-.25f,1);
                phase=u=gait==Down ? p : Mathf.Repeat(.5f-p,1);
                stride=2*Mathf.Abs(boardRun);
                stance=.5f;
                return gait;
            }
            if(duck>.025f && (!moving || duck<.76f))
            {
                u=duck;
                return Lower;
            }
            if(!moving)
            {
                if(Mathf.Abs(pivot)>2.5f)
                {
                    u=Mathf.Abs(pivot)/90;
                    return pivot>0 ? Turn : TurnL;
                }
                // A low stop has already gathered its trailing foot on
                // rising. Do not repeat a standing brake over that stance.
                if(feetId==Lower) stopAge=0;
                if(stopAge>0 && duck<=.025f)
                {
                    u=Mathf.Lerp(.682f,1,1-stopAge/.255f);
                    return 6;
                }
                u=Mathf.Repeat(clock*tempo*.25f+persona,1);
                return 1;
            }
            if(plank) return Cycle(12,1.45f,.56f,out u);
            if(duck>.5f)
            {
                // Shorten a crouched cross-deck stride so the trailing
                // boot can gather without passing through the lead boot.
                float across=Ramp(.26f,.94f,Mathf.Abs(direction.x));
                return Cycle(9,Mathf.Lerp(1.22f,.758f,across),.55f,out u);
            }
            if(Mathf.Abs(slope)>(gait is 10 or Down ? .14f : .285f))
                return Cycle(slope>0 ? 10 : Down,.72f,.57f,out u);
            if(Mathf.Abs(direction.x)>(gait is 7 or SideL ? .69f : .78f))
                return Cycle(direction.x>0 ? 7 : SideL,1.14f,.30f,out u);
            if(direction.z<-.18f) return Cycle(8,1.16f,.57f,out u);
            if(stepAge<.26f && travelled<.37f && speed<2.3f)
            {
                u=Mathf.Lerp(.034f,.36f,Mathf.Sqrt(travelled/.37f));
                return 6;
            }
            float top=role==PirateModel.Player ? 5.43f : 3.59f;
            if(speed>top-(gait==5 ? .26f : 0)) return Cycle(5,3.68f,.207f,out u);
            if(speed>(gait==4 ? 3.28f : 3.64f)) return Cycle(4,2.9f,.281f,out u);
            if(speed>(gait==3 ? 1.96f : 2.18f)) return Cycle(3,2.1f,.397f,out u);
            return Cycle(2,1.50f,.575f,out u);
        }

        internal sealed class Foot
        {
            internal readonly Transform ankle,knee,thigh;
            internal readonly float side;
            internal Vector3 anchor,lastPlane,pivotPlane,brakeAxis;
            internal Quaternion planted;
            internal Vector3 aim,turnTarget;
            internal Quaternion turn;
            internal Pose last,departure,launch,returnPose;
            internal float start,finish;
            internal Foot(Transform boot,float sign)
            {
                ankle=boot; knee=ankle.parent; thigh=knee.parent; side=sign;
            }

            // Preserve the authored bend plane and both bone lengths. Do not
            // stretch a calf to maintain a stale anchor after a discontinuity.
            internal float Fit(Vector3 goal,Quaternion attitude,Vector3 ahead,bool steady=false)
                => FitLeg(ankle,goal,attitude,brakeAxis==default ? ahead : brakeAxis,steady);

            internal static float FitLeg(Transform ankle,Vector3 goal,Quaternion attitude,Vector3 ahead,bool steady=false)
            {
                var knee=ankle.parent;
                var thigh=knee.parent;
                var hip=thigh.position;
                var old=knee.position;
                var target=goal-hip;
                float a=(old-hip).magnitude,b=(ankle.position-old).magnitude;
                float length=target.magnitude;
                if(length<.001f || a<.001f || b<.001f) return 0;
                var axis=target/length;
                float d=Mathf.Clamp(length,Mathf.Abs(a-b)+.001f,a+b-.0003f);
                float x=(a*a-b*b+d*d)/ (2*d);
                // Transport the authored bend plane with the leg. Projecting
                // the old knee directly onto the new axis can put it behind
                // that axis when a nearly straight leg catches a fixed boot.
                var swing=Quaternion.FromToRotation(ankle.position-hip,axis);
                var bend=Vector3.ProjectOnPlane(swing*(old-hip),axis);
                var natural=Vector3.ProjectOnPlane(ahead,axis).normalized;
                if(natural.sqrMagnitude>.5f)
                {
                    // Only borrow the forward pole near extension. A deep
                    // crouch, lunge or kneel must retain its own bend plane.
                    float trust=steady ? 0 : Ramp(.012f,.085f,bend.magnitude/a);
                    bend=Vector3.Lerp(natural,bend.normalized,trust);
                }
                if(bend.sqrMagnitude<1e-8f)
                    bend=Vector3.Cross(axis,Mathf.Abs(axis.x)<.9f ? Vector3.right : Vector3.up);
                var to=axis*x+bend.normalized*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
                thigh.rotation=Quaternion.FromToRotation(swing*(old-hip),to)*swing*thigh.rotation;
                knee.rotation=Quaternion.FromToRotation(ankle.position-knee.position,hip+axis*d-knee.position)*knee.rotation;
                ankle.rotation=attitude;
                return Mathf.Max(0,length-d);
            }
        }

        Foot left,right;
        // Lower hull of the 02U work shoe and sea boot in left ankle space.
        // Reflect X for the right ankle. Both meshes have the same welt,
        // heel and toe cap. The sole centre alone misses the heel by 7 mm.
        static readonly Vector3 sole=new(0,.0564255f,-.1024947f);
        static readonly Vector3[] shoeEdge=
        {
            new(.001519f,-.015722f,-.137647f),new(-.030349f,-.008620f,-.139445f),
            new(-.036830f,-.003822f,-.136804f),new(.042396f,-.003272f,-.136501f),
            new(-.024872f,-.000049f,-.141576f),new(.047873f,.002406f,-.133375f),
            new(.035915f,.004420f,-.139115f),new(-.031353f,.004749f,-.138935f),
            new(.041393f,.010097f,-.135990f),new(-.036204f,.055381f,-.111061f),
            new(.036541f,.060730f,-.108116f),new(-.056842f,.078819f,-.089026f),
            new(.060336f,.087434f,-.084282f),new(-.059255f,.145849f,-.052124f),
            new(.063064f,.154843f,-.047172f),new(.061515f,.179514f,-.033590f),
            new(-.053842f,.191909f,-.026767f),new(.057866f,.200122f,-.022245f),
            new(-.047944f,.209677f,-.016985f),new(.052049f,.217029f,-.012937f),
            new(-.039864f,.223996f,-.009102f),new(.044033f,.230164f,-.005706f),
            new(.046789f,.231187f,-.001718f),new(-.029549f,.234712f,-.003203f),
            new(-.031619f,.235585f,.000702f),new(.033764f,.239368f,-.000640f),
            new(.035846f,.240545f,.003433f),new(-.016701f,.241699f,.000644f),
            new(-.017929f,.242758f,.004651f),new(.020945f,.244467f,.002168f),
            new(.002127f,.245109f,.002521f),new(.022185f,.245707f,.006275f),
            new(.002133f,.246300f,.006602f)
        };
        // The heel and front welt meet the same plane at this pitch.
        static readonly Quaternion bootPitch=Quaternion.Euler(-31.02f,0,0);
        static Quaternion StandOn(Vector3 up,Vector3 ahead) => Quaternion.LookRotation(up,ahead)*bootPitch;
        static float Clearance(Foot foot,Vector3 offset,Quaternion turn,float scale,Vector3 up)
        {
            var normal=Quaternion.Inverse(turn)*up;
            normal.x*=-foot.side;
            float bottom=float.PositiveInfinity;
            foreach(var point in shoeEdge) bottom=Mathf.Min(bottom,Vector3.Dot(normal,point));
            return Vector3.Dot(offset,up)+scale*bottom;
        }

        // Heights and centres measured on RedJackal.fbx. Advance each sole
        // only after it clears the nosing, in reverse order on the descent.
        bool TreadPose(Foot foot,Vector3 up,float scale,ref Vector3 aim,Quaternion turn)
        {
            float p=Mathf.Repeat(.5f*tread+(foot.side>0 ? -.25f : .25f),1);
            int k=Mathf.RoundToInt(tread+.5f-2*p);
            float Height(int i) => i<1 ? DeckLayout.Hold : i>9 ? 0 : -2.025f+(i-1)*.23525f;
            float Centre(int i) => i<1 ? 1.61f+i*.202f : i>9 ? 3.067f+(i-10)*.166f : 1.9484f+(i-1)*.10714f;
            var inv=Quaternion.Inverse(deck.rotation);
            var forward=inv*root.forward;
            float t=Mathf.Clamp01(2*p-1);
            float lift=Mathf.Sin(t*Mathf.PI);
            float height=Mathf.Lerp(Height(k),Height(k+2),Ramp(.025f,.82f,t))+.062f*lift;
            float z=Mathf.Lerp(Centre(k),Centre(k+2),Ramp(.35f,1,t))-.123f*lift;
            float offset=Clearance(foot,Vector3.zero,turn,scale,up);
            Vector3 relative=inv*(aim-deck.position);
            float side=(inv*(root.position-deck.position)).x+
                foot.side*.148f*scale*(forward.z<0 ? -1 : 1);
            relative.x=Mathf.Lerp(relative.x,side,Mathf.Abs(forward.z));
            relative.y=height-offset+.002f;
            relative.z=z-.035f*forward.z-(inv*(turn*sole)).z*scale;
            if(tread>7 && height<-.026f)
            {
                // Leave room for the toe below the upper lip. The last
                // tread is only a handspan from the edge of the deck.
                float end=-Clearance(foot,Vector3.zero,turn,scale,deck.rotation*Vector3.back);
                relative.z=Mathf.Min(relative.z,2.914f-end);
            }
            aim=Vector3.Lerp(aim,deck.position+deck.rotation*relative,rungWeight);
            return p<=.5f && rungWeight>=.999f;
        }

        // A distance-driven gait can stop with either boot in the air.
        // Capture its actual position on the ship, after IK. The unweighted
        // foot lands first, then the other takes the shorter settling step.
        bool restingLoad,leavingBucket;
        int footSample=-1;
        float landingAge;
        void PrepareLanding(int next)
        {
            bool rest=next is 65 or CarryChest && !moving;
            bool change=next!=feetId;
            bool brake=change && next==6 && !moving && feetId is 2 or 3 or 4 or 5 or 7 or SideL or 8 or 9;
            bool creep=change && next==9 && feetId==Lower;
            bool gather=change && feetId is 9 or Turn or TurnL && next==Lower;
            bool pace=change && feetId is 2 or 3 or 4 or 5 && next is 2 or 3 or 4 or 5;
            bool sideStart=change && next is 7 or SideL or 8 &&
                (feetId is 1 or 6 || feetId==8 && stepAge<.08f);
            bool launch=change && (feetId==6 && feetU<.5f || feetId==11) && next is 2 or 3 or 4 or 5;
            bool checkedBack=change && next==34 && health.Staggered;
            bool service=change && next is 60 or 62 or 64 or 66 or LiftChest or StowChest;
            bool cargo=rest!=restingLoad && next is 65 or CarryChest;
            bool off=next==63 && action==TaskAtSea.Walk;
            bool depart=off && !leavingBucket;
            leavingBucket=off;
            restingLoad=rest;
            if(change && next==11 && airborne && !fresh && footSample==serial-1 &&
                support==0 && !nearSpan && !ladder)
            {
                // Keep the leg lead of the departing run through takeoff.
                var inv=Quaternion.Inverse(root.rotation);
                var delta=root.TransformDirection(direction)*step+deck.rotation*Vector3.up*dz;
                Pose Local(Foot boot)
                {
                    var from=boot.last.GetTransformedBy(deck);
                    return new Pose(inv*(from.position-root.position+delta),inv*from.rotation);
                }
                left.launch=Local(left);
                right.launch=Local(right);
                matchLaunch=true;
            }
            if(fresh || footSample!=serial-1 || ladder || nearSpan || airborne || support!=0)
            {
                left.finish=right.finish=0;
                return;
            }
            bool kneel=change && next==68;
            bool rise=change && next==1 && feetId is 68 or 69;
            bool sheathe=change && next==1 && feetId==17 && !moving;
            bool openGuard=change && next==17 && feetId==1 && !moving;
            bool helm=change && next==58;
            if(kneel || rise || sheathe || openGuard || helm)
            {
                // Move the free boot before releasing the supporting one.
                // Kneeling uses the right lead. On recovery the trailing
                // toe comes forward first, then the long lead gathers in.
                left.departure=left.last;
                right.departure=right.last;
                landingAge=0;
                var lead=kneel || sheathe ? right : left;
                var trail=lead==left ? right : left;
                lead.start=0;
                lead.finish=kneel ? .478f : rise ? .193f : helm ? .082f : .134f;
                trail.start=kneel ? .448f : rise ? .179f : helm ? .043f : .13f;
                trail.finish=kneel ? .744f : rise ? .376f : helm ? .191f : .252f;
                return;
            }
            if(checkedBack)
            {
                // A short stock check is a single backward step. Carry
                // the right boot through its authored lift while the left
                // remains on its original plank, then gather the left.
                float span=Mathf.Clamp(health.Remaining+dt,.16f,.28f);
                right.departure=right.last;
                left.departure=left.last;
                landingAge=right.start=0;
                right.finish=span*.61f;
                left.start=span*.635f;
                left.finish=span*.97f;
                return;
            }
            if(!brake && !service && !cargo && !depart && !creep && !gather && !sideStart && !launch)
            {
                // If the gait changes under a loaded sole, the new clip
                // starts with no contact flags. Let the boot roll off the
                // old mark as the new gait catches up to its position.
                if(pace && Plants is 1 or 2 && landingAge>=Mathf.Max(left.finish,right.finish))
                {
                    var held=Plants==1 ? left : right;
                    held.departure=held.last;
                    landingAge=0;
                    left.finish=right.finish=0;
                    held.start=dt;
                    held.finish=dt+.061f;
                }
                // Transfer the loaded foot into a pivot that arrives before
                // the last brake step finishes. A new action owns its feet.
                bool through=pace || feetId==Lower && next is 1 or 6 ||
                    feetId==63 && next is 2 or 3 or 4 or 5 or 7 or SideL or 8;
                if(change && !through && !(feetId==6 && next is Turn or TurnL))
                    left.finish=right.finish=0;
                return;
            }
            float Low(Foot leg)=>Clearance(leg,leg.last.position,leg.last.rotation,
                root.lossyScale.y,Vector3.up);
            float difference=Low(right)-Low(left);
            bool rightFirst=Plants==1 || Plants!=2 && (Mathf.Abs(difference)>.005f ?
                difference>0 : phase>=.5f);
            if(depart) rightFirst=yawRate>0;
            if(sideStart) rightFirst=next==7 || next==8 && phase<.5f;
            if(launch) rightFirst=Plants==1;
            if(next==62 && speed>1.5f)
                rightFirst=Vector3.Dot(deck.rotation*(right.last.position-left.last.position),root.forward)<0;
            var first=rightFirst ? right : left;
            var second=rightFirst ? left : right;
            first.departure=first.last;
            second.departure=second.last;
            landingAge=first.start=0;
            // Entering a working brace from a sprint already has both feet
            // travelling. Bring one down near the post before the wide step.
            bool running=next==60 && speed>1.5f;
            bool leaving=cargo && !rest;
            if(launch)
            {
                // Keep the loaded foot in the deck frame as jog, run
                // and sprint can all arrive during the same short blend.
                first.finish=feetId==11 ? .091f : 0;
                second.start=Mathf.Clamp(.159f*dt/Mathf.Max(.001f,step),.026f,.091f);
                second.finish=second.start+.063f;
            }
            else if(sideStart || gather)
            {
                first.finish=sideStart ? .13f : .115f;
                second.start=sideStart ? .078f : .084f;
                second.finish=.192f;
            }
            else if(creep)
            {
                first.finish=.098f;
                second.start=.039f;
                second.finish=.119f;
            }
            else if(brake)
            {
                first.finish=.15f;
                second.start=.128f;
                second.finish=.229f;
            }
            else if(next==62 && speed>1.5f)
            {
                // The high trailing boot has farther to travel into the dip.
                first.finish=.171f;
                second.start=0;
                second.finish=.108f;
            }
            else if(depart)
            {
                // Turn from the pail before the hands have fully withdrawn.
                first.finish=.148f;
                second.start=.102f;
                second.finish=.206f;
            }
            else
            {
                first.finish=running ? .087f : leaving ? .09f : .119f;
                second.start=running || leaving ? .012f : .096f;
                second.finish=running ? .14f : leaving ? .119f : .204f;
            }
        }

        void Land(Foot leg,Vector3 up,float scale,ref Vector3 aim,ref Quaternion turn,ref bool down)
        {
            if(landingAge>=leg.finish) return;
            float u=Ramp(leg.start,leg.finish,landingAge);
            var begin=leg.departure.GetTransformedBy(deck);
            // The body keeps turning while the first boot leaves the pail.
            // Lead its moving target by at most 18 ms, then ease that lead to
            // zero at touchdown. Measure velocity relative to the moving deck.
            bool pivoting=leavingBucket && leg.start==0;
            if(pivoting)
            {
                var local=Quaternion.Inverse(deck.rotation)*(aim-deck.position);
                if(landingAge>dt && dt>.0001f)
                {
                    var velocity=Vector3.ProjectOnPlane(deck.rotation*(local-leg.turnTarget),up)/dt;
                    float lead=Mathf.Min(.018f,leg.finish-landingAge)*Ramp(0,.62f,u);
                    aim+=Vector3.ClampMagnitude(velocity,7.2f)*lead;
                }
                leg.turnTarget=local;
            }
            float low=Clearance(leg,begin.position-root.position,begin.rotation,scale,up);
            // A raw target may already be below the planks. Resolve it
            // before interpolating so the toe finishes its arc in the air.
            float end=Mathf.Max(.0015f,Clearance(leg,aim-root.position,turn,scale,up));
            float length=Vector3.ProjectOnPlane(aim-begin.position,up).magnitude;
            float arc=4*u*(1-u)*Mathf.Min(pivoting ? .068f : .048f,length*.18f);
            aim=Vector3.Lerp(begin.position,aim,u);
            turn=Quaternion.Slerp(begin.rotation,turn,u);
            float lift=Mathf.Lerp(low,end,u)+arc;
            aim+=up*(lift-Clearance(leg,aim-root.position,turn,scale,up));
            down=u<=0 && low<.004f;
        }

        // The authority can still be covering over a metre during the
        // landing compression. Catch that momentum on alternate boots,
        // with the landing leg chosen from the preceding running stride.
        void CatchStride(Foot leg,float p,Vector3 up,Vector3 along,float scale,
            ref Vector3 target,ref Quaternion turn,ref bool down)
        {
            if(airborne && matchLaunch && airTime<.129f)
            {
                float keep=Ramp(.129f,0,airTime);
                target=Vector3.Lerp(target,root.position+root.rotation*leg.launch.position,keep);
                turn=Quaternion.Slerp(turn,root.rotation*leg.launch.rotation,keep);
            }
            float amount=split*Ramp(.432f,.711f,p);
            if(amount<=0) return;
            bool lead=leadRight==(leg.side>0);
            float foot=Mathf.Repeat(runOn/landingStride+(lead ? 0 : .5f),1);
            // Roll off the toe and catch the deck at zero relative speed.
            // A longer middle swing avoids flicking the raised boot ahead.
            float u=Mathf.InverseLerp(.341f,1,foot);
            float swing=u<.22f ? u*u/.3432f : u>.78f ?
                1-(1-u)*(1-u)/.3432f : (u-.11f)/.78f;
            float settle=Ramp(.846f,.99f,p)*Ramp(landingSpeed*.93f,landingSpeed*.37f,step/Mathf.Max(.001f,dt));
            float catchStep=(.19f-foot+swing)*landingStride;
            float span=Mathf.Max(.15f*scale,.082f+.25f*Mathf.Abs(direction.x)*landingStride);
            float high=4*swing*(1-swing)*.113f*(1-settle);
            var strideAt=along*(catchStep*(lead ? 1-settle : 1))+root.right*(leg.side*span);
            var face=StandOn(up,root.forward+leg.side*.125f*root.right);
            float extra=airborne ? Mathf.Max(0,Clearance(leg,target-root.position,turn,scale,up)) : 0;
            strideAt+=up*(high+.0015f+extra-Clearance(leg,strideAt,face,scale,up));
            target=Vector3.Lerp(target,root.position+strideAt,amount);
            turn=Quaternion.Slerp(turn,face,amount);
            down=!airborne && p>=.752f && (foot<=.341f || lead && settle>.982f);
        }

        // Catch the approach to a ready gun in the deck frame. Save the
        // actual boots and bend directions before the stride changes, then
        // keep the lower boot under load until the other takes the weight.
        Foot catchFoot;
        Vector3 lastRoot,lastHip,runIn,incoming,travelIn;
        Pose stopBoot,swingBoot,stationMark;
        bool fixedMark,insideStep;
        float brakingAge;
        int readySide;

        bool CatchPost(int side,float scale)
        {
            bool start=side!=0 && side!=readySide;
            readySide=side;
            if(side==0 || fresh || footSample!=serial-1 || support!=0 || nearSpan || ladder || airborne)
                catchFoot=null;
            else if(start && speed>1.35f && (lastRoot-previousFeet).sqrMagnitude<.22f*.22f)
            {
                float Low(Foot leg)=>Clearance(leg,leg.last.position-lastRoot,leg.last.rotation,scale,Vector3.up);
                catchFoot=Low(left)<Low(right) ? left : right;
                if(Low(catchFoot)>.093f) catchFoot=null;
                else
                {
                    runIn=lastHip;
                    insideStep=catchFoot.side*side<0;
                    left.pivotPlane=left.lastPlane;
                    right.pivotPlane=right.lastPlane;
                    travelIn=incoming; fixedMark=false;
                    stopBoot=catchFoot.last;
                    swingBoot=(catchFoot==left ? right : left).last;
                    brakingAge=0;
                }
            }
            if(catchFoot==null) return false;
            brakingAge+=dt;
            if(brakingAge>=.263f) catchFoot=null;
            return catchFoot!=null;
        }

        void ReachPost(Foot leg,BatteryStance stance,Vector3 up,float scale,
            ref Vector3 target,ref Quaternion turn,ref bool down)
        {
            stance.Aim(leg,up,scale,ref target,ref turn,ref down);
            bool pivot=leg==catchFoot;
            var begin=(pivot ? stopBoot : swingBoot).GetTransformedBy(deck);
            var ready=begin.position;
            var face=begin.rotation;
            float height=Clearance(leg,ready-root.position,face,scale,up);
            if(pivot)
            {
                var toward=Vector3.ProjectOnPlane(deck.position+deck.rotation*runIn-ready,up);
                ready+=Vector3.ClampMagnitude(toward,.041f)*Ramp(0,.016f,brakingAge);
                face=Quaternion.Slerp(face,turn,.12f*Ramp(0,.016f,brakingAge));
                height=Mathf.Lerp(height,.0015f,Ramp(0,.016f,brakingAge));
            }
            // Use the same deck mark the normal stance would have claimed.
            // Smoothing of the post can continue during the second step.
            if(pivot && gunBlend>=.999f)
            {
                if(!fixedMark)
                {
                    var inv=Quaternion.Inverse(deck.rotation);
                    stationMark=new Pose(inv*(target-deck.position),inv*turn);
                    fixedMark=true;
                }
                var stop=stationMark.GetTransformedBy(deck);
                target=stop.position;
                turn=stop.rotation;
            }
            // Roll from the leading foot to the free one, then gather
            // the lead. Both arcs end at the existing battery stance.
            float u=pivot ? Ramp(.114f,.248f,brakingAge) : Ramp(0,.114f,brakingAge);
            float arc=4*u*(1-u);
            target=Vector3.Lerp(ready,target,u);
            turn=Quaternion.Slerp(face,turn,u);
            float high=Mathf.Lerp(height,.0015f,u)+arc*(pivot ? .079f : .042f);
            target+=up*(high-Clearance(leg,target-root.position,turn,scale,up));
            down=u>=1 || pivot && u<=0 && brakingAge>=.016f;
        }

        float sink;
        void CorrectFeet()
        {
            int previous=Plants;
            Plants=0;
            Drift=Stretch=0;
            float scale=root.lossyScale.y;
            var up=deck.rotation*Vector3.up;
            if(landingAge>=Mathf.Max(left.finish,right.finish))
                landingAge=left.finish=right.finish=0;
            landingAge+=dt;
            int id=feetId;
            float progress=feetU;
            bool lateral=id is 7 or SideL or 14 or CircleL;
            bool swapped=id is SideL or CircleL;
            var directionNow=Quaternion.Inverse(root.rotation)*Vector3.ProjectOnPlane(root.TransformDirection(direction),up);
            Vector3 travel=lateral ? Vector3.right*(swapped ? -1 : 1) :
                id is 8 or Retreat ? Vector3.back : Vector3.forward;
            var tangent=root.TransformDirection(directionNow);
            float need=0;
            bool flight=id==11 && airborne;
            bool catching=id==11 && support==0 && !nearSpan && !ladder;
            // Cannon impact already supplies the deck-relative shove. Let
            // the body leave the planks through that short ballistic arc.
            // The first boot takes weight as the rendered root catches up.
            float toss=0;
            if(id==34 && health.Disabled && !health.Staggered && !nearSpan && !ladder)
            {
                float t=progress*1.29f;
                float u=Mathf.Clamp01(t/(CharacterHealth.ThrowSeconds+.036f));
                toss=.159f*4*u*(1-u);
                hips.position+=up*toss;
            }
            var floorAt=root.position;
            if(patrolFloor && !onFlight && !flight) floorAt+=up*(levelHeight-previousFeet.y);
            if(catching && !flight && previousFeet.y is >0 and <.094f) floorAt-=up*previousFeet.y;
            bool atGun=cannon.Side!=0 && id is 55 or 56 or 57 or LoadL or RamL or HeaveL;
            // Only fade when arriving at the gun. Handing off between the
            // three upper-body clips never unplants the supporting leg.
            gunBlend=atGun ? Mathf.Max(gunBlend,Ramp(0,.88f,mix)) : 0;
            var gunPose=atGun ? GunStance : default;
            // The animation can still be running or stepping backwards
            // while the simulated gunner has already reached the post.
            var arrival=model.ReadyPost;
            bool braking=model.ShipGunner && CatchPost(arrival.Side,scale);
            var stanceAtPost=braking ? new BatteryStance(root,deck,hips,model.GunStation,arrival,1) : default;
            if(id==58 && steering && workStamp==serial)
            {
                // Ease off the lean required by the last spoke while the
                // hand transfers. The next reach can add to this offset.
                helmReach*=Mathf.Exp(-12*dt);
                hips.position+=root.rotation*helmReach;
            }
            bool stairs=id is 10 or Down;
            bool onLadder=ladder && stairs;
            // The lower landing and the ramp meet at an angle. A smoothed
            // route can already be playing stairs before a rung is underfoot.
            rungWeight=onLadder ? Mathf.MoveTowards(rungWeight,1,dt/.122f) : 0;
            rungWeight=Mathf.Min(rungWeight,Ramp(0,.85f,mix));
            if(onLadder)
            {
                rungWeight=Mathf.Min(rungWeight,Ramp(1.305f,1.673f,previousFeet.z)*Ramp(3.216f,2.94f,previousFeet.z));
                // On descent the body is farther out over the noses than
                // the collision ramp. Keep the shoulders above the knees.
                var local=Quaternion.Inverse(deck.rotation)*(root.position-deck.position);
                float shift=1.9484f+(tread-1)*.10714f-local.z;
                hips.position+=deck.rotation*Vector3.forward*
                    (Mathf.Clamp(shift,-.04f,.175f)*rungWeight);
            }
            void Target(Foot leg,int flag)
            {
                leg.brakeAxis=default;
                var boot=leg.ankle;
                var target=boot.position;
                var turn=boot.rotation;
                bool down=id is 1 or Lower;
                if(onLadder) down=TreadPose(leg,up,scale,ref target,turn);
                else if(stride>0)
                {
                    float p=Mathf.Repeat(progress+((leg.side>0)!=swapped ? 0 : .5f),1);
                    float contact=p/stance;
                    down=lateral ? contact<=1 : contact>=.146f && contact<=.685f;
                    var v=Quaternion.Inverse(root.rotation)*(target-root.position);
                    float width=lateral ? .212f : 0;
                    float distance=Vector3.Dot(v-Vector3.right*(leg.side*width*scale),travel);
                    float change=Mathf.Min(1,mix*mix*2);
                    float weight=1-Ramp(.09f,.67f,1-Vector3.Dot(directionNow,travel));
                    var plan=root.TransformDirection(travel);
                    target+=(tangent-plan)*(distance*change*weight);
                    if(id==Retreat)
                    {
                        // V13B bears weight on source frames 3–11 of 32.
                        // Cover the remaining distance over the entire free
                        // arc, even during the short transition out of guard.
                        float free=Mathf.Repeat(p-11f/32,1);
                        float u=Mathf.Clamp01(free*(32f/24));
                        float swing=u<.18f ? u*u/.2952f : u>.82f ?
                            1-(1-u)*(1-u)/.2952f : (u-.09f)/.82f;
                        float lane=leg.side>0 ? .297f : .135f;
                        float ahead=(11f/32+free-swing-lane)*stride*scale;
                        target+=root.forward*((ahead-Vector3.Dot(target-root.position,root.forward))*weight);
                    }
                    if(id==9)
                    {
                        // The source creeps straight ahead. Steer its two
                        // boot tracks along the actual travel instead of
                        // holding one against a crossing forward stride.
                        float steer=Ramp(.09f,.64f,1-direction.z)*change;
                        float span=scale*Mathf.Max(.177f,.086f+.25f*stride*Mathf.Abs(direction.x));
                        // The side step has room to start as soon as the
                        // heel releases. V09 bears weight on frames 3–12
                        // of 32, then the same boot is free until frame 35.
                        // Use that whole arc to avoid the splayed split and
                        // keep the two knees over their respective boots.
                        float free=Mathf.Repeat(p-12f/32,1);
                        float u=Mathf.Clamp01(free*(32f/23));
                        float swing=u<.15f ? u*u/.255f : u>.85f ?
                            1-(1-u)*(1-u)/.255f : (u-.075f)/.85f;
                        float straight=.248f-p+Ramp(.50f,1,p);
                        float side=.248f-12f/32-free+swing;
                        float reach=Mathf.Lerp(straight,side,Ramp(.32f,.9f,Mathf.Abs(direction.x)))*stride*scale;
                        var lane=root.position+root.right*(leg.side*span)+tangent*reach
                            -root.forward*((.066f+.031f*leg.side)*scale);
                        target+=Vector3.ProjectOnPlane(lane-target,up)*steer;
                    }
                    if(stairs)
                    {
                        float height=id==10 ? .39f/.72f : -.39f/.72f;
                        target+=up*(Mathf.Clamp(slope-height,-.48f,.48f)*distance*change);
                    }
                }
                else if(id is Turn or TurnL)
                {
                    bool lead=(id==Turn)==(leg.side>0);
                    down=lead ? progress<=.03f || progress>=.46f : progress<=.48f || progress>=.96f;
                }
                else if(id==6)
                    down=leg.side>0 ? progress<=.065f || progress>=.235f && progress<=.401f ||
                        progress>=.607f && progress<=.778f || progress>=.966f :
                        progress<=.22f || progress>=.438f && progress<=.566f || progress>=.723f;
                else if(id==11) down=progress>=.754f;
                if(!onLadder && contacts?[id] is byte[] timing)
                {
                    float frame=progress*(timing.Length-1);
                    int i=Mathf.Clamp(Mathf.FloorToInt(frame),0,timing.Length-1);
                    down=(timing[i]&timing[Mathf.Min(i+1,timing.Length-1)]&flag)!=0;
                }
                if(catching)
                {
                    CatchStride(leg,progress,up,tangent,scale,ref target,ref turn,ref down);
                    if(!flight) target+=floorAt-root.position+up*(.074f*Ramp(.756f,.72f,progress));
                }
                if(atGun) gunPose.Aim(leg,up,scale,ref target,ref turn,ref down);
                if(restingLoad)
                    ServiceStep(leg,up,scale,0,Vector3.zero,Quaternion.identity,ref target,ref turn,ref down);
                if(id is 60 or 61 && braceStamp==serial && brace>.001f)
                    ServiceStep(leg,up,scale,brace,braceShift,braceYaw,ref target,ref turn,ref down);
                if(liftStamp==serial && shelving && id is 64 or 66 or LiftChest or StowChest)
                {
                    var surface=deposit ? berth : fromLoad;
                    var offset=surface.rotation*Vector3.forward;
                    var onDeck=surface.position-root.position;
                    var advance=offset*(deposit ? -1 : 1)*DeckSession.SlideLength(little);
                    var start=onDeck+offset*(DeckSession.OnShelf(little)+(deposit ? DeckSession.SlideLength(little) : 0));
                    ServiceStep(leg,up,scale,slide,advance,Quaternion.identity,
                        ref target,ref turn,ref down,Vector3.ProjectOnPlane(start,up));
                }
                if(id==1 && leg.finish>0)
                {
                    target=leg.returnPose.position;
                    turn=leg.returnPose.rotation;
                }
                if(id is 1 or Lower && !moving && !nearSpan && support==0)
                {
                    // At rest settle both ends of the sole while preserving
                    // heading and the deliberate roll of a foot still in motion.
                    var normal=turn*(Quaternion.Inverse(bootPitch)*Vector3.forward);
                    float seat=Ramp(7,3,Vector3.Angle(normal,up));
                    turn=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(normal,up),seat)*turn;
                }
                if(id==68 && leg==right && workStamp==serial && workClip==68)
                {
                    // Reverse the partial approach applied by Attend, then
                    // aim at the final stance. Anchoring each intermediate
                    // position makes the planted boot jump as the body leans.
                    target=root.position+attendLanding+attendFacing*(target-root.position-attendStep);
                    turn=attendFacing*turn;
                }
                Land(leg,up,scale,ref target,ref turn,ref down);
                // Breathing and changes of knee height do not require a
                // fresh boot placement if the existing stance still fits.
                if(id is 1 or Lower && !moving && !fresh && footSample==serial-1 &&
                    !nearSpan && support==0 && landingAge>=leg.finish)
                {
                    var old=leg.last.GetTransformedBy(deck);
                    if((target-old.position).sqrMagnitude<.126f*.126f &&
                        Mathf.Abs(Clearance(leg,old.position-root.position,old.rotation,scale,up))<.007f)
                    {
                        target=old.position;
                        turn=old.rotation;
                    }
                }
                if(braking)
                    ReachPost(leg,stanceAtPost,up,scale,ref target,ref turn,ref down);
                bool handoff=id is 2 or 3 or 4 or 5 && leg.finish>0 && landingAge<=leg.start;
                bool treating=id==69 && (previous&flag)!=0;
                if(!braking && !atGun && mix<.8f && !handoff && !treating || flight || toss>.0001f) down=false;
                if(stairs && !onFlight && !onLadder && support==0 && !flight)
                {
                    var local=Quaternion.Inverse(deck.rotation)*(target-deck.position);
                    // On the clear planks beyond both landings, stop the
                    // trailing foot at the deck even as the stride levels off.
                    float deckY=previousFeet.y<DeckLayout.Hold+.08f ? DeckLayout.Hold : 0;
                    if(Mathf.Abs(previousFeet.y-deckY)<.08f && !DeckLayout.Opening(local.x,local.z))
                        target+=up*Mathf.Max(0,deckY+.0015f-Clearance(leg,target-deck.position,turn,scale,up));
                }
                if(stairs && !flight && support==0 && (onLadder || rungWeight>0 || !model.HomeDeck || model.HomeDeck.OnJackal) &&
                    Mathf.Abs(previousFeet.x)<.73f &&
                    previousFeet.z>1.18f && previousFeet.z<3.41f)
                {
                    float clear=0;
                    void Lip(Vector3 mark)
                    {
                        var at=Quaternion.Inverse(deck.rotation)*(target+turn*mark*scale-deck.position);
                        float floor=DeckLayout.Hold;
                        if(at.z>2.917f && at.y>-.303f)
                            floor=Mathf.Lerp(-.143f,0,Ramp(2.917f,2.94f,at.z));
                        clear=Mathf.Max(clear,floor+.002f-at.y);
                    }
                    // At the lip this part of the outer welt can be the
                    // last point above the deck while the toe hangs clear.
                    Lip(new Vector3(leg.side*.057590f,.170756f,-.038412f));
                    foreach(var edge in shoeEdge)
                    {
                        var mark=edge;
                        mark.x*=-leg.side;
                        Lip(mark);
                    }
                    target+=up*clear;
                }
                if(nearSpan && !flight) OnTimber(leg,scale,ref target,ref turn,ref down);
                else if(onFlight && !flight) down=BoardPose(leg,up,scale,ref target,ref turn);
                else if(!stairs && !flight)
                {
                    float height=Clearance(leg,target-floorAt,turn,scale,up);
                    // An unweighted sprint boot must clear the planks
                    // before swinging ahead. Drop the heel only as its
                    // deck-relative speed comes down for the next plant.
                    bool travelling=id is 2 or 3 or 4 or 5 or 6 or 7 or SideL or 8 or 9 or Retreat ||
                        atGun && gunBlend<.999f || id is 65 or CarryChest && !restingLoad;
                    if(!braking && !down && (previous&flag)==0 && travelling &&
                        footSample==serial-1 && support==0 && dt>.0001f)
                    {
                        var movement=target-deck.position-deck.rotation*leg.last.position;
                        var rate=Vector3.ProjectOnPlane(movement,up).magnitude/dt;
                        // A light shuffle still peels off the deck before
                        // it travels. A fast swing uses the same 41 mm cap.
                        float liftOff=.009f*Ramp(.13f,.91f,rate)+.032f*Ramp(.46f,5.92f,rate);
                        if(liftOff>height)
                        {
                            target+=up*(liftOff-height);
                            height=liftOff;
                        }
                    }
                    float lift=.0015f-height;
                    if(lift>0 || down && lift>-.033f) target+=up*lift;
                    if(down && lift<=-.033f) down=false;
                }
                if(down)
                {
                    if((previous&flag)==0)
                    {
                        var inv=Quaternion.Inverse(deck.rotation);
                        leg.anchor=inv*(target-deck.position);
                        leg.planted=inv*turn;
                    }
                    var pinned=deck.position+deck.rotation*leg.anchor;
                    // Do not pull a boot through a step edge or hold it across a teleport.
                    var gap=pinned-target;
                    if(gap.sqrMagnitude>.158f*.158f ||
                        nearSpan && Mathf.Abs(SoleGap(leg,pinned,deck.rotation*leg.planted,scale)-.002f)>.006f ||
                        !nearSpan && !stairs && !onFlight && Mathf.Abs(Vector3.Dot(gap,up))>.003f)
                        down=false;
                    else
                    {
                        target=pinned;
                        turn=deck.rotation*leg.planted;
                        if(nearSpan)
                            target+=home.rotation*Vector3.up*Mathf.Max(0,.002f-SoleGap(leg,pinned,turn,scale));
                        else if(!stairs && !onFlight) target+=up*Mathf.Max(0,.0015f-Clearance(leg,pinned-floorAt,turn,scale,up));
                        Plants|=flag;
                    }
                }
                bool loadRelease=id is 65 or CarryChest && !restingLoad;
                bool toeOff=(id is 2 or 3 or 4 or 5 or 6 or 7 or SideL or 8 or 9 or Retreat || leavingBucket || catching && !flight) &&
                    Clearance(leg,target-floorAt,turn,scale,up)<.014f;
                float release=loadRelease ? .032f : .019f;
                if(!braking && !down && (previous&flag)!=0 && (loadRelease || toeOff) &&
                    landingAge>=leg.finish && footSample==serial-1 && !nearSpan && support==0 &&
                    (target-deck.position-deck.rotation*leg.last.position).sqrMagnitude>release*release)
                {
                    // A planted boot can turn well past the original
                    // foot line. Roll off that real sole before the arc.
                    leg.departure=leg.last;
                    leg.start=landingAge-dt;
                    leg.finish=leg.start+(loadRelease ? .073f : .058f);
                    Land(leg,up,scale,ref target,ref turn,ref down);
                }
                leg.aim=target;
                leg.turn=turn;
            }
            Target(left,1);
            Target(right,2);

            if(atGun) gunPose.Balance(left,right,up,mix);
            if(braking)
            {
                var carry=deck.position+deck.rotation*(runIn+travelIn*(.012f*Ramp(0,.028f,brakingAge)));
                if(insideStep)
                {
                    // With the inside boot down the body turns away from the
                    // bore. Carry the shoulder round the breech as the free
                    // foot passes instead of snapping back towards the post.
                    carry+=deck.rotation*(travelIn*(.034f*Ramp(.039f,.129f,brakingAge))
                        -arrival.PushForward*(.102f*Ramp(.009f,.077f,brakingAge)));
                }
                var blend=insideStep ? Ramp(.092f,.247f,brakingAge) : Ramp(.044f,.233f,brakingAge);
                hips.position=Vector3.Lerp(carry,hips.position,blend);
                float bend=insideStep ? .040f*Ramp(0,.061f,brakingAge)*Ramp(.133f,.063f,brakingAge) :
                    .053f*Ramp(0,.087f,brakingAge)*Ramp(.204f,.134f,brakingAge);
                hips.position-=up*bend;
            }
            // Choose one height for the pelvis before solving either knee.
            // Lowering partway through a swing lets a foot reach the deck
            // without a sudden drop at the instant the sole takes weight.
            var vertical=nearSpan ? root.up : up;
            void LowerFor(Foot leg,int flag)
            {
                bool down=(Plants&flag)!=0;
                if(!down && !stairs && !onFlight && !nearSpan && !atGun && !(catching && !flight)) return;
                float span=Vector3.Distance(leg.knee.position,leg.thigh.position)+
                    Vector3.Distance(leg.ankle.position,leg.knee.position)-.0015f;
                var delta=leg.thigh.position-leg.aim;
                float maxDrop=Mathf.Sqrt(Mathf.Max(0,span*span-Vector3.ProjectOnPlane(delta,vertical).sqrMagnitude));
                float drop=Vector3.Dot(delta,vertical)-maxDrop;
                if(!down && (atGun || catching))
                {
                    float high=Clearance(leg,leg.aim-root.position,leg.turn,scale,up);
                    drop*=Ramp(.115f,.007f,high);
                }
                need=Mathf.Max(need,drop);
            }
            LowerFor(left,1);
            LowerFor(right,2);
            float limit=onFlight ? .246f : stairs || nearSpan ? .205f : atGun ? .19f : .099f;
            sink=Mathf.Clamp(Mathf.Max(need,Mathf.MoveTowards(sink,0,dt*.89f)),0,limit);
            if(sink>0) hips.position-=vertical*sink;
            void Place(Foot leg,int flag)
            {
                if((leg.aim-leg.ankle.position).sqrMagnitude<=1e-10f && (Plants&flag)==0) return;
                if(braking && brakingAge<.117f)
                    leg.brakeAxis=Vector3.Slerp(deck.rotation*leg.pivotPlane,stanceAtPost.StepDirection(leg).normalized,
                        Ramp(0,.117f,brakingAge));
                float gap=leg.Fit(leg.aim,leg.turn,braking ? stanceAtPost.StepDirection(leg) :
                    atGun ? gunPose.StepDirection(leg) : root.forward+leg.side*.17f*root.right,atGun || braking);
                Stretch=Mathf.Max(Stretch,gap);
                if((Plants&flag)!=0) Drift=Mathf.Max(Drift,(leg.ankle.position-leg.aim).magnitude);
            }
            Place(left,1);
            Place(right,2);
            if(!nearSpan && !onLadder && !flight && support==0)
            {
                var inverse=Quaternion.Inverse(deck.rotation);
                Pose Capture(Transform boot)=>new Pose(inverse*(boot.position-deck.position),inverse*boot.rotation);
                left.last=Capture(left.ankle);
                right.last=Capture(right.ankle);
                if(model.ShipGunner)
                {
                    incoming=dt>.0001f ? Vector3.ClampMagnitude(Vector3.ProjectOnPlane((previousFeet-lastRoot)/dt,Vector3.up),4.5f) : default;
                    lastRoot=previousFeet;
                    lastHip=inverse*(hips.position-deck.position);
                    Vector3 Plane(Foot leg)=>inverse*Vector3.ProjectOnPlane(leg.knee.position-leg.thigh.position,
                        leg.ankle.position-leg.thigh.position).normalized;
                    left.lastPlane=Plane(left);
                    right.lastPlane=Plane(right);
                }
                footSample=serial;
            }
        }

        // Short weight-bearing shuffle at the shoring or at a loaded rack.
        // Pick up the leading foot first and set it down before the other
        // one passes. The supporting boot stays fixed in the deck frame.
        void ServiceStep(Foot leg,Vector3 up,float scale,float shift,Vector3 travel,Quaternion yaw,
            ref Vector3 target,ref Quaternion turn,ref bool down,Vector3 origin=default)
        {
            bool lead=Vector3.Dot(travel,root.right)>.05f ? leg.side>0 : leg.side<0;
            float u=lead ? Ramp(.002f,.493f,shift) : Ramp(.506f,.998f,shift);
            float lift=4*u*(1-u);
            var face=Quaternion.Slerp(Quaternion.identity,yaw,u)*root.rotation;
            bool shelf=liftStamp==serial && shelving;
            var centre=face*new Vector3(leg.side*(shelf ? .206f : .156f),0,-.052f-leg.side*.044f);
            turn=StandOn(up,face*Quaternion.Euler(0,leg.side*11,0)*Vector3.forward);
            target=root.position+origin+centre+Vector3.ProjectOnPlane(travel,up)*u;
            target+=up*(lift*.067f+.0015f-Clearance(leg,target-root.position,turn,scale,up));
            down=lift<.002f;
        }
    }
}
