namespace PG.CrewBases1710 {
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

/// Render-side adapter. Feed only server-approved equipped cosmetics. Never scans a backpack.
[DisallowMultipleComponent]
public sealed class CrewWardrobe : MonoBehaviour {
    [Serializable] public sealed class Piece { public string id,slot,socket; public int mask,bundle,triangles; public string[] materials; }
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
    Dictionary<string,Piece> byId;
    Dictionary<string,SkinnedMeshRenderer> meshes;
    Dictionary<string,string> slots=new Dictionary<string,string>();
    Dictionary<string,int> shapes;
    SkinnedMeshRenderer skin;
    Mesh original,covered;
    int[] indices,zones,foundation;
    int lastBase=-1;
    readonly Dictionary<string,Mesh> outerLayer=new Dictionary<string,Mesh>();
    readonly Dictionary<string,Mesh> innerLayer=new Dictionary<string,Mesh>();
    void LayerCoat(){
        bool coat=meshes["Physicians-Coat"].enabled;
        foreach(var id in lining){
            var r=meshes[id];
            if(!r.enabled||!coat){
                if(outerLayer.TryGetValue(id,out var clean)&&r.sharedMesh!=clean)r.sharedMesh=clean;
                continue;
            }
            if(!innerLayer.TryGetValue(id,out var tucked)){
                var full=r.sharedMesh;
                var zone=full.uv2;
                if(zone.Length!=full.vertexCount)throw new InvalidOperationException("Missing inner layer mask "+id);
                var ids=full.triangles;var visible=new List<int>(ids.Length);
                for(int i=0;i<ids.Length;i+=3)if(zone[ids[i]].x<.5f){
                    visible.Add(ids[i]);visible.Add(ids[i+1]);visible.Add(ids[i+2]);
                }
                tucked=Instantiate(full);tucked.SetTriangles(visible,0,false);tucked.name=id+" inside coat";
                outerLayer.Add(id,full);innerLayer.Add(id,tucked);
            }
            if(r.sharedMesh!=tucked)r.sharedMesh=tucked;
        }
    }
    static readonly string[] lining={"Linen-Cropped","Surgery-Waistcoat","Verdant"};
    readonly List<int> faces=new List<int>(60396);
    void Awake(){
        Library=JsonUtility.FromJson<Catalog>(source.text);
        meshes=GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(x=>x.name);
        byId=Library.items.ToDictionary(x=>x.id);
        shapes=meshes.ToDictionary(x=>x.Key,x=>x.Value.sharedMesh.GetBlendShapeIndex("FemaleFit"));
        if(shapes.Values.Any(i=>i<0))throw new InvalidOperationException("Missing FemaleFit");
        skin=meshes["Body"]; original=skin.sharedMesh;
        if(original.subMeshCount!=1)throw new InvalidOperationException("Expected one source skin");
        indices=original.triangles;zones=original.uv2.Select(p=>Mathf.RoundToInt(p.x*256)).ToArray();
        foundation=original.uv3.Select(p=>Mathf.RoundToInt(p.x*16)).ToArray();
        if(foundation.Length!=original.vertexCount||!foundation.Contains(1)||!foundation.Contains(2))throw new InvalidOperationException("Missing linen masks");
        if(zones.Length!=original.vertexCount || indices.Length!=60396)throw new InvalidOperationException("02U zone data missing");
        for(int i=0;i<indices.Length;i+=3)
            if(foundation[indices[i]]!=foundation[indices[i+1]] || foundation[indices[i]]!=foundation[indices[i+2]] || zones[indices[i]]!=zones[indices[i+1]] || zones[indices[i]]!=zones[indices[i+2]])throw new InvalidOperationException("Zone seam lost");
        covered=Instantiate(original);covered.name="02U private visibility";skin.sharedMesh=covered;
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
    // Slot numbers come from Inventory.cs. A look supplies bundle membership, not extra item IDs.
    // The existing holster can occupy ANY accessory cell. Its visual is unique.
    public bool Equipment(int index,string lookId){
        if(index<17||index>25)return false;
        var look=Library.looks.FirstOrDefault(l=>l.id==lookId);
        if(look==null&&lookId!=null)return false;
        var next=new Dictionary<string,string>(slots);
        foreach(var p in Library.items)if(p.bundle==index)next.Remove(p.slot);
        if(look!=null)foreach(string id in look.items)if(byId[id].bundle==index)next[byId[id].slot]=id;
        slots=next;Refresh();return true;
    }
    public bool Snapshot(string style,IReadOnlyList<string> personal,float fit){
        if(personal==null||personal.Count<26)return false;
        var look=Library.looks.FirstOrDefault(l=>l.id==style);
        if(look==null)return false;
        var active=new List<string>();
        foreach(var id in look.items){
            var physical=byId[id].bundle;
            if(physical<0 || (physical>=17 && physical<=20 &&
                personal[physical]==new[]{"Hat","Shirt","Pants","Shoes"}[physical-17]))active.Add(id);
        }
        for(int i=21;i<=25;++i)if(personal[i]=="PistolHolster"){active.Add("Pistol-Frog");break;}
        Replace(active,fit);return true;
    }
    public void SetFit(float fit){
        if(!float.IsFinite(fit))throw new ArgumentOutOfRangeException(nameof(fit));
        Fit=Mathf.Clamp01(fit);
        foreach(var q in meshes)q.Value.SetBlendShapeWeight(shapes[q.Key],100*Fit);
        for(int i=0;i<Library.identities.Length;i++){
            var j=original.GetBlendShapeIndex("Face_"+Library.identities[i].id);
            skin.SetBlendShapeWeight(j,portrait==i?100:0);
        }
        skin.sharedMaterial=portrait>=0?portraits[portrait]:Fit>=.5f?femaleSkin:maleSkin;
        Refresh();
    }
    void Refresh(){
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
        LayerCoat();
        meshes["Underlayer"].enabled=(mask&16)==0;
        meshes["BaseTop"].enabled=Fit>0 && (mask&1)==0;
        int layer=(meshes["BaseTop"].enabled?2:0)|(meshes["Underlayer"].enabled?1:0);
        if(Mask==mask&&lastBase==layer)return;
        lastBase=layer;
        Mask=mask;faces.Clear();
        for(int k=0;k<indices.Length;k+=3)if((zones[indices[k]]&mask)==0&&(foundation[indices[k]]&layer)==0){
            faces.Add(indices[k]);faces.Add(indices[k+1]);faces.Add(indices[k+2]);
        }
        covered.SetTriangles(faces,0,false);
    }
    void OnDestroy(){if(covered)Destroy(covered);foreach(var m in innerLayer.Values)Destroy(m);}
}

}
