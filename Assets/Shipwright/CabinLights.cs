using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        static readonly Color32 Mahogany=new(114,57,34,0), SkyGlass=new(140,178,177,0);

        // A single transverse bulkhead closes against the existing shell.
        // The last board is scribed to the hull instead of cutting through it.
        void Bulkhead(Cabin c,Vector3 face,Vector3 side)
        {
            float h=c.Height;
            float outer=c.Half-.16f;
            float start=c.Door+.077f;
            float span=outer-start;
            int bays=Mathf.Max(1,Mathf.RoundToInt(span/1.24f));
            float pitch=span/bays;
            Vector3 At(float x,float y)=>face+side*x+Y*y;
            void Edge(float y)
            {
                float limit=c.Inside(y)+.036f;
                var a=At(outer,y);
                var b=At(limit,y);
                Point(a-Z*.051f,Mahogany,0x4000);
                Point(b-Z*.051f,Mahogany,0x4000);
                Point(b+Z*.051f,Mahogany,0x4000);
                Point(a+Z*.051f,Mahogany,0x4000);
                if(y>0) Strip(vertices.Count-8,4);
            }
            Edge(0);
            if(c.Hold) { Edge(.7f); Edge(1.6f); }
            Edge(h);
            Beam(At(outer,0),At(outer,h),.12f,.157f,Oak,.016f);
            void Rail(float y,float depth,float height,Color32 colour)=>
                Beam(At(start,y),At(c.Inside(y)+.016f,y),depth,height,colour);
            Rail(.082f,.143f,.164f,Pitch);
            Rail(.167f,.154f,.032f,Oak);
            Rail(.736f,.157f,.083f,Oak);
            Rail(.786f,.161f,.023f,trim);
            Rail(h-.11f,.165f,.174f,paint);
            Rail(h-.20f,.175f,.026f,trim);

            float width=pitch-.156f;
            float lightHeight=Mathf.Min(.891f,h-1.36f);
            float spring=.906f+lightHeight-LightCurve(lightHeight);
            for(int i=0;i<bays;i++)
            {
                float edge=start+i*pitch;
                var p=At(edge+pitch*.5f,0);
                // Short planks meet the sill and head. Never put a solid
                // board behind a light, even on the least ornate ships.
                int count=Mathf.CeilToInt(pitch/.204f);
                float board=pitch/count;
                for(int j=0;j<count;j++)
                {
                    var a=At(edge+board*(j+.5f),0);
                    var shade=j%4==0 ? Walnut : Mahogany;
                    Beam(a,a+Y*.906f,board,.102f,shade,.005f);
                    Beam(a+Y*spring,a+Y*h,board,.102f,shade,.005f);
                }
                for(int k=-1;k<=1;k+=2)
                {
                    var stile=p+side*(k*(width*.5f+.039f));
                    Beam(stile+.906f*Y,stile+spring*Y,.078f,.102f,Mahogany,.004f);
                }
                if(i>0) Beam(At(edge,.18f),At(edge,h-.20f),.085f,.143f,Oak);
                Field(p+.429f*Y+.064f*Z,width,.433f,tier>=6 && i==0);
                Field(p+.429f*Y-.064f*Z,width,.433f,false,inside:true);
                LightFrame(p+Y*.906f,width,lightHeight);
                Box(p+Y*.865f,width+.048f,.082f,.223f,Honey,.016f);
                if(tier>=8)
                    Scroll(At(edge+.069f,1.862f)+Z*.059f,side,pitch-.138f,.084f);
            }
        }

        float LightCurve(float height)=>Mathf.Min(height*.18f,tier<6 ? .025f :
            fleet=='B' ? .068f : fleet=='S' ? .131f : .098f);

        // Build a rebated surround with separate lights between the bars.
        // The arched head is swept as one ribbon so no mitre ends poke out.
        void LightFrame(Vector3 basePoint,float width,float height)
        {
            float half=width*.5f;
            float curve=LightCurve(height);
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
            var bottom=basePoint+Y*y0;
            var top=basePoint+Y*y1;
            var side=X*right;
            Glaze((bottom+top)*.5f,new[]{bottom-side,bottom+side,top+side,top-side});
            float dx=right*2/cols,dy=(y1-y0)/rows;
            for(int i=1;i<cols;i++)
            {
                float x=-right+i*dx;
                Beam(origin+x*X+Y*y0,origin+x*X+Y*y1,.019f,.048f,Pitch,.003f);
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

        void Field(Vector3 p,float w,float h,bool emblem,bool inside=false)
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
                var at=p+Z*(inside ? -z : z);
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
