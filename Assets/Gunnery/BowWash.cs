using UnityEngine;

namespace PirateGame.Gunnery
{
    public sealed partial class GunEffects
    {
        // Both sides sweep the same 34-sample profile. The patrols
        // take every second station. Only the water height changes.
        const int Stations=34;
        static readonly (float open,float arch,float root)[] shoulder=ShoulderCurve();
        static (float,float,float)[] ShoulderCurve()
        {
            var points=new (float,float,float)[Stations+1];
            for(int i=0;i<=Stations;i++)
            {
                float u=i/(float)Stations;
                points[i]=(Mathf.SmoothStep(0,1,u*16),
                    (.21f+.79f*Mathf.SmoothStep(0,1,u*10))*Mathf.Pow(1-u,1.65f),Mathf.Sqrt(u));
            }
            return points;
        }
        static readonly float[] bend={0,Mathf.Sin(.2f*Mathf.PI),Mathf.Sin(.4f*Mathf.PI),
            Mathf.Sin(.6f*Mathf.PI),Mathf.Sin(.8f*Mathf.PI),Mathf.Sin(Mathf.PI)};

        // Port and starboard are written into the same mesh in one draw.
        // Find the raked stem and the resting half-beams once, then sample
        // the wave and the exposed planking independently on each side.
        static readonly (float z,float width,float along)[] sectionsAtBow=new (float,float,float)[Stations+1];
        Vector3 BowProfile(Pose pose,HullWaterline hull,float time,FleetWater.Profile profile)
        {
            float stem=profile.Stem(hull,hull.Level);
            var tip=pose.position+pose.rotation*new Vector3(0,hull.Level,stem);
            float head=Ocean.Level+Ocean.Rise(tip,time)-tip.y;
            stem=profile.Stem(hull,hull.Level+head);
            int count=hull.PlayerDeck ? Stations : Stations/2;
            for(int i=0;i<=count;i++)
            {
                float u=i/(float)count;
                float z=Mathf.Lerp(stem,hull.Middle-.095f*hull.Length,u);
                sectionsAtBow[i]=(z,profile.Width(z,hull.Level),u*hull.Length*.59f-distanceRun*.72f);
            }
            return pose.position+pose.rotation*new Vector3(0,hull.Level,stem)-(pose.rotation*Vector3.back)*.35f;
        }

        static readonly Vector3[] bowPoints = new Vector3[Stations+1];
        static readonly float[] bowHeights = new float[Stations+1];
        static readonly (Vector3 toe,float surface,float wet,float ripple)[] lip = new (Vector3,float,float,float)[Stations+1];

        // Sweep a lip from the stem down each shoulder. Both edges track the
        // travelling surface. Each section dies when the hull clears the water.
        void Cut(Pose pose, HullWaterline hull, int sign, Ocean.Frame sea, float speed, float entry,
            FleetWater.Profile profile, Vector3 join)
        {
            int stride=hull.PlayerDeck ? 1 : 2;
            int sections=Stations/stride;
            const int across=6;
            var inverse=Quaternion.Inverse(sea.Rotation);
            float drive = Mathf.Clamp01(speed / 8);
            float power = drive * (.76f + .63f*entry);
            seed = sign*237;
            var outward = pose.rotation * Vector3.right * sign;
            var aft = pose.rotation * Vector3.back;
            int first = vertices.Count;
            // The inner row gives the waterline at the hull. Its height
            // determines how far the outer row is pushed out to sea.
            for (int i = 0; i <= sections; ++i)
            {
                var (z,width,_) = sectionsAtBow[i];
                bowPoints[i] = pose.position + pose.rotation * new Vector3(sign*width,hull.Level,z);
            }
            Ocean.Measure(bowPoints,bowHeights,sections+1,sea.Time);
            for (int i = 0; i <= sections; ++i)
            {
                float u = i / (float)sections;
                var (z,width,along) = sectionsAtBow[i];
                var toe = bowPoints[i];
                float surface = Ocean.Level + bowHeights[i];
                float gap = surface - toe.y;
                float wet = Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.78f,.22f,gap));
                float shell=profile.Width(z,hull.Level+gap);
                toe += outward*(shell-width+.08f);
                wet *= Mathf.Clamp01(shell*9);
                // Join the lips just in front of the stem, then build up
                // to the shoulder crest over the first metre of the hull.
                var (opened,_,rootU)=shoulder[i*stride];
                toe = Vector3.Lerp(join, toe, opened);
                float ripple = Mathf.PerlinNoise(along*1.39f,sign*3.7f+sea.Time*.61f);
                var edge = toe + outward * (.53f + power*(1.33f+.95f*u)*(.6f+.77f*ripple))*(.19f+.81f*opened)
                    + aft * (rootU*drive*1.95f);
                toe.y = surface - .04f + .08f*(1-opened)*wet;
                edge += aft*.27f*(1-opened);
                toe -= outward*.12f;
                lip[i] = (toe,surface,wet,ripple);
                bowPoints[i] = edge;
            }
            Ocean.Measure(bowPoints,bowHeights,sections+1,sea.Time);
            // A submerged leading row rolls the lip into the surface. It
            // follows the same crest as the first visible section.
            for (int i = -1; i <= sections; ++i)
            {
                int station = Mathf.Max(0,i);
                var (toe,surface,wet,ripple) = lip[station];
                float arch = shoulder[station*stride].arch;
                float along = sectionsAtBow[station].along;
                var edge = bowPoints[station];
                edge.y = Ocean.Level + bowHeights[station] - .12f;
                float lift = (.066f+power*(.63f+.61f*ripple))*wet*arch;

                for (int j = 0; j < across; ++j)
                {
                    float v = j / (across - 1f);
                    var p = Vector3.Lerp(toe,edge,v);
                    // Curl away from the planking and release above the
                    // displaced sea. The descending edge blends back into it.
                    p += outward*lift*.21f*bend[j];
                    p.y += lift * (1-v)*(2.97f*v+.43f);
                    p.y += .055f * wet * Mathf.Sin(5.7f*along+6*v);
                    if (i < 0)
                    {
                        p -= aft*((.18f+.25f*ripple)*(1-v));
                        p.y = surface - .055f;
                    }
                    int n = vertices.Count;
                    vertices.Add(inverse*(p-sea.Origin));
                    uv.Add(new Vector3(along, v, Brine+5));
                    float alpha = i < 0 ? 0 : Mathf.Clamp01((.38f+drive*1.85f)*arch)*wet;
                    colors.Add(new Color(.042f,.47f,.52f,alpha));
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
                    ThrowSpray(sea,inverse,sea.ToWorld(vertices[root+1]),outward,aft,
                        Mathf.Min(.94f,lift)*drive,speed,i);
            }
        }

        // Short arcs leave the lip along the running waterline. Fade both
        // ends of each cycle as drops leave and rejoin the spray.
        void ThrowSpray(Ocean.Frame sea, Quaternion inverse, Vector3 basePoint, Vector3 outward, Vector3 aft,
            float lift, float speed, int section)
        {
            var foam = new Color(.82f,.96f,.99f);
            for (int j=0; j<11; ++j)
            {
                int key = section*11+j;
                float duration = .24f+.46f*Rand(key+300);
                float phase = Mathf.Repeat(sea.Time/duration+Rand(key),1);
                float t = phase*duration;
                var p = basePoint + outward*(.18f+t*(.72f+2.6f*Rand(key+639)))
                    + aft*(t*speed*.49f);
                p.y += -.10f + 4.905f*t*(duration-t);
                float fade = Mathf.Clamp01(lift*2.6f) * phase*(1-phase)*4;
                if (j < 3)
                    Puff(inverse*(p-sea.Origin),.073f+.093f*Rand(key+1279),foam,fade*.41f);
                else
                {
                    var tangent = outward*1.85f + aft*(speed*.49f) + Vector3.up*(4.905f*(duration-2*t));
                    Streak(inverse*(p-sea.Origin),inverse*tangent*.018f,
                        .005f+.014f*Rand(key+1279),foam,fade*.96f);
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
