using UnityEngine;

namespace PirateGame.Gunnery
{
    internal enum PistolSurface : byte { Air, Wood, Metal, Water, Cloth, Character, Blade }

    // Ship and barrel indices of -1 mean our own deck and a fixed surface.
    internal struct FirearmContact
    {
        internal PistolSurface Surface;
        internal Vector3 Point, Normal;
        internal int Ship, Barrel;
        internal uint Store;

        internal FirearmContact(PistolSurface surface,Vector3 point,Vector3 normal,int ship=-1,int barrel=-1,uint store=0)
        {
            Surface=surface;
            Point=point;
            Normal=normal;
            Ship=ship;
            Barrel=barrel;
            Store=store;
        }
    }

    internal sealed partial class PatrolRange
    {
        // Only populated in the opt-in solo practice voyage.
        internal Watchman[] Practice;

        internal const int PistolDamage=50, MusketDamage=75, BayonetDamage=35;
        // Horizontal distance between fighters, not the near face of the body capsule.
        internal const float InsidePoint=1.42f, StockReach=InsidePoint+.10f;

        internal bool InsideBayonet(Vector3 eye,Vector3 aim,Ocean.Frame sea,GunBattery battery,float lowered)
        {
            FindContact(eye,aim,sea,battery,true,StockReach,out _,out float gap,lowered);
            return gap<InsidePoint;
        }

        internal const float CutReach=1.32f;
        internal static int CutDamage(Item item) => item switch {
            Item.Cutlass=>35, Item.FineCutlass=>40, Item.OfficerCutlass=>50, _=>0
        };

        internal FirearmContact BulletHit(
            Vector3 from,Vector3 dir,Ocean.Frame sea,GunBattery battery,Item weapon,float length,bool openAir)
            => StrikeAlong(from,dir,sea,battery,weapon,false,length,openAir:openAir);

        // The trace first stops at solid cover or the sea. Compare all living British
        // sailors in their own deck frames before applying damage to the closest one.
        internal FirearmContact FirearmHit(
            Vector3 eye, Vector3 aim, Ocean.Frame sea, GunBattery battery, Item weapon, bool thrust, bool backhand=false,
            bool secondPair=false,bool stock=false,float lowered=0)
        {
            if(!Stack.IsCutlass(weapon))
                return StrikeAlong(eye,aim,sea,battery,weapon,thrust,stock ? StockReach : thrust ? 1.95f : 100f,stock:stock,lowered:lowered);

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

        // Selection and contact share the same cover, sight line and target ordering.
        FirearmContact FindContact(
            Vector3 eye,Vector3 aim,Ocean.Frame sea,GunBattery battery,bool thrust,float range,
            out Contact strike,out float gap,float lowered,bool openAir=false)
        {
            var hit=TraceFirearm(eye,aim,sea,battery,range,stores:!thrust,openAir:openAir);
            float reach=(hit.Point-eye).magnitude;
            var world=sea.ToWorld(eye);
            var direction=sea.Rotation*aim;
            strike=default;
            gap=float.PositiveInfinity;
            for(int i=Practice==null ? 0 : -1;i<Brigs.Length;i++)
            {
                if(i>=0 && (!Brigs[i].Afloat(sea.Time) ||
                    (Brigs[i].Centre(sea.Time)-world).sqrMagnitude>(reach+35)*(reach+35))) continue;
                var pose=i<0 ? new Pose(sea.Origin,sea.Rotation) : Brigs[i].At(sea.Time);
                var watch=i<0 ? Practice : Watch[i];
                var travel=Quaternion.Inverse(pose.rotation)*direction*range;
                var start=Local(pose,world);
                var sweep=new CharacterSweep(start,travel,reach,thrust ? .065f : .006f);
                for(int j=0;j<watch.Length;j++)
                    if(watch[j].Combatant) sweep.Test((ulong)j,BodyAt(watch[j]),Boarding.KneeDrop*watch[j].Crouch(sea.Time));
                if(!sweep.Found) continue;
                var contact=sweep.Contact(pose,sea.Time,i);
                reach=sweep.Fraction*range;
                if(thrust)
                {
                    // The other hull can be pitched relative to our own.
                    var feet=Local(pose,sea.ToWorld(eye-Vector3.up*(DeckSession.EyeHeight-lowered)));
                    var offset=BodyAt(watch[(int)contact.Sailor])-feet;
                    gap=new Vector2(offset.x,offset.z).magnitude;
                }
                strike=contact;
                hit=new FirearmContact(PistolSurface.Character,sea.ToDeck(contact.Point),Quaternion.Inverse(sea.Rotation)*contact.Normal);
            }
            return hit;
        }

        FirearmContact StrikeAlong(
            Vector3 eye,Vector3 aim,Ocean.Frame sea,GunBattery battery,Item weapon,bool thrust,float range,float across=0,
            Stroke stroke=Stroke.Jab,bool stock=false,float lowered=0,bool openAir=false)
        {
            var hit=FindContact(eye,aim,sea,battery,thrust,range,out var strike,out float gap,lowered,openAir);
            if(!thrust && hit.Ship>=0 && hit.Surface is PistolSurface.Wood or PistolSurface.Cloth or PistolSurface.Metal)
                AlarmTrader(hit.Ship,sea.Time);
            if(hit.Surface!=PistolSurface.Character) return hit;
            var target=strike.Index<0 ? Practice : Watch[strike.Index];
            ref var sailor=ref target[(int)strike.Sailor];
            // Commit at wind-up. Stepping clear can spoil a blow, never turn
            // the short strike into a lethal stab (or the reverse).
            if(thrust && Stack.IsMusket(weapon))
            {
                if(stock ? gap>StockReach : gap<InsidePoint-.1f)
                    return new FirearmContact(PistolSurface.Air,hit.Point,default);
                if(stock)
                {
                    AlarmTrader(strike.Index,sea.Time);
                    sailor.Health.ButtStrike(DeckSession.Blocking(sailor.Action),sailor.Facing,strike.Travel);
                    return hit;
                }
            }
            AlarmTrader(strike.Index,sea.Time);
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

        // Shared cover query for one flight segment, a melee attack or an AI sight line.
        internal FirearmContact TraceFirearm(
            Vector3 eye, Vector3 aim, Ocean.Frame sea, GunBattery battery, float range=100,bool stores=true,bool openAir=false)
        {
            float reach=range;
            int ship=-1,barrelIndex=-1;
            uint store=0;
            var kind=PistolSurface.Air;
            var normal=Vector3.zero;
            var world=sea.ToWorld(eye);
            var direction=sea.Rotation*aim;
            if(JackalHull.HullCover(eye,aim,out var own,reach))
            {
                kind=own.collider.gameObject.layer==JackalTarget.Cloth ? PistolSurface.Cloth : PistolSurface.Wood;
                reach=own.distance;
                normal=own.normal;
            }
            if(stores)
            {
                var cover=JackalHull.Cover.Trace(JackalHull.Stores,JackalHull.BrokenStores,eye,aim,ref reach,out var face,out store);
                if(cover!=PistolSurface.Air) { kind=cover; normal=face; }
            }
            // The four moving barrels aren't part of the stationary hull colliders.
            for(int i=0;i<battery.Guns.Length;i++)
            {
                if(!battery.Installed(i)) continue;
                var gun=battery.Guns[i];
                var bore=battery.Axis(i,gun.Traverse,gun.Elevation);
                var reverse=Quaternion.Inverse(bore);
                float length=battery.Length(i);
                var barrel=new Bounds(Vector3.forward*(length*.5f-.22f),new Vector3(.36f,.36f,length+.44f));
                var ray=new Ray(reverse*(eye-battery.Centre(i)),reverse*aim);
                if(!barrel.IntersectRay(ray,out float distance) || distance>=reach) continue;
                reach=distance;
                kind=PistolSurface.Metal;
                barrelIndex=i;
                store=0;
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
                var line=Quaternion.Inverse(pose.rotation)*direction;
                if(stores)
                {
                    var cover=JackalHull.Cover.Trace(Shipwright.StorePlan.Navy(brig.Code),brig.BrokenStores,
                        local,line,ref reach,out var face,out var bit);
                    if(cover!=PistolSurface.Air)
                    {
                        ship=i;
                        store=bit;
                        barrelIndex=-1;
                        kind=cover;
                        normal=Quaternion.Inverse(sea.Rotation)*(pose.rotation*face);
                    }
                }
                if(!ShipTrace(i,local,line,reach,0,out var hit)) continue;
                ship=i;
                store=0;
                barrelIndex=-1;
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
            if((openAir || eye.y>0) && Height(0)>0)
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
            return new FirearmContact(kind,eye+aim*reach,normal,ship,barrelIndex,store);
        }
    }
}
