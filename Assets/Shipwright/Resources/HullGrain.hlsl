#ifndef PIRATE_HULL_GRAIN
#define PIRATE_HULL_GRAIN

// Local plank metres. The two ends run different distances along the
// grain, with a short, sometimes nearly closed fork off the main check.
// Return the dark opening and the narrow strip of lifted wood beside it.
float2 HullSplit(float2 p,float radius,float2 grain,float chip)
{
    float2 hand=p.x<0 ? grain.yx : grain;
    float3 roll=frac(hand.x*float3(7.13,11.37,5.91)+hand.y*float3(3.71,4.21,9.53));
    float run=max(0,abs(p.x)-.82*radius);
    float tip=saturate(1-run/(.16+.41*hand.x));
    float bend=abs(frac(run*(4+3*roll.y)+roll.z)-.5)-.25;
    float seam=p.y+(hand.y-.5)*min(.15,.84*radius)
        +(.19*roll.x-.095)*run+.031*bend+.006*chip;
    float fork=(roll.z-.5)*.92*max(0,run-.035-.14*roll.y);
    float gap=min(abs(seam),abs(seam-fork)+.005);
    float width=(.008+.015*roll.y)*tip;
    float dark=1-smoothstep(width-.004,width+.006,gap);
    float peel=1-smoothstep(width+.002,width+.019,gap);
    return float2(dark,(1-dark)*peel*(.7+.3*chip))*saturate(5*tip);
}
#endif
