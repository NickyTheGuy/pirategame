using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Gunnery
{
    public sealed partial class GunEffects
    {
        // Read-only flights. Never draw random numbers, change reload state or apply a strike.
        GunCycle probe;
        Material overlay;
        static readonly Color Ink = new(.015f,.04f,.065f);
        static readonly Color Ivory = new(1,.95f,.75f);

        internal void Trajectory(DeckSession session, Camera camera, int index, GunBattery.State gun)
        {
            var launch = session.AuthorityFrame;
            var display = session.Sea;
            var eye = camera.transform;
            right = eye.right;
            up = eye.up;
            if(!overlay)
            {
                // Only the optional trajectory guide draws through the hull.
                overlay=new Material(powder);
                overlay.SetFloat("_Compare",(float)CompareFunction.Always);
                this.display.sharedMaterial=overlay;
                probe=new GunCycle();
            }
            vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
            float pixel = 2 * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f) / Mathf.Max(540,camera.pixelHeight);
            float Size(Vector3 p) => Mathf.Max(0,Vector3.Dot(p-eye.position,eye.forward))*pixel;
            void Dot(Vector3 p, float radius, Color tint)
            {
                float unit = Size(p);
                Puff(p, (radius+1.35f)*unit, Ink, .86f, 2);
                Puff(p, radius*unit, tint, .98f, 2);
            }
            GunCycle.Impact Trace(Vector2 offset)
            {
                probe.Remaining = 0;
                probe.Flying = false;
                session.Battery.Launch(probe, index, gun.Traverse, gun.Elevation, launch, offset);
                return probe.Step(15, session.Range);
            }
            Color Tint(GunCycle.Impact result) => result switch
            {
                GunCycle.Impact.Canvas => new Color(.9f,.53f,1),
                GunCycle.Impact.Water => new Color(.25f,1,1),
                GunCycle.Impact.Spar => Ivory,
                GunCycle.Impact.Character => new Color(1,.32f,.24f),
                _ => new Color(1,.56f,.09f)
            };
            // Show the future contact on the plank as the gunner sees it NOW, even when
            // it will have risen several metres by impact. Water follows the same convention.
            Vector3 Project(GunCycle.Impact result)
            {
                if (result != GunCycle.Impact.Water && result != GunCycle.Impact.None)
                {
                    var hit = probe.Contact;
                    var pose = session.Range.Brigs[hit.Index].At(display.Time);
                    return display.ToDeck(pose.position + pose.rotation * hit.Mark.Point);
                }
                var p = probe.Position;
                p.y = Ocean.Level + Ocean.Rise(p, display.Time);
                return display.ToDeck(p);
            }
            var center = Trace(Vector2.zero);
            var end = Project(center);
            var correction = end - display.ToDeck(probe.Position);
            // Perspective spacing keeps the far end from becoming a solid stripe.
            float duration = probe.FlightSeconds;
            for (float t = .019f; t < duration*.94f; t = t*1.16f + .009f)
                Dot(display.ToDeck(probe.Sample(t)) + correction * Mathf.SmoothStep(0,1,t/duration), 2.9f, Ivory);

            // The spread can straddle ship and water. Don't bridge across a depth discontinuity.
            const int samples = 20;
            Vector3 first = default, previous = default;
            GunCycle.Impact firstKind = default, last = default;
            for (int j=0; j<=samples; j++)
            {
                float a = j * (Mathf.PI*2/samples);
                var kind = j == samples ? firstKind : Trace(new Vector2(Mathf.Cos(a),Mathf.Sin(a)));
                var point = j == samples ? first : Project(kind);
                if (j == 0) { first = point; firstKind = kind; }
                var gap = point - previous;
                if (j > 0 && last == kind && gap.sqrMagnitude < 16)
                {
                    var mid = (point+previous)*.5f;
                    Streak(mid, gap*.56f, 3.1f*Size(mid), Ink, .8f, 3);
                    Streak(mid, gap*.55f, 1.9f*Size(mid), Tint(kind), .97f, 3);
                }
                else Dot(point, 1.55f, Tint(kind));
                previous = point;
                last = kind;
            }
            Dot(end, 3.4f, Tint(center));
            Upload();
        }
    }
}
