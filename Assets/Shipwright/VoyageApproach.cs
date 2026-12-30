using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Use visible opponents on the line of the stroke on every peer.
        // Neither a hit result nor the authority's private target is read
        // here. A short step out of the lane still leaves the swing empty.
        internal bool FindApproach(PirateModel source,TaskAtSea stroke,out Vector3 mark)
        {
            mark=default;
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
            return best<float.MaxValue;
        }
    }
}
