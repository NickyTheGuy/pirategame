using UnityEngine;

namespace PirateGame
{
    internal sealed partial class FirearmView
    {
        // The server clock determines which cut is in progress. Smooth the pose
        // between snapshots, with the edge crossing the reticle on contact.
        float cutAge, lastCutSample, cutTime, guardAtRest;
        static CombatMotion.Pose[] guards;
        // All four cuts pass through the same authored grip and forward
        // direction. Only the roll, which the camera solves separately, differs.
        static readonly CombatMotion.Pose centreCut=CombatMotion.BoardingCut(
            DeckSession.CutContact,DeckSession.CutContact,DeckSession.CutSeconds-DeckSession.CutContact,
            false,false,false,0);
        static readonly Vector3 eyeOffset=new(0,1.42f,.044f);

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
            var point=pose.Steel.Grip-eyeOffset;
            point.x*=width;
            point+=new Vector3(0,settle-.22f*lift,-.06f*lift);
            var turn=pose.Steel.Turn;
            if(firstPerson) ShapeCut(ref point,ref turn,age,backhand,chop,level,width,settle,lift);
            else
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
            point=Vector3.Lerp(point,new Vector3(.212f*width,-.133f+settle,deckGuard ? .425f : firstPerson ? .415f : .535f),cover);
            turn=Quaternion.Slerp(turn,deckGuard ? Quaternion.Euler(-41,-55,108) : firstPerson ?
                Quaternion.Euler(-31,-15*width,-42) : Quaternion.Euler(-16,-22*width,-48),cover);
            float brace=Ease(DeckSession.ParrySeconds-parry,0,firstPerson ? .144f : .06f)*Ease(parry,0,firstPerson ? .108f : .075f);
            if(Impact.Parried && remaining<=0) brace=Mathf.Max(brace,1-Impact.PoseAge(1,0));
            if(brace>0)
            {
                var guard=CombatMotion.BoardingParry(Contact.Beat,Take);
                var catchGrip=guard.Steel.Grip;
                point=Vector3.Lerp(point,new Vector3(catchGrip.x*width,catchGrip.y-1.53f,catchGrip.z-(firstPerson ? .078f : 0)),brace);
                turn=Quaternion.Slerp(turn,firstPerson ? Quaternion.Slerp(guard.Steel.Turn,Quaternion.Euler(-51,-27,-36),.67f) :
                    Quaternion.Euler(-29-9*Contact.Beat,-63,112),brace);
                if(!firstPerson) sailor.Swing((guard.Turn-CombatMotion.Pose.Ready.Turn)*brace);
            }
            turn=Quaternion.Euler(42*lift,0,0)*turn;
            if(firstPerson)
            {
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
            if(firstPerson) TurnCutlass(age,backhand,chop,cover,brace,lift);
            FitSwordArm(width,backhand,active,brace,sweep,.055f,pose.Cant*active,high*active);
        }

        // Keep the full contact pose. On either side of it, shorten the
        // chamber and the follow-through to what the camera arm can reach.
        static void ShapeCut(ref Vector3 point,ref Quaternion turn,float age,bool back,bool chop,
            bool level,float width,float settle,float lift)
        {
            const float hit=DeckSession.CutContact;
            bool before=age<hit;
            var rest=new Vector3(.236f,-.171f,.408f);
            var high=chop ? new Vector3(.237f,.033f,.327f) :
                back ? new Vector3(-.026f,level ? -.128f : -.169f,.33f) : new Vector3(.324f,-.028f,.331f);
            var low=chop ? new Vector3(.036f,-.251f,.388f) :
                back ? new Vector3(.327f,level ? -.145f : -.064f,.372f) : new Vector3(-.077f,-.239f,.39f);
            var start=Quaternion.Euler(-58,-22,0);
            var chamber=chop ? Quaternion.Euler(-66,9,0) :
                back ? Quaternion.Euler(level ? -22 : -13,-45,0) : Quaternion.Euler(-39,45,0);
            var end=chop ? Quaternion.Euler(36,-14,0) :
                back ? Quaternion.Euler(level ? 3 : -27,46,0) : Quaternion.Euler(19,-56,0);

            float travel=before ? Ease(age,0,.118f) : 1-Ease(age,.377f,DeckSession.CutSeconds);
            float strike=before ? Ease(age,.108f,hit) : 1-Ease(age,hit,.391f);
            var aim=Vector3.Lerp(rest,before ? high : low,travel);
            // All four routes share a grip and point at the contact tick.
            // Leave a little of the sailor's individual take in the arc.
            aim=Vector3.Lerp(aim,centreCut.Steel.Grip-eyeOffset,strike);
            aim.x*=width;
            aim+=new Vector3(0,settle-.22f*lift,-.06f*lift);
            point=Vector3.Lerp(aim,point,.135f*travel);
            var f=Vector3.Slerp(start*Vector3.forward,(before ? chamber : end)*Vector3.forward,travel);
            f=Vector3.Slerp(f,centreCut.Steel.Turn*Vector3.forward,strike);
            var facing=Vector3.Slerp(f,turn*Vector3.forward,.135f*travel);
            turn=Quaternion.FromToRotation(turn*Vector3.forward,facing)*turn;
        }

        // Orient the hilt and closed hand as a unit. The grip winds under the
        // straight line between the two live edge markers. Neither marker
        // can wander during the catch, even on the curved officer's blade.
        void TurnCutlass(float age,bool back,bool chop,float cover,float brace,float lift)
        {
            float lead=Ease(age,0,back ? .187f : .155f);
            float through=Ease(age,.116f,.271f);
            float finish=Ease(age,.252f,.399f);
            float returnToGuard=Ease(age,.365f,DeckSession.CutSeconds);
            float roll=Mathf.Lerp(33,back ? 127 : chop ? 61 : 86,lead);
            roll=Mathf.Lerp(roll,back ? 178 : chop ? 96 : 90,through);
            roll=Mathf.Lerp(roll,back ? 151 : chop ? 124 : 129,finish);
            roll=Mathf.Lerp(roll,33,returnToGuard);
            roll=Mathf.Lerp(roll,73,cover);
            roll=Mathf.Lerp(roll,44,brace);
            roll=Mathf.Lerp(roll,71,lift);

            WindHilt(roll);
        }

        void WindHilt(float roll)
        {
            var start=edgeBase.localPosition;
            var edge=(edgeTip.localPosition-start).normalized;
            var direction=root.localRotation*edge;
            // Transport the right hand continuously through the high cut.
            // A world-up look rotation flips on a near-vertical blade.
            var orientation=Quaternion.FromToRotation(Vector3.forward,direction)*
                Quaternion.AngleAxis(-roll,Vector3.forward)*Quaternion.FromToRotation(edge,Vector3.forward);
            root.localPosition+=root.localRotation*start-orientation*start;
            root.localRotation=orientation;
        }

        // Duel guard is an instantaneous rules change. In the close view
        // give the hand a short lead-in, yielding immediately to a block
        // or live edge. Keep the turn in eye space during a sidestep.
        int duelRound;
        Duel.Action duelPhase;
        Pose duelFrom;
        float duelStart,duelSpan;

        internal void DuelSword(Duel.Blade blade,in Duel.Fighter f,int round)
        {
            if(shown!=Item.Cutlass) Swap(Item.Cutlass);
            if(!Visible) root.gameObject.SetActive(true);
            bool guarded=f.Phase==Duel.Action.Guard;
            sweeping=f.Live;
            if(firstPerson && (round!=duelRound || f.Phase!=duelPhase))
            {
                duelFrom=new Pose(root.localPosition,root.localRotation);
                duelStart=Time.time-Time.deltaTime;
                duelSpan=f.Phase switch {
                    Duel.Action.Strike => Mathf.Min(f.Active,.132f),
                    Duel.Action.Recover => duelPhase==Duel.Action.Guard ? f.Duration : 0,
                    Duel.Action.Guard => .116f,
                    Duel.Action.Flinch or Duel.Action.Broken => .124f,
                    _ => .141f
                };
                if(round!=duelRound) duelSpan=0;
                duelPhase=f.Phase;
                duelRound=round;
            }
            root.SetPositionAndRotation(blade.Grip,blade.Turn);
            if(firstPerson)
            {
                // Turn the knuckles over the cross-body guard. Following
                // the original roll puts the elbow beyond the sword hand.
                if(guarded) WindHilt(-72);
                if(f.Live || guarded && f.Used) duelSpan=0;
                float t=Time.time-duelStart;
                if(t<duelSpan)
                {
                    // The moving wind-up already eases into the strike.
                    // Take up the initial distance early, before contact.
                    float u=t/duelSpan;
                    float mix=f.Phase==Duel.Action.Strike ? u*(2-u) : Mathf.SmoothStep(0,1,u);
                    root.localPosition=Vector3.Lerp(duelFrom.position,root.localPosition,mix);
                    root.localRotation=Quaternion.Slerp(duelFrom.rotation,root.localRotation,mix);
                }
            }
            FitSwordArm(1,root.localPosition.x<0,f.Live ? 1 : 0,guarded ? 1 : 0,.5f,.055f);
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
            var reach=Vector3.Lerp(joint,ElbowAt(localWrist,1,.3f),.51f)-localWrist;
            // Let the elbow move with the wrist at full extension. Forcing the
            // cuff to a fixed joint folds the hand back on itself mid-swing.
            var neutral=root.parent.InverseTransformDirection(axis);
            float limit=Mathf.Lerp(14,24,Mathf.Max(active,guardWeight));
            var line=Vector3.RotateTowards(neutral,reach.normalized,limit*Mathf.Deg2Rad,0);
            var armEnd=localWrist+line*.307f;
            var target=root.parent.TransformPoint(armEnd);
            bend.Clear();
            // Squeeze through contact, then let the outer fingers give
            // slightly as the point returns. The thumb and index stay put.
            float pressure=Mathf.Max(brace,active*Ease(sweep,0,.43f)*(1-Ease(sweep,.72f,1)));
            pressure=Mathf.Max(pressure,.25f*guardWeight+.75f*Contact.Pressure);
            bend.SetVector("_Pivot",root.TransformPoint(.03f,-.017f,0));
            bend.SetVector("_Pull",Rotation(Quaternion.AngleAxis(4*(1-pressure),root.forward)));
            FitArm(bend,wrist,axis,axis,target,1,1,sword:true);
            triggerHand.SetPropertyBlock(bend);
        }
    }
}
