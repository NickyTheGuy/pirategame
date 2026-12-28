using UnityEngine;

namespace PirateGame.Gunnery
{
    public sealed partial class GunEffects
    {
        // Sweep a lip from the stem down each shoulder. Both edges track the
        // travelling surface. Each section dies when the hull clears the water.
        void Cut(Pose pose, HullWaterline hull, int sign, Ocean.Frame sea, float speed, float entry)
        {
            int sections = hull.PlayerDeck ? 34 : 17;
            const int across = 6;
            float drive = Mathf.Clamp01(speed / 8);
            float power = drive * (.89f + .84f*entry);
            seed = sign*237;
            var outward = pose.rotation * Vector3.right * sign;
            var aft = pose.rotation * Vector3.back;
            // The stem rakes aft below the deck. Find its intersection
            // with this wave instead of assuming the resting draft.
            float stem = hull.Middle + hull.Length*.5f;
            if (hull.PlayerDeck && hull.Fitted == null)
            {
                float y = hull.Level;
                for (int k=0; k<3; ++k)
                {
                    stem = Shipwright.HoldWater.StationAt(DeckLayout.Bow,y,out _);
                    var tip = pose.position + pose.rotation * new Vector3(0,y,stem);
                    y = Mathf.Clamp(y + Ocean.Level + Ocean.Rise(tip,sea.Time) - tip.y, -2.32f, 0);
                }
            }
            int first = vertices.Count;
            // A submerged leading row rolls the lip into the surface rather
            // than leaving a vertical face at the first visible section.
            for (int i = -1; i <= sections; ++i)
            {
                float u = Mathf.Max(0,i) / (float)sections;
                float z = Mathf.Lerp(stem,hull.Middle-.095f*hull.Length,u);
                float width = hull.PlayerDeck ? hull.Rail(z) :
                    hull.Beam*(.055f+.45f*Mathf.SmoothStep(0,1,Mathf.Sqrt(u)));
                var toe = pose.position + pose.rotation * new Vector3(sign*width,hull.Level,z);
                float surface = Ocean.Level + Ocean.Rise(toe,sea.Time);
                float gap = surface - toe.y;
                float wet = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.78f,.22f,gap));
                if (hull.PlayerDeck && hull.Fitted == null)
                {
                    float y = Mathf.Clamp(hull.Level+gap, -2.1f, 0);
                    float shell = Mathf.Max(.05f, Shipwright.HoldWater.Inside(z,y)+.105f);
                    toe += outward*(shell-width);
                }
                // Join the lips just in front of the stem, then build up
                // to the shoulder crest over the first metre of the hull.
                float opened = Mathf.SmoothStep(0,1,u*16);
                toe = Vector3.Lerp(pose.position + pose.rotation*new Vector3(0,hull.Level,stem)
                    - aft*.35f, toe, opened);
                float arch = (.21f+.79f*Mathf.SmoothStep(0,1,u*10))*Mathf.Pow(1-u,1.65f);
                float along = u*hull.Length*.59f-distanceRun*.72f;
                float ripple = Mathf.PerlinNoise(along*1.39f,sign*3.7f+sea.Time*.61f);
                var edge = toe + outward * (.53f + power*(1.33f+.95f*u)*(.6f+.77f*ripple))*(.19f+.81f*opened)
                    + aft * (Mathf.Sqrt(u)*drive*1.95f);
                toe.y = surface - .04f + .08f*(1-opened)*wet;
                edge += aft*.27f*(1-opened);
                toe -= outward*.12f;
                edge.y = Ocean.Level + Ocean.Rise(edge,sea.Time) - .12f;
                float lift = (.083f+power*(.75f+.53f*ripple))*wet*arch;

                for (int j = 0; j < across; ++j)
                {
                    float v = j / (across - 1f);
                    var p = Vector3.Lerp(toe,edge,v);
                    p.y += lift * (1-v)*(2.5f*v+.72f);
                    p.y += .055f * wet * Mathf.Sin(5.7f*along+6*v);
                    if (i < 0)
                    {
                        p -= aft*((.18f+.25f*ripple)*(1-v));
                        p.y = surface - .055f;
                    }
                    int n = vertices.Count;
                    vertices.Add(sea.ToDeck(p));
                    uv.Add(new Vector3(along, v, 5));
                    float alpha = i < 0 ? 0 : Mathf.Clamp01((.38f+drive*1.85f)*arch)*wet;
                    colors.Add(new Color(.19f,.68f,.72f,alpha));
                    if (j == 0 || i < 0) continue;
                    indices.Add(n-across-1); indices.Add(n-across); indices.Add(n);
                    indices.Add(n-across-1); indices.Add(n); indices.Add(n-1);
                }
            }
            if (drive <= .12f) return;
            for (int i=1; i<sections; ++i)
            {
                int root = first+(i+1)*across;
                float lift = vertices[root+1].y - vertices[root+across-1].y;
                if (lift > .18f && colors[root].a > .3f)
                    ThrowSpray(sea,sea.ToWorld(vertices[root+1]),outward,aft,
                        Mathf.Min(.94f,lift)*drive,speed,i);
            }
        }

        // Short arcs leave the lip along the running waterline. Fade both
        // ends of each cycle as drops leave and rejoin the spray.
        void ThrowSpray(Ocean.Frame sea, Vector3 basePoint, Vector3 outward, Vector3 aft,
            float lift, float speed, int section)
        {
            var foam = new Color(.84f,1,1);
            for (int j=0; j<7; ++j)
            {
                int key = section*7+j;
                float duration = .20f+.38f*Rand(key+300);
                float phase = Mathf.Repeat(sea.Time/duration+Rand(key),1);
                float t = phase*duration;
                var p = basePoint + outward*(.18f+t*(.72f+2.6f*Rand(key+639)))
                    + aft*(t*speed*.49f);
                p.y += -.10f + 4.905f*t*(duration-t);
                float fade = Mathf.Clamp01(lift*2.6f) * phase*(1-phase)*4;
                if (j < 2)
                    Puff(sea.ToDeck(p),.055f+.087f*Rand(key+1279),foam,fade*.53f);
                else
                {
                    var tangent = outward*1.85f + aft*(speed*.49f) + Vector3.up*(4.905f*(duration-2*t));
                    Streak(sea.ToDeck(p), Quaternion.Inverse(sea.Rotation)*tangent*.018f,
                        .009f+.023f*Rand(key+1279),foam,fade*.94f);
                }
            }
        }

        // A bounded set of independent port and starboard impacts. Only
        // overtopping water uses deck coordinates. It cannot flood the hold.
        struct Wash
        {
            internal int Sign, Seed;
            internal float Start, Energy;
        }
        Wash[] washes;
        int washCount;

        void OverRail(int sign, float time, float energy)
        {
            washes ??= new Wash[8];
            if (washCount == washes.Length) return;
            washes[washCount++] = new Wash { Start = time, Sign = sign, Energy = energy,
                Seed = sign*137 + Mathf.FloorToInt(time*73) };
        }

        void DeckSpray(HullWaterline hull, float time)
        {
            var foam = new Color(.86f,1,.99f);
            var water = new Color(.092f,.55f,.63f);
            for (int j = washCount-1; j >= 0; --j)
            {
                var wave = washes[j];
                float age = time - wave.Start;
                if (age > 3.12f || age < 0)
                {
                    washes[j] = washes[--washCount];
                    continue;
                }
                seed = wave.Seed;
                float power = wave.Energy;
                int sign = wave.Sign;
                float target = hull.Entrance - Mathf.Min(2.35f, hull.Length*.107f);
                float deck = hull.Foredeck + .025f;
                float reach = Mathf.Min(1, hull.Rail(target+.8f)*.65f);
                for (int i=0; i<116; ++i)
                {
                    float t = age - (.18f+.18f*power)*Rand(i+170);
                    if (t <= 0) continue;
                    float z = hull.Entrance + 1.58f * (Rand(i+533)-.52f);
                    var from = new Vector3(sign*(hull.Rail(z)+.14f),deck+1.08f+.25f*power,z);
                    float x = reach * (1.89f*Rand(i+391) - .89f*power - .04f);
                    var to = new Vector3(sign*x, deck, target + 1.43f*(Rand(i+731)-.5f));
                    // Solve the vertical velocity to hit the boards at the
                    // chosen time. Continue the same drop as a splash crown.
                    float flight = .57f + (.24f+.54f*power)*Rand(i+820);
                    var velocity = (to-from)/flight + Vector3.up*(4.905f*flight);
                    if (t < flight)
                    {
                        var p = from + t*velocity + Vector3.down*(4.905f*t*t);
                        var tangent = velocity + Vector3.down*(9.81f*t);
                        float opacity = (.46f+.52f*power)*Mathf.Clamp01(t*19);
                        if (i < 20)
                            Streak(p,tangent*(.026f+.045f*Rand(i+66)),.072f+.097f*power,water,opacity*.74f,7);
                        else if (i < 35)
                            Puff(p,.085f+.18f*t,foam,.40f*opacity);
                        else
                            Streak(p,tangent*.012f,.007f+.016f*Rand(i+37),foam,opacity);
                        continue;
                    }
                    float after = t-flight;
                    if (i < 9 && after < 1.48f)
                    {
                        float size = .1f + Mathf.Sqrt(after)*(.29f+.18f*power);
                        float opacity = Mathf.SmoothStep(.70f,0,after/1.48f);
                        Quad(to,Vector3.right*size,Vector3.forward*size,water,opacity,6);
                    }
                    if (after > .42f) continue;
                    float angle = 6.2832f*Rand(i+68);
                    var splash = new Vector3(Mathf.Sin(angle),.75f+Rand(i+235)*1.28f,Mathf.Cos(angle));
                    var drop = to + after*splash + Vector3.down*(4.905f*after*after);
                    if (drop.y > deck)
                        Streak(drop,(splash+Vector3.down*(9.81f*after))*.033f,.018f,foam,.85f*power);
                }
            }
        }
    }
}
