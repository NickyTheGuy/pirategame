// The sailmaker lays extra cloth across the reef points and at the
// corners. Work in the authored sheet UVs so the stitching gathers with
// the sail and all of it disappears with the existing holes and frayed edges.
void Sailmaker(float2 uv, half3 dye, float3 world, inout half3 pigment, inout float3 normal)
{
    // The fitting colours have the same red/blue ordering in gamma and
    // linear space. This also leaves undyed naval flax on the trade cut.
    float silk=step(.28,dye.r-dye.b);
    float storm=step(.21,dye.b-dye.r);
    float2 pixel=max(fwidth(uv),.00001);
    float pixelSize=max(pixel.x,pixel.y);
    float close=1-smoothstep(.004,.026,pixelSize);
    float fine=1-smoothstep(.00065,.0043,pixelSize);
    float2 edge=min(uv,1-uv);
    float hem=min(edge.x,edge.y);
    float radius=length(edge);
    float width=.021+.013*storm-.007*silk;
    float rim=1-smoothstep(width-pixelSize,width+pixelSize,hem);
    float patch=radius+silk*.57*min(edge.x,edge.y);
    float reach=.122+.061*storm-.017*silk;
    float doubler=1-smoothstep(reach-pixelSize,reach+pixelSize,patch);

    // One fine band on racing silk, twin courses on working canvas,
    // three wide rows of reinforced reef cringles on storm canvas.
    float rows=3+storm-silk;
    float band=(frac(uv.y*rows+.5)-.5)/rows;
    float breadth=.011+.006*storm-.005*silk;
    float field=smoothstep(.044,.049+pixelSize,edge.y);
    float reef=field*(1-smoothstep(breadth-pixel.y,breadth+pixel.y,abs(band)));
    float points=14+7*storm-7*silk;
    float2 local=float2((frac(uv.x*points)-.5)/points,band);
    float eye=length(local);
    float r=.0048+.0018*storm-.0015*silk;
    float boss=field*(1-smoothstep(.72*r,1.37*r+pixelSize,eye));
    float hole=field*(1-smoothstep(.27*r,.71*r+pixelSize,eye));
    float tab=field*(1-smoothstep(1.8*r,2.25*r+pixelSize,abs(local.x)+abs(local.y)*.73));
    float lip=abs(hem-width*.80);
    float thread=min(min(lip,abs(patch-reach*.94)),field>.5 ? abs(abs(band)-breadth*.79) : .25);
    float bite=(1-smoothstep(.00032,.00113+pixelSize,thread))*fine;
    float stitch=smoothstep(.19,.38,abs(frac(171*(uv.x+uv.y))-.5));
    float piping=silk*(1-smoothstep(.0015,.0031+pixelSize,abs(hem-width*1.75)));
    float binding=max(max(.68*reef+.15*tab,.83*doubler),rim);
    half3 trim=lerp(half3(.64,.45,.30),half3(.57,.205,.092),silk);
    trim=lerp(trim,half3(.19,.37,.50),storm);
    pigment*=lerp(half3(1,1,1),trim,close*(.45*binding+.53*piping));
    pigment*=1+close*(.23*boss-.91*hole-.20*tab)+bite*(.46-.82*stitch);

    // Raise the rolled seams and panel edges into the light. Reconstruct
    // both cloth directions even on the reverse face and mirrored sheets.
    float2 u=ddx(uv),v=ddy(uv);
    float3 dx=ddx(world),dy=ddy(world);
    float3 warp=dx*v.y-dy*u.y, weft=dy*u.x-dx*v.x;
    float orientation=sign(u.x*v.y-u.y*v.x);
    warp*=orientation*rsqrt(max(1e-22,dot(warp,warp)));
    weft*=orientation*rsqrt(max(1e-22,dot(weft,weft)));
    float flap=frac(14*uv.x+.5)-.5;
    float2 relief=float2(.09*sin(87.96459*uv.x)+.15*sign(flap)*(1-smoothstep(.0,.066,abs(flap))),
        .14*sign(band)*reef);
    relief+=.18*(1-smoothstep(0,.004,lip))*sign(hem-width*.8)*
        (edge.x<edge.y ? float2(sign(.5-uv.x),0) : float2(0,sign(.5-uv.y)));
    relief+=.24*(boss-hole)*local/max(eye,.0001);
    normal=normalize(normal+close*(warp*relief.x+weft*relief.y));
}
