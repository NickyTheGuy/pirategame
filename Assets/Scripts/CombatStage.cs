using Pose=PirateGame.CombatMotion.Pose;
using System.Collections.Generic;
using UnityEngine;
using static PirateGame.CombatMotion;

namespace PirateGame
{
    internal sealed partial class CombatStage
    {
        internal readonly CombatActor Lead,Partner,Third;
        internal readonly List<Move> Moves;
        readonly Camera camera;
        internal int Index;
        internal float Time,Height,Azimuth=72,Elevation=14,Zoom=1,Speed=1;
        internal bool First,Paused,Hide;
        internal int Footwork=-1;
        internal bool Sprint;
        // Zero is the original take. Replay keeps the current take. Only
        // natural loop boundaries advance the automatic sequence.
        internal int Take;
        internal bool Locked;
        internal void Advance(float delta)
        {
            Time+=delta;
            if(Time<Duration) return;
            Time=Mathf.Repeat(Time,Duration);
            if(!Locked && Current.HasTakes) Take=(Take+1)%TakeCount;
        }
        bool Moving=>Footwork>=0 && Moves[Index].CanMove;
        internal Move Current
        {
            get
            {
                var m=Moves[Index];
                return Moving && Duel.SprintThrust(Directions[Footwork],Sprint) ?
                    new Move(m.Group,"Sprint thrust",Kind.Thrust,m.Seconds,0,m.Power,m.Tool) : m;
            }
        }
        internal float Duration=>Current.Seconds+.35f;
        internal float Seconds=>Mathf.Clamp(Time-.12f,0,Current.Seconds);
        internal Pose A,B,C;
        internal CombatStage(Transform parent,Camera camera)
        {
            this.camera=camera;
            Moves=Book(CombatStudies.Present());
            Lead=new CombatActor(parent,0,3);
            Partner=new CombatActor(parent,11,1);
            Third=new CombatActor(parent,25,2);
            CreatePanel(parent);
        }

        internal void Choose(int i)
        {
            Index=(i+Moves.Count)%Moves.Count;
            browsing=false;
            if(!Locked) Take=0;
            Time=0;
        }

        static void Place(ref Pose p,Vector3 anchor,float yaw)
        {
            if(p.Tool==Weapon.Empty) return;
            p.Root=anchor+Quaternion.Euler(0,yaw,0)*p.Root;
            p.Yaw+=yaw;
        }

        void CrossWeapons()
        {
            float u=Seconds/Current.Seconds;
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,u));
            switch(Current.Action)
            {
                case Kind.Chain: u=Mathf.Repeat(u*2,1); break;
                case Kind.Riposte: u/=.62f; break;
                case Kind.Parry: case Kind.Brace: case Kind.Emergency: case Kind.Double: break;
                case Kind.Clash:
                case Kind.Lock:
                    // The officer cutlass curves further from the hilt axis.
                    // Meet on the lead edge while the blades are still bound.
                    bool bind=Current.Action==Kind.Lock;
                    float enter=bind ? .32f : .45f;
                    float exit=bind ? (Current.Line==0 ? .70f : .59f) : .51f;
                    Partner.Intercept(Lead.Edge(.375f),Ease(enter-.09f,enter)*(1-Ease(exit,exit+.08f)),B.Elbow);
                    return;
                case Kind.Measure when Current.Line<=1:
                case Kind.PointParry:
                    bool butt=Current.Line==2;
                    var target=Partner.Grip.TransformPoint(butt ? new Vector3(0,0,-.315f) : new Vector3(.045f,.014f,1.22f));
                    Lead.Intercept(target,Ease(.39f,.476f)*(1-Ease(.61f,.764f)),A.Elbow);
                    return;
                default: return;
            }
            float meet=Ease(.373f,.463f)*(1-Ease(.561f,.693f));
            Partner.Intercept(Lead.Edge(.255f),meet,B.Elbow);
            if(Current.Action==Kind.Double) Third.Intercept(Lead.Edge(.5f),meet,C.Elbow);
        }

        Vector3 anchor;
        float yaw;
        void Bodies(bool playback=false)
        {
            Sample(Current,Seconds,Height,out A,out B,out C);
            // Solve the grip once on the standing attack. Deck translation
            // must not change the wrist roll selected by the fitter.
            if(playback && Current.HasTakes && Take!=0)
                Vary(Current,Seconds/Current.Seconds,Take,ref A,ref B,ref C);
            if(playback && Moving) MoveFeet(ref A,Footwork,Sprint,Seconds);
            anchor=new Vector3(0,0,-3.135f);
            yaw=180;
            switch(Current.Action)
            {
                case Kind.Mast: anchor.z=-1.63f; yaw=0; break;
                case Kind.Cannon: anchor=new(.81f,0,-3.01f); yaw=160; break;
                case Kind.Rail: anchor=new(1.078f,0,-2.73f); yaw=90; break;
                case Kind.Blocked: yaw=0; anchor=new(.66f,0,-4.65f); break;
                case Kind.Recoil when Current.Line==3: anchor.z=-1.48f; yaw=0; break;
                case Kind.Recoil when Current.Line==4: anchor=new(.10f,0,-4.65f); yaw=90; break;
                case Kind.Measure: case Kind.PointParry: case Kind.Slip: anchor.z=-3.47f; break;
                case Kind.Toss: anchor.z=-2.9f; break;
                case Kind.Stance when Current.Line==4: anchor.z=-3.45f; break;
                case Kind.Throw: anchor.x=.39f; anchor.z=-2.99f; break;
                case Kind.Double: anchor.x=-.24f; break;
            }
            if(Current.Action==Kind.Step || playback && Moving)
            {
                var direction=Moving ? Directions[Footwork] : Current.Direction;
                anchor.z=-3.06f;
                if(direction.y<0) anchor.x=1.09f*Mathf.Sign(direction.x);
                if(direction.y>0 && direction.x!=0) anchor.x=.32f*Mathf.Sign(direction.x);
            }
            Place(ref A,anchor,yaw); Place(ref B,anchor,yaw); Place(ref C,anchor,yaw);
            Lead.Sample(A);
            Lead.Head.localScale=First ? Vector3.one*.001f : Vector3.one;
            Partner.Sample(B);
            Third.Sample(C);
            CrossWeapons();
            // A high upswing needs room beside the shoulder. Guide the
            // elbow on the inside of the turn, after solving blade contact
            // so the hint cannot affect the meeting point.
            var inside=new Vector3(-1,0,1);
            if(Current.Action==Kind.Cut && Current.Line==0 && Height>0 ||
                Current.Action==Kind.Style && A.Tool==Weapon.Axe && Current.Line==1)
                A.Elbow=inside;
            if(Current.Action==Kind.Riposte && Current.Power==0) A.Elbow=Vector3.left;
            if(Current.Action==Kind.Whip) A.Elbow=new Vector3(-1,1,1);
            if(Current.Action is Kind.Parry or Kind.Brace or Kind.Emergency)
            {
                if(Current.Line==7) B.Elbow=Vector3.one;
                if(Current.Line==3 && Current.Action!=Kind.Brace) B.Elbow=inside;
            }
            if(Current.Line==2 && (Current.Action is Kind.Parry or Kind.Brace or Kind.Emergency))
                B.Elbow=new Vector3(-1,1,0);
            if(Current.Action==Kind.Double) C.Elbow=inside;
            if(A.Cant!=0)
            {
                // Turn the bow out of the forearm about the chord from
                // grip to point. Keep both ends fixed in the raised guards.
                var chord=Lead.Edge(.7f)-Lead.Grip.position;
                Lead.Grip.rotation=Quaternion.AngleAxis(A.Cant,chord)*Lead.Grip.rotation;
            }
        }

        internal void Draw(bool aim=true)
        {
            var fit=FitHands();
            Bodies(true);
            float beat=Seconds/Current.Seconds;
            Lead.Hands(A,Current,beat,true,ReadRoll(fit,0,beat));
            Partner.Hands(B,Current,beat,false,ReadRoll(fit,1,beat));
            Third.Hands(C,Current,beat,false,ReadRoll(fit,2,beat));
            if(!aim) return;
            bool pair=B.Tool!=Weapon.Empty;
            if(HandView!=0)
            {
                var actor=Selected;
                if(!actor.Grip.gameObject.activeSelf) actor=Lead;
                bool right=HandView==1;
                var wrist=actor.Rig.PalmAt(right);
                var center=wrist+.079f*actor.Rig.PalmAxis(right);
                float yawOffset=(right ? Azimuth : -Azimuth);
                var offset=actor.Model.Root.rotation*Quaternion.Euler(-Elevation,yawOffset,0)*Vector3.forward*(.464f*Zoom);
                camera.transform.SetPositionAndRotation(center+offset,Quaternion.LookRotation(-offset));
                camera.fieldOfView=43;
                camera.nearClipPlane=.012f;
            }
            else if(First)
            {
                // The eye follows the hips and head without multiplying the
                // animated neck roll into the look direction.
                var eye=A.At(new Vector3(A.Hips.x*.93f,1.69f+A.Hips.y+.03f,.037f));
                var look=Quaternion.Euler(18+Mathf.Clamp(A.Look.x,-12,9)-Height*8,A.Yaw+A.Look.y*.45f,0);
                camera.transform.SetPositionAndRotation(eye,look);
                camera.fieldOfView=75;
                camera.nearClipPlane=.132f;
            }
            else
            {
                var center=pair ? (A.Root+B.Root)*.5f : Vector3.Lerp(anchor,A.Root,.61f)+A.Facing*new Vector3(0,0,.29f);
                if(C.Tool!=Weapon.Empty) center=Vector3.Lerp(center,C.Root,.22f);
                center.y=1.02f;
                float radius=pair ? 2.88f : 2.73f;
                if(A.Tool is Weapon.Pike or Weapon.Musket or Weapon.Rapier) radius+=.35f;
                if(Current.Action is Kind.Mast or Kind.Rail or Kind.Cannon) radius=2.79f;
                float orbit=yaw+Azimuth;
                if(Current.Action==Kind.Mast) orbit=Azimuth+46;
                if(Current.Action==Kind.Rail) orbit=Azimuth+146;
                if(Current.Action==Kind.Cannon) orbit=Azimuth-136;
                if(Current.Action==Kind.Blocked) orbit=-Azimuth;
                if(Current.Action is Kind.Measure or Kind.PointParry or Kind.Slip || B.Tool==Weapon.Musket) orbit+=32;
                var ray=Quaternion.Euler(0,orbit,0)*new Vector3(0,.604f,radius)*Zoom;
                camera.transform.SetPositionAndRotation(center+ray,Quaternion.LookRotation(-ray));
                camera.fieldOfView=53;
                camera.nearClipPlane=Mathf.Max(.042f,ray.magnitude-1.97f);
            }
            if(panel.enabled) SyncPanel();
        }
    }
}
