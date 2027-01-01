using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class DeckCarving
    {
        // Fit the same flights as Freebooters/Body.py, BritishFleet47/Fittings.py
        // and ArmadaFleet/Equipo.py. The original treads remain the walking surface.
        internal void FinishStairs(DeckJoinery plan)
        {
            if(plan.Pirate is PirateHull h)
            {
                if(tier<2) return;
                float start=tier==2 ? -4.788f : tier<6 ? -1.435f : h.length*.029f;
                float run=tier==2 ? 3.277f : tier<6 ? 3.28f : 3.328f;
                Companionway(0,start,start+run,0,PirateWalk.Hold,.6075f);
                foreach(var edge in plan.Edges)
                {
                    bool high=edge.centreGap>0;
                    float length=edge.step ? 1.075f : high ? 3.177f : 2.967f;
                    float side=edge.step ? .862f : high ? .558f : edge.sign>0 ? .545f : .5465f;
                    Companionway(edge.stair,edge.z,edge.z+length*edge.sign,
                        edge.y,edge.y-h.QuarterHeight,side);
                }

                // The heels in Rig.py are vertical castings on raked spars.
                float radius=2.134f*(tier<4 ? .157f : .173f+.009f*tier);
                for(int i=0;i<h.masts.Length;i++)
                {
                    float z=h.masts[i];
                    MastHoop(z,0,radius);
                    if(z>=h.quarter && z<=h.forecastle) continue;
                    float rake=tier==7 ? .137f : i==2 ? .097f : i==0 ? .039f : .017f;
                    MastHoop(z-h.QuarterHeight*rake,h.QuarterHeight,radius);
                }
            }
            else if(plan.Naval is WarshipPlan navy)
            {
                foreach(var stair in navy.stairs)
                    Companionway(stair.x,stair.start,stair.end,stair.top,stair.bottom,.663f);
                if(tier<4) return;
                // Sails.py and Navios.py share the same lower mast sections.
                // Mast boxes refer to the spar at the original model's zero,
                // which is below the open waist on multi-battery hulls.
                float waist=tier>=8 ? 4.88f : fleet=='S' && tier==4 ? 0 : 2.44f;
                float scale=1.42f*Mathf.Pow(navy.length/38f,.45f);
                foreach(var box in navy.waist.boxes)
                {
                    if(box.x!=0 || Mathf.Abs(box.w-1.07f)>.001f) continue;
                    bool mizzen=box.z<-.2f*navy.length,fore=box.z>0;
                    float rake=mizzen ? .081f : fore ? .019f : .039f;
                    float radius=scale*(mizzen ? .241f : fore ? .322f : .369f);
                    MastHoop(box.z-waist*rake,0,radius);
                    if(mizzen || fore) MastHoop(box.z-(waist+2.44f)*rake,2.44f,radius);
                }
            }
        }

        void Companionway(float x,float start,float end,float upper,float lower,float side)
        {
            bool pirate=fleet=='P';
            int steps=pirate ? Mathf.Max(2,Mathf.RoundToInt((upper-lower)/.214f)) : 11;
            float pitch=(end-start)/steps;
            float front=pirate ? Mathf.Abs(pitch)*.5f+.029f : .132f;
            float depth=pirate ? .092f : .086f;
            var half=X*(side-.042f);
            // Rolled hardwood noses wrap the exposed front corners, ending
            // inside the stringers. The final tread is flush with the landing.
            for(int j=1;j<steps;j++)
            {
                float z=start+(j-.5f)*pitch+Mathf.Sign(pitch)*front;
                float y=Mathf.Lerp(upper,lower,j/(float)steps)-(pirate ? .044f : .038f);
                var p=new Vector3(x,y,z);
                Beam(p-half,p+half,.046f,depth,Honey,.018f);
            }
            if(steps<=4) return;
            for(int k=-1;k<=1;k+=2)
            {
                // The two ends are measured from the stair stringer, not the
                // first and last tread. Carry the grip through the end posts.
                var a=new Vector3(x+k*side,upper+(pirate ? .819f : .8f),start);
                var b=new Vector3(x+k*side,lower+(pirate ? .872f : .8f),end);
                var tip=(b-a).normalized*.009f;
                float grip=pirate ? .055f : .062f;
                Round(a-tip,b+tip,grip,grip,Honey,12);
                for(int i=0;i<3;i++)
                {
                    float t=i==1 ? (pirate ? .566f : .48f) : i*.5f;
                    var neck=Vector3.Lerp(a,b,t)-Y*.17f;
                    float r=pirate ? .063f : .053f;
                    Round(neck-Y*.025f,neck+Y*.025f,r,r,Iron,12);
                    Round(neck-Y*.009f,neck+Y*.009f,r+.004f,r+.004f,Brass,12);
                }
            }
        }

        static readonly Vector2[] HoopSection={
            new(0,.91f),new(.09f,.975f),new(.22f,1),new(.34f,1.013f),
            new(.66f,1.013f),new(.78f,1),new(.91f,.975f),new(1,.91f)
        };

        void MastHoop(float z,float y,float radius)
        {
            var foot=new Vector3(0,y+.034f,z);
            Turn(foot,.09f,radius,Iron,HoopSection,24);
            float rim=radius*1.013f+.007f;
            Round(foot+.035f*Y,foot+.055f*Y,rim,rim,Brass,24);
        }
    }
}
