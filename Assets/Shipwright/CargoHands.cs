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
        float parcelReach,parcelCurl,startReach,startCurl;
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
        static void TuckParcel(Transform rack,bool small,ref Vector3 point,Quaternion turn)
        {
            if(!rack || !rack.gameObject.activeSelf) return;
            var p=rack.InverseTransformPoint(point);
            if(p.z<-1.4f || p.z>1.5f || Mathf.Abs(p.x)>2.6f || p.y>2.6f || p.y<-.5f) return;
            var frame=Quaternion.Inverse(rack.rotation)*turn;
            float back=.348f+CornerDepth(small,frame,Vector3.forward)-p.z;
            if(back<=0) return;
            float side=Mathf.Abs(p.x)-CornerDepth(small,frame,Mathf.Sign(p.x)*Vector3.right);
            back*=1-EaseParcel(side,1.32f,1.61f);
            float bottom=p.y-CornerDepth(small,frame,Vector3.up);
            back*=EaseParcel(p.z,-1.4f,-.85f)*(1-EaseParcel(bottom,1.39f,1.62f));
            point+=rack.forward*back-rack.up*Mathf.Min(.72f*back,Mathf.Max(0,bottom-.018f));
        }

        // Both tiers have a lip and side posts. Get the whole footprint
        // into the aisle before raising or turning a load. The berth may
        // be pitching under a prize crew, so solve in its frame each tick.
        static void SlideParcel(Transform item,bool small,UnityEngine.Pose berth,UnityEngine.Pose held,
            float inside,float raised,bool upper)
        {
            var local=Quaternion.Inverse(berth.rotation);
            var frame=Quaternion.Slerp(Quaternion.identity,local*held.rotation,raised);
            var seat=new Vector3(0,.008f*4*inside*(1-inside),SlideLength(small)*(1-inside));
            var at=Vector3.Lerp(seat,local*(held.position-berth.position),raised);
            if(raised>0)
            {
                // A long corner sweeps further than the short end. Leave
                // room for the full tilted case above the outboard edge.
                at.z=Mathf.Max(at.z,.348f+CornerDepth(small,frame,Vector3.forward));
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
                sleeves.Dress(Bag?.Outfit ?? 0,face:LocalFace);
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
                // Both sides have a handle. Use the nearest pair without
                // turning an entire sea chest through the player's hands.
                if(!takingBack)
                    parcelSide=known && Vector3.Dot(item.forward,eye.forward)>0 ?
                        Quaternion.identity : Quaternion.Euler(0,180,0);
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
            TuckParcel(homeShelf,small,ref destination,frame);
            TuckParcel(enemyShelf,small,ref destination,frame);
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

        void PutDown(bool small,Transform item,UnityEngine.Pose shelf,bool rack,bool upper)
        {
            if(!puttingDown)
            {
                puttingDown=true;
                slidingParcel=rack;
                startReach=parcelReach;
                startCurl=parcelCurl;
                parcelAge=0;
                fromParcel=new UnityEngine.Pose(item.position,item.rotation);
            }
            float duration=rack ? (small ? .55f : .67f) : (small ? .31f : .42f);
            float t=parcelAge=Mathf.MoveTowards(parcelAge,1,Time.deltaTime/duration);
            if(rack) SlideParcel(item,small,shelf,fromParcel,EaseParcel(t,.62f,.97f),1-EaseParcel(t,.065f,.62f),upper);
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
            parcelReach=startReach*(1-EaseParcel(t,.065f,.33f));
            HoldHandles(item,small);
        }

        void HoldHandles(Transform item,bool small)
        {
            var eye=eyes.transform;
            var frame=item.rotation*parcelSide;
            // Lowest arc of the rope (24 segments) or the brass ring (18).
            // Solve in prop space even while turning or setting it down.
            var centre=item.position+frame*Vector3.up*(small ? .071f : .268f);
            // A quarter turn sweeps the long corners past the released hands.
            // Bring the open wrists back to the chest until the case is clear.
            float crossing=small ? 0 : Mathf.Abs(Vector3.Dot(frame*Vector3.right,eye.forward));
            float underShelf=puttingDown && slidingParcel && !small ? 1 : 0;
            void Arm(int side,out Vector3 palm,out Quaternion turn,out float curl)
            {
                var grip=centre+frame*Vector3.right*(side*(small ? .255f : .401f));
                grip+=frame*new Vector3(0,small ? .047f : .107f,small ? -.132f : -.24f)*(1-parcelCurl);
                var free=eye.TransformPoint(side*(small ? .346f : .476f+.036f*crossing),
                    -.493f-.26f*underShelf,.34f-.108f*crossing-.18f*underShelf);
                // A deck-level pickup can start more than a metre beyond
                // reach. Lead open hands towards the corners. Close only
                // when both handles have arrived within the working arc.
                var toward=grip-eye.position;
                float distance=toward.magnitude;
                float reach=parcelReach*(1-.47f*EaseParcel(distance,1.06f,1.84f));
                var stop=eye.position+Vector3.ClampMagnitude(toward,.895f);
                palm=Vector3.Lerp(free,stop,reach);
                palm+=eye.right*(.109f*4*reach*(1-reach)*side);
                if((!puttingDown || parcelCurl<1) && parcelReach>0)
                {
                    // Reach around the case, keeping the spread fingers off
                    // the near corners until they can roll onto the rope.
                    var p=Quaternion.Inverse(frame)*(palm-centre);
                    float width=(small ? .255f : .401f)+(small ? .010f : .008f)*EaseParcel(distance,.895f,.986f);
                    float edge=small ? .182f : .337f;
                    float overlap=1-EaseParcel(Mathf.Abs(p.z),edge,edge+.14f);
                    palm+=frame*Vector3.right*(side*overlap*Mathf.Max(0,width-side*p.x));
                }
                var hold=frame*Quaternion.Euler(-9,0,-side*12);
                turn=Quaternion.Slerp(eye.rotation*Quaternion.Euler(-28,side*12,-side*36),hold,reach);
                curl=34+66*EaseParcel(reach,.70f,1)*parcelCurl*(1-EaseParcel(distance,.895f,1.09f));
            }
            Arm(1,out var right,out var rTurn,out float rCurl);
            Arm(-1,out var left,out var lTurn,out float lCurl);
            float distanceForward=Vector3.Dot(eye.forward,centre-eye.position);
            float spread=small ? .45f : 1.01f+.25f*EaseParcel(distanceForward,.44f,.64f);
            sleeves.FrameWork(eye,right,rTurn,rCurl,left,lTurn,lCurl,small ? 1 : .45f,small ? 1 : .45f,spread);
        }
    }
}
