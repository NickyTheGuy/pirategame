// Sum optical depth once per broadside. Interpolating in height keeps
// direct light on high rigging while a low cloud passes across the gun deck.
TEXTURE2D(_PowderDepth);
SAMPLER(sampler_PowderDepth);
float4 _PowderAcross, _PowderAhead, _PowderHeight;
float _PowderActive;

half PowderSun(float3 world)
{
    half transmission=1;
    UNITY_BRANCH if(_PowderActive>0)
    {
        float4 p=float4(world,1);
        float2 uv=float2(dot(p,_PowderAcross),dot(p,_PowderAhead));
        float level=dot(p,_PowderHeight)*(1.0/3.0);
        UNITY_BRANCH if(level<4 && all(abs(uv-.5)<.5))
        {
            half4 depths=SAMPLE_TEXTURE2D_LOD(_PowderDepth,sampler_PowderDepth,uv,0);
            half4 weight=saturate(1-abs(max(0,level)-float4(0,1,2,3)));
            half depth=dot(depths,weight);
            transmission=.29h+.71h*exp2(-1.03h*depth);
        }
    }
    return transmission;
}
