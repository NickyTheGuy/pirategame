using UnityEngine;

namespace PirateGame
{
    internal sealed partial class HandToolMesh
    {
        static Mesh compass,needle;
        internal static Mesh Compass
        {
            get
            {
                if(!compass) compass=new HandToolMesh().CompassCase();
                return compass;
            }
        }

        internal static Mesh Needle
        {
            get
            {
                if(!needle) needle=new HandToolMesh().CompassNeedle();
                return needle;
            }
        }

        // Both meshes pivot about the centre of the dial. Local +Z is north.
        Mesh CompassCase()
        {
            // Zero alpha selects a matte finish in Flintlock, without wood grain.
            Color ivory=new(.98f,.85f,.61f,0),ink=new(.014f,.026f,.032f,0);
            Begin(Vector3.zero,Vector3.up,48,-.015f);
            Turn(-.015f,.057f,bronze);
            Turn(-.013f,.064f,brass);
            Turn(-.01f,.068f,gold);
            Turn(-.007f,.068f,brass);
            Turn(-.006f,.066f,bronze);
            Turn(.007f,.066f,brass);
            Turn(.009f,.069f,bronze);
            Turn(.014f,.069f,brass);
            Turn(.016f,.067f,gold);
            Turn(.016f,.064f,brass);
            Turn(.015f,.063f,bronze);
            Turn(.016f,.062f,gold);
            Turn(.014f,.059f,brass);
            Turn(.009f,.058f,bronze);
            Turn(.008f,.057f,gold);
            Turn(.008f,.056f,ink);
            Turn(.008f,.051f,ivory);
            Turn(.008f,.0503f,ink);
            Turn(.008f,.036f,ivory);
            Turn(.008f,.035f,ink);
            Turn(.008f,.033f,ivory);
            Turn(.008f,.0324f,ink);
            Turn(.008f,0,ivory);
            CompassDial(ink);

            // Brass bow and stem on the wrist side.
            Begin(Vector3.zero,Vector3.back,12,.063f,.007f);
            Turn(.07f,.007f,brass);
            Turn(.071f,.008f,gold);
            Turn(.075f,.006f,brass);
            Turn(.075f,0,bronze);
            Begin(.083f*Vector3.back,Vector3.up,20,0,.012f);
            for(int i=1;i<=8;i++)
            {
                float angle=i*Mathf.PI/4;
                Turn(.002f*Mathf.Sin(angle),.010f+.002f*Mathf.Cos(angle),brass);
            }

            // A turned wooden grip seated in two brass brackets under the case.
            var grip=.034f*Vector3.down;
            Begin(grip,Vector3.forward,16,-.046f);
            Turn(-.046f,.014f,bronze);
            Turn(-.044f,.016f,gold);
            Turn(-.037f,.016f,brass);
            Turn(-.035f,.016f,bronze);
            Turn(.035f,.016f,wood);
            Turn(.037f,.016f,bronze);
            Turn(.044f,.016f,brass);
            Turn(.046f,.014f,gold);
            Turn(.046f,0,bronze);
            for(int sign=-1;sign<=1;sign+=2)
            {
                Begin(sign*.036f*Vector3.forward,Vector3.up,12,-.026f,.011f);
                Turn(-.017f,.011f,brass);
                Turn(-.014f,.014f,bronze);
            }
            return FinishMesh("Mariner's compass");
        }

        void Stroke(Vector3 a,Vector3 b,float width,Color paint)
        {
            var side=Vector3.Cross(Vector3.up,b-a).normalized*(width*.5f);
            int j=vertices.Count;
            Vertex(a-side,Vector3.up,paint);
            Vertex(b-side,Vector3.up,paint);
            Vertex(b+side,Vector3.up,paint);
            Vertex(a+side,Vector3.up,paint);
            Face(j,j+1,j+2);
            Face(j,j+2,j+3);
        }

        void Facet(Vector3 a,Vector3 b,Vector3 c,Color paint)
        {
            var normal=Vector3.Cross(b-a,c-a).normalized;
            int j=vertices.Count;
            Vertex(a,normal,paint);
            Vertex(b,normal,paint);
            Vertex(c,normal,paint);
            Face(j,j+1,j+2);
        }

        void CompassDial(Color ink)
        {
            var centre=.0082f*Vector3.up;
            for(int i=0;i<72;i++)
            {
                var dir=Radial(i*Mathf.PI/36);
                bool major=i%3==0;
                Stroke(centre+dir*(major ? .051f : .053f),centre+dir*.056f,
                    major ? .0016f : .0008f,ink);
            }

            // Alternate ink and ochre halves around the sixteen winds.
            Color ochre=new(.55f,.255f,.042f,0),blue=new(.04f,.147f,.18f,0);
            for(int i=0;i<16;i++)
            {
                var dir=Radial(i*Mathf.PI/8);
                var tip=centre+dir*(i%4==0 ? .031f : i%2==0 ? .026f : .018f);
                var corner=.012f*Radial((i+.5f)*Mathf.PI/8);
                var other=.012f*Radial((i-.5f)*Mathf.PI/8);
                Facet(centre,centre+other,tip,i%2==0 ? ink : blue);
                Facet(centre,tip,centre+corner,ochre);

                // Small lozenges between the cardinal letters.
                if(i%4!=2) continue;
                var middle=centre+dir*.043f;
                var side=.003f*Vector3.Cross(Vector3.up,dir);
                Facet(middle-dir*.005f,middle-side,middle+dir*.005f,ink);
                Facet(middle-dir*.005f,middle+dir*.005f,middle+side,ochre);
            }

            // Upright lettering in millimetres, with square ends at the joins.
            void Letter(float x,float z,params Vector2[] points)
            {
                Vector3 At(Vector2 p)=>centre+.001f*new Vector3(x+p.x,0,z+p.y);
                for(int i=1;i<points.Length;i++)
                {
                    var a=At(points[i-1]);
                    var b=At(points[i]);
                    var cap=.001f*(b-a).normalized;
                    Stroke(a-cap,b+cap,.0022f,ink);
                }
            }
            Letter(0,43.5f,new(-4,-5),new(-4,5),new(4,-5),new(4,5));
            Letter(43.5f,0,new(3.5f,5),new(-3.5f,5),new(-3.5f,-5),new(3.5f,-5));
            Letter(43.5f,0,new(-3.5f,0),new(2.5f,0));
            Letter(0,-43.5f,new(3.5f,5),new(-2,5),new(-4,3),new(-4,2),
                new(-2,0),new(2,0),new(4,-2),new(4,-3),new(2,-5),new(-3.5f,-5));
            Letter(-43.5f,0,new(-5,5),new(-2.5f,-5),new(0,1),new(2.5f,-5),new(5,5));
        }

        Mesh CompassNeedle()
        {
            // Folded enamel and steel above a blued edge. The points clear
            // the inner edge of the lettering throughout the full rotation.
            var centre=.0096f*Vector3.up;
            var ridge=centre+.003f*Vector3.up;
            var side=.007f*Vector3.right;
            for(int sign=-1;sign<=1;sign+=2)
            {
                bool north=sign>0;
                var tip=centre+sign*.037f*Vector3.forward;
                var right=centre+sign*side;
                var left=centre-sign*side;
                Facet(ridge,left,tip,north ? new Color(1,.018f,.007f,0) : new Color(.86f,.91f,.94f));
                Facet(ridge,tip,right,north ? new Color(.63f,.004f,.003f,0) : new Color(.32f,.45f,.56f));
                var basePoint=centre-.0006f*Vector3.up;
                var edge=basePoint+sign*.0373f*Vector3.forward;
                var lip=sign*side*1.17f;
                Facet(left,basePoint-lip,edge,iron);
                Facet(left,edge,tip,iron);
                Facet(right,tip,edge,iron);
                Facet(right,edge,basePoint+lip,iron);
            }
            Begin(Vector3.zero,Vector3.up,20,.008f,.0075f);
            Turn(.012f,.0075f,bronze);
            Turn(.014f,.006f,gold);
            Turn(.014f,.004f,brass);
            Turn(.015f,.003f,iron);
            Turn(.015f,0,gold);
            return FinishMesh("Compass needle");
        }
    }
}
