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
        readonly Transform[] boards=new Transform[2];
        readonly float[] liftTime=new float[2];
        readonly Vector3[] landing=new Vector3[2];
        Material iron,brass,oak,edge,glint;
        readonly MeshRenderer[] collars=new MeshRenderer[4];
        Mesh link;
        AudioSource sound;
        AudioClip chain,land,cheer;
        Phase previous;
        bool released;
        readonly Transform[] hooks=new Transform[4];
        readonly Transform[][] chains=new Transform[4][];
        readonly Vector3[] releasePoint=new Vector3[4];
        readonly bool[] held=new bool[4];
        readonly Transform[] haulingLink=new Transform[4];

        static Transform Child(Transform parent,string name,Vector3 at=default)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            t.localPosition=at;
            return t;
        }

        static Transform Bar(Transform parent,Vector3 at,Vector3 size,Material paint,float pitch=0)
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
        static Mesh Link()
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
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=iron;
            return t;
        }

        void Rack(int index,int side,int slot)
        {
            var rack=Child(rig,"Grapple rack",Boarding.Chain(side,slot));
            Bar(rack,new Vector3(-side*.12f,-.06f,0),new Vector3(.43f,.12f,.59f),oak);
            for(int j=-1;j<=1;j+=2)
            {
                Bar(rack,new Vector3(-side*.15f,-.2f,j*.23f),new Vector3(.19f,.51f,.068f),iron);
                Bar(rack,new Vector3(-side*.15f,.08f,j*.23f),new Vector3(.21f,.062f,.093f),brass);
            }
            for(int j=0;j<16;j++)
            {
                float a=j*Mathf.PI/4;
                var ring=Ring(rack);
                ring.localPosition=new Vector3(-side*.11f+.153f*Mathf.Cos(a),.051f+.006f*j,.18f*Mathf.Sin(a));
                ring.localRotation=Quaternion.Euler(0,-a*Mathf.Rad2Deg,j%2*90);
            }
            var hook=hooks[index]=Child(rig,"Three-fluke grapple");
            Bar(hook,Vector3.zero,new Vector3(.064f,.064f,.51f),iron);
            var eye=Ring(hook);
            eye.localPosition=Vector3.back*.282f;
            eye.localScale=Vector3.one*.65f;
            haulingLink[index]=Ring(rig);
            haulingLink[index].gameObject.SetActive(false);
            collars[index]=Bar(hook,new Vector3(0,0,-.174f),new Vector3(.106f,.106f,.12f),brass).GetComponent<MeshRenderer>();
            for(int j=0;j<3;j++)
            {
                var arm=Child(hook,"Fluke");
                arm.localRotation=Quaternion.Euler(0,0,120*j);
                Bar(arm,new Vector3(0,.105f,.204f),new Vector3(.049f,.254f,.047f),iron,-19);
                Bar(arm,new Vector3(0,.206f,.08f),new Vector3(.046f,.046f,.207f),iron,-7);
                Bar(arm,new Vector3(0,.16f,-.037f),new Vector3(.069f,.03f,.143f),brass,-32);
            }
            chains[index]=new Transform[86];
        }

        internal void Initialize(DeckSession session,Transform ship)
        {
            deck=session;
            rig=Child(transform,"Boarding gear");
            // Preserve the Jackal deck axes even on a mirrored hull import.
            rig.SetParent(ship,true);
            iron=Paint("Blackened iron",new Color32(62,73,88,255),.62f);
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
            for(int i=0;i<2;i++) FitRail(i,i==0 ? -1 : 1);
            sound=rig.gameObject.AddComponent<AudioSource>();
            sound.playOnAwake=false;
            chain=Resources.Load<AudioClip>("Boarding/Chain");
            land=Resources.Load<AudioClip>("Boarding/Plank");
            cheer=Resources.Load<AudioClip>("Boarding/Cheer");
        }

        void FitRail(int index,int side)
        {
            string rail=side<0 ? "Port" : "Starboard";
            var board=boards[index]=Child(rig,rail+" plank",Boarding.Stow(side));
            board.localScale=new Vector3(1,1,Boarding.Length);
            // Recessed iron straps and a continuous handhold along the
            // inboard edge. A lone carrier grips the centre of the same bar.
            Bar(board,new Vector3(-side*Boarding.Handle,-Boarding.HandleDepth,0),
                new Vector3(.052f,.052f,.81f),iron);
            for(int j=-3;j<=3;j+=2)
                Bar(board,new Vector3(-side*.58f,-Boarding.HandleDepth,j*.134f),
                    new Vector3(.17f,.077f,.026f),brass);
            // Run the grain down the long timbers and across the cleats.
            for(int j=-2;j<=2;j++)
                Bar(board,new Vector3(.215f*j,-Boarding.Thickness*.5f,0),
                    new Vector3(1,Boarding.Thickness,.212f),j%2==0 ? edge : oak).localRotation=Quaternion.Euler(0,90,0);
            for(int j=-3;j<=3;j++)
            {
                Bar(board,new Vector3(0,.012f,j*.146f),new Vector3(1.09f,.035f,.026f),Mathf.Abs(j)==3 ? iron : oak);
                for(int k=-1;k<=1;k+=2)
                    Bar(board,new Vector3(k*.44f,.033f,j*.146f),new Vector3(.047f,.016f,.019f),brass);
            }
            var steps=Child(rig,rail+" steps",Vector3.forward*Boarding.Lane);
            steps.localRotation=Quaternion.Euler(0,side*90,0);
            for(int j=0;j<4;j++)
            {
                var tread=new Vector3(0,.163f+j*.25f,1.63f+j*.245f);
                Bar(steps,tread,new Vector3(1.08f,.14f,.27f),j%2==0 ? oak : edge);
                for(int k=-1;k<=1;k+=2)
                    Bar(steps,tread+new Vector3(k*.42f,.073f,0),new Vector3(.048f,.01f,.048f),brass);
            }
            for(int k=-1;k<=1;k+=2)
            {
                Bar(steps,new Vector3(k*.42f,.40f,2.06f),new Vector3(.095f,.115f,1.32f),oak,-45);
                Bar(steps,new Vector3(k*.42f,.057f,1.68f),new Vector3(.16f,.114f,.27f),iron);
            }
        }

        void Plank(int index,int side,in Boarding f,in BoardingDeck span)
        {
            var board=boards[index];
            if(f.Side==side && (f.Stage==Phase.Lay || f.Bridged))
            {
                liftTime[index]=f.Bridged ? Boarding.PlankSeconds : f.Clock;
                landing[index]=span.End-f.Near;
            }
            else if(liftTime[index]>0)
            {
                // Retrieve the same board after cast-off or an interrupted lift.
                liftTime[index]=deck.Playing ? Mathf.Max(0,liftTime[index]-Time.deltaTime*2.4f) : 0;
            }
            else return;

            var lift=new Boarding.Lift(liftTime[index]);
            // Keep the handle square in the palms until the push. Turn the
            // timber in flight and let the far tip settle onto the rolling deck.
            var carried=new Vector3(side*lift.Centre,lift.Height,lift.Z);
            var across=landing[index];
            var rest=new Vector3(side*Boarding.Rail,Boarding.RailHeight,Boarding.Lane)+across*.5f;
            board.localScale=new Vector3(1,1,Mathf.Lerp(Boarding.Length,across.magnitude,lift.Throw));
            float arc=4*lift.Throw*(1-lift.Throw);
            board.localRotation=Quaternion.Slerp(Quaternion.identity,Quaternion.LookRotation(across),
                Mathf.SmoothStep(0,1,lift.Throw))*Quaternion.Euler(-10*arc,0,0);
            board.localPosition=Vector3.Lerp(carried,rest,lift.Throw)+Vector3.up*(.32f*arc);
        }

        void DrawChain(int index,Vector3 a,Vector3 b,float slack)
        {
            var line=chains[index];
            var d=b-a;
            int n=Mathf.Clamp(Mathf.RoundToInt(d.magnitude/.174f),0,line.Length);
            for(int j=0;j<line.Length;j++)
            {
                if(j>=n)
                {
                    if(!line[j] || !line[j].gameObject.activeSelf) break;
                    line[j].gameObject.SetActive(false);
                    continue;
                }
                if(!line[j]) line[j]=Ring(rig);
                var t=line[j];
                if(!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                float f=(j+.5f)/n;
                t.localPosition=a+f*d-Vector3.up*(4*slack*f*(1-f));
                t.localRotation=Quaternion.LookRotation(d-Vector3.up*(4*slack*(1-2*f)))*
                    Quaternion.Euler(0,0,25+j%2*90);
            }
        }

        void LateUpdate()
        {
            if(!deck) return;
            var f=deck.ActionAboard;
            int sideInReach=deck.InRangeSide;
            if(sideInReach!=0) glint.SetColor("_EmissionColor",new Color(1,.55f,.09f)*(1.6f+Mathf.Sin(deck.Sea.Time*4)));
            var span=f.Active ? new BoardingDeck(f,deck.Sea,deck.Range.Brigs[f.Ship]) : default;
            if(f.Stage!=previous)
            {
                released=false;
                if(f.Finished && f.Clock<.6f) sound.PlayOneShot(cheer,.84f);
                if(f.Stage==Phase.Storm && f.Clock<.6f) sound.PlayOneShot(land,.75f);
                previous=f.Stage;
            }
            if(f.Stage==Phase.Cast && !released && f.Clock>=Boarding.Windup)
            {
                sound.PlayOneShot(chain,.93f);
                released=true;
            }
            for(int i=0;i<4;i++)
            {
                int side=i<2 ? -1 : 1,slot=i%2;
                var collar=side==sideInReach ? glint : brass;
                if(collars[i].sharedMaterial!=collar) collars[i].sharedMaterial=collar;
                var a=Boarding.Chain(side,slot)+Vector3.up*.14f;
                var hook=hooks[i];
                var linkInHand=haulingLink[i];
                linkInHand.gameObject.SetActive(false);
                var rack=a+new Vector3(-side*.10f,.16f,0);
                var facing=Quaternion.Euler(0,side*90,0);
                bool caught=side==f.Side && (f.Caught & (1<<slot))!=0;
                bool casting=side==f.Side && (f.Casting & (1<<slot))!=0;
                if(!caught && !casting)
                {
                    held[i]=false;
                    hook.localPosition=rack;
                    hook.localRotation=facing*PirateModel.HookAngle(0);
                    DrawChain(i,a,a,0);
                    continue;
                }
                var end=span.Here(f.Hook(slot));
                float travel=caught ? 1 : Mathf.Clamp01((f.Clock-Boarding.Windup)/Boarding.Flight);
                var worker=deck.Caster(slot);
                if(!caught && f.Clock<=Boarding.Windup)
                {
                    hook.localRotation=facing*PirateModel.HookAngle(f.Clock);
                    float grip=Mathf.SmoothStep(0,1,(f.Clock-Boarding.Pickup)/.08f);
                    if(worker!=null)
                    {
                        var palm=rig.InverseTransformPoint(worker.CastingHand);
                        hook.localPosition=Vector3.Lerp(rack,palm+hook.localRotation*Vector3.forward*.087f,grip);
                        releasePoint[i]=hook.localPosition;
                        held[i]=grip==1;
                    }
                    else hook.localPosition=rack;
                }
                else
                {
                    // A late join can start mid-flight without a sampled wrist.
                    var start=held[i] ? releasePoint[i] : f.Station(slot)+new Vector3(side*.72f,1.64f,-side*.21f);
                    hook.localPosition=Vector3.Lerp(start,end,travel)+Vector3.up*(6.3f*travel*(1-travel));
                    hook.localRotation=Quaternion.Slerp(facing*PirateModel.HookAngle(Boarding.Windup),
                        Quaternion.LookRotation(end-a),travel)*Quaternion.Euler(360*travel,0,60*travel);
                }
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
                var eye=hook.localPosition-hook.localRotation*Vector3.forward*.333f;
                DrawChain(i,a,eye,.08f+.028f*Vector3.Distance(a,eye));
            }
            Plank(0,-1,f,span);
            Plank(1,1,f,span);
        }

        void OnDestroy()
        {
            Destroy(link);
            Destroy(iron);
            Destroy(brass);
            Destroy(glint);
            Destroy(oak);
            Destroy(edge);
        }
    }
}
