using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PirateGame.Gunnery
{
    // One reusable dynamic mesh for smoke, sparks, spray and debris.
    // Cosmetic variation is independent of the shot dispersion RNG.
    public sealed partial class GunEffects : MonoBehaviour
    {
        readonly List<Vector3> vertices=new(2048), uv=new(2048);
        readonly List<Color> colors=new(2048);
        readonly List<int> indices=new(3072);
        Mesh mesh;
        Material material;
        Vector3 muzzle, axis, contact, incoming, right, up, normal;
        float fired=-10, struck=-10;
        GunCycle.Impact impact;
        int seed, impactSeed;
        float skimTime = -1;
        const float PowderLife=2.45f;
        Vector3 shipMotion;

        // Keep the cloud in sea space as the deck rolls and sails past it.
        internal void CannonShot(Vector3 at,Vector3 bore,Vector3 motion,Ocean.Frame sea,int gun)
        {
            Fire(sea.ToWorld(at),sea.Rotation*bore);
            shipMotion=motion;
            seed+=gun*29;
        }

        void Awake()
        {
            mesh=new Mesh { name="Gun effects" };
            mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            material=new Material(Resources.Load<Shader>("GunEffects"));
            var renderer=gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
        }

        void OnDestroy()
        {
            Destroy(mesh);
            Destroy(material);
        }

        public void Fire(Vector3 position,Vector3 direction)
        {
            fired=Time.time;
            muzzle=position;
            axis=direction;
            seed+=173;
        }

        public void Impact(Vector3 position,Vector3 velocity,GunCycle.Impact hit,Vector3 surfaceNormal)
        {
            if (hit == GunCycle.Impact.Water)
                GetComponentInParent<DeckView>()?.Splash(position, Mathf.Clamp(velocity.magnitude / GunCycle.Speed, .4f, 1.3f));
            contact=position;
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

        internal void Draw(Transform camera, Ocean.Frame sea)
        {
            float t=Time.time-fired, age=Time.time-struck;
            if (skimTime >= 0)
            {
                age = sea.Time - skimTime;
                if (age < 0) { skimTime = -1; struck = -10; age = 10; }
            }
            if(t>=PowderLife && age>=2.1f && vertices.Count==0) return;
            right=sea.Rotation*camera.right;
            up=sea.Rotation*camera.up;
            vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
            if(age<2.1f)
            {
                int current=seed;
                seed=impactSeed;
                if (skimTime >= 0) Fan(age, sea.Time);
                else if (impact == GunCycle.Impact.Canvas) Shreds(age);
                else if (impact == GunCycle.Impact.Water) Splash(age, sea.Time);
                else if (impact != GunCycle.Impact.Character) Strike(age,sea.Time);
                seed=current;
            }
            if(t<PowderLife) Discharge(t,(muzzle-sea.ToWorld(camera.position)).sqrMagnitude);
            var inverse=Quaternion.Inverse(sea.Rotation);
            for(int i=0;i<vertices.Count;i++) vertices[i]=inverse*(vertices[i]-sea.Origin);
            Upload();
        }

        void Upload()
        {
            mesh.Clear();
            if(vertices.Count==0) return;
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);
        }

        // A separate instance reuses the translucent spray mesh for bow impacts.
        float lastGap, lastSample, burst = -10, intensity;
        Quaternion sprayAxes;
        internal void BowSpray(Transform camera, Ocean.Frame sea, Pose hull, float speed)
        {
            Vector3 bow = hull.position + hull.rotation * new Vector3(0, Ocean.Level, 7);
            float surface = Ocean.Level + Ocean.Rise(bow, sea.Time);
            float gap = surface - bow.y;
            float dt = sea.Time - lastSample;
            if (dt < 0) burst = -10;
            if (speed > 2 && dt > 0 && dt < .15f && sea.Time - burst > .68f &&
                gap > -.16f && gap - lastGap > .46f * dt)
            {
                intensity = Mathf.Clamp01(.25f+(gap-lastGap)/(dt*2.5f)) * speed / Sailing.FullSpeed;
                burst = sea.Time;
                contact = new Vector3(bow.x, surface, bow.z);
                sprayAxes = hull.rotation;
                incoming = sprayAxes * Vector3.forward * speed * .72f;
                seed += 43;
            }
            lastSample = sea.Time;
            lastGap = gap;
            float age = sea.Time - burst;
            if (age > 1.5f && vertices.Count == 0) return;
            vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
            right = camera.right;
            up = camera.up;
            var foam = new Color(.82f,1,.99f);
            if (age < 1.5f)
            for (int i = 0; i < 180; i++)
            {
                float t = age - .24f * Rand(i);
                if (t < 0) continue;
                float side = i % 2 == 0 ? -1 : 1;
                float thrust = (.5f + intensity) * (.55f + .45f * Rand(i+320));
                var lateral = sprayAxes * Vector3.right * side;
                var velocity = incoming + (lateral * (2 + 3*Rand(i+650)) + Vector3.up * (2+4*Rand(i+850))) * thrust;
                var p = contact + lateral * 1.2f + incoming*(age-t) + velocity*t + Vector3.down*(4.905f*t*t);
                if (p.y < Ocean.Level + Ocean.Rise(p,sea.Time)) continue;
                float fade = Mathf.Clamp01(1-t/1.15f)*intensity;
                if (i < 52) Puff(sea.ToDeck(p),.22f+t*.36f,foam,.65f*fade);
                else Streak(sea.ToDeck(p),Quaternion.Inverse(sea.Rotation)*(velocity+Vector3.down*9.81f*t)*.02f,.035f,foam,fade);
            }
            Upload();
        }

        float Rand(int i)
        {
            uint n=unchecked((uint)(i+seed)*2654435769u);
            n=unchecked((n^(n>>16))*2246822519u);
            return (n&65535)/65535f;
        }

        void Quad(Vector3 p,Vector3 x,Vector3 y,Color tint,float opacity,int mode)
        {
            if(opacity<=0) return;
            tint.a=Mathf.Min(1,opacity);
            int n=vertices.Count;
            vertices.Add(p-x-y); vertices.Add(p+x-y); vertices.Add(p+x+y); vertices.Add(p-x+y);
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

        void Discharge(float t,float distanceSquared)
        {
            if(distanceSquared>210*210) return;
            bool near=distanceSquared<55*55;
            var side=Vector3.Cross(Vector3.up,axis).normalized;
            var vertical=Vector3.Cross(axis,side);
            var origin=muzzle+shipMotion*(.42f*(1-Mathf.Exp(-t/.42f)));
            float jet=1-Mathf.Exp(-5*t);
            float burn=Mathf.Clamp01(1-t/.128f);
            // A dense, fast jet rolls out into billows. Thin the centre first so
            // the gunner can see a water strike through the clearing smoke.
            int puffs=near ? 14 : 6;
            float clear=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.28f,1.14f,t));
            float density=Mathf.Clamp01(t*16)*Mathf.Pow(1-t/PowderLife,1.5f);
            var wind=new Vector3(.68f,.51f,.29f)*t;
            if(density>.008f)
            for(int i=0;i<puffs;i++)
            {
                float flow=Rand(42+i), edge=Rand(74+i);
                float angle=i*2.4f+.64f*edge+jet*(.6f+edge);
                var radial=side*Mathf.Cos(angle)+vertical*Mathf.Sin(angle);
                float spread=jet*(.18f+edge*.72f)+clear*(.29f+edge*.63f);
                var centre=origin+axis*(.11f+jet*(.46f+2.88f*flow))+radial*spread
                    +wind*(.64f+.8f*edge)+Vector3.up*(t*jet*.52f);
                var tint=Color.Lerp(new(.32f,.29f,.24f),new(.98f,.94f,.84f),
                    Mathf.Clamp01(.28f+.32f*flow+.27f*radial.y+.28f*jet));
                tint+=new Color(1,.34f,.04f)*burn;
                float size=.13f+jet*(.32f+flow*.36f)+t*.29f;
                float opacity=density*(near ? .54f : .8f)*Mathf.Lerp(1,.34f,clear);
                Puff(centre,size,tint,opacity,i%3==2 ? 0 : 1);
            }

            // Just a few incandescent grains survive the flash.
            if(near && t<.37f)
            for(int i=0;i<18;i++)
            {
                float life=.11f+.26f*Rand(120+i);
                if(t>=life) continue;
                var radial=side*Mathf.Cos(i*2.4f)+vertical*Mathf.Sin(i*2.4f);
                var v=axis*(6+Rand(81+i)*11)+radial*(1+Rand(143+i)*5);
                var p=origin+v*t+Vector3.down*4.905f*t*t;
                Streak(p,(v+Vector3.down*9.81f*t)*.008f,.011f,Color.Lerp(Amber,Hot,1-t/life),1-t/life);
            }
            if(burn<=0) return;
            float swell=1+.42f*Mathf.Sin(burn*Mathf.PI);
            var core=origin+axis*(.46f+t*5);
            Puff(core,1.32f*swell,Amber,.76f*burn,0);
            Streak(core,axis*.9f*swell,.36f*swell,Amber,burn,1);
            for(int i=0;i<(near ? 8 : 4);i++)
            {
                float a=i*2.4f;
                var plume=axis*(.58f+Rand(i)*.76f)
                    +(side*Mathf.Cos(a)+vertical*Mathf.Sin(a))*(.2f+.47f*Rand(i+30));
                var tint=Color.Lerp(Amber,Hot,.12f+.39f*Rand(i+15));
                Streak(origin+plume*(.6f+t*4),plume*.59f,.16f*swell,tint,burn,1);
            }
            Puff(core,.45f*swell,Hot,Mathf.Min(1,1.65f*burn));
            Puff(origin,.27f,Hot,burn,0);
        }

        void Fan(float t, float seconds)
        {
            if (t > 1.15f) return;
            var course = Vector3.ProjectOnPlane(incoming,Vector3.up).normalized;
            var side = Vector3.Cross(Vector3.up,course);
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

        void Splash(float t, float seconds)
        {
            var water=new Color(.13f,.63f,.83f);
            var foam=new Color(.95f,1.15f,1.22f);
            var drift=Vector3.ProjectOnPlane(incoming,Vector3.up)*.07f;
            float strength=Mathf.Clamp(-incoming.y/10,.82f,1.18f);
            // Let the foam follow the passing wave.
            for(int ring=0;ring<2;ring++)
            {
                float age=t-.18f*ring;
                if(age<0) continue;
                float radius=.3f+3.1f*Mathf.Sqrt(age);
                for(int i=0;i<64;i++)
                {
                    float angle=i*Mathf.PI/32;
                    var radial=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    var p=contact+Vector3.up*.035f+radial*(radius+.13f*Rand(i));
                    p.y = Ocean.Level + Ocean.Rise(p, seconds) + .045f;
                    Quad(p,Vector3.Cross(radial,Vector3.up)*radius*.088f,radial*(.23f+Rand(i+90)*.2f),
                        foam,(1-age/1.9f)*(.55f+.4f*Rand(i)),1);
                }
            }
            // A narrow upward jet, a lower crown and detached ballistic droplets.
            float column=Mathf.Max(0,9.5f*strength*t-5.7f*t*t);
            if(column>0)
                for(int j=0;j<10;j++)
                {
                    float h=(j+.5f)/10;
                    var centre=contact+drift*(h*t)+Vector3.up*(column*h);
                    float width=(1.16f-.8f*h)*Mathf.Min(1,t*8);
                    Quad(centre,right*width,up*(.38f+column*.18f),Color.Lerp(water,foam,h),
                        .82f*Mathf.Clamp01(1.55f-t),1);
                }
            for(int i=0;i<156;i++)
            {
                float a=i*2.4f;
                bool jet=i<42, mist=i>=85;
                float age=t-.12f*Rand(400+i);
                if(age<=0) continue;
                var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                float lift=jet?5.5f+Rand(i)*6.5f:3+Rand(i)*5;
                var v=radial*((jet?.22f:2.2f)+Rand(170+i)*(jet?1.3f:4))+drift+Vector3.up*lift*strength;
                var p=contact+v*age+Vector3.down*(4.905f*age*age);
                if(p.y<Ocean.Level + Ocean.Rise(p, seconds)) continue;
                var tail=v+Vector3.down*(9.81f*age);
                float fade=Mathf.Clamp01((1.7f-age)*1.8f);
                if(mist) Streak(p,tail*.026f,.033f+Rand(i)*.035f,foam,fade);
                else
                {
                    float size=(jet?.4f:.25f)*(.6f+Rand(i+110))*(1-.42f*age);
                    Streak(p-tail*.085f,tail*.115f+Vector3.up*.2f,size,Color.Lerp(water,foam,Rand(i)),fade*.86f,1);
                    Puff(p,size*.65f,foam,fade*.84f);
                }
            }
            Puff(contact+drift*t,.7f+t*2,foam,.65f*(1-t/1.25f));
        }

        void Shreds(float t)
        {
            // Light scraps catch the wind as the shot pulls through the cloth.
            float fade = Mathf.Clamp01(1-t/1.9f);
            for (int i=0; i<44; i++)
            {
                float a = 2.4f*i, spin = a+t*(6+Rand(i+101)*11);
                var radial = up*Mathf.Cos(a)+right*Mathf.Sin(a);
                var flutter = up*Mathf.Sin(spin)+right*Mathf.Cos(spin);
                var burst = incoming.normalized*(Rand(i+71)-.45f) + radial*(.22f+Rand(i));
                var p = contact + burst*(1-Mathf.Exp(-4*t))*1.8f + Vector3.forward*(t*.9f)
                    + Vector3.down*(1.25f*t*t) + flutter*(t*.19f);
                Color linen = i%8==0 ? new(.09f,.16f,.29f) : Color.Lerp(new(.77f,.51f,.23f),Ivory,Rand(i+150));
                Streak(p, flutter*(.09f+.24f*Rand(i+211)), .035f+.073f*Rand(i+19), linen, fade, 3);
                if (i<10 && t<.4f) Puff(p,.45f+t,Ivory,.4f-t);
            }
        }

        // Short, blunt pieces of plank with a slanted break at each end.
        void Chip(Vector3 centre, Vector3 axis, Vector3 edge, float width, Color tint, float alpha)
        {
            var side = Vector3.Cross(axis,edge).normalized * width;
            var top = edge * (width*.48f);
            var a = centre - axis - side;
            var b = centre - axis*.72f + side;
            var c = centre + axis + side*.74f;
            var d = centre + axis*.64f - side*.84f;
            void Face(Vector3 p, Vector3 q, Vector3 r, Vector3 s, float value)
            {
                int i = vertices.Count;
                vertices.Add(p); vertices.Add(q); vertices.Add(r); vertices.Add(s);
                var color=tint*value;
                color.a=alpha;
                for (int j=0;j<4;j++) { colors.Add(color); uv.Add(Vector3.zero); }
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }
            Face(a+top,b+top,c+top,d+top,1);
            Face(d-top,c-top,b-top,a-top,.72f);
            Face(a-top,b-top,b+top,a+top,1.2f);
            Face(b-top,c-top,c+top,b+top,.52f);
            Face(c-top,d-top,d+top,c+top,1.1f);
            Face(d-top,a-top,a+top,d+top,.62f);
        }

        void Strike(float t,float seconds)
        {
            if(t>.85f) return;
            var tangent = Vector3.Cross(Mathf.Abs(normal.y) > .95f ? Vector3.right : Vector3.up, normal).normalized;
            var across = Vector3.Cross(normal, tangent);
            var p=contact + normal*.045f;
            float fade=Mathf.Clamp01((.72f-t)*6);
            float seaY=Ocean.Level+Ocean.Rise(contact,seconds-t);
            float wet=impact == GunCycle.Impact.Wood ? Mathf.InverseLerp(.56f,.03f,contact.y-seaY) : 0;
            for(int i=0;i<19 && fade>0;i++)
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
            if (age>.68f && vertices.Count==0) return;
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
