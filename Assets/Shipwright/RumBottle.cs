using UnityEngine;

namespace PirateGame.Shipwright
{
    // Deck-space cosmetics. No contact or inventory decisions happen here.
    internal sealed class RumBottle
    {
        readonly Transform root;
        readonly AudioSource source;
        readonly Renderer glass;
        readonly MaterialPropertyBlock open=new();
        const int Count=46;
        const float GripHeight=.197f, LipHeight=.235f-GripHeight;
        Transform[] drops;
        static Material gold,glint;
        static AudioClip splash,slap;
        float previous;

        internal RumBottle(Transform owner)
        {
            root=new GameObject("Rum in hand").transform;
            root.SetParent(owner,false);
            var model=Object.Instantiate(Resources.Load<GameObject>("Goods/RumBottle"),root,false);
            model.transform.localPosition=Vector3.down*GripHeight;
            model.transform.localRotation=Quaternion.Euler(0,180,0)*model.transform.localRotation;
            glass=model.GetComponentInChildren<MeshRenderer>();
            source=root.gameObject.AddComponent<AudioSource>();
            source.spatialBlend=1;
            source.minDistance=1.8f;
            source.maxDistance=15;
            source.playOnAwake=false;
        }

        internal bool Visible => root.gameObject.activeSelf;

        internal void Hide()
        {
            root.gameObject.SetActive(false);
            previous=0;
        }

        // Short filtered noise bursts for the liquid and broad palm contact.
        static AudioClip Sound(bool palm)
        {
            const int rate=24000;
            var data=new float[palm ? 4800 : 24000];
            var random=new System.Random(palm ? 51 : 26);
            float low=0;
            for(int i=0;i<data.Length;i++)
            {
                float t=i/(float)rate;
                float noise=(float)random.NextDouble()*2-1;
                low+=.28f*(noise-low);
                data[i]=palm ? (.52f*noise+.3f*Mathf.Sin(1180*t))*Mathf.Exp(-34*t)+low*.34f*Mathf.Exp(-22*t)
                    : (.22f*low+.04f*noise)*Mathf.Sin(Mathf.PI*t)*(.72f+.28f*Mathf.Sin(t*48));
            }
            var clip=AudioClip.Create(palm ? "Palm" : "Pour",data.Length,1,rate,false);
            clip.hideFlags=HideFlags.HideAndDontSave;
            clip.SetData(data,0);
            return clip;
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
            if(!splash) splash=Sound(false);
            if(!slap) slap=Sound(true);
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
            if(previous<2.06f && time>=2.06f && time<2.3f) source.PlayOneShot(splash);
            if(previous<PirateModel.SlapAt && time>=PirateModel.SlapAt && time<5) source.PlayOneShot(slap);
            previous=time;
            if(drops==null) return;
            var mouth=root.TransformPoint(0,LipHeight,0);
            var travel=target.Face-mouth;
            for(int i=0;i<Count;i++)
            {
                var drop=drops[i];
                bool stream=i<16;
                float age=Mathf.Repeat(time-2.02f+i*.071f,stream ? .23f : .37f);
                float launch=time-age-(stream ? 0 : .23f);
                // A few beads left on the cheek fly off in the direction of the slap.
                bool flick=time>=PirateModel.SlapAt && i<7;
                if(flick) age=time-PirateModel.SlapAt;
                bool visible=flick ? age<.24f : launch>=2.02f && launch<2.91f;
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
                    velocity=travel/.23f+Vector3.up*1.13f;
                    drop.position=mouth+velocity*age-Vector3.up*(4.905f*age*age);
                    width+=.001f;
                }
                else
                {
                    velocity=new Vector3(Mathf.Sin(i*17)*.69f,1.12f+.63f*Mathf.Sin(i*34),Mathf.Cos(i*17)*.69f);
                    drop.position=target.Face+velocity*age-Vector3.up*(4.905f*age*age);
                }
                velocity.y-=9.81f*age;
                drop.rotation=Quaternion.LookRotation(velocity);
                drop.localScale=new Vector3(width,width,width+velocity.magnitude*(flick ? width*1.35f : .012f));
            }
        }
    }
}
