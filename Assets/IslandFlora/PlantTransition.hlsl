#ifndef WINDWARD_PLANT_FADE
#define WINDWARD_PLANT_FADE
// The mesh and its atlas view use opposite halves of the same coverage test.
float PlantNoise(float2 pixel)
{
    return frac(52.9829189*frac(dot(floor(pixel),float2(.06711056,.00583715))));
}
float CardWeight(float d,float range)
{
    return smoothstep(.68,1,d/range);
}
#ifndef WINDWARD_CARD
void FadePlant(float4 pos)
{
    float noise=PlantNoise(pos.xy);
    #if defined(LOD_FADE_CROSSFADE)
        float f=unity_LODFade.x;
        float lodNoise=PlantNoise(pos.yx+float2(13,57));
        clip(f-(f>=0?lodNoise:-lodNoise));
    #endif
    if(_PlantRange!=0)
    {
        float d=distance(_WorldSpaceCameraPos,UNITY_MATRIX_M._m03_m13_m23);
        float radius=_PlantRange;
        if(radius<0)radius=-radius*clamp(.78+.0022*length(UNITY_MATRIX_M._m00_m10_m20),.84,1.15);
        clip(noise-CardWeight(d,radius));
    }
}
#endif
#endif
