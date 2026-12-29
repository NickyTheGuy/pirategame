using PG.CrewBases1710;
using PG.Enemy1710;
using Role=PirateGame.Gunnery.PatrolRange.WatchRole;
using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class JackalRig
    {
        // The wardrobe hip socket sits above the movement rig. That standing
        // height difference must not prop up a sailor lying on the planks.
        MasterBendDriver bends;
        float bed,clothLift,incline,groundWeight;
        Vector3 across;
        Vector3[] seamScale;
        float hands,cuff,layHead;
        bool prone;
        internal bool Plumed => clothes.Worn.TryGetValue("HatPin",out var pin) && pin=="Ivory-Plume";

        internal void Land(float t,bool front,Quaternion facing,float rest,EnemyOutfit outfit,Role duty)
        {
            float ground=Mathf.SmoothStep(0,1,Mathf.InverseLerp(front ? .55f : .53f,.904f,t));
            groundWeight=1;
            hands=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.61f,1.15f,t));
            prone=front;
            layHead=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.76f,1.3f,t));
            // A cocked hat can touch down before the head.
            if(outfit && (outfit.Current.hasHat || duty==Role.Captain)) layHead*=front ? .06f : .46f;
            bool coat=outfit ? duty!=Role.Gunner : clothes.Worn.ContainsKey("Coat");
            bool apron=outfit ? duty==Role.Shipwright : clothes.Worn.ContainsKey("Apron");
            bool padded=clothes.Worn.ContainsKey("Waistcoat") || clothes.Worn.ContainsKey("Belt");
            bool light=!padded && !coat && !clothes.Worn.ContainsKey("Neckwear");
            cuff=outfit ? (duty==Role.Captain ? .044f : duty==Role.Rifleman ? .030f : .015f)
                : coat ? .037f : .014f;
            // Allow for layers at the shoulders, the pouch at the hip and the
            // crease at the knee. Depths in metres from the standing socket.
            float sink;
            if(outfit)
            {
                var cut=outfit.Current;
                bool spanish=cut.fleet=="Spanish";
                sink=duty switch {
                    Role.Rifleman=>front ? .081f : .084f,
                    Role.Gunner=>front ? .089f : .083f,
                    Role.Captain=>front ? .074f : .058f,
                    _=>front ? .079f : spanish && cut.tier>=2 ? .040f : .087f
                };
            }
            else
            {
                float depth=front ? .062f+rest-.224f : .065f+rest-.182f;
                // The thin linen shirt leaves more room to settle than the
                // broad belt or a folded waistcoat.
                float minimum=front ? (light ? .080f : .069f) : (light ? .093f : .071f);
                if((Attire&0xffff)==0) minimum=front ? .098f : .110f;
                sink=Mathf.Clamp(depth,minimum,front ? .103f : .110f);
            }
            bed=sink*ground;
            incline=(front ? 3.6f : -2.7f)*ground;
            // This padded shoulder projects past the back of the apron.
            if(!front && outfit && duty==Role.Shipwright &&
                outfit.Current.fleet=="Spanish" && outfit.Current.tier==3)
                incline=.6f*ground;
            across=Quaternion.Inverse(transform.rotation)*facing*Vector3.right;
            clothLift=0;
            if(coat || apron)
            {
                float sit=front ? 0 : .097f*(Mathf.SmoothStep(0,1,Mathf.InverseLerp(.45f,.62f,t))-
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,.86f,t)));
                float drape=front ? (apron ? .163f : .078f) : .098f;
                if(front && outfit && duty==Role.Captain && outfit.Current.fleet=="Spanish")
                {
                    // The skirts reach the knees before the torso lands.
                    float knees=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.32f,.51f,t));
                    sit+=.071f*(knees-ground);
                    drape+=.082f;
                }
                clothLift=sit+drape*ground;
            }
        }

        // Only the intermediate crease joints move. The source joints,
        // leg lengths and visible footwear keep their own contact solve.
        internal void RiseFromDeck(float weight)
        {
            groundWeight=weight;
            if(weight==0 && bends) PressSeams(Vector3.zero);
        }

        void SettleOnDeck()
        {
            var up=transform.up;
            float arms=hands*groundWeight;
            hips.position-=up*(bed*groundWeight);
            var spine=torso[0];
            spine.rotation=Quaternion.AngleAxis(incline*groundWeight,transform.TransformDirection(across))*spine.rotation;
            if(arms>0)
            {
                Vector3 floor=transform.parent.position;
                float head=Vector3.Dot(torso[4].position-floor,up);
                float tilt=Mathf.Clamp((head-.175f)*86,0,6)*layHead*groundWeight;
                var hinge=transform.TransformDirection(across)*(prone ? 1 : -1);
                spine.rotation=Quaternion.AngleAxis(tilt*.61f,hinge)*spine.rotation;
                var neck=torso[3];
                neck.rotation=Quaternion.AngleAxis(tilt*1.27f,hinge)*neck.rotation;
                SettleArm(sleeves[0],floor,up,arms);
                SettleArm(sleeves[1],floor,up,arms);
            }
            if(clothLift>0 && !bends)
            {
                bends=GetComponent<MasterBendDriver>();
                seamScale=new Vector3[bends.Joints.Count];
                for(int i=0;i<seamScale.Length;i++) seamScale[i]=bends.Joints[i].Helper.localScale;
            }
            if(bends) PressSeams(up*(clothLift*groundWeight));
        }

        // The reference and wardrobe hands have different lengths. Lay the
        // palm flat and swing the elbow around the shoulder-to-wrist line
        // until the sleeve grazes the planks, preserving both bone lengths.
        void SettleArm(Sleeve s,Vector3 floor,Vector3 up,float weight)
        {
            if(s.active) return;
            Vector3 basePoint=s.upper.position,elbow=s.fore.position,wrist=s.hand.position;
            Vector3 upper=elbow-basePoint,lower=wrist-elbow;
            Vector3 target=wrist+up*(.051f+cuff-Vector3.Dot(wrist-floor,up));
            float a=upper.magnitude,b=lower.magnitude;
            Vector3 line=target-basePoint;
            float d=Mathf.Clamp(line.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
            Vector3 axis=line.normalized;
            float along=(a*a-b*b+d*d)/(2*d);
            float radius=Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            Vector3 mid=basePoint+axis*along;
            var rise=Vector3.ProjectOnPlane(up,axis);
            float vertical=rise.magnitude;
            if(vertical<.001f) return;
            rise/=vertical;
            float h=Mathf.Clamp((.084f+cuff-Vector3.Dot(mid-floor,up))/vertical,-radius,radius);
            Vector3 side=Vector3.Cross(axis,rise);
            float reach=Mathf.Sqrt(Mathf.Max(0,radius*radius-h*h));
            var next=mid+rise*h+side*(Mathf.Sign(Vector3.Dot(side,upper))*reach);
            var fore=s.fore.rotation;
            var hand=s.hand.rotation;
            var palm=hand*s.palmFrame;
            var forward=Vector3.ProjectOnPlane(palm*Vector3.up,up);
            if(forward.sqrMagnitude<.002f) forward=Vector3.ProjectOnPlane(lower,up);
            var down=Vector3.Dot(palm*Vector3.forward,up)<0 ? -up : up;
            // Turn the fingertips down to the boards below a wide cuff.
            var level=Quaternion.LookRotation(down,forward)*Quaternion.Inverse(s.palmFrame);
            level=Quaternion.FromToRotation(forward,forward.normalized-up*(cuff*3.9f))*level;
            s.upper.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(upper,next-basePoint),weight)*s.upper.rotation;
            s.fore.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(lower,basePoint+axis*d-next),weight)*fore;
            s.hand.rotation=Quaternion.Slerp(hand,level,weight);
        }

        void PressSeams(Vector3 rise)
        {
            var joints=bends.Joints;
            float amount=rise.magnitude;
            for(int i=0;i<joints.Count;i+=3)
            {
                var source=joints[i].Source;
                var along=source.InverseTransformDirection(transform.up);
                var axis=Vector3.Scale(along,along);
                // Compress the cloth in the deck normal instead of pulling
                // both sides of a coat upwards with the crease.
                float press=Mathf.Min(.56f,amount*3.55f);
                for(int j=0;j<3;j++)
                {
                    var helper=joints[i+j].Helper;
                    float w=i%6==0 ? 1 : .98f-.12f*j;
                    helper.localScale=Vector3.Scale(seamScale[i+j],Vector3.one-axis*(press*w));
                    helper.position=source.position+rise*(.43f*w);
                }
            }
        }
    }
}
