using UnityEngine;
using Phase = PirateGame.Boarding.Phase;

namespace PirateGame.Shipwright
{
    // The rig is entirely cosmetic. Every point follows the same two ship
    // frames used by the simulation, including the free end of the gangplank.
    internal sealed class BoardingView : MonoBehaviour
    {
        DeckSession deck;
        Transform rig,board,steps;
        Material iron,brass,oak,edge,glint;
        readonly MeshRenderer[] collars=new MeshRenderer[4];
        Mesh link;
        AudioSource sound;
        AudioClip chain,land,cheer;
        Phase previous;
        bool released;
        readonly Transform[] hooks=new Transform[4];
        readonly Transform[][] chains=new Transform[4][];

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

        internal void Initialize(DeckSession session)
        {
            deck=session;
            rig=Child(transform,"Boarding gear");
            iron=Paint("Blackened iron",new Color32(62,73,88,255),.62f);
            brass=Paint("Brass binding",new Color32(243,163,53,255),.55f);
            glint=Paint("Ready grapple",Color.white,.66f);
            glint.EnableKeyword("_EMISSION");
            oak=Paint("Oak",new Color32(167,82,38,255),.17f);
            edge=Paint("Sapwood",new Color32(213,135,67,255),.21f);
            link=Link();
            for(int i=0;i<4;i++) Rack(i,i<2 ? -1 : 1,i%2);
            board=Child(rig,"Boarding plank");
            steps=Child(rig,"Footrests",Vector3.forward*Boarding.Lane);
            for(int j=-2;j<=2;j++)
                Bar(board,new Vector3(.215f*j,-.062f,0),new Vector3(.212f,.124f,1),j%2==0 ? edge : oak);
            for(int j=-3;j<=3;j++)
            {
                Bar(board,new Vector3(0,.012f,j*.146f),new Vector3(1.09f,.035f,.026f),Mathf.Abs(j)==3 ? iron : oak);
                for(int k=-1;k<=1;k+=2)
                    Bar(board,new Vector3(k*.44f,.033f,j*.146f),new Vector3(.047f,.016f,.019f),brass);
            }
            for(int j=0;j<4;j++)
                Bar(steps,new Vector3(0,.163f+j*.25f,1.63f+j*.245f),new Vector3(1.08f,.14f,.27f),j%2==0 ? oak : edge);
            for(int side=-1;side<=1;side+=2)
                Bar(steps,new Vector3(side*.42f,.40f,2.06f),new Vector3(.095f,.115f,1.32f),oak,-45);
            sound=rig.gameObject.AddComponent<AudioSource>();
            sound.playOnAwake=false;
            chain=Resources.Load<AudioClip>("Boarding/Chain");
            land=Resources.Load<AudioClip>("Boarding/Plank");
            cheer=Resources.Load<AudioClip>("Boarding/Cheer");
            rig.gameObject.SetActive(false);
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
            if(rig.gameObject.activeSelf!=deck.Playing) rig.gameObject.SetActive(deck.Playing);
            if(!deck.Playing) { previous=Phase.Free; return; }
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
                bool caught=side==f.Side && (f.Caught & (1<<slot))!=0;
                bool casting=side==f.Side && (f.Casting & (1<<slot))!=0;
                if(!caught && !casting)
                {
                    hook.localPosition=a+new Vector3(-side*.1f,.16f,0);
                    hook.localRotation=Quaternion.Euler(-24,side*90,0);
                    DrawChain(i,a,a,0);
                    continue;
                }
                var end=span.Here(f.Hook(slot));
                float travel=caught ? 1 : Mathf.Clamp01((f.Clock-Boarding.Windup)/Boarding.Flight);
                var cast=f.Station(slot)+new Vector3(side*.54f,1.47f,0);
                var b=Vector3.Lerp(cast,end,travel)+Vector3.up*(9.6f*travel*(1-travel));
                if(!caught && f.Clock<Boarding.Windup)
                    b=Vector3.Lerp(a,deck.Caster(slot,cast),Mathf.Clamp01(f.Clock*6));
                hook.localPosition=b;
                hook.localRotation=Quaternion.LookRotation(end-a)*Quaternion.Euler(360*travel,0,60);
                if(f.Stage==Phase.Haul) a=deck.Caster(slot,a);
                DrawChain(i,a,b,travel*(.08f+.028f*Vector3.Distance(a,b)));
            }
            bool laying=f.Stage==Phase.Lay;
            bool visible=laying || f.Bridged;
            board.gameObject.SetActive(visible);
            steps.gameObject.SetActive(visible);
            if(!visible) return;
            steps.localRotation=Quaternion.Euler(0,f.Side*90,0);
            var along=span.End-f.Near;
            float u=laying ? Mathf.SmoothStep(0,1,f.Progress) : 1;
            board.localScale=new Vector3(1,1,along.magnitude);
            board.localRotation=Quaternion.LookRotation(along)*Quaternion.Euler(-78*(1-u),0,0);
            var grip=Vector3.Lerp(f.Near-Vector3.right*(.21f*f.Side),f.Near,u);
            board.localPosition=grip+board.forward*(along.magnitude*.5f)+Vector3.up*(1.6f*u*(1-u));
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
