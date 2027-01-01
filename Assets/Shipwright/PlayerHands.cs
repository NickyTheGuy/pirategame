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

        internal HandShape(Vector3 millimetres,Vector3 palm,Vector3 thumbEdge,params Vector3[] segments)
        {
            wrist=millimetres*.001f;
            turn=Quaternion.LookRotation(Vector3.ProjectOnPlane(thumbEdge,palm),palm);
            directions=segments;
        }

        // Index on the trigger, middle through little below the guard, thumb opposite.
        internal static readonly HandShape Pistol=new(new(28,13,-85),new(11,-25,94),new(3,100,2),
            new(-2,-2,37),new(-10,2,21),new(-25,0,5),
            new(-35,-10,25),new(-30,-2,-19),new(-4,1,-24),
            new(-38,-5,17),new(-25,1,-15),new(-4,2,-21),
            new(-26,-14,9),new(-21,-5,-9),new(-6,2,-17),
            new(-33,2,27),new(-11,-6,16),new(-4,-8,18));

        internal static readonly HandShape Musket=new(new(51,1,-59),new(-23,-54,80),new(9,36,100),
            new(-2,8,42),new(-22,1,7),new(-18,4,-3),
            new(-47,12,-19),new(-24,15,-8),new(-8,23,1),
            new(-43,14,-17),new(-9,18,-12),new(-5,21,1),
            new(-32,17,-9),new(-5,18,-6),new(-5,19,-1),
            new(-38,17,-12),new(-19,-3,-1),new(-15,-12,2));

        // Right hand over the fore-end after leaving the trigger for
        // a close strike. The left palm retains its forward hold.
        internal static readonly HandShape Blow=new(new(-75,39,147),new(88,32,47),new(8,-8,103),
            new(38,-3,5),new(6,-24,0),new(-14,-13,-3),
            new(26,-37,3),new(2,-29,1),new(-22,-12,-2),
            new(38,-39,7),new(-2,-25,2),new(-19,-11,2),
            new(20,-7,14),new(-2,-13,14),new(-13,-16,4),
            new(25,-32,16),new(13,-8,-10),new(18,-3,14));

        // Rest the right palm over the stock, with the thumb behind it
        // and the index curled just clear of the guard.
        internal static readonly HandShape Carry=new(new(-65,29,-92),new(95,-12,30),new(2,11,100),
            new(18,-32,12),new(-11,-20,0),new(-18,-1,-1),
            new(3,-46,10),new(-16,-21,5),new(-20,1,-2),
            new(3,-42,1),new(-12,-23,1),new(-19,-3,0),
            new(2,-34,1),new(-10,-20,1),new(-16,-5,1),
            new(10,-27,21),new(6,-17,4),new(3,-6,17));

        // Left palm cups the fore-end, with enough space for the rod below the barrel.
        internal static readonly HandShape Support=new(new(-64,-26,347),new(92,15,42),new(4,7,100),
            new(28,28,4),new(-7,24,0),new(-19,4,-3),
            new(9,45,3),new(-15,26,1),new(-25,-2,-2),
            new(0,42,0),new(-12,22,2),new(-22,3,3),
            new(1,36,-1),new(-10,18,0),new(-18,11,4),
            new(14,36,1),new(9,19,-7),new(11,9,13));

        // The support hand rolls under the taper while drawing the rammer.
        internal static readonly HandShape ForeBrace=new(new(-64,-26,347),new(92,15,42),new(4,7,100),
            new(34,18,5),new(-5,25,0),new(-19,7,-3),
            new(16,39,3),new(-15,26,1),new(-25,-1,-2),
            new(3,42,0),new(-13,22,2),new(-22,3,3),
            new(5,36,-2),new(-10,18,0),new(-21,12,4),
            new(12,35,1),new(6,19,-7),new(10,9,14));

        internal static readonly HandShape Lock=new(new(-63,-27,347),new(91,16,42),new(4,9,104),
            new(28,28,4),new(-7,24,0),new(-19,4,-3),
            new(9,45,5),new(-15,26,1),new(-25,-2,-2),
            new(5,42,0),new(-12,21,2),new(-22,2,2),
            new(5,36,-1),new(-8,10,14),new(-19,7,4),
            new(14,38,3),new(9,19,-7),new(11,9,12));

        internal static readonly HandShape Rod=new(new(44,-8,-77),new(-30,0,95),Vector3.up,
            new(-41,-4,20),new(-4,1,-25),new(22,1,-6),
            new(-41,0,-7),new(7,0,-24),new(21,0,-8),
            new(-37,2,-10),new(6,0,-21),new(19,1,-10),
            new(-33,3,-3),new(-6,3,-19),new(14,1,-9),
            new(-36,3,32),new(-17,4,11),new(-12,-5,15));

        internal static readonly HandShape Packet=new(new(47,-8,-77),new(-30,0,95),Vector3.up,
            new(-32,-1,11),new(-7,0,-19),new(18,0,-8),
            new(-42,0,3),new(-3,0,-21),new(20,0,-5),
            new(-40,0,1),new(-2,0,-17),new(18,1,-7),
            new(-33,2,8),new(-7,2,-13),new(9,1,-6),
            new(-35,5,24),new(-18,4,12),new(-11,-5,22));

        // The loading tool is upright in this frame. Reflect it for the left hand.
        internal static readonly HandShape Load=new(new(61,-8,-78),new(-30,0,95),Vector3.up,
            new(-40,0,4),new(-7,1,-23),new(18,0,-13),
            new(-42,0,-3),new(-2,0,-26),new(20,0,-10),
            new(-40,0,-4),new(-3,0,-23),new(18,1,-12),
            new(-33,2,-3),new(-9,2,-18),new(12,1,-11),
            new(-40,0,16),new(-19,-3,6),new(-11,-5,16));

        // Angles and pad clearances vary with the tube diameter and
        // the shape of the rings. All four use the same upright frame.
        internal static readonly HandShape Eyepiece=new(new(58,-8,-78),new(-30,0,95),Vector3.up,
            new(-27,0,28),new(-15,1,-12),new(-16,0,-15),
            new(-38,0,24),new(-15,0,-18),new(-17,0,-14),
            new(-37,0,21),new(-16,1,-16),new(-13,1,-15),
            new(-24,2,21),new(-18,2,-9),new(-15,1,-9),
            new(-32,0,17),new(-18,-2,-5),new(-20,-3,1));

        internal static readonly HandShape Objective=new(new(69,-8,-78),new(-30,0,95),Vector3.up,
            new(-25,0,28),new(-23,1,-8),new(-15,0,-16),
            new(-34,0,26),new(-24,0,-12),new(-11,0,-19),
            new(-31,0,28),new(-19,1,-9),new(-13,1,-17),
            new(-19,2,28),new(-19,2,-2),new(-15,1,-8),
            new(-33,1,5),new(-18,-2,3),new(-18,-3,10));

        // Palm up beneath the dial. Fingers curl over the far and left edges
        // in order from index to little finger. The thumb opposes them on the right.
        internal static readonly HandShape Compass=new(new(67,-31,-45),new(-88,0,48),new(48,0,88),
            new(-31,6,28),new(-5,25,-1),new(9,16,-12),
            new(-40,7,22),new(-3,26,-1),new(15,18,-8),
            new(-38,11,14),new(-4,25,0),new(13,16,-2),
            new(-32,14,7),new(-2,21,1),new(10,15,4),
            new(6,37,19),new(-5,17,9),new(-14,4,16));

        internal static readonly HandShape Spoke=new(new(69,-8,-78),new(-30,0,95),Vector3.up,
            new(-28,0,32),new(-24,1,-5),new(-17,0,-12),
            new(-31,0,35),new(-25,0,-11),new(-15,0,-16),
            new(-28,0,32),new(-22,1,-9),new(-13,1,-15),
            new(-15,2,30),new(-23,2,-3),new(-15,1,-9),
            new(-31,0,6),new(-19,-2,-6),new(-20,-3,-4));

        // Finger directions in wrist space at full weight on the carriage.
        // The fallback rig has no sampled spread pose to blend into.
        internal static readonly HandShape Press=new(Vector3.zero,Vector3.up,Vector3.forward,
            new(78,992,103),new(113,988,103),new(130,986,103),
            new(76,997,28),new(111,993,28),new(129,991,28),
            new(78,995,-61),new(113,992,-61),new(130,990,-61),
            new(82,980,-184),new(117,976,-183),new(134,974,-183),
            new(57,398,916),new(62,757,651),new(-130,672,729));

        internal static readonly HandShape Staff=new(new(66,-8,-78),new(-30,0,95),Vector3.up,
            new(-30,0,31),new(-23,1,-8),new(-15,0,-14),
            new(-36,0,26),new(-22,0,-14),new(-15,0,-16),
            new(-30,0,29),new(-22,1,-14),new(-9,1,-17),
            new(-25,2,22),new(-19,2,-3),new(-15,1,-9),
            new(-33,0,14),new(-18,-2,-6),new(-20,-3,-1));

        // Cup the round shot with the outer fingers and the heel of the palm.
        internal static readonly HandShape Shot=new(new(117,-8,-80),new(-30,0,95),Vector3.up,
            new(-17,3,38),new(-18,3,18),new(-18,2,13),
            new(-14,0,44),new(-21,0,14),new(-18,0,13),
            new(-19,-1,37),new(-19,-3,18),new(-18,-2,13),
            new(-19,0,26),new(-17,-2,18),new(-20,-2,10),
            new(-30,24,24),new(-18,12,14),new(-12,12,16));

        internal static readonly HandShape Rail=new(new(71,-8,-78),new(-30,0,95),Vector3.up,
            new(-24,0,35),new(-24,1,-7),new(-14,0,-17),
            new(-26,0,39),new(-25,0,-14),new(-13,0,-19),
            new(-24,0,35),new(-24,1,-11),new(-12,1,-17),
            new(-18,2,31),new(-18,2,0),new(-14,1,-9),
            new(-35,0,12),new(-16,-2,-9),new(-21,-3,-1));

        // The two upper fingers enclose the neck. The others splay out
        // over the glass shoulder, with a thumb opposed to the forefinger.
        internal static readonly HandShape Rum=new(new(90,-8,-57),new(-30,0,95),Vector3.up,
            new(-40,0,-6),new(-24,1,1),new(-19,0,-11),
            new(-44,0,-11),new(-27,0,-1),new(-18,1,-16),
            new(-42,2,-8),new(-25,2,-2),new(-20,2,-6),
            new(-32,1,14),new(-20,1,3),new(-18,0,-3),
            new(-40,-8,0),new(-19,-3,2),new(-21,-3,0));
    }

    internal struct HandHold
    {
        internal HandShape shape;
        internal HandAction action;
        internal Quaternion turn;
        internal Vector3 wrist;
        internal float pull,load,open,pinch,cradle,authored,nearLock,foreBrace,blow,rod,packet,staff,press;

        internal HandHold(HandShape shape,Transform frame,float pull=0) : this()
        {
            this.shape=shape;
            this.pull=pull;
            wrist=frame.TransformPoint(shape.wrist);
            turn=frame.rotation*shape.turn;
        }

        internal void Cradle(Transform stock,float amount)
        {
            var carry=new HandHold(HandShape.Carry,stock);
            wrist=Vector3.Lerp(wrist,carry.wrist,amount)-stock.up*(.065f*4*amount*(1-amount));
            turn=Quaternion.Slerp(turn,carry.turn,amount);
            cradle=amount;
        }

        // The hilt runs along the blade axis. Roll the closed palm so that
        // the thumb sits at the guard and the heel follows the pommel.
        internal static HandHold Sword(Transform grip,bool right)
            => Wrapped(grip.position,grip.rotation*Quaternion.Euler(90,0,0),right);

        internal static HandHold Wrapped(Vector3 point,Quaternion upright,bool right,HandShape shape=null)
        {
            shape??=HandShape.Load;
            var offset=shape.wrist;
            var rotation=shape.turn;
            if(!right) { offset.x=-offset.x; rotation.y=-rotation.y; rotation.z=-rotation.z; }
            return new HandHold {shape=shape, wrist=point+upright*offset,turn=upright*rotation,
                load=shape==HandShape.Load ? 1 : 0};
        }

        internal void LoadAt(Vector3 centre,Quaternion upright,bool right,float amount,float release,float paper,float shaft)
        {
            packet=paper;
            rod=shaft;
            var offset=Vector3.Lerp(HandShape.Load.wrist,HandShape.Packet.wrist,packet);
            offset=Vector3.Lerp(offset,HandShape.Rod.wrist,rod);
            var rotation=HandShape.Load.turn;
            if(!right) { offset.x=-offset.x; rotation.y=-rotation.y; rotation.z=-rotation.z; }
            wrist=Vector3.Lerp(wrist,centre+upright*offset,amount);
            turn=Quaternion.Slerp(turn,upright*rotation,amount);
            load=amount;
            open=release;
        }
    }

    internal sealed partial class PlayerHand
    {
        static readonly string[] Digits={"Index","Middle","Ring","Little","Thumb"};
        static readonly string[] Segments={"Proximal","Intermediate","Distal"};
        readonly Transform[] bones=new Transform[15];
        readonly Quaternion[] relaxed=new Quaternion[15];
        readonly Quaternion[] open=new Quaternion[15];
        readonly Quaternion[] pistol,musket,carry,load,leftLock,foreBraceGrip,blowGrip,packetGrip,rodGrip,pressGrip;
        readonly Dictionary<HandShape,Quaternion[]> fittings=new();
        bool atRest;
        bool held;
        HandHold last;

        internal PlayerHand(Dictionary<string,Transform> rig,string side)
        {
            bool right=side=="Right";
            for(int i=0;i<bones.Length;i++)
            {
                int digit=i/3;
                bones[i]=rig[side+Digits[digit]+Segments[i%3]];
                float curl=digit==4 ? (i%3==0 ? 24 : 9) : (i%3==1 ? 18 : 10)+digit*4;
                open[i]=bones[i].localRotation;
                relaxed[i]=open[i]*Quaternion.AngleAxis(-curl,Vector3.right);
            }
            if(right) pistol=Fit(HandShape.Pistol,false);
            if(right) carry=Fit(HandShape.Carry,false);
            musket=Fit(right ? HandShape.Musket : HandShape.Support,false);
            if(!right)
            {
                leftLock=Fit(HandShape.Lock,false);
                foreBraceGrip=Fit(HandShape.ForeBrace,false);
            }
            else blowGrip=Fit(HandShape.Blow,false);
            load=Fit(HandShape.Load,!right);
            packetGrip=Fit(HandShape.Packet,!right);
            rodGrip=Fit(HandShape.Rod,!right);
            pressGrip=Fit(HandShape.Press,!right);
            foreach(var shape in new[]{HandShape.Rum,HandShape.Rail,HandShape.Shot,HandShape.Eyepiece,
                HandShape.Objective,HandShape.Spoke,HandShape.Staff,HandShape.Compass})
                fittings.Add(shape,Fit(shape,!right));
            FitCombat(right);
            Relax();
        }

        // Solve in bind order. Carry each knuckle's roll into the next joint.
        Quaternion[] Fit(HandShape shape,bool mirror)
        {
            var result=new Quaternion[bones.Length];
            var wrist=shape.turn;
            if(mirror) { wrist.y=-wrist.y; wrist.z=-wrist.z; }
            var parent=wrist;
            for(int i=0;i<bones.Length;i++)
            {
                if(i%3==0) parent=wrist;
                var basis=parent*bones[i].localRotation;
                var direction=shape.directions[i];
                if(mirror) direction.x=-direction.x;
                var turn=Quaternion.FromToRotation(basis*Vector3.up,direction)*basis;
                result[i]=Quaternion.Inverse(parent)*turn;
                parent=turn;
            }
            return result;
        }

        internal void AfterSample() { held=false; atRest=false; }

        Vector3? thumbRest;
        internal void RestoreThumb()
        {
            if(!thumbRest.HasValue) return;
            bones[12].localPosition=thumbRest.Value;
            thumbRest=null;
        }

        internal void Relax()
        {
            held=false;
            if(atRest) return;
            for(int i=0;i<bones.Length;i++) bones[i].localRotation=relaxed[i];
            atRest=true;
        }

        internal void Open(float amount)
        {
            held=false;
            for(int i=0;i<bones.Length;i++)
                bones[i].localRotation=Quaternion.Slerp(relaxed[i],open[i],amount);
            atRest=false;
        }

        internal void Close(HandHold hold,bool watch)
        {
            if(hold.shape==HandShape.Compass)
            {
                // Start the thumb at the heel of the open palm. The default
                // grip pivots near the knuckles and folds back over the case.
                var thumb=bones[12];
                thumbRest??=thumb.localPosition;
                var wrist=thumb.parent;
                thumb.position=wrist.position+wrist.rotation*new Vector3(-.004f,.006f,.006f);
            }

            // An unsampled legacy watch pose can retain the digit rotations.
            // Authored animation invalidates this cache in AfterSample.
            if(hold.authored>0) held=false;
            else if(watch)
            {
                var a=hold.action;
                if(held && last.shape==hold.shape && last.action.form==a.form &&
                    last.open==hold.open && last.pull==hold.pull && last.load==hold.load && last.nearLock==hold.nearLock &&
                    last.foreBrace==hold.foreBrace && last.staff==hold.staff && last.press==hold.press &&
                    last.rod==hold.rod && last.packet==hold.packet &&
                    last.pinch==hold.pinch && last.cradle==hold.cradle && last.blow==hold.blow &&
                    last.action.pressure==a.pressure && last.action.hook==a.hook &&
                    last.action.spread==a.spread && last.action.pinch==a.pinch)return;
                last=hold;
                held=true;
            }
            if(hold.action.form!=Grasp.None) { Articulate(hold); return; }
            Quaternion[] grip=null;
            bool fitted=hold.shape!=null && fittings.TryGetValue(hold.shape,out grip);
            if(!fitted) grip=hold.shape==HandShape.Pistol ? pistol : hold.shape==HandShape.Carry ? carry : musket;
            for(int i=0;i<bones.Length;i++)
            {
                var turn=grip[i];
                if(hold.blow>0 && blowGrip!=null)
                {
                    float r=Mathf.Clamp01(hold.blow/.246f);
                    float u=Mathf.InverseLerp(.246f,1,hold.blow);
                    var lifted=Quaternion.Slerp(grip[i],open[i],i<3 ? .22f : i<12 ? .56f : .63f);
                    if(i==12) lifted*=Quaternion.AngleAxis(1,Vector3.right);
                    turn=Quaternion.Slerp(Quaternion.Slerp(grip[i],lifted,r),blowGrip[i],Mathf.SmoothStep(0,1,u/.85f));
                    float loose=.84f*Mathf.SmoothStep(0,1,u/.43f)*Mathf.Min(1,(1-u)*6);
                    turn=Quaternion.Slerp(turn,open[i],loose);
                }
                if(hold.nearLock>0 && leftLock!=null)
                    turn=Quaternion.Slerp(turn,leftLock[i],hold.nearLock);
                if(hold.foreBrace>0 && foreBraceGrip!=null)
                    turn=Quaternion.Slerp(turn,foreBraceGrip[i],hold.foreBrace);
                if(fitted && hold.open>0)
                {
                    // Unhook the four fingers before the thumb leaves the
                    // near side of the shaft. Keep the tips clear of its rack.
                    float amount=hold.open;
                    // Seat the thumb below the brass before the four fingers roll over it.
                    if(hold.shape==HandShape.Objective && i>=12)
                        amount=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,1,amount));
                    if(hold.shape==HandShape.Staff)
                        amount*=1-hold.staff*(i>=12 ? .94f : .19f);
                    turn=Quaternion.Slerp(turn,open[i],amount);
                }
                if(hold.cradle>0) turn=Quaternion.Slerp(turn,carry[i],hold.cradle);
                if(hold.pull>0)
                {
                    // Keep the trigger on its pin as the stock rolls into
                    // the heel. Close the other pads only on a firing grip.
                    bool firing=pistol!=null && (hold.shape==HandShape.Pistol || hold.shape==HandShape.Musket);
                    float close=i==0 ? -6 : !firing ? 0 : i==13 ? -.54f :
                        i>=3 && i<12 ? (i%3==1 ? -.8f : i%3==2 ? -.5f : 0) : 0;
                    if(close!=0) turn*=Quaternion.AngleAxis(close*hold.pull,Vector3.right);
                }
                if(hold.load>0)
                {
                    // The index and thumb retain the paper while the outer
                    // fingers trail the reach. Reclose the little finger last.
                    int digit=i/3;
                    float loosen=hold.open*(digit==4 ? .65f : .8f+.14f*digit);
                    if(digit>0 && digit<4) loosen+=hold.pinch*(.27f+digit*.095f);
                    var form=Quaternion.Slerp(load[i],packetGrip[i],hold.packet);
                    form=Quaternion.Slerp(form,rodGrip[i],hold.rod);
                    var work=Quaternion.Slerp(form,relaxed[i],loosen);
                    turn=Quaternion.Slerp(turn,work,hold.load);
                }
                if(hold.press>0) turn=Quaternion.Slerp(turn,pressGrip[i],hold.press);
                bones[i].localRotation=hold.authored>0 ?
                    Quaternion.Slerp(turn,bones[i].localRotation,hold.authored) : turn;
            }
            atRest=false;
        }
    }
}
