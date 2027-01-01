using UnityEngine;

namespace PirateGame
{
    // Remember the last wet course in hull space. The stain stays with
    // the wood after a turn, even as the wave that left it moves on.
    internal sealed class WetPlanks
    {
        // A low-frequency record for wet wood, not the contact edge.
        // The latter follows the displaced triangles every render frame.
        const int Count=32;
        readonly Vector3[] sites=new Vector3[2*Count];
        readonly float[] rise=new float[2*Count];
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
            if(!reset && dt<(distance>62*62 ? .1f : distance>32*32 ? .06f : 1f/30)) return;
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
            // Batch both sides. The top of the last splash drains slowly
            // while the contact stain follows the current crest.
            for(int i=0;i<Count;i++)
            {
                float z=hull.Middle+hull.Length*(i/(Count-1f)-.5f);
                var across=right*profile.Width(z,hull.Level);
                var p=origin+along*z;
                sites[2*i]=p-across;
                sites[2*i+1]=p+across;
            }
            Ocean.Measure(sites,rise,sites.Length,time);
            float Height(int j,float entry,float head)
            {
                float y=hull.Level+(Ocean.Level+rise[j]-sites[j].y)*scale;
                return Mathf.Min(.48f,y+.052f+.16f*entry+head);
            }
            for(int i=0;i<Count;i++)
            {
                float t=Mathf.SmoothStep(0,1,(i/(Count-1f)-.54f)/.35f);
                float head=drive*(.092f+.18f*t);
                float load=Mathf.SmoothStep(0,1,(i/(Count-1f)-.177f)/.739f);
                float port=Height(2*i,Mathf.LerpUnclamped(press.z,press.x,load),head);
                float starboard=Height(2*i+1,Mathf.LerpUnclamped(press.w,press.y,load),head);
                ref var row=ref Lines[i];
                row=new Vector4(port,starboard,reset ? port : Mathf.Max(port,row.z-drain),
                    reset ? starboard : Mathf.Max(starboard,row.w-drain));
            }
        }
    }
}
