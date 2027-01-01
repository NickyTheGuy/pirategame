using UnityEngine;

namespace PirateGame.Gunnery
{
    public sealed partial class GunEffects
    {
        Vector3 vent,primer,lift;
        bool primed;
        internal Vector3 Vent=>vent;
        float calibre=1;

        // Both the burning cord and the powder jet meet this spot on the breech.
        internal static Vector3 VentOffset(float length,float girth,bool naval) =>
            new(0,(naval ? .215f : .224f)*girth,(naval ? -.384f : -.469f)*length);

        // The flame stays on the touch hole as the iron rolls inboard.
        // Smoke and glowing grains leave the deck frame on the first flash.
        internal void Prime(Transform carriage,Ocean.Frame sea,float pitch,float length,float girth,bool naval)
        {
            var aim=sea.Rotation*carriage.rotation*Quaternion.Euler(-pitch,0,0);
            lift=aim*Vector3.up;
            vent=sea.ToWorld(carriage.position)+aim*VentOffset(length,girth,naval);
            if(primed) return;
            primed=true;
            calibre=girth;
            primer=vent;
        }

        struct Roll
        {
            internal Vector3 centre;
            internal float depth,size,alpha,tilt,stretch;
            internal Color colour;
            internal int shape;
        }

        // Like the effect vertex buffer, this belongs to the renderer on
        // the main thread and is emptied between individual guns.
        static readonly Roll[] smoke=new Roll[10];

        void PowderBank(float t,Vector3 eye,Vector3 origin,Vector3 side,Vector3 vertical,
            float jet,float burn,float clear,float density,float sightLine,float distanceSquared,bool sighted,PowderShade shadow)
        {
            float strength=.55f+.45f*calibre;
            float close=Mathf.Clamp01((64*64-distanceSquared)/(64*64-52*52));
            int count=close>0 ? smoke.Length : 6;
            var wind=PowderDrift(t)*1.36f;
            var gaze=Vector3.Cross(right,up);
            float spread=jet*.82f+clear*.67f+t*.29f;
            float entrain=1-Mathf.Exp(-2.85f*t);
            float heat=burn*burn;
            int n=0;
            for(int i=0;i<count;i++)
            {
                // A toroidal front turns outward and back. The slower gas
                // underneath is pulled along, then rises into the crosswind.
                bool head=i<3 || i==7;
                float flow=Rand(42+i),edge=Rand(74+i);
                float phi=i*2.4f+.57f*edge+jet*(.18f+edge*.53f)+.23f*t;
                var radial=side*Mathf.Cos(phi)+vertical*Mathf.Sin(phi);
                float phase=entrain*(3.01f+flow*1.83f)+edge*.71f;
                float curl=Mathf.Sin(phase)*jet;
                float radius=(head ? .43f : .82f)*spread*(.53f+.85f*edge)+.31f*entrain*(1-Mathf.Cos(phase));
                float along=head ? 3.5f+1.42f*flow : .22f+2.57f*flow;
                float reach=.113f+jet*along+.34f*t+.63f*curl;
                var centre=origin+strength*(axis*reach+radial*radius)
                    +wind*(.69f+.64f*edge)+Vector3.up*(.19f*jet*clear+.67f*t*flow);
                float light=Mathf.Clamp01(.14f+.27f*flow+.29f*radial.y+.22f*jet+(head ? .17f : 0));
                var colour=Color.Lerp(new(.34f,.348f,.39f),new(1.11f,1.08f,1.01f),light);
                colour+=new Color(1.59f,.375f,.045f)*heat*(1-.68f*flow);
                float size=strength*(.157f+jet*((head ? 1.06f : .59f)+flow*.61f)+t*(.3f+.167f*edge));
                float alpha=density*(head ? .84f : .73f-.2f*close)*(i<6 ? 1 : close);
                int shape=8+((seed+i*5)&int.MaxValue)%6;
                // Opening the player's sight line does not disperse the
                // physical bank or drag its shadow around the muzzle.
                shadow?.Roll(centre,size,alpha,shape);
                alpha*=sightLine;
                // Do not let a passing cloud turn into a solid rectangle
                // when its centre arrives at the eye.
                if(close>0) alpha*=Mathf.Clamp01((centre-eye).sqrMagnitude/(.12f+size*size*.74f));

                // Sort the ten translucent rolls within the shot. Their
                // order reverses between a deck eye and an incoming salvo.
                var offset=centre-eye;
                float depth=Vector3.Dot(offset,gaze);
                // Aiming through a whole bank of nearby guns can hide the
                // point of fall long after the selected muzzle has cleared.
                // Thin whole rolls as they cross the line of sight, never
                // cut an aperture in the middle of a cloud.
                if(sighted && clear>0 && depth<23 && depth>-size)
                {
                    float across=offset.sqrMagnitude-depth*depth;
                    float core=.79f*size+.107f*depth;
                    float rim=1.42f*size+.201f*depth;
                    float margin=Mathf.SmoothStep(0,1,Mathf.InverseLerp(core*core,rim*rim,across));
                    float local=Mathf.Clamp01((23-depth)*.1f);
                    alpha*=1-.942f*clear*(1-margin)*local;
                }
                int k=n++;
                while(k>0 && depth>smoke[k-1].depth)
                {
                    smoke[k]=smoke[k-1];
                    k--;
                }
                smoke[k]=new Roll{centre=centre,depth=depth,size=size,colour=colour,
                    alpha=alpha,shape=shape,
                    // Spin about each roll, strongest as the front folds
                    // back, then let wind shear stretch the fraying edges.
                    tilt=.82f*Mathf.Sin(phi+phase*(head ? .84f : -.56f)),
                    stretch=.24f*(2*flow-1)+.1f*clear};
            }
            for(int i=0;i<n;i++)
            {
                ref var roll=ref smoke[i];
                float s=roll.tilt,c=Mathf.Sqrt(1-s*s);
                var x=(right*c+up*s)*(roll.size*(1+.16f*clear+roll.stretch));
                var y=(up*c-right*s)*(roll.size*(1-.72f*roll.stretch));
                // Carry the in-plane rotation with the atlas slice. The
                // light sampled by the billow stays fixed to the sky.
                Quad(roll.centre,x,y,roll.colour,roll.alpha,roll.shape+.375f*s);
            }
        }

        void TouchHole(float t,Vector3 eye,Vector3 side)
        {
            if(!primed || t>=.96f) return;
            float range=(primer-eye).sqrMagnitude;
            if(range>=27*27) return;
            float visible=Mathf.Clamp01((27*27-range)/(27*27-16*16));
            var along=lift-axis*.29f;
            var hot=new Color(6.5f,2.43f,.51f);
            var flame=new Color(4.5f,.56f,.055f);
            float burn=1-t/.094f;
            if(burn>0)
            {
                float flare=(.053f+.084f*Mathf.Sin(burn*Mathf.PI))*calibre;
                var tongue=along*flare;
                float strength=visible*burn;
                Puff(vent+.034f*lift,.255f*calibre,flame,strength*.74f,0);
                Streak(vent+tongue,tongue,.046f*calibre,flame,strength,14);
                Streak(vent+tongue*.56f,tongue*.61f,.021f*calibre,hot,strength);
                Puff(vent+.021f*lift,.062f*calibre,hot,strength,0);
            }
            float carried=.25f*(1-Mathf.Exp(-t*4));
            var start=primer+shipMotion*carried;
            if(t<.335f)
            for(int i=0;i<10;i++)
            {
                float life=.107f+.218f*Rand(743+i);
                if(t>=life) continue;
                var v=along*(1.21f+2.8f*Rand(688+i))+side*(2.86f*Rand(686-i)-1.43f)
                    -axis*(1.34f*Rand(725+i));
                var tail=(v*(1-4*carried)+Vector3.down*(9.81f*t))*.011f;
                var p=start+v*carried+Vector3.down*(4.905f*t*t);
                float fade=1-t/life;
                Streak(p,tail,.0038f+.0024f*Rand(764+i),Color.Lerp(flame,hot,fade),visible*fade);
            }

            // Let the smoke detach rather than draw a straight streak from
            // the recoiling gun. It thins quickly when sighting down the bore.
            float cloud=visible*Mathf.Clamp01(t*27)*Mathf.Clamp01(1-t/.96f);
            if(cloud<=0) return;
            float ahead=Mathf.Clamp01(Vector3.Dot((primer-eye).normalized,axis));
            var drift=PowderDrift(t)*.88f;
            for(int i=0;i<3;i++)
            {
                float eddy=Rand(639+i);
                var p=start+drift+along*carried*(.52f+1.45f*eddy)+side*carried*(i-1)*.56f;
                float radius=(.049f+carried*(.57f+.31f*eddy)+.18f*t)*calibre;
                float opacity=cloud*(.5f-.24f*t)*Mathf.Clamp01((p-eye).sqrMagnitude/(.11f+radius*radius));
                var tint=new Color(.823f,.798f,.75f)+flame*(Mathf.Max(0,burn)*.39f);
                Quad(p,right*radius,up*(radius*(1.28f-.25f*t)),tint,opacity*(1-.74f*ahead),8+i);
            }
        }
    }
}
