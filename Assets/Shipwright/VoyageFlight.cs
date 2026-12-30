using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class VoyageMotion
    {
        // All 82 patrol flights have eleven boards. The last board is
        // flush with the lower deck. Their centres are spaced uniformly
        // along Z, with their top faces rounded to the nearest 5 mm in
        // the packed hull. Feet on either ship keep that ship's frame.
        WarshipPlan.Stair flightPlan;
        float board,stairsMix,boardRun,stairSpeed,settleBoard;
        bool onFlight,patrolFloor;
        float levelHeight;

        void ReadFlight(Vector3 feet)
        {
            bool was=onFlight;
            onFlight=patrolFloor=false;
            if(!model.HomeDeck || airborne || ladder || nearSpan || plank ||
                !(support==2 || model.Kit && support==0)) return;
            var fight=model.HomeDeck.ActionAboard;
            if(!fight.Active || fight.Plan==null) return;
            // The root is eased in the attacker's home frame. A small
            // vertical difference as the hulls roll is not a stair.
            foreach(var level in fight.Plan.decks)
            {
                if(Mathf.Abs(feet.y-level.y)>.167f) continue;
                levelHeight=level.y;
                patrolFloor=true;
                break;
            }
            foreach(var stair in fight.Plan.stairs)
            {
                if(Mathf.Abs(feet.x-stair.x)>.545f) continue;
                float unit=(stair.end-stair.start)/11;
                float depth=(feet.z-stair.start)/unit;
                if(depth< -1.32f || depth>12.29f || Mathf.Abs(feet.y-stair.Height(feet.z))>.282f) continue;
                if(!was || fresh || stair.start!=flightPlan.start || stair.top!=flightPlan.top)
                {
                    stairsMix=0;
                    stairSpeed=0;
                    settleBoard=0;
                }
                onFlight=true;
                flightPlan=stair;
                boardRun=unit;
                stairsMix=Mathf.Min(Ramp(-1.32f,-.074f,depth)*Ramp(12.29f,11.02f,depth),
                    Mathf.MoveTowards(stairsMix,1,dt/.079f));
                // Stop with both boots bearing weight on adjacent boards.
                // This also works while a guard supersedes the stair clip.
                float pace=dt>.0001f ? Mathf.Abs(feet.z-previousFeet.z)/dt : 0;
                stairSpeed=Mathf.Lerp(stairSpeed,pace,1-Mathf.Exp(-26*dt));
                float stop=1-Ramp(.025f,.38f,stairSpeed);
                settleBoard=Mathf.MoveTowards(settleBoard,stop,dt/.102f);
                float middle=depth+.22f;
                board=Mathf.Lerp(middle,Mathf.Floor(middle)+.5f,settleBoard);
                return;
            }
        }

        // A wardrobe's old landing fit is defined in a flat deck frame.
        // Rotate that frame about the actual flight, keeping the full fall,
        // clothing, loose gear and the face used for treatment together.
        // The support plane joins the upstage edges of the wooden steps.
        internal bool StairBed(Vector3 feet,Quaternion facing,float yaw,bool prone,out Pose pose)
        {
            pose=default;
            if(!model.HomeDeck || !model.HomeDeck.ActionAboard.Active) return false;
            bool visitor=requestedSupport==2 && receivedOn==Time.frameCount;
            if(!visitor && !model.Kit) return false;
            var plan=model.HomeDeck.ActionAboard.Plan;
            if(plan==null) return false;
            var frame=visitor ? received : Pose.identity;
            var inv=Quaternion.Inverse(frame.rotation);
            var p=inv*(feet-frame.position);
            foreach(var s in plan.stairs)
            {
                float along=Mathf.Sign(s.end-s.start);
                float run=Mathf.Abs(s.end-s.start);
                float z=(p.z-s.start)*along;
                if(z<-.06f || z>run+.06f || Mathf.Abs(p.x-s.x)>.435f ||
                    Mathf.Abs(p.y-s.Height(p.z))>.216f) continue;
                float pitch=Mathf.Atan2(s.top-s.bottom,run)*Mathf.Rad2Deg*along;
                var bank=Quaternion.AngleAxis(pitch,Vector3.right);
                var travel=inv*facing*Quaternion.Euler(0,yaw,0)*Vector3.forward;
                // The long axis of the body must stay between the beams.
                // Leave space for the heels below and head above, or vice
                // versa if falling forward through the open flight.
                float down=along*Mathf.Sign(travel.z)*(prone ? 1 : -1);
                float drift=Mathf.Clamp(z+.061f,down>0 ? .394f : .958f,run-(down>0 ? .958f : .394f));
                float look=Mathf.Atan2(travel.x,travel.z)*Mathf.Rad2Deg;
                float correct=Mathf.DeltaAngle(look,travel.z>0 ? 0 : 180);
                float bearing=look+correct-yaw;
                var local=new Vector3(s.x+Mathf.Clamp(p.x-s.x,-.082f,.082f),
                    Mathf.Lerp(s.top,s.bottom,drift/run),s.start+along*drift);
                local+=bank*Vector3.up*.024f;
                pose=new Pose(local,bank*Quaternion.Euler(0,bearing,0)).GetTransformedBy(frame);
                return true;
            }
            return false;
        }

        // Set out one stair at a time. Each foot stays on its own board
        // during the loaded half of the stride. The other knee first lifts
        // over the higher nosing, then lowers onto the next piece of wood.
        bool BoardPose(Foot foot,Vector3 up,float scale,ref Vector3 aim,ref Quaternion turn)
        {
            float u=Mathf.Repeat((board+(foot.side>0 ? -.5f : .5f))*.5f,1);
            int step=Mathf.RoundToInt(board+.5f-2*u);
            float Height(int i)=>Mathf.Round(200*Mathf.Lerp(flightPlan.top,flightPlan.bottom,i/11f))*.005f;
            float t=Mathf.Clamp01(2*u-1);
            float lift=Mathf.Sin(Mathf.PI*t);
            float h=Mathf.Lerp(Height(step),Height(step+2),Ramp(.343f,1,t))+.073f*lift;
            float run=step-.5f+2*Ramp(.02f,.914f,t);
            var inv=Quaternion.Inverse(deck.rotation);
            var front=inv*root.forward;
            front.y=0;
            front.Normalize();
            float sign=Mathf.Sign(boardRun);
            // Keep the ankle over the tread even when the shoulders
            // turn to face a threat at the other end of the stair.
            float splay=foot.side*7;
            var facing=Quaternion.Euler(0,splay,0)*front;
            var bearing=StandOn(Vector3.up,facing);
            var mid=bearing*sole*scale+facing*(.046f*scale);
            float liftAnkle=Clearance(foot,Vector3.zero,bearing,scale,Vector3.up);
            float side=Mathf.Clamp(previousFeet.x-flightPlan.x,-.288f,.288f);
            side+=foot.side*.153f*scale*front.z;
            // Narrow metal nosings can stand five millimetres proud.
            var ankle=new Vector3(flightPlan.x+side-mid.x,h+.0055f-liftAnkle,
                flightPlan.start+run*boardRun+sign*.023f-mid.z);
            aim=Vector3.Lerp(aim,deck.position+deck.rotation*ankle,stairsMix);
            turn=Quaternion.Slerp(turn,deck.rotation*bearing,stairsMix);
            return (u<=.50001f || u>=.99999f) && stairsMix>.999f;
        }
    }
}
