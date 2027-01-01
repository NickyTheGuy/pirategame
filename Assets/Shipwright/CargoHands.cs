using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Move the existing instance from the deck to the hands and back.
        // The inventory, carrier and destination are always the server's.
        int handParcel;
        float parcelAge;
        float parcelReach,parcelCurl,startReach,startCurl,parcelCloseness;
        bool puttingDown,slidingParcel;
        UnityEngine.Pose fromParcel;
        Quaternion parcelSide;
        static float EaseParcel(float age,float from,float to) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,age));

        void ReleaseParcel()
        {
            handParcel=0;
            sleeves.Root.gameObject.SetActive(false);
        }

        // Extent of the tilted case from the bottom pivot along an axis.
        static float CornerDepth(bool small,Quaternion frame,Vector3 axis)
        {
            var along=Quaternion.Inverse(frame)*axis;
            return Mathf.Abs(along.x)*(small ? .255f : .384f)+Mathf.Abs(along.z)*(small ? .179f : .306f)
                -Mathf.Min(0,along.y)*(small ? .388f : .602f);
        }

        // Looking up with a loaded crate can tip the far corner through
        // the next shelf. Tuck the load into the waist as the rack pitches.
        static void TuckParcel(Transform rack,bool small,Vector3 eye,ref Vector3 point,ref Quaternion turn,
            int columns=CargoRack.Standard)
        {
            if(!rack || !rack.gameObject.activeSelf) return;
            var p=rack.InverseTransformPoint(point);
            float end=CargoRack.Radius(columns);
            if(p.z<-1.4f || p.z>1.5f || Mathf.Abs(p.x)>end+1.28f || p.y>2.6f || p.y<-.5f) return;
            var frame=Quaternion.Inverse(rack.rotation)*turn;
            float back=.348f+CornerDepth(small,frame,Vector3.forward)-p.z;
            if(back<=0) return;
            float side=Mathf.Abs(p.x)-CornerDepth(small,frame,Mathf.Sign(p.x)*Vector3.right);
            float bottom=p.y-CornerDepth(small,frame,Vector3.up);
            float weight=(1-EaseParcel(side,end,end+.29f))*EaseParcel(p.z,-1.4f,-.85f)
                *(1-EaseParcel(bottom,1.39f,1.62f));
            // Level the load about the held handles before tucking it in.
            // A tilted lid can touch the shelf well before the handles do.
            if(back*weight>.015f)
            {
                var before=turn*Vector3.up;
                var level=Quaternion.FromToRotation(before,rack.up)*turn;
                turn=Quaternion.Slerp(turn,level,EaseParcel(back,.015f,.35f)*weight);
                point+=(before-turn*Vector3.up)*(small ? .071f : .268f);
                p=rack.InverseTransformPoint(point);
                frame=Quaternion.Inverse(rack.rotation)*turn;
                back=Mathf.Max(0,.348f+CornerDepth(small,frame,Vector3.forward)-p.z);
                bottom=p.y-CornerDepth(small,frame,Vector3.up);
            }
            back*=weight;
            point+=rack.forward*back-rack.up*Mathf.Min(.65f*back,Mathf.Max(0,bottom-.018f));
            // At the rail the lid may be directly below the sailor. Keep
            // the far handle within reach while both forearms are bent.
            var to=eye-point-turn*Vector3.up*(small ? .071f : .268f);
            var across=turn*Vector3.right*(small ? .255f : .401f);
            float Raise(Vector3 gap)
            {
                float down=Vector3.Dot(rack.up,gap);
                float horizontal=(gap-rack.up*down).sqrMagnitude;
                return down-Mathf.Sqrt(Mathf.Max(.16f,.884f*.884f-horizontal));
            }
            float lift=Mathf.Max(Raise(to-across),Raise(to+across));
            point+=rack.up*Mathf.Clamp(lift,0,.29f)*EaseParcel(back,0,.094f);
        }

        // Both tiers have a lip and side posts. Get the whole footprint
        // into the aisle before raising or turning a load. The berth may
        // be pitching under a prize crew, so solve in its frame each tick.
        static void SlideParcel(Transform item,bool small,UnityEngine.Pose berth,UnityEngine.Pose held,
            float inside,float raised,bool upper,float turn=-1,float aisle=1)
        {
            var local=Quaternion.Inverse(berth.rotation);
            var frame=Quaternion.Slerp(Quaternion.identity,local*held.rotation,turn<0 ? raised : turn);
            var seat=new Vector3(0,.008f*4*inside*(1-inside),aisle*SlideLength(small)*(1-inside));
            var at=Vector3.Lerp(seat,local*(held.position-berth.position),raised);
            if(raised>0)
            {
                // A long corner sweeps further than the short end. Leave
                // room for the full tilted case above the outboard edge.
                at.z=aisle*Mathf.Max(aisle*at.z,.348f+CornerDepth(small,frame,aisle*Vector3.forward));
                // Turn below the eye on the way to a high shelf, then
                // lift the level base over its lip. The top tier's floor
                // is still the bottom of the hold.
                float sweep=4*raised*(1-raised);
                if(upper) at.y-=(small ? .06f : .26f)*sweep*sweep;
                float floor=upper ? -.05f-PrizeHold.Shelf : -.05f;
                at.y=Mathf.Max(at.y,CornerDepth(small,frame,Vector3.up)+floor);
            }
            item.SetPositionAndRotation(berth.position+berth.rotation*at,berth.rotation*frame);
        }

        void LiftLocal(Parcel box,Transform item,bool known,bool rack,UnityEngine.Pose stored)
        {
            bool small=box.Small;
            var eye=eyes.transform;
            item.gameObject.SetActive(true);
            if(handParcel!=box.Data.Id || puttingDown)
            {
                if(sleeves==null)
                {
                    sleeves=new PirateModel(PirateModel.Player,eye,armsOnly:true);
                    carryMesh=sleeves.FirstPersonArms();
                }
                sleeves.Root.gameObject.SetActive(true);
                sleeves.Dress(Bag?.Outfit ?? 0,attire:Bag?.Attire ?? 0,face:LocalFace);
                // A quick second lift can reverse a put-down before the
                // fingers let go. Keep the same handles and wrist angles.
                bool takingBack=handParcel==box.Data.Id;
                startReach=takingBack ? parcelReach : 0;
                startCurl=takingBack ? parcelCurl : 0;
                handParcel=box.Data.Id;
                puttingDown=false;
                slidingParcel=known && rack && !takingBack;
                fromParcel=new UnityEngine.Pose(item.position,item.rotation);
                parcelAge=known ? 0 : 1;
                // The carrier kept the nearest pair of handles on pickup.
                // Keep the same side when reversing an unfinished release.
                if(!takingBack)
                    parcelSide=box.Data.Outward ? Quaternion.identity : Quaternion.Euler(0,180,0);
            }

            float duration=slidingParcel ? (small ? .65f : .77f) : (small ? .47f : .60f);
            float t=parcelAge=Mathf.MoveTowards(parcelAge,1,Time.deltaTime/duration);
            float pull=EaseParcel(t,.24f,.81f);
            float check=EaseParcel(t,.56f,.80f)-EaseParcel(t,.80f,1);
            var gait=handMotion.Offset*(small ? .9f : .63f);
            var turn=handMotion.Angle*(small ? .78f : .59f);
            var centre=eye.TransformPoint(new Vector3(0,small ? -.309f : -.36f,
                small ? .541f : .682f)+gait+new Vector3(.009f,.023f,-.015f)*check);
            var frame=eye.rotation*Quaternion.Euler(turn+new Vector3((small ? -8 : 3)-2.5f*check,0,1.8f*check));
            var destination=centre-frame*Vector3.up*(small ? .071f : .268f);
            TuckParcel(homeShelf,small,eye.position,ref destination,ref frame);
            TuckParcel(enemyShelf,small,eye.position,ref destination,ref frame);
            TuckParcel(portShelf,small,eye.position,ref destination,ref frame,portColumns);
            if(slidingParcel && t<1)
            {
                if(rack) fromParcel=stored;
                SlideParcel(item,small,fromParcel,new UnityEngine.Pose(destination,frame*parcelSide),
                    1-EaseParcel(t,.16f,.46f),EaseParcel(t,.46f,.86f),box.Data.Source>=3);
            }
            else
            {
                var position=Vector3.Lerp(fromParcel.position,destination,pull);
                var angle=Quaternion.Slerp(fromParcel.rotation,frame*parcelSide,EaseParcel(t,.21f,.78f));
                item.SetPositionAndRotation(position,angle);
            }
            parcelReach=Mathf.Lerp(startReach,1,EaseParcel(t,0,.24f));
            parcelCurl=Mathf.Lerp(startCurl,1,EaseParcel(t,.17f,.63f));
            HoldHandles(item,small);
        }

        void PutDown(bool small,Transform item,UnityEngine.Pose shelf,Transform destination,bool upper)
        {
            bool rack=destination!=null;
            if(!puttingDown)
            {
                puttingDown=true;
                slidingParcel=rack;
                float gap=Mathf.Abs(Vector3.Dot(eyes.transform.position-item.position,item.forward));
                parcelCloseness=1-EaseParcel(gap,small ? .17f : .29f,small ? .39f : .49f);
                startReach=parcelReach;
                startCurl=parcelCurl;
                parcelAge=0;
                fromParcel=new UnityEngine.Pose(item.position,item.rotation);
            }
            float duration=rack ? (small ? .55f : .67f) : (small ? .31f : .42f);
            float t=parcelAge=Mathf.MoveTowards(parcelAge,1,Time.deltaTime/duration);
            if(rack)
            {
                // A loose case may arrive latch first. Both orientations
                // still approach the same open face of the rack.
                float aisle=Vector3.Dot(shelf.rotation*Vector3.forward,destination.forward)<0 ? -1 : 1;
                SlideParcel(item,small,shelf,fromParcel,EaseParcel(t,.62f,.97f),
                    1-EaseParcel(t,.065f,.62f),upper,1-EaseParcel(t,.012f,.54f),aisle);
            }
            else
            {
                float lower=EaseParcel(t,.145f,.95f);
                // Carry the bottom over the edge, then let its weight settle.
                var over=eyes.transform.forward*(.093f*(EaseParcel(t,0,.22f)-EaseParcel(t,.26f,.61f)))+
                    Vector3.up*((small ? .053f : .083f)*4*lower*(1-lower));
                var position=Vector3.Lerp(fromParcel.position,shelf.position,lower)+over*startCurl;
                var angle=Quaternion.Slerp(fromParcel.rotation,shelf.rotation,EaseParcel(t,.19f,.86f));
                item.SetPositionAndRotation(position,angle);
            }
            if(t>=1) { ReleaseParcel(); return; }
            // If the order was reversed during the approach, withdraw from
            // that open-hand position without pulling the chest up first.
            parcelReach=startReach*(1-(rack ? EaseParcel(t,.104f,.478f) : EaseParcel(t,small ? .065f : .081f,.33f)));
            HoldHandles(item,small);
        }

        void HoldHandles(Transform item,bool small)
        {
            var eye=eyes.transform;
            var frame=item.rotation*parcelSide;
            // Lowest arc of the rope (24 segments) or the brass ring (18).
            // Solve in prop space even while turning or setting it down.
            var centre=item.position+frame*Vector3.up*(small ? .071f : .268f);
            bool delivering=slidingParcel && puttingDown;
            // A quarter turn sweeps the long corners past the released hands.
            // Bring the open wrists back to the chest until the case is clear.
            float crossing=small ? 0 : Mathf.Abs(Vector3.Dot(frame*Vector3.right,eye.forward));
            void Arm(int side,out Vector3 palm,out Quaternion turn,out float curl)
            {
                // Set the palm outside the brass hoop so the three
                // middle pads can roll under its lower arc.
                // The rope rises towards its ends. Seat the fingers under
                // the rising arc, clear of the strand nearest the sleeve.
                var grip=centre+frame*(small ? new Vector3(side*.286f,.031f,-.005f) :
                    new Vector3(side*.3985f,-.0125f,.011f));
                grip+=frame*new Vector3(0,small ? .047f : .107f,small ? -.132f : -.24f)*(1-parcelCurl);
                Vector3 free;
                if(delivering)
                {
                    // Let go while facing the case. Leave both palms extended
                    // behind the broad face as the weight moves onto the shelf.
                    float release=1-parcelReach;
                    var wide=small ? .32f : .492f;
                    var withdraw=EaseParcel(release,.41f,1);
                    free=eye.TransformPoint(side*Mathf.Lerp(wide,.227f,withdraw),
                        Mathf.Lerp(-.285f,-.489f,withdraw),Mathf.Lerp(.458f,.17f,withdraw));
                }
                else free=eye.TransformPoint(side*(small ? .346f : .476f+.036f*crossing),
                    -.493f,.34f-.108f*crossing);
                // A deck-level pickup can start more than a metre beyond
                // reach. Lead open hands towards the corners. Close only
                // when both handles have arrived within the working arc.
                var toward=grip-eye.position;
                float distance=toward.magnitude;
                float reach=parcelReach*(1-.47f*EaseParcel(distance,1.06f,1.84f));
                // Leave room for the far hand to follow a little deck roll
                // once both grips are seated.
                float range=!small && !puttingDown ? .895f+.012f*EaseParcel(parcelAge,.81f,.96f) : .895f;
                var stop=eye.position+Vector3.ClampMagnitude(toward,range);
                palm=Vector3.Lerp(free,stop,reach);
                palm+=eye.right*(.109f*4*reach*(1-reach)*side);
                if(delivering && reach>0)
                {
                    // When the body is directly over the lid, lift the
                    // fingers clear before turning away from the shelf.
                    if(parcelCloseness>0)
                    {
                        float rise=small ? EaseParcel(parcelAge,.027f,.177f) : EaseParcel(parcelAge,.082f,.203f);
                        float loose=EaseParcel(parcelAge,.148f,.416f);
                        var high=grip+frame*new Vector3(side*.058f,small ? .467f : .49f,0);
                        var low=eye.TransformPoint(side*.227f,-.489f,.17f);
                        palm=Vector3.Lerp(palm,Vector3.Lerp(high,low,loose),
                            rise*parcelCloseness*(1-EaseParcel(parcelAge,.416f,.478f)));
                        if(!small)
                        {
                            // Unhook below the rope before lifting both hands over the lid.
                            float slide=.058f*EaseParcel(parcelAge,.052f,.083f)*(1-rise);
                            float unhook=.002f*EaseParcel(parcelAge,.038f,.05f)*(1-EaseParcel(parcelAge,.069f,.091f));
                            palm+=frame*new Vector3(side*slide,-.25f*slide-unhook,0)*parcelCloseness;
                        }
                    }
                    // As the box swings into the next berth the near corner
                    // goes past one palm. Follow the corner onto its face.
                    var p=Quaternion.Inverse(frame)*(palm-centre);
                    float slack=Mathf.Max(EaseParcel(distance,.895f,.995f),1-EaseParcel(reach,.69f,.97f));
                    float width=(small ? .255f : .3985f)+.039f*slack;
                    float extent=Mathf.Max(Mathf.Abs(p.x)/width,Mathf.Abs(p.z)/(small ? .243f : .389f));
                    if(extent<1)
                    {
                        float lift=EaseParcel(p.y,small ? .35f : .397f,small ? .423f : .485f);
                        float gain=(1-lift)*EaseParcel(reach,0,.15f)*(1/Mathf.Max(extent,.45f)-1);
                        palm+=frame*new Vector3(p.x,0,p.z)*gain;
                    }
                }
                else if((!puttingDown || parcelCurl<1) && parcelReach>0)
                {
                    // Reach around the case, keeping the spread fingers off
                    // the near corners until they can roll onto the rope.
                    var p=Quaternion.Inverse(frame)*(palm-centre);
                    float width=(small ? .255f : .3985f)+(small ? .010f : .008f)*EaseParcel(distance,.895f,.986f);
                    float edge=small ? .182f : .337f;
                    float overlap=1-EaseParcel(Mathf.Abs(p.z),edge,edge+.14f);
                    palm+=frame*Vector3.right*(side*overlap*Mathf.Max(0,width-side*p.x));
                }
                var wrap=small ? frame*Quaternion.Euler(10.5f,12*side,25*side) : frame;
                float pressure=EaseParcel(reach,.70f,1)*parcelCurl*(1-EaseParcel(distance,.895f,1.09f));
                // Let the fingers slide free of a brass ring before opening
                // the palm. Over a close lid, bring the open hands up earlier.
                if(delivering)
                {
                    float open=small ? Mathf.Lerp(.106f,.037f,parcelCloseness) : .037f;
                    pressure*=1-EaseParcel(parcelAge,open,Mathf.Lerp(small ? .22f : .192f,.116f,parcelCloseness));
                }
                else if(puttingDown && !small) pressure*=1-EaseParcel(parcelAge,.081f,.181f);
                if(!puttingDown)
                {
                    // Open outside the hinge and reach under the hanging
                    // rope. The fingers curl as the handles come within reach.
                    float clear=small ? .042f*EaseParcel(distance,.888f,.959f)*(1-EaseParcel(distance,1.055f,1.242f)) :
                        .054f*EaseParcel(distance,.884f,.908f)*(1-EaseParcel(distance,1.096f,1.51f));
                    // On an upper shelf the rope sweeps both palms while
                    // the box is still sliding towards the carrier.
                    if(slidingParcel && !small)
                        clear=Mathf.Max(clear,.054f*(1-EaseParcel(parcelCurl,.78f,.98f))*EaseParcel(parcelReach,0,.45f));
                    // A turn beside the shelf can extend the far arm again.
                    // Keep both hands seated once the lift has settled.
                    clear*=1-EaseParcel(parcelAge,.81f,.96f);
                    if(!small) pressure*=1-EaseParcel(clear,.0001f,.021f);
                    palm+=frame*new Vector3(side*clear,-(small ? .12f : .6f)*clear,0);
                }
                else if(!small)
                {
                    float slip=.015f*EaseParcel(parcelAge,delivering ? .052f : .081f,.132f)*(1-EaseParcel(parcelAge,.232f,.366f));
                    float back=delivering ? .022f*EaseParcel(distance,.895f,.916f)*(1-EaseParcel(parcelAge,.127f,.20f)) : 0;
                    palm+=frame*new Vector3(side*(slip+back),-.6f*slip-.5f*back,0);
                }
                // Lead with the fingertips, keeping the cuff outside the
                // near strand until the fingers come up beneath the rope.
                var hold=wrap*(small ? Quaternion.Euler(-52,-5*side,-18*side) :
                    Quaternion.Euler(-36,-10*side*(1-pressure),-7*side));
                turn=Quaternion.Slerp(eye.rotation*Quaternion.Euler(-28,side*12,-side*36),hold,reach);
                curl=34+66*pressure;
            }
            Arm(1,out var right,out var rTurn,out float rCurl);
            Arm(-1,out var left,out var lTurn,out float lCurl);
            float distanceForward=Vector3.Dot(eye.forward,centre-eye.position);
            float spread=small ? .45f : 1.01f+.25f*EaseParcel(distanceForward,.44f,.64f);
            if(delivering && small)
                spread+=.293f*EaseParcel(parcelAge,.054f,.153f)*(1-EaseParcel(parcelAge,.21f,.39f));
            // The upper corners pass the sleeves as the case levels near
            // the rack. Draw the shoulders back while keeping the rope grips.
            // A low case can tilt still farther on the rolling prize deck.
            float depth=Vector3.Dot(eye.up,eye.position-centre);
            float brace=small ? 0 : (2.12f*EaseParcel(depth,.38f,.475f)+1.25f*EaseParcel(depth,.475f,.53f))
                *(puttingDown ? 1-EaseParcel(parcelAge,.046f,.227f) : EaseParcel(parcelAge,.61f,.83f));
            // A tilted berth can push the load across the waist. Shift
            // both shoulders with it to keep the sleeves clear of the lid.
            float across=Vector3.Dot(eye.right,centre-eye.position);
            float lean=small ? 0 : Mathf.Clamp(across,-.12f,.12f)*EaseParcel(Mathf.Abs(across),.012f,.042f)
                *EaseParcel(depth,.46f,.51f)*Mathf.Clamp01(.5f*brace);
            sleeves.FrameWork(eye,right,rTurn,rCurl,left,lTurn,lCurl,small ? 1 : .45f,small ? 1 : .45f,spread,brace,lean);
        }
    }
}
