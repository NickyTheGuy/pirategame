using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // Shipmates see the same active hole, nail and bucket cycle as the
        // worker. No animation writes to damage, supplies or water levels.
        void ShowShipwrights()
        {
            if(!damage || !VoyageMotion.Available) return;
            damage.Aprons.Clear();
            void Work(ulong id,PirateModel model,bool free,float stroke)
            {
                if(model==null || !model.Wardrobe || !model.Wardrobe.Motion) return;
                var motion=model.Wardrobe.Motion;
                if(!motion.CanWorkHull) return;
                if(Hull.Leaks>0 && model.Root.gameObject.activeInHierarchy && model.Root.position.y<-.26f)
                    motion.CatchSpray(damage);
                int section=-1;
                if(free && !Hull.Lost)
                    for(int i=0;i<Hull.Sections.Length;i++)
                        if(Hull.Sections[i].Worker==id) { section=i; break; }
                var seam=section<0 ? default : Hull.Sections[section];
                var active=section>=0 && (uint)seam.RepairIndex<Hull.Cuts.Count ? Hull.Cuts[seam.RepairIndex] : null;
                motion.Mend(damage.Fittings,active,seam.Progress,Hull.PatchSeconds,
                    free && !Hull.Lost ? stroke : 0,Quaternion.Inverse(Sea.Rotation)*Vector3.down,
                    !free || Hull.Lost);
            }

            foreach(var pair in crew)
            {
                var player=pair.Value;
                if(pair.Key==LocalId || !player.Model) continue;
                Work(pair.Key,player.Figure.Rig,!HandsBusy(pair.Key,player) && !player.Health.Disabled,
                    solo ? Hull.Stroke(pair.Key) : player.BucketStroke);
            }
            for(int i=0;i<Watch.Poses.Length;i++)
            {
                ref var hand=ref Watch.Poses[i];
                if(hand.Recruit==0) continue;
                Work(CrewWatch.Id(i),displayHands.Body(i),!hand.Health.Disabled && hand.Aid.Seconds<=0 &&
                    hand.Action is TaskAtSea.Bail or TaskAtSea.Repair or TaskAtSea.Walk or TaskAtSea.Ready,
                    hand.Action==TaskAtSea.Bail ? hand.Bucket/65535f : 0);
            }
        }
    }
}

namespace PirateGame.Shipwright
{
    internal sealed partial class VoyageMotion
    {
        RepairTools tools;
        int braceStamp=-1;
        Quaternion braceTurn,braceYaw;
        Vector3 braceShift;
        float brace,seatFit;
        internal DeckSession WorkDeck=>model.HomeDeck;
        internal void CatchSpray(DamageControl damage)
        {
            if(!hips || !root) return;
            var waist=hips.position;
            damage.Aprons.Add(waist);
            // The leather bib hangs over the leading knee. It reaches
            // the jet well before the body's centre during the brace.
            damage.Aprons.Add(waist+root.forward*.195f-root.up*.14f);
        }
        internal bool CanWorkHull=>model.HomeDeck && clips[60] && clips[61] && clips[62] && clips[63];

        // The 02U work take seats its brace at (0,1.115,.486) above the
        // standing post. Pitch from the hips and move both boots up to the
        // inside of this plank before using shoulder reach for the last bit.
        internal float FaceTimber(Vector3 at,Quaternion wall,float pressure,bool withdrawing)
        {
            var up=root.up;
            var flat=Vector3.ProjectOnPlane(wall*Vector3.forward,up);
            if(flat.sqrMagnitude<.25f) return 0;
            var look=Quaternion.LookRotation(flat,up);
            var turn=Quaternion.Slerp(look,wall,.83f);
            var centre=root.position+up*.842f+turn*new Vector3(0,.273f,.486f);
            var delta=at-centre;
            float drop=Vector3.Dot(delta,up);
            var shift=Vector3.ProjectOnPlane(delta,up);
            float fit=1-Ramp(.639f,.879f,shift.magnitude);
            fit*=1-Ramp(.385f,.59f,-drop);
            fit*=1-Ramp(.084f,.178f,drop);
            fit*=Ramp(.25f,.72f,Vector3.Dot(root.forward,flat.normalized));
            // The suitability of the position is decided before pulling
            // away. Recomputing it as the worker turns doubles the release
            // speed precisely when the last palm is peeling off the wood.
            if(!withdrawing) seatFit=fit;
            brace=seatFit*pressure;
            braceStamp=serial;
            braceTurn=turn*Quaternion.Inverse(root.rotation);
            braceYaw=look*Quaternion.Inverse(root.rotation);
            braceShift=Vector3.ClampMagnitude(shift,.61f)+up*Mathf.Clamp(drop,-.42f,.084f);
            return brace;
        }
        void BraceBody()
        {
            if(braceStamp!=serial || brace<=0) return;
            var yaw=Quaternion.Slerp(Quaternion.identity,braceYaw,brace);
            hips.SetPositionAndRotation(root.position+braceShift*brace+yaw*(hips.position-root.position),
                yaw*hips.rotation);
            var pitch=Quaternion.Slerp(Quaternion.identity,braceTurn*Quaternion.Inverse(braceYaw),brace);
            spine.rotation=pitch*spine.rotation;
            neck.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.Inverse(pitch),.34f)*neck.rotation;
        }

        internal void Mend(BreachView.Kit kit,HullDamage.Hole opening,float progress,float patchSeconds,
            float stroke,Vector3 gravity,bool interrupted)
        {
            if(tools==null)
            {
                if(opening==null && stroke<=0) return;
                var mount=new GameObject("Repair kit").transform;
                mount.SetParent(root,false);
                mount.localScale=Vector3.one/root.lossyScale.x;
                tools=new RepairTools(mount,kit);
            }
            if(interrupted || workStamp==serial || drawnOn==requested && Stack.IsWeapon(held))
            {
                if(tools.Active) tools.Reset();
                return;
            }
            tools.Observe(this,model.Wardrobe,root,opening,progress,patchSeconds,stroke,gravity);
        }
    }

    internal sealed partial class JackalRig
    {
        internal void CupBase(Vector3 contact,Vector3 normal,Vector3 forward,float weight)
        {
            var across=Vector3.ProjectOnPlane(contact-sleeves[1].upper.position,normal);
            var fingers=across.normalized+.30f*forward;
            OpenPalm(false,contact,normal,fingers.normalized,weight);
        }
    }

    // Share the actual five-nail brace, hinged bail and free water surface
    // with the first-person worker, using the actor's shoulders for reach.
    internal sealed partial class RepairTools
    {
        // An incoming tool follows the wrist which is taking its weight.
        // Once the brace is against the hull the relation reverses and the
        // nail, handle and cleat drive both arms.
        internal void CarryTool(bool right,HandHold from,HandHold to)
        {
            if(task==0 || !right && task!=1) return;
            var turn=to.turn*Quaternion.Inverse(from.turn);
            void Carry(Transform piece)
            {
                var delta=piece.position-from.wrist;
                piece.SetPositionAndRotation(to.wrist+turn*delta,turn*piece.rotation);
            }
            if(task==1) Carry(right ? mallet : timber);
            else
            {
                Carry(pail);
                if(!bail.IsChildOf(pail)) Carry(bail);
            }
        }

        internal void Observe(VoyageMotion motion,JackalRig rig,Transform worker,HullDamage.Hole hole,
            float progress,float seconds,float stroke,Vector3 gravity)
        {
            int next=hole!=null && progress>0 ? 1 : stroke>0 ? 2 : 0;
            if(next==0 && task==0) return;
            if(next!=0)
            {
                if(task!=next || next==1 && cut?.Index!=hole.Index)
                {
                    lastStroke=lastPatch=entry=0;
                    cut=hole;
                    task=next;
                }
                entry=Mathf.Min(1,entry+Time.deltaTime/.191f);
                release=0;
            }
            else
            {
                float withdrawal=task==1 && cut?.Patched==true ? .288f : .21f;
                release=Mathf.Min(1,release+Time.deltaTime/withdrawal);
                if(release>=1) { Reset(); return; }
            }
            timber.gameObject.SetActive(task==1);
            mallet.gameObject.SetActive(task==1);
            pail.gameObject.SetActive(task==2);
            bail.gameObject.SetActive(task==2);
            float down=1-S(entry,0,1)*(1-S(release,0,1));
            if(task==1)
            {
                int before=(int)(lastPatch*5);
                if(progress>0) lastPatch=progress;
                else if(cut?.Patched==true || lastPatch>.968f) lastPatch=1;
                int after=(int)(lastPatch*5);
                ObservePatch(motion,worker,after>before ? after*.2f : lastPatch,seconds,down);
            }
            else
            {
                if(stroke>0)
                {
                    float t=stroke<lastStroke ? stroke : Mathf.Min(lastStroke+Time.deltaTime/HullDamage.StrokeSeconds,stroke);
                    lastStroke=Mathf.Max(stroke-.029f,t);
                }
                ObservePail(motion,rig,worker,lastStroke,down,gravity);
            }
        }

        void ObservePatch(VoyageMotion motion,Transform worker,float progress,float seconds,float down)
        {
            float clock=5*progress;
            int nail=Mathf.Clamp(Mathf.CeilToInt(clock)-1,0,nails.Length-1);
            float beat=clock-nail;
            float seat=S(progress*seconds,0,.34f);
            float raised=S(beat,.045f,.58f)-S(beat,.61f,1);
            float pull=raised+.12f*4*S(beat,0,.23f)*(1-S(beat,0,.23f));
            if(seat<1) motion.Work(60,seat);
            else motion.Work(61,beat);
            var origin=worker.position-worker.up*(motion.Crouch*DeckLayout.CrouchDrop);
            var basis=worker.rotation;
            var place=BreachView.Location(cut);
            var seatAt=place.position+place.rotation*Vector3.forward*.066f;
            var centre=origin+basis*new Vector3(0,1.115f,.486f);
            var aim=Vector3.ProjectOnPlane(seatAt-origin,worker.up);
            float angle=Vector3.SignedAngle(worker.forward,aim,worker.up);
            float across=Mathf.Clamp(angle,-19,19);
            var faceWall=Quaternion.LookRotation(place.rotation*Vector3.back,worker.up);
            float close=motion.FaceTimber(seatAt,faceWall,seat*(1-down),release>0);
            var turn=Quaternion.Slerp(basis*Quaternion.Euler(0,across,0),faceWall,close);
            centre=Vector3.Lerp(origin+turn*new Vector3(0,1.115f,.486f),seatAt,close);
            float tuck=1-seat*(1-down);
            centre+=basis*new Vector3(.029f,-.13f,.008f)*tuck;
            turn*=Quaternion.Euler(-13*tuck,0,-14*tuck);
            timber.SetPositionAndRotation(centre,turn);
            // Once the permanent shoring is up, withdraw the mallet. Do
            // not carry a second copy of the fixed timber back to the belt.
            if(cut.Patched && release>0) timber.gameObject.SetActive(false);
            for(int i=0;i<nails.Length;i++)
            {
                var p=nails[i].localPosition;
                p.z=-.033f+.012f*S(clock,i+.935f,i+1);
                nails[i].localPosition=p;
            }
            var head=Vector3.Lerp(nails[Mathf.Max(0,nail-1)].position,nails[nail].position,S(beat,.16f,.60f));
            head-=timber.forward*.008f;
            head+=turn*new Vector3(.139f*pull+.120f*tuck,.224f*pull+.087f*tuck,-.152f*pull);
            var swing=turn*Quaternion.Euler(-31*pull,12*pull,9+14*raised);
            mallet.SetPositionAndRotation(head-swing*face,swing);
            float grasp=S(entry,0,.82f)*(1-S(release,.07f,.951f));
            motion.Wrap(true,mallet.TransformPoint(0,.035f,0),mallet.up,mallet.forward,grasp);
            motion.Wrap(false,cleat.position,cleat.up,cleat.forward,grasp);
        }

        void ObservePail(VoyageMotion motion,JackalRig rig,Transform worker,float t,float down,Vector3 gravity)
        {
            if(t<.53f) motion.Work(62,t/.53f);
            else motion.Work(63,(t-.53f)/.47f);
            float dip=S(t,0,.115f)-S(t,.115f,.246f);
            float lift=S(t,.132f,.529f)-S(t,.80f,.997f);
            float tip=S(t,.538f,.79f)-S(t,.815f,.995f);
            float support=S(t,.228f,.468f)-S(t,.868f,.99f);
            float check=S(t,.44f,.525f)-S(t,.525f,.614f);
            var catchAt=JackalScuppers.Catch(motion.WorkDeck,worker.position,worker.forward);
            float toss=catchAt==default ? 0 : S(t,.446f,.657f)*(1-S(t,.802f,.949f));
            var hand=worker.position+worker.rotation*new Vector3(.224f-.10f*lift-.027f*tip,
                .651f-.118f*dip+.677f*lift+.065f*tip+.022f*check+.155f*down+.106f*toss,.409f+.065f*lift+.03f*tip+.042f*toss);
            // Sweep out beyond the raised knee before dipping again.
            hand+=worker.rotation*new Vector3(.010f,.093f,.065f)*(S(t,.815f,.882f)*(1-S(t,.933f,.988f)));
            var level=worker.rotation*Quaternion.Euler(0,(78-31*toss)*tip,-6*lift+4*check);
            var handle=level*Quaternion.Euler(-9+4*lift+29*tip,0,0);
            var hinge=hand-handle*top;
            bail.SetPositionAndRotation(hinge,handle);
            var angle=level*Quaternion.Euler(-11-11*dip+3*lift+115*tip,0,0);
            pail.SetPositionAndRotation(hinge-angle*Vector3.up*.068f,angle);
            motion.Wrap(true,hand,-bail.right,bail.forward-worker.up*(.92f*tip),
                S(entry,0,.8f)*(1-S(release,.08f,.98f)));
            rig.CupBase(pail.TransformPoint(-.086f,-.122f,-.018f),pail.up,pail.forward,support);
            Water(t,tip,gravity,catchAt);
        }
    }
}
