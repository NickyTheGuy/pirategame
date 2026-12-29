// Kept in one constant buffer for the full ship. The original gunnery and
// flag simulations supply the transforms. Colour and fabric UVs stay intact.
CBUFFER_START(UnityPerMaterial)
    float _Distant, _Hoist;
    float4 _HullPlan; // profile+1, waterline, waist height, signed quarterdeck rise
    float4 _MainCloth, _ForeCloth;
    float4 _MainCuts[4], _ForeCuts[4];
    float4 _Strikes[5];
    float _StrikeCount;
    float4 _Streamers[585];
    float4 _Ports[100], _Angles[100];
    float _Foot[16];
CBUFFER_END

// Colour only the last few fibres on the surviving side of a cut.
// All passes retain the same spherical clip, including the depth pass.
half4 RigCloth(float layer, float3 rest)
{
    if(layer<63) return 1;
    bool fore=layer>=127;
    half4 tint=fore ? _ForeCloth : _MainCloth;
    clip(tint.a-.5);
    float closest=1;
    [unroll] for(int i=0;i<4;i++)
    {
        float4 cut=fore ? _ForeCuts[i] : _MainCuts[i];
        float3 d=rest-cut.xyz;
        float rim=dot(d,d)-cut.w;
        clip(rim);
        if(cut.w>0) closest=min(closest,rim);
    }
    // Keep the exact aperture for shots and shadows. Ragged warm warp
    // fibres and soot extend only into the surviving cloth.
    if (closest<.57)
    {
        float fibre=sin(155*rest.y+6.17*rest.x)*sin(93*rest.z+44*rest.x);
        float rim=saturate(1-closest*(2.8+.93*fibre));
        tint.rgb *= 1-half3(.68h,.81h,.90h)*rim;
        tint.rgb += half3(.39,.24,.11)*saturate(1-closest*15)*saturate(.44+fibre);
    }
    return tint;
}

// An oblique gouge runs along the timber grain. Keep the damage on the
// struck planks and away from the animated sails, guns and flags.
half3 Gouges(half3 wood,float3 p)
{
    UNITY_LOOP for(int i=0;i<(int)_StrikeCount;i++)
    {
        float4 hit=_Strikes[i];
        float3 delta=p-hit.xyz;
        if(dot(delta,delta)>1.12) continue;
        float along=abs(hit.x)<.85 ? delta.x : delta.z;
        float across=delta.y;
        float grain=sin(87*across+3*along+5*i)+.61*sin(133*across-11*along);
        float extent=saturate(.47+.28*grain+.17*sin(54*along+29*across));
        float radial=length(delta*float3(1,1.56,.91));
        float crack=abs(across+.025*sin(9*along+i))+.21*abs(along);
        float depth=abs(hit.x)<.85 ? abs(delta.z) : abs(delta.x);
        float feather=(1-smoothstep(.11,.42,depth))*(1-smoothstep(.61,1.01,abs(along)+.12*grain));
        float cut=min(radial,crack+.069+.56*depth)/max(.1,abs(hit.w));
        float cavity=1-smoothstep(.112,.215,cut-.085*extent);
        float saw=1-smoothstep(.18,.38,cut-.073*grain);
        float stain=1-smoothstep(.23,.65,radial+.081*grain);
        if(hit.w<0)
        {
            wood*=1-.33*stain;
            continue;
        }
        half3 oak=lerp(half3(.154,.045,.011),half3(.89,.49,.195),extent);
        wood*=1-.54*stain;
        wood=lerp(wood,oak,.86*saw*feather);
        wood=lerp(wood,half3(.012,.006,.005),feather*cavity);
    }
    return wood;
}

// Recover a round normal on the cast barrels without adding vertices to
// every naval battery. Keep the slope of each tapered section and the flat
// faces of the raised rings. The axle, trucks and carriage keep their facets.
void TurnedIron(float3 world, int index, inout float3 n, inout half3 colour)
{
    float4 port=_Ports[index];
    float4 pose=_Angles[index];
    float2 axis=float2(port.w,1-abs(port.w));
    float s,c;
    sincos(pose.x,s,c);
    float2 forward=axis*c+float2(axis.y,-axis.x)*s;
    sincos(pose.y+.06981317,s,c); // four degrees already in the source
    float3 bore=float3(forward.x*c,s,forward.y*c);
    float3 p=TransformWorldToObject(world)-port.xyz;
    p.xz+=forward*pose.z;
    float along=dot(bore,p);
    float3 radial=p-along*bore;
    float radius=max(.0001,length(radial));
    radial/=radius;
    float3 face=TransformWorldToObjectDir(n);
    float projection=dot(face,radial);
    float slope=dot(face,bore);
    float flank=smoothstep(.74,.94,abs(projection));
    float3 roundNormal=radial*sign(projection)*sqrt(saturate(1-slope*slope))+bore*slope;
    n=TransformObjectToWorldDir(lerp(face,roundNormal,.96*flank));
    // Powder darkens the bore and the flare of the muzzle. The shoulder
    // either side of each band is rubbed bright during loading.
    float t=along/max(.1,pose.w);
    float ring=min(abs(t-.924),min(abs(t-.215),abs(t+.211)));
    float soot=smoothstep(.84,1.06,t)*(1-smoothstep(.11,.21,radius/max(.1,pose.w)));
    colour*=1-.82*soot;
    colour+=half3(.058,.047,.029)*(1-smoothstep(.037,.058,ring))*flank;
}

float4 _CanvasWind; // voyage seconds, strength, direction in sea space

float3 RigVertex(float3 p, float4 tag, float2 uv)
{
    int part = (int)round(tag.x * 255);
    if (part == 0) return p;
    if (part >= 200)
    {
        float2 uv = tag.zw * float2(12,4);
        int2 cell = min(int2(uv),int2(11,3));
        int i = (part-200)*65+cell.y*13+cell.x;
        float2 f = uv-cell;
        return p + lerp(lerp(_Streamers[i],_Streamers[i+1],f.x),
                        lerp(_Streamers[i+13],_Streamers[i+14],f.x),f.y).xyz;
    }
    if (part >= 150)
    {
        p.y = lerp(_Foot[part-150],p.y,_Hoist);
        // The yard, bolt ropes and corners remain fast. The belly takes
        // up the gust, then a much shorter ripple runs out to the leech.
        float2 inside = saturate(uv*(1-uv)*4);
        float pull = inside.x*inside.y*_Hoist*(1-_Distant);
        float phase = _CanvasWind.x*(1.64+_CanvasWind.y*1.3)+.48*p.y+.24*p.z;
        float breath = .076*sin(phase)+.026*sin(phase*2.47+uv.x*13.2);
        p.z += pull*(.36+_CanvasWind.y)*breath;
        return p;
    }
    float4 pose = _Angles[part-1];
    int group = (int)round(tag.y * 255);
    // A parked barrel and carriage are already in their authored pose.
    // The falls and breeching still need their slack at rest.
    if (group != 2 && group != 3 && all(pose.xyz == 0)) return p;
    float4 pivot = _Ports[part-1];
    float2 forward = float2(pivot.w,1-abs(pivot.w));
    float2 right = float2(forward.y,-forward.x);
    float3 d = p - pivot.xyz;
    float travel = dot(d.xz,forward);
    // FleetRig.py assigns the same weight to all six corners of a
    // rope section. Keep the terminal rings rigid at either end.
    float section = round(tag.z * 255);
    if (group == 1 || group == 4)
    {
        float s,c;
        sincos(pose.y,s,c);
        float pitch = group == 1 ? 1 : section/7;
        float height = travel*s+d.y*c;
        travel = lerp(travel,travel*c-d.y*s,pitch);
        d.y = lerp(d.y,height,pitch);
    }
    float sn,cs;
    sincos(pose.x,sn,cs);
    float2 along = forward*cs+right*sn;
    float2 across = right*cs-forward*sn;
    float side = dot(d.xz,right);
    d.xz = along*(travel-pose.z)+across*side;
    float3 moving = pivot.xyz+d;
    if (group != 2 && group != 3) return moving;

    float u = section/(group == 2 ? 12.0 : 7.0);
    float3 linePos = lerp(moving,p,u);
    if (section == 0 || u >= 1) return linePos;
    float size = pose.w;
    float slack = 1-smoothstep(0,.71,pose.z);
    float arc = 4*u*(1-u);
    if (group == 2)
    {
        // Lead the heavy line around both wheels, including on the
        // inside of a hard traverse. Preserve the tube's radial offset.
        float hand = sign(side);
        float radius = (round(tag.w*255)-128)*.0005;
        float x = dot(linePos.xz-pivot.xz,across)*hand;
        float guide = lerp(.405,.654,saturate(u*5)) + radius*hand;
        float bow = (.045+.135*slack)*arc;
        linePos.xz += hand*across*max(bow*size,guide*size-x);
        linePos.y -= .136*size*slack*arc;
    }
    else
    {
        // The paired lighter falls stay above the trucks.
        linePos.y += .055*size*arc;
    }
    return linePos;
}
