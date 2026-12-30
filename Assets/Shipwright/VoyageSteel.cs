using System.Collections.Generic;
using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // The visible decks can lag the two simulation poses differently.
        // Read the nearby *displayed* bodies for the last inches of a guard.
        // These figures are never consulted to resolve a hit or damage.
        internal void Neighbours(VoyageMotion owner,bool navy)
        {
            if(!fight.Bridged) return;
            if(navy)
            {
                var guns=GetComponent<GunView>();
                if(!guns) return;
                int count=Range.Watch[fight.Ship].Length;
                for(int j=0;j<count;j++) owner.See(guns.WatchModel(fight.Ship,j));
                return;
            }
            for(int j=0;j<Watch.Poses.Length;j++)
                if(Watch.Poses[j].Recruit!=0) owner.See(displayHands.Body(j));
            foreach(var player in crew.Values) owner.See(player.Figure?.Rig);
        }
    }
}

namespace PirateGame.Shipwright
{
    internal sealed partial class PirateModel
    {
        internal Vector2 CloseBind(Vector3 right,Vector3 up)
        {
            FindEdge();
            var edgePoint=edgeTip && edgeBase ? Vector3.Lerp(edgeBase.position,edgeTip.position,.47f)-Root.position :
                Root.right*.21f+up*1.34f;
            float side=Mathf.Sign(Vector3.Dot(right,edgePoint));
            float height=Mathf.Clamp(Vector3.Dot(up,edgePoint),1.168f,1.48f);
            return new Vector2(side,height);
        }

        internal void DrawInAxe(TaskAtSea task,float age,float distance)
        {
            if(!edge || !blade || !uniform || !uniform.Held || uniform.Held.family!="Axe" ||
                !DeckSession.Cutting(task) || distance<.1f || distance>=1.19f) return;
            float hit=DeckSession.ContactTime(task);
            float t=Impact.PoseAge(age,hit);
            float check=Ease(t,hit-.29f,hit-.025f)*(1-Ease(t,hit+.056f,hit+.248f));
            float shorten=Mathf.Clamp(1.139f-distance,0,.284f);
            blade.position-=Root.forward*(shorten*check);
        }

        internal void CheckSteel(VoyageMotion body,TaskAtSea action,float age)
        {
            if(!HomeDeck || !HomeDeck.ActionAboard.Bridged) return;
            bool longArm=uniform && !edge && musket && stock && stock.gameObject.activeInHierarchy;
            if(!longArm && !BladeDrawn) return;
            FindEdge();
            if(!edgeTip || !edgeBase) return;
            var grip=longArm ? stock : blade;
            var basePoint=longArm && stockEnd ? stockEnd : edgeBase;
            bool combat=Fighting(action) || action==TaskAtSea.Rise;
            if(body.WatchSteel(grip,basePoint,edgeTip,longArm,action,age,combat) && uniform)
                SeatWatchHands();
        }
    }

    internal sealed partial class VoyageMotion
    {
        readonly struct GuardVolume
        {
            internal readonly Vector3 centre;
            internal readonly float radius;
            internal readonly bool owner;
            internal GuardVolume(Vector3 c,float r,bool self) { centre=c; radius=r; owner=self; }
        }
        readonly List<GuardVolume> limits=new(64);
        float highGuard;
        int guardedAt=-10;
        Quaternion checkedTurn=Quaternion.identity;
        Vector3 checkedShift;
        Transform previousSteel;
        Vector3 lastPosition;
        Quaternion lastTurn;

        internal void See(PirateModel other)
        {
            if(other==null || other==model || !other.Root || !other.Root.gameObject.activeInHierarchy ||
                (other.Root.position-root.position).sqrMagnitude>2.56f*2.56f) return;
            var body=other.Wardrobe?.Motion;
            if(!body || !body.chest) return;
            Surround(body,false);
        }

        void Surround(VoyageMotion body,bool self)
        {
            var up=body.root.up;
            Vector3 cap=body.head.position+up*.062f+body.root.forward*.026f;
            var shoulder=body.chest.position;
            var seat=body.hips.position;
            void Sphere(Vector3 p,float r)=>limits.Add(new GuardVolume(p,r,self));
            Sphere(cap,self ? .167f : .198f);
            Sphere(body.head.position+up*.026f+body.root.forward*.086f,self ? .147f : .166f);
            Sphere(body.neck.position+up*.066f,self ? .146f : .165f);
            Sphere(shoulder,self ? .168f : .202f);
            Sphere(Vector3.Lerp(shoulder,seat,.45f),self ? .157f : .20f);
            Sphere(seat,self ? .151f : .188f);
            if(self) return;
            Sphere(body.map["LeftUpperArm"].position,.116f);
            Sphere(body.map["RightUpperArm"].position,.116f);
            Sphere(body.map["LeftLowerArm"].position,.095f);
            Sphere(body.map["RightLowerArm"].position,.095f);
        }

        int steelAt=-10;
        internal void RememberSteel(Transform grip)
        {
            if(!grip || !root || !root.parent) return;
            var inv=Quaternion.Inverse(root.parent.rotation);
            lastPosition=inv*(grip.position-root.position);
            lastTurn=inv*grip.rotation;
            previousSteel=grip;
            steelAt=Time.frameCount;
            highGuard=0;
            checkedTurn=Quaternion.identity;
            checkedShift=Vector3.zero;
        }

        Quaternion elbowGuard=Quaternion.identity;
        int elbowAt=-10;

        // The approved approach follows its own wrist. Bend that arm
        // as a unit when a moving ally is about to cross the point.
        // Never turn the weapon alone or change the cut's contact pose.
        internal void GuardElbow(PirateModel actor,Transform shoulder,Transform elbow,Transform wrist,
            Transform heel,Transform tip,bool available,float step)
        {
            if(!heel || !tip || !actor.HomeDeck || !actor.HomeDeck.ActionAboard.Bridged || !root) return;
            if(elbowAt!=Time.frameCount-1) elbowGuard=Quaternion.identity;
            elbowAt=Time.frameCount;
            var goal=Quaternion.identity;
            if(available)
            {
                limits.Clear();
                actor.HomeDeck.Neighbours(this,actor.Kit);
                var pivot=Vector3.Lerp(shoulder.position,elbow.position,.73f);
                var from=heel.position-pivot;
                var line=tip.position-heel.position;
                float length=Mathf.Max(.001f,line.sqrMagnitude);
                for(int n=0;n<5;n++)
                {
                    var span=goal*line;
                    var a=pivot+goal*from;
                    float depth=.001f;
                    var by=Vector3.zero;
                    var at=Vector3.zero;
                    foreach(var v in limits)
                    {
                        var closest=a+span*Mathf.Clamp01(Vector3.Dot(v.centre-a,span)/length);
                        var away=closest-v.centre;
                        float keep=v.radius+.086f-away.magnitude;
                        if(keep<=depth) continue;
                        at=closest-pivot;
                        by=away.normalized*keep;
                        depth=keep;
                    }
                    if(depth<=.001f) break;
                    goal=Quaternion.RotateTowards(Quaternion.identity,
                        Quaternion.FromToRotation(at,at+by)*goal,55);
                }
                goal=Quaternion.Inverse(root.rotation)*goal*root.rotation;
            }
            elbowGuard=Quaternion.RotateTowards(elbowGuard,goal,Mathf.Max(.5f,step*(available ? 574 : 496)));
            var change=root.rotation*elbowGuard*Quaternion.Inverse(root.rotation);
            if(Mathf.Abs(change.w)>.999999f) return;
            shoulder.rotation=Quaternion.Slerp(Quaternion.identity,change,.33f)*shoulder.rotation;
            elbow.rotation=Quaternion.Slerp(Quaternion.identity,change,.51f)*elbow.rotation;
            wrist.rotation=Quaternion.Slerp(Quaternion.identity,change,.25f)*wrist.rotation;
        }

        // Ease into a narrower vertical guard when filing past an ally.
        // The same hand stays on the hilt. At a confirmed block, steer
        // about the actual crossing of the two blades instead of the hand.
        internal bool WatchSteel(Transform grip,Transform heel,Transform tip,bool rifle,
            TaskAtSea task,float since,bool combat)
        {
            if(Observer || health.Dead || !grip || !tip.gameObject.activeInHierarchy) return false;
            bool attack=DeckSession.Cutting(task) || DeckSession.Stabbing(task);
            if(draw<.92f || (rifle && (reload>0 || task==TaskAtSea.ButtStrike ||
                shot>=0 && shot<.052f || task==TaskAtSea.Aim && since>.175f)))
            {
                RememberSteel(grip);
                return false;
            }
            var inv=Quaternion.Inverse(root.rotation);
            var deck=root.parent.rotation;
            Vector3 start=grip.position;
            var turn=grip.rotation;
            var a=heel.position;
            var b=tip.position;
            var line=b-a;
            if(line.sqrMagnitude<.0025f) return false;
            limits.Clear();
            if(combat) Surround(this,true);
            if(combat && rifle)
            {
                var arm=map["RightUpperArm"].position;
                limits.Add(new GuardVolume(arm,.136f,true));
                limits.Add(new GuardVolume(map["LeftUpperArm"].position,.12f,true));
            }
            if(combat) model.HomeDeck.Neighbours(this,model.Kit);
            bool continued=previousSteel==grip && steelAt==Time.frameCount-1;
            steelAt=Time.frameCount;
            guardedAt=Time.frameCount;
            float press=model.Contact.Weight;
            float close=0;
            float invLen=1/line.sqrMagnitude;
            foreach(var v in limits)
            {
                if(v.owner) continue;
                var near=a+line*Mathf.Clamp01(Vector3.Dot(v.centre-a,line)*invLen);
                float gap=(near-v.centre).magnitude-v.radius;
                close=Mathf.Max(close,Ramp(.307f,.074f,gap));
            }
            if(!continued) highGuard=0;
            highGuard=Mathf.MoveTowards(highGuard,close,dt*(close>highGuard ? 10 : 4.8f));
            float ready=1;
            if(attack)
            {
                float hit=DeckSession.ContactTime(task);
                ready=Mathf.Max(Ramp(.159f,0,since),Ramp(hit+.048f,hit+.206f,since));
            }
            float gather=ready*highGuard*(1-press);
            var offset=Vector3.zero;
            var delta=Quaternion.identity;
            if(gather>0)
            {
                var upright=root.rotation*(rifle ? new Vector3(-.18f,.92f,.35f) :
                    new Vector3(-.08f,.96f,.27f));
                var q=Quaternion.FromToRotation(line,upright);
                delta=Quaternion.Slerp(Quaternion.identity,q,gather);
                var post=root.position+root.rotation*(rifle ? new Vector3(.166f,1.13f,.265f) :
                    new Vector3(.209f,1.231f,.279f));
                offset=Vector3.ClampMagnitude(post-start,.22f)*gather;
            }
            var anchor=model.Contact.Fresh ? model.Contact.Point : start;
            bool pinned=model.Contact.Fresh;
            // Preserve release continuity while the guard or a retreat
            // moves clear. Do not delay the next committed contact.
            if(continued && !pinned && combat)
            {
                float speed=attack ? 1320 : 565;
                var previous=root.rotation*checkedTurn*inv;
                delta=Quaternion.RotateTowards(previous,delta,speed*dt);
                offset=Vector3.MoveTowards(root.rotation*checkedShift,offset,dt*(attack ? 2.85f : 1.25f));
            }
            float maxTurn=pinned ? 41 : attack ? 56 : 87;
            for(int pass=0;pass<6;pass++)
            {
                var origin=anchor+offset+delta*(a-anchor);
                var span=delta*line;
                float depth=.0005f;
                Vector3 at=default,away=default;
                foreach(var v in limits)
                {
                    var nearest=origin+span*Mathf.Clamp01(Vector3.Dot(v.centre-origin,span)*invLen);
                    var gap=nearest-v.centre;
                    float d=gap.magnitude;
                    float correction=v.radius+.019f-d;
                    if(correction<=depth) continue;
                    depth=correction;
                    at=nearest;
                    away=d>.001f ? gap/d : root.forward;
                }
                if(depth<=.0005f) break;
                var arm=at-anchor-offset;
                var length=arm.magnitude;
                float share=pinned ? 1 : Ramp(.06f,.42f,length)*.89f;
                var move=away*depth;
                if(length>.016f)
                {
                    var steer=Quaternion.FromToRotation(arm,arm+move*share);
                    var q=Quaternion.RotateTowards(Quaternion.identity,steer*delta,maxTurn);
                    move-=q*Quaternion.Inverse(delta)*arm-arm;
                    delta=q;
                }
                if(!pinned) offset=Vector3.ClampMagnitude(offset+move,rifle ? .125f : .166f);
            }
            var point=anchor+offset+delta*(start-anchor);
            // A change of guard can replace the original pose all at once.
            // Limit the actual edge in the deck frame, independently of
            // changes in the underlying pose or in an opponent's bearing.
            if(continued)
            {
                var priorTurn=deck*lastTurn;
                var priorPoint=root.position+deck*lastPosition;
                float speed=attack ? 1275 : rifle ? 517 : 682;
                float pace=attack ? 4.9f : rifle ? 2.85f : 3.55f;
                var aim=Quaternion.RotateTowards(priorTurn,delta*turn,dt*speed);
                if(!pinned)
                {
                    point=Vector3.MoveTowards(priorPoint,point,dt*pace);
                    delta=aim*Quaternion.Inverse(turn);
                }
                else
                {
                    // Share the catch with the hilt if a pivot about the
                    // crossing still leaves the wrist within reach.
                    var adjust=aim*Quaternion.Inverse(delta*turn);
                    var held=anchor+adjust*(point-anchor);
                    if((held-point).sqrMagnitude<.115f*.115f)
                    {
                        point=held;
                        delta=aim*Quaternion.Inverse(turn);
                    }
                }
            }
            lastPosition=Quaternion.Inverse(deck)*(point-root.position);
            lastTurn=Quaternion.Inverse(deck)*delta*turn;
            previousSteel=grip;
            checkedShift=inv*(point-start);
            checkedTurn=inv*delta*root.rotation;
            if(checkedShift.sqrMagnitude<.00000001f && Mathf.Abs(delta.w)>.9999999f) return false;
            grip.SetPositionAndRotation(point,delta*turn);
            return true;
        }
    }
}
