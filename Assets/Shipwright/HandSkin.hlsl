// All eight portrait atlases share the same UV island on the back of the
// right hand. Use a filtered patch for the colour and retain only relief
// from the close camera's separate, higher resolution finger map.
TEXTURE2D(_HandSkin);
SAMPLER(sampler_HandSkin);
half3 HandAlbedo(half3 detail)
{
    half3 skin=SAMPLE_TEXTURE2D_LOD(_HandSkin,sampler_HandSkin,float2(.618,.86),4).rgb;
    return skin*clamp(1+.64*(detail.r/.38-1),.6,1.35);
}
