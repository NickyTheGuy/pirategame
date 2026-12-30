using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame.Gunnery
{
    internal readonly struct SparStrike
    {
        internal readonly int Slot;
        internal readonly Vector3 Point,Normal,Grain;
        internal readonly float Radius;

        internal SparStrike(int slot,Vector3 point,Vector3 normal,Vector3 grain,float radius=0)
        {
            Slot=slot;
            Point=point;
            Normal=normal;
            Grain=grain;
            Radius=radius;
        }

        // The fitted ships have deck-height cover meshes. Check their
        // visible masts independently, without adding any physics layers.
        // The two turned sections overlap by .886 m at each trestletree.
        internal static bool MastGraze(int tier,Vector3 a,Vector3 b,out SparStrike strike)
        {
            strike=default;
            if(tier<=1 || (a.y<2.35f && b.y<2.35f)
                || (a.x>.5f && b.x>.5f) || (a.x<-.5f && b.x<-.5f))return false;
            var motion=b-a;
            if(motion.sqrMagnitude<.0000001f)return false;
            SparStrike closest=default;
            float first=1;
            foreach(var mast in FleetSpars.On(FleetWater.Player(tier)))
            {
                var wood=mast.Head-mast.Foot;
                float length=wood.magnitude;
                var axis=wood/length;
                float rise=Vector3.Dot(axis,motion);
                float h=Vector3.Dot(a-mast.Foot,axis);
                var begin=a-mast.Foot-h*axis;
                var delta=motion-rise*axis;
                float join=mast.Join/axis.y;
                float foot=mast.Radius;
                Taper(0,join,foot,foot*.707f);
                Taper(join-.886f/axis.y,length,foot*.73f,.077f);

                void Taper(float lo,float hi,float lower,float upper)
                {
                    if(Mathf.Max(h,h+rise)<lo || Mathf.Min(h,h+rise)>hi)return;
                    // Solve |begin + t delta| = radius(h + t rise) + ball.
                    float slope=(upper-lower)/(hi-lo);
                    float r=lower+(h-lo)*slope+PatrolRange.Radius;
                    float rate=rise*slope;
                    float cc=begin.sqrMagnitude-r*r;
                    float bb=Vector3.Dot(begin,delta)-r*rate;
                    float aa=delta.sqrMagnitude-rate*rate;
                    float disc=bb*bb-aa*cc;
                    if(cc<=0 || disc<0)return;
                    float divide=Mathf.Sqrt(disc)-bb;
                    if(divide<=0 || cc>divide*first)return;
                    float t=cc/divide;
                    float along=h+rise*t;
                    if(along<lo || along>hi)return;
                    var radial=(begin+t*delta).normalized;
                    float width=r+t*rate-PatrolRange.Radius;
                    var p=mast.Foot+along*axis+width*radial;
                    if(p.y<2.35f)return;
                    first=t;
                    closest=new SparStrike(-1,p,(radial-slope*axis).normalized,axis,width);
                }
            }
            strike=closest;
            return strike.Radius>0;
        }

        // Compare against the loaded hull's actual rake and yard spans.
        // The same axes also drive the wash on a foundering ship.
        internal static float DistanceSquared(int slice,Vector3 p,out Vector3 grain)
        {
            float best=float.PositiveInfinity;
            Vector3 wood=default;
            void Line(Vector3 a,Vector3 b)
            {
                var span=b-a;
                if(span.sqrMagnitude<.01f)return;
                float along=Mathf.Clamp01(Vector3.Dot(p-a,span)/span.sqrMagnitude);
                float gap=(p-(a+along*span)).sqrMagnitude;
                if(gap>=best)return;
                best=gap;
                wood=span;
            }
            foreach(var spar in FleetSpars.On(slice))
            {
                Line(spar.Foot,spar.Head);
                var y=spar.Yard;
                if(y.x>0)Line(new(-y.x,y.y,y.z+.26f*y.x),new(y.x,y.y,y.z-.26f*y.x));
            }
            grain=wood.normalized;
            return best;
        }
    }

    public sealed partial class GunEffects
    {
        Color sailColour;
        Vector3 sparGrain,sparWind;

        // The battery has already resolved this hit. Find a nearby spar or
        // cloth swatch for the debris only, without casting another shot.
        internal SparStrike ShotImpact(DeckSession deck,DeckView view,in GunBattery.State shot,bool fromNavy)
        {
            Impact(shot.Position,shot.Velocity,shot.Impact,shot.Normal);
            bool cloth=impact==GunCycle.Impact.Canvas;
            if(!cloth && impact!=GunCycle.Impact.Spar)return default;
            float best=float.PositiveInfinity;
            SparStrike hit=default;
            var range=deck.Range;
            void Rig(int slot,Pose pose,int slice)
            {
                var inverse=Quaternion.Inverse(pose.rotation);
                var p=inverse*(contact-pose.position);
                if(!cloth && p.y<2.35f)return; // Keep the small chips on deck fittings.
                float gap=SparStrike.DistanceSquared(slice,p,out var wood);
                if(gap>=best)return;
                best=gap;
                hit=new SparStrike(slot,p,inverse*normal,wood);
                if(!cloth)sparGrain=pose.rotation*wood;
            }

            if(fromNavy)
                Rig(-1,range.JackalHull.ImpactPose(shot.ImpactTime,deck.Sea),FleetWater.Player(deck.PirateTier));
            else for(int i=0;i<range.Brigs.Length;i++)
            {
                ref var ship=ref range.Brigs[i];
                if(ship.Visible(shot.ImpactTime)) Rig(i,ship.At(shot.ImpactTime),FleetWater.Navy(ship));
            }
            if(!cloth)
            {
                if(best<=2.25f)return hit;
                sparGrain=Vector3.zero;
                return default;
            }
            if(fromNavy && deck.OnJackal) sailColour=Ivory*view.JackalCloth(hit.Point.z);
            else
            {
                var rig=fromNavy ? view.FittedModel?.Rig :
                    best<float.PositiveInfinity ? range.Ships[hit.Slot]?.Rig : null;
                if(rig!=null)sailColour=rig.SailColour(hit.Point);
            }
            return default;
        }

        internal void Graze(Ocean.Frame sea, in SparStrike hit,Vector3 velocity)
        {
            Impact(sea.ToWorld(hit.Point),velocity,GunCycle.Impact.Spar,sea.Rotation*hit.Normal);
            sparGrain=sea.Rotation*hit.Grain;
        }

        // Follow the loose yarn back to its parent strip. A thin facing
        // ribbon keeps its width on a turn, with a taper at the free end.
        void Fray(Vector3 root,Vector3 along,Vector3 curl,float phase,float length,float width,Color dye,float opacity)
        {
            const int steps=8;
            var point=root;
            for(int j=0;j<=steps;j++)
            {
                float u=j*(1f/steps);
                float swing=phase+u*6.8f;
                float s=Mathf.Sin(swing)*(.36f+.52f*u);
                var dir=(along+curl*s).normalized;
                if(j>0)point+=dir*(length/steps);
                var normal=right*Vector3.Dot(up,dir)-up*Vector3.Dot(right,dir);
                var edge=normal.normalized*(width*(1-.77f*u));
                var tint=dye*(.9f+.23f*Mathf.Cos(swing));
                tint.a=opacity;
                int n=vertices.Count;
                vertices.Add(point-edge); vertices.Add(point+edge);
                uv.Add(new(-1,1.16f*u-.49f,17)); uv.Add(new(1,1.16f*u-.49f,17));
                colors.Add(tint); colors.Add(tint);
                if(j==0)continue;
                indices.Add(n-2); indices.Add(n-1); indices.Add(n);
                indices.Add(n); indices.Add(n-1); indices.Add(n+1);
            }
        }

        void RakeSpar(float t,float seconds,float distance)
        {
            // Long splinters open in the direction of the timber. Short
            // chips take more of the ball's momentum and slow down faster.
            float range=Mathf.InverseLerp(9,56,distance);
            var grain=sparGrain;
            var outwards=Vector3.ProjectOnPlane(normal,grain);
            if(outwards.sqrMagnitude<.01f)outwards=Vector3.Cross(grain,Mathf.Abs(grain.y)<.8f ? Vector3.up : Vector3.right);
            outwards.Normalize();
            var side=Vector3.Cross(grain,outwards);
            var wind=sparWind;
            float strength=Mathf.Lerp(.61f,1,Mathf.Clamp01(incoming.magnitude/GunCycle.Speed));
            float hard=(1-Mathf.Exp(-.59f*t))/.59f;
            float soft=(1-Mathf.Exp(-3.24f*t))/3.24f;
            for(int i=0;i<32;i++)
            {
                bool longChip=i<8,cord=i>=8 && i<12;
                float life=longChip || cord ? 1.47f+.61f*Rand(261+i) : .52f+.49f*Rand(381+i);
                if(t>=life)continue;
                float fade=Mathf.Min(1,(life-t)*3.8f);
                float sign=i%2==0 ? 1 : -1;
                float radial=(Rand(i+18)-.5f)*2;
                var v=side*(radial*6.8f)+outwards*(.88f+3.3f*Rand(i+215))
                    +grain*(sign*(1.1f+3.4f*Rand(i+312)))+Vector3.up*1.84f;
                if(i>=12 && i%3==1)v+=incoming*.075f;
                float carry=longChip ? hard : soft;
                float drag=longChip ? .59f : 3.24f;
                var p=contact+v*(strength*carry)+(wind+Vector3.down*(9.81f/drag))*(t-carry);
                float y=p.y-Ocean.Level;
                if(Ocean.RiseAbove(p,seconds,y)>y) continue;
                float a=Rand(i+110)*6.28f;
                var cross=outwards*Mathf.Cos(a)+side*Mathf.Sin(a);
                float spin=sign*t*(3.6f+7*Rand(i+52))+(longChip ? .15f : a);
                var axis=grain*Mathf.Cos(spin)+cross*Mathf.Sin(spin);
                var edge=cross*Mathf.Cos(spin)-grain*Mathf.Sin(spin);
                if(cord)
                {
                    // Fragments of tarred lashing with pale unwound ends.
                    var hemp=Color.Lerp(new(.08f,.043f,.018f),new(.51f,.266f,.089f),Rand(i+59));
                    float width=.016f+.016f*range;
                    Fray(p,axis,edge,spin,.32f+.49f*Rand(i+138),width,hemp,fade);
                    Fray(p,-axis+edge*.47f,edge,a+1.7f*spin,.27f,width*.58f,hemp*1.68f,fade);
                    Fray(p,-axis-edge*.34f,edge,a-1.5f*spin,.21f,width*.5f,hemp*1.37f,fade);
                    continue;
                }
                var wood=Color.Lerp(new(.195f,.059f,.017f),new(1.19f,.76f,.31f),Rand(i+62));
                float length=(longChip ? .27f+.31f*Rand(i+157) : .047f+.093f*Rand(i+171))*(1+.48f*range);
                Chip(p,axis*length,edge,(longChip ? .041f : .017f)*(1+.73f*range),wood,fade,true);
                if(longChip && t<.58f)
                {
                    var dust=contact+v*(.53f*soft)+wind*(t-soft);
                    Puff(dust,.097f+soft*1.47f+t*.66f,Color.Lerp(wood,Ivory,.36f),.54f*(1-t/.58f),8+i%6);
                }
            }
        }
    }
}
