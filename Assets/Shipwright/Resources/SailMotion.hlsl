// The spar and all four seams stay on the shot surface. A travelling fold
// takes up the loose cloth as it comes in. The body catches up under load.
float3 FillPanel(float2 uv,float4 belly,float spread,float phase)
{
    float2 inside=saturate(4*uv*(1-uv));
    float tension=inside.x*inside.y;
    float air=abs(belly.w);
    float loose=1-spread;
    float crease=sin(uv.y*31+uv.x*3.2+sin(uv.x*16)*.8);
    float wave=sin(phase-uv.y*4.9+uv.x*2.6)+.33*sin(2.31*phase-uv.y*9+uv.x*13);
    float fold=loose*(.065*crease+.024*sin(uv.y*55+uv.x*4));
    float breath=spread*(.18*belly.w+air*.081*wave);
    float sag=loose*.071+spread*.108*(1-air);
    return tension*(belly.xyz*(fold+breath)-float3(0,sag,0));
}
