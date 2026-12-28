using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace PG.CrewBases1710 {
/// Display for the server-approved Inventory.Stowed appearance word. Call Attach after Awake.
[DisallowMultipleComponent, DefaultExecutionOrder(10200)]
public sealed class PistolSling : MonoBehaviour {
    public ushort Appearance { get; private set; }
    public int Capacity => Appearance & 7;
    public int Tier { get; private set; }
    public SkinnedMeshRenderer Leather => Capacity == 0 ? null : models[Capacity];
    public Transform Seat(int i) => seats[i];
    static readonly string[] grades = {null,"Issue","Purchase","Presentation"};
    static readonly string[] fits = {"LightM","VestM",null,"LightF","VestF","CoatF"};
    static readonly string[] replaced = {"Pistol-Frog","Captains-Baldric","Silver-Rosette","Broad-Crossbelt"};
    readonly Dictionary<Renderer,bool> overlaps = new();
    readonly SkinnedMeshRenderer[] models = new SkinnedMeshRenderer[5];
    readonly Mesh[] patterns = new Mesh[5];
    readonly Dictionary<string,SkinnedMeshRenderer> garments = new();
    Matrix4x4 chestBind;
    // The inspection mannequin can alternate several outfits every frame.
    // A fitted mesh is immutable. Each renderer supplies its own bones and swing.
    sealed class Cut {
        public (Mesh pattern,float fit,string coat,string vest,string shirt,string apron) key;
        public Mesh leather;
        public int users;
    }
    static readonly List<Cut> cuts=new();
    Cut fitted;
    void ReleaseCut() {
        if(fitted==null)return;
        fitted.users--;
        fitted=null;
        // Keep a small working set for outfit changes. Never evict a worn cut.
        if(cuts.Count<=12)return;
        int i=cuts.FindIndex(c=>c.users==0);
        if(i<0)return;
        Destroy(cuts[i].leather);
        cuts.RemoveAt(i);
    }
    readonly Transform[] seats = new Transform[4];
    readonly Pose[,] rest = new Pose[5,4];
    readonly GameObject[,] pool = new GameObject[4,4];
    readonly Material[] paint = new Material[4];
    Transform mount,leftKnee,rightKnee;
    float previousSwing = -1;
    static readonly float[] lowest = {0,1.012f,.946f,.915f,.876f};
    CrewWardrobe wearer;
    bool covered;

    static Transform Part(Transform parent,string id,Matrix4x4 local) {
        var child = new GameObject(id) {layer=parent.gameObject.layer}.transform;
        child.SetParent(parent,false);
        child.SetLocalPositionAndRotation(local.GetColumn(3),local.rotation);
        child.localScale=local.lossyScale;
        return child;
    }
    public static PistolSling Attach(CrewWardrobe w) {
        if(!w || !w.Surface) throw new InvalidOperationException("Attach to a live 02U wardrobe after Awake");
        if(w.TryGetComponent<PistolSling>(out var old)) return old;
        var prefab=Resources.Load<GameObject>("SlingRack02U");
        if(!prefab) throw new InvalidOperationException("Install PG_Slings1710");
        var sling=w.gameObject.AddComponent<PistolSling>();
        try { sling.Bind(w,prefab); }
        catch { Destroy(sling); throw; }
        return sling;
    }
    void Bind(CrewWardrobe w, GameObject prefab) {
        wearer=w;
        var target=w.GetComponentsInChildren<Transform>(true).GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
        var source=prefab.GetComponentsInChildren<Transform>(true).GroupBy(t=>t.name).ToDictionary(g=>g.Key,g=>g.First());
        foreach(string id in replaced)
            if(target.TryGetValue(id,out var t) && t.TryGetComponent<Renderer>(out var item)) overlaps.Add(item,false);
        var root=prefab.transform;
        chestBind=root.worldToLocalMatrix*source["UpperChest"].localToWorldMatrix;
        foreach(var part in w.GetComponentsInChildren<SkinnedMeshRenderer>(true)) garments[part.name]=part;
        leftKnee=target["LeftLowerLeg"];
        rightKnee=target["RightLowerLeg"];
        mount=Part(target["UpperChest"],"Pistol seats",source["UpperChest"].worldToLocalMatrix*root.localToWorldMatrix);
        for(int i=0;i<4;i++) {
            seats[i]=Part(mount,"Seat "+(i+1),Matrix4x4.identity);
            seats[i].localScale=Vector3.one*SlingLeather.Scale;
        }
        for(int n=1;n<=4;n++) {
            var original=source["Tripo"+n].GetComponent<SkinnedMeshRenderer>();
            var part=Part(transform,original.name,root.worldToLocalMatrix*original.transform.localToWorldMatrix);
            var r=models[n]=part.gameObject.AddComponent<SkinnedMeshRenderer>();
            r.enabled=false;
            r.sharedMesh=patterns[n]=original.sharedMesh;
            r.sharedMaterials=original.sharedMaterials;
            r.bones=Array.ConvertAll(original.bones,b=>target[b.name]);
            r.rootBone=target[original.rootBone.name];
            r.localBounds=original.localBounds;
            r.updateWhenOffscreen=true;
            for(int j=0;j<n;j++) {
                Vector3 Point(string tag)=>root.InverseTransformPoint(source[n+tag+j].position);
                var grip=Point("Grip");
                rest[n,j]=new Pose(SlingLeather.Seat(grip),Quaternion.LookRotation(Point("Nose")-grip,Point("Sight")-grip));
            }
        }
        mount.gameObject.SetActive(false);
    }
    GameObject Pistol(int j,int grade) {
        if(pool[j,grade])return pool[j,grade];
        string path="Pistols/"+grades[grade];
        var gun=Resources.Load<GameObject>(path+"Far").transform;
        var axis=gun.Find("Forward").position-gun.position;
        var turn=Quaternion.LookRotation(axis,gun.Find("Up").position-gun.position);
        var correction=Matrix4x4.TRS(gun.position,turn,Vector3.one*axis.magnitude).inverse;
        if(!paint[grade]) {
            paint[grade]=new Material(Resources.Load<Shader>("Pistols/Flintlock"));
            paint[grade].SetTexture("_Grain",Resources.Load<Texture>(path));
        }
        var item=Part(seats[j],grades[grade],Matrix4x4.identity);
        foreach(var src in gun.GetComponentsInChildren<MeshFilter>()) {
            var p=Part(item,src.name,correction*src.transform.localToWorldMatrix);
            p.gameObject.AddComponent<MeshFilter>().sharedMesh=src.sharedMesh;
            p.gameObject.AddComponent<MeshRenderer>().sharedMaterial=paint[grade];
        }
        return pool[j,grade]=item.gameObject;
    }
    static int Grade(ushort word,int i) => i<(word&7) ? (word>>(3+2*i))&3 : 0;
    public void Apply(ushort word) {
        int count=word&7;
        if(count>4)throw new ArgumentOutOfRangeException(nameof(word));
        word=(ushort)(word&((1<<(3+count*2))-1));
        bool changed=Capacity!=count;
        if(changed && fitted!=null) {
            Leather.sharedMesh=patterns[Capacity];
            ReleaseCut();
        }
        for(int j=0;j<4;j++) {
            int old=Grade(Appearance,j), next=Grade(word,j);
            if(old==next) continue;
            if(old!=0)pool[j,old].SetActive(false);
            if(next!=0)Pistol(j,next).SetActive(true);
        }
        Appearance=word;
        if(changed)RefreshVisibility();
        UpdateFit(changed);
    }
    void RefreshVisibility() {
        bool on=Capacity!=0 && isActiveAndEnabled;
        if(mount)mount.gameObject.SetActive(on);
        for(int i=1;i<=4;i++) if(models[i])models[i].enabled=on && i==Capacity;
        if(on==covered)return;
        foreach(var r in overlaps.Keys.ToArray()) {
            if(!r)continue;
            if(on)overlaps[r]=r.forceRenderingOff;
            r.forceRenderingOff=on||overlaps[r];
        }
        covered=on;
    }
    static int Size(IReadOnlyDictionary<string,string> worn) {
        if(worn.ContainsKey("Coat") || (worn.TryGetValue("Apron",out var bib)&&bib=="Pitch-Apron"))return 2;
        if(!worn.TryGetValue("Waistcoat",out var vest))return 0;
        return vest=="Surgery-Waistcoat" || vest=="Captains-Brocade" ? 2 : 1;
    }
    void UpdateFit(bool force) {
        if(Capacity==0)return;
        int tier=Size(wearer.Worn);
        float f=Mathf.Clamp01(wearer.Fit);
        // Measure in bind space, independent of actor scale or the animation clip.
        // These lengths allow for the longest finish even with an empty case.
        float knee=Mathf.Max(mount.InverseTransformPoint(leftKnee.position).y,
                             mount.InverseTransformPoint(rightKnee.position).y);
        float start=.589f+(lowest[Capacity]-.876f)*.66f;
        float swing=.47f*Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(start,start+.230f,knee));
        var worn=wearer.Worn;
        worn.TryGetValue("Coat",out var coat);
        worn.TryGetValue("Waistcoat",out var vest);
        worn.TryGetValue("Shirt",out var shirt);
        worn.TryGetValue("Apron",out var apron);
        var r=Leather;
        var key=(patterns[Capacity],f,coat,vest,shirt,apron);
        if(fitted==null || fitted.key!=key) {
            ReleaseCut();
            foreach(var cut in cuts)if(cut.key==key && cut.leather){fitted=cut;break;}
            if(fitted==null) {
                var surface=new SlingLeather(r,chestBind);
                surface.Add(garments[shirt??"Body"],f);
                if(vest!=null)surface.Add(garments[vest],f);
                if(coat!=null)surface.Add(garments[coat],f);
                if(apron=="Pitch-Apron")surface.Add(garments[apron],f);
                fitted=new Cut {key=key,leather=surface.Fit(patterns[Capacity],fits[tier],fits[tier+3],f)};
            } else cuts.Remove(fitted);
            cuts.Add(fitted);
            fitted.users++;
            r.sharedMesh=fitted.leather;
            Tier=tier;
            force=true;
        }
        if(!force && Mathf.Abs(swing-previousSwing)<.00001f)return;
        previousSwing=swing;
        float arc=Mathf.Sin(swing);
        r.SetBlendShapeWeight(r.sharedMesh.GetBlendShapeIndex("SwingSin"),100*arc);
        r.SetBlendShapeWeight(r.sharedMesh.GetBlendShapeIndex("SwingCos"),100*(1-Mathf.Cos(swing)));
        var pivot=new Vector3(0,1.423f,.285f);
        var rotation=Quaternion.AngleAxis(-swing*Mathf.Rad2Deg,Vector3.right);
        var shift=pivot+new Vector3(0,.057f,.012f)*arc+Vector3.forward*(.019f*f-(tier==0?.031f:tier==1?.020f:0f));
        for(int j=0;j<Capacity;j++) {
            var p=rest[Capacity,j];
            seats[j].SetLocalPositionAndRotation(rotation*(p.position-pivot)+shift,rotation*p.rotation);
        }
    }
    void LateUpdate()=>UpdateFit(false);
    void OnEnable(){if(wearer){RefreshVisibility();UpdateFit(true);}}
    void OnDisable(){if(wearer)RefreshVisibility();}
    void OnDestroy() {
        ReleaseCut();
        if(cuts.TrueForAll(c=>c.users==0)) {
            foreach(var cut in cuts)if(cut.leather)Destroy(cut.leather);
            cuts.Clear();
        }
        if(mount)Destroy(mount.gameObject);
        foreach(var r in models)if(r)Destroy(r.gameObject);
        foreach(var m in paint)if(m)Destroy(m);
    }
}
}
