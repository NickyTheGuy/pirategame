using UnityEngine;

namespace PirateGame.Shipwright
{
    // Hammocks, clews and lanterns are part of the near hull. None of these
    // fittings adds a light, shadow map, component or per-frame simulation.
    internal sealed partial class DeckCarving
    {
        internal int bunks, lamps, frames;
        static readonly Color32 Wick=new(255,202,98,0), Hemp=new(174,133,79,0);
        void ShipKnee(Vector3 corner,Vector3 along,float length=.48f,float depth=.40f,float width=.14f)
            => Knee(corner,along,length,depth,width);

        void EyeBolt(Vector3 p,Vector3 axis,float radius,Color32 c)
        {
            var right=Vector3.Cross(axis,Y).normalized;
            int start=vertices.Count;
            for(int i=0;i<12;i++)
            {
                float angle=i*(Mathf.PI/6);
                var outwards=right*Mathf.Cos(angle)+Y*Mathf.Sin(angle);
                for(int j=0;j<6;j++)
                {
                    float t=j*(Mathf.PI/3);
                    var n=Mathf.Cos(t)*outwards+Mathf.Sin(t)*axis;
                    Point(p+radius*(outwards+n*.226f),c,Surface(c,Y),n);
                }
                if(i>0) Strip(start+(i-1)*6,6);
            }
            for(int j=0;j<6;j++)
            {
                int a=start+j,b=start+(j+1)%6;
                Tri(a,b,b+66); Tri(b+66,a+66,a);
            }
        }

        // One lookup per group of three beams. Empty bays carry zero
        // intensity. Each deck has a separate row in the material.
        internal readonly Vector4[] glow=new Vector4[3*12];
        void DeckLamp(Vector3 seat,int index,int row)
        {
            CageLamp(seat);
            glow[row*12+index/3]=new Vector4(seat.x,seat.y-.267f,seat.z,1);
        }

        void CageLamp(Vector3 hang)
        {
            lamps++;
            var metal=tier>=5 ? Brass : Iron;
            Vector3 At(float down)=>hang-Y*down;
            void Band(float high,float low,float r,float s,Color32 c,int n=10) =>
                Round(At(high),At(low),r,s,c,n);
            Band(0,.018f,.035f,.027f,Iron);
            EyeBolt(At(.046f),X,.03f,Iron);
            EyeBolt(At(.09f),Z,.03f,metal);
            Band(.114f,.14f,.036f,.038f,Iron);
            Band(.14f,.168f,.039f,.10f,metal);
            Band(.168f,.183f,.102f,.101f,Iron);
            Band(.183f,.35f,.079f,.079f,Wick,8);
            for(int i=0;i<8;i++)
            {
                float a=i*(Mathf.PI*.25f);
                var edge=.083f*(X*Mathf.Cos(a)+Z*Mathf.Sin(a));
                Round(At(.183f)+edge,At(.35f)+edge,.007f,.007f,metal,6);
            }
            Band(.266f,.274f,.09f,.09f,metal);
            Band(.35f,.368f,.098f,.098f,Iron);
            Band(.368f,.385f,.097f,.054f,metal);
            Band(.385f,.404f,.032f,.014f,Brass);
        }

        // The end cords fan out from each suspension ring to the gathered
        // canvas. Fit a sagging sheet directly between the two beam seats.
        void Bunk(Vector3 a,Vector3 b,int seed,bool furled=false)
        {
            bunks++;
            var length=(b-a).magnitude;
            var axis=(b-a)/length;
            var side=Vector3.Cross(Y,axis).normalized;
            float end=Mathf.Min(.55f,length*.157f)/length;
            Color32 duck=(seed%3) switch { 0=>Linen,1=>new(196,169,128,0),_=>new(218,204,167,0) };
            Color32 edging=fleet=='S' ? new(167,64,34,0) : fleet=='B' ? new(41,82,113,0) :
                (seed&1)==0 ? new(70,113,109,0) : new(143,54,44,0);
            var left=a-Y*.099f; var right=b-Y*.099f;
            foreach(var p in new[]{left,right})
            {
                Round(p+.099f*Y,p+.075f*Y,.029f,.018f,Iron);
                EyeBolt(p+.036f*Y,axis,.039f,Iron);
            }
            Vector3 At(float t,float v)
            {
                float curve=4*t*(1-t);
                float w=furled ? .096f : .162f+.161f*curve;
                float drop=furled ? .21f+.115f*curve : .346f+.477f*curve;
                float fold=Mathf.Cos(14*v+2*t+seed)*(.011f+.019f*(1-curve));
                return Vector3.Lerp(a,b,end+t*(1-2*end))+side*(v*w)
                    +Y*(-drop+v*v*(furled ? .114f : .097f+.161f*curve)+fold);
            }
            int rows=furled ? 12 : 24, cuts=furled ? 6 : 14;
            for(int i=0;i<=rows;i++)
            {
                float t=i/(float)rows;
                for(int j=0;j<=cuts;j++)
                {
                    float v=2f*j/cuts-1;
                    var n=Vector3.Cross(axis,At(t,v+.005f)-At(t,v-.005f)).normalized;
                    int k=vertices.Count;
                    var dye=j==1 || j==cuts-1 ? edging : duck;
                    if(furled && (i==2 || i==rows-2 || i==rows/2)) dye=Hemp;
                    Point(At(t,v),dye,0x4640,n);
                    if(i==0 || j==0) continue;
                    Tri(k-cuts-2,k-cuts-1,k); Tri(k,k-1,k-cuts-2);
                }
            }
            // Finish the cloth grid before adding separate bolt ropes.
            // Otherwise the previous-row indices point into the rope caps.
            for(int i=1;i<=rows;i++)
            for(int s=-1;s<=1;s+=2)
                Round(At((i-1f)/rows,s),At(i/(float)rows,s),.011f,.011f,Hemp,5);
            for(int i=0;i<=6;i++)
            {
                float v=(i-3)/3f;
                Round(left,At(0,v),.0075f,.006f,Hemp,5);
                Round(right,At(1,v),.0075f,.006f,Hemp,5);
            }
            if(furled) return;
            // A folded blanket follows the exact grid and diagonal of the
            // canvas below. A straight bedroll pokes through its curved sides.
            int head=(seed&1)==0 ? 4 : rows-9;
            int first=vertices.Count;
            for(int i=0;i<=5;i++)
            for(int j=0;j<=10;j++)
            {
                float t=(head+i)/(float)rows, v=2f*(j+2)/cuts-1;
                var basePoint=At(t,v);
                float loft=.022f+.042f*Mathf.Sin(i*Mathf.PI/5)*(1-v*v);
                var dye=i==1 || i==4 ? edging : Paper;
                int k=vertices.Count;
                Point(basePoint+loft*Y,dye,0x4640);
                if(i==0 || j==0) continue;
                Tri(k-12,k-11,k); Tri(k,k-1,k-12);
            }
            void Fold(int offset,int stride,int count)
            {
                int foot=vertices.Count;
                for(int i=0;i<=count;i++)
                {
                    int k=offset+i*stride;
                    Point(At((head+k/11)/(float)rows,2f*(k%11+2)/cuts-1),Paper,0x4640);
                    if(i==0) continue;
                    Tri(foot+i-1,foot+i,first+k);
                    Tri(first+k,first+k-stride,foot+i-1);
                }
            }
            Fold(0,1,10); Fold(55,1,10);
            Fold(0,11,5); Fold(10,11,5);
        }
    }
}
