#ifndef PG_LOCAL_LIFT
#define PG_LOCAL_LIFT

TEXTURE2D(_Wash);
SAMPLER(sampler_Wash);

// The local solver follows the ship. Fade its contribution over
// the outer 32 metres, before any side of the square simulation ends.
float patchWeight(float2 uv)
{
    return 1-smoothstep(.24,.49,length(uv-.5));
}

// Advance the last solved displacement by the unconsumed fraction
// of a 30 Hz tick. Both positions and normals use this same instant.
float _WashDt;
float WashHeight(float2 uv)
{
    float2 h=SAMPLE_TEXTURE2D_LOD(_Wash,sampler_Wash,uv,0).xy;
    return h.x+_WashDt*h.y;
}

float LocalLift(float2 uv)
{
    float lift = WashHeight(uv);
    return lift * (patchWeight(uv) * rsqrt(1+lift*lift/(.24*.24)));
}
#endif
