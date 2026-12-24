using UnityEngine;

namespace PirateGame.Gunnery
{
    public sealed partial class GunEffects
    {
        PistolSurface surface;
        bool bayonet, musket;
        internal void BayonetImpact(PistolSurface hit,Vector3 point,Vector3 face)
        {
            musket=false;
            bayonet=true;
            fired=Time.time;
            surface=hit;
            normal=face;
            contact=point;
        }

        internal void FirearmShot(Vector3 from,Vector3 heading,PistolSurface hit,Vector3 point,Vector3 face,bool longArm)
        {
            musket=longArm;
            bayonet=false;
            Fire(from,heading);
            surface=hit;
            normal=face;
            contact=point;
        }

        internal void DrawPistol(Transform eye,Ocean.Frame sea)
        {
            float age=Time.time-fired;
            if(age>1 && vertices.Count==0) return;
            vertices.Clear(); uv.Clear(); colors.Clear(); indices.Clear();
            right=eye.right;
            up=eye.up;
            if(age<1)
            {
                float flash=bayonet ? 0 : Mathf.Clamp01(1-age/(musket ? .121f : .094f));
                var amber=new Color(2.65f,.48f,.045f);
                var hot=new Color(3.4f,1.9f,.72f);
                var smoke=new Color(.65f,.61f,.54f);
                var p=muzzle+axis*.04f;
                if(!bayonet) Puff(p,musket ? .34f : .2f,amber,flash*.7f,0);
                // A wider plume clears the sight line as it rises and drifts over the rail.
                if(musket)
                {
                    float spread=1-Mathf.Exp(-age*6);
                    for(int i=0;i<12;i++)
                    {
                        var side=right*Mathf.Sin(i*2.4f)+up*Mathf.Cos(i*2.4f);
                        var wisp=p+axis*(spread*(.3f+.58f*Rand(i)))+side*(.044f+spread*.22f)
                            +up*(age*.62f)+right*(age*.36f);
                        Puff(wisp,.058f+spread*(.083f+.107f*Rand(i+8)),smoke,
                            .32f*(1-age)*Mathf.Min(age*16,1));
                        if(flash>0) Puff(p+side*(.088f+.036f*Rand(i)),.081f,amber,flash*.68f,0);
                    }
                }
                for(int i=0;!bayonet && i<16;i++)
                {
                    float a=i*2.4f;
                    var radial=right*Mathf.Cos(a)+up*Mathf.Sin(a);
                    float speed=Rand(i);
                    var body=p+axis*((1-Mathf.Exp(-age*6))*(.16f+.4f*speed))
                        +radial*(.015f+age*.23f*Rand(i+20))+Vector3.up*(.32f*age*age);
                    Puff(body,.044f+age*(.14f+.09f*speed),smoke,.29f*(1-age)*Mathf.Min(age*18,1));
                    if(flash>0)
                    {
                        Puff(p+radial*(.062f*speed),.047f,amber,flash*.44f);
                        Streak(p+radial*(.04f+.065f*speed+age*.7f),radial*(.015f*speed),.0024f,hot,flash);
                    }
                }
                if(flash>0) Puff(p,musket ? .174f : .098f,hot,flash,0);
                if(surface!=PistolSurface.Air && age<.65f)
                {
                    bool water=surface==PistolSurface.Water, metal=surface==PistolSurface.Metal;
                    var tint=water ? new Color(.59f,.93f,1) : metal ? amber :
                        surface==PistolSurface.Character ? new Color(.74f,.11f,.055f) :
                        surface==PistolSurface.Cloth ? new Color(1,.93f,.70f) : new Color(.82f,.46f,.19f);
                    float fade=1-age/.65f;
                    var gravity=Quaternion.Inverse(sea.Rotation)*Vector3.down;
                    // Water stays on the ocean as the ship moves past the splash.
                    var point=contact;
                    if(water)
                    {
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
                    Puff(point+outward*.03f,(.08f+age*.38f)*(water ? 2 : 1),metal ? hot : tint,fade*.7f,metal ? 0 : 1);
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
                }
            }
            Upload();
        }
    }
}
