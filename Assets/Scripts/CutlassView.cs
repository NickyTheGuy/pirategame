using UnityEngine;

namespace PirateGame
{
    internal sealed partial class FirearmView
    {
        // The server clock determines which cut is in progress. Smooth the pose
        // between snapshots, with the edge crossing the reticle on contact.
        float cutAge, lastCutSample, cutTime;
        void CutlassPose(float pitch,float settle,float lift,float remaining,bool backhand,bool secondPair,float parry)
        {
            float sample=DeckSession.CutSeconds-remaining;
            if(remaining<=0 || sample<lastCutSample || lastCutSample>=DeckSession.CutSeconds)
                cutAge=sample;
            else
                cutAge=Mathf.Clamp(cutAge+Time.time-cutTime,sample,sample+.045f);
            cutTime=Time.time;
            lastCutSample=sample;

            float age=remaining>0 && !Impact.Parried ? Impact.PoseAge(cutAge,DeckSession.CutContact) : cutAge;
            float side=backhand ? -1 : 1;
            float chamber=Ease(age,0,backhand ? .145f : .105f);
            float sweep=Ease(age,.105f,DeckSession.CutContact*2-.105f);
            sweeping=remaining>0 && sweep>0 && sweep<1;
            float returnToGuard=Ease(age,.36f,DeckSession.CutSeconds);
            float active=chamber*(1-returnToGuard);
            float extension=4*sweep*(1-sweep);
            float across=side*(1-2*sweep);
            float width=firstPerson ? Mathf.Min(1,eyes.aspect/1.4f) : 1;
            var rest=new Vector3(.28f*width,-.17f,.417f);
            // Diagonal cut, rising return, steep chop and level backhand.
            // All paths pass the same grip and point at CutContact (u == 0).
            float u=2*sweep-1;
            float span=secondPair ? (backhand ? .29f : .116f) : .245f;
            float slope=secondPair ? (backhand ? -.023f : -.207f) : (backhand ? .141f : -.143f);
            float tilt=secondPair ? (backhand ? 4 : 45) : (backhand ? -25 : 23);
            float roll=backhand ? 112 : -70;
            var slash=new Vector3((.115f+span*across)*width,-.099f+slope*u,.427f+.132f*extension);
            var point=Vector3.Lerp(rest,slash,active)+new Vector3(0,settle-.22f*lift,-.06f*lift);
            var turn=Quaternion.Slerp(Quaternion.Euler(-52,-5*width,-35),
                Quaternion.Euler(-6+tilt*u,-14+across*(span*200),roll),active);
            // First guard. Cover the elbow with the hilt and present the
            // point just off the sight line. The higher parry passes over it.
            point=Vector3.Lerp(point,new Vector3(.212f*width,-.133f+settle,.535f),guardWeight);
            turn=Quaternion.Slerp(turn,Quaternion.Euler(-16,-22*width,-48),guardWeight);
            float brace=Ease(DeckSession.ParrySeconds-parry,0,.06f)*Ease(parry,0,.075f);
            if(Impact.Parried && remaining<=0) brace=Mathf.Max(brace,1-Impact.PoseAge(1,0));
            point=Vector3.Lerp(point,new Vector3(.21f*width,-.12f,.48f),brace);
            turn=Quaternion.Slerp(turn,Quaternion.Euler(-26,-63,-68),brace);
            turn=Quaternion.Euler(42*lift,0,0)*turn;
            if(firstPerson)
            {
                root.localPosition=point;
                root.localRotation=turn;
            }
            else
            {
                var look=Quaternion.Euler(Mathf.Clamp(pitch,-55,60),0,0);
                var hand=new Vector3(.14f,1.38f-sailor.Lowered,0)+look*new Vector3(point.x-.12f,point.y+.05f,point.z);
                hand.z=Mathf.Max(.32f,hand.z);
                root.localPosition=hand;
                root.localRotation=look*turn;
            }

            FitSwordArm(width,backhand,active,brace,sweep);
        }

        internal void DuelSword(Duel.Blade blade,bool moving,bool guarded)
        {
            if(shown!=Item.Cutlass) Swap(Item.Cutlass);
            if(!Visible) root.gameObject.SetActive(true);
            sweeping=moving;
            root.SetPositionAndRotation(blade.Grip,blade.Turn);
            FitSwordArm(1,root.localPosition.x<0,moving ? 1 : 0,guarded ? 1 : 0,.5f);
        }

        void FitSwordArm(float width,bool backhand,float active,float brace,float sweep)
        {
            // Keep the fingers on the grip. The exported wrist rings blend
            // into a cuff that aims back at the elbow rather than following the tip.
            var wrist=root.TransformPoint(.031f,.068f,-.031f);
            var axis=root.TransformDirection(new Vector3(.18f,.77f,-.61f).normalized);
            var shoulder=new Vector3(.31f,1.25f,.075f);
            float cross=backhand ? active : 0;
            var joint=firstPerson ? new Vector3((.446f-.14f*cross)*width,-.297f-.06f*cross,.11f) :
                shoulder+new Vector3(.085f-.11f*cross,-.18f,.075f+.135f*cross);
            var localWrist=root.parent.InverseTransformPoint(wrist);
            var reach=joint-localWrist;
            // Let the elbow move with the wrist at full extension. Forcing the
            // cuff to a fixed joint folds the hand back on itself mid-swing.
            var neutral=root.parent.InverseTransformDirection(axis);
            var line=Vector3.RotateTowards(neutral,reach.normalized,55*Mathf.Deg2Rad,0);
            var armEnd=localWrist+line*Mathf.Clamp(reach.magnitude,.24f,.37f);
            if(!firstPerson)
            {
                // Swing the upper arm around the front corner of the coat.
                armEnd.x=Mathf.Max(.22f,armEnd.x);
                armEnd.z=Mathf.Max(armEnd.z,Mathf.Lerp(.285f,.14f,Mathf.InverseLerp(.24f,.35f,armEnd.x)));
            }
            var target=root.parent.TransformPoint(armEnd);
            var direction=(target-wrist).normalized;
            var rotate=Rotation(Quaternion.FromToRotation(axis,direction));
            bend.Clear();
            // Squeeze through contact, then let the outer fingers give
            // slightly as the point returns. The thumb and index stay put.
            float pressure=Mathf.Max(brace,active*Ease(sweep,0,.43f)*(1-Ease(sweep,.72f,1)));
            bend.SetVector("_Pivot",root.TransformPoint(.03f,-.017f,0));
            bend.SetVector("_Pull",Rotation(Quaternion.AngleAxis(4*(1-pressure),root.forward)));
            bend.SetVector("_Wrist",new Vector4(wrist.x,wrist.y,wrist.z,1));
            bend.SetVector("_Forearm",axis);
            bend.SetVector("_SkinAxis",axis);
            bend.SetVector("_SkinRotation",rotate);
            bend.SetVector("_CuffRotation",rotate);
            bend.SetVector("_Elbow",new Vector4(target.x,target.y,target.z,firstPerson ? .305f : .268f));
            bend.SetVector("_UpperRotation",Rotation(Quaternion.FromToRotation(direction,
                root.parent.TransformDirection(new Vector3(.18f,-.25f,-1).normalized))));
            triggerHand.SetPropertyBlock(bend);
            if(!firstPerson) sailor.WeaponArm(true,target,true);
        }
    }
}
