using UnityEngine;

namespace PirateGame.Shipwright
{
    // Deck-space cosmetics. No contact or inventory decisions happen here.
    internal sealed class RumBottle
    {
        readonly Transform root;
        internal const float PourAt=2.02f, PourEnd=2.91f;
        readonly Renderer glass;
        readonly MaterialPropertyBlock open=new();
        const int Count=46;
        const float GripHeight=.197f, LipHeight=.235f-GripHeight;
        Transform[] drops;
        static Material gold,glint;

        internal RumBottle(Transform owner)
        {
            root=new GameObject("Rum in hand").transform;
            root.SetParent(owner,false);
            var model=Object.Instantiate(Resources.Load<GameObject>("Goods/RumBottle"),root,false);
            model.transform.localPosition=Vector3.down*GripHeight;
            model.transform.localRotation=Quaternion.Euler(0,180,0)*model.transform.localRotation;
            glass=model.GetComponentInChildren<MeshRenderer>();
        }

        internal bool Visible => root.gameObject.activeSelf;

        internal void Hide()
        {
            root.gameObject.SetActive(false);
        }

        void Prepare()
        {
            static Material Liquid(Color color)
            {
                var m=new Material(Resources.Load<Material>("DeckPaint")) { color=color, hideFlags=HideFlags.HideAndDontSave };
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor",color*.52f);
                m.SetFloat("_Smoothness",.84f);
                return m;
            }
            if(!gold) gold=Liquid(new Color(1,.48f,.09f));
            if(!glint) glint=Liquid(new Color(1,.87f,.52f));
            drops=new Transform[Count];
            var pool=new GameObject("Rum splash").transform;
            pool.SetParent(root,false);
            var bead=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var collider=bead.GetComponent<Collider>();
            collider.enabled=false;
            Object.Destroy(collider);
            bead.transform.SetParent(pool,false);
            bead.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            for(int i=0;i<Count;i++)
            {
                var drop=i==0 ? bead : Object.Instantiate(bead,pool,false);
                drop.GetComponent<Renderer>().sharedMaterial=i%4==2 ? glint : gold;
                drops[i]=drop.transform;
                drop.SetActive(false);
            }
        }

        internal void Show(Vector3 grip,Quaternion tilt,RumTarget target,Quaternion yaw,float time)
        {
            root.gameObject.SetActive(true);
            root.SetPositionAndRotation(grip,tilt);
            if(time>1.28f)
            {
                var lip=root.TransformPoint(0,LipHeight,0);
                var up=root.up;
                open.SetVector("_BottleLip",new Vector4(up.x,up.y,up.z,-Vector3.Dot(lip,up)));
                glass.SetPropertyBlock(open);
            }
            else if(glass.HasPropertyBlock()) glass.SetPropertyBlock(null);
            if(time>0 && drops==null) Prepare();
            if(drops==null) return;
            var mouth=root.TransformPoint(0,LipHeight,0);
            var travel=target.Mouth-mouth;
            const float flight=.23f;
            for(int i=0;i<Count;i++)
            {
                var drop=drops[i];
                bool stream=i<16;
                float age=Mathf.Repeat(time-PourAt+i*.071f,stream ? flight : .37f);
                float launch=time-age-(stream ? 0 : flight);
                // A few beads left on the cheek fly off in the direction of the slap.
                bool flick=time>=PirateModel.SlapAt && i<7;
                if(flick) age=time-PirateModel.SlapAt;
                bool visible=flick ? age<.24f : launch>=PourAt && launch<PourEnd;
                if(drop.gameObject.activeSelf!=visible) drop.gameObject.SetActive(visible);
                if(!visible) continue;
                float width=.009f+.003f*Mathf.Sin(i*47);
                Vector3 velocity;
                if(flick)
                {
                    velocity=yaw*new Vector3(-1.9f+.53f*Mathf.Cos(i*3),1.09f+.47f*Mathf.Sin(i*4),
                        .32f+.65f*Mathf.Cos(i*8));
                    width*=.62f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.14f,.24f,age)));
                    drop.position=target.Cheek+Vector3.up*.035f+velocity*age-Vector3.up*(4.905f*age*age);
                }
                else if(stream)
                {
                    velocity=travel/flight+Vector3.up*(4.905f*flight);
                    drop.position=mouth+velocity*age-Vector3.up*(4.905f*age*age);
                    width+=.001f;
                }
                else
                {
                    velocity=new Vector3(Mathf.Sin(i*17)*.69f,1.12f+.63f*Mathf.Sin(i*34),Mathf.Cos(i*17)*.69f);
                    drop.position=target.Mouth+velocity*age-Vector3.up*(4.905f*age*age);
                }
                velocity.y-=9.81f*age;
                drop.rotation=Quaternion.LookRotation(velocity);
                drop.localScale=new Vector3(width,width,width+velocity.magnitude*(flick ? width*1.35f : .012f));
            }
        }
    }
}
