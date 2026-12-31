using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class VoyageMotion
    {
        // A gangway has three different inclinations. Its centre follows
        // two rolling hulls. The two short stairways meet their own deck.
        // Work in the same frame as the displayed timber (BoardingView).
        int gangwayOn=-1,side;
        bool ramps,nearSpan;
        // Half the rendered width of the oak landing in BoardingView.
        // The path itself has a little extra clearance for the simulation.
        const float RampEdge=.5225f;
        Vector3 startRail,nearRail,farRail,endRail;
        Pose landing,home;
        Quaternion farUp;

        internal void Crossing(in BoardingDeck cross,in Pose shown,Vector3 point,bool away)
        {
            if(away) Support(shown,2,cross.There(point).y);
            int lane=cross.PathAt(point);
            var near=cross.Near(lane);
            var far=cross.Far(lane);
            side=cross.Fight.Side;
            float along=Mathf.InverseLerp(near.x,far.x,point.x);
            if(Mathf.Abs(cross.Plank(along,lane).z-point.z)>Boarding.HalfWidth+.35f) return;
            ramps=cross.Routes!=null;
            startRail=ramps ? cross.Routes.Paths[lane].Base(side) : near;
            nearRail=near;
            farRail=shown.position+shown.rotation*cross.There(far);
            endRail=ramps ? shown.position+shown.rotation*cross.There(cross.Entry(lane)) : farRail;
            if((point.x-startRail.x)*side<-.84f || (point.x-endRail.x)*side>.84f) return;
            if(ramps)
            {
                // The landing projects over a walkable aisle. An actor standing
                // on deck beneath it is not stepping off (or onto) the plank.
                // Classify from the simulation path before following its lagging
                // display sample. Let a straggling foot finish a real crossing.
                bool following=support is 1 or 3 or 4 && gangwayOn==Time.frameCount-1;
                bool path=cross.Ramp(point,out float y) && Mathf.Abs(point.y-y)<.078f;
                if(!path && !following) return;
                if(away && cross.There(point).y<.024f && !following) return;
                if(!away && (point.x-near.x)*side<0 && point.y<.024f && !following) return;
            }
            landing=shown;
            gangwayOn=Time.frameCount;
        }

        // Project onto the span under the rendered position. An interpolated
        // walker can still be one stride behind its simulation snapshot.
        int Timber(Vector3 at,out Pose section)
        {
            float x=side*at.x;
            Vector3 a,b;
            int id;
            if(x<side*startRail.x)
            {
                // On the Jackal the fourth tread continues into the iron
                // head of the plank, a metre above the underlying deck.
                var top=ramps ? Vector3.zero : Vector3.up*Boarding.StepHeight(at.x);
                section=new Pose(top,Quaternion.identity);
                return 0;
            }
            if(x<=side*nearRail.x && ramps) { a=startRail; b=nearRail; id=3; }
            else if(x<=side*farRail.x) { a=nearRail; b=farRail; id=1; }
            else if(x<=side*endRail.x && ramps) { a=farRail; b=endRail; id=4; }
            else { section=landing; return 2; }
            section=new Pose(a,Quaternion.LookRotation(b-a,Vector3.up));
            return id;
        }

        // A sailor may step off either side of the landing to flank a
        // defender. The timber has a finite width. The deck underneath
        // often slopes the other way, especially at the prize end.
        static float Across(Vector3 p,in Pose wood)=>
            Mathf.Abs(Vector3.Dot(p-wood.position,wood.rotation*Vector3.right));
        static float Altitude(Vector3 p,in Pose wood)
        {
            var normal=wood.rotation*Vector3.up;
            return Vector3.Dot(p-wood.position,normal)/Mathf.Max(.18f,normal.y);
        }
        Pose Below(int which)=>which==4 ? landing : Pose.identity;

        void BearWeight(in Pose frame)
        {
            nearSpan=false;
            if(gangwayOn!=requested || health.Dead) return;
            home=frame;
            var p=Quaternion.Inverse(frame.rotation)*(root.position-frame.position);
            var which=Timber(p,out var wood);
            bool ends=which==0 || which==2;
            if(ends && (!ramps || (p.x-startRail.x)*side<-.48f || (p.x-endRail.x)*side>.48f)) return;
            float altitude=Altitude(p,wood);
            if(which is 3 or 4)
            {
                var baseDeck=Below(which);
                var floor=Altitude(p,baseDeck);
                float across=Across(p,wood);
                // Transfer the centre of mass over the leading boot as it
                // steps down. The soles use the actual two planes below.
                if(Mathf.Abs(altitude-floor)<.35f)
                {
                    float past=Ramp(RampEdge-.17f,RampEdge+.165f,across);
                    altitude=Mathf.Min(floor,Mathf.Lerp(altitude,floor,past));
                    if(past>=1) { which=which==4 ? 2 : 0; wood=baseDeck; }
                }
            }
            // Stay below the board when walking under a rack or climbing
            // from the hold. The cutaway around the passage is not a floor.
            if(Mathf.Abs(altitude)>(ends ? .105f : .175f)) return;
            float u=Mathf.InverseLerp(nearRail.x,farRail.x,p.x);
            farUp=Quaternion.Slerp(Quaternion.identity,landing.rotation,Ramp(0,1,u));
            root.position-=frame.rotation*Vector3.up*altitude;
            nearSpan=true;
            support=which;
            supported=true;
            surface=0;
            deck=wood.GetTransformedBy(frame);
        }

        // Balance the body against gravity. Tilting the entire skeleton to
        // the timber sends the head through the sailor in front on descent.
        // Each boot instead seats on its own section, even across a hinge.
        float WoodGap(Vector3 point)
        {
            var p=Quaternion.Inverse(home.rotation)*(point-home.position);
            int which=Timber(p,out var piece);
            float gap=Altitude(p,piece);
            if(which is not (3 or 4)) return gap;
            float floor=Altitude(p,Below(which));
            if(floor-gap>=.35f) return gap;
            // Retain clearance through the edge. Outside the landing,
            // lower an airborne foot over the last half boot length.
            float release=Ramp(RampEdge,RampEdge+.13f,Across(p,piece));
            return Mathf.Min(floor,Mathf.Lerp(gap,floor,release));
        }

        float SoleGap(Foot leg,Vector3 point,Quaternion turn,float scale)
        {
            float Heel(Vector3 v)=>WoodGap(point+turn*v*scale);
            // Check the ends of the welt on either side of the hinge.
            float gap=Heel(sole);
            foreach(var mark in shoeEdge)
            {
                var pointOnShoe=mark;
                pointOnShoe.x*=-leg.side;
                gap=Mathf.Min(gap,Heel(pointOnShoe));
            }
            return gap;
        }

        void OnTimber(Foot leg,float scale,ref Vector3 point,ref Quaternion turn,ref bool down)
        {
            // Retain swing height and roll. Spread the ankle change over a
            // boot length, but check heel, ball and toe against the real seam.
            var up=root.up;
            var top=home.rotation*Vector3.up;
            var foot=turn*sole*scale;
            var delta=point+foot-root.position;
            float lift=Clearance(leg,point-root.position,turn,scale,up);
            var here=Quaternion.Inverse(home.rotation)*(point+foot-home.position);
            Timber(here-Vector3.right*(side*.13f),out var before);
            var afterId=Timber(here+Vector3.right*(side*.13f),out var after);
            float edge=afterId==2 ? endRail.x : after.position.x;
            float blend=Ramp(-.13f,.13f,(here.x-edge)*side);
            var n=home.rotation*Vector3.Slerp(before.rotation*Vector3.up,after.rotation*Vector3.up,blend);
            int which=Timber(here,out var wood);
            if(which is 3 or 4)
            {
                var floor=Below(which);
                if(Altitude(here,floor)-Altitude(here,wood)<.35f)
                {
                    float off=Ramp(RampEdge-.09f,RampEdge+.075f,Across(here,wood));
                    n=Vector3.Slerp(n,home.rotation*floor.rotation*Vector3.up,off);
                }
            }
            var bend=Quaternion.FromToRotation(up,n);
            var flat=Vector3.ProjectOnPlane(delta,up);
            var roll=Quaternion.RotateTowards(Quaternion.identity,bend,38);
            turn=roll*turn;
            point=root.position+bend*flat-turn*sole*scale;
            if(down && lift>.035f) down=false;
            float gap=SoleGap(leg,point,turn,scale);
            point+=top*((down ? .002f : Mathf.Max(.002f,lift))-gap);
        }
    }
}
