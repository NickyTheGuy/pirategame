using UnityEngine;

namespace PirateGame.Gunnery
{
    internal enum PistolSurface : byte { Air, Wood, Metal, Water, Cloth, Character, Blade }

    internal sealed partial class PatrolRange
    {
        // Only populated in the opt-in solo practice voyage.
        internal Watchman[] Practice;

        internal const int PistolDamage=50, MusketDamage=75, BayonetDamage=35;

        internal const float CutReach=1.32f;
        internal static int CutDamage(Item item) => item switch {
            Item.Cutlass=>35, Item.FineCutlass=>40, Item.OfficerCutlass=>50, _=>0
        };

        // The trace first stops at solid cover or the sea. Compare all living British
        // sailors in their own deck frames before applying damage to the closest one.
        internal (PistolSurface Surface, Vector3 Point, Vector3 Normal) FirearmHit(
            Vector3 eye, Vector3 aim, Ocean.Frame sea, GunBattery battery, Item weapon, bool thrust, bool backhand=false,
            bool secondPair=false)
        {
            if(!Stack.IsCutlass(weapon))
                return StrikeAlong(eye,aim,sea,battery,weapon,thrust,thrust ? 1.95f : 100f);

            // Sample a single cut across the reticle. Prefer the aimed target,
            // break ties in swing order and stop at the first exposed sailor.
            // Each sample checks hulls, cloth and guns in the same deck frame.
            float across=backhand ? .55f : -.55f;
            var stroke=secondPair ? (backhand ? Stroke.Level : Stroke.Chop) : (backhand ? Stroke.Return : Stroke.Cut);
            var centre=StrikeAlong(eye,aim,sea,battery,weapon,true,CutReach,across,stroke);
            if(centre.Surface is PistolSurface.Character or PistolSurface.Blade) return centre;
            float step=backhand ? -8 : 8;
            for(int i=1;i<=3;i++)
            {
                for(int side=1;side>=-1;side-=2)
                {
                    var direction=Quaternion.AngleAxis(step*i*side,Vector3.up)*aim;
                    var contact=StrikeAlong(eye,direction,sea,battery,weapon,true,CutReach,across,stroke);
                    if(contact.Surface is PistolSurface.Character or PistolSurface.Blade) return contact;
                }
            }
            return centre;
        }

        (PistolSurface Surface, Vector3 Point, Vector3 Normal) StrikeAlong(
            Vector3 eye,Vector3 aim,Ocean.Frame sea,GunBattery battery,Item weapon,bool thrust,float range,float across=0,
            Stroke stroke=Stroke.Jab)
        {
            var hit=TraceFirearm(eye,aim,sea,battery,range);
            float reach=(hit.Point-eye).magnitude;
            var world=sea.ToWorld(eye);
            var direction=sea.Rotation*aim;
            Watchman[] target=null;
            int post=-1;
            Contact strike=default;
            for(int i=Practice==null ? 0 : -1;i<Brigs.Length;i++)
            {
                if(i>=0 && (!Brigs[i].Afloat(sea.Time) ||
                    (Brigs[i].Centre(sea.Time)-world).sqrMagnitude>(reach+35)*(reach+35))) continue;
                var pose=i<0 ? new Pose(sea.Origin,sea.Rotation) : Brigs[i].At(sea.Time);
                var watch=i<0 ? Practice : Watch[i];
                var travel=Quaternion.Inverse(pose.rotation)*direction*range;
                var sweep=new CharacterSweep(Local(pose,world),travel,reach,thrust ? .065f : .006f);
                for(int j=0;j<watch.Length;j++)
                    if(!watch[j].Health.Dead) sweep.Test((ulong)j,BodyAt(watch[j]),Boarding.KneeDrop*watch[j].Crouch(sea.Time));
                if(!sweep.Found) continue;
                var contact=sweep.Contact(pose,sea.Time,i);
                reach=sweep.Fraction*range;
                target=watch;
                post=(int)contact.Sailor;
                strike=contact;
                hit=(PistolSurface.Character,sea.ToDeck(contact.Point),Quaternion.Inverse(sea.Rotation)*contact.Normal);
            }
            if(target==null) return hit;
            ref var sailor=ref target[post];
            var local=Quaternion.Inverse(FacingAt(sailor));
            var entry=local*(strike.Mark.Point-BodyAt(sailor));
            if(thrust) entry.y+=Boarding.KneeDrop*sailor.Crouch(sea.Time);
            var line=new BulletMark(entry,local*strike.Travel);
            int damage=Stack.IsCutlass(weapon) ? CutDamage(weapon) :
                thrust ? BayonetDamage : Stack.IsMusket(weapon) ? MusketDamage : PistolDamage;
            if(thrust)
            {
                int dealt=CharacterHealth.MeleeDamage(damage,DeckSession.Blocking(sailor.Action),sailor.Facing,strike.Travel);
                if(dealt<damage) hit.Surface=PistolSurface.Blade;
                sailor.TakeBlade(dealt,strike.Travel,across,dealt<damage ? Stroke.Block : stroke,line);
            }
            else
            {
                sailor.Health.Bullet=line;
                sailor.Health.Damage(damage,strike.Travel);
            }
            if(sailor.Health.Dead) LeaveStation(ref sailor);
            else if(!thrust && !sailor.Health.Disabled)
                sailor.Reaction=new Shipwright.CrewReaction { Cause=Shipwright.CrewReaction.Sound.Wounded,
                    Bearing=sailor.Facing, Remaining=Shipwright.CrewReaction.Recovery };
            return hit;
        }

        // An instantaneous sight line, resolved once by the authority. No cannon damage path.
        internal (PistolSurface Surface, Vector3 Point, Vector3 Normal) TraceFirearm(
            Vector3 eye, Vector3 aim, Ocean.Frame sea, GunBattery battery, float range=100)
        {
            float reach=range;
            var kind=PistolSurface.Air;
            var normal=Vector3.zero;
            var world=sea.ToWorld(eye);
            var direction=sea.Rotation*aim;
            if(geometry.Raycast(eye,aim,out var own,reach,JackalTarget.PistolMask,QueryTriggerInteraction.Ignore))
            {
                kind=own.collider.gameObject.layer==JackalTarget.Cloth ? PistolSurface.Cloth : PistolSurface.Wood;
                reach=own.distance;
                normal=own.normal;
            }
            // The four moving barrels aren't part of the stationary hull colliders.
            for(int i=0;i<GunBattery.Count;i++)
            {
                if(!battery.Installed(i)) continue;
                var gun=battery.Guns[i];
                var bore=GunBattery.Bore(i,gun.Traverse,gun.Elevation);
                var reverse=Quaternion.Inverse(bore);
                float length=battery.Length(i);
                var barrel=new Bounds(Vector3.forward*(length*.5f-.22f),new Vector3(.36f,.36f,length+.44f));
                var ray=new Ray(reverse*(eye-GunBattery.Pivot(i)),reverse*aim);
                if(!barrel.IntersectRay(ray,out float distance) || distance>=reach) continue;
                reach=distance;
                kind=PistolSurface.Metal;
                var contact=ray.GetPoint(distance);
                normal=bore*new Vector3(contact.x,contact.y,0).normalized;
                if(normal.sqrMagnitude<.5f || Mathf.Abs(Vector3.Dot(normal,aim))<.06f) normal=-aim;
            }
            for(int i=0;i<Brigs.Length;i++)
            {
                ref var brig=ref Brigs[i];
                if(!brig.Visible(sea.Time) || (brig.Centre(sea.Time)-world).sqrMagnitude>(reach+35)*(reach+35)) continue;
                var pose=brig.At(sea.Time);
                var local=Local(pose,world);
                int layers=1<<ShipLayer(i) | 1<<SparLayer(i/2);
                if(!geometry.Raycast(local,Quaternion.Inverse(pose.rotation)*direction,out var hit,reach,
                    layers,QueryTriggerInteraction.Ignore)) continue;
                string name=hit.collider.name;
                kind=panels.ContainsKey(hit.collider) ? PistolSurface.Cloth :
                    name.EndsWith("barrel pitch") || name.Contains("chainplates") ? PistolSurface.Metal : PistolSurface.Wood;
                reach=hit.distance;
                normal=Quaternion.Inverse(sea.Rotation)*(pose.rotation*hit.normal);
            }
            float Height(float t)
            {
                Vector3 p=world+t*direction;
                return p.y-Ocean.Level-Ocean.Rise(p,sea.Time);
            }
            // Below deck the bilge is dry even when the gun is below sea level.
            if(eye.y>0 && Height(0)>0)
                for(float start=0;start<reach;start+=.6f)
                {
                    float end=Mathf.Min(start+.6f,reach);
                    if(Height(end)>0) continue;
                    for(int j=0;j<7;j++)
                    {
                        float mid=(start+end)*.5f;
                        if(Height(mid)>0) start=mid;
                        else end=mid;
                    }
                    reach=end;
                    normal=Quaternion.Inverse(sea.Rotation)*Vector3.up;
                    kind=PistolSurface.Water;
                    break;
                }
            return (kind,eye+aim*reach,normal);
        }
    }
}
