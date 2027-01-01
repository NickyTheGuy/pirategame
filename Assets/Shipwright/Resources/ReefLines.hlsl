// The boltrope and reef bands share the panel's gather. Running lines
// retain their fixed deck or spar ends as the sheets pay out and draw in.
float3 ReefLine(float3 p,float4 tag,float3 gathered,float hoist)
{
    float hits=tag.y>0 ? _Sheets.y : _Sheets.x;
    if(hits<0 || hits>3) return 0;
    int slot=(int)round(tag.z*255);
    if(slot==0) return gathered;
    float4 pull=_Pull[slot-1];
    float u=round(tag.w*255)/7;
    float travel=(1-hoist)*(1-u);
    p+=travel*pull.xyz;
    p.y-=4*u*travel*pull.w;
    return p;
}
