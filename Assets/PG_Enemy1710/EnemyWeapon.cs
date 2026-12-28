using UnityEngine;
namespace PG.Enemy1710 {
    // Grip space uses Unity metres, +Z forward, +Y up. A caller owns both hands and gameplay timing.
    public sealed class EnemyWeapon : MonoBehaviour {
        public string id,family,finish,combatGrade;
        public MeshFilter[] parts;
        public Mesh[] closeMeshes,distantMeshes;
        public AnimationClip mechanism;
        public bool Distant {get;private set;}
        void OnEnable(){Ready();}
        public void SetDistant(bool far){
            if(Distant==far)return;
            Distant=far;
            for(int i=0;i<parts.Length;i++)parts[i].sharedMesh=far?distantMeshes[i]:closeMeshes[i];
        }
        // The first half second contains discharge. Reload starts at 0.5 seconds.
        public void Shot(float fraction){
            if(mechanism)mechanism.SampleAnimation(gameObject,.5f*Mathf.Clamp01(fraction));
        }
        public void Reload(float fraction){
            if(mechanism)mechanism.SampleAnimation(gameObject,Mathf.Lerp(.5f,mechanism.length,Mathf.Clamp01(fraction)));
        }
        public void Ready(){if(mechanism)mechanism.SampleAnimation(gameObject,0);}
    }
}
