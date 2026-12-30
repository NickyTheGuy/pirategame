using UnityEngine;

namespace PirateGame
{
    // Remember the last wet course in hull space. The stain stays with
    // the wood after a turn, even as the wave that left it moves on.
    internal sealed class WetPlanks
    {
        const int Count=32;
        // X/Y are the current heights on the two sides, Z/W their peaks.
        internal readonly Vector4[] Lines=new Vector4[Count];
        Vector3 previous;
        int slice=-1;
        float last;
        internal float Time { get; private set; }
        internal bool Visible { get; private set; }

        internal void Sample(Pose pose,HullWaterline hull,FleetWater.Profile profile,
            Vector4 press,float time,float speed,float distance,float sinking)
        {
            float dt=time-last;
            Time=time;
            if(distance>115*115 || sinking>0)
            {
                Visible=false;
                return;
            }
            bool reset=!Visible || slice!=profile.Slice || dt>.36f || dt<0 ||
                (pose.position-previous).sqrMagnitude>36;
            if(!reset && dt<(distance>62*62 ? .1f : .05f)) return;
            slice=profile.Slice;
            Visible=true;
            last=time;
            previous=pose.position;
            var right=pose.rotation*Vector3.right;
            var along=pose.rotation*Vector3.forward;
            var up=pose.rotation*Vector3.up;
            float scale=1/Mathf.Max(.61f,up.y);
            var origin=pose.position+up*hull.Level;
            float drive=Mathf.Clamp01(speed/8);
            float drain=.29f*dt;
            float Height(Vector3 at,float entry,float head)
            {
                float y=hull.Level+(Ocean.Level+Ocean.Rise(at,time)-at.y)*scale;
                return Mathf.Min(.48f,y+.078f+.29f*Mathf.Max(0,entry)+head);
            }
            for(int i=0;i<Count;i++)
            {
                float u=i/(Count-1f);
                float z=hull.Middle+hull.Length*(u-.5f);
                var across=right*profile.Width(z,hull.Level);
                var p=origin+along*z;
                float t=Mathf.SmoothStep(0,1,(u-.177f)/.739f);
                float head=drive*(.12f+.39f*t*t);
                float port=Height(p-across,Mathf.LerpUnclamped(press.z,press.x,t),head);
                float starboard=Height(p+across,Mathf.LerpUnclamped(press.w,press.y,t),head);
                ref var row=ref Lines[i];
                row=new Vector4(port,starboard,reset ? port : Mathf.Max(port,row.z-drain),
                    reset ? starboard : Mathf.Max(starboard,row.w-drain));
            }
        }
    }
}
