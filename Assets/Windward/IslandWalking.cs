using UnityEngine;
using UnityEngine.InputSystem;

namespace PirateGame
{
    internal sealed partial class WindwardMap
    {
        bool walking;
        float feet,verticalSpeed,eyeHeight,stride,oldNearClip;
        Vector2 walkVelocity,walkResidual;
        const float WalkEye=1.66f,PlayerRadius=.32f;

        // Mesh profiles in the same order as the island palette. FBX converts
        // Blender's horizontal X,Y into Unity -X,-Z before chart yaw.
        static readonly float[] TrunkRadii={.313f,.340f,.224f,.387f,.138f,.304f,.334f,.253f,.487f,.226f};
        static readonly float[] Lean={.07f,-.04f,.26f,-.025f,.08f,-.3f,.11f,-.1f,.04f,.34f};
        static readonly float[] PalmHeights={8,4.4f,6.6f,11.6f,3.3f,5.6f,7.2f,8.8f,10.2f,12.8f};
        static Vector2 PalmAxis(int model,float height)
        {
            float u=Mathf.Clamp01(height/PalmHeights[model]);
            float s=Mathf.Sin(Mathf.PI*u),b=Mathf.Sin(2*Mathf.PI*u);
            return model switch {
                1=>new Vector2(.35f*u,.18f*s),
                2=>new Vector2(4.2f*u+.8f*s,.36f*s),
                3=>new Vector2(.6f*u-.63f*s,.09f*b),
                4=>new Vector2(.65f*u,.12f*s),
                5=>new Vector2(1.75f*u-.125f*s,.34f*b),
                6=>new Vector2(3.1f*u+1.65f*s,.42f*s),
                7=>new Vector2(.8f*u-1.1f*s,.27f*b),
                8=>new Vector2(4.6f*u-.9f*s,.48f*u*u),
                9=>new Vector2(.2f*u,.23f*b),
                _=>new Vector2(1.6f*u-.27f*b,.19f*Mathf.Sin(6.4f*u))
            };
        }

        // Project the body-height portion of the trunk into the walking plane.
        // Closest-point tests give sliding contact even at chart cell boundaries.
        bool ResolveTrees(ref Vector2 p)
        {
            int x=(int)(p.x/Cell),z=(int)(p.y/Cell);
            bool hit=false;
            for(int j=z-1;j<=z+1;j++)for(int i=x-1;i<=x+1;i++)
            {
                if(!forest.TryGetValue(Square(i,j),out var trees))continue;
                foreach(var tree in trees)
                {
                    Vector2 basePoint=new(tree.point.x,tree.point.z);
                    if((p-basePoint).sqrMagnitude>36)continue;
                    int type=tree.type;
                    float scale=tree.scale;
                    float angle=tree.yaw*Mathf.Deg2Rad;
                    float c=Mathf.Cos(angle),s=Mathf.Sin(angle);
                    float radius=PlayerRadius+scale*(type<10?TrunkRadii[type]*1.53f:.29f);
                    Vector2 a=basePoint;
                    int segments=type<10?1:3;
                    for(int k=1;k<=segments;k++)
                    {
                        Vector2 offset=type<10?new Vector2(Lean[type]*1.52f,0):
                            PalmAxis(type-10,k*1.98f/(scale*segments))*scale;
                        Vector2 b=basePoint+new Vector2(-c*offset.x-s*offset.y,s*offset.x-c*offset.y);
                        Vector2 axis=b-a;
                        var nearest=a+axis*Mathf.Clamp01(Vector2.Dot(p-a,axis)/Mathf.Max(.000001f,axis.sqrMagnitude));
                        var diff=p-nearest;
                        if(diff.sqrMagnitude<radius*radius)
                        {
                            p=nearest+(diff.sqrMagnitude<.000001f?Vector2.right:diff.normalized)*(radius+.006f);
                            hit=true;
                        }
                        a=b;
                    }
                }
            }
            return hit;
        }
        bool Walkable(Vector2 p)
        {
            if(!flora||p.x<24||p.y<24||p.x>=East-24||p.y>=North-24)return false;
            float h=Surface(p.x,p.y,out var n);
            return h>.42f&&n.y>=.743f;
        }
        bool SafeFooting(Vector2 p)
        {
            return Walkable(p)&&!ResolveTrees(ref p);
        }
        bool StartWalking(Vector2 target,bool beach)
        {
            if(!flora)return false;
            var s=Stops[stop];
            Vector2 centre=new(s.east,s.north);
            Vector2 spawn=target;
            if(beach||!SafeFooting(target))
            {
                float best=float.PositiveInfinity;
                // Search the real heightfield, including islands with offshore chart centres.
                for(int k=0;k<9500;k++)
                {
                    float r=Mathf.Sqrt(k/9500f)*(beach?s.radius*1.18f:48);
                    float a=k*2.399963f;
                    Vector2 p=target+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r;
                    if(!Walkable(p))continue;
                    float cost=beach?Mathf.Abs(Surface(p.x,p.y,out _)-1.85f)+r/s.radius*.26f:r;
                    if(cost>=best||!SafeFooting(p))continue;
                    best=cost;spawn=p;
                    if(!beach)break;
                }
                if(float.IsInfinity(best))return !beach&&StartWalking(centre,true);
            }
            if(beach)
            {
                Surface(spawn.x,spawn.y,out var normal);
                var uphill=new Vector2(-normal.x,-normal.z);
                if(uphill.sqrMagnitude<.0001f)uphill=centre-spawn;
                yaw=Mathf.Atan2(uphill.x,uphill.y)*Mathf.Rad2Deg;
            }
            walking=true;
            closeView=true;
            eye.nearClipPlane=.055f;
            pitch=beach?4:Mathf.Clamp(pitch,-35,35);
            walkVelocity=walkResidual=Vector2.zero;
            feet=Bed(spawn.x,spawn.y);
            verticalSpeed=stride=0;
            eyeHeight=WalkEye;
            observer=new Vector3(spawn.x,feet+WalkEye,spawn.y);
            return true;
        }
        void StopWalking()
        {
            walking=false;
            eye.nearClipPlane=oldNearClip;
        }
        void LandAtStop()
        {
            var s=Stops[stop];
            if(stop==1)
            {
                yaw=-20;pitch=4;
                StartWalking(new Vector2(13464,19445),false);
            }
            else StartWalking(new Vector2(s.east,s.north),true);
        }
        Vector2 MoveFeet(Vector2 p,Vector2 delta)
        {
            var q=p+delta;
            if(ResolveTrees(ref q))ResolveTrees(ref q);
            if(SafeFooting(q))return q;
            // Slide parallel to a steep bank or the edge of wading depth.
            var x=new Vector2(q.x,p.y);
            var z=new Vector2(p.x,q.y);
            if(SafeFooting(x))return x;
            if(SafeFooting(z))return z;
            return p;
        }
        void CheckIslandWalk()
        {
            int landed=0;
            for(int i=0;i<Stops.Length;i++)
            {
                Visit(i);
                LandAtStop();
                var p=new Vector2(observer.x,observer.z);
                if(walking&&SafeFooting(p)&&Mathf.Abs(observer.y-WalkEye-Bed(p.x,p.y))<.002f)landed++;
            }
            Visit(1);
            int checkedTypes=0;
            var tested=new bool[20];
            foreach(var group in forest.Values)
            {
                foreach(var tree in group)
                {
                    if(tested[tree.type])continue;
                    var centre=new Vector2(tree.point.x,tree.point.z);
                    Vector2 p=centre+Vector2.right*2;
                    if(!SafeFooting(p))continue;
                    for(int k=0;k<45;k++)
                    {
                        p=MoveFeet(p,Vector2.left*.06f);
                        if(!SafeFooting(p))throw new System.Exception("Tree penetration");
                    }
                    if(p.x>centre.x){tested[tree.type]=true;checkedTypes++;}
                }
                if(checkedTypes==20)break;
            }
            Debug.Log($"Walking checks: safe landings {landed}/{Stops.Length}, blocked trunk approaches {checkedTypes}/20");
        }
        void WalkFrame(Keyboard keys)
        {
            float dt=Mathf.Min(Time.unscaledDeltaTime,.1f);
            Vector2 input=new(keys.dKey.ReadValue()-keys.aKey.ReadValue(),keys.wKey.ReadValue()-keys.sKey.ReadValue());
            float a=yaw*Mathf.Deg2Rad;
            Vector2 forward=new(Mathf.Sin(a),Mathf.Cos(a));
            bool crouch=keys.ctrlKey.isPressed;
            speed=crouch?1.25f:keys.shiftKey.isPressed?5.4f:2.45f;
            var desired=(forward*input.y+new Vector2(forward.y,-forward.x)*input.x).normalized*speed;
            walkVelocity=Vector2.MoveTowards(walkVelocity,desired,dt*22);
            Vector2 p=new(observer.x,observer.z);
            if(keys.spaceKey.wasPressedThisFrame&&!crouch&&feet<=Bed(p.x,p.y)+.012f)verticalSpeed=4.25f;
            int steps=Mathf.Max(1,Mathf.CeilToInt(dt*90));
            float tick=dt/steps;
            for(int k=0;k<steps;k++)
            {
                var shift=walkVelocity*tick+walkResidual;
                var next=MoveFeet(p,shift);
                // Retain sub-millimetre input on the far side of the chart.
                walkResidual=p+shift==next?shift-(next-p):Vector2.zero;
                stride+=(next-p).magnitude*4.1f;
                p=next;
                verticalSpeed-=13*tick;
                feet+=verticalSpeed*tick;
                float floor=Bed(p.x,p.y);
                if(feet<=floor){feet=floor;verticalSpeed=0;}
            }
            eyeHeight=Mathf.MoveTowards(eyeHeight,crouch?1.06f:WalkEye,dt*3);
            float bob=.017f*Mathf.Sin(stride)*Mathf.Clamp01(walkVelocity.magnitude*.5f);
            observer=new Vector3(p.x,feet+eyeHeight+bob,p.y);
        }
    }
}
