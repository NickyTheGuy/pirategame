using PirateGame.Gunnery;
using PirateGame.Shipwright;
using UnityEngine;

namespace PirateGame
{
    public sealed partial class DeckSession
    {
        // A raised guard in the captain's view gives the wrist a head start
        // on a close bind. Use the displayed figures only. A step or a
        // turn can still take the opponent completely out of the stroke.
        Vector3 FacingGuard(FirearmState state)
        {
            if(!fight.Bridged || !Stack.IsCutlass(state.Kind) ||
                state.Thrust>CutSeconds-.10f || state.Thrust<CutSeconds-CutContact) return default;
            var guns=GetComponent<GunView>();
            if(!guns) return default;
            var line=eyes.transform;
            float height=Mathf.Tan(.5f*eyes.fieldOfView*Mathf.Deg2Rad);
            float side=Mathf.Min(1.17f,eyes.aspect*height);
            var watch=Range.Watch[fight.Ship];
            float best=float.MaxValue;
            Vector3 place=default;
            int centre=0;
            for(int i=0;i<watch.Length;i++)
            {
                if(watch[i].Action!=TaskAtSea.Block || watch[i].Health.Disabled) continue;
                var guard=guns.WatchModel(fight.Ship,i)?.Root;
                if(!guard || !guard.gameObject.activeInHierarchy) continue;
                var chest=line.InverseTransformPoint(guard.position+guard.up*1.45f);
                if(chest.z<.38f || chest.sqrMagnitude>1.65f*1.65f ||
                    Mathf.Abs(chest.x)>side*chest.z || Mathf.Abs(chest.y)>Mathf.Min(.49f,height*chest.z)) continue;
                var forward=line.InverseTransformDirection(guard.forward);
                if(Vector3.Dot(forward,chest.normalized)>-.68f) continue;
                // Keep a free swing between two guards contesting the line.
                if(Mathf.Abs(chest.x)<.55f && ++centre>1) return default;
                var at=chest+forward*.45f;
                if(chest.sqrMagnitude>1.23f*1.23f || at.z<.26f) continue;
                float score=Mathf.Abs(chest.x)+.39f*Mathf.Abs(chest.z-1.16f)+.34f*Mathf.Abs(chest.y);
                if(score>=best) continue;
                place=at;
                best=score;
            }
            return place;
        }
    }

    internal sealed partial class FirearmView
    {
        internal Vector3 GuardAhead;
        Vector3 leadGrip;
        Quaternion leadTurn=Quaternion.identity;
        int ledAt=-2;

        void LeadCut(float age,float width,bool backhand,bool secondPair)
        {
            const float hit=DeckSession.CutContact;
            if(age<=hit-.10f || age>=hit+.13f || Contact.Weight>0 || !edgeBase || !edgeTip) return;
            if(ledAt<Time.frameCount-1)
            {
                if(GuardAhead==Vector3.zero) return;
                leadGrip=default;
                leadTurn=Quaternion.identity;
            }
            if(age<hit && ledAt!=Time.frameCount)
            {
                Vector3 travel=default;
                Quaternion aim=Quaternion.identity;
                if(GuardAhead!=Vector3.zero)
                {
                    // Measure against the authored instant of contact. The
                    // actual cut keeps its wind-up and contact clock.
                    var stroke=CombatMotion.BoardingCut(hit,hit,DeckSession.CutSeconds-hit,backhand,
                        secondPair && !backhand,secondPair && backhand,Take).Steel;
                    var grip=stroke.Grip;
                    var offset=GuardAhead-new Vector3(grip.x*width,grip.y-1.42f,grip.z-.044f);
                    var turn=stroke.Turn;
                    var heel=edgeBase.localPosition;
                    if(BladeContact.Alignment(offset,turn*heel,turn*(edgeTip.localPosition-heel),
                            turn*Vector3.forward,out var move,out var twist))
                    {
                        // Gather on the side the blade is coming from. A
                        // guard on the other side should never speed it up
                        // across the view. Only pull back if pressed close.
                        float arc=Quaternion.Angle(Quaternion.identity,twist);
                        float side=Ease(backhand ? -offset.x : offset.x,.075f,.15f);
                        float shortBind=.55f*Ease(move.magnitude,.12f,.22f);
                        float gather=Ease(age,hit-.10f,hit);
                        float amount=.8f*gather*Mathf.Max(side,shortBind);
                        // Turn the point before drawing the hilt across.
                        travel=gather*Vector3.ClampMagnitude(amount*move,.305f);
                        travel.x*=Ease(age,hit-.07f,hit);
                        aim=Quaternion.RotateTowards(Quaternion.identity,twist,Mathf.Min(33,amount*arc));
                    }
                }
                leadGrip=Vector3.MoveTowards(leadGrip,travel,6*Time.deltaTime);
                leadTurn=Quaternion.RotateTowards(leadTurn,aim,435*Time.deltaTime);
            }
            ledAt=Time.frameCount;
            if(leadGrip==Vector3.zero && leadTurn==Quaternion.identity) return;
            // Glide through a missed stroke. A confirmed report bypasses
            // the lead entirely and fits the real edge as before.
            float through=1-Ease(age,hit+.012f,hit+.13f);
            root.localPosition+=through*leadGrip;
            root.localRotation=Quaternion.Slerp(Quaternion.identity,leadTurn,through)*root.localRotation;
        }
    }
}
