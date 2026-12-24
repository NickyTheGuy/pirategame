using UnityEngine;

namespace PirateGame.Shipwright
{
    // One shared palette material and one skinned draw per sailor. Purely visual.
    internal sealed class PirateModel
    {
        static readonly string[] Names={"Sailor","Gunner","Shipwright","Physician","BritishGunner","Captain","BritishShipwright"};
        static readonly GameObject[] Prefabs=new GameObject[Names.Length];
        static Material paint;
        static Texture palette;
        internal static Texture Palette => palette ? palette : palette=Resources.Load<Texture>("Hands/Quarterdeck");
        internal static GameObject Template(int role) => Prefabs[role] ? Prefabs[role] :
            Prefabs[role]=Resources.Load<GameObject>("Hands/"+Names[role]);

        internal readonly Transform Root;
        internal readonly int Recruit;
        readonly int role;
        readonly Transform wrist;
        Transform mallet, pail;
        readonly Joint neck,chest,armL,armR,foreL,foreR,handL,legL,legR,kneeL,kneeR;
        readonly struct Joint
        {
            readonly Transform bone;
            readonly Quaternion basis, rest;
            public Joint(Transform bone,Transform root)
            {
                this.bone=bone;
                rest=bone.localRotation;
                basis=Quaternion.Inverse(bone.parent.rotation)*root.rotation;
            }
            public void Turn(float x,float y=0,float z=0)
                => bone.localRotation=basis*Quaternion.Euler(x,y,z)*Quaternion.Inverse(basis)*rest;
        }

        internal PirateModel(int type,Transform parent,int recruit=0)
        {
            role=type;
            Recruit=recruit;
            Root=Object.Instantiate(Template(type),parent,false).transform;
            Root.name=Names[type]+" on watch";
            Root.localScale=Vector3.one*.93f;
            var body=Root.GetComponentInChildren<SkinnedMeshRenderer>();
            if(!paint)
            {
                paint=new Material(Resources.Load<Material>("DeckPaint")) {
                    name="Quarterdeck",mainTexture=Palette,color=Color.white,hideFlags=HideFlags.HideAndDontSave };
                paint.SetFloat("_Smoothness",.22f);
            }
            body.sharedMaterial=paint;
            body.localBounds=new Bounds(new Vector3(0,.14f,0),Vector3.one*2.5f);
            var bones=body.bones;
            Joint Get(string name) => new(System.Array.Find(bones,b=>b.name==name),Root);
            wrist=System.Array.Find(bones,b=>b.name=="HandR");
            neck=Get("Neck"); chest=Get("Chest");
            armL=Get("ArmL"); armR=Get("ArmR");
            foreL=Get("ForeL"); foreR=Get("ForeR"); handL=Get("HandL");
            legL=Get("LegL"); legR=Get("LegR"); kneeL=Get("ShinL"); kneeR=Get("ShinR");
        }

        void Tool(ref Transform tool,string name,bool active,float angle)
        {
            if(!active)
            {
                if(tool && tool.gameObject.activeSelf) tool.gameObject.SetActive(false);
                return;
            }
            if(!tool)
            {
                tool=new GameObject(name+" grip").transform;
                tool.SetParent(Root,false);
                var part=Object.Instantiate(Resources.Load<GameObject>("Hands/"+name),tool,false);
                part.GetComponentInChildren<MeshRenderer>().sharedMaterial=paint;
            }
            if(!tool.gameObject.activeSelf) tool.gameObject.SetActive(true);
            tool.SetPositionAndRotation(wrist.position+wrist.up*.068f+wrist.right*.017f,
                Root.rotation*Quaternion.Euler(angle,0,0));
        }

        internal void Pose(TaskAtSea action,float t)
        {
            t+=role*.81f;
            float wave=Mathf.Sin(t*2), sway=Mathf.Sin(t*.81f);
            float stride=action==TaskAtSea.Walk ? Mathf.Sin(t*11) : 0;
            float press=action==TaskAtSea.Repair ? 1 : 0, bail=action==TaskAtSea.Bail ? 1 : 0;
            float gun=action==TaskAtSea.Gun ? 1 : 0;
            float lift=.5f+.5f*Mathf.Cos(t*4.65f);
            float work=press+gun+bail;
            float strike=.5f+.5f*Mathf.Sin(t*10);
            float hold=action==TaskAtSea.Ready ? role switch { 3=>56, 6=>71, 1=>22, _=>0 } : 0;
            legL.Turn(26*stride); legR.Turn(-26*stride);
            kneeL.Turn(29*Mathf.Max(0,-stride)); kneeR.Turn(29*Mathf.Max(0,stride));
            chest.Turn(1.8f+wave+gun*23+press*37+bail*(13+58*lift),sway*3+stride*5,bail*12);
            neck.Turn(-wave-press*6+gun*4+bail*12,12*sway*(1-work),sway*4);
            armL.Turn(-19*stride-8*work-23*gun-press*14-bail*29,-hold*.23f,3+hold*.18f);
            armR.Turn(19*stride-work*13-press*(35-13*strike)-gun*23-bail*38,work*8,-4);
            foreL.Turn(-4-hold-press*28-gun*15-bail*26,-hold*.17f);
            foreR.Turn(-6-press*(71-50*strike)-gun*(16+9*wave)-bail*(55-lift*51));
            handL.Turn(hold+3);
            if (action==TaskAtSea.Stunned)
            {
                chest.Turn(30+4*wave,0,5*sway);
                neck.Turn(22);
                armL.Turn(-35,0,14); armR.Turn(-33,0,-14);
                foreL.Turn(-78); foreR.Turn(-64);
            }
            Tool(ref mallet,"Mallet",press>0,-12+88*strike);
            Tool(ref pail,"Pail",bail>0,94*Mathf.Pow(1-lift,3));
        }
    }

    internal sealed class CrewDisplay
    {
        readonly PirateModel[] bodies=new PirateModel[Crew.Capacity];
        readonly Transform parent;
        internal CrewDisplay(Transform root) => parent=root;
        internal void Clear()
        {
            for(int i=0;i<bodies.Length;i++) Remove(i);
        }
        void Remove(int i)
        {
            if(bodies[i]!=null && bodies[i].Root) Object.Destroy(bodies[i].Root.gameObject);
            bodies[i]=null;
        }

        internal void Show(Crew hands,CrewWatch watch,bool lost)
        {
            float blend=1-Mathf.Exp(-19*Time.deltaTime);
            for(int i=0;i<bodies.Length;i++)
            {
                var pose=watch.Poses[i];
                var m=bodies[i];
                if(m!=null && m.Recruit!=pose.Recruit) { Remove(i); m=null; }
                if(pose.Recruit==0) continue;
                if(pose.Health.Dead) { if(m!=null) Remove(i); continue; }
                if(m==null)
                {
                    var h=hands.Find(pose.Recruit);
                    if(h==null) continue;
                    bodies[i]=m=new PirateModel((int)h.Specialty,parent,h.Id);
                    m.Root.localPosition=pose.Feet;
                }
                m.Root.localPosition=Vector3.Lerp(m.Root.localPosition,pose.Feet,blend);
                m.Root.localRotation=Quaternion.Slerp(m.Root.localRotation,Quaternion.Euler(0,pose.Facing,0),blend);
                m.Pose(lost ? TaskAtSea.Ready : pose.Action,Time.time);
            }
        }
    }
}
