namespace PG.CrewBases1710 {
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

/// Render-side adapter. Feed only server-approved equipped cosmetics. Never scans a backpack.
[DisallowMultipleComponent]
public sealed class CrewWardrobe : MonoBehaviour {
    [Serializable] public sealed class Piece {
        public string id,slot,socket; public int mask,bundle,triangles; public string[] materials;
        internal Piece Copy()=>(Piece)MemberwiseClone();
    }
    [Serializable] public sealed class Look { public string id; public bool female,study; public string[] items; }
    [Serializable] public sealed class Dye { public string id,color; public bool metal; }
    [Serializable] public sealed class Identity { public string id,hair,beard; public bool female; }
    [Serializable] public sealed class Catalog { public Identity[] identities; public Piece[] items; public Look[] looks; public Dye[] dyes; }
    public TextAsset source;
    public Material maleSkin,femaleSkin;
    public string defaultLook="SailorA",defaultIdentity="";
    public Material[] portraits;
    public Identity Character {get;private set;}
    int portrait=-1;
    public void SelectIdentity(string id,bool keepClothing=false){
        int i=Array.FindIndex(Library.identities,q=>q.id==id);
        if(i<0)throw new ArgumentException("Unknown identity",nameof(id));
        if(!keepClothing)slots.Clear();
        portrait=i; Character=Library.identities[i];
        slots["Hair"]=Character.hair;
        slots.Remove("FacialHair");
        if(!string.IsNullOrEmpty(Character.beard))slots["FacialHair"]=Character.beard;
        SetFit(Character.female?1:0);
    }
    public void ClearIdentity(){
        Character=null;portrait=-1;
        slots.Remove("Hair");slots.Remove("FacialHair");SetFit(Fit);
    }
    public void UnequipAll(){Replace(Array.Empty<string>(),Fit);}
    public void Restyle(string hair,string beard=null){
        if(hair==null||!byId.TryGetValue(hair,out var h)||h.slot!="Hair")throw new ArgumentException("Invalid hair");
        if(!string.IsNullOrEmpty(beard)&&(!byId.TryGetValue(beard,out var b)||b.slot!="FacialHair"))throw new ArgumentException("Invalid beard");
        slots["Hair"]=hair;slots.Remove("FacialHair");
        if(!string.IsNullOrEmpty(beard))slots["FacialHair"]=beard;
        Refresh();
    }
    public Catalog Library {get;private set;}
    public int Mask {get;private set;}=-1;
    public float Fit {get;private set;}
    public IReadOnlyDictionary<string,string> Worn=>slots;
    public SkinnedMeshRenderer Surface=>skin;
    // Root carries the 100x FBX import scale. Each 0.025 local half-extent
    // leaves 2.5 m before actor scale, covering lunges and falls without
    // pulling off-camera clothes into every shadow cascade.
    internal static readonly Bounds CrewBounds=new(Vector3.zero,Vector3.one*.05f);
    Dictionary<string,Piece> byId;
    Dictionary<string,SkinnedMeshRenderer> meshes;
    Dictionary<string,string> slots=new Dictionary<string,string>();
    Dictionary<string,int> shapes;
    SkinnedMeshRenderer skin;
    Mesh original,covered;
    // Many sailors share the same imported body. Validate its masks once,
    // then share the visible parts between sailors in the same outfit.
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Mesh,Topology> topologies=new();
    Topology visibility;
    Topology sharedSkin;
    internal bool ShareBody {get;set;}

    // The low work-shoe front needs a different cut from the buckled shoe,
    // even though they share the same body mask. Keep it in the cache key.
    const int WorkInstep=1<<16;
    sealed class Topology {
        readonly int[] indices,zones,foundation;
        readonly bool[] instep;
        readonly Dictionary<(int mask,int layer),int[]> cuts=new();
        readonly Dictionary<(int mask,int layer),Mesh> patterns=new();
        internal int wearers;

        internal Mesh Outfit(Mesh original,int mask,int layer){
            if(patterns.TryGetValue((mask,layer),out var mesh))return mesh;
            mesh=BodyCut.Make(original,Faces(mask,layer));
            mesh.name="Crew skin";
            return patterns[(mask,layer)]=mesh;
        }
        internal void Release(){
            if(--wearers!=0)return;
            foreach(var skin in patterns.Values)Destroy(skin);
            patterns.Clear();
        }

        internal Topology(Mesh original){
            indices=original.triangles;zones=original.uv2.Select(p=>Mathf.RoundToInt(p.x*256)).ToArray();
            foundation=original.uv3.Select(p=>Mathf.RoundToInt(p.x*16)).ToArray();
            // 02U FBX bind coordinates, Z up and -Y forward. Only cut faces
            // entirely under the laces. Keep the complete ankle border.
            var vertices=original.vertices;
            bool Covered(Vector3 p) => Mathf.Abs(p.x) is >.001f and <.002f &&
                p.y is >-.0015f and <-.00095f && p.z is >.0005f and <.00095f;
            instep=new bool[indices.Length/3];
            for(int k=0;k<indices.Length;k+=3)
                instep[k/3]=Covered(vertices[indices[k]]) && Covered(vertices[indices[k+1]]) &&
                    Covered(vertices[indices[k+2]]);
            if(foundation.Length!=original.vertexCount||!foundation.Contains(1)||!foundation.Contains(2))throw new InvalidOperationException("Missing linen masks");
            if(zones.Length!=original.vertexCount || indices.Length!=60396)throw new InvalidOperationException("02U zone data missing");
            for(int i=0;i<indices.Length;i+=3)
                if(foundation[indices[i]]!=foundation[indices[i+1]] || foundation[indices[i]]!=foundation[indices[i+2]] || zones[indices[i]]!=zones[indices[i+1]] || zones[indices[i]]!=zones[indices[i+2]])throw new InvalidOperationException("Zone seam lost");
        }

        Topology(Topology source){
            indices=source.indices;
            instep=source.instep;
            zones=(int[])source.zones.Clone();
            foundation=(int[])source.foundation.Clone();
        }

        internal Topology ForSleeves()=>new Topology(this);
        internal void Expose(int i)=>zones[i]=foundation[i]=0;

        internal int[] Faces(int mask,int layer){
            if(cuts.TryGetValue((mask,layer),out var saved))return saved;
            var faces=new List<int>(indices.Length);
            for(int k=0;k<indices.Length;k+=3)if((zones[indices[k]]&mask)==0&&(foundation[indices[k]]&layer)==0){
                if((layer&WorkInstep)!=0 && instep[k/3])continue;
                faces.Add(indices[k]);faces.Add(indices[k+1]);faces.Add(indices[k+2]);
            }
            return cuts[(mask,layer)]=faces.ToArray();
        }
    }
    int lastBase=-1;
    readonly Dictionary<string,Mesh> outerLayer=new Dictionary<string,Mesh>();
    readonly Dictionary<string,Mesh> innerLayer=new Dictionary<string,Mesh>();
    void TuckInnerLayers(){
        bool coat=meshes["Physicians-Coat"].enabled;
        foreach(var id in lining){
            var r=meshes[id];
            bool tuck=id switch {
                "Linen-Full"=>meshes["Captains-Coat"].enabled && meshes["Captains-Brocade"].enabled,
                "Linen-Rolled"=>meshes["Surgery-Waistcoat"].enabled || meshes["Gunners-Jerkin"].enabled ||
                    meshes["Carpenters-Vest"].enabled,
                _=>coat
            };
            if(!r.enabled||!tuck){
                if(outerLayer.TryGetValue(id,out var clean)&&r.sharedMesh!=clean)r.sharedMesh=clean;
                continue;
            }
            if(!innerLayer.TryGetValue(id,out var tucked)){
                var full=r.sharedMesh;
                // The captain's long linen needs its own cut. Its lower hem
                // sits inside the brocade and coat, even in a deep crouch.
                // Keep every triangle that reaches the visible shirt.
                var hem=id=="Linen-Full" ? full.vertices : null;
                var zone=hem==null ? full.uv2 : null;
                if(zone!=null && zone.Length!=full.vertexCount)throw new InvalidOperationException("Missing inner layer mask "+id);
                var ids=full.triangles;var visible=new List<int>(ids.Length);
                for(int i=0;i<ids.Length;i+=3){
                    if(hem!=null){
                        if(hem[ids[i]].z<.01065f && hem[ids[i+1]].z<.01065f && hem[ids[i+2]].z<.01065f)continue;
                    }else if(zone[ids[i]].x>=.5f)continue;
                    visible.Add(ids[i]);visible.Add(ids[i+1]);visible.Add(ids[i+2]);
                }
                tucked=Instantiate(full);tucked.SetTriangles(visible,0,false);tucked.name=id+" tucked";
                outerLayer.Add(id,full);innerLayer.Add(id,tucked);
            }
            if(r.sharedMesh!=tucked)r.sharedMesh=tucked;
        }
    }
    static readonly string[] lining={"Linen-Full","Linen-Rolled","Linen-Cropped","Surgery-Waistcoat","Verdant"};
    // Only the patrol template issues a single uniform. Keep every hairstyle
    // and beard, but don't clone the player's unequipped inventory per guard.
    string uniformPiece;
    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<TextAsset,Catalog> catalogues=new();
    Catalog Catalogue()=>catalogues.GetValue(source,s=>JsonUtility.FromJson<Catalog>(s.text));
    bool Issued(Piece p)=>p.id==uniformPiece || p.slot=="Hair" || p.slot=="FacialHair";

    internal void PrepareUniform(string id){
        uniformPiece=id;
        var omit=new HashSet<string>(Catalogue().items.Where(p=>!Issued(p)).Select(p=>p.id));
        foreach(var r in GetComponentsInChildren<SkinnedMeshRenderer>(true)){
            if(!omit.Contains(r.name))continue;
            // Detach immediately so even the first clone has the smaller hierarchy.
            r.transform.SetParent(transform.parent,false);
            Destroy(r.gameObject);
        }
    }

    internal void UseUniform(CrewWardrobe template)=>uniformPiece=template.uniformPiece;

    void Awake(){
        if(string.IsNullOrEmpty(uniformPiece)) Library=JsonUtility.FromJson<Catalog>(source.text);
        else {
            var book=Catalogue();
            // EnemyOutfit writes the mask and slot on its own uniform.
            Library=new Catalog {identities=book.identities,dyes=book.dyes,looks=book.looks,
                items=book.items.Where(Issued).Select(p=>p.Copy()).ToArray()};
        }
        meshes=GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(x=>x.name);
        byId=Library.items.ToDictionary(x=>x.id);
        shapes=meshes.ToDictionary(x=>x.Key,x=>x.Value.sharedMesh.GetBlendShapeIndex("FemaleFit"));
        if(shapes.Values.Any(i=>i<0))throw new InvalidOperationException("Missing FemaleFit");
        skin=meshes["Body"]; original=skin.sharedMesh;
        if(original.subMeshCount!=1)throw new InvalidOperationException("Expected one source skin");
        visibility=Application.isPlaying ? topologies.GetValue(original,m=>new Topology(m)) : new Topology(original);
        if(ShareBody || !string.IsNullOrEmpty(uniformPiece)){
            sharedSkin=visibility;
            sharedSkin.wearers++;
        }else{
            covered=Instantiate(original);covered.name="02U private visibility";skin.sharedMesh=covered;
        }
        foreach(var part in meshes.Values)part.localBounds=CrewBounds;
        if(!string.IsNullOrEmpty(defaultIdentity))SelectIdentity(defaultIdentity);
        if(!string.IsNullOrEmpty(defaultLook))Preset(defaultLook);
        else UnequipAll();
    }
    public void Preset(string id,bool? female=null){
        var look=Library.looks.Single(q=>q.id==id);
        Replace(look.items,(female??Character?.female??look.female)?1:0);
    }
    public void Replace(IEnumerable<string> ids,float fit){
        var next=new Dictionary<string,string>();
        foreach(var id in ids)next.Add(byId[id].slot,id);
        if(Character!=null){
            next.Remove("Hair");next.Remove("FacialHair");
            foreach(var k in new[]{"Hair","FacialHair"})if(slots.TryGetValue(k,out var style))next[k]=style;
        }
        slots=next;SetFit(fit);
    }
    public bool Equip(string id){
        if(string.IsNullOrEmpty(id)||!byId.TryGetValue(id,out var item))return false;
        slots[item.slot]=id;Refresh();return true;
    }
    public void Remove(string slot){slots.Remove(slot);Refresh();}
    public void SetFit(float fit){
        if(!float.IsFinite(fit))throw new ArgumentOutOfRangeException(nameof(fit));
        Fit=Mathf.Clamp01(fit);
        foreach(var q in meshes)q.Value.SetBlendShapeWeight(shapes[q.Key],100*Fit);
        ApplyPortrait();
        skin.sharedMaterial=portrait>=0?portraits[portrait]:Fit>=.5f?femaleSkin:maleSkin;
        Refresh();
    }
    void ApplyPortrait(){
        for(int i=0;i<Library.identities.Length;i++){
            var j=original.GetBlendShapeIndex("Face_"+Library.identities[i].id);
            skin.SetBlendShapeWeight(j,portrait==i?100:0);
        }
    }
    // Long coats normally hide the skin under the cuff. The rehearsal
    // gathers those sleeves when a wrist bends. Keep the original skin
    // beneath the moving hem, including the far side of a rolled wrist.
    internal void AllowGatheredSleeves(){
        // The rehearsal adjusts just this actor's mask.
        if(sharedSkin!=null){
            covered=Instantiate(original);
            skin.sharedMesh=covered;
            skin.SetBlendShapeWeight(shapes["Body"],100*Fit);
            ApplyPortrait();
            sharedSkin.Release();
            sharedSkin=null;
        }
        visibility=visibility.ForSleeves();
        var bones=skin.bones;
        var bind=original.bindposes;
        var vertices=original.vertices;
        foreach(string side in new[]{"Left","Right"}){
            var wrist=bind[Array.FindIndex(bones,b=>b.name==side+"Hand")].inverse.MultiplyPoint3x4(Vector3.zero);
            var elbow=bind[Array.FindIndex(bones,b=>b.name==side+"LowerArm")].inverse.MultiplyPoint3x4(Vector3.zero);
            float radius2=(wrist-elbow).sqrMagnitude*.44f;
            for(int i=0;i<vertices.Length;i++){
                if((vertices[i]-wrist).sqrMagnitude>=radius2)continue;
                visibility.Expose(i);
            }
        }
        Mask=-1;
        Refresh();
    }

    internal int Revision {get;private set;}
    void Refresh(){
        Revision++;
        int mask=0;
        foreach(var p in Library.items){
            bool active=slots.TryGetValue(p.slot,out var id)&&p.id==id;
            meshes[p.id].enabled=active;
            if(active){
                mask|=p.mask;
                if(p.slot=="Hair"){
                    int j=meshes[p.id].sharedMesh.GetBlendShapeIndex("HatFit");
                    if(j>=0)meshes[p.id].SetBlendShapeWeight(j,slots.ContainsKey("Hat")?100:0);
                }
            }
        }
        if(string.IsNullOrEmpty(uniformPiece))TuckInnerLayers();
        meshes["Underlayer"].enabled=(mask&16)==0;
        meshes["BaseTop"].enabled=Fit>0 && (mask&1)==0;
        // Different outfits can cover the same skin. Notify before the mask shortcut.
        if(TryGetComponent<GarmentFlex>(out var flex))flex.OutfitChanged();
        int layer=(meshes["BaseTop"].enabled?2:0)|(meshes["Underlayer"].enabled?1:0);
        if(slots.TryGetValue("Footwear",out var shoes)&&shoes=="Work-Shoes")layer|=WorkInstep;
        if(Mask==mask&&lastBase==layer)return;
        lastBase=layer;
        Mask=mask;
        if(sharedSkin!=null){
            // Bones, facial blend weights and materials remain per renderer.
            skin.sharedMesh=sharedSkin.Outfit(original,mask,layer);
            skin.SetBlendShapeWeight(shapes["Body"],100*Fit);
            ApplyPortrait();
        }else covered.SetTriangles(visibility.Faces(mask,layer),0,false);
    }
    void OnDestroy(){sharedSkin?.Release();if(covered)Destroy(covered);foreach(var m in innerLayer.Values)Destroy(m);}
}

}
