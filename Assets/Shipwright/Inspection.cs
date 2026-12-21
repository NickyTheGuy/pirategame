using System;
using V = System.Numerics.Vector3;

namespace PirateGame.Shipwright
{
    // The display model uses +X toward the bow, +Y up and +Z toward starboard.
    // Projection and slot hits share the same orbit basis and viewport in chart units.
    public sealed class Inspection
    {
        public const int X = 32, Y = 156, W = 840, H = 422;
        public const float Focal = 890;
        public V Right { get; private set; }
        public V Up { get; private set; }
        public V Forward { get; private set; }
        public V Eye { get; private set; }
        public bool Interior { get; private set; }
        public bool Pins = true;
        public bool Hull { get; private set; } = true;
        public void ToggleHull() { Hull=!Hull; Revision++; }
        public float Zoom { get; private set; }
        public int Revision { get; private set; }
        float yaw, elevation;
        V target;
        float BaseDistance;
        V Home => Interior ? new V(-2.965f,-1.40f,-1.15f) : new V(.5f,5.6f,0);

        readonly bool fittingRoom;
        public int Left => fittingRoom ? 336 : X;
        public int Top => fittingRoom ? 94 : Y;
        public int Width => fittingRoom ? 590 : W;
        public int Height => fittingRoom ? 646 : H;
        public Inspection(bool character=false)
        {
            fittingRoom=character;
            Reset(false);
        }

        public void Reset(bool interior)
        {
            Interior = interior;
            yaw = interior ? -.21f : .24f;
            elevation = interior ? .33f : .53f;
            if (fittingRoom) { yaw=.26f; elevation=.045f; }
            Zoom = 1;
            target = Home;
            Update();
        }

        static float Limit(float v,float lo,float hi) => Math.Max(lo, Math.Min(hi,v));

        void Update()
        {
            float sin = (float)Math.Sin(yaw), cos = (float)Math.Cos(yaw);
            float pitch = (float)Math.Cos(elevation);
            Right = new V(cos,0,-sin);
            Forward = new V(-sin*pitch,-(float)Math.Sin(elevation),-cos*pitch);
            Up = V.Cross(Right,Forward);
            if (fittingRoom)
            {
                float focus = 1.064f + (Zoom-1)*.354f;
                // Leave room for the feather and toes when looking up from below.
                float distance=3.46f+.74f*Math.Abs(elevation-.045f);
                Eye = new V(0,focus,0)-Forward*(distance/Zoom);
                Revision++;
                return;
            }
            if (Interior)
            {
                BaseDistance=7.15f;
                Eye=target-Forward*(BaseDistance/Zoom);
                Revision++;
                return;
            }
            // Fit opposing frustum planes to the silhouette. Keep the whole keel
            // and mast in frame even when the bow points straight at the viewer.
            float upper=0,lower=0,left=0,right=0;
            const float horizontal=Focal/(W/2-22), vertical=Focal/(H/2-15);
            void Include(float x,float y,float z)
            {
                var p=new V(x,y,z)-Home;
                float d=V.Dot(p,Forward),u=V.Dot(p,Right)*horizontal,v=V.Dot(p,Up)*vertical;
                upper=Math.Max(upper,v-d); lower=Math.Max(lower,-v-d);
                left=Math.Max(left,-u-d); right=Math.Max(right,u-d);
            }
            Include(-10.99f,-2,0);
            Include(8.6f,-2,0);
            Include(-1.4f,-3.55f,0);
            for (int i=-1;i<=1;i+=2)
            {
                Include(-8.9f,1.76f,2*i);
                Include(6.5f,1.26f,2*i);
                Include(-4.65f,-1.52f,2.8f*i);
                Include(4.1f,-1.15f,2.4f*i);
                Include(-3.8f,1.22f,3.13f*i);
            }
            Include(0,15.9f,0); Include(-3.6f,15.75f,0);
            Include(-6.7f,12.5f,0); Include(-10.98f,2.25f,0); Include(13.4f,2.22f,0);
            BaseDistance=Math.Max(30f, Math.Max(left+right,upper+lower)*.5f);
            V center=Right*((right-left)/horizontal*.5f)+Up*((upper-lower)/vertical*.5f);
            Eye=target + center - Forward*(BaseDistance/Zoom);
            Revision++;
        }

        public void Orbit(float dx,float dy)
        {
            yaw = (yaw - dx*.009f) % (float)(Math.PI*2);
            elevation = Limit(elevation+dy*.008f, Interior ? .12f : -.95f,1.545f);
            if (Interior) yaw=Limit(yaw,-1.18f,1.18f);
            if (fittingRoom) elevation=Limit(elevation,-.18f,.21f);
            Update();
        }

        public void Pan(float dx,float dy)
        {
            if (fittingRoom) { Orbit(dx,dy); return; }
            target += (Up*dy-Right*dx)*(BaseDistance/Zoom/Focal);
            ClampTarget();
            Update();
        }

        void ClampTarget()
        {
            target = V.Min(new V(13,Interior ? 0 : 16,3.5f), V.Max(new V(-11,-3,-3.5f),target));
        }

        public void Magnify(float factor, float x=X+W/2, float y=Y+H/2)
        {
            if (fittingRoom) { Zoom=Limit(Zoom*factor,1,2.7f); Update(); return; }
            float previous = Zoom;
            Zoom = Limit(Zoom*factor,.64f,Interior ? 2.3f : 5.5f);
            // Hold the point beneath the cursor on the target plane while zooming in.
            if (Zoom>previous)
                target += (Right*(x-X-W/2) - Up*(y-Y-H/2)) * (BaseDistance*(1/previous-1/Zoom)/Focal);
            else if (Zoom<previous)
                target = V.Lerp(target, Home, Limit((previous-Zoom)/Math.Max(.01f,previous-1),0,1));
            ClampTarget();
            Update();
        }

        public V Project(V p)
        {
            V d=p-Eye;
            float depth=V.Dot(d,Forward), k=Focal/Math.Max(.01f,depth);
            return new V(Left+Width/2+V.Dot(d,Right)*k, Top+Height/2-V.Dot(d,Up)*k,depth);
        }

        public V Anchor(int i)
        {
            if(i==0) return new V(-4.8f,7.1f,.7f);
            if(i==1) return new V(4.4f,5.7f,0);
            if(i==6) return new V(-2.965f,-1.35f,-1.216f);
            return new V(i%2==0 ? -4.65f : 4.1f,.82f,(i<4 ? -1 : 1)*(i%2==0 ? 2.8f : 2.3f));
        }
    }
}
