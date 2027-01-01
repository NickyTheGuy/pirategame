using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        internal readonly List<LightOpening> openings=new();
        int afterLights;

        // These three cabins sit below the weather deck and forward of the
        // raised transom. Place the sidelights between the actual hold fittings.
        void HoldLights()
        {
            (float x,float z,float slope)=fleet=='S' ? (3.557f,-10.253f,.125f) :
                tier==3 ? (3.005f,-7.105f,.098f) : (3.575f,-8.212f,.101f);
            for(int sign=-1;sign<=1;sign+=2)
            {
                var across=(Z*sign+X*slope).normalized;
                var centre=new Vector3(sign*x,-.71f,z);
                SternLight(centre,across,.83f,.63f,.124f,.22f);
                var sill=centre-Y*.328f;
                Beam(sill-across*.46f,sill+across*.46f,.175f,.068f,Walnut,.014f);
            }
        }

        Vector3 LightRun(Vector3 p,Vector3 outward)
        {
            bool side=Abs(outward.x)>.1f;
            if(fleet=='P' && tier==1) return -outward*.25f;
            if(fleet=='B' && tier<=3)
            {
                float depth=side ? (tier==3 ? .58f : .36f) :
                    tier==1 ? (exhibitBow ? .459f : .225f) : .31f;
                return -outward*depth;
            }
            var shape=fleet=='P' ? FreebooterCounters[tier-1] :
                fleet=='B' ? AdmiraltyCounters[tier-1] : ArmadaCounters[tier-1];
            if(!side)
            {
                if(fleet=='S' && tier<=3)
                {
                    // The carved crown bows out from the wheel deck. Seat
                    // each interior bead on the back of that curved timber.
                    float u=p.x/(shape.beam*1.025f);
                    float curve=tier==1 ? .056f : tier==2 ? .096f : .151f;
                    return Z*(shape.aft+.009f-curve*(1-u*u)-p.z);
                }
                return Z*(shape.aft+(fleet=='B' ? .121f : .193f)-p.z);
            }
            if(p.y<0 && (fleet=='P' || fleet=='S' && tier==3))
            {
                float inner=fleet=='S' ? 2.641f : tier==3 ? 2.482f : 3.035f;
                return X*(Sign(p.x)*inner-p.x);
            }

            // The first side panes on the frigates start behind the transom.
            // Return the entire bay slightly forward into the solid quarter.
            float forward=fleet=='B' ? .52f : fleet=='S' && tier>=7 ? .144f : 0;
            // At the forward end of the larger galleries the captain's
            // bulkhead is closer than the projecting bay. Fan the upper
            // reveals gently aft to keep their mouths inside the room.
            if(tier>=7 && p.y>0)
            {
                float d=p.z-shape.aft;
                if(fleet=='B') forward-=.308f*Clamp01((d-.6f)/1.85f);
                if(fleet=='S') forward-=.51f*Clamp01((d-.6f)/2.3f);
            }
            float waist=fleet=='P' || (fleet=='S' && tier<=4) ? 0 : tier>=8 ? 4.88f : 2.44f;
            float beam=shape.Width(p.z-shape.aft+forward,p.y+waist,fleet=='P');
            float lining=fleet=='P' && tier<9 ? .238f : .282f;
            return new Vector3(Sign(p.x)*(beam-lining)-p.x,0,forward);
        }

        void Reveal(Vector3 centre,Vector3[] rim,Vector3 outward)
        {
            var run=LightRun(centre,outward);
            var direction=run.normalized;
            int start=vertices.Count;
            int size=rim.Length;
            var mouth=new Vector3[size];
            for(int i=0;i<size;i++)
            {
                mouth[i]=rim[i]+rise*Y;
                Point(rim[i],Pitch,0x4200);
            }
            // Line the cut with oak and roll a narrow bead back onto the
            // interior planking. All vertices follow the same cutting planes.
            void Course(float scale,float depth,Color32 colour)
            {
                for(int i=0;i<size;i++)
                {
                    var p=centre+scale*(rim[i]-centre)+run+depth*direction;
                    Point(p,colour,0x4200);
                }
                Strip(vertices.Count-size*2,size);
            }
            Course(1,-.019f,Oak);
            Course(.994f,0,Walnut);
            float width=(rim[1]-rim[0]).magnitude;
            float border=Min(.106f,.048f/width);
            Course(1+border,.006f,Honey);
            Course(1+2*border,-.002f,Oak);
            Course(1+2*border,-.044f,Walnut);
            float outside=fleet=='B' && tier>=6 && Abs(outward.x)<.1f ? .225f : .047f;
            openings.Add(new LightOpening(mouth,centre+rise*Y,run+direction*.061f,outside));
        }
    }
}
