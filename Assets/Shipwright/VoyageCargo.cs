using UnityEngine;

namespace PirateGame.Shipwright
{
    internal sealed partial class VoyageMotion
    {
        Transform parcel;
        Pose fromLoad,berth;
        Quaternion towardLoad;
        int liftStamp;
        float loadAge;
        bool deposit,little;
        bool shelving,upperRow;
        float slide;

        internal bool Hoist(Transform item,bool small,bool seen,bool rack,Pose stored,bool upper,bool outward)
        {
            if(!clips[64] || !clips[65] || !clips[66] || health.Disabled) return false;
            if(parcel!=item || deposit || liftStamp<serial-1)
            {
                little=small;
                fromLoad=new Pose(item.position,item.rotation);
                bool nearby=seen && (item.position-root.position).sqrMagnitude<9;
                loadAge=nearby ? 0 : 1;
                towardLoad=outward ? Quaternion.identity : Quaternion.Euler(0,180,0);
                parcel=item;
                deposit=false;
                shelving=rack && nearby;
                upperRow=upper;
            }
            if(shelving && loadAge<1)
            {
                // A still seated load belongs to the prize as it pitches
                // under the moving worker, even on a delayed snapshot.
                if(rack) fromLoad=stored;
                loadAge=Mathf.MoveTowards(loadAge,1,dt/DeckSession.ShelfSeconds);
                liftStamp=serial;
                slide=Ramp(.316f,.664f,loadAge);
                float take=loadAge<.316f ? .24f*loadAge/.316f :
                    .24f+.76f*Mathf.InverseLerp(.664f,1,loadAge);
                if(upperRow) take=Mathf.Lerp(little ? .604f : .766f,1,take);
                Work(loadAge<1 ? 64 : 65,take);
                return true;
            }
            loadAge=Mathf.MoveTowards(loadAge,1,dt/(Observer ? small ? .47f : .60f : small ? .67f : .77f));
            liftStamp=serial;
            // Give a porter time to sit down through the knees. The hands
            // close at the authored pickup marker before the load moves.
            float u=Observer ? loadAge : loadAge<.39f ? .24f*loadAge/.39f :
                .24f+.76f*(loadAge-.39f)/.61f;
            Work(loadAge<1 ? 64 : 65,u);
            return true;
        }

        internal bool Stow(Transform item,Pose place,bool rack,bool upper)
        {
            if(!isActiveAndEnabled || parcel!=item || health.Disabled ||
                liftStamp<serial-1 || requested<Time.frameCount-1 ||
                (place.position-root.position).sqrMagnitude>9 || workStamp==serial ||
                drawnOn==requested && Stack.IsWeapon(held))
            {
                parcel=null;
                return false;
            }
            if(!deposit)
            {
                loadAge=0;
                fromLoad=new Pose(item.position,item.rotation);
                deposit=true;
                shelving=rack;
                upperRow=upper;
            }
            loadAge=Mathf.MoveTowards(loadAge,1,dt/(shelving ? DeckSession.ShelfSeconds :
                Observer ? little ? .31f : .42f : .62f));
            if(loadAge>=1) { parcel=null; return false; }
            liftStamp=serial;
            berth=place;
            if(shelving)
            {
                slide=Ramp(.412f,.759f,loadAge);
                float lay=loadAge<.412f ? .716f*loadAge/.412f :
                    .716f+.284f*Mathf.InverseLerp(.759f,1,loadAge);
                if(upperRow) lay=Mathf.Min(lay,little ? .276f : .125f);
                Work(66,lay);
                return true;
            }
            float u=Observer ? loadAge : loadAge<.59f ? .716f*loadAge/.59f :
                .716f+.284f*(loadAge-.59f)/.41f;
            Work(66,u);
            return true;
        }

        // Both arcs are measured on the same chest/crate instances as the
        // near view. The object absorbs the stride with a short vertical lag.
        void CarryParcel()
        {
            if(!parcel || liftStamp!=serial) return;
            float t=workTime;
            Quaternion frame=root.rotation;
            float grip;
            if(shelving && (deposit || loadAge<1))
            {
                var rack=deposit ? berth : fromLoad;
                // Both latch orientations enter the same slot from its open face.
                var outboard=deposit ? -(rack.rotation*towardLoad*Vector3.forward) : rack.rotation*Vector3.forward;
                var low=rack.position+outboard*DeckSession.SlideLength(little);
                var carry=root.position+frame*new Vector3(0,little ? .951f : .746f,little ? .325f : .473f);
                var suspended=deposit ? fromLoad : new Pose(carry,frame*towardLoad);
                // First clear the lip with the entire footprint parallel to
                // the rails. Only lift or lower in the clear aisle. The upper
                // tier requires much less knee travel than the lower one.
                float high=deposit ? 1-Ramp(.043f,.411f,loadAge) : Ramp(.665f,.921f,loadAge);
                float inside=deposit ? slide : 1-slide;
                var seat=Vector3.Lerp(low,rack.position,inside);
                seat+=rack.rotation*Vector3.up*(.008f*4*inside*(1-inside));
                parcel.SetPositionAndRotation(Vector3.Lerp(seat,suspended.position,high),
                    Quaternion.Slerp(rack.rotation,suspended.rotation,high));
                grip=deposit ? 1-Ramp(.759f,.952f,loadAge) : Ramp(0,.316f,loadAge);
            }
            else if(deposit)
            {
                float set=Ramp(.08f,.716f,t);
                var shift=root.forward*(.016f*(Ramp(0,.18f,t)-Ramp(.22f,.50f,t))+.022f*4*set*(1-set))+
                    root.up*(.06f*4*set*(1-set));
                parcel.SetPositionAndRotation(Vector3.Lerp(fromLoad.position,berth.position,set)+shift,
                    Quaternion.Slerp(fromLoad.rotation,berth.rotation,set));
                grip=1-Ramp(.716f,.922f,t);
            }
            else
            {
                float swing=2*Mathf.PI*feetU;
                float pace=Ramp(.06f,1.3f,speed)*Ramp(.81f,1,t);
                float gather=Ramp(.24f,.81f,t);
                float stop=Ramp(.54f,.8f,t)-Ramp(.8f,1,t);
                var turn=frame*Quaternion.Euler(.37f-1.33f*stop,1.37f*pace*Mathf.Sin(swing),
                    1.28f*pace*Mathf.Cos(swing)+.72f*stop);
                float height=(little ? 1.058f : 1.081f)-DeckLayout.CrouchDrop*duck;
                var offset=new Vector3(.014f*pace*Mathf.Sin(swing-.43f),
                    height+.025f*stop-.014f*pace*Mathf.Cos(swing*2-.53f),(little ? .325f : .473f)-.021f*stop);
                var centre=root.position+frame*offset;
                var seat=centre-turn*Vector3.up*(little ? .107f : .335f);
                var crest=4*gather*(1-gather)*(root.up*.06f+root.forward*.022f);
                parcel.SetPositionAndRotation(Vector3.Lerp(fromLoad.position,seat,gather)+crest,
                    Quaternion.Slerp(fromLoad.rotation,turn*towardLoad,gather));
                grip=Ramp(0,.24f,t);
            }
            if(grip<=0) return;
            // On the upper tier the porter cannot squat below the rings
            // without hitting the shelf. Fold forward from the waist before
            // drawing the brass towards the ribs. Let the eyes stay on the lid.
            bool highRings=shelving && little && upperRow && (deposit || loadAge<1);
            if(highRings)
            {
                float bend=deposit ? Ramp(.064f,.361f,loadAge)*Ramp(.987f,.765f,loadAge) :
                    Ramp(.012f,.309f,loadAge)*Ramp(.941f,.659f,loadAge);
                var tilt=Quaternion.AngleAxis(18.3f*bend,root.right);
                spine.rotation=tilt*spine.rotation;
                neck.rotation=Quaternion.Slerp(Quaternion.identity,Quaternion.Inverse(tilt),.46f)*neck.rotation;
            }
            var axis=parcel.rotation*towardLoad;
            var middle=parcel.position+axis*(little ? new Vector3(0,.107f,.007f) : new Vector3(0,.335f,-.217f));
            var wide=axis*Vector3.right*(little ? .283f : .394f);
            for(int s=-1;s<=1;s+=2)
            {
                var point=middle+s*wide;
                var arm=map[s>0 ? "RightUpperArm" : "LeftUpperArm"];
                // The rack can be well outside reach on the first frame.
                // Lead with open hands and close as the handles come clear.
                float hang=1-Ramp(highRings ? .74f : .613f,.93f,(point-arm.position).magnitude);
                float close=grip*hang;
                if(close<=0) continue;
                var arc=point+axis*new Vector3(.055f*s,.075f,little ? -.018f : -.071f)*(4*close*(1-close));
                if(little) Wrap(s>0,arc,axis*new Vector3(0,.454f,.891f),
                    axis*new Vector3(-s*.12f,-.891f,.454f),close,1-close);
                else model.Wardrobe.OpenPalm(s>0,arc,axis*new Vector3(-s*.983828f,.104274f,-.145631f),
                    axis*new Vector3(-s*.178967f,-.539454f,.822776f),close,.3f);
            }
        }
    }
}
