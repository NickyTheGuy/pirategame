using UnityEngine;
using static UnityEngine.Mathf;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        // The original timber is the back of the caulking groove. Bring the
        // face forward, roll the edges back into that groove and house each
        // end in its own strake. Nothing crosses from one run to the next.
        internal void Planking(HullCourses courses,DeckJoinery plan)
        {
            var edges=courses.edges;
            int first=0;
            foreach(var run in courses.runs)
            {
                int last=first+2*(run.count-1);
                float height=edges[first+1].y-edges[first].y;
                // Split the very wide solid panels above and between guns
                // into fair courses. Keep the original sills in one piece.
                int cuts=run.moulding || height<.36f ? 1 : Max(2,RoundToInt(height/.222f));
                for(int row=0;row<cuts;row++)
                {
                    int start=first;
                    int phase=RoundToInt(113*edges[first].y+71*row+7*tier);
                    float next=edges[start].z+2.3f+Repeat(phase*.674f,3.7f);
                    for(int i=first+2;i<=last;i+=2)
                    {
                        if(i<last && (run.moulding || edges[i].z<next || edges[last].z-edges[i].z<1.48f))
                            continue;
                        CarveCourse(edges,start,i,row,cuts,phase,run,plan);
                        start=i;
                        phase+=47;
                        next=edges[i].z+4.62f+Repeat(phase*.173f,1.48f);
                    }
                }
                first=last+2;
            }
        }

        static Color32 Wash(Color32 c,float light,float wear=0)
        {
            byte Dye(byte x,float sand)=>(byte)Clamp(x*light+wear*sand,0,255);
            return new Color32(Dye(c.r,1),Dye(c.g,.81f),Dye(c.b,.59f),0);
        }

        void CarveCourse(Vector3[] edges,int start,int end,int row,int cuts,int phase,
            HullCourses.Run run,DeckJoinery plan)
        {
            bool wale=run.moulding;
            float height=(edges[start+1].y-edges[start].y)/cuts;
            float breadth=edges[end].z-edges[start].z;
            bool bead=wale && height<.095f;
            float depth=wale ? (bead ? .025f : .032f) : .019f+.004f*Repeat(.41f*phase,1);
            var outboard=Sign(edges[start].x)*X;
            bool gilt=wale && run.paint.r>178 && run.paint.g>111 && run.paint.b<101;
            float value=wale ? 1 : .93f+.155f*Repeat(phase*.21f,1);
            var c=Wash(run.paint,value,wale ? 0 : 4+3*Repeat(phase*.613f,1));
            var seam=Wash(c,.39f);
            var lower=Wash(c,.74f);
            var upper=Wash(c,1.08f,wale ? 13 : 21);
            var lip=Wash(c,1.02f,wale ? 6 : 10);
            int steps=bead ? 7 : wale ? 9 : 7;
            // U = 7 + a stable per-board offset. V = 1 + the distance
            // across the board. Both use the existing binary16 UV channel.
            uint stock=(uint)(0x4700+(phase&255));
            float inset=Min(height*.19f,.021f)/height;
            float side=Sign(edges[start].x);
            bool shallow=fleet=='S' && tier<=3;
            float gate=shallow ? plan.Naval.gate : 0;

            Vector3 Arris(int at,float r)
            {
                var p=Vector3.Lerp(edges[at],edges[at+1],(row+r)/cuts);
                // Follow GateLining where it fairs the ends on the three
                // shallow ships. Hide the final few cm inside the gatepost.
                if(shallow && p.y>-.006f && p.y<1.251f && Abs(p.z-gate)<1.12f)
                {
                    float d=Abs(p.z-gate);
                    p.z=gate+Sign(p.z-gate)*(.798f+.264f*(d-.61f));
                    if(wale && d<.8f) p.x=side*(plan.Naval.beam*.5f-.031f);
                }
                return p;
            }

            int previous=-1;
            void Section(Vector3 a,Vector3 b,float lift)
            {
                int first=vertices.Count;
                void Face(float fraction,float relief,Color32 tone)
                {
                    float push=Lerp(-.0015f,depth*relief,lift);
                    uint uv=gilt ? 0x4500u : stock | ((uint)(0x3c00+RoundToInt(height*1024*fraction))<<16);
                    Point(Vector3.Lerp(a,b,fraction)+outboard*push,lift==0 ? seam : tone,uv);
                }
                if(!wale)
                {
                    Face(0,-.055f,seam);
                    Face(inset*.46f,.65f,lower);
                    Face(inset,.88f,c);
                    Face(.52f,1,c);
                    Face(1-inset,.92f,lip);
                    Face(1-inset*.39f,.67f,upper);
                    Face(1,-.055f,seam);
                }
                else if(bead)
                {
                    Face(0,-.07f,seam);
                    Face(.10f,.55f,lower);
                    Face(.26f,.89f,c);
                    Face(.5f,1,c);
                    Face(.74f,.89f,lip);
                    Face(.90f,.55f,upper);
                    Face(1,-.07f,seam);
                }
                else
                {
                    // A projecting lip below the hollow and a rolled cap.
                    Face(0,-.05f,seam);
                    Face(.08f,.66f,lower);
                    Face(.16f,.74f,lip);
                    Face(.24f,.39f,lower);
                    Face(.61f,.52f,c);
                    Face(.74f,.89f,c);
                    Face(.84f,1,lip);
                    Face(.94f,.78f,upper);
                    Face(1,-.05f,seam);
                }
                if(previous>=0)
                    for(int i=0;i<steps-1;i++)
                    {
                        Tri(previous+i,first+i,first+i+1);
                        Tri(first+i+1,previous+i+1,previous+i);
                    }
                previous=first;
            }

            for(int i=start;i<=end;i+=2)
            {
                Vector3 a=Arris(i,0),b=Arris(i,1);
                if(i!=start && i!=end) { Section(a,b,1); continue; }
                int to=i==start ? i+2 : i-2;
                Vector3 next=Arris(to,0),other=Arris(to,1);
                float span=Abs(next.z-a.z);
                float endCut=Min(.29f,(wale ? .021f : .014f)/Max(.001f,span));
                if(i==start) Section(a,b,0);
                Section(Vector3.Lerp(a,next,endCut),Vector3.Lerp(b,other,endCut),1);
                if(i==end) Section(a,b,0);

                // Small inset treenails at a plank end. Seat the head along
                // the compound angle of rake and tumblehome, including bows.
                if(wale || height<.15f || breadth<.65f || span<.14f || a.y<(plan?.Naval?.water ?? -2.25f)-.19f) continue;
                float t=i==start ? .35f : .65f;
                var p=Vector3.Lerp(a,b,t);
                var along=(Vector3.Lerp(next,other,t)-p).normalized;
                var normal=Vector3.Cross(along,b-a).normalized;
                normal*=Sign(Vector3.Dot(normal,outboard));
                p+=along*.112f+outboard*(depth*.96f);
                Round(p-normal*.006f,p+normal*.005f,.018f,.013f,Wash(c,.61f,16),6);
            }
        }
    }
}
