using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // While a guard is already occupied, a second close chop can
        // arrive from the other side. Read its visible line only. A
        // feint still gets a small turn but cannot displace the bind.
        internal bool CrossingChop(PirateModel defender,Vector3 held,out Vector3 towards,out float lead)
        {
            towards=default;
            lead=.107f;
            if(!fight.Bridged || !defender?.Root) return false;
            var target=defender.Root;
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                ref var hand=ref Watch.Poses[i];
                if(hand.Recruit==0 || hand.Health.Disabled || hand.Action!=TaskAtSea.Chop) continue;
                float until=ContactTime(hand.Action)-(SailingSnapshot.Seconds-hand.ActionStart);
                if(until<0 || until>=lead) continue;
                var source=displayHands.Body(i);
                if(!source?.Root || !source.BladeDrawn) continue;
                var offset=target.position-source.Root.position;
                var local=Quaternion.Inverse(source.Root.rotation)*offset;
                if(local.z<.61f || local.z>1.08f || Mathf.Abs(local.y)>.385f || Mathf.Abs(local.x)>.32f ||
                    Vector3.Dot(-offset,target.forward)<offset.magnitude*.68f) continue;
                var other=BetweenBlades(source,defender,held)-held;
                if(other.sqrMagnitude<.163f*.163f || other.sqrMagnitude>.48f*.48f) continue;
                lead=until;
                towards=other;
            }
            return towards!=Vector3.zero;
        }

        // Two riflemen can reach one guard a beat apart. If a heel is
        // already coming in from the exposed flank, keep the second
        // stroke within reach of both the blade and the shoulder.
        bool CrossedGuard(PirateModel source,PirateModel defender)
        {
            var guns=GetComponent<GunView>();
            if(!guns) return false;
            var hands=Range.Watch[fight.Ship];
            var target=defender.Root;
            for(int i=0;i<hands.Length;i++)
            {
                ref var hand=ref hands[i];
                if(hand.Action!=TaskAtSea.ButtStrike || hand.Health.Disabled) continue;
                float age=SailingSnapshot.Seconds-hand.ActionStart;
                if(age<.2f || age>ContactTime(hand.Action)+.025f) continue;
                var other=guns.WatchModel(fight.Ship,i);
                if(other==source || !other?.Root || !other.MusketDrawn) continue;
                var to=target.position-other.Root.position;
                var local=Quaternion.Inverse(other.Root.rotation)*to;
                if(local.z<.5f || local.z>PatrolRange.StockReach+.05f ||
                    Mathf.Abs(local.x)>.31f || Mathf.Abs(local.y)>.5f) continue;
                if(Vector3.Dot(-to,target.forward)<.5f*to.magnitude) return true;
            }
            return false;
        }

        // Use visible opponents on the line of the stroke on every peer.
        // Neither a hit result nor the authority's private target is read
        // here. A short step out of the lane still leaves the swing empty.
        internal bool FindApproach(PirateModel source,TaskAtSea stroke,out Vector3 mark)=>
            FindApproach(source,stroke,out mark,out _);

        internal bool FindApproach(PirateModel source,TaskAtSea stroke,out Vector3 mark,out VoyageMotion musket)
        {
            mark=default;
            musket=null;
            PirateModel raisedGun=null;
            if(!fight.Bridged || !source?.Root) return false;
            var origin=source.Root;
            bool point=stroke is TaskAtSea.Thrust or TaskAtSea.LowThrust;
            bool stock=stroke==TaskAtSea.ButtStrike;
            float limit=point ? BayonetReach+.14f : stock ? PatrolRange.StockReach+.14f : PatrolRange.CutReach+.22f;
            var rotation=origin.rotation;
            var inv=Quaternion.Inverse(rotation);
            bool navy=source.Kit;
            float best=float.MaxValue;
            Vector3 at=default;
            void Consider(Vector3 feet,float drop,bool guarding,PirateModel other,FirearmView held=null,bool timed=false)
            {
                var local=inv*(feet-origin.position);
                if(local.z<.41f || Mathf.Abs(local.y)>.62f || local.sqrMagnitude>limit*limit ||
                    Mathf.Abs(local.x)>Mathf.Min(.63f*local.z,point ? .436f : .73f)) return;
                float score=Mathf.Abs(local.x)+.32f*Mathf.Abs(local.z-(point ? 1.71f : stock ? 1 : 1.18f));
                if(score>=best) return;
                best=score;
                raisedGun=guarding ? other : null;
                if(guarding && held is { Visible:true })
                {
                    at=held.GuardPoint(timed);
                    return;
                }
                if(guarding && other!=null)
                {
                    var up=other.Root.up;
                    var line=Vector3.ProjectOnPlane(origin.position-other.Root.position,up).normalized;
                    var meet=other.Root.position+up*1.45f+
                        (navy ? line*(point || stock ? .55f : .4f) : other.Root.forward*.45f);
                    at=BetweenBlades(source,other,meet);
                    if(stock && navy && CrossedGuard(source,other))
                    {
                        var shoulder=feet+ContactPlace(stroke,feet-origin.position,drop);
                        at=Vector3.MoveTowards(shoulder,at,.12f);
                    }
                    return;
                }
                if(stock)
                {
                    // The heel meets the shoulder in the Jackal frame.
                    // The prize deck can roll under the striker. Using
                    // its tilted up vector here also moves the heel
                    // along the stroke just before the confirmed hit.
                    at=feet+ContactPlace(stroke,feet-origin.position,drop);
                    return;
                }
                var entry=ContactPlace(stroke,local,drop,Vector3.forward);
                if(!navy && stroke==TaskAtSea.Backcut)
                    entry+=Vector3.Cross(Vector3.up,Vector3.ProjectOnPlane(local,Vector3.up).normalized)*.088f;
                at=feet+rotation*entry;
            }

            var watch=Range.Watch[fight.Ship];
            if(navy)
            {
                foreach(var pair in crew)
                {
                    var player=pair.Value;
                    if(player.Health.Disabled) continue;
                    var facing=Quaternion.Euler(0,player.Pose.Yaw,0)*Vector3.forward;
                    // A braced guard can absorb the force but only a
                    // moving parry catches the heel ahead of the body.
                    bool timed=Stack.IsCutlass(player.Weapon.Kind) && player.Weapon.Remaining>0;
                    bool raised=(stock ? timed : player.Weapon.Guarding) &&
                        Vector3.Dot(origin.position-player.Pose.Feet,facing)>.37f;
                    Consider(player.Pose.Feet,player.Pose.Lowered,raised,player.Figure?.Rig,player.Display,timed);
                }
                for(int i=0;i<Watch.Poses.Length;i++)
                {
                    ref var p=ref Watch.Poses[i];
                    if(p.Recruit==0 || p.Health.Disabled) continue;
                    var other=displayHands.Body(i);
                    if(!other?.Root || !other.Root.gameObject.activeInHierarchy) continue;
                    var delta=origin.position-other.Root.position;
                    bool raised=(p.Action==TaskAtSea.Guard || !stock && Blocking(p.Action)) &&
                        Vector3.Dot(delta,other.Root.forward)>.42f*delta.magnitude;
                    Consider(other.Root.position,p.Lowered,raised,other);
                }
            }
            else
            {
                var guns=GetComponent<GunView>();
                if(!guns) return false;
                for(int i=0;i<watch.Length;i++)
                {
                    ref var hand=ref watch[i];
                    if(hand.Health.Disabled) continue;
                    var other=guns.WatchModel(fight.Ship,i);
                    if(!other?.Root || !other.Root.gameObject.activeInHierarchy) continue;
                    bool raised=Blocking(hand.Action) && Vector3.Dot(origin.position-other.Root.position,other.Root.forward)>.36f;
                    Consider(other.Root.position,Boarding.KneeDrop*hand.Crouch(SailingSnapshot.Seconds),raised,other);
                }
            }
            mark=at;
            if(stroke==TaskAtSea.Backcut && raisedGun!=null && raisedGun.MusketDrawn)
                musket=raisedGun.Wardrobe?.Motion;
            return best<float.MaxValue;
        }
    }
}
