using System;
using UnityEngine;
using PG.CrewBases1710;
namespace PG.Enemy1710 {
    // One skinned renderer on the current wardrobe. No second Animator, body or rig.
    [DefaultExecutionOrder(500), DisallowMultipleComponent]
    public sealed class EnemyOutfit : MonoBehaviour {
        [Serializable] public sealed class Uniform {
            public string id,fleet,role,gun,melee,finish;
            public int tier,mask,near,far;
            public bool hasHat;
            public Mesh closeMesh,distantMesh;
            public Material cloth;
        }
        [Serializable] public sealed class Roster { public Uniform[] outfits; }
        public Roster roster;
        public EnemyArmoury weapons;
        public SkinnedMeshRenderer clothing;
        public string initialUniform="EC-SC3",initialIdentity="Edmund";
        public float farMetres=11f;
        public bool automaticDistance=true;
        public Uniform Current {get;private set;}
        public bool Distant {get;private set;}
        public CrewWardrobe Wardrobe {get;private set;}
        CrewWardrobe.Piece piece;
        Transform eye;
        EnemyWeapon gun,blade;
        public EnemyWeapon Held {get;private set;}
        // Parent to the game's metre-scale grip, after its aim and hand targets are resolved.
        // Maintain one instance of each visual on this actor. Hiding never grants a reload.
        public EnemyWeapon ShowWeapon(Transform grip,bool melee=false){
            if(!grip)throw new ArgumentNullException(nameof(grip));
            if(Current==null)throw new InvalidOperationException("Select an outfit first");
            bool separate=melee&&!string.IsNullOrEmpty(Current.melee);
            var visual=separate?blade:gun;
            if(!visual){
                visual=Instantiate(Weapon(melee),grip,false);
                if(separate)blade=visual;else gun=visual;
            }
            if(Held&&Held!=visual)Held.gameObject.SetActive(false);
            Held=visual;
            if(visual.transform.parent!=grip)visual.transform.SetParent(grip,false);
            visual.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            visual.SetDistant(Distant);
            visual.gameObject.SetActive(true);
            return visual;
        }
        public void Stow(){
            if(Held)Held.gameObject.SetActive(false);
            Held=null;
        }
        void Release(){
            Stow();
            if(gun)Destroy(gun.gameObject);
            if(blade)Destroy(blade.gameObject);
            gun=null;blade=null;
        }
        void OnDestroy(){Release();}
        void OnDisable(){Stow();}
        void Awake(){
            Wardrobe=GetComponent<CrewWardrobe>();
            piece=Array.Find(Wardrobe.Library.items,x=>x.id==clothing.name);
            Wear(initialUniform,initialIdentity);
        }
        public bool Assign(string fleet,string role,int shipTier,string identity){
            if(shipTier<1||shipTier>9)return false;
            var selected=Array.Find(roster.outfits,q=>q.fleet==fleet&&q.role==role&&q.tier==1+(shipTier-1)/3);
            return selected!=null && Wear(selected.id,identity);
        }
        public bool Wear(string id,string identity=null){
            var q=Array.Find(roster.outfits,u=>u.id==id);
            if(q==null || (identity!=null&&!Array.Exists(Wardrobe.Library.identities,x=>x.id==identity)))return false;
            if(identity!=null)Wardrobe.SelectIdentity(identity);
            if(Current!=q)Release();
            Current=q;
            // Leave a ring of skin under long, open cuffs as the wrist rolls.
            piece.mask=q.mask&~8;piece.slot=q.hasHat?"Hat":"Uniform";
            clothing.sharedMaterial=q.cloth;
            SetDistant(Distant);
            Wardrobe.Replace(new[]{piece.id},Wardrobe.Fit);
            return true;
        }
        // Use the same grip pivots and issued weapons, but replace every
        // stitch of the uniform with the merchant cut before the first draw.
        internal void Tailor(string id,int mask,bool hat,Mesh mesh,Material cloth,Transform[] bones){
            Current=new Uniform{id=id,fleet=Current.fleet,role=Current.role,gun=Current.gun,melee=Current.melee,
                finish=Current.finish,tier=Current.tier,mask=mask,hasHat=hat,closeMesh=mesh,distantMesh=mesh,cloth=cloth};
            piece.mask=mask;piece.slot=hat?"Hat":"Uniform";
            clothing.bones=bones;
            clothing.sharedMaterial=cloth;
            SetDistant(Distant);
            Wardrobe.Replace(new[]{piece.id},Wardrobe.Fit);
        }
        public void SetDistant(bool far){
            Distant=far;
            if(Held)Held.SetDistant(far);
            if(Current==null)return;
            var mesh=far?Current.distantMesh:Current.closeMesh;
            if(mesh==clothing.sharedMesh)return;
            clothing.sharedMesh=mesh;
            clothing.SetBlendShapeWeight(mesh.GetBlendShapeIndex("FemaleFit"),100f*Wardrobe.Fit);
            clothing.localBounds=CrewWardrobe.CrewBounds;
        }
        public void Remove(){
            if(Current==null)return;
            Release();Wardrobe.Remove(piece.slot);Current=null;
        }
        // Both rifleman actions return the same fixed-bayonet weapon.
        public EnemyWeapon Weapon(bool melee){
            if(Current==null)return null;
            return weapons.Find(melee&&!string.IsNullOrEmpty(Current.melee)?Current.melee:Current.gun);
        }
        void Update(){
            if(!automaticDistance||Current==null)return;
            if(!eye){var c=Camera.main;if(!c)return;eye=c.transform;}
            float threshold=farMetres+(Distant?-.6f:.6f);
            bool far=(eye.position-transform.position).sqrMagnitude>threshold*threshold;
            if(far!=Distant)SetDistant(far);
        }
    }
}
