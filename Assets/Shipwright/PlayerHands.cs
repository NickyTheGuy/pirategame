using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // A pose describes the wrist in the weapon's frame, and three segment
    // directions per digit. Aim the real joints without changing finger lengths.
    internal sealed class HandShape
    {
        internal readonly Vector3 wrist;
        internal readonly Quaternion turn;
        internal readonly Vector3[] directions;

        HandShape(Vector3 millimetres,Vector3 palm,Vector3 thumbEdge,params Vector3[] segments)
        {
            wrist=millimetres*.001f;
            turn=Quaternion.LookRotation(Vector3.ProjectOnPlane(thumbEdge,palm),palm);
            directions=segments;
        }

        // Index on the trigger, middle through little below the guard, thumb opposite.
        internal static readonly HandShape Pistol=new(new(22,14,-89),new(11,-24,96),new(6,100,0),
            new(-2,-3,42),new(-15,-1,20),new(-21,0,5),
            new(-34,-9,30),new(-24,0,-14),new(-4,2,-24),
            new(-36,-7,21),new(-23,2,-10),new(-5,4,-21),
            new(-30,-4,17),new(-20,0,-6),new(-12,3,-14),
            new(-39,8,14),new(-12,-4,14),new(-3,-9,18));

        internal static readonly HandShape Musket=new(new(55,-2,-56),new(-20,-57,80),new(8,37,100),
            new(-9,3,41),new(-24,1,9),new(-20,1,-3),
            new(-39,9,-21),new(-23,13,-5),new(-5,23,1),
            new(-37,11,-20),new(-20,13,-10),new(-7,20,1),
            new(-29,10,-17),new(-18,9,-5),new(-8,16,0),
            new(-36,19,-12),new(-18,-3,-4),new(-18,-10,2));

        // Left palm cups the fore-end, with enough space for the rod below the barrel.
        internal static readonly HandShape Support=new(new(-68,-21,349),new(89,15,43),new(4,0,100),
            new(19,36,7),new(-6,23,1),new(-19,9,-3),
            new(10,45,5),new(-14,23,2),new(-23,2,-2),
            new(4,42,0),new(-15,20,2),new(-22,6,2),
            new(-1,35,-2),new(-10,17,1),new(-18,8,4),
            new(21,37,-3),new(6,17,-4),new(4,17,9));

        // The loading tool is upright in this frame. Reflect it for the left hand.
        internal static readonly HandShape Load=new(new(45,-8,-78),new(-30,0,95),Vector3.up,
            new(-40,0,4),new(-7,1,-23),new(12,0,-18),
            new(-42,0,-3),new(-2,0,-26),new(15,0,-17),
            new(-40,0,-4),new(-3,0,-23),new(14,1,-16),
            new(-33,2,-3),new(-6,2,-18),new(9,1,-15),
            new(-39,0,15),new(-10,-5,15),new(-2,-6,19));
    }

    internal struct HandHold
    {
        internal HandShape shape;
        internal Quaternion turn;
        internal Vector3 wrist;
        internal float pull,load,open;

        internal HandHold(HandShape shape,Transform frame,float pull=0) : this()
        {
            this.shape=shape;
            this.pull=pull;
            wrist=frame.TransformPoint(shape.wrist);
            turn=frame.rotation*shape.turn;
        }

        internal void LoadAt(Vector3 centre,Quaternion upright,bool right,float amount,float release)
        {
            var offset=HandShape.Load.wrist;
            var rotation=HandShape.Load.turn;
            if(!right) { offset.x=-offset.x; rotation.y=-rotation.y; rotation.z=-rotation.z; }
            wrist=Vector3.Lerp(wrist,centre+upright*offset,amount);
            turn=Quaternion.Slerp(turn,upright*rotation,amount);
            load=amount;
            open=release;
        }
    }

    internal sealed class PlayerHand
    {
        static readonly string[] Digits={"Index","Middle","Ring","Little","Thumb"};
        static readonly string[] Segments={"Proximal","Intermediate","Distal"};
        readonly Transform[] bones=new Transform[15];
        readonly Quaternion[] relaxed=new Quaternion[15];
        readonly Quaternion[] pistol,musket,load;
        bool atRest;

        internal PlayerHand(Dictionary<string,Transform> rig,string side)
        {
            bool right=side=="Right";
            for(int i=0;i<bones.Length;i++)
            {
                int digit=i/3;
                bones[i]=rig[side+Digits[digit]+Segments[i%3]];
                float curl=digit==4 ? 9 : (i%3==1 ? 18 : 10)+digit*4;
                relaxed[i]=bones[i].localRotation*Quaternion.AngleAxis(-curl,Vector3.right);
            }
            if(right) pistol=Fit(HandShape.Pistol,false);
            musket=Fit(right ? HandShape.Musket : HandShape.Support,false);
            load=Fit(HandShape.Load,!right);
            Relax();
        }

        // Solve in bind order. Carry each knuckle's roll into the next joint.
        Quaternion[] Fit(HandShape shape,bool mirror)
        {
            var result=new Quaternion[bones.Length];
            var parent=shape.turn;
            for(int i=0;i<bones.Length;i++)
            {
                if(i%3==0) parent=shape.turn;
                var basis=parent*bones[i].localRotation;
                var direction=shape.directions[i];
                if(mirror)
                {
                    direction.x=-direction.x;
                    if(i%3==0)
                    {
                        parent.y=-parent.y;parent.z=-parent.z;
                        basis=parent*bones[i].localRotation;
                    }
                }
                var turn=Quaternion.FromToRotation(basis*Vector3.up,direction)*basis;
                result[i]=Quaternion.Inverse(parent)*turn;
                parent=turn;
            }
            return result;
        }

        internal void Relax()
        {
            if(atRest) return;
            for(int i=0;i<bones.Length;i++) bones[i].localRotation=relaxed[i];
            atRest=true;
        }

        internal void Close(HandHold hold)
        {
            var grip=hold.shape==HandShape.Pistol ? pistol : musket;
            for(int i=0;i<bones.Length;i++)
            {
                var turn=grip[i];
                if(i==0 && hold.pull>0) turn*=Quaternion.AngleAxis(-6*hold.pull,Vector3.right);
                if(hold.load>0)
                {
                    var work=Quaternion.Slerp(load[i],relaxed[i],hold.open);
                    turn=Quaternion.Slerp(turn,work,hold.load);
                }
                bones[i].localRotation=turn;
            }
            atRest=false;
        }
    }
}
