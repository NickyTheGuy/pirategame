using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        readonly System.Random rifleRandom=HasFlag("-fleetBoard") ? new(FleetBoardSeed) : new();

        // Simulate after player movement, only on the server or in solo play.
        void StepRifles(Ocean.Frame sea,float dt)
        {
            for(int ship=1;ship<PatrolBrig.Count;ship+=2)
            {
                ref var brig=ref Range.Brigs[ship];
                var line=Range.Lines[ship];
                bool engaged=Range.Engaged && crew.Count>0 && brig.Afloat(sea.Time) && !brig.Boarded;
                if(!engaged || (sailing.Ship.Position-brig.Position).sqrMagnitude>
                    RifleLine.RangeMetres*RifleLine.RangeMetres ||
                    !Range.ClearShot(sailing.Ship.Position,ship,sea.Time))
                {
                    line.StandDown(!engaged);
                    continue;
                }

                var pose=brig.At(sea.Time);
                var origin=sea.ToDeck(pose.position);
                var rotation=Quaternion.Inverse(sea.Rotation)*pose.rotation;
                var watch=Range.Watch[ship];
                for(int i=line.First;i<watch.Length;i++)
                {
                    ref var hand=ref watch[i];
                    ref var sight=ref line.Sights[i];
                    if(hand.Health.Disabled || hand.Action!=TaskAtSea.Aim ||
                        (hand.FiredAt>0 && sea.Time-hand.FiredAt<MusketReload) ||
                        !TakeAim(sea,rotation,origin,line.Side,ref hand,ref sight,dt))
                    {
                        sight=default;
                        continue;
                    }
                    // Let each man settle his own sights after reloading. Never
                    // demand a second quorum when a pass changes sides.
                    float settle=line.Opened ? RifleLine.Reacquire+(i*5%7)*.23f : RifleLine.OpeningAim;
                    sight.Ready=sight.Held+.0001f>=settle;
                }

                // Commit every clear barrel together, even if the first hit is lethal.
                if(!line.Order(watch,brig.Plan!=null)) continue;
                for(int i=line.First;i<watch.Length;i++)
                {
                    ref var sight=ref line.Sights[i];
                    if(!sight.Ready) continue;
                    watch[i].FiredAt=sea.Time;
                    RifleShot(sea,sight.Eye,sight.Aim);
                    sight=default;
                }
            }
        }

        bool TakeAim(Ocean.Frame sea,Quaternion rotation,Vector3 origin,int side,
            ref PatrolRange.Watchman hand,ref RifleLine.Sight sight,float dt)
        {
            var eye=origin+rotation*(hand.Feet+Vector3.up*1.43f);
            float best=float.PositiveInfinity;
            ulong target=0;
            Vector3 aim=default;
            foreach(var entry in crew)
            {
                var player=entry.Value;
                if(player.Health.Dead || player.Pose.Feet.y<0) continue;
                var offset=player.Pose.Feet+Vector3.up*(1.28f-player.Pose.Lowered)-eye;
                float distance=offset.magnitude;
                bool tracking=sight.Held>0 && sight.Target==entry.Key;
                if(distance>=best && !tracking) continue;
                var direction=offset/distance;
                if(Vector3.Dot(rotation*Vector3.right,direction)*side<.34f) continue;
                if(!FirstInSight(sea,eye,direction,distance,out var id) || id!=entry.Key) continue;
                // Keep tracking a clear target through the roll.
                target=id;
                best=distance;
                aim=direction;
                if(tracking) break;
            }
            if(aim==Vector3.zero) return false;
            var local=Quaternion.Inverse(rotation)*aim;
            hand.Facing=(short)Mathf.RoundToInt(Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg);
            hand.Elevation=(sbyte)Mathf.RoundToInt(Mathf.Asin(local.y)*Mathf.Rad2Deg);
            sight.Held=(target==sight.Target ? sight.Held : 0)+dt;
            sight.Target=target;
            sight.Eye=eye;
            sight.Aim=aim;
            return true;
        }

        bool FirstInSight(Ocean.Frame sea,Vector3 eye,Vector3 aim,float distance,out ulong id)
        {
            id=FirstPirate(sea,eye,aim,distance);
            return id!=0 && crew.ContainsKey(id);
        }

        ulong FirstPirate(Ocean.Frame sea,Vector3 eye,Vector3 aim,float distance,bool fired=false)
        {
            var stop=Range.TraceFirearm(eye,aim,sea,Battery,distance);
            var shot=new CharacterSweep(eye,aim*distance,(stop.Point-eye).magnitude,.006f);
            CheckCrew(ref shot);
            var victim=shot.Found ? shot.Contact(UnityEngine.Pose.identity,sea.Time).Sailor : 0;
            if(fired)
            {
                var end=eye+aim*(distance*shot.Fraction);
                PassBy(eye,end,victim);
                Watch.Hear(eye,end,CrewReaction.Sound.SmallArm);
            }
            return victim;
        }

        void RifleShot(Ocean.Frame sea,Vector3 eye,Vector3 aim)
        {
            RifleStrike(sea,eye,Scatter(aim));
        }

        Vector3 Scatter(Vector3 aim)
        {
            // Sample a disc independently of the cannon RNG. Resolve the actual
            // ray against the same solid cover, hires and players as the sight.
            float angle=(float)rifleRandom.NextDouble()*2*Mathf.PI;
            float radius=Mathf.Sqrt((float)rifleRandom.NextDouble())*Mathf.Tan(RifleLine.SpreadDegrees*Mathf.Deg2Rad);
            return Quaternion.LookRotation(aim)*new Vector3(radius*Mathf.Cos(angle),radius*Mathf.Sin(angle),1).normalized;
        }

        void RifleStrike(Ocean.Frame sea,Vector3 eye,Vector3 travel)
        {
            var id=FirstPirate(sea,eye,travel,45,true);
            if(id==0 || !crew.TryGetValue(id,out var player)) return;
            if(player.Pose.Feet.y<0) return;
            player.Health.Damage(RifleLine.Damage,travel);
            if(player.Health.Dead) ReleaseSailor(id,player);
        }
    }
}
