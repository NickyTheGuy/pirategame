using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Gunnery
{
    // One reusable dynamic mesh for smoke, sparks, spray and debris.
    // Cosmetic variation is independent of the shot dispersion RNG.
    public sealed partial class GunEffects : MonoBehaviour
    {
        // The main thread reuses a single set. Independent jobs take their
        // own set for the lifetime of the emitter, without per-frame copies.
        static readonly List<Vector3> sharedPoints=new(2048), sharedUV=new(2048);
        static readonly List<Color> sharedColors=new(2048);
        static readonly List<int> sharedIndices=new(3072);
        List<Vector3> vertices=sharedPoints, uv=sharedUV;
        List<Color> colors=sharedColors;
        List<int> indices=sharedIndices;
        static Material powder;
        static Texture2D boundGrid;
        const int Brine=32;
        int seawater;

        internal static void SprayMask(Texture2D grid,Texture2DArray planks,Vector4 cells)
        {
            if(!powder) return;
            if(boundGrid!=grid)
            {
                powder.SetTexture("_HullGrid",grid);
                powder.SetTexture("_Planking",planks);
                boundGrid=grid;
            }
            powder.SetVector("_HullCells",cells);
        }
        static int users;
        Mesh mesh;
        MeshRenderer display;
        bool drawn;
        Vector3 muzzle, axis, contact, incoming, right, up, normal;
        float fired=-10, struck=-10;
        const float FlashSeconds=.128f;
        internal float PowderLight => Mathf.Clamp01(1-(Time.time-fired)/FlashSeconds);
        GunCycle.Impact impact;
        int seed, impactSeed;
        float skimTime = -1;
        const float PowderLife=4.36f;
        Vector3 shipMotion, powderWind, clothWind;

        // Keep the cloud in sea space as the deck rolls and sails past it.
        internal void CannonShot(Vector3 at,Vector3 bore,Vector3 motion,Ocean.Frame sea,int gun,DeckView view)
        {
            Fire(sea.ToWorld(at),sea.Rotation*bore);
            view.MuzzleWash(muzzle,axis,sea.Time);
            shipMotion=motion;
            seed+=gun*29;
        }

        void Awake()
        {
            mesh=new Mesh { name="Gun effects" };
            mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            if(!powder) powder=new Material(Resources.Load<Shader>("GunEffects"));
            users++;
            display=gameObject.AddComponent<MeshRenderer>();
            display.sharedMaterial=powder;
            display.shadowCastingMode=ShadowCastingMode.Off;
            display.receiveShadows=false;
            display.enabled=false;
        }

        void OnDestroy()
        {
            shoulders?.Dispose();
            if(lightOn) LightSteel(default);
            if(!mesh) return;
            Destroy(mesh);
            if(overlay) Destroy(overlay);
            if(--users==0)
            {
                Destroy(powder);
                powder=null;
                boundGrid=null;
            }
        }

        public void Fire(Vector3 position,Vector3 direction)
        {
            fired=Time.time;
            primed=false;
            calibre=1;
            muzzle=position;
            axis=direction;
            // Capture the breeze in sea space. A helm turn or a new wind
            // setting must not swing an airborne cloud around the muzzle.
            powderWind=SeaWind.Current.Velocity*.10f;
            seed+=173;
        }

        Vector3 PowderDrift(float age)
        {
            // The hot core rises immediately. As it disperses, let the wind
            // take over from the inherited motion of the gun.
            float carried=age-.42f*(1-Mathf.Exp(-age/.42f));
            return powderWind*carried+Vector3.up*(.51f*age);
        }

        public void Impact(Vector3 position,Vector3 velocity,GunCycle.Impact hit,Vector3 surfaceNormal)
        {
            if (hit == GunCycle.Impact.Water)
                GetComponentInParent<DeckView>()?.Splash(position, Mathf.Clamp(velocity.magnitude / GunCycle.Speed, .4f, 1.3f));
            contact=position;
            sparGrain=Vector3.zero;
            if(hit==GunCycle.Impact.Spar)sparWind=SeaWind.Current.Velocity*.19f;
            if(hit==GunCycle.Impact.Canvas)
            {
                sailColour=Ivory;
                clothWind=SeaWind.Current.Velocity*.22f;
            }
            normal=surfaceNormal;
            incoming=velocity;
            struck=Time.time;
            impactSeed=seed;
            impact=hit;
        }

        // A separate emitter keeps the grazing fan alive during the terminal strike.
        internal void Skim(Vector3 point, Vector3 velocity, float time)
        {
            Impact(point, velocity, GunCycle.Impact.Water, Vector3.up);
            skimTime = time;
        }

        internal void Draw(Transform camera, Ocean.Frame sea,bool flying=false,
            Vector3 shot=default,Vector3 velocity=default,bool sighted=false,PowderShade shadow=null)
        {
            float t=Time.time-fired, age=Time.time-struck;
            if (skimTime >= 0)
            {
                age = sea.Time - skimTime;
                if (age < 0) { skimTime = -1; struck = -10; age = 10; }
            }
            if(!flying && t>=PowderLife && age>=2.1f && !drawn) return;
            right=sea.Rotation*camera.right;
            up=sea.Rotation*camera.up;
            vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
            if(age<2.1f)
            {
                int current=seed;
                seed=impactSeed;
                if(skimTime>=0 || impact==GunCycle.Impact.Water) seawater=Brine;
                if (skimTime >= 0) Fan(age, sea.Time);
                else if (impact == GunCycle.Impact.Canvas) Shreds(age);
                else if (impact == GunCycle.Impact.Water) Splash(age, sea.Time);
                else if (impact==GunCycle.Impact.Wood || impact==GunCycle.Impact.Spar)
                    Strike(age,sea.Time,Vector3.Distance(contact,sea.ToWorld(camera.position)));
                seawater=0;
                seed=current;
            }
            if(t<PowderLife) Discharge(t,sea.ToWorld(camera.position),sighted,shadow);
            if(flying)
            {
                // A short, dark shutter streak behind the iron, clipped to the
                // current flight. A stationary ball never leaves a trail.
                var tail=velocity*.008f;
                Streak(shot-tail,tail,.077f,new(.047f,.049f,.068f),.46f,15);
            }
            var inverse=Quaternion.Inverse(sea.Rotation);
            for(int i=0;i<vertices.Count;i++) vertices[i]=inverse*(vertices[i]-sea.Origin);
            Upload();
        }

        void HideMesh()
        {
            if(!drawn) return;
            drawn=false;
            display.enabled=false;
        }

        void Upload()
        {
            if(vertices.Count==0) { HideMesh(); return; }
            if(!drawn) { drawn=true; display.enabled=true; }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0,uv);
            // A pooled cloud can move to a different ship on the next
            // shot. Cull the current vertices, never the emitter at zero.
            mesh.SetTriangles(indices,0,false);
            mesh.RecalculateBounds();
        }

        // A separate instance reuses the translucent spray mesh for bow impacts.
        struct BowSide
        {
            internal float Gap, Rate, Hit, Energy, Overtop;
            internal Vector3 Origin, Outward, Travel;
            internal int Seed;
        }
        BowSide portBow, starboardBow;
        float lastSample = -1, distanceRun;
        Vector3 previousCentre;
        // Signed relative entry speeds in order port bow, starboard bow,
        // port quarter, starboard quarter. A turning stern swings out.
        internal Vector4 Press { get; private set; }
        internal WetPlanks Film { get; private set; }
        Vector2 lastHeading,sternGap,sternRate;
        float yawSpeed;
        int lastHull=-1;
        bool measured;

        void EntrySpeeds(Pose pose,HullWaterline shape,FleetWater.Profile profile,
            float time,float dt,bool reset)
        {
            Vector3 fore=pose.rotation*Vector3.forward;
            var axis=new Vector2(fore.x,fore.z).normalized;
            float z=shape.Middle-.323f*shape.Length;
            float x=profile.Width(z,shape.Level);
            var keel=pose.position+pose.rotation*new Vector3(0,shape.Level,z);
            var side=pose.rotation*Vector3.right*x;
            var a=keel-side;
            var b=keel+side;
            var gaps=new Vector2(Ocean.Level+Ocean.Rise(a,time)-a.y,Ocean.Level+Ocean.Rise(b,time)-b.y);
            if(reset || !measured)
            {
                yawSpeed=0;
                sternRate=default;
            }
            else if(dt>.00001f)
            {
                float blend=1-Mathf.Exp(-11*dt);
                float turn=lastHeading.y*axis.x-lastHeading.x*axis.y;
                yawSpeed=Mathf.Lerp(yawSpeed,Mathf.Clamp(.34f*shape.Length*turn/dt,-4,4),blend);
                sternRate=Vector2.Lerp(sternRate,(gaps-sternGap)/dt,blend);
            }
            measured=true;
            lastHeading=axis;
            sternGap=gaps;
            float Load(float immersion,float rate)
            {
                float wet=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.88f,.12f,immersion));
                return wet*Mathf.Clamp(rate*.38f,-1,1);
            }
            Press=new Vector4(Load(portBow.Gap,portBow.Rate-yawSpeed),
                Load(starboardBow.Gap,starboardBow.Rate+yawSpeed),
                Load(gaps.x,sternRate.x+yawSpeed),Load(gaps.y,sternRate.y-yawSpeed));
        }
        internal Vector2 BowSpray(Transform camera, Ocean.Frame sea, Pose hull, HullWaterline shape, float speed,
            FleetWater.Profile profile,float sinking,SurfaceWaves waves,bool aboard,
            Shipwright.FleetRig rig=null,Color mainsail=default)
        {
            shoulders??=new Shoulders(this);
            shoulders.Finish();
            float dt = sea.Time - lastSample;
            bool reset = lastHull!=profile.Slice || lastSample < 0 || dt < 0 || dt > .25f ||
                (previousCentre - hull.position).sqrMagnitude > 16;
            lastHull=profile.Slice;
            previousCentre = hull.position;
            if (reset) { washCount = 0; distanceRun = 0; }
            else distanceRun += speed*dt;
            lastSample = sea.Time;
            vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
            right = camera.right;
            up = camera.up;
            bool cutting = speed > .25f || (aboard && sinking<=0);
            shoulders.Hull=hull;
            shoulders.Shape=shape;
            shoulders.Sea=sea;
            shoulders.Profile=profile;
            shoulders.Speed=speed;
            shoulders.Cutting=cutting;
            seawater=Brine;
            MastSplash(hull,profile.Slice,sea,waves,reset);
            float port=Shoulder(ref portBow,-1,out shoulders.Port);
            float starboard=Shoulder(ref starboardBow,1,out shoulders.Starboard);
            if(sinking<=0 && (aboard || (hull.position-sea.Origin).sqrMagnitude<142*142))
                EntrySpeeds(hull,shape,profile,sea.Time,dt,reset);
            else { Press=default;measured=false; }
            if(Film!=null || (hull.position-sea.Origin).sqrMagnitude<=115*115)
            {
                Film??=new WetPlanks();
                Film.Sample(hull,shape,profile,Press,sea.Time,speed,(hull.position-sea.Origin).sqrMagnitude,sinking);
            }
            // A sinking hull also writes into the shared height field.
            // Build it here to preserve the order of those impulses.
            if(sinking>0 || plunge!=null)
            {
                shoulders.Draw();
                Foundering(hull,shape,profile,sea,sinking,waves,reset,rig,mainsail);
                FinishBow();
            }
            else if(cutting || sea.Time<portBow.Hit+.97f || sea.Time<starboardBow.Hit+.97f)
            {
                waves.QueueSpray(this);
                shoulders.Start();
            }
            else FinishBow();
            return new Vector2(port,starboard);

            float Shoulder(ref BowSide side, int sign,out float entry)
            {
                var bow = shape.Bow(hull, sign);
                float surface = Ocean.Level + Ocean.Rise(bow, sea.Time);
                float gap = surface - bow.y;
                if (reset) side = new BowSide { Hit = -10, Overtop = -10 };
                else if (dt > .00001f)
                    side.Rate = Mathf.Lerp(side.Rate, (gap - side.Gap) / dt, 1 - Mathf.Exp(-14 * dt));
                side.Gap = gap;
                float wet = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.92f, .34f, gap));
                entry = wet * Mathf.Clamp01((side.Rate - .38f) / 3.6f);
                if (speed > 1.5f)
                {
                    if (aboard && sinking<=0 && side.Rate > 1f && sea.Time - side.Overtop > .91f)
                    {
                        // A portion of the incoming velocity head can reach the rail.
                        float rise = (speed*speed*.36f + side.Rate*side.Rate*.82f) / 19.62f;
                        float over = gap + shape.Level + Mathf.Min(3.2f,rise) - shape.Foredeck - 1.09f;
                        if (over > 0)
                        {
                            side.Overtop = sea.Time;
                            OverRail(sign, sea.Time, Mathf.Clamp01(.22f + .61f*over));
                        }
                    }
                }
                if (speed > 1.5f && entry > .15f && sea.Time - side.Hit > .74f)
                {
                    side.Hit = sea.Time;
                    side.Energy = Mathf.Clamp01((.34f + entry) * speed / 7.6f);
                    side.Origin = new Vector3(bow.x, surface, bow.z);
                    side.Outward = hull.rotation * Vector3.right * sign;
                    side.Travel = hull.rotation * Vector3.forward * speed;
                    side.Seed += sign * 97;
                }
                return wet * .78f + entry;
            }
        }

        void DrawSheet(BowSide side, Ocean.Frame sea)
        {
            seed = side.Seed;
            var foam = new Color(.82f,1,.99f);
            var inverse = Quaternion.Inverse(sea.Rotation);
            float age = sea.Time - side.Hit;
            for (int i = 0; i < 158; ++i)
            {
                float delay = .24f * Rand(i);
                float t = age - delay;
                if (t < 0) continue;
                float energy = (.43f + side.Energy) * (.54f + .46f * Rand(i + 320));
                var velocity = side.Travel * (.36f + .31f * Rand(i + 120))
                    + (side.Outward * (2.8f + 3.6f * Rand(i + 650)) + Vector3.up * (2.35f + 4.25f * Rand(i + 850))) * energy;
                var p = side.Origin + side.Travel * delay + velocity*t + Vector3.down*(4.905f*t*t);
                if (p.y < side.Origin.y - .3f) continue;
                float fade = Mathf.Clamp01(1 - t / .78f) * side.Energy;
                var tangent = inverse * (velocity + Vector3.down * 9.81f * t);
                if (i < 42)
                    Streak(sea.ToDeck(p), tangent*.083f, .17f+t*.24f, foam, .9f*fade, 7);
                else if (i < 61) Puff(sea.ToDeck(p), .12f + t * .24f, foam, .62f * fade);
                else Streak(sea.ToDeck(p), tangent*.016f, .011f+.029f*Rand(i+565), foam, fade);
            }
        }

        float Rand(int i)
        {
            uint n=unchecked((uint)(i+seed)*2654435769u);
            n=unchecked((n^(n>>16))*2246822519u);
            return (n&65535)/65535f;
        }

        void Quad(Vector3 p,Vector3 x,Vector3 y,Color tint,float opacity,float mode)
        {
            if(opacity<=0) return;
            tint.a=Mathf.Min(1,opacity);
            int n=vertices.Count;
            vertices.Add(p-x-y); vertices.Add(p+x-y); vertices.Add(p+x+y); vertices.Add(p-x+y);
            mode+=seawater;
            uv.Add(new(-1,-1,mode)); uv.Add(new(1,-1,mode)); uv.Add(new(1,1,mode)); uv.Add(new(-1,1,mode));
            for(int i=0;i<4;i++) colors.Add(tint);
            indices.Add(n); indices.Add(n+1); indices.Add(n+2);
            indices.Add(n); indices.Add(n+2); indices.Add(n+3);
        }

        void Puff(Vector3 p,float radius,Color color,float alpha,int mode=1)
            => Quad(p,right*radius,up*radius,color,alpha,mode);

        void Streak(Vector3 p,Vector3 vector,float width,Color color,float alpha,int mode=2)
        {
            var side=right*Vector3.Dot(up,vector)-up*Vector3.Dot(right,vector);
            Quad(p,side.normalized*width,vector,color,alpha,mode);
        }

        // Sea-space powder. The leading rolls retain the bore's momentum
        // while the trailing bank is caught by the wind. Keep the gunsight
        // open once the first, dense jet has passed the muzzle.
        void Discharge(float t,Vector3 eye,bool sighted,PowderShade shadow)
        {
            var sight=muzzle-eye;
            float distanceSquared=sight.sqrMagnitude;
            if(distanceSquared>260*260) return;
            bool near=distanceSquared<64*64;
            var side=Vector3.Cross(Vector3.up,axis).normalized;
            var vertical=Vector3.Cross(axis,side);
            var origin=muzzle+shipMotion*(.42f*(1-Mathf.Exp(-t/.42f)));
            float jet=1-Mathf.Exp(-6.8f*t);
            float burn=Mathf.Clamp01(1-t/FlashSeconds);
            float clear=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,.49f,t));
            float aiming=distanceSquared<64 ? Mathf.InverseLerp(.79f,.957f,Vector3.Dot(sight.normalized,axis)) : 0;
            float sightLine=1-.976f*aiming*clear;
            float density=Mathf.Clamp01(t*21)*Mathf.Pow(Mathf.Clamp01(1-t/PowderLife),1.57f);
            if(density>.012f)
                PowderBank(t,eye,origin,side,vertical,jet,burn,clear,density,sightLine,distanceSquared,sighted,shadow);

            if(near && t<.65f) Cinders(t,origin,side,vertical);
            if(near) TouchHole(t,eye,side);
            if(burn<=0) return;
            float weight=.51f+.49f*calibre;
            float swell=weight*(.87f+.57f*Mathf.Sin(burn*Mathf.PI));
            var core=origin+axis*(.47f+t*5.3f);
            var orange=new Color(5.8f,.245f,.011f);
            var white=new Color(7.2f,2.83f,.67f);
            Puff(core,1.62f*swell,orange,.39f*burn,0);
            // Long, ragged tongues along the bore. The hollow centre goes
            // white first, then drops to orange before the smoke closes in.
            for(int i=0;i<(near ? 10 : 5);i++)
            {
                float a=i*2.4f+jet*.71f;
                var plume=axis*(.91f+Rand(i)*1.87f)
                    +(side*Mathf.Cos(a)+vertical*Mathf.Sin(a))*(.23f+.76f*Rand(i+30));
                var tint=Color.Lerp(orange,white,.015f+.16f*Rand(i+15));
                var tail=plume*(.5f+.29f*jet)*weight;
                Streak(origin+tail+axis*(.32f*jet),tail,.246f*swell,tint,burn,14);
            }
            Streak(core+axis*.29f,axis*(.82f*swell),.23f*swell,white,burn,14);
            Puff(core,.47f*swell,white,Mathf.Min(1,1.6f*burn),0);
            Puff(origin,.31f*swell,Hot,burn,0);
        }

        void Cinders(float t,Vector3 origin,Vector3 side,Vector3 vertical)
        {
            float carried=(1-Mathf.Exp(-t*3.2f))*.3125f;
            for(int i=0;i<26;i++)
            {
                float life=.135f+.31f*Rand(120+i);
                bool wad=i<4;
                if(wad)life+=.19f;
                if(t>=life) continue;
                var radial=side*Mathf.Cos(i*2.4f)+vertical*Mathf.Sin(i*2.4f);
                var v=axis*(8+Rand(81+i)*16)+radial*(1.3f+Rand(143+i)*6);
                var p=origin+v*carried+Vector3.down*(4.905f*t*t);
                float fade=1-t/life;
                if(wad)
                {
                    var fold=vertical*Mathf.Cos(16*t+i)+axis*Mathf.Sin(16*t+i);
                    Quad(p,fold*.049f,radial*.067f,Color.Lerp(new(.08f,.052f,.027f),Ivory,Rand(282+i)*.53f),fade,3);
                }
                else
                {
                    var tail=(v*(1-carried*3.2f)+Vector3.down*9.81f*t)*.008f;
                    Streak(p,tail,.01f+.015f*Rand(i+189),Color.Lerp(Amber,Hot,fade),fade);
                    if(i<14) Puff(p,.039f,Amber,fade*.52f,0);
                }
            }
        }

        void Fan(float t, float seconds)
        {
            if (t > 1.15f) return;
            var course = Vector3.ProjectOnPlane(incoming,Vector3.up).normalized;
            var side = Vector3.Cross(Vector3.up,course);
            // The skip cuts a trough in the direction of travel. The two
            // shoulders of spray come up in sequence, then collapse.
            for(int i=0;i<12;i++)
            {
                float age=t-.022f*(i/2);
                if(age<=0 || age>.68f) continue;
                var foot=contact+course*((i/2)*.47f);
                foot.y=Ocean.Level+Ocean.Rise(foot,seconds)-.09f;
                var crest=course*(2.2f*age)+side*((i%2==0?1:-1)*age*(1.5f+Rand(i+67)*1.5f));
                crest.y=age*(4.6f-.19f*(i/2)-4.905f*age+1.6f*Rand(i+45));
                Streak(foot+crest*.5f,crest*.61f,.48f,new(.16f,.72f,.82f),.93f*(1-age/.68f),4);
            }
            for (int i=0; i<104; i++)
            {
                float age = t - .055f*Rand(i);
                if (age <= 0) continue;
                var v = course * (2+Rand(100+i)*7) + side * (Rand(250+i)-.5f)*6
                    + Vector3.up * (1.7f+Rand(400+i)*3.6f);
                var p = contact + v*age + Vector3.down*(4.905f*age*age);
                if (p.y < Ocean.Level + Ocean.Rise(p,seconds)) continue;
                float fade = Mathf.Clamp01(1-age);
                var foam = new Color(.74f,1,1.05f);
                if (i<32) Puff(p,.15f+.13f*age,foam,fade*.72f);
                else Streak(p,(v+Vector3.down*(9.81f*age))*.031f,.028f,foam,fade);
            }
        }

        // The cavity throws out a hollow skirt of water. Its foot expands
        // on the swell, the lip follows a free trajectory, and fingers of
        // foam peel off the rim. The shape is independent of the observer.
        void Crown(float t,Vector3 root,Vector3 drift,Vector3 lift)
        {
            if(t>.89f || t<=0) return;
            const int ribs=24, steps=4;
            float fade=Mathf.Clamp01((.89f-t)*2.24f);
            float radius=.12f+1.14f*Mathf.Sqrt(t);
            float rise=1-Mathf.Exp(-18*t);
            var off=drift*t;
            for(int i=0;i<=ribs;i++)
            {
                int k=i%ribs;
                float a=k*(2*Mathf.PI/ribs);
                var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var basePoint=root+radial*radius+off*.37f-Vector3.up*.23f;
                float speed=4+Rand(k+452)*3.65f;
                var v=lift*speed+radial*(1.78f+Rand(k+520)*1.45f)+drift;
                var tip=contact+v*t-Vector3.up*(4.905f*t*t)+radial*.27f*rise;
                var arch=(Vector3.up*.49f-radial*.61f)*(rise*fade);
                var strength=fade*rise*Mathf.Clamp01((tip.y-basePoint.y)*1.4f);
                for(int j=0;j<=steps;j++)
                {
                    float h=j/(float)steps;
                    int n=vertices.Count;
                    vertices.Add(Vector3.LerpUnclamped(basePoint,tip,h)+arch*(h*(1-h)*4));
                    uv.Add(new(i*.49f,h,Brine+16));
                    colors.Add(new(.044f,.47f,.56f,strength));
                    if(j==0 || i==0) continue;
                    int prev=n-steps-1;
                    indices.Add(prev-1); indices.Add(n-1); indices.Add(n);
                    indices.Add(prev-1); indices.Add(n); indices.Add(prev);
                }
            }
        }

        void Splash(float t, float seconds)
        {
            var water=new Color(.035f,.46f,.64f);
            var foam=new Color(.91f,1.1f,1.16f);
            var surface=Ocean.Normal(contact,seconds-t,out float heave);
            var drift=Vector3.ProjectOnPlane(incoming,Vector3.up)*.041f;
            float speed=-Vector3.Dot(incoming-Vector3.up*heave,surface);
            float strength=Mathf.Lerp(.83f,1.13f,Mathf.InverseLerp(2,15,speed));
            float level=Ocean.Level+Ocean.Rise(contact,seconds);
            var root=new Vector3(contact.x,level+.06f,contact.z);
            // Several unequal tongues of water peel apart as the plume rises.
            // Base follows the swell while the tips fly free of it.
            float rise=1-Mathf.Exp(-14*t);
            float peel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.23f,1.18f,t));
            var liftAxis=Vector3.Lerp(Vector3.up,surface,.42f)*strength;
            Crown(t,root,drift,liftAxis);
            for(int i=0;i<11 && t<1.4f;i++)
            {
                float a=2.4f*i+.7f*Rand(i+41);
                var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                bool crown=i>=4;
                float speedUp=(crown ? 2.7f : 9.4f)+3.2f*Rand(i+180);
                var jet=drift+radial*((crown ? 3.2f : .65f)*(.45f+Rand(i+51)))
                    +liftAxis*speedUp;
                var tip=contact+jet*t-Vector3.up*(5.2f*t*t);
                float height=tip.y-level;
                if(height<.1f) continue;
                float fade=(1-peel)*Mathf.Clamp01(height*2);
                var foot=root+radial*(rise*(crown ? .55f : .17f));
                var stem=tip-foot;
                float width=(crown ? .31f : .62f)*rise*(.69f+Rand(i+73)*.62f);
                var tint=crown ? Color.Lerp(water,foam,.48f) : water;
                Streak(foot+.49f*stem,.56f*stem,width,tint,fade*.94f,4);
                // Break the top into detached wisps before the heavier drops fall.
                for(int j=0;j<2;j++)
                {
                    float scatter=Rand(i*4+j+550);
                    var puff=foot+stem*(.79f+.18f*j)+radial*((scatter-.5f)*rise*(.35f+t));
                    Puff(puff,rise*(.095f+.24f*scatter)+.08f*t,foam,fade*(.51f+.49f*scatter));
                    if(!crown)
                        Puff(puff+drift*t*.09f,.29f*rise+t*.31f,foam,fade*.68f,8+i);
                }
            }
            // Let the foam follow the passing wave.
            for(int ring=0;ring<2;ring++)
            {
                float age=t-.18f*ring;
                if(age<0 || age>=1.55f) continue;
                float radius=.21f+(ring==0 ? 2.85f : 1.64f)*Mathf.Sqrt(age);
                for(int i=0;i<44;i++)
                {
                    if(Rand(i/2+ring*24+710)<.24f) continue;
                    float angle=i*Mathf.PI/22;
                    var radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    var p=contact+Vector3.up*.035f+radial*(radius+.13f*Rand(i));
                    p.y = Ocean.Level + Ocean.Rise(p, seconds) + .045f;
                    Quad(p,Vector3.Cross(radial,Vector3.up)*radius*.13f,radial*(.17f+Rand(i+90)*.24f),
                        foam,(1-age/1.55f)*(.52f+.45f*Rand(i)),1);
                }
            }
            // A spreading veil of drops breaks away and rains back into the swell.
            for(int i=0;i<104;i++)
            {
                float a=i*2.4f;
                bool jet=i<18 || (i>=60 && i%2==0), mist=i>=32;
                float age=t-.12f*Rand(400+i);
                if(age<=0) continue;
                var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                float lift=jet?7.4f+Rand(i)*4.8f:3+Rand(i)*3.8f;
                var v=radial*((jet?.21f:1.7f)+Rand(170+i)*(jet?1.15f:3.2f))+drift+Vector3.up*lift*strength;
                var p=contact+v*age+Vector3.down*(4.905f*age*age);
                if(p.y<Ocean.Level + Ocean.Rise(p, seconds)) continue;
                var tail=v+Vector3.down*(9.81f*age);
                float fade=Mathf.Clamp01((1.91f-age)*2.4f);
                if(mist) Streak(p,tail*.019f,.021f+Rand(i)*.045f,foam,fade);
                else
                {
                    float size=(jet?.123f:.115f)*(.6f+Rand(i+110))*(1-.42f*age);
                    Streak(p-tail*.035f,tail*.045f+Vector3.up*.07f,size,Color.Lerp(water,foam,.42f+Rand(i)*.58f),fade*.71f,1);
                    Puff(p,size*.77f,foam,fade*.88f);
                }
            }
            Puff(root+Vector3.up*.14f,.38f+rise*.54f,foam,.68f*Mathf.Clamp01(1-t/1.6f));
            // The descending water churns the base before the foam disperses.
            if(t>1)
                for(int i=0;i<18;i++)
                {
                    float a=i*2.4f;
                    var spot=root+new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*(.18f+1.52f*Rand(i+420));
                    spot.y=Ocean.Level+Ocean.Rise(spot,seconds)+.08f;
                    Puff(spot,.43f+Rand(i)*.36f,foam,.6f*Mathf.Sin(Mathf.PI*(t-1)/1.1f));
                }
        }

        void Shreds(float t)
        {
            // Light scraps catch the wind as the shot pulls through the cloth.
            float fade = Mathf.Clamp01(1-t/1.9f);
            float carried=1-Mathf.Exp(-4*t);
            var centre=contact+clothWind*(t-.25f*carried)+Vector3.up*(.92f*carried-1.12f*t*t);
            if(fade<=0) return;
            var direction=incoming.normalized;
            var lateral=Vector3.Cross(direction,Mathf.Abs(direction.y)>.97f ? Vector3.forward : Vector3.up).normalized;
            var vertical=Vector3.Cross(lateral,direction);
            for (int i=0; i<26; i++)
            {
                float a=2.4f*i, spin=a+t*(6+Rand(i+101)*11);
                var radial=vertical*Mathf.Cos(a)+lateral*Mathf.Sin(a);
                var edge=Vector3.Cross(direction,radial);
                var along=radial*Mathf.Cos(spin)+direction*Mathf.Sin(spin);
                var curl=Vector3.Cross(edge,along);
                var burst=direction*(Rand(i+71)-.38f)+radial*(.22f+Rand(i));
                var p=centre+burst*carried*1.8f+along*(t*.17f);
                // Flecks of pale warp show through the dye along a fresh tear.
                Color linen=Color.Lerp(sailColour,Ivory,i%9==0 ? .42f : .035f*Rand(i+150));
                float length=.085f+.31f*Rand(i+211), width=.027f+.078f*Rand(i+19);
                for(int j=0;j<4;j++)
                {
                    float h=j*(2f/3)-1;
                    float wave=spin+1.31f*j;
                    var strip=p+along*(length*h)+curl*(length*.28f*Mathf.Sin(wave));
                    var span=edge*width+curl*(width*.79f*Mathf.Cos(wave));
                    var shade=linen*(.72f+.24f*Mathf.Sin(wave));
                    shade.a=fade;
                    int n=vertices.Count;
                    vertices.Add(strip-span); vertices.Add(strip+span);
                    uv.Add(new(-1,h,17)); uv.Add(new(1,h,17));
                    colors.Add(shade); colors.Add(shade);
                    if(j==0) continue;
                    indices.Add(n-2); indices.Add(n-1); indices.Add(n);
                    indices.Add(n); indices.Add(n-1); indices.Add(n+1);
                }
                if(i<6)
                {
                    var end=p+along*length+curl*(length*.28f*Mathf.Sin(spin+3.93f));
                    Fray(end,along,curl,spin,.14f+width*3,.008f,linen,fade);
                }
                if(i<4 && t<.3f) Puff(p,.28f+t,Color.Lerp(linen,Ivory,.51f),.39f*(1-t/.3f),8+i);
            }
        }

        // A ragged heel and a tapered point catch different light as the sliver turns.
        void Chip(Vector3 centre, Vector3 axis, Vector3 edge, float width, Color tint, float alpha, bool pointed=false)
        {
            var side = Vector3.Cross(axis,edge).normalized * width;
            var top = edge * (width*.48f);
            var a = centre - axis - side;
            var b = centre - axis*.72f + side;
            var c = centre + axis + side*(pointed ? .18f : .74f);
            var d = centre + axis*(pointed ? .91f : .64f) - side*(pointed ? .09f : .84f);
            var tip=pointed ? top*.13f : top;
            void Face(Vector3 p, Vector3 q, Vector3 r, Vector3 s, float value)
            {
                int i = vertices.Count;
                vertices.Add(p); vertices.Add(q); vertices.Add(r); vertices.Add(s);
                var color=tint*value;
                color.a=alpha;
                for (int j=0;j<4;j++) colors.Add(color);
                uv.Add(new(-1,-1,18)); uv.Add(new(1,-1,18));
                uv.Add(new(1,1,18)); uv.Add(new(-1,1,18));
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }
            Face(a+top,b+top,c+tip,d+tip,1);
            Face(d-tip,c-tip,b-top,a-top,.72f);
            Face(a-top,b-top,b+top,a+top,1.2f);
            Face(b-top,c-tip,c+tip,b+top,.52f);
            Face(c-tip,d-tip,d+tip,c+tip,1.1f);
            Face(d-tip,a-top,a+top,d+tip,.62f);
        }

        void Splinters(float t,float seconds,Vector3 start,Vector3 grain,Vector3 across,float wet,float distance)
        {
            float power=Mathf.InverseLerp(3,GunCycle.Speed,-Vector3.Dot(incoming,normal));
            var glance=Vector3.ProjectOnPlane(incoming,normal)*.08f;
            float speed=Mathf.Lerp(.64f,1,power);
            // Keep an edge several pixels wide at practice range without
            // making the fragments oversized next to the crew on deck.
            float range=Mathf.InverseLerp(8,52,distance);
            // Fresh pale heartwood and darker outer planking. Large shards turn
            // broadside to the camera as they tumble. Fine fibres lose speed first.
            float drag=(1-Mathf.Exp(-2.9f*t))*.345f;
            for(int i=0;i<54;i++)
            {
                float a=i*2.4f+.34f*Rand(210+i);
                var radial=grain*Mathf.Cos(a)+across*Mathf.Sin(a);
                var v=normal*(1.7f+4.6f*Rand(i+72))+radial*(2.6f+4.9f*Rand(i+131))
                    +Vector3.up*(2.85f+3.35f*Rand(i+47)+wet*.68f)+glance;
                var tint=Color.Lerp(new(.18f,.054f,.016f),new(1.1f,.68f,.27f),Rand(i+265));
                // The upper lip tears along the grain in both directions. Give
                // these larger pieces lift even on a downward-facing strake.
                if(i<10)
                {
                    float along=(i%2==0 ? -1 : 1)*(3.6f+6.4f*Rand(i+131));
                    v=normal*(2+Rand(i+72)*3)+grain*along+glance*.42f;
                    v.y=Mathf.Max(v.y,3.4f+3.6f*Rand(i+47)+wet*.83f);
                    if(i%3!=0) tint=Color.Lerp(tint,new(1.22f,.81f,.42f),.82f);
                }
                if(i<9 && t<.72f)
                {
                    var dust=Color.Lerp(new(.33f,.16f,.058f),new(1.08f,.79f,.5f),Rand(i+506));
                    var centre=start+v*(drag*.61f)+PowderDrift(t)*.53f;
                    Puff(centre,.23f+drag*1.87f+t*.62f,dust,
                        (.61f-.39f*wet)*(1-t/.72f),8+i%6);
                }
                bool fibre=i>=26;
                float life=fibre ? .38f+.26f*Rand(i+361) : .89f+.55f*Rand(i+375);
                if(t>=life) continue;
                float travel=fibre ? 1.66f*drag : Mathf.Lerp(t,drag,.45f);
                var pos=start+v*(travel*speed)+Vector3.down*(4.905f*t*t);
                if(pos.y<Ocean.Level+Ocean.Rise(pos,seconds)) continue;
                float alpha=Mathf.Clamp01((life-t)*5);
                if(fibre)
                {
                    var tail=v*(.025f*(1-1.38f*t))-Vector3.up*(.18f*t);
                    Streak(pos,tail,(.01f+.012f*Rand(i+19))*(1+range),Color.Lerp(tint,Ivory,.19f),alpha,3);
                    continue;
                }
                float spin=a+(i%2==0 ? t : -t)*(7+Rand(i+18)*15);
                var axis=radial*Mathf.Cos(spin)+normal*Mathf.Sin(spin);
                var edge=normal*Mathf.Cos(spin)-radial*Mathf.Sin(spin);
                float length=((i<10 ? .19f : .074f)+.118f*Rand(i+200))*(1+.83f*range);
                Chip(pos,axis*length,edge,(.021f+length*.13f)*(1+.86f*range),tint,alpha,true);
            }
        }

        void Strike(float t,float seconds,float distance)
        {
            if(sparGrain.sqrMagnitude>.5f)
            {
                RakeSpar(t,seconds,distance);
                return;
            }
            bool hull=impact==GunCycle.Impact.Wood;
            if(t>(hull ? 1.45f : .85f)) return;
            var tangent = Vector3.Cross(Mathf.Abs(normal.y) > .95f ? Vector3.right : Vector3.up, normal).normalized;
            var across = Vector3.Cross(normal, tangent);
            var p=contact + normal*.045f;
            float fade=Mathf.Clamp01((.72f-t)*6);
            float seaY=Ocean.Level+Ocean.Rise(contact,seconds-t);
            float wet=impact == GunCycle.Impact.Wood ? Mathf.InverseLerp(.56f,.03f,contact.y-seaY) : 0;
            if(hull) Splinters(t,seconds,p,tangent,across,wet,distance);
            else for(int i=0;i<19 && fade>0;i++)
            {
                float a=i*2.4f;
                var radial=across*Mathf.Sin(a)+tangent*Mathf.Cos(a);
                var d=normal*(.35f+.75f*Rand(i)) + radial;
                // A short outward kick with little lift keeps the chips near
                // the strike. The sea removes them as soon as they touch it.
                var v=normal*(.85f+Rand(i+73)*1.65f)+tangent*(2.2f*Mathf.Cos(a))
                    +across*(1.5f*Mathf.Sin(a))+Vector3.up*.42f;
                var pos=p+v*t+Vector3.down*(4.905f*t*t);
                var tint=Color.Lerp(new(.16f,.052f,.02f),new(.89f,.46f,.143f),Rand(150+i));
                if(i<11 && t<.34f)
                    Puff(p+d*(.09f+t*1.24f)+Vector3.up*t*.32f,.21f+t*.74f,
                        Color.Lerp(tint,new(.48f,.34f,.2f),.48f),.5f*(1-t/.34f)*(1-.6f*wet));
                if(pos.y < Ocean.Level+Ocean.Rise(pos,seconds)) continue;
                float spin=a+t*(5+Rand(i)*11);
                var axis=radial*Mathf.Cos(spin)+normal*Mathf.Sin(spin);
                var edge=normal*Mathf.Cos(spin)-radial*Mathf.Sin(spin);
                float length=.025f+.066f*Rand(i+200);
                Chip(pos,axis*length,edge,length*(.2f+.16f*Rand(i+300)),tint,fade);
            }
            if(wet<=0 || t>.85f) return;
            seawater=Brine;
            for(int i=0;i<32;i++)
            {
                float age=t-Rand(i+445)*.08f;
                if(age<0) continue;
                var v=normal*(.65f+Rand(i+520)*2.1f)+tangent*((Rand(i+620)-.5f)*4)
                    +Vector3.up*(1+3.2f*Rand(i+730));
                var drop=new Vector3(p.x,seaY+.035f,p.z)+v*age+Vector3.down*(4.905f*age*age);
                if(drop.y<Ocean.Level+Ocean.Rise(drop,seconds)) continue;
                var foam=new Color(.68f,.94f,.96f);
                if(i<9) Puff(drop,.21f+.3f*age,foam,wet*.56f*(1-age/.47f));
                else Streak(drop,(v+Vector3.down*9.81f*age)*.024f,.023f,foam,wet*(1-age/.85f));
            }
        }

        // The interior is already in deck coordinates. Let the timber fall
        // against deck gravity and disappear as it reaches the bilge.
        internal void InsideStrike(float age, float waterline)
        {
            if (age>.68f && !drawn) return;
            vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
            if (age<=.68f)
            {
                var down=transform.InverseTransformDirection(Vector3.down);
                for (int i=0;i<10;i++)
                {
                    var velocity=new Vector3((Rand(90+i)-.5f)*1.7f, Rand(i)*1.1f-.65f, .65f+Rand(40+i)*1.55f);
                    var p=velocity*age+down*(4.905f*age*age);
                    if (transform.TransformPoint(p).y<=waterline) continue;
                    float spin=i*2.4f+age*(9+Rand(30+i)*14);
                    var along=new Vector3(Mathf.Cos(spin),Mathf.Sin(spin),0);
                    float size=.019f+.032f*Rand(80+i);
                    Chip(p,along*size,Vector3.forward,.31f*size,
                        Color.Lerp(new(.1f,.03f,.008f),new(.52f,.22f,.06f),Rand(55+i)),Mathf.Clamp01((.68f-age)*6));
                }
            }
            Upload();
        }
    }
}
