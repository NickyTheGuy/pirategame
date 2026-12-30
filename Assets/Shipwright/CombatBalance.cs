using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        // Root and contacts stay with the simulation. These offsets, in
        // rig metres, feed both legs before the knee and ankle solve.
        struct Balance
        {
            // L on the exported driver is the sailor's anatomical right.
            internal Vector3 right,left;
            internal void Shift(float x)
            {
                right.x-=x;
                left.x-=x;
            }
            internal void Plant(bool useRight,Vector3 offset)
            {
                if(useRight) right+=offset;
                else left+=offset;
            }
        }

        static float Beat(float age,float start,float peak,float hold,float end) =>
            Ease(age,start,peak)-Ease(age,hold,end);

        void CombatStep(TaskAtSea task,float age,bool armed,float room,float breath,ref Balance feet,
            ref float lead,ref float width,ref float drop,ref float shift,ref float back)
        {
            bool attack=DeckSession.Cutting(task) || DeckSession.Stabbing(task);
            bool frontRight=!armed && (uniform || !pirate);
            int hand=frontRight ? 1 : -1;
            float still=1-walk;
            width=.077f*still;
            lead=-hand*.126f*still;
            drop+=.063f+.011f*breath;
            back+=.026f;
            if(attack)
            {
                bool heavy=task==TaskAtSea.Chop;
                bool stock=task==TaskAtSea.ButtStrike;
                float contact=DeckSession.ContactTime(task);
                float clock=Impact.PoseAge(age,contact);
                float reach=armed && !stock ? ThrustRoom(room) : 1;
                float load=Beat(clock,0,contact*.48f,contact*.54f,contact*.97f);
                float press=Beat(clock,contact*.48f,contact+.008f,contact+.058f,contact+.277f);
                float through=Beat(clock,contact-.04f,contact+.093f,contact+.113f,contact+.29f);
                float forward=Ease(clock,contact*.43f,contact-.039f);
                float recover=Ease(clock,contact+.083f,contact+.277f);
                float step=forward-recover;
                // The lead foot arrives before the edge. The hip continues
                // past contact, with the back boot staying on its mark.
                float stride=stock ? .094f : armed ? .238f : heavy ? .175f : .152f;
                float arc=.189f*forward*(1-forward)+.128f*recover*(1-recover);
                feet.Plant(frontRight,new Vector3(hand*.021f*step,arc,step*stride)*(still*reach));
                float thrust=(stock ? .081f : armed ? .129f : .11f)*press*reach;
                float bend=(heavy ? .099f : stock ? .054f : .071f)*press;
                if(task==TaskAtSea.LowThrust) bend+=.063f*press*reach;
                drop+=.034f*load+bend+.022f*through;
                back+=.047f*load-thrust-.024f*through*reach;
                float turn=task==TaskAtSea.Backcut ? -1 : 1;
                shift+=hand*(.037f*press-.025f*load-.04f*through*turn);
            }
            else if(task==TaskAtSea.Recoil)
            {
                float rock=Beat(age,0,.106f,.182f,.53f);
                float returnFoot=Ease(age,.059f,.26f);
                drop+=.064f*rock;
                back+=.089f*rock;
                feet.Plant(frontRight,new Vector3(0,.21f*returnFoot*(1-returnFoot),
                    (1-returnFoot)*.134f)*still);
            }
            else if(task==TaskAtSea.Dodge)
            {
                float evade=Beat(age,0,.115f,.245f,.43f);
                drop+=.071f+.042f*evade;
                back+=.045f*evade;
            }
            else if(DeckSession.Blocking(task))
            {
                float set=blockWeight;
                float catchForce=Contact.Pressure;
                back+=.065f*catchForce;
                drop+=.054f*catchForce;
                shift-=hand*.03f*catchForce;
                drop+=.048f*set;
                back+=.048f*set;
                shift-=hand*.031f*set;
            }
            feet.Shift(shift*still);
        }

        // Free hand of an officer, gunner or shipwright. Bring the cuff
        // clear of an incoming edge, open on the return, and keep it off
        // the pistol lock while the loading drill owns the support hand.
        void BalanceArm(TaskAtSea action,float age,bool sword,in Blow blow,Vector3 wound,
            float since,float aim)
        {
            if(!sword && (ReloadPhase>.065f && ReloadPhase<.956f || action==TaskAtSea.Cheer))
                return;
            float draw=drawAmount*(1-.57f*walk);
            float pressure=Contact.Pressure;
            float ready=Mathf.Max(blockWeight,pressure);
            float drive=0,release=0,gather=0;
            if(DeckSession.Cutting(action))
            {
                float hit=DeckSession.ContactTime(action);
                age=Impact.PoseAge(age,hit);
                drive=Beat(age,hit-.139f,hit+.012f,hit+.064f,hit+.219f);
                gather=Beat(age,0,hit*.48f,hit*.54f,hit-.013f);
                release=Beat(age,hit+.037f,hit+.137f,hit+.167f,hit+.29f);
            }
            float aimOff=sword ? 0 : aim;
            float check=action==TaskAtSea.Recoil ? 1-Ease(age,.15f,.55f) : 0;
            float pull=Clamp01(drive+blow.snap*.57f+check*.87f+pressure*.72f);
            float lift=Clamp01(gather+.53f*ready+.71f*release);
            float brace=blow.catchWeight;
            float across=action==TaskAtSea.Backcut ? .047f : 0;
            var hand=new Vector3(-.335f-(sword ? .121f : .22f)*pull-across*drive+(sword ? .027f : .073f)*lift,
                1.014f+.214f*lift+.089f*pull+.082f*ready,
                .272f+.034f*lift-(sword ? .068f : .289f)*pull-.19f*aimOff);
            if(!sword)
            {
                // Let the empty arm hang from the shoulder between actions.
                // Let it float up a little as the eyes pass over the lock.
                hand+=new Vector3(-.05f,-.342f+.124f*aimOff,-.176f+.097f*aimOff)*(1-.6f*pull);
                hand+=new Vector3(.032f,.107f,.088f)*idlePose.Inspect;
            }
            if(brace>0)
            {
                var ribs=new Vector3(-.21f,1.19f-.17f*wound.y,.29f);
                hand=Vector3.Lerp(hand,ribs,brace);
            }
            if(aimOff>0) hand.x-=.12f*Beat(since,0,.095f,.15f,.49f);
            Hold(-1,hand,Quaternion.Euler(-66+(sword ? -18 : 27)*pull,-34+23*lift,-63+38*lift),
                .32f-.24f*pull+.26f*ready,draw);
            Relax(-1,8);
        }

        // A strike has a short leading impulse, a slower transfer of weight,
        // and a counter-rotation as the sailor catches their balance. No extra
        // animation timer survives a correction, a death or a change of ship.
        readonly struct Blow
        {
            internal readonly Vector3 direction;
            internal readonly float snap,catchWeight,counter,air;
            internal readonly bool cannon,stock;
            internal bool Active=>snap+catchWeight+counter+air>0;
            internal Blow(in CharacterHealth health,Quaternion facing,Vector3 flinch)
            {
                stock=health.Staggered;
                cannon=health.Disabled && !stock;
                float t=health.ReactionAge;
                Vector3 local=health.Disabled ? Quaternion.Inverse(facing)*health.Travel : flinch;
                direction=local.normalized;
                float size=health.Disabled ? 1 : Clamp01(flinch.magnitude/.54f);
                if(cannon)
                {
                    float land=CharacterHealth.ThrowSeconds;
                    snap=Beat(t,0,.071f,.116f,land+.03f);
                    catchWeight=Beat(t,land-.115f,land+.064f,land+.145f,land+.56f);
                    counter=Beat(t,land+.082f,land+.235f,land+.28f,land+.62f);
                    air=Beat(t,0,.14f,.152f,land);
                }
                else
                {
                    snap=size*Beat(t,0,.048f,.064f,.157f);
                    catchWeight=size*Beat(t,.037f,.137f,.153f,.296f);
                    counter=size*Beat(t,.136f,.212f,.228f,.313f);
                    air=0;
                }
            }

            internal void Brace(ref Balance feet,float moving,Vector3 wound,
                ref float drop,ref float shift,ref float back)
            {
                var d=direction;
                float still=1-moving;
                bool right=Abs(d.x)>.24f ? d.x>0 : wound.x>0;
                float low=wound.y;
                float weight=catchWeight;
                float reach=cannon ? .167f : stock ? .085f : .061f;
                float side=reach*d.x*(snap+.64f*weight)-.021f*counter*d.x+.033f*wound.x;
                shift+=side;
                feet.Shift(side*still);
                back-=reach*d.z*(.52f*snap+.96f*weight);
                back+=.036f*counter*d.z;
                float brace=cannon ? .178f : stock ? .11f : .081f;
                drop=Clamp(drop+.036f*snap+brace*weight+.078f*low-.104f*air,-.1f,.415f);
                float step=weight*still;
                if(cannon)
                {
                    // The two boots trail during the existing cannon throw.
                    // One touches first, then the other catches the body.
                    feet.Plant(!right,(Vector3.up*.192f-d*.22f)*air);
                    feet.Plant(right,(Vector3.up*.131f-d*.069f)*air);
                }
                feet.Plant(right,(d*reach+Vector3.right*(right ? .04f : -.04f))*step+
                    Vector3.up*(.115f*step*(1-step)));
            }
        }
    }
}
