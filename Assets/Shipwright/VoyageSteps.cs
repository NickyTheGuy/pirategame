using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class VoyageMotion
    {
        Pose deck,received;
        int support,receivedOn=-1;
        bool supported,plank;
        Vector3 previousFeet,direction=Vector3.forward,gravity;
        float bearing,yawRate,pivot,turnWait;
        float stepAge,travelled,stopAge,speed,step,dz,slope;
        float airTime,landTime,phase,stride,stance;
        bool moving;
        int gait;

        // For attackers the simulation pose can still be relative to the
        // home ship. Store anchors on the ship under the boot, not the parent.
        internal void Support(in Pose localDeck,int which)
        {
            received=localDeck;
            receivedOn=Time.frameCount;
            if(!supported || support!=which) fresh=true;
            support=which;
            supported=true;
        }

        internal void Crossing(in BoardingDeck cross,in Pose shown,Vector3 point,bool away)
        {
            if(away)
            {
                Support(shown,2);
                return;
            }
            int lane=cross.PathAt(point);
            var near=cross.Near(lane);
            var end=cross.Far(lane);
            float t=Mathf.InverseLerp(near.x,end.x,point.x);
            if(t<=0 || t>=1 || Mathf.Abs(cross.Plank(t,lane).z-point.z)>Boarding.HalfWidth+.28f) return;
            // Use the same translating, pitching timber for both feet. Its
            // rotation is measured from the near hinge, not the walker.
            var far=shown.position+shown.rotation*cross.There(end);
            var axis=(far-near).normalized;
            var up=Vector3.ProjectOnPlane(Vector3.up,axis).normalized;
            Support(new Pose(near,Quaternion.LookRotation(axis,up)),1);
        }

        void StepOnDeck()
        {
            // The fleet exhibition also borrows a detached sailor to bake its statues.
            var frame=role==PirateModel.Player || !root.parent ? Pose.identity :
                new Pose(root.parent.position,root.parent.rotation);
            if(receivedOn!=Time.frameCount)
            {
                if(supported) fresh=true;
                supported=false;
                support=0;
            }
            deck=supported ? received.GetTransformedBy(frame) : frame;
            plank=support==1;
            if(supported && !health.Dead)
            {
                var normal=deck.rotation*Vector3.up;
                root.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(root.forward,normal),normal);
            }
            var inv=Quaternion.Inverse(deck.rotation);
            var feet=inv*(root.position-deck.position);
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
            float incline=!airborne && step>.0001f && !plank ? Mathf.Clamp(dz/step,-1.4f,1.4f) : 0;
            slope=Mathf.Lerp(slope,incline,1-Mathf.Exp(-12*dt));
            if(airborne)
            {
                landTime=0;
                airTime+=dt;
            }
            else
            {
                if(airTime>0) landTime=.28f;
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
                if(stopAge>0 && duck<=.025f)
                {
                    u=Mathf.Lerp(.682f,1,1-stopAge/.255f);
                    return 6;
                }
                u=Mathf.Repeat(clock*tempo*.25f+persona,1);
                return 1;
            }
            if(plank) return Cycle(12,1.45f,.56f,out u);
            if(duck>.5f) return Cycle(9,1.22f,.55f,out u);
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

        sealed class Foot
        {
            internal readonly Transform ankle,knee,thigh;
            internal readonly float side;
            internal Vector3 anchor;
            internal Quaternion planted;
            internal Foot(Transform boot,float sign)
            {
                ankle=boot; knee=ankle.parent; thigh=knee.parent; side=sign;
            }

            // Preserve the authored bend plane and both bone lengths. Do not
            // stretch a calf to maintain a stale anchor after a discontinuity.
            internal float Fit(Vector3 goal,Quaternion attitude,Vector3 ahead)
            {
                var hip=thigh.position;
                var old=knee.position;
                var target=goal-hip;
                float a=(old-hip).magnitude,b=(ankle.position-old).magnitude;
                float length=target.magnitude;
                if(length<.001f || a<.001f || b<.001f) return 0;
                var axis=target/length;
                float d=Mathf.Clamp(length,Mathf.Abs(a-b)+.001f,a+b-.0003f);
                float x=(a*a-b*b+d*d)/ (2*d);
                var bend=Vector3.ProjectOnPlane(old-hip,axis);
                var natural=Vector3.ProjectOnPlane(ahead,axis).normalized;
                if(bend.sqrMagnitude<.000025f || Vector3.Dot(bend,natural)<-.025f) bend=natural;
                var to=axis*x+bend.normalized*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
                thigh.rotation=Quaternion.FromToRotation(old-hip,to)*thigh.rotation;
                knee.rotation=Quaternion.FromToRotation(ankle.position-knee.position,goal-knee.position)*knee.rotation;
                ankle.rotation=attitude;
                return Mathf.Max(0,length-d);
            }
        }

        Foot left,right;
        void CorrectFeet()
        {
            int previous=Plants;
            Plants=0;
            Drift=Stretch=0;
            float scale=root.lossyScale.y;
            var up=deck.rotation*Vector3.up;
            bool lateral=Id is 7 or SideL or 14 or CircleL;
            bool swapped=Id is SideL or CircleL;
            var directionNow=Quaternion.Inverse(root.rotation)*Vector3.ProjectOnPlane(root.TransformDirection(direction),up);
            Vector3 travel=lateral ? Vector3.right*(swapped ? -1 : 1) :
                Id is 8 or Retreat ? Vector3.back : Vector3.forward;
            var tangent=root.TransformDirection(directionNow);
            void Place(Foot leg,int flag)
            {
                var boot=leg.ankle;
                var target=boot.position;
                var turn=boot.rotation;
                bool down=Id is 1 or Lower;
                if(stride>0)
                {
                    float p=Mathf.Repeat(Progress+((leg.side>0)!=swapped ? 0 : .5f),1);
                    float contact=p/stance;
                    down=lateral ? contact<=1 : contact>=.146f && contact<=.685f;
                    // Remove lateral skating on diagonal inputs. Redirect the
                    // stride around each hip, preserving the stance width.
                    var v=Quaternion.Inverse(root.rotation)*(target-root.position);
                    float width=lateral ? .212f : 0;
                    float distance=Vector3.Dot(v-Vector3.right*(leg.side*width*scale),travel);
                    float change=Mathf.Min(1,mix*mix*2);
                    float weight=1-Ramp(.09f,.67f,1-Vector3.Dot(directionNow,travel));
                    var plan=root.TransformDirection(travel);
                    target+=(tangent-plan)*(distance*change*weight);
                    if(Id is 10 or Down)
                    {
                        float height=Id==10 ? .39f/.72f : -.39f/.72f;
                        target+=up*(Mathf.Clamp(slope-height,-.48f,.48f)*distance*change);
                    }
                }
                else if(Id is Turn or TurnL)
                {
                    bool lead=(Id==Turn)==(leg.side>0);
                    down=lead ? Progress<=.03f || Progress>=.46f : Progress<=.48f || Progress>=.96f;
                }
                else if(Id==6)
                    down=leg.side>0 ? Progress<=.065f || Progress>=.235f && Progress<=.401f ||
                        Progress>=.607f && Progress<=.778f || Progress>=.966f :
                        Progress<=.22f || Progress>=.438f && Progress<=.566f || Progress>=.723f;
                else if(Id==11)
                    down=Progress>=.754f;
                if(mix<.8f || fresh) down=false;
                if(down)
                {
                    if((previous&flag)==0)
                    {
                        var inv=Quaternion.Inverse(deck.rotation);
                        leg.anchor=inv*(target-deck.position);
                        leg.planted=inv*turn;
                    }
                    var pinned=deck.position+deck.rotation*leg.anchor;
                    // During a discontinuity step free instead of straightening
                    // the knee beyond its actual reach.
                    if((pinned-target).sqrMagnitude>.158f*.158f) down=false;
                    else
                    {
                        target=pinned;
                        turn=deck.rotation*leg.planted;
                        Plants|=flag;
                    }
                }
                if((target-boot.position).sqrMagnitude>1e-10f || down)
                {
                    float gap=leg.Fit(target,turn,root.forward+leg.side*.17f*root.right);
                    Stretch=Mathf.Max(Stretch,gap);
                    if(down) Drift=Mathf.Max(Drift,(boot.position-target).magnitude);
                }
            }
            Place(left,1);
            Place(right,2);
        }
    }
}
