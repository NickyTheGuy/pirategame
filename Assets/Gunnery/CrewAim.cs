using UnityEngine;

namespace PirateGame.Gunnery
{
    // Solve in sea space. The gun still has to traverse, reload and fire a normal dispersed shot.
    internal static class CrewAim
    {
        internal static bool Try(GunBattery battery, PatrolRange range, Ocean.Frame frame,
            int gun, out Vector2 angles, GunCycle forecast = null)
        {
            angles = default;
            var pivot = GunBattery.Pivot(gun);
            var origin = frame.ToWorld(pivot);
            float best = float.MaxValue;
            for(int i=0;i<range.Brigs.Length;i++)
            {
                ref var brig = ref range.Brigs[i];
                var delta = brig.Centre(frame.Time)-origin;
                float distance = delta.magnitude;
                if (distance > 80 || distance >= best || !brig.Afloat(frame.Time)) continue;
                var local = Quaternion.Inverse(frame.Rotation)*delta;
                if(local.x*GunBattery.Side(gun)<=0 || Mathf.Abs(local.z)>distance*.72f) continue;
                float time = distance/GunCycle.Speed;
                var velocity = frame.AtMuzzle(pivot);
                Vector3 aim = default;
                var near = Quaternion.Euler(0,-brig.Heading,0) * (-delta.normalized*2.65f);
                near.y = -.28f;
                // Iterate the inverse of GunCycle's drag and gravity trajectory.
                for (int j=0;j<6;j++)
                {
                    var future = brig.At(frame.Time+time);
                    aim = future.position + future.rotation*near - origin +
                        Vector3.up*GunCycle.Drop(time) - velocity*GunCycle.Travel(time);
                    time = GunCycle.Duration(Mathf.Max(.1f,aim.magnitude-battery.Length(gun)),GunCycle.Speed);
                    if (!(time<4)) break;
                    velocity = frame.AtMuzzle(pivot+Quaternion.Inverse(frame.Rotation)*aim.normalized*battery.Length(gun));
                }
                if (!(time<4) || !brig.Afloat(frame.Time+time)) continue;
                var dir = Quaternion.Inverse(frame.Rotation)*aim.normalized;
                float yaw = Mathf.Atan2(-dir.z,dir.x)*Mathf.Rad2Deg;
                yaw = Mathf.DeltaAngle(GunBattery.Side(gun)<0 ? 180 : 0,yaw);
                float pitch = Mathf.Asin(Mathf.Clamp(dir.y,-1,1))*Mathf.Rad2Deg;
                if (Mathf.Abs(yaw)>27 || pitch< -1 || pitch>GunCycle.MaxElevation) continue;
                pitch=Mathf.Max(0,pitch);
                if (forecast!=null)
                {
                    forecast.Remaining=0;
                    if (!battery.Launch(forecast,gun,yaw,pitch,frame,Vector2.zero)) continue;
                    if (forecast.Step(8,range)!=GunCycle.Impact.Wood || forecast.Contact.Index!=i) continue;
                }
                best=distance;
                angles=new Vector2(yaw,pitch);
            }
            return best<float.MaxValue;
        }
    }
}
