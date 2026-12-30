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

        internal bool Hoist(Transform item,bool small,bool seen)
        {
            if(!clips[64] || !clips[65] || !clips[66] || health.Disabled) return false;
            if(parcel!=item || deposit || liftStamp<serial-1)
            {
                little=small;
                fromLoad=new Pose(item.position,item.rotation);
                bool nearby=seen && (item.position-root.position).sqrMagnitude<9;
                loadAge=nearby ? 0 : 1;
                towardLoad=nearby && Vector3.Dot(item.forward,root.forward)>0 ?
                    Quaternion.identity : Quaternion.Euler(0,180,0);
                parcel=item;
                deposit=false;
            }
            loadAge=Mathf.MoveTowards(loadAge,1,dt/(small ? .47f : .60f));
            liftStamp=serial;
            Work(loadAge<1 ? 64 : 65,loadAge);
            return true;
        }

        internal bool Stow(Transform item,Pose place)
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
            }
            loadAge=Mathf.MoveTowards(loadAge,1,dt/(little ? .31f : .42f));
            if(loadAge>=1) { parcel=null; return false; }
            liftStamp=serial;
            berth=place;
            Work(66,loadAge);
            return true;
        }

        // Both arcs are measured on the same chest/crate instances as the
        // near view. The object absorbs the stride with a short vertical lag.
        void CarryParcel()
        {
            if(!parcel || liftStamp!=serial) return;
            float t=loadAge;
            Quaternion frame=root.rotation;
            float grip;
            if(deposit)
            {
                float set=Ramp(.145f,.95f,t);
                var shift=root.forward*(.062f*(Ramp(0,.22f,t)-Ramp(.26f,.61f,t)))+
                    root.up*((little ? .052f : .081f)*4*set*(1-set));
                parcel.SetPositionAndRotation(Vector3.Lerp(fromLoad.position,berth.position,set)+shift,
                    Quaternion.Slerp(fromLoad.rotation,berth.rotation,Ramp(.19f,.86f,t)));
                grip=1-Ramp(.065f,.33f,t);
            }
            else
            {
                float swing=2*Mathf.PI*feetU;
                float pace=Ramp(.06f,1.3f,speed);
                float gather=Ramp(.24f,.81f,t);
                float stop=Ramp(.54f,.8f,t)-Ramp(.8f,1,t);
                var turn=frame*Quaternion.Euler(.37f-1.33f*stop,1.37f*pace*Mathf.Sin(swing),
                    1.28f*pace*Mathf.Cos(swing)+.72f*stop);
                float height=(little ? .959f : 1.008f)-DeckLayout.CrouchDrop*duck;
                var offset=new Vector3(.014f*pace*Mathf.Sin(swing-.43f),
                    height+.025f*stop-.014f*pace*Mathf.Cos(swing*2-.53f),(little ? .368f : .437f)-.021f*stop);
                var centre=root.position+frame*offset;
                var seat=centre-turn*Vector3.up*(little ? .071f : .268f);
                parcel.SetPositionAndRotation(Vector3.Lerp(fromLoad.position,seat,gather),
                    Quaternion.Slerp(fromLoad.rotation,turn*towardLoad,Ramp(.21f,.78f,t)));
                grip=Ramp(0,.24f,t);
            }
            if(grip<=0) return;
            var axis=parcel.rotation*towardLoad;
            var middle=parcel.position+axis*Vector3.up*(little ? .071f : .268f);
            var wide=axis*Vector3.right*(little ? .255f : .401f);
            for(int s=-1;s<=1;s+=2)
            {
                var point=middle+s*wide;
                var arm=map[s>0 ? "RightUpperArm" : "LeftUpperArm"];
                var normal=axis*new Vector3(-s*.23f,-1,0);
                // The rack can be well outside reach on the first frame.
                // Lead with open hands and close as the handles come clear.
                float hang=1-Ramp(.613f,.93f,(point-arm.position).magnitude);
                float close=grip*hang;
                if(close<=0) continue;
                var arc=Vector3.Lerp(arm.position,point,close);
                arc+=frame*new Vector3(.133f*s,-.086f,-.102f)*(4*close*(1-close));
                Wrap(s>0,arc,axis*Vector3.forward,normal,close,1-close);
            }
        }
    }
}
