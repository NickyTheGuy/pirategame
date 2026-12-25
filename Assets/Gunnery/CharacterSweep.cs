using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame.Gunnery
{
    // Cast the centre of the ball against upright capsules expanded by the shot
    // radius. This also handles a sailor stepping into a ball between ticks.
    internal struct CharacterSweep
    {
        readonly float shotRadius;
        const float Low = CharacterBody.Radius, High = CharacterBody.Height - Low;
        readonly Vector3 origin, axis;
        readonly float length;
        float nearest;
        ulong sailor;
        Vector3 normal;
        internal bool Found { get; private set; }
        internal float Fraction => nearest / length;

        internal CharacterSweep(Vector3 start, Vector3 travel, float obstruction, float radius = PatrolRange.Radius) : this()
        {
            shotRadius = radius;
            origin = start;
            length = travel.magnitude;
            axis = travel / length;
            nearest = obstruction;
        }

        // First intersection of |offset + velocity*t| = Radius, in metres.
        float Entry(Vector3 offset, Vector3 velocity)
        {
            float radius = CharacterBody.Radius + shotRadius;
            float c = offset.sqrMagnitude - radius*radius;
            if (c <= 0) return 0;
            float b = Vector3.Dot(offset,velocity), a = velocity.sqrMagnitude;
            float discriminant = b*b - a*c;
            if (b >= 0 || discriminant < 0) return float.PositiveInfinity;
            return c / (-b + Mathf.Sqrt(discriminant));
        }

        internal void Test(ulong id, Vector3 feet,float lowered=0)
        {
            var p = origin - feet;
            float t = Entry(new Vector3(p.x,0,p.z),new Vector3(axis.x,0,axis.z));
            if (t > length || t >= nearest) return;
            float y = p.y + axis.y*t;
            float top=High-lowered;
            if (y < Low || y > top)
                t = Entry(p - Vector3.up * (y < Low ? Low : top),axis);
            if (t > length || t >= nearest) return;
            var centre = p + axis*t;
            centre.y -= Mathf.Clamp(centre.y,Low,top);
            normal = centre.sqrMagnitude > 0 ? centre.normalized : -axis;
            nearest = t;
            sailor = id;
            Found = true;
        }

        internal PatrolRange.Contact Contact(Pose pose, float time, int ship = -1)
        {
            var point = origin + axis*nearest - normal*shotRadius;
            return new PatrolRange.Contact {
                Kind = GunCycle.Impact.Character, Index = ship, Sailor = sailor, Travel = axis,
                Time = time, Point = pose.position + pose.rotation*point, Normal = pose.rotation*normal,
                Mark = new PatrolBrig.Mark { Point = point, Normal = normal }
            };
        }
    }
}
