using System.Collections.Generic;
using UnityEngine;
using Phase = PirateGame.Boarding.Phase;

namespace PirateGame.Shipwright
{
    // The rig is entirely cosmetic. Every point follows the same two ship
    // frames used by the simulation, including the free end of the gangplank.
    [DefaultExecutionOrder(100)]
    internal sealed class BoardingView : MonoBehaviour
    {
        DeckSession deck;
        Transform rig;
        Transform board;
        int lane;
        readonly Transform[] racks=new Transform[4];
        BoardingRoutes profile;
        Transform head,tail;
        BoardingRoutes.Path Route => profile.Paths[lane];
        float liftTime;
        int workingSide;
        Vector3 landing;
        bool fixedPlank;
        Material iron,brass,oak,edge,glint;
        MaterialPropertyBlock linkInstances;
        readonly MeshRenderer[] collars=new MeshRenderer[4];
        Mesh link;
        AudioSource sound;
        AudioClip chain,land;
        Phase previous;
        bool released;
        readonly Transform[] hooks=new Transform[4];
        readonly Transform[][] chains=new Transform[4][];
        readonly Vector3[] releasePoint=new Vector3[4];
        readonly Quaternion[] releaseTurn=new Quaternion[4];
        const float RackRoll=39;
        readonly float[] swivel=new float[4];
        readonly bool[] held=new bool[4],stowed=new bool[4];
        readonly int[] lengths=new int[4];
        static readonly Quaternion[] twists={Quaternion.Euler(0,0,25),Quaternion.Euler(0,0,115)};
        readonly Transform[] haulingLink=new Transform[4];

        static Transform Child(Transform parent,string name,Vector3 at=default)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            t.localPosition=at;
            return t;
        }

        internal static Transform Bar(Transform parent,Vector3 at,Vector3 size,Material paint,float pitch=0)
        {
            var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(part.GetComponent<Collider>());
            part.name=paint.name;
            part.GetComponent<MeshRenderer>().sharedMaterial=paint;
            var t=part.transform;
            t.SetParent(parent,false);
            t.localPosition=at;
            t.localScale=size;
            t.localRotation=Quaternion.Euler(pitch,0,0);
            return t;
        }

        static Material Paint(string name,Color color,float shine) {
            var m=new Material(Resources.Load<Material>("DeckPaint")) { name=name,color=color };
            m.SetFloat("_Smoothness",shine);
            return m;
        }

        // Forged oval with a six-sided wire cross-section, shared by all links.
        internal static Mesh Link()
        {
            const int ring=14,sides=6;
            var vertices=new Vector3[ring*sides];
            var triangles=new int[vertices.Length*6];
            int k=0;
            for(int i=0;i<ring;i++)
            for(int j=0;j<sides;j++)
            {
                float a=i*2*Mathf.PI/ring,b=j*2*Mathf.PI/sides;
                var p=new Vector3(.058f*Mathf.Cos(a),0,.106f*Mathf.Sin(a));
                var n=new Vector3(Mathf.Cos(a),0,.54f*Mathf.Sin(a)).normalized;
                int first=i*sides+j,next=i*sides+(j+1)%sides;
                vertices[first]=p+.018f*(n*Mathf.Cos(b)+Vector3.up*Mathf.Sin(b));
                int back=(first+sides)%vertices.Length,far=(next+sides)%vertices.Length;
                triangles[k++]=first; triangles[k++]=next; triangles[k++]=back;
                triangles[k++]=next; triangles[k++]=far; triangles[k++]=back;
            }
            var result=new Mesh {name="Forged link",vertices=vertices,triangles=triangles};
            result.RecalculateNormals();
            return result;
        }

        Transform Ring(Transform parent)
        {
            var t=Child(parent,"Chain link");
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=link;
            var ring=t.gameObject.AddComponent<MeshRenderer>();
            ring.sharedMaterial=iron;
            if(linkInstances!=null)ring.SetPropertyBlock(linkInstances);
            return t;
        }

        // Build the rigid pieces of a moving fitting in its own frame.
        // Collars, the link in a hand and the loose chain keep separate poses.
        readonly Dictionary<Material,List<CombineInstance>> parts=new();
        readonly Dictionary<(string,Material),Mesh> batches=new();
        Mesh cube;

        void Add(Mesh piece,Material finish,Vector3 at,Quaternion rotation,Vector3 scale)
        {
            if(!parts.TryGetValue(finish,out var group))parts.Add(finish,group=new List<CombineInstance>());
            group.Add(new CombineInstance {mesh=piece,transform=Matrix4x4.TRS(at,rotation,scale)});
        }

        void Block(Vector3 at,Vector3 size,Material finish,float pitch=0,float turn=0,float yaw=0)
        {
            var angle=Quaternion.Euler(0,0,turn);
            Add(cube,finish,angle*at,angle*Quaternion.Euler(pitch,yaw,0),size);
        }

        void Fasten(Transform parent,string shape)
        {
            foreach(var pair in parts)
            {
                var pieces=pair.Value;
                if(pieces.Count==0)continue;
                var key=(shape,pair.Key);
                if(!batches.TryGetValue(key,out var mesh))
                {
                    mesh=new Mesh {name=shape+" "+pair.Key.name};
                    mesh.CombineMeshes(pieces.ToArray());
                    mesh.UploadMeshData(true);
                    batches.Add(key,mesh);
                }
                var batch=Child(parent,mesh.name).gameObject;
                batch.AddComponent<MeshFilter>().sharedMesh=mesh;
                batch.AddComponent<MeshRenderer>().sharedMaterial=pair.Key;
                pieces.Clear();
            }
        }

        void Rack(int index,int side,int slot)
        {
            var hook=hooks[index]=Child(rig,"Three-fluke grapple");
            collars[index]=Bar(hook,new Vector3(0,0,-.177f),new Vector3(.10f,.10f,.114f),brass).GetComponent<MeshRenderer>();
            if(!cube)cube=collars[index].GetComponent<MeshFilter>().sharedMesh;
            var rack=racks[index]=Child(rig,"Grapple rack",Boarding.Chain(side,slot));
            // Keep the loose turn on the shelf, inside even the tumblehome
            // at the rear stations. Leave the pickup at its working height.
            Block(new Vector3(-side*.12f,-.06f,0),new Vector3(.38f,.12f,.61f),oak);
            Block(new Vector3(-side*.389f,-.06f,0),new Vector3(.158f,.12f,.22f),oak);
            for(int j=-1;j<=1;j+=2)
            {
                Block(new Vector3(-side*.176f,-.2f,j*.258f),new Vector3(.142f,.51f,.068f),iron);
                Block(new Vector3(-side*.206f,.08f,j*.258f),new Vector3(.207f,.062f,.079f),brass);
            }
            for(int j=0;j<6;j++)
            {
                float a=j*Mathf.PI/3;
                Add(link,iron,new Vector3(-side*.278f+.108f*Mathf.Cos(a),.077f,.136f*Mathf.Sin(a)),
                    Quaternion.Euler(0,-a*Mathf.Rad2Deg,j%2*90),Vector3.one);
            }
            Fasten(rack,side<0 ? "Port rack" : "Starboard rack");
            Block(Vector3.zero,new Vector3(.064f,.064f,.51f),iron);
            Add(link,iron,Vector3.back*.282f,Quaternion.identity,Vector3.one*.65f);
            haulingLink[index]=Ring(rig);
            haulingLink[index].gameObject.SetActive(false);
            for(int j=0;j<3;j++)
            {
                Block(new Vector3(0,.105f,.204f),new Vector3(.049f,.254f,.047f),iron,-19,120*j);
                Block(new Vector3(0,.206f,.08f),new Vector3(.046f,.046f,.207f),iron,-7,120*j);
                Block(new Vector3(0,.16f,-.037f),new Vector3(.069f,.03f,.143f),brass,-32,120*j);
            }
            Fasten(hook,"Grapple");
            chains[index]=new Transform[86];
        }

        internal void Initialize(DeckSession session,Transform ship,int path=-1)
        {
            deck=session;
            lane=path;
            rig=Child(transform,"Boarding gear");
            // Preserve the Jackal deck axes even on a mirrored hull import.
            if(lane<0) rig.SetParent(ship,true);
            iron=Paint("Blackened iron",new Color32(62,73,88,255),.62f);
            // All four chains use the same cast link. Keep the transforms and
            // culling independent but submit visible links as instances.
            if(SystemInfo.supportsInstancing)
            {
                iron.enableInstancing=true;
                linkInstances=new MaterialPropertyBlock();
            }
            brass=Paint("Brass binding",new Color32(243,163,53,255),.55f);
            glint=Paint("Ready grapple",Color.white,.66f);
            glint.EnableKeyword("_EMISSION");
            oak=Paint("Oak",Color.white,.17f);
            edge=Paint("Honey",Color.white,.21f);
            oak.mainTexture=Resources.Load<Texture2D>("JackalPaint/Oak");
            edge.mainTexture=Resources.Load<Texture2D>("JackalPaint/Honey");
            oak.mainTextureScale=edge.mainTextureScale=new Vector2(1,.22f);
            link=Link();
            for(int i=0;i<4;i++) Rack(i,i<2 ? -1 : 1,i%2);
            FitPlank();
            if(lane<0)
            {
                FirearmView.PrepareCutlass();
                FitSteps(-1);
                FitSteps(1);
                for(int j=0;j<4;j++) gameObject.AddComponent<BoardingView>().Initialize(session,ship,j);
            }
            else
            {
                rig.name="Boarding lane "+(lane+1);
                head=Ramp();
                tail=Ramp();
                rig.gameObject.SetActive(false);
            }
            sound=rig.gameObject.AddComponent<AudioSource>();
            sound.outputAudioMixerGroup=VoyageMix.World;
            sound.playOnAwake=false;
            chain=Resources.Load<AudioClip>("Boarding/Chain");
            land=Resources.Load<AudioClip>("Boarding/Plank");
        }

        void FitPlank()
        {
            board=Child(rig,"Boarding plank",Boarding.Stow);
            board.localRotation=Quaternion.Euler(0,90,0);
            board.localScale=new Vector3(1,1,Boarding.Length);
            // One grip rail and two end straps on each long edge.
            for(int k=-1;k<=1;k+=2)
            {
                Block(new Vector3(k*Boarding.Handle,-Boarding.HandleDepth,0),
                    new Vector3(.052f,.052f,.78f/Boarding.Length),iron);
                for(int j=-1;j<=1;j+=2)
                    Block(new Vector3(k*.58f,-Boarding.HandleDepth,j*.36f/Boarding.Length),
                        new Vector3(.17f,.077f,.06f/Boarding.Length),brass);
            }
            // Run the grain down the long timbers and across the cleats.
            for(int j=-2;j<=2;j++)
            {
                void Timber(float centre,float length,float depth=Boarding.Thickness)
                {
                    Block(new Vector3(.215f*j,depth*.5f-Boarding.Thickness,centre),
                        new Vector3(length,depth,.212f),j%2==0 ? edge : oak,yaw:90);
                }
                if(j%2==0) { Timber(0,1); continue; }
                // Shallow pockets under the iron leave room to curl the
                // fingers, without a raised handle across the walking path.
                const float pocket=.037f, cap=.5f-Boarding.EndCleat-pocket;
                Timber(0,2*(Boarding.EndCleat-pocket));
                for(int end=-1;end<=1;end+=2)
                {
                    Timber(end*Boarding.EndCleat,2*pocket,.049f);
                    Timber(end*(.5f-cap*.5f),cap);
                }
            }
            for(int j=-3;j<=3;j++)
            {
                float along=j*Boarding.EndCleat/3;
                Block(new Vector3(0,.012f,along),new Vector3(1.09f,.035f,.026f),Mathf.Abs(j)==3 ? iron : oak);
                for(int k=-1;k<=1;k+=2)
                    Block(new Vector3(k*.44f,.033f,along),new Vector3(.047f,.016f,.019f),brass);
            }
            Fasten(board,"Gangplank");
        }

        void FitSteps(int side)
        {
            var steps=Child(rig,side<0 ? "Port steps" : "Starboard steps",Vector3.forward*Boarding.Lane);
            steps.localRotation=Quaternion.Euler(0,side*90,0);
            // Seat the low corner on the cap rail, clear of the brass trim.
            Block(new Vector3(0,.8815f,Boarding.Rail-.132f),new Vector3(.66f,.029f,.176f),iron);
            for(int j=0;j<4;j++)
            {
                var tread=new Vector3(0,.163f+j*.25f,1.63f+j*.245f);
                Block(tread,new Vector3(1.08f,.14f,.27f),j%2==0 ? oak : edge);
                for(int k=-1;k<=1;k+=2)
                    Block(tread+new Vector3(k*.42f,.073f,0),new Vector3(.048f,.01f,.048f),brass);
            }
            for(int k=-1;k<=1;k+=2)
            {
                Block(new Vector3(k*.42f,.40f,2.06f),new Vector3(.095f,.115f,1.32f),oak,-45);
                Block(new Vector3(k*.42f,.057f,1.68f),new Vector3(.16f,.114f,.27f),iron);
            }
            Fasten(steps,"Footing");
        }

        Transform Ramp()
        {
            var root=Child(rig,"Boarding steps");
            Block(new Vector3(0,-.08f,.5f),new Vector3(1.045f,.108f,1),oak);
            for(int j=0;j<7;j++)
            {
                float t=(j+.5f)/7;
                Block(new Vector3(0,-.014f,t),new Vector3(1.04f,.046f,.066f),edge);
                for(int side=-1;side<=1;side+=2)
                    Block(new Vector3(side*.425f,.014f,t),new Vector3(.044f,.012f,.026f),brass);
            }
            Fasten(root,"Ramp");
            return root;
        }
        static void Span(Transform ramp,Vector3 a,Vector3 b)
        {
            ramp.localPosition=a;
            ramp.localRotation=Quaternion.LookRotation(b-a);
            ramp.localScale=new Vector3(1,1,(b-a).magnitude+.04f);
        }

        void Plank(in Boarding f,in BoardingDeck span)
        {
            if(f.Stage==Phase.Lay || f.Bridged)
            {
                workingSide=f.Side;
                liftTime=f.Bridged ? Boarding.PlankSeconds : f.Clock;
                // Keep the original Jackal plank rigid on the practice brigs.
                // Remember which board is returning after the order clears.
                fixedPlank=lane<0 && f.Plan==null;
                landing=lane<0 ? span.End-f.Near : span.Far(lane)-span.Near(lane);
            }
            else if(liftTime>0)
            {
                // Retrieve the same board after cast-off or an interrupted lift.
                liftTime=deck.Playing ? Mathf.Max(0,liftTime-Time.deltaTime*2.4f) : 0;
            }
            else return;

            var lift=new Boarding.Lift(liftTime);
            // The same end always points to starboard, even on the return trip.
            int side=workingSide;
            var carried=lane<0 ? lift.Position(side) : Route.Carry(side,lift);
            var near=lane<0 ? new Vector3(side*Boarding.Rail,Boarding.RailHeight,Boarding.Lane) : Route.Near(side);
            var rest=near+(fixedPlank ? landing.normalized*Boarding.Length : landing)*.5f;
            float length=fixedPlank ? Boarding.Length :
                lane<0 ? Mathf.Max(Boarding.Length,landing.magnitude+.22f) : landing.magnitude+.10f;
            board.localScale=new Vector3(1,1,Mathf.Lerp(Boarding.Length,length,lift.Throw));
            if(lane>=0 && f.Bridged)
            {
                Span(head,Route.Base(side),span.Near(lane));
                Span(tail,span.Far(lane),span.Entry(lane));
            }
            float arc=4*lift.Throw*(1-lift.Throw);
            board.localRotation=Quaternion.Slerp(lift.Rotation(side),Quaternion.LookRotation(landing*side),
                Mathf.SmoothStep(0,1,lift.Throw));
            board.localPosition=Vector3.Lerp(carried,rest,lift.Throw)+Vector3.up*(.32f*arc);
        }

        void DrawChain(int index,Vector3 a,Vector3 b,float slack)
        {
            var line=chains[index];
            var d=b-a;
            // Lead the working chain over the cap, keeping the loose sag
            // outside the hull. Leave a free arc while the hook is airborne.
            int side=index<2 ? -1 : 1;
            float rail=racks[index].localPosition.x*side-.166f;
            float height=lane<0 ? Boarding.RailHeight : Mathf.Max(Route.height,1.18f);
            var guide=a;
            float crossing=0;
            if(side*a.x<rail && side*b.x>rail)
            {
                float cross=(side*rail-a.x)/d.x;
                var atRail=a+cross*d;
                float y=atRail.y-4*slack*cross*(1-cross);
                float top=height+.135f;
                if(y<top)
                {
                    guide=atRail;
                    guide.y=Mathf.Lerp(y,top,Mathf.SmoothStep(0,1,(side*b.x-rail)/.086f));
                    crossing=cross;
                }
            }
            var exit=guide;
            float leaving=crossing;
            float lip=rail+.415f;
            if(side*a.x<lip && side*b.x>lip)
            {
                float cross=(side*lip-a.x)/d.x;
                var outer=a+cross*d;
                float y=outer.y-4*slack*cross*(1-cross);
                if(y<height+.105f)
                {
                    exit=outer;
                    exit.y=Mathf.Lerp(y,height+.105f,Mathf.SmoothStep(0,1,(side*b.x-lip)/.1f));
                    leaving=cross;
                }
            }
            float lead=Vector3.Distance(a,guide);
            float across=Vector3.Distance(guide,exit);
            float span=Vector3.Distance(exit,b);
            float length=lead+across+span;
            Vector3 Point(float along)
            {
                if(along<lead)
                {
                    float v=along/lead;
                    return Vector3.Lerp(a,guide,v)-Vector3.up*(4*slack*crossing*crossing*v*(1-v));
                }
                if(along<lead+across)return Vector3.Lerp(guide,exit,(along-lead)/across);
                float u=span<.0001f ? 1 : Mathf.Clamp01((along-lead-across)/span);
                float far=1-leaving;
                return Vector3.Lerp(exit,b,u)-Vector3.up*(4*slack*far*far*u*(1-u));
            }
            int n=Mathf.Clamp(Mathf.RoundToInt(length/.174f),0,line.Length);
            for(int j=n;j<lengths[index];j++)line[j].gameObject.SetActive(false);
            for(int j=0;j<n;j++)
            {
                var t=line[j];
                if(!t)t=line[j]=Ring(rig);
                else if(j>=lengths[index])t.gameObject.SetActive(true);
                var at=Point(length*(j+.5f)/n);
                var direction=Point(length*(j+1)/n)-Point(length*j/n);
                var turn=Quaternion.LookRotation(direction)*twists[j%2];
                t.SetLocalPositionAndRotation(at,turn);
            }
            lengths[index]=n;
        }

        void LateUpdate()
        {
            if(!deck) return;
            var f=deck.ActionAboard;
            if(lane<0 && !deck.OnJackal) return;
            if(lane>=0)
            {
                bool show=deck.Playing && deck.gangways!=null && lane<deck.gangways.Paths.Length;
                if(show!=rig.gameObject.activeSelf) rig.gameObject.SetActive(show);
                if(!show) return;
                if(profile!=deck.gangways)
                {
                    profile=deck.gangways;
                    liftTime=0;
                    previous=Phase.Free;
                    for(int i=0;i<4;i++)
                    {
                        racks[i].localPosition=Route.Chain(i<2 ? -1 : 1,i%2);
                        stowed[i]=false;
                    }
                }
                board.gameObject.SetActive(f.Stage==Phase.Lay || f.Bridged || liftTime>0);
                head.gameObject.SetActive(f.Bridged);
                tail.gameObject.SetActive(f.Bridged);
            }
            int sideInReach=deck.InRangeSide;
            if(sideInReach!=0) glint.SetColor("_EmissionColor",new Color(1,.55f,.09f)*(1.6f+Mathf.Sin(deck.Sea.Time*4)));
            var span=f.Active ? new BoardingDeck(f,deck.Sea,deck.Range.Brigs[f.Ship],deck.gangways) : default;
            if(f.Stage!=previous)
            {
                released=false;
                if(lane<=0 && f.Stage==Phase.Storm && f.Clock<.6f) sound.PlayOneShot(land,.75f);
                previous=f.Stage;
            }
            if(f.Stage==Phase.Cast && !released && f.Clock>=Boarding.Windup)
            {
                if(lane<=0) sound.PlayOneShot(chain,.93f);
                released=true;
            }
            for(int i=0;i<4;i++)
            {
                int side=i<2 ? -1 : 1,slot=i%2;
                var collar=side==sideInReach ? glint : brass;
                if(collars[i].sharedMaterial!=collar) collars[i].sharedMaterial=collar;
                bool caught=side==f.Side && f.Caught;
                bool casting=side==f.Side && f.Stage==Phase.Cast;
                if(stowed[i] && !caught && !casting)continue;

                var a=racks[i].localPosition+Vector3.up*.14f;
                var hook=hooks[i];
                var linkInHand=haulingLink[i];
                var rack=racks[i].localPosition+PirateModel.SeatedHook(side);
                var facing=Quaternion.Euler(0,side*90,0);
                if(!caught && !casting)
                {
                    stowed[i]=true;
                    held[i]=false;
                    swivel[i]=RackRoll;
                    linkInHand.gameObject.SetActive(false);
                    hook.SetLocalPositionAndRotation(rack,facing*PirateModel.HookAngle(0)*
                        Quaternion.AngleAxis(RackRoll,Vector3.forward));
                    DrawChain(i,a,a,0);
                    continue;
                }
                stowed[i]=false;
                var end=span.Here(lane<0 ? f.Hook(slot) : profile.Hook(f,lane,slot));
                float travel=caught ? 1 : Mathf.Clamp01((f.Clock-Boarding.Windup)/Boarding.Flight);
                var worker=deck.Caster(lane<0 ? slot : 2*lane+slot);
                if(!caught && f.Clock<=Boarding.Windup)
                {
                    hook.localRotation=facing*PirateModel.HookAngle(f.Clock);
                    // Seat the shank before the wrist starts to leave the rack.
                    float grip=Mathf.SmoothStep(0,1,(f.Clock-Boarding.Pickup)/.04f);
                    if(worker!=null)
                    {
                        var palm=rig.InverseTransformPoint(worker.CastingHand);
                        var axis=Quaternion.Inverse(rig.rotation)*worker.CastingAngle*Vector3.forward;
                        var turn=Quaternion.FromToRotation(hook.localRotation*Vector3.forward,axis);
                        hook.localRotation=Quaternion.Slerp(Quaternion.identity,turn,grip)*hook.localRotation;
                        hook.localPosition=Vector3.Lerp(rack,palm+hook.localRotation*Vector3.forward*PirateModel.HookGrip,grip);
                        // The shaft can turn in the palm. Put the elbow in
                        // the nearest of the three gaps between the flukes.
                        var sleeve=hook.InverseTransformPoint(worker.CastingSleeve);
                        float gap=Mathf.Atan2(-sleeve.x,sleeve.y)*Mathf.Rad2Deg-60;
                        float turnBy=Mathf.Repeat(gap-swivel[i]+60,120)-60;
                        swivel[i]=grip>0 ? swivel[i]+Mathf.Clamp(turnBy,-540*Time.deltaTime,540*Time.deltaTime) : RackRoll;
                        hook.localRotation*=Quaternion.AngleAxis(swivel[i],Vector3.forward);
                        releasePoint[i]=hook.localPosition;
                        releaseTurn[i]=hook.localRotation;
                        held[i]=grip==1;
                    }
                    else hook.localPosition=rack;
                }
                else
                {
                    // A late join can start mid-flight without a sampled wrist.
                    var start=held[i] ? releasePoint[i] : (lane<0 ? f.Station(slot) : Route.Station(side,slot))+new Vector3(side*.72f,1.64f,-side*.21f);
                    hook.localPosition=Vector3.Lerp(start,end,travel)+Vector3.up*(6.3f*travel*(1-travel));
                    hook.localRotation=Quaternion.Slerp(held[i] ? releaseTurn[i] : facing*PirateModel.HookAngle(Boarding.Windup),
                        Quaternion.LookRotation(end-a),travel)*Quaternion.Euler(360*travel,0,60*travel);
                }
                a+=new Vector3(-side*.278f,-.01f,0);
                if(f.Stage==Phase.Haul && worker!=null)
                {
                    var front=rig.InverseTransformPoint(worker.ThrowHand);
                    var back=rig.InverseTransformPoint(worker.CastingHand);
                    float grip=Mathf.SmoothStep(0,1,f.Clock/.26f);
                    a=Vector3.Lerp(a,front,grip);
                    linkInHand.localPosition=(back+front)*.5f;
                    linkInHand.localRotation=Quaternion.LookRotation(front-back)*Quaternion.Euler(0,0,115);
                    linkInHand.gameObject.SetActive(grip>.81f);
                }
                else if(linkInHand.gameObject.activeSelf)linkInHand.gameObject.SetActive(false);
                var eye=hook.localPosition-hook.localRotation*Vector3.forward*.333f;
                float paid=Vector3.Distance(a,eye);
                DrawChain(i,a,eye,Mathf.Min(.08f+.028f*paid,.064f*paid));
            }
            Plank(f,span);
        }

        void OnDestroy()
        {
            foreach(var mesh in batches.Values) Destroy(mesh);
            Destroy(link);
            Destroy(iron);
            Destroy(brass);
            Destroy(glint);
            Destroy(oak);
            Destroy(edge);
        }
    }
}
