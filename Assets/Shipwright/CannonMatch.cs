using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // In deck space until the last step. The local sight, remote sailors
    // and the watch all take the tap from the accepted shot, never the input.
    internal readonly struct MatchStroke
    {
        internal readonly Vector3 Tip,Up;
        internal readonly float Weight,Ignition;
        internal readonly bool Right;

        const float Draw=7.91f, Stow=.56f;
        internal const float Closed=.35f;
        internal static bool InHand(float t) => t<Stow || t>Draw;

        internal MatchStroke(Transform deck,Vector3 pivot,Quaternion axis,Vector3 offset,float t,bool right)
        {
            float Ease(float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
            Right=right;
            var vent=deck.TransformPoint(pivot+axis*offset);
            axis=deck.rotation*axis;
            Up=axis*Vector3.up;
            var forward=axis*Vector3.forward;
            var across=axis*Vector3.right*(right ? 1 : -1);
            // Hold the glowing cord just clear of the pan. Stay on the vent
            // for the first few frames of recoil, then whisk the match away.
            bool firing=t<GunLoading.RunIn;
            float away=firing ? Ease(.046f,.33f) : 1-Ease(Draw,GunLoading.End);
            Weight=firing ? 1-Ease(.28f,Stow) : Ease(Draw,7.997f);
            Ignition=firing ? 1-Ease(.046f,.12f) : 0;
            Tip=vent+(firing ? Vector3.zero : Up*.105f+across*.074f)
                +away*(Up*.39f+across*.44f+forward*.39f);
        }

        // Players keep control of traverse and elevation through the roll.
        internal static MatchStroke Player(Transform deck,GunBattery guns,int i,in GunBattery.State state)
        {
            float t=GunLoading.Clock(state.Remaining,guns.ReloadTime);
            if(!InHand(t)) return default;
            var scale=guns.Scale[i];
            var axis=guns.Axis(i,state.Traverse,state.Elevation+GunLoading.PitchKick(t));
            var pivot=guns.Centre(i)-guns.Axis(i,state.Traverse,0)*Vector3.forward*
                GunLoading.Travel(t,guns.Length(i),false);
            return new MatchStroke(deck,pivot,axis,GunEffects.VentOffset(scale.x,scale.z,false),t,true);
        }
    }

    internal sealed partial class JackalRig
    {
        MatchStroke priming;
        Linstock linstock;
        internal void Prime(in MatchStroke stroke) => priming=stroke;
        internal bool MatchVisible=>linstock?.Visible==true;
        internal Vector3 MatchTip=>linstock.Tip;

        // Place the elbow first. The grip lies on the tangent from the
        // vent to the circle swept by a closed fist about that elbow.
        // Pick the same side of the circle through recoil and withdrawal.
        void PresentMatch()
        {
            var stroke=priming;
            priming=default;
            float w=stroke.Weight;
            bool right=stroke.Right;
            var arm=sleeves[right ? 0 : 1];
            var up=transform.up;
            var outside=transform.right*(right ? 1 : -1);
            var upper=arm.upper;
            var fore=arm.fore;
            var hand=arm.hand;
            var reach=fore.position-upper.position;
            var sleeve=(transform.forward*(1.44f+.24f*stroke.Ignition)+outside*.25f-up).normalized*reach.magnitude;
            var fromElbow=stroke.Tip-upper.position-sleeve;
            float d=fromElbow.magnitude;
            if(d<.1f) { linstock?.Hide(); return; }
            var ray=fromElbow/d;
            var flat=Vector3.ProjectOnPlane(up*(.30f-.14f*stroke.Ignition)+outside*.82f,ray);
            if(flat.sqrMagnitude<.001f) flat=Vector3.ProjectOnPlane(transform.forward,ray);
            var fist=HandHold.Wrapped(Vector3.zero,Quaternion.identity,right);
            var knuckle=fist.turn*arm.palmFrame*Vector3.up;
            var radial=Vector3.ProjectOnPlane(knuckle*Vector3.Distance(hand.position,fore.position)-fist.wrist,Vector3.up);
            float sine=Mathf.Min(.92f,radial.magnitude/d);
            var shaft=ray*Mathf.Sqrt(1-sine*sine)-flat.normalized*sine;
            var roll=Quaternion.LookRotation(flat,shaft)*Quaternion.Inverse(Quaternion.LookRotation(radial,Vector3.up));
            var turn=roll*fist.turn;
            var palm=Quaternion.Inverse(fist.turn)*-fist.wrist;
            // Apply after the natural flinch, so the other arm can still
            // cover the ear and both arms blend back to the sampled pose.
            upper.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.FromToRotation(reach,sleeve),w)*upper.rotation;
            var bend=Quaternion.FromToRotation(hand.position-fore.position,roll*knuckle);
            fore.rotation=Quaternion.Slerp(Quaternion.identity,bend,w)*fore.rotation;
            hand.rotation=Quaternion.Slerp(hand.rotation,turn,w);
            // Keep the fingers on the grip until the match is put away.
            fist.open=1-Mathf.Clamp01(w/MatchStroke.Closed);
            arm.fingers.Close(fist,arm.patrol);
            if(w<MatchStroke.Closed) { linstock?.Hide(); return; }
            var grip=hand.position+hand.rotation*palm;
            linstock??=new Linstock(transform);
            linstock.Pose(grip,stroke.Tip,stroke.Up,stroke.Ignition);
        }
    }
}
