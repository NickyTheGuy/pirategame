using PirateGame.Gunnery;
using UnityEngine;

namespace PirateGame
{
    // Time from the reliable shot, in seconds. The pan sparks before the
    // muzzle lights. The hand first travels back along the bore, then the
    // muzzle comes up and the shoulder checks it. Finish in the old stance.
    internal readonly struct PowderKick
    {
        internal readonly float slide,rise,roll,brace;
        static float Ease(float t,float a,float b) =>
            Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        internal PowderKick(float age,bool rifle)
        {
            float t=age-GunEffects.FlashAt;
            if(t<=0 || t>=.55f) { this=default; return; }
            float hit=Ease(t,0,rifle ? .035f : .042f);
            float take=Ease(t,.016f,.12f)-Ease(t,.138f,.39f);
            float catchUp=Ease(t,.132f,.27f)-Ease(t,.33f,.55f);
            float turn=Ease(t,.004f,rifle ? .081f : .097f)-Ease(t,.108f,.338f);
            slide=hit*(1-Ease(t,.052f,.244f));
            rise=turn-(rifle ? .104f : .147f)*catchUp;
            roll=(.32f*turn+.68f*take)-.36f*catchUp;
            brace=take-.25f*catchUp;
        }
    }
}
