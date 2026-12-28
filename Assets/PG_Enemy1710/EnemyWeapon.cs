using UnityEngine;
namespace PG.Enemy1710 {
    // Grip space uses Unity metres, +Z forward, +Y up. A caller owns both hands and gameplay timing.
    public sealed class EnemyWeapon : MonoBehaviour {
        public string id,family,finish,combatGrade;
        public MeshFilter[] parts;
        public Mesh[] closeMeshes,distantMeshes;
        public AnimationClip mechanism;
        public bool Distant {get;private set;}
        // Standalone players need an Animator when sampling non-legacy clips.
        // The clock belongs to the replicated shot, so no controller advances it.
        void Awake(){
            if(mechanism && !TryGetComponent<Animator>(out _))gameObject.AddComponent<Animator>();
        }
        float sampled=-1;
        void OnEnable(){sampled=-1;Ready();}
        public void SetDistant(bool far){
            if(Distant==far)return;
            Distant=far;
            for(int i=0;i<parts.Length;i++)parts[i].sharedMesh=far?distantMeshes[i]:closeMeshes[i];
        }
        // The first half second contains discharge. Reload starts at 0.5 seconds.
        public void Shot(float fraction){
            Sample(.5f*Mathf.Clamp01(fraction));
        }
        public void Reload(float fraction){
            if(mechanism)Sample(Mathf.Lerp(.5f,mechanism.length,Mathf.Clamp01(fraction)));
        }
        void Sample(float time){
            if(!mechanism || sampled==time)return;
            mechanism.SampleAnimation(gameObject,time);
            sampled=time;
        }
        public void Ready(){Sample(0);}
    }
}
