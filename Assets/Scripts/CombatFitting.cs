using System.Collections.Generic;
using PirateGame.Shipwright;
using UnityEngine;
using static PirateGame.CombatMotion;
using static UnityEngine.Mathf;

namespace PirateGame
{
    // Find one continuous roll around the handle for the entire action.
    // An instantaneous best angle can flip the palm when a cut reverses.
    // Score the travel between successive elbow positions as well as the
    // angle at the wrist. Otherwise the arm can flip around a stationary hilt.
    internal sealed partial class CombatStage
    {
        const int Steps=48, Rolls=33;
        readonly Dictionary<(int move,Kind action,float height,int finish),float[,]> fittings=new();

        static float ReadRoll(float[,] fit,int actor,float beat)
        {
            float p=Clamp01(beat)*Steps;
            int i=Min(Steps-1,(int)p);
            float a=fit[actor,i], b=fit[actor,i+1];
            float left=.5f*(b-fit[actor,Max(0,i-1)]);
            float right=.5f*(fit[actor,Min(Steps,i+2)]-a);
            float u=p-i;
            return SmoothStep(a,b,u)+u*(1-u)*((1-u)*left-u*right);
        }

        static float Roll(int i)=>10*(i-16);

        sealed class Fitting
        {
            readonly float[,] cost=new float[Steps+1,Rolls];
            readonly int[,] prev=new int[Steps+1,Rolls];
            readonly Vector3[,] positions=new Vector3[Steps+1,Rolls];
            bool needed,connected;

            static float Intrusion(Vector3 point,Vector3 a,Vector3 b,float radius)
            {
                var span=b-a;
                float t=Clamp01(Vector3.Dot(point-a,span)/Max(.00001f,span.sqrMagnitude));
                float amount=Max(0,radius-(point-a-t*span).magnitude);
                return amount*amount;
            }

            public void Step(int j,CombatActor actor,in CombatMotion.Pose p,bool across,Move move,bool lead)
            {
                if(p.Tool is Weapon.Empty or Weapon.Pistol or Weapon.Bottle || p.Tool==Weapon.Musket && !across)
                {
                    connected=false;
                    // Preserve continuity through an open hand during a swap.
                    for(int i=0;i<Rolls;i++)
                    {
                        prev[j,i]=i;
                        if(j>0) cost[j,i]=cost[j-1,i];
                    }
                    return;
                }
                needed=true;
                var shape=across ? PlayerHand.Wide : CombatActor.HandProfile(p.Tool);
                var grip=actor.Grip;
                var frame=grip.rotation*Quaternion.Euler(90,0,0);
                var center=grip.position;
                if(across)
                {
                    center=actor.StockCentre;
                    frame*=Quaternion.Euler(0,80,0);
                }
                if(p.Air>0)
                {
                    frame=p.Facing*p.Steel.Turn*Quaternion.Euler(90,0,0);
                    center=actor.Rig.PalmAt(true)-frame*HandShape.Load.wrist;
                }
                var toGrip=Quaternion.Inverse(frame)*(center-actor.Shoulder.position);
                var bias=Quaternion.Inverse(frame)*p.Facing*p.Elbow.normalized;
                var offset=Quaternion.Inverse(frame)*p.Facing*ChainOffset;
                var up=Quaternion.Inverse(frame)*Vector3.up;
                var action=move.Action;
                bool swing=CombatActor.LowerElbow(p.Tool,move,lead);
                var face=Quaternion.Inverse(frame)*(actor.Head.position+.05f*Vector3.up-actor.Shoulder.position);
                var chest=Quaternion.Inverse(frame)*(actor.Chest.position-actor.Shoulder.position);
                float upper=(actor.Shoulder.position-actor.Elbow.position).magnitude;
                float lower=actor.Span-upper;
                for(int i=0;i<Rolls;i++)
                {
                    float roll=Roll(i);
                    var q=Quaternion.Euler(0,roll,0);
                    var palm=q*shape.turn*Vector3.up;
                    var wrist=toGrip+q*shape.wrist;
                    var reachLine=wrist-CombatActor.CollarShift(wrist,palm);
                    var axis=reachLine.normalized;
                    var pole=Vector3.ProjectOnPlane(bias,axis).normalized;
                    var biasPlane=.4f*pole-Vector3.ProjectOnPlane(palm,axis);
                    if(action==Kind.Chain) biasPlane+=Vector3.ProjectOnPlane(offset,axis);
                    var bend=biasPlane.normalized;
                    if(swing) bend=JackalRig.Settle(axis,bend,up);
                    float d=Clamp(reachLine.magnitude,.05f,actor.Span*.996f);
                    float along=Clamp((d*d+lower*lower-upper*upper)/(2*d*lower),-1,1);
                    float sine=Sqrt(Max(0,1-along*along));
                    var pivot=wrist-along*lower*axis;
                    bend=JackalRig.ClearHead(axis,bend,face-pivot,sine*lower);
                    var fore=along*axis-sine*bend;
                    float angle=Vector3.Angle(fore,palm);
                    float reach=Max(0,reachLine.magnitude-actor.Span)*1500;
                    // The bow runs farther round the outside of the fist
                    // on the cutlass. Keep the whole curve in the opening.
                    float guard=p.Tool switch {
                        Weapon.Cutlass=>Max(0,Abs(roll-45)-80),
                        Weapon.Rapier=>Max(0,-roll-55),
                        Weapon.Sabre=>Max(0,-roll-20),
                        _=>0
                    };
                    float fold=Max(0,angle-54);
                    var elbow=wrist-lower*fore;
                    positions[j,i]=actor.Shoulder.position+frame*elbow;
                    var pad=wrist+.115f*palm;
                    float contact=Intrusion(face,elbow,wrist,.158f)+Intrusion(face,wrist,pad,.15f)
                        +Intrusion(chest,elbow,wrist,.166f)+Intrusion(chest,wrist,pad,.16f);
                    // A vanishing bias plane would leave the elbow free to
                    // switch sides between two nearby wrist positions.
                    float local=2000000*contact+angle*angle+6*fold*fold+reach*reach+.069f*roll*roll+
                        1700*guard*guard+180000*Pow(Max(0,.33f-biasPlane.magnitude),2)+
                        190*(1-Vector3.Dot(pole,bend));
                    // Prefer a relaxed upper arm, while preserving the raised
                    // hand placements in held blocks and range comparisons.
                    if(swing && action!=Kind.Rally)
                        local+=43000*Pow(Max(0,(frame*elbow).y+.055f),2);
                    float best=float.MaxValue;
                    for(int k=Max(0,i-3);k<=Min(Rolls-1,i+3);k++)
                    {
                        float delta=roll-Roll(k);
                        float travel=!connected ? 0 : (positions[j,i]-positions[j-1,k]).sqrMagnitude;
                        // Avoid switching bend planes to save a few degrees
                        // of wrist turn. Travel is squared distance in metres.
                        float steep=swing ? Max(0,travel-.08f*.08f) : 0;
                        float path=j==0 ? 0 : cost[j-1,k]+3*delta*delta+850000*travel+220000000*steep*steep;
                        if(path<best) { prev[j,i]=k; best=path; }
                    }
                    cost[j,i]=local+best;
                }
                connected=true;
            }

            public void Store(float[,] fit,int row)
            {
                if(!needed) return;
                int k=0;
                for(int i=1;i<Rolls;i++) if(cost[Steps,i]<cost[Steps,k]) k=i;
                for(int j=Steps;j>=0;j--) { fit[row,j]=Roll(k); k=prev[j,k]; }
            }
        }

        float[,] FitHands()
        {
            var key=(Index,Current.Action,Height,Lead.Grade+3*Partner.Grade+9*Third.Grade);
            if(fittings.TryGetValue(key,out var fit)) return fit;
            var lead=new Fitting();
            var partner=new Fitting();
            var third=new Fitting();
            float time=Time;
            for(int j=0;j<=Steps;j++)
            {
                Time=.12f+Current.Seconds*j/Steps;
                Bodies();
                lead.Step(j,Lead,A,A.Tool==Weapon.Musket && CombatActor.Broadside(Current,true),Current,true);
                partner.Step(j,Partner,B,B.Tool==Weapon.Musket && CombatActor.Broadside(Current,false),Current,false);
                third.Step(j,Third,C,C.Tool==Weapon.Musket && CombatActor.Broadside(Current,false),Current,false);
            }
            Time=time;
            fit=new float[3,Steps+1];
            lead.Store(fit,0); partner.Store(fit,1); third.Store(fit,2);
            fittings.Add(key,fit);
            return fit;
        }
    }
}
