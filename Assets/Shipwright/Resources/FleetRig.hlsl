// Kept in one constant buffer for the full ship. The original gunnery and
// flag simulations supply the transforms. Colour and fabric UVs stay intact.
CBUFFER_START(UnityPerMaterial)
    float _Distant;
    float _MastDamage;
    float4 _MastHinge; // break height above the ship origin, stern to bow
    float4 _MastLines[3], _MastBends[3];
    float4 _HullPlan; // profile+1, waterline, waist height, signed quarterdeck rise
    #define BERTH_LIGHTS
    float4 _Riders, _BerthLights[36];
    float4 _MainCloth, _ForeCloth;
    float4 _SheetCuts[80]; // four impacts in rest coordinates per panel
    float4 _Sheets[20]; // x hit count, y release time in voyage seconds
    float _StrikeCount;
    float4 _Streamers[585];
    float4 _Ports[100], _Angles[100], _Trucks[100];
    float4 _Yard[16], _Reef[16], _Fill[16];
    float4 _Pull[64];
    float _Seam[16];
    float2 _Flax;
CBUFFER_END
#include "ReefLines.hlsl"
#include "SailMotion.hlsl"

// Static carving has no rig part. The three unused binding bytes carry
// a signed direction on curved stock. Zero B/A means an ordinary hard face
// (including the green tag that preserves cordage in the distant mesh).
half3 CarvedDirection(float4 binding)
{
    bool shaped=binding.x==0 && binding.z>0 && binding.w>0;
    return shaped ? TransformObjectToWorldDir((binding.yzw*255-128)/126,false) : 0;
}

float3 TimberNormal(float3 world,half3 curve)
{
    float3 face=normalize(cross(ddy(world),ddx(world)));
    // A cut end shares its edge with the turned stock. Keep the plane
    // crisp, without adding an entire duplicate ring at either shoulder.
    if(abs(dot(face,curve))>.61) return normalize(curve);
    return face;
}

// Keep the shape in unreefed coordinates. The same edge is used by the
// colour and depth passes, the shadow caster and TornCanvas.Clear.
float ClothRim(float3 d,float4 cut)
{
    float s=d.x+.79*d.z+.17*d.y;
    float4 seam=float4(s*1.73+cut.y,s*5.37+cut.z,s*16.8,d.y*3.9+cut.x);
    float split=dot(abs(frac(seam)-.5)*4-1,float4(.22,.115,.062,.11));
    return dot(d,d)-.24*d.y*d.y+.12*abs(d.y*s)-split-cut.w;
}

float4 _CanvasWind; // voyage seconds, strength, direction in sea space

// A final blow parts the head seam. Long panels tear away at slightly
// different times, leaving short loose ends tied to the yard.
float FallTime(int sheet)
{
    return max(0,_CanvasWind.x-_Sheets[sheet].y);
}

// For rips alone, orient the UVs so the last strips hang from the
// same sewn edge as the gathered panel. Keep the painted UVs untouched.
float2 TearUV(float2 uv,int panel)
{
    if(panel<0 || panel>=16) return uv;
    float edge=_Seam[panel];
    if(edge==1) return float2(uv.x,1-uv.y);
    if(edge==2) return uv.yx;
    if(edge==3) return float2(uv.y,1-uv.x);
    return uv;
}

half4 RigCloth(float layer, float3 rest, float2 uv, float part)
{
    if(layer<63) return 1;
    bool fore=layer>=127;
    half4 tint=fore ? _ForeCloth : _MainCloth;
    clip(tint.a-.5);
    int id=(int)round(part);
    int sheet=clamp(id>=150 ? id-150 : id-110,0,19);
    float count=_Sheets[sheet].x;
    UNITY_BRANCH if(count<=0) return tint;
    UNITY_BRANCH if(count>3)
    {
        uv=TearUV(uv,(int)part-150);
        float age=FallTime(sheet);
        float warp=uv.x*17.2+rest.z*.052;
        float strip=floor(warp);
        float seed=frac(strip*.732+frac(strip*.279)*3.41);
        float taper=abs(frac(warp)-.5)*2;
        float fray=abs(frac(warp*4.9+rest.y*.27)-.5);
        float fringe=.012+seed*seed*.145-.067*taper*taper+.032*fray;
        float depth=1-uv.y;
        float shear=depth-fringe;
        float gone=age*.92+.18*taper+.16*fray+.09*depth;
        // A widening split just below the stay opens before the loose
        // sections drop out of sight. Preserve the silhouette in shadows.
        if(shear>0)
        {
            clip(shear-saturate(age*2.28)*(.085+.076*seed));
            clip(.55+.52*seed+.31*depth-gone);
            clip(1-saturate(age*1.45)*(.17*fray+.07*seed)-taper);
        }
        tint.rgb*=1-.46*saturate(1-abs(shear)*95);
    }
    float closest=1;
    [unroll] for(int i=0;i<4;i++)
    {
        float4 cut=_SheetCuts[sheet*4+i];
        float3 d=rest-cut.xyz;
        UNITY_BRANCH if(cut.w>0 && dot(d,d)<cut.w*2.4)
            closest=min(closest,ClothRim(d,cut));
    }
    clip(closest);
    if(closest<.68)
    {
        float crossing=rest.x+.79*rest.z+.17*rest.y;
        float fibre=abs(frac(crossing*43)*2-1);
        float thread=abs(frac(rest.y*56)*2-1);
        float soot=saturate(1-closest*(1.97+1.51*fibre+.85*thread));
        tint.rgb *= 1-half3(.73h,.85h,.93h)*soot;
        tint.rgb += half3(.73h,.57h,.31h)*saturate(1-closest*12)*smoothstep(.38,.9,fibre);
        tint.rgb *= 1-.31*saturate(1-closest*3)*smoothstep(.84,1,thread);
    }
    return tint;
}

// A link and its neighbours lie in one two-metre cell of the hull.
// Only stationary timber uses this look-up. Each row stores two samples
// of the torn edge from BrokenTimber, in metres along the plank.
TEXTURE2D(_TimberCuts);
float4 CutTex(int index)
{
    return LOAD_TEXTURE2D(_TimberCuts, int2(index&63,index>>6));
}

half3 StrikeWood(half3 wood,float3 p,bool shade)
{
    int station=clamp((int)floor(p.z*.5)+16,0,31);
    int height=clamp((int)floor(p.y*.5)+7,0,11);
    int cell=station+32*(height+(p.x<0 ? 0 : 12));
    int link=(int)CutTex(cell).x;
    UNITY_LOOP while(link!=0)
    {
        int2 refCut=(int2)CutTex(link).xy;
        link=refCut.y;
        int i=refCut.x;
        float4 hit=CutTex(i);
        float3 d=p-hit.xyz;
        if(dot(d,d)>4.8) continue;
        float4 axis=CutTex(i+1);
        float depth=abs(dot(d.xz,axis.xy));
        float along=dot(d.xz,float2(axis.y,-axis.x));
        float through=hit.w>2 ? .74 : .62;
        if(depth>through+.05 || abs(along)>1.29) continue;
        float y=(d.y-axis.z)*axis.w;
        float t=clamp(y,0,15.9999);
        int step=(int)t;
        float4 ab=CutTex(i+2+(step>>1));
        float2 rim=(step&1) ? lerp(ab.zw,CutTex(i+3+(step>>1)).xy,frac(t)) : lerp(ab.xy,ab.zw,frac(t));
        float outside=max(rim.x-along,along-rim.y);
        float end=max(0,max(-y,y-16))/axis.w;
        float edge=outside+end;
        if(hit.w>=2 && y>0 && y<16 && depth<through) clip(outside);
        if(!shade || end>.33 || edge>.58) continue;

        float ash=sin(137*d.y+1.7*along)*sin(89*d.y-7*along);
        float fibre=sin(211*d.y+9*along+5*i)+.61*sin(133*d.y-11*along);
        float grey=1-smoothstep(.025,.51,edge+.07*ash);
        if(hit.w<0)
        {
            wood*=1-.38*grey;
            continue;
        }
        float split=abs(d.y+.019*sin(along*6+4*i)+.009*ash)+.087*abs(along);
        float tear=min(edge+.053*fibre,split+.07*abs(along));
        float coal=(1-smoothstep(-.02,.17,tear))*(1-smoothstep(.47,.68,depth));
        float saw=(1-smoothstep(.004,.112,tear+.026*ash))*(1-smoothstep(.65,1.21,abs(along)));
        float raw=saturate(.43+.31*fibre+.19*ash);
        half3 oak=lerp(half3(.153,.051,.015),half3(.91,.49,.179),raw);
        // Keep fresh broken fibres legible from the opposing deck.
        // Shade only surviving planks around the existing cut.
        float lip=(1-smoothstep(.046,.149,tear+.024*ash))*smoothstep(-.03,.035,edge);
        float fresh=hit.w>2 ? saw : max(saw,.86*lip);
        wood=lerp(wood*(1-.36*grey-.55*coal),oak,fresh);
        if(hit.w<2)
        {
            float cavity=1-smoothstep(-.015,.039,edge+.018*ash);
            wood=lerp(wood,half3(.011,.005,.003),cavity*saturate(.96+.04*raw));
        }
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

float3 CanvasVertex(float3 p, float3 rest, float2 uv, int sheet, int panel, float hoist)
{
    float count=_Sheets[sheet].x;

    float2 inside=saturate(uv*(1-uv)*4);
    float gust=_CanvasWind.x*(1.64+_CanvasWind.y*1.3);
    float phase=gust+.48*p.y+.24*p.z;
    float pull=inside.x*inside.y*hoist*(1-_Distant);
    float breath=.079*sin(phase)+.029*sin(phase*2.47+uv.x*13.2);
    float3 air=TransformWorldToObjectDir(float3(_CanvasWind.z,0,_CanvasWind.w),false);
    if(panel>=0)
        p+=FillPanel(uv,_Fill[panel],hoist,_CanvasWind.x*2.56+panel*1.7)*(1-_Distant);
    else
        p+=pull*(.36+_CanvasWind.y)*breath*(.65*air+float3(.15,0,.75));
    UNITY_BRANCH if(count>0)
    {
        float slack=0;
        [unroll] for(int i=0;i<4;i++)
        {
            float4 cut=_SheetCuts[sheet*4+i];
            float3 d=rest-cut.xyz;
            if(cut.w>0) slack=max(slack,saturate(1-.154*dot(d,d)));
        }
        float slap=sin(phase*3.61+uv.x*17.1+uv.y*11.4);
        float edge=saturate(2.8*inside.x)*saturate(2.8*inside.y);
        p+=edge*slack*hoist*((.086+.14*slap)*air+float3(.058*slap,-.095+.045*slap,.076*slap));
        UNITY_BRANCH if(count>3)
        {
            uv=TearUV(uv,panel);
            float elapsed=FallTime(sheet);
            float delay=.13*(1+sin(uv.x*14+p.z*.58));
            float age=clamp(elapsed-delay,0,1.6);
            float depth=1-uv.y;
            float loose=smoothstep(.113,.33,depth)*hoist;
            // Release pressure first. Only the loose portion follows the
            // arc, with a curl travelling down each strip as it falls.
            float fall=age*age*(1-.28*age);
            float fold=sin(uv.x*22+4*depth+phase*1.6);
            float drape=loose*saturate(9*elapsed);
            p+=drape*(air*(.38+age*.86+.39*fold)+
                float3(.16*fold,-3.48*fall-.14*slap,.31*fold));
        }
    }
    return p;
}

float3 WorkRig(float3 p, float4 tag, float2 uv, float layer)
{
    int part = (int)round(tag.x * 255);
    // Commissioned sails use the fixed rig, the player's yards can reef.
    if(part==148 || (part==0 && layer<63)) return p;
    UNITY_BRANCH if(part>=150 && part<200)
    {
        int i=part-150;
        float4 yard=_Yard[i], reef=_Reef[i];
        float3 linePoint=reef.xyz+yard.xyz*(yard.w*dot(p-reef.xyz,yard.xyz));
        float3 gathered=lerp(linePoint,p,reef.w);
        if(layer<63) return ReefLine(p,tag,gathered,reef.w,_Sheets[i].x);
        return CanvasVertex(gathered,p,uv,i,i,reef.w);
    }
    if(layer>=63 && part<150) return CanvasVertex(p,p,uv,clamp(part-110,0,19),-1,1);
    if (part >= 200)
    {
        float2 flagUV = tag.zw * float2(12,4);
        int2 cell = min(int2(flagUV),int2(11,3));
        int i = (part-200)*65+cell.y*13+cell.x;
        float2 f = flagUV-cell;
        return p + lerp(lerp(_Streamers[i],_Streamers[i+1],f.x),
                        lerp(_Streamers[i+13],_Streamers[i+14],f.x),f.y).xyz;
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
    if (group == 5 || group == 6)
    {
        // Groups 5 and 6 are the fore and after trucks. Rotate around
        // the two axle centres from GunLoading before moving the bed.
        float2 pivotYZ = float2(-.606,group==5 ? .285 : -.556)*pose.w;
        float2 wheel = float2(d.y,travel)-pivotYZ;
        float2 spin = _Trucks[part-1].xy;
        d.y = pivotYZ.x+dot(wheel,float2(spin.x,-spin.y));
        travel = pivotYZ.y+dot(wheel,spin.yx);
    }
    else if (group == 1 || group == 4)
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
        float2 snap = _Trucks[part-1].zw;
        linePos.y += (lerp(snap.x,snap.y,u)-.136*slack)*size*arc;
    }
    else
    {
        // The paired lighter falls stay above the trucks.
        linePos.y += .055*size*arc;
    }
    return linePos;
}

// Shade the split in the original grain so it follows a leaning mast.
// The darker heart opens first, then longer torn fibres and a second fork.
void MastSplit(inout half3 ink,float3 p)
{
    UNITY_BRANCH if(_MastDamage==0 || p.y<.8 || p.y>7 || abs(p.x)>.5) return;
    [unroll] for(int i=0;i<3;i++)
    {
        float4 pole=_MastLines[i];
        float2 d=p.xz-float2(0,pole.x+p.y*pole.y);
        if(pole.w<=0 || dot(d,d)>pole.z*pole.z*1.16) continue;
        float wear=saturate((pole.w-1)*.5);
        float grain=dot(d,float2(43,61));
        float y=p.y-_MastHinge[i];
        if(abs(y)>2.2) continue;
        float fibre=abs(sin(grain));
        float jag=.10*sin(grain*.36)+.048*sin(grain*2.7);
        float seam=abs(y+jag)-(.012+.055*pow(fibre,8))*(1+3.5*wear);
        float fork=abs(y*.73-.39-jag)-.03*wear;
        float edge=min(seam,fork+.24*(1-wear));
        float tear=abs(frac(grain*.104+.036*sin(y*9))-.5);
        float ripped=(1-smoothstep(.012,.044,tear))*(1-smoothstep(.13,.3+1.2*wear,abs(y)));
        half3 oak=half3(.82,.46,.20)*(.62+.30*sin(4*grain));
        ink=lerp(ink,oak,max(.81*ripped,1-smoothstep(.035,.12+.14*wear,edge)));
        half3 torn=half3(.24,.089,.032)*(.87+.24*sin(8*grain+3*y));
        ink=lerp(torn,ink,smoothstep(-.008,.025+.025*wear,edge));
    }
}

float3 RigVertex(float3 rest,float4 tag,float2 uv,float layer)
{
    int part=(int)round(tag.x*255);
    if(part==147) return rest; // Stationary lower spar after a break.
    int owner=0;
    if((part==0 && tag.z==0) || (part>=110 && part<130)) owner=(int)round(tag.w*255);
    else if(part>=200) owner=(int)round(tag.y*255);
    else if(part>=150)
    {
        int group=(int)round(tag.y*255);
        owner=group>>1;
        tag.y=(group&1)/255.0;
    }
    float3 p=WorkRig(rest,tag,uv,layer);
    UNITY_BRANCH if(_MastDamage==0) return p;
    // Hand-built jaws and cleats are added after the original mesh is
    // decoded. They sit tight against the mast at the yard's centre.
    if(owner==0 && rest.y>6 && abs(rest.x)<2.6)
    {
        [unroll] for(int i=0;i<3;i++)
        {
            float4 pole=_MastLines[i];
            if(i<_MastDamage && abs(rest.z-pole.x-rest.y*pole.y)<2.5) owner=i+1;
        }
    }
    if(owner==0) return p;
    float4 turn=_MastBends[owner-1];
    if(turn.w<0) return 0;
    float hinge=_MastHinge[owner-1];
    float4 shaft=_MastLines[owner-1];
    if(shaft.w==4 && p.y<hinge && abs(p.x)<.55 && abs(p.z-shaft.x-shaft.y*p.y)<.8)
    {
        // The original keel-to-top tube has only two rings. Its lower
        // end releases at the hinge, leaving the separate stump behind.
        p.z+=(hinge-p.y)*shaft.y;
        p.y=hinge;
    }
    float rise=p.y-hinge;
    p.xy=float2(turn.x*p.x+turn.y*rise,turn.x*rise-turn.y*p.x);
    p.xy+=float2(turn.z,hinge-turn.w);
    return p;
}
