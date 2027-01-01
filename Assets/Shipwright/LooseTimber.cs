using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace PirateGame.Shipwright
{
    // Large, solid shards share one draw across the fleet. The fine dust
    // and fast splinters in GunEffects still begin at the actual impact.
    // Outboard pieces leave in sea space with the parent's velocity.
    // Inboard pieces stay in the turning deck frame after they touch down.
    internal sealed partial class LooseTimber
    {
        const int Capacity=144;
        struct Board
        {
            internal int ship;
            internal float birth,half,thickness,width,floor,wet;
            internal Vector3 p,v,spin;
            internal Quaternion q;
            internal Color32 colour;
            internal bool aboard,asleep,rig;
        }

        struct Watch
        {
            internal HullDamage hull;
            internal int revision;
            internal Pose pose;
            internal int code;
            internal (int hits,bool open,bool patched)[] cuts;
            internal float last;
            internal bool sinking;
        }

        readonly Watch[] watches=new Watch[1+PatrolBrig.Count];
        readonly Board[] pieces=new Board[Capacity];
        // Six plank faces and a separate allowance for tied spars,
        // folds and strands. Keep all of it in the same 16-bit mesh.
        const int Points=24*Capacity+RigLimit*512;
        readonly List<Vector3> positions=new(Points);
        readonly List<Vector2> uv=new(Points);
        readonly List<Color32> dye=new(Points);
        const int IndexLimit=36*Capacity+1008*RigLimit;
        readonly List<int> faces=new(IndexLimit);
        readonly Mesh mesh;
        readonly Material timber;
        readonly Renderer display;
        int next;
        bool live;
        float lastTime;

        // The GPU carries short waves from plunging wrecks, cannonballs
        // and passing wakes. Send the end points once per floating piece,
        // not once per vertex. No readback to the simulation.
        const byte Flexible=255;
        readonly Vector4[] floats=new Vector4[Capacity+RigLimit];
        byte afloat;
        bool wetDraw;

        void Anchor(int id,in Board b)
        {
            if(b.wet<0 && !b.rig){afloat=0;return;}
            var extent=b.q*Vector3.forward*(.82f*b.half);
            floats[id]=new Vector4(b.p.x,b.p.z,extent.x,extent.z);
            afloat=(byte)(id+1);
            wetDraw=true;
        }

        internal void Surface(Texture field,Vector4 patch)
        {
            if(!wetDraw || !display.enabled)return;
            timber.SetTexture("_Wash",field);
            timber.SetVector("_Patch",patch);
        }

        internal LooseTimber(Transform root)
        {
            mesh=new Mesh{name="Staves and rail caps"};
            mesh.MarkDynamic();
            timber=new Material(Resources.Load<Shader>("Driftwood"));
            var holder=new GameObject(mesh.name).transform;
            holder.SetParent(root,false);
            holder.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            display=holder.gameObject.AddComponent<MeshRenderer>();
            display.sharedMaterial=timber;
            display.enabled=false;
        }

        internal enum Change { Breach, PatchLost, Sealed }
        internal System.Action<Vector3,Change> Changed;

        // New boats and late joins acquire old scars, never a replay of
        // their whole battle. Changing crew can resend the full history.
        internal void Observe(int slot,int code,HullDamage hull,Pose pose,Vector3 velocity,float now,bool sinking)
        {
            ref var watch=ref watches[slot];
            bool reset=watch.hull==null || code!=watch.code || now<watch.last ||
                watch.hull!=hull && (slot==0 || watch.revision!=0 || hull.Cuts.Count==0);
            watch.pose=pose;
            watch.sinking=sinking;
            bool fresh=now-watch.last<.45f && !reset;
            watch.last=now;
            if(watch.hull==hull && watch.revision==hull.Revision && !reset) return;
            if(reset)
            {
                if(watch.hull!=null)
                    for(int i=0;i<pieces.Length;i++)
                        if(pieces[i].ship==slot && pieces[i].aboard) pieces[i]=default;
                if(watch.cuts!=null) System.Array.Clear(watch.cuts,0,watch.cuts.Length);
                watch.revision=0;
            }
            watch.code=code;
            watch.hull=hull;
            watch.revision=hull.Revision;
            if(hull.Cuts.Count==0) return;
            if(watch.cuts==null || watch.cuts.Length<hull.Cuts.Count)
                System.Array.Resize(ref watch.cuts,Mathf.NextPowerOfTwo(Mathf.Max(32,hull.Cuts.Count)));
            foreach(var hole in hull.Cuts)
            {
                var previous=watch.cuts[hole.Index];
                watch.cuts[hole.Index]=(hole.Hits,hole.Open,hole.Patched);
                if(!fresh) continue;
                if(hole.Patched && previous.open && !hole.Open && hole.Hits==previous.hits)
                    Changed?.Invoke(pose.position+pose.rotation*new Vector3(hole.X,hole.Y,hole.Z),Change.Sealed);
                if(hole.Hits<=previous.hits || hole.Patched) continue;
                if(hole.Open && !previous.open)
                    Changed?.Invoke(pose.position+pose.rotation*new Vector3(hole.X,hole.Y,hole.Z),
                        previous.patched ? Change.PatchLost : Change.Breach);
                int classic=slot!=0 && code<=3 ? code-1 : -1;
                var plan=slot==0 ? null : WarshipPlan.Get(code);
                var split=new BrokenTimber(hole,hull.Ship,plan,classic);
                if(hole.Nx==0 && hole.Nz==0 && hole.Ny==0) continue;
                int count=split.Rail ? 6 : split.Through ? 4 : 1;
                for(int k=0;k<count;k++)
                    Throw(slot,code,pose,velocity,now,split,k);
            }
        }

        static readonly Color32 Ash=new(229,174,109,255), Core=new(140,75,37,255), Oak=new(175,107,59,255);
        static Color32 Pigment(int slot,int code)=>slot==0 ?
            (code==1 ? new Color32(140,42,35,255) : new Color32(88,55,32,255)) :
            (code>10 ? new Color32(126,50,32,255) : new Color32(43,57,80,255));

        void Throw(int slot,int code,Pose pose,Vector3 velocity,float now,BrokenTimber cut,int k)
        {
            uint value=unchecked((uint)(cut.Seed*314159+(slot+11)*3571+k*271));
            float Pick()
            {
                value=unchecked(value*1664525u+1013904223u);
                return (value>>9)*(1f/8388608);
            }
            var face=cut.Face;
            var grain=cut.Along;
            bool aboard=cut.Rail && k%2!=0;
            float size=k==0 && cut.Rail ? .89f : k==1 && cut.Rail ? .49f : .24f;
            float lift=1.37f+3.44f*Pick();
            var local=cut.Point+face*(aboard ? -.37f : .078f)+grain*((Pick()-.5f)*.26f);
            var kick=face*(aboard ? -.8f-1.89f*Pick() : 1.6f+4.48f*Pick())+
                grain*((Pick()-.5f)*4.64f)+Vector3.up*lift;
            var rotate=Quaternion.LookRotation(grain,Vector3.up)*Quaternion.Euler(-17+33*Pick(),-9+18*Pick(),41*Pick());
            pieces[next++]=new Board
            {
                ship=slot,birth=now,half=size*(.32f+.32f*Pick()),width=size*(.057f+.054f*Pick()),
                thickness=size*(.029f+.021f*Pick()),aboard=aboard,wet=-1,
                colour=cut.Rail && k<=1 ? Pigment(slot,code) : k%2==0 ? Oak : Ash,
                floor=cut.Deck,
                p=aboard ? local : pose.position+pose.rotation*local,
                v=aboard ? kick : pose.rotation*kick+velocity,
                spin=new Vector3(183+483*Pick(),-370+740*Pick(),-672+1344*Pick()),
                q=aboard ? rotate : pose.rotation*rotate
            };
            if(next>=Capacity) next=0;
            live=true;
        }

        // Rail caps and loose boards surface separately as the deck floods.
        // They remain in sea space even if the old hull has been replaced.
        internal void FloatFree(Vector3 p,Vector3 outward,float now,int slice,int seed)
        {
            uint state=(uint)(seed*3911+slice*1973+113);
            float Pick()
            {
                state=unchecked(1664525*state+1013904223);
                return (state>>8)*(1f/16777216);
            }
            int amount=1+(int)(Pick()*2.33f);
            for(int k=0;k<amount;k++)
            {
                float length=k==0 ? .38f+.62f*Pick() : .13f+.31f*Pick();
                float angle=Pick()*360;
                var radial=Quaternion.Euler(0,angle,0)*Vector3.forward;
                pieces[next++]=new Board
                {
                    ship=-1,birth=now,wet=now,half=length,
                    width=.045f+.046f*Pick(),thickness=.017f+.023f*Pick(),
                    p=p+radial*(.32f+.49f*Pick()),
                    v=outward*(1.03f+Pick())+radial*(1+Pick()*2.14f),
                    q=Quaternion.Euler(41*Pick()-20,angle,15*Pick()),
                    colour=k==0 ? Pigment(slice>=18 ? 0 : 1,
                        slice>=18 ? slice-17 : slice<9 ? slice+1 : slice+2) : k==1 ? Ash : Oak
                };
                if(next>=Capacity) next=0;
            }
            live=true;
        }

        static Quaternion Flat(Quaternion q)
        {
            var v=q*Vector3.forward;
            v.y=0;
            return v.sqrMagnitude>.0001f ? Quaternion.LookRotation(v,Vector3.up) : Quaternion.identity;
        }

        // Find the waterline under both ends of the timber. A wide
        // piece also feels the wave on its starboard edge. A short chip
        // behaves like a point float. The only free wobble is the
        // damped bounce left by the impact.
        static void Drift(ref Board b,float dt,float now)
        {
            float t=now-b.wet;
            float drag=b.rig ? 1.58f : 3.7f;
            b.v=Vector3.Lerp(b.v,SeaWind.Current.Velocity*(b.rig ? .059f : .032f),drag*dt);
            b.p+=b.v*dt;
            var along=b.q*Vector3.forward;
            along.y=0;
            along=along.sqrMagnitude>.0001f ? along.normalized : Vector3.forward;
            var side=new Vector3(along.z,0,-along.x);
            float water;
            if(b.half>.26f)
            {
                var span=along*(.82f*b.half);
                float a=Ocean.Rise(b.p-span,now);
                float c=Ocean.Rise(b.p+span,now);
                water=(a+c)*.5f;
                along.y=(c-a)/(1.64f*b.half);
                if(b.rig)
                {
                    float sample=.28f+b.width;
                    float low=Ocean.Rise(b.p-side*sample,now);
                    float high=Ocean.Rise(b.p+side*sample,now);
                    side.y=(high-low)/sample*.5f;
                    water=.57f*water+.215f*(low+high);
                }
            }
            else water=Ocean.Rise(b.p,now);
            var target=Quaternion.LookRotation(along,Vector3.Cross(along,side));
            float bounce=Mathf.Exp(-1.6f*t);
            float kick=Mathf.Sin(8*t)*bounce;
            if(t<3)target*=Quaternion.Euler(-6*kick,Mathf.Clamp(b.spin.y*.016f,-7,7)*bounce,19*kick);
            b.q=Quaternion.Slerp(b.q,target,dt*8.7f);
            b.p.y=Ocean.Level+water+b.thickness*.49f+.054f*kick-
                Mathf.Max(0,now-b.birth-11)*.68f;
        }

        static void Step(ref Board b,float dt,float now,DeckView owner)
        {
            if(b.asleep || dt<=0) return;
            float t=now-b.birth;
            if(!b.aboard && t>14){ b=default; return; }
            if(b.wet>=0)
            {
                Drift(ref b,dt,now);
                return;
            }

            b.p+=b.v*dt+Vector3.down*(4.905f*dt*dt);
            b.v.y-=9.81f*dt;
            b.q*=Quaternion.Euler(b.spin*dt);
            if(!b.aboard)
            {
                if(b.p.y>Ocean.Level+3 || b.v.y>0) return;
                float water=Ocean.Level+Ocean.Rise(b.p,now);
                if(b.p.y>water) return;
                b.p.y=water;
                b.v.y=0;
                b.v*=.37f;
                b.wet=now;
                if(b.half>.124f) owner.Splash(b.p,Mathf.Clamp(.85f*b.half,.11f,.41f));
                return;
            }
            float foot=b.floor+b.thickness;
            if(b.p.y>foot || b.v.y>=0) return;
            b.p.y=foot;
            b.v.x*=.43f; b.v.z*=.43f;
            b.v.y*=-.26f;
            b.spin*=.29f;
            b.q=Quaternion.Slerp(b.q,Flat(b.q),.69f);
            if(b.v.y>.52f && t<2) return;
            b.asleep=true;
            b.q=Flat(b.q);
        }

        internal void Draw(Ocean.Frame sea,DeckView owner,bool show)
        {
            if(!live || !show) { if(display.enabled) display.enabled=false; return; }
            wetDraw=false;
            positions.Clear(); uv.Clear(); dye.Clear(); faces.Clear();
            float dt=Mathf.Clamp(sea.Time-lastTime,0,.08f);
            lastTime=sea.Time;
            var back=Quaternion.Inverse(sea.Rotation);
            live=false;
            for(int i=0;i<pieces.Length;i++)
            {
                ref var b=ref pieces[i];
                if(b.half<=0) continue;
                if(sea.Time<b.birth-.1f) { b=default;continue; }
                if(b.aboard && watches[b.ship].sinking)
                {
                    var boat=watches[b.ship].pose;
                    var at=boat.position+boat.rotation*b.p;
                    if(at.y<=Ocean.Level+Ocean.Rise(at,sea.Time))
                    {
                        b.aboard=b.asleep=false;
                        b.birth=b.wet=sea.Time;
                        b.p=at;
                        b.q=boat.rotation*b.q;
                        b.v=Vector3.ProjectOnPlane(boat.rotation*b.v,Vector3.up);
                    }
                }
                Step(ref b,Mathf.Min(dt,sea.Time-b.birth),sea.Time,owner);
                if(b.half<=0) continue;
                live=true;
                var p=b.p;
                var q=b.q;
                if(b.aboard)
                {
                    var boat=watches[b.ship].pose;
                    p=boat.position+boat.rotation*p;
                    q=boat.rotation*q;
                }
                p=back*(p-sea.Origin);
                if(p.sqrMagnitude>400*400) continue;
                q=back*q;
                Anchor(i,b);
                Piece(p,q*Vector3.forward*b.half,q*Vector3.right*b.width,q*Vector3.up*b.thickness,b.colour);
            }
            DrawRig(sea,owner,dt,back);
            display.enabled=positions.Count!=0;
            if(!display.enabled) return;
            mesh.Clear();
            mesh.SetVertices(positions); mesh.SetUVs(0,uv); mesh.SetColors(dye);
            mesh.SetTriangles(faces,0);
            if(wetDraw)
            {
                timber.SetVectorArray("_Floats",floats);
                timber.SetMatrix("_DriftFrame",Matrix4x4.TRS(sea.Origin,sea.Rotation,Vector3.one));
                var bounds=mesh.bounds;
                bounds.Expand(.64f);
                mesh.bounds=bounds;
            }
        }

        void Corner(Vector3 p,float u,float v,Color32 colour)
        {
            colour.a=afloat;
            faces.Add(positions.Count); positions.Add(p); dye.Add(colour); uv.Add(new Vector2(u,v));
        }

        void Face(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 pigment)
        {
            int first=positions.Count;
            Corner(a,0,0,pigment); Corner(b,1,0,pigment); Corner(c,.88f,1,pigment);
            faces.Add(first); faces.Add(first+2); Corner(d,.11f,1,pigment);
        }

        void Piece(Vector3 p,Vector3 length,Vector3 x,Vector3 y,Color32 colour)
        {
            var a=p-length-x+y;
            var b=p+length*.73f-x+y;
            var c=p+length+x+y;
            var d=p-length*.61f+x+y;
            var e=p-length*.84f-x-y;
            var f=p+length*.49f-x-y;
            var g=p+length*.95f+x-y;
            var h=p-length*.39f+x-y;
            Face(a,b,c,d,colour); Face(e,f,g,h,Core);
            Face(d,c,g,h,Oak); Face(e,f,b,a,Ash);
            Face(a,d,h,e,Core); Face(b,c,g,f,Ash);
        }

        internal void Close()
        {
            Object.Destroy(mesh);
            Object.Destroy(timber);
        }
    }
}
