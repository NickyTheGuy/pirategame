using UnityEngine;

namespace PirateGame.Gunnery
{
    public sealed partial class GunEffects
    {
        // The lock animation runs on the local presentation clock.
        internal const float SparkAt=.033f, FlashAt=.052f;
        float SmokeLife=>musket ? 3.65f : 2.8f;
        PistolSurface surface;
        bool bayonet, musket, lit;
        Vector3 pan, lateral, drift;
        float contactTime=-10;
        Vector3 streamStart,streamEnd;
        float streamTime,streamDuration;
        bool priming;
        int pourFrame=-1;
        static readonly Color Amber=new(3.3f,.36f,.027f), Hot=new(4,2.3f,.89f);

        internal void BulletImpact(PistolSurface hit,Vector3 point,Vector3 face)
        {
            if(hit==PistolSurface.Air) return;
            contactTime=Time.time+FlashAt;
            surface=hit;
            normal=face;
            contact=point;
        }

        internal void BayonetImpact(PistolSurface hit,Vector3 point,Vector3 face)
        {
            // A thrust can land while the last discharge is still drifting.
            bayonet=true;
            contactTime=Time.time;
            surface=hit;
            normal=face;
            contact=point;
        }

        internal void FirearmShot(Vector3 from,Vector3 atPan,Vector3 heading,Vector3 side,
            PistolSurface hit,Vector3 point,Vector3 face,bool longArm,Ocean.Frame sea)
        {
            musket=longArm;
            lit=false;
            bayonet=false;
            Fire(sea.ToWorld(from),sea.Rotation*heading);
            pan=sea.ToWorld(atPan);
            lateral=sea.Rotation*side;
            drift=sea.AtMuzzle(from);
            contactTime=fired+FlashAt;
            surface=hit;
            normal=face;
            contact=point;
        }

        internal void Pour(Transform eye,Vector3 from,Vector3 to,bool panCharge,float seconds,float duration)
        {
            if((from-eye.position).sqrMagnitude>4) return;
            streamStart=from;
            streamEnd=to;
            streamTime=seconds;
            streamDuration=duration;
            priming=panCharge;
            pourFrame=Time.frameCount;
        }

        void Grains()
        {
            // Offset the first and last grains by their fall time. A few
            // bounce off the rim while the rest disappear into the bore.
            int count=priming ? 24 : 38;
            float flight=priming ? .079f : .097f;
            float period=flight*1.38f;
            var drop=streamEnd-streamStart;
            var lateral=Vector3.Cross(Vector3.Cross(right,up),drop).normalized;
            for(int i=0;i<count;i++)
            {
                float age=Mathf.Repeat(streamTime-(i+Rand(i)*.8f)*period/count,period);
                float start=streamTime-age;
                if(start<0 || start>streamDuration-flight) continue;
                float f=age/flight;
                float spread=Rand(i+17)-.5f;
                var offset=lateral*(spread*(.005f+f*.006f)) + right*(.003f*(Rand(i+37)-.5f));
                var p=streamStart+drop*Mathf.Min(1,f*f)+offset;
                if(f>1)
                {
                    if(i%5!=0) continue;
                    float hop=(f-1)/.38f;
                    p+=lateral*(spread*.032f*hop)-drop*(.65f*hop*(1-hop));
                }
                var tint=Color.Lerp(new Color(.011f,.009f,.008f),new Color(.088f,.079f,.069f),Rand(i+65));
                float size=Mathf.Lerp(.00065f,.00165f,Rand(i+12));
                Quad(p,right*size,up*(size*1.13f),tint,.97f,3);
            }
        }

        internal void DrawPistol(Transform eye,Ocean.Frame sea,Transform gun=null,Vector3 tip=default,Vector3 lockPoint=default)
        {
            float t=Time.time-fired-FlashAt, age=Time.time-contactTime;
            bool pouring=pourFrame==Time.frameCount && gun;
            if(t>SmokeLife && age>.65f && !drawn && !pouring) return;
            vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
            right=eye.right;
            up=eye.up;
            if(pouring) Grains();
            if(t<SmokeLife)
            {
                // Follow the moving lock until ignition. Then only the flame
                // stays on the bore. Smoke and sparks leave with the shot.
                if(!lit && gun)
                {
                    var at=gun.TransformPoint(tip);
                    muzzle=sea.ToWorld(at);
                    pan=sea.ToWorld(gun.TransformPoint(lockPoint));
                    axis=sea.Rotation*gun.forward;
                    lateral=sea.Rotation*gun.right;
                    drift=sea.AtMuzzle(at);
                }
                if(t>=0) lit=true;
                Powder(t,sea,gun,tip,lockPoint);
            }
            if(age>=0 && age<.65f && surface!=PistolSurface.Air) Debris(age,sea);
            Upload();
        }

        void Powder(float t,Ocean.Frame sea,Transform gun,Vector3 tip,Vector3 lockPoint)
        {
            float s=t+FlashAt-SparkAt;
            if(s<0) return;
            var vertical=Vector3.Cross(axis,lateral);
            var gravity=Quaternion.Inverse(sea.Rotation)*Vector3.down;
            if(s<.68f)
            {
                float spark=Mathf.Clamp01(1-s/.076f);
                var centre=sea.ToDeck(pan+drift*Mathf.Max(0,t));
                var light=gun ? gun.TransformPoint(lockPoint) : centre;
                if(spark>0)
                {
                    Puff(light,.094f,Amber,.95f*spark,0);
                    Puff(light,.038f,Hot,spark);
                    for(int i=0;i<8;i++)
                    {
                        var v=Quaternion.Inverse(sea.Rotation)*(lateral*(.3f+Rand(i))+
                            vertical*(Rand(i+7)*1.7f-.4f)+axis*(Rand(i+17)-.5f));
                        Streak(light+v*s,v*.009f,.0014f,Hot,spark);
                    }
                }
                float w=1-Mathf.Exp(-8*s);
                for(int i=0;i<4;i++)
                    Puff(centre+Quaternion.Inverse(sea.Rotation)*lateral*(w*(.055f+.1f*Rand(i)))
                        -gravity*(.25f*s+.05f*w*Rand(i+4)),.029f+.074f*w,
                        new Color(.79f,.75f,.69f),.42f*(1-s/.68f)*w);
            }
            if(t<0) return;

            // Store the cloud in sea space. It carries a little of the muzzle's
            // velocity, then rolls up and away as the ship sails through it.
            float size=musket ? 1 : .71f;
            float spread=1-Mathf.Exp(-t*4.7f);
            var origin=muzzle+drift*(.42f*(1-Mathf.Exp(-t/.42f)));
            var wind=PowderDrift(t-.15f*spread);
            float fade=Mathf.Clamp01(t*17)*Mathf.Pow(1-t/SmokeLife,musket ? 1.75f : 2);
            int count=musket ? 12 : 8;
            for(int i=0;i<count;i++)
            {
                float a=i*2.4f+.7f*t;
                float k=Rand(i);
                var radial=lateral*Mathf.Cos(a)+vertical*Mathf.Sin(a);
                var body=origin+wind*(.79f+.51f*Rand(i+19))
                    +size*(axis*(.028f+spread*(.27f+1.62f*k))+
                    radial*(.012f+spread*(.075f+.28f*Rand(i+35))+t*.081f));
                float radius=size*(.059f+spread*(.19f+.185f*Rand(i+72))+t*.085f);
                if(musket) radius*=1.12f;
                var tint=Color.Lerp(new(.45f,.445f,.41f),new(1.02f,1.01f,.96f),.27f+.46f*k+.23f*radial.y);
                Puff(sea.ToDeck(body),radius,tint,fade*(.49f+.21f*k),8+((seed+5*i)&int.MaxValue)%6);
            }

            // A short, tapered tongue follows the bore. Only the soft sprites
            // face the viewer, never the directions of the flame or sparks.
            if(t>.26f) return;
            float burn=Mathf.Clamp01(1-t/.091f);
            var edge=musket ? new Color(3.6f,.135f,.015f) : Amber;
            var toDeck=Quaternion.Inverse(sea.Rotation);
            var basePoint=sea.ToDeck(origin);
            var flame=gun ? gun.TransformPoint(tip) : basePoint;
            var forward=gun ? gun.forward : toDeck*axis;
            for(int i=0;i<13;i++)
            {
                float a=2.4f*i, k=Rand(i+37);
                var ray=lateral*Mathf.Sin(a)+vertical*Mathf.Cos(a);
                var v=toDeck*(axis*(2.6f+7*k)+ray*(.52f+1.62f*Rand(i+52)))*size;
                Streak(basePoint+v*t+gravity*(4.9f*t*t),v*.005f,.0026f,Hot,1-t/(.085f+k*.17f));
                if(burn<=0) continue;
                var dir=(forward*(.072f+.16f*k)+toDeck*ray*(.023f+.089f*Rand(i+17)))*size;
                Streak(flame+dir,dir*.96f,size*(.025f+.078f*burn),edge,burn,14);
            }
            if(burn<=0) return;
            Puff(flame+forward*(.12f*size),.37f*size,edge,burn*.88f,0);
            for(int i=4;i>=0;i--)
                Puff(flame+forward*(size*(.018f+.054f*i)),size*(.054f+.014f*i),
                    Color.Lerp(Hot,edge,i*.19f),burn,1);
        }

        // A brief fan of separate drops and a much shorter mist. Use the
        // existing shot mesh and its cosmetic seed. Keep the deck clear.
        void Blood(float age,Vector3 gravity)
        {
            float strength=bayonet ? .56f : musket ? 1.12f : 1;
            var direction=normal.sqrMagnitude>.01f ? normal : -Vector3.Cross(right,up);
            var side=Vector3.Cross(direction,gravity);
            side=side.sqrMagnitude>.01f ? side.normalized : right;
            var lift=Vector3.Cross(side,direction);
            var source=contact+direction*.008f;
            float haze=1-age/.19f;
            if(haze>0)
                for(int i=0;i<5;i++)
                {
                    var at=source+(direction*.64f+side*(Rand(i+41)-.5f)*2+lift*Rand(i+63))*age;
                    Puff(at,(.075f+.94f*age)*strength,new Color(.24f,.002f,.005f),haze*.56f);
                }
            int count=bayonet ? 16 : 37;
            for(int i=0;i<count;i++)
            {
                float t=age-.046f*Rand(i+91);
                float fade=1-t/(.14f+.22f*Rand(i+111));
                if(t<0 || fade<=0) continue;
                float angle=i*2.4f+Rand(i+62)*1.15f, radius=(.33f+2.5f*Rand(i+77))*strength;
                var v=direction*(.47f+1.76f*Rand(i+39))*strength+
                    (side*Mathf.Cos(angle)+lift*Mathf.Sin(angle)*.78f)*radius-gravity*.68f;
                var p=source+(v+gravity*(4.905f*t))*t;
                var tangent=v+gravity*(9.81f*t);
                float r=Rand(i+9);
                float size=(.0027f+.0082f*r*r)*strength;
                var tint=Color.Lerp(new Color(.085f,.0006f,.002f),new Color(.5f,.006f,.012f),Rand(i+51));
                Streak(p,tangent*(.0018f+.007f*fade),size*.72f,tint,Mathf.Min(1,fade*2.3f));
                Puff(p+size*.8f*tangent,size*1.18f,tint,Mathf.Min(1,fade*2.3f),2);
            }
        }

        void Debris(float age,Ocean.Frame sea)
        {
            var gravity=Quaternion.Inverse(sea.Rotation)*Vector3.down;
            if(surface==PistolSurface.Character)
            {
                if(age<.46f) Blood(age,gravity);
                return;
            }
            bool water=surface==PistolSurface.Water, metal=surface==PistolSurface.Metal;
            var tint=water ? new Color(.59f,.93f,1) : metal ? Amber :
                surface==PistolSurface.Cloth ? new Color(1,.93f,.70f) : new Color(.82f,.46f,.19f);
            float fade=1-age/.65f;
            // Water stays on the ocean as the ship moves past the splash.
            var point=contact;
            if(water)
            {
                seawater=Brine;
                point.y=Ocean.Level+Ocean.Rise(point,sea.Time);
                point=sea.ToDeck(point);
                // A short crest of foam remains visible against bright wave tops.
                var height=age*(4.9f-6.6f*age);
                var foam=new Color(1,1.16f,1.29f);
                for(int i=0;i<8;i++)
                {
                    float t=(i+.5f)/8;
                    var centre=point-gravity*(height*t)+right*(.085f*(Rand(i)-.5f));
                    float radius=(.25f-.15f*t)*Mathf.Min(1,age*18);
                    Quad(centre,right*radius,up*(.08f+height*.18f),Color.Lerp(tint,foam,t),fade,1);
                }
            }
            var outward=water ? -gravity : normal;
            Puff(point+outward*.03f,(.08f+age*.38f)*(water ? 2 : 1),metal ? Hot : tint,fade*.7f,metal ? 0 : 1);
            for(int i=0;i<(bayonet ? 9 : 22);i++)
            {
                var side=right*(Rand(i+11)-.5f)+up*(Rand(i+66)-.5f);
                var v=outward*(.4f+Rand(i+32)*(water ? 4.1f : 1.6f))+side*(water ? 2.2f : 2.7f);
                var at=point+v*age+gravity*(4.905f*age*age);
                if(water && Vector3.Dot(at-point,outward)<0) continue;
                var color=metal || water ? tint : tint*(.16f+Rand(i+81));
                float length=metal ? .03f : water ? .025f : .038f;
                float width=metal ? .006f : water ? .028f : .013f;
                Streak(at,v*length,width,color,fade,metal||water ? 2 : 3);
            }
            seawater=0;
        }
    }
}
