using UnityEngine;

namespace PirateGame.Shipwright
{
    // A rehearsal hand can change pressure and release independently of its
    // wrist. Zero is reserved for the existing deck, gun and tool poses.
    internal enum Grasp { None, Edge, Point, Haft, Wide, Neck, Lock, Stock, ForeEnd, Free, ServiceAxe }

    internal struct HandAction
    {
        internal Grasp form;
        internal Transform hilt;
        internal bool settle;
        internal Vector3 face,elbowOffset;
        internal float pressure, spread, hook, brace, pinch;
    }

    internal sealed partial class PlayerHand
    {
        // Local +Y follows the handle towards the guard. The four knuckles
        // fall on a diagonal. Seat the index near the crosspiece and take
        // up the difference in reach in the shorter ring and little fingers.
        static HandShape Wrap(float inclination,float height,float radius,params Vector3[] fingers)
        {
            var palm=Quaternion.Euler(-inclination,0,0)*Vector3.forward;
            palm=Vector3.Normalize(palm-Vector3.right*.115f);
            return new HandShape(new Vector3(32,height,radius)-100*palm,palm,Vector3.up,fingers);
        }

        // Keep the thumb curved across the fingers. Turn the closed hand as
        // a unit around the blade axis, leaving space inside the knuckle bow.
        static HandShape EdgeGrip(params Vector3[] fingers)
        {
            var hand=Wrap(26,-1,27,fingers);
            var roll=Quaternion.AngleAxis(27,Vector3.up);
            for(int i=0;i<fingers.Length;i++) fingers[i]=roll*fingers[i];
            return new HandShape(roll*hand.wrist*1000,roll*hand.turn*Vector3.up,
                roll*hand.turn*Vector3.forward,fingers);
        }

        internal static readonly HandShape Edge=EdgeGrip(
            new(-38,2,23),new(-20,-1,-16),new(1,-2,-20),
            new(-45,1,6),new(-12,-1,-25),new(8,-1,-19),
            new(-41,-1,-4),new(-14,0,-21),new(6,1,-19),
            new(-34,-1,-8),new(-15,0,-15),new(-1,2,-16),
            new(-41,26,22),new(-20,1,6),new(-15,-15,12));

        internal static readonly HandShape Point=Wrap(32,1,27,
            new(-35,4,23),new(-23,0,-10),new(-6,-4,-19),
            new(-46,1,6),new(-14,0,-24),new(6,-2,-20),
            new(-42,-1,-8),new(-17,-1,-19),new(-2,1,-20),
            new(-34,0,-12),new(-17,0,-12),new(-5,1,-14),
            new(-30,21,22),new(-17,8,4),new(-15,1,7));

        internal static readonly HandShape Haft=Wrap(19,-4,25,
            new(-39,2,17),new(-17,0,-20),new(4,-1,-20),
            new(-46,0,0),new(-12,0,-25),new(8,-1,-19),
            new(-42,0,-5),new(-16,-1,-20),new(3,1,-20),
            new(-34,1,-7),new(-17,0,-13),new(-4,1,-15),
            new(-33,14,23),new(-17,5,5),new(-16,-3,8));

        // Fit the fleet axe shaft at the live wrist offset. Keep the shared
        // rehearsal haft unchanged for the broader pike and two-handed grips.
        static readonly HandShape Axe=Wrap(19,-4,25,
            new(-39,2,24),new(-25,0,-20),new(-3,-1,-20),
            new(-41,3,4),new(-16,0,-25),new(8,-1,-19),
            new(-42,0,-2),new(-16,0,-20),new(3,1,-21),
            new(-34,0,-3),new(-17,0,-13),new(-4,1,-15),
            new(-32,14,19),new(-17,5,6),new(-16,-3,8));

        // The stock is broader than the pike shaft. Open the middle
        // joints and leave room under the thumb for the comb.
        internal static readonly HandShape Wide=Wrap(13,-2,36,
            new(-41,1,14),new(-22,-1,-12),new(-6,-1,-19),
            new(-46,1,6),new(-17,-1,-21),new(-1,-1,-21),
            new(-42,-1,-1),new(-19,0,-17),new(-4,1,-18),
            new(-34,0,-5),new(-17,0,-12),new(-9,1,-13),
            new(-32,14,21),new(-18,6,3),new(-14,2,8));

        // A flintlock used as a club or being passed to a sling. The index
        // runs outside the bow. The musket support retains its own stock fit.
        static readonly HandShape Sidearm=new(new(22,14,-89),new(11,-24,96),new(6,100,0),
            new(0,5,42),new(-3,4,23),new(-5,2,17),
            new(-35,-9,26),new(-22,0,-19),new(-4,1,-24),
            new(-38,-7,13),new(-21,1,-15),new(-4,2,-21),
            new(-34,-5,6),new(-19,0,-9),new(-6,2,-17),
            new(-31,0,29),new(-11,-5,15),new(-4,-8,18));

        static readonly HandShape LongArm=new(new(55,-2,-56),new(-20,-57,80),new(8,37,100),
            new(-1,15,39),new(-2,6,24),new(-3,0,17),
            new(-36,12,-25),new(-24,14,-8),new(-8,23,1),
            new(-34,15,-24),new(-21,14,-12),new(-9,20,1),
            new(-26,14,-19),new(-18,11,-6),new(-8,17,0),
            new(-36,19,-12),new(-18,-3,-4),new(-18,-10,2));

        // Angles are cumulative, in the palm plane. The thumb opposes the
        // index in a pinch and lies across the outer fingers in a fist.
        static HandShape Palm(float baseAngle,float middle,float tip,float fan,float cascade,
            Vector3 thumb,Vector3 pad,Vector3 end)
        {
            var rays=new Vector3[15];
            for(int i=0;i<12;i++)
            {
                int digit=i/3;
                float curl=baseAngle+digit*cascade+(i%3==0 ? 0 : middle)+(i%3==2 ? tip : 0);
                float spread=fan*(1.35f-digit);
                rays[i]=Quaternion.Euler(spread,0,-curl)*Vector3.up;
            }
            rays[12]=thumb; rays[13]=pad; rays[14]=end;
            return new HandShape(Vector3.zero,Vector3.up,Vector3.forward,rays);
        }

        static readonly HandShape Fan=Palm(2,5,3,10,2,new(18,24,31),new(7,14,10),new(4,17,7));
        static readonly HandShape Cup=Palm(16,24,13,4,6,new(24,29,13),new(5,17,6),new(-3,16,0));
        static readonly HandShape Fist=Palm(74,89,46,1,4,new(37,19,-8),new(11,7,-14),new(-3,1,-16));
        static readonly HandShape Catch=Palm(43,60,29,4,3,new(38,18,2),new(8,11,-12),new(-5,7,-12));
        static readonly HandShape Pad=Palm(30,56,29,3,4,new(33,26,-2),new(13,8,-8),new(8,3,-12));

        Quaternion[] edge,point,haft,axe,wide,sidearm,stock,fan,cup,fist,hook,pad;
        void FitCombat(bool right)
        {
            if(right)
            {
                sidearm=Fit(Sidearm,false); stock=Fit(LongArm,false);
            }
            edge=Fit(Edge,!right); point=Fit(Point,!right);
            haft=Fit(Haft,!right); wide=Fit(Wide,!right);
            axe=Fit(Axe,!right);
            fan=Fit(Fan,!right); cup=Fit(Cup,!right); fist=Fit(Fist,!right);
            hook=Fit(Catch,!right); pad=Fit(Pad,!right);
        }

        void Articulate(HandHold hold)
        {
            var a=hold.action;
            var grip=a.form switch {
                Grasp.Edge=>edge, Grasp.Point=>point, Grasp.Haft=>haft, Grasp.Wide=>wide, Grasp.Neck=>load,
                Grasp.Stock=>stock, Grasp.Lock=>sidearm, Grasp.ForeEnd=>musket, Grasp.ServiceAxe=>axe, _=>null
            };
            for(int i=0;i<bones.Length;i++)
            {
                int digit=i/3;
                bool thumb=digit==4,index=digit==0;
                // Stagger the pads on both sides of the release. The thumb
                // peels away first and the outer fingers trail the opening.
                float delay=thumb ? 0 : .055f+.074f*digit;
                float loose=Mathf.Clamp01((hold.open-delay)/.68f);
                Quaternion pose;
                if(grip==null)
                {
                    float amount=Mathf.Clamp01((a.pressure-delay)/(1-delay));
                    pose=Quaternion.Slerp(cup[i],fist[i],amount);
                    if(a.hook>0) pose=Quaternion.Slerp(pose,hook[i],Mathf.Clamp01((a.hook-delay)/(1-delay)));
                    if(a.pinch>0 && (index || thumb)) pose=Quaternion.Slerp(pose,pad[i],a.pinch);
                    if(a.spread>0) pose=Quaternion.Slerp(pose,fan[i],Mathf.Clamp01((a.spread-delay)/(1-delay)));
                }
                else
                {
                    bool along=index && a.form is Grasp.Lock or Grasp.Stock;
                    float ease=along ? .022f : thumb ? .078f : index ? .048f : .012f+.011f*digit;
                    float lift=ease*(1-Mathf.Clamp01((a.pressure-delay)/(1-delay)));
                    pose=Quaternion.Slerp(grip[i],cup[i],lift);
                    if(loose>0) pose=Quaternion.Slerp(pose,Quaternion.Slerp(cup[i],fan[i],a.spread),loose);
                }
                bones[i].localRotation=pose;
            }
            atRest=false;
        }
    }
}
