using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        static readonly Color32 Mahogany=new(114,57,34,0), SkyGlass=new(140,178,177,0);

        // The fitted stern is opaque. Line the inner lights up with the
        // exterior gallery's stations, omitting bays beyond the bulkheads.
        void SternLights(Vector3 aft,float half,float ceiling)
        {
            (int count,float pitch)=fleet switch {
                'B'=>tier switch {4=>(1,.976f),5=>(2,.971f),6=>(3,.899f),
                    7=>(4,.913f),8=>(5,.909f),_=>(6,.988f)},
                'S'=>tier switch {4=>(2,1.315f),5=>(3,1.244f),6=>(3,1.007f),
                    7=>(2,1.495f),8=>(3,1.31f),_=>(5,1.206f)},
                _=>tier switch {5=>(3,.978f),6=>(1,1.131f),7=>(2,.820f),8=>(5,.676f),_=>(5,.843f)}
            };
            float top=fleet=='P' ? 1.895f : fleet=='B' ? 1.73f : tier<7 ? 1.625f : 1.852f;
            for(int i=0;i<count;i++)
            {
                float x=pitch*(i-(count-1)*.5f);
                float width=Mathf.Min(.85f*pitch,2*(half-Mathf.Abs(x)-.136f));
                if(width<.35f) continue;
                LightFrame(aft+X*x+.051f*Z+.86f*Y,width,top-.86f);
            }
            var sill=aft+.104f*Z+.827f*Y;
            var extent=X*(half-.097f);
            Beam(sill-extent,sill+extent,.17f,.066f,Honey,.013f);
            Lantern(aft+.14f*Z+Y*(ceiling-.326f));
        }

        // Build a rebated surround with separate lights between the bars.
        // The arched head is swept as one ribbon so no mitre ends poke out.
        void LightFrame(Vector3 basePoint,float width,float height)
        {
            float half=width*.5f;
            float curve=Mathf.Min(height*.18f,tier<6 ? .025f : fleet=='B' ? .068f : fleet=='S' ? .131f : .098f);
            float spring=height-curve;
            var origin=basePoint+.021f*Z;
            var head=origin+Y*spring;
            var cheek=(half-.027f)*X;
            Beam(origin-cheek,head-cheek,.054f,.082f,Oak,.009f);
            Beam(origin+cheek,head+cheek,.054f,.082f,Oak,.009f);
            Beam(origin-X*half,origin+X*half,.086f,.081f,Oak);
            float right=half-.054f;
            float y0=.041f;
            float y1=spring-.031f;
            int cols=width<.51f ? 2 : Mathf.Clamp(Mathf.RoundToInt(width/.217f),3,8);
            int rows=height<.82f ? 3 : 4;
            var pane=origin-.01f*Z;
            float dx=right*2/cols,dy=(y1-y0)/rows;
            for(int i=0;i<cols;i++)
            {
                float x=-right+i*dx;
                for(int j=0;j<rows;j++)
                {
                    var colour=j==rows-1 ? SkyGlass : Glass;
                    Box(pane+X*(x+dx*.5f)+Y*(y0+(j+.5f)*dy),dx-.003f,dy-.003f,.017f,colour,.003f);
                }
                if(i>0) Beam(origin+x*X+Y*y0,origin+x*X+Y*y1,.019f,.048f,Pitch,.003f);
            }
            for(int j=1;j<rows;j++)
            {
                var p=origin+Y*(y0+j*dy);
                Beam(p-X*right,p+X*right,.043f,.017f,Walnut,.003f);
            }
            Beam(head-X*right,head+X*right,.062f,.065f,Oak);
            // A painted tympanum, with a pierced fan picked out in brass.
            int first=vertices.Count;
            var centre=head+.006f*Z;
            Point(centre,paint);
            Vector3 Arc(float x)=>centre+x*cheek+Y*(curve*(1-x*x));
            const int arch=28;
            for(int i=0;i<=arch;i++)
            {
                Point(Arc(2f*i/arch-1),paint);
                if(i>0) Tri(first,first+i,first+i+1);
            }
            if(tier>=7)
            {
                for(int i=-2;i<=2;i++)
                    Round(centre+.011f*Z,Arc(i*.349f)+.011f*Z,.013f,.007f,trim,6);
            }
            int start=vertices.Count;
            for(int i=0;i<=arch;i++)
            {
                var p=Arc(2f*i/arch-1);
                int k=vertices.Count;
                Point(p-.033f*Y-.04f*Z,Oak,0x3c00);
                Point(p-.033f*Y+.029f*Z,Oak,0x3c00);
                Point(p-.019f*Y+.046f*Z,trim);
                Point(p+.019f*Y+.046f*Z,trim);
                Point(p+.033f*Y+.03f*Z,Honey,0x3c00);
                Point(p+.033f*Y-.04f*Z,Oak,0x3c00);
                if(i==0) Cap(start,6);
                else Strip(k-6,6);
            }
            Cap(vertices.Count-6,6);
            // Narrow painted fillets on both sides of the glazing.
            for(int sign=-1;sign<=1;sign+=2)
            {
                var startPoint=origin+sign*cheek+.042f*Z;
                Beam(startPoint,startPoint+Y*spring,.022f,.019f,trim,.006f);
                Beam(startPoint-.026f*Z,startPoint-.026f*Z+.087f*Y,.078f,.081f,paint);
            }
        }

        void Field(Vector3 p,float w,float h,bool emblem)
        {
            // Recessed centre between the stiles, with a raised inner bead.
            if(w<.136f) return;
            // Step the moulding down into a recessed field. The mitres
            // share their corners, even on the very narrow quarter lights.
            int first=vertices.Count;
            void Frame(float inset,float z,Color32 dye)
            {
                var u=X*(w*.5f-inset);
                var v=Y*(h*.5f-inset);
                var at=p+Z*z;
                // All rings share a grain axis, avoiding a material change within a mitre.
                const uint uv=0x4000;
                int k=vertices.Count;
                Point(at-u-v,dye,uv); Point(at+u-v,dye,uv);
                Point(at+u+v,dye,uv); Point(at-u+v,dye,uv);
                if(k>first) Strip(k-4,4);
            }
            Frame(0,-.013f,paint);
            Frame(0,.014f,paint);
            Frame(.009f,.023f,paint);
            Frame(.019f,.027f,paint);
            Frame(.026f,.039f,trim);
            Frame(.034f,.04f,trim);
            Frame(.041f,.031f,Walnut);
            Frame(.048f,.026f,Pitch);
            Frame(.057f,.035f,Walnut);
            Frame(.062f,.041f,Walnut);
            Cap(vertices.Count-4,4);
            if(emblem) Badge(p+.042f*Z,Mathf.Min(h*.358f,(w-.09f)*.39f));
        }
    }
}
