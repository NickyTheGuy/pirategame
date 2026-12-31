using UnityEngine;

namespace PirateGame
{
    internal sealed partial class FirearmView
    {
        // The server clock determines which cut is in progress. Smooth the pose
        // between snapshots, with the edge crossing the reticle on contact.
        float cutAge, lastCutSample, cutTime, guardAtRest;
        static CombatMotion.Pose[] guards;

        // The completed cut is also the ready stance. Cache each authored
        // variation independently and keep active swings on the full clock.
        internal static void PrepareCutlass()
        {
            if(guards!=null)return;
            Resources.LoadAsync<GameObject>("Cutlasses/Grip");
            guards=new CombatMotion.Pose[4*CombatMotion.TakeCount];
            for(int i=0;i<guards.Length;i++)
            {
                bool back=(i&1)!=0, second=(i&2)!=0;
                guards[i]=CombatMotion.BoardingCut(DeckSession.CutSeconds,DeckSession.CutContact,
                    DeckSession.CutSeconds-DeckSession.CutContact,back,second&&!back,second&&back,i/4);
            }
        }

        void CutlassPose(float pitch,float settle,float lift,float remaining,bool backhand,bool secondPair,float parry)
        {
            if(!firstPerson && sailor.Wardrobe.Motion && sailor.Wardrobe.Gear.Kit.BladeDrawn)
            {
                lift=0;
                sailor.Wardrobe.Motion.OfferBlade(root);
            }
            float sample=DeckSession.CutSeconds-remaining;
            if(remaining<=0 || sample<lastCutSample || lastCutSample>=DeckSession.CutSeconds)
                cutAge=sample;
            else
                cutAge=Mathf.Clamp(cutAge+Time.time-cutTime,sample,sample+.045f);
            cutTime=Time.time;
            lastCutSample=sample;

            // The reliable hit can arrive just before the observer's next
            // swing sample. Keep the contact frame during that interval.
            bool cutting=remaining>0 || !Contact.Defending && Contact.Fresh;
            float age=cutting && !Impact.Parried ? Impact.PoseAge(cutAge,DeckSession.CutContact) : cutAge;
            // Let the hilt cross the near view before a backhand. Take
            // the extra time out of the approach, clear by contact.
            if(firstPerson && backhand && age<DeckSession.CutContact)
                age-=.024f*Ease(age,0,.13f)*(1-Ease(age,.13f,DeckSession.CutContact));
            float sweep=Ease(age,.105f,DeckSession.CutContact*2-.105f);
            sweeping=remaining>0 && sweep>0 && sweep<1;
            float active=Ease(age,0,.105f)*(1-Ease(age,.355f,DeckSession.CutSeconds));
            float width=firstPerson ? Mathf.Min(1,eyes.aspect/1.4f) : 1;
            const float hit=DeckSession.CutContact, recovery=DeckSession.CutSeconds-hit;
            bool chop=secondPair && !backhand,level=secondPair && backhand;
            float high=0;
            var pose=!firstPerson && !sailor.Wardrobe.Motion
                ? CombatMotion.DeckCut(age,hit,recovery,backhand,chop,level,Take,out high)
                : guards!=null && age==DeckSession.CutSeconds && (uint)Take<CombatMotion.TakeCount
                ? guards[4*Take+(backhand ? 1 : 0)+(secondPair ? 2 : 0)]
                : CombatMotion.BoardingCut(age,DeckSession.CutContact,DeckSession.CutSeconds-DeckSession.CutContact,
                    backhand,secondPair && !backhand,secondPair && backhand,Take);
            var point=pose.Steel.Grip;
            point=new Vector3(point.x*width,point.y-1.42f,point.z-.044f)+
                new Vector3(0,settle-.22f*lift,-.06f*lift);
            var turn=pose.Steel.Turn;
            if(!firstPerson)
            {
                active=Ease(age,0,.086f)*(1-Ease(age,hit+.045f,DeckSession.CutSeconds));
                point=Vector3.Lerp(new Vector3(.258f,-.235f+settle,.399f),point,active);
                turn=Quaternion.Slerp(Quaternion.Euler(-53,-10,17),turn,active);
                if(remaining>0) sailor.Swing((pose.Turn-CombatMotion.Pose.Ready.Turn)*active);
            }
            // First guard. Cover the elbow with the hilt and present the
            // point just off the sight line. The higher parry passes over it.
            float cover=guardWeight;
            if(firstPerson && remaining<=0) guardAtRest=cover;
            // Start the backhand across the chest while the guard opens.
            // Use the amount of guard actually released so a partial raise
            // continues from the displayed position. Both endpoints stay put.
            if(firstPerson && backhand && remaining>0 && cover>0 && cover<guardAtRest)
                cover*=1-Ease(guardAtRest,.85f,1)*(guardAtRest-cover)*(.32f+cover);
            bool deckGuard=!firstPerson && !sailor.Wardrobe.Motion;
            point=Vector3.Lerp(point,new Vector3(.212f*width,-.133f+settle,deckGuard ? .425f : .535f),cover);
            turn=Quaternion.Slerp(turn,deckGuard ? Quaternion.Euler(-41,-55,108) : Quaternion.Euler(-16,-22*width,-48),cover);
            float brace=Ease(DeckSession.ParrySeconds-parry,0,.06f)*Ease(parry,0,.075f);
            if(Impact.Parried && remaining<=0) brace=Mathf.Max(brace,1-Impact.PoseAge(1,0));
            if(brace>0)
            {
                var guard=CombatMotion.BoardingParry(Contact.Beat,Take);
                var catchGrip=guard.Steel.Grip;
                point=Vector3.Lerp(point,new Vector3(catchGrip.x*width,catchGrip.y-1.53f,catchGrip.z),brace);
                turn=Quaternion.Slerp(turn,firstPerson ? guard.Steel.Turn :
                    Quaternion.Euler(-29-9*Contact.Beat,-63,112),brace);
                if(!firstPerson) sailor.Swing((guard.Turn-CombatMotion.Pose.Ready.Turn)*brace);
            }
            turn=Quaternion.Euler(42*lift,0,0)*turn;
            if(firstPerson)
            {
                // Send the elbow forward as the hand drops on a low cut.
                // Keep the heel in the bottom of the view through recovery.
                float low=Mathf.Clamp(-point.y-.52f*point.z-.016f,0,.17f)*
                    Ease(age,DeckSession.CutContact,DeckSession.CutContact+.11f)*(1-lift)*(1-brace);
                point+=low*new Vector3(.035f,.68f,.72f);
                turn=Quaternion.AngleAxis(-42*low,Vector3.right)*turn;
                // Clear the scabbard with a short pull across the belt. The
                // wrist gets ahead of the point before settling into guard.
                float pull=4*lift*(1-lift);
                root.localPosition=point+new Vector3(-.13f*lift-.049f*pull,
                    -.135f*lift+.031f*pull,-.086f*lift);
                root.localRotation=Quaternion.Euler(8*pull,-18*lift,-23*lift+9*pull)*turn;
                Carry((1-lift)*(1-active)*(1-brace)*(1-.65f*guardWeight));
                Flinch(reaction);
                if(cutting) LeadCut(cutAge,width,backhand,secondPair);
            }
            else
            {
                var look=Quaternion.Euler(Mathf.Clamp(pitch,-55,60),0,0);
                var hand=new Vector3(.14f,1.38f-sailor.Lowered,0)+look*new Vector3(point.x-.12f,point.y+.05f,point.z);
                hand.z=Mathf.Max(.32f,hand.z);
                root.localPosition=hand;
                root.localRotation=look*turn;
            }

            if(cutting || Contact.Defending) MeetContact(false);
            if(!firstPerson && sailor.Wardrobe.Motion)
            {
                float free=Contact.Fresh ? 0 : 1-Contact.Weight;
                if(cutting) free*=1-.82f*Ease(age,.085f,DeckSession.CutContact)*
                    (1-Ease(age,DeckSession.CutContact,DeckSession.CutContact+.126f));
                sailor.Wardrobe.Motion.GuardInCompany(root,edgeBase,edgeTip,free,cutting,Contact);
            }
            FitSwordArm(width,backhand,active,brace,sweep,.055f,pose.Cant*active,high*active);
        }

        internal void DuelSword(Duel.Blade blade,bool moving,bool guarded)
        {
            if(shown!=Item.Cutlass) Swap(Item.Cutlass);
            if(!Visible) root.gameObject.SetActive(true);
            sweeping=moving;
            root.SetPositionAndRotation(blade.Grip,blade.Turn);
            FitSwordArm(1,root.localPosition.x<0,moving ? 1 : 0,guarded ? 1 : 0,.5f,.055f);
        }

        void FitSwordArm(float width,bool backhand,float active,float brace,float sweep,float tuck=0,
            float roll=0,float high=0)
        {
            if(!firstPerson)
            {
                if(sailor.Wardrobe.Motion)
                {
                    var hold=sailor.Wardrobe.BladeHold(root,true,Shipwright.Grasp.Edge,
                        .28f+.72f*Mathf.Max(guardWeight,Mathf.Max(brace,active*4*sweep*(1-sweep))));
                    sailor.Wardrobe.Motion.TurnGrip(root,ref hold);
                    sailor.WeaponArm(true,hold);
                }
                else
                {
                    sailor.WeaponArm(true,Shipwright.HandHold.Sword(root,true));
                    sailor.Wardrobe.JoinBlade(root,true,Shipwright.Grasp.Edge,
                        .28f+.72f*Mathf.Max(guardWeight,Mathf.Max(brace,active*4*sweep*(1-sweep))),Contact,roll,high);
                }
                return;
            }

            // Keep the fingers on the grip. The exported wrist rings blend
            // into a cuff that aims back at the elbow rather than following the tip.
            var wrist=root.TransformPoint(.031f,.068f,-.031f);
            var axis=root.TransformDirection(new Vector3(.18f,.77f,-.61f).normalized);
            float cross=backhand ? active : 0;
            var joint=new Vector3((.446f-.14f*cross-tuck)*width,-.297f-.06f*cross-tuck,.11f);
            var localWrist=root.parent.InverseTransformPoint(wrist);
            var reach=joint-localWrist;
            // Let the elbow move with the wrist at full extension. Forcing the
            // cuff to a fixed joint folds the hand back on itself mid-swing.
            var neutral=root.parent.InverseTransformDirection(axis);
            var line=Vector3.RotateTowards(neutral,reach.normalized,55*Mathf.Deg2Rad,0);
            var armEnd=localWrist+line*Mathf.Clamp(reach.magnitude,.24f,.37f);
            var target=root.parent.TransformPoint(armEnd);
            var direction=(target-wrist).normalized;
            var rotate=Rotation(Quaternion.FromToRotation(axis,direction));
            bend.Clear();
            // Squeeze through contact, then let the outer fingers give
            // slightly as the point returns. The thumb and index stay put.
            float pressure=Mathf.Max(brace,active*Ease(sweep,0,.43f)*(1-Ease(sweep,.72f,1)));
            if(firstPerson) pressure=Mathf.Max(pressure,.25f*guardWeight+.75f*Contact.Pressure);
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
        }
    }
}
