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
        bool puttingDown;
        UnityEngine.Pose fromParcel;
        Quaternion parcelSide;
        static float EaseParcel(float age,float from,float to) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(from,to,age));

        void ReleaseParcel()
        {
            handParcel=0;
            sleeves.Root.gameObject.SetActive(false);
        }

        void LiftLocal(Parcel box,Transform item,bool known)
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
                fromParcel=new UnityEngine.Pose(item.position,item.rotation);
                parcelAge=known ? 0 : 1;
                // Both sides have a handle. Use the nearest pair without
                // turning an entire sea chest through the player's hands.
                if(!takingBack)
                    parcelSide=known && Vector3.Dot(item.forward,eye.forward)>0 ?
                        Quaternion.identity : Quaternion.Euler(0,180,0);
            }

            float t=parcelAge=Mathf.MoveTowards(parcelAge,1,Time.deltaTime/(small ? .47f : .60f));
            float pull=EaseParcel(t,.24f,.81f);
            float check=EaseParcel(t,.56f,.80f)-EaseParcel(t,.80f,1);
            var gait=handMotion.Offset*(small ? .9f : .63f);
            var turn=handMotion.Angle*(small ? .78f : .59f);
            var centre=eye.TransformPoint(new Vector3(0,small ? -.309f : -.36f,
                small ? .541f : .682f)+gait+new Vector3(.009f,.023f,-.015f)*check);
            var frame=eye.rotation*Quaternion.Euler(turn+new Vector3((small ? -8 : 3)-2.5f*check,0,1.8f*check));
            var destination=centre-frame*Vector3.up*(small ? .071f : .268f);
            var position=Vector3.Lerp(fromParcel.position,destination,pull);
            var angle=Quaternion.Slerp(fromParcel.rotation,frame*parcelSide,EaseParcel(t,.21f,.78f));
            item.SetPositionAndRotation(position,angle);
            parcelReach=Mathf.Lerp(startReach,1,EaseParcel(t,0,.24f));
            parcelCurl=Mathf.Lerp(startCurl,1,EaseParcel(t,.17f,.63f));
            HoldHandles(item,small);
        }

        void PutDown(bool small,Transform item,UnityEngine.Pose shelf)
        {
            if(!puttingDown)
            {
                puttingDown=true;
                startReach=parcelReach;
                startCurl=parcelCurl;
                parcelAge=0;
                fromParcel=new UnityEngine.Pose(item.position,item.rotation);
            }
            float t=parcelAge=Mathf.MoveTowards(parcelAge,1,Time.deltaTime/(small ? .31f : .42f));
            float lower=EaseParcel(t,.145f,.95f);
            // Carry the bottom over the edge, then let its weight settle.
            var over=eyes.transform.forward*(.093f*(EaseParcel(t,0,.22f)-EaseParcel(t,.26f,.61f)))+
                Vector3.up*((small ? .053f : .083f)*4*lower*(1-lower));
            var position=Vector3.Lerp(fromParcel.position,shelf.position,lower)+over*startCurl;
            var angle=Quaternion.Slerp(fromParcel.rotation,shelf.rotation,EaseParcel(t,.19f,.86f));
            item.SetPositionAndRotation(position,angle);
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
            void Arm(int side,out Vector3 palm,out Quaternion turn,out float curl)
            {
                var grip=centre+frame*Vector3.right*(side*(small ? .255f : .401f));
                grip+=frame*new Vector3(0,small ? .047f : .107f,small ? -.132f : -.24f)*(1-parcelCurl);
                var free=eye.TransformPoint(side*(small ? .346f : .476f+.036f*crossing),-.493f,.34f-.108f*crossing);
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
                    float width=(small ? .255f : .401f)+.008f*EaseParcel(distance,.895f,.986f);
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
            sleeves.FrameWork(eye,right,rTurn,rCurl,left,lTurn,lCurl,small ? 1 : .45f,small ? 1 : .45f,
                small ? .45f : 1.26f);
        }
    }
}
