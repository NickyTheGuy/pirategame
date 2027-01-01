// Linen, painted oak and forged fittings share the same sun and sky.
TEXTURE2D(_Brightwork);
SAMPLER(sampler_Brightwork);
TEXTURE2D_ARRAY(_DeckShade);
SAMPLER(sampler_DeckShade);
#include "Assets/Resources/Volley.hlsl"
#include "Assets/Resources/WetWood.hlsl"

// Preserve the painted marks and weave as tonal differences in one dye.
half3 CanvasDye(half3 fabric,half3 dye,bool pirate)
{
    half tone=dot(fabric,half3(.2126,.7152,.0722));
    return dye*(pirate ? .67h+.92h*tone : .72h+.28h*tone);
}

#if defined(FLEET_CANVAS)
void FleetCanvas(inout half3 pigment,inout float3 uv,float3 rest,half part)
{
    if(uv.z>=63)
        pigment=CanvasDye(pigment,RigCloth(uv.z,rest,uv.xy,part).rgb,_HullPlan.w>0);
    else if(_Flax.x>0 && uv.z+1>=_Flax.x && uv.z+1<=_Flax.y)
    {
        uv.z=63; // Use linen lighting on non-targetable white canvas too.
        pigment=CanvasDye(pigment,1,false);
    }
}
#endif

// Light shines through linen. Double cloth along each seam is less
// translucent. Dissolve stitches smoothly when the spacing is sub-pixel.
half3 LitCanvas(half3 dye, float3 n, float3 view, Light sun, float2 uv)
{
    float span = uv.x * 14;
    float filterWidth = max(.003,fwidth(span));
    float seam = abs(frac(span+.5)-.5);
    float panels = 1-smoothstep(.13,.49,filterWidth);
    float roll = 6.2831853*span;
    float2 corner = min(uv,1-uv);
    float tension = atan2(corner.y,corner.x+.0001)*13;
    float crease = sin(tension+3.6*length(corner))*(1-smoothstep(.04,.39,length(corner)));
    half4 fibre = SAMPLE_TEXTURE2D(_Brightwork,sampler_Brightwork,uv.yx*float2(2.1,4));
    half tuck = panels*(1-smoothstep(.006,.032+filterWidth,seam));
    half cord = panels*(1-smoothstep(0,.018+filterWidth,abs(seam-.045)));
    half stitch = cord*(.5+.5*sin(uv.y*821))*(1-smoothstep(.001,.006,fwidth(uv.y)));
    half fold = panels*(.048*sin(roll)+.022*cos(roll*2+.38)+.076*crease);
    half variation = 1+fold+.21*(fibre.g-.5)+.18*(fibre.r-.5);
    half aged = saturate(.73-3.3*corner.y+.82*(fibre.g-.5));
    dye *= lerp(half3(1,.994,.951),half3(.89,.868,.825),aged);
    dye *= variation*(1-.24*tuck+.092*cord-.21*stitch);
    half facing = dot(n,sun.direction);
    half back = saturate(-facing);
    half glow = saturate(dot(-view,sun.direction));
    half spill = (.091h+.38h*back+.48h*glow*glow) * (.45h+.55h*sun.shadowAttenuation);
    half3 indirect = half3(.31,.393,.50) * (.97h+.23h*n.y);
    half3 direct = sun.color*(.52h*saturate(facing)*sun.shadowAttenuation);
    half3 linen = dye*(indirect+direct+sun.color*half3(1,.83,.57)*spill*(1-.57*tuck));
    return linen + .045*pow(1-saturate(dot(n,view)),4)*half3(.96,.88,.71);
}

// The two pitches follow the plank centres in the fitted meshes. Draw the
// caulked edges, staggered butt joints and paired iron fasteners in metres.
half3 DeckFinish(half3 pigment, float3 p, half4 wood, float4 plan,
    float4 deck, float4 contact, float detail, inout float3 relative, out half wet)
{
    float pitch = plan.w>0 ? .236 : .238;
    float lane = p.x/pitch;
    float board = floor(lane);
    float width = frac(lane);
    float edge = min(width,1-width)*pitch;
    float cut = frac(p.z/4.08+board*.272727+.17);
    float joint = min(cut,1-cut)*4.08;
    float distanceToSeam = min(edge,joint);
    float seam = 1-smoothstep(.002,.009+detail*.37,distanceToSeam+.0015*(wood.g-.5));
    float lip = 1-smoothstep(.003,.009+detail*.32,abs(distanceToSeam-.014));
    float bevel = (1-smoothstep(.003,.018,edge))*(width>.5 ? -1 : 1);
    // Streaks of salt in the grain and heel marks across the walked lanes.
    half4 scuff = SAMPLE_TEXTURE2D(_Brightwork,sampler_Brightwork,p.zx*float2(.121,.19)+float2(.17,.41));
    float2 offset = float2(edge-.052,joint-.058);
    float screw = 1-smoothstep(.006,.011+detail*.4,length(offset));
    float clarity = 1-smoothstep(.021,.078,detail);
    float fixings = screw*(1-smoothstep(.006,.031,detail));
    half pressure = saturate(.77-abs(abs(p.x)-1.18+.38*(scuff.g-.5))*.88
        +.57*(wood.g-.5)+1.14*(scuff.g-.5));
    half shade = dot(contact,deck);
    half border = 1-smoothstep(.0,.051,edge);
    wet = saturate(.19+.46*border+.85*(wood.g-.48)+.83*shade-.36*pressure+.53*(scuff.r-.51));
    relative.x += (.135*bevel+.12*(wood.a-.5))*clarity;
    relative.z += .114*(wood.b-.5)*clarity;
    half3 bleached = lerp(half3(.057,.038,.028),half3(.13,.142,.153),pressure);
    pigment = pigment*half3(.945,.931,.90)+bleached*(.24+.54*wood.g);
    pigment *= 1+.28*(scuff.r-.5)+.27*(scuff.g-.5);
    pigment *= (1-.15*border-.135*wet+clarity*(.126*lip-.64*seam)-.71*fixings);
    return pigment*(1-.76*shade);
}

half3 FleetDaylight(half3 pigment, float layer, float2 uv, float3 local,
    float3 n, float3 eye, Light sun, float4 plan, half part)
{
    sun.shadowAttenuation*=PowderSun(_WorldSpaceCameraPos-eye);
    float range = max(.001,length(eye));
    float3 view = eye/range;
    float3 relative = TransformWorldToObjectDir(n);
    float3 axes = abs(relative);
    float waist = local.y-plan.z;
    float rise = abs(plan.w);
    float4 separation = abs(waist-float4(plan.w>0 ? -2.49 : -2.44,0,rise,plan.w>0 ? 2*rise : -4.88));
    float4 deck = 1-smoothstep(.006,.048,separation);
    bool floorboard = plan.x>0 && relative.y>.96 && layer>=0 && layer<63 && any(deck>.01);
    float detail = max(length(ddx(local)),length(ddy(local)));
    half3 colour;
    if (layer >= 63) colour = LitCanvas(pigment,n,view,sun,uv);
    else
    {
        half facing = saturate(dot(view,n));
        half edge = 1-facing;
        half rim = edge*edge*edge;
        // The fitted mesh includes the ribs, stanchions and furniture.
        // Only the outward face of the shell can carry an exterior tide mark.
        bool shell=false;
        UNITY_BRANCH if (plan.x>0 && waist<.88 && !floorboard && part<.5 && range<108 &&
            dot(relative.xz,local.xz)>0 && relative.x*sign(local.x)>-.06)
        {
            float beam=PlankingAt(plan.x-1,local.z,waist);
            float gap=abs(local.x)-beam;
            shell=beam>0 && gap>=-.10 && gap<.37;
        }
        half spec = 0, wet = 0;
        half close = 1-smoothstep(36,96,range);
        bool gilt = layer<0 && pigment.r>.56h && pigment.g>.245h && pigment.b<pigment.g*.67h;
        bool iron = layer<0 && max(pigment.r,pigment.g)<.16h && pigment.b>pigment.r*.9h;
        bool metal = gilt || iron;
        bool barrel = part>=1 && part<101 && frac(part)>.125 && frac(part)<.375;
        half3 mirror = 0;
        UNITY_BRANCH if (close>0 && part<200)
        {
            // Keep the grain in rest space. It must follow a turning ship.
            float2 woodUV = layer<0 ? float2(local.z+.36*local.x,local.y+.37*local.x)*float2(.47,1.45) : uv;
            if (floorboard) woodUV = local.zx*float2(.257,.74);
            half4 wood = SAMPLE_TEXTURE2D(_Brightwork,sampler_Brightwork,woodUV);
            half rough = wood.g-.5;
            half pore = wood.r-.5;
            half3 dry = pigment;
            if (metal)
            {
                // Polished high spots, dark verdigris and cool, oiled iron.
                half stain = smoothstep(.078,.35,rough-.18*pore);
                half3 exposed = gilt ? pigment*half3(.83,.73,.61) : half3(.052,.061,.076);
                if (barrel && iron)
                    exposed=lerp(exposed,pigment*.83h,.86h);
                half3 oxide = gilt ? half3(.103,.174,.133) : half3(.135,.066,.038);
                dry = lerp(exposed,oxide,stain*.57)*(.82+.32*pore+.38*wood.g);
                spec = (gilt ? .79 : .46)*(1-.65*stain);
                mirror = (gilt ? half3(1,.66,.31) : half3(.59,.72,.87))*(.51+.49*wood.g);
            }
            else
            {
                dry *= 1+.65*pore+.31*rough;
                if (floorboard)
                {
                    float2 ground = local.xz/float2(20,60)+.5;
                    float4 contact = SAMPLE_TEXTURE2D_ARRAY_LOD(_DeckShade,sampler_DeckShade,ground,plan.x-1,0);
                    dry = DeckFinish(dry,local,wood,plan,deck,contact,detail,relative,wet);
                }
                else
                {
                    // Salt abrasion and sun-bleached streaks stop at the
                    // water stain. Moss and dark tar follow the draft.
                    half height = local.y-plan.y+.25*rough+.08*pore;
                    half tide = shell ? 1-smoothstep(.03,.61,height) : 0;
                    half scar = smoothstep(.222,.37,-rough-.36*pore);
                    half paint = saturate(5*abs(dry.b-dry.r)+.19);
                    half3 bare = half3(.405,.236,.124);
                    dry = lerp(dry,bare,.41*scar*paint);
                    dry *= 1-.34*tide;
                    dry += half3(.019,.053,.037)*tide*(1-smoothstep(.04,.25,abs(height-.115)));
                    wet = saturate(.14+.78*tide+.39*rough);
                    relative.y += .087*(wood.a-.5)*(1-axes.y);
                    relative.xz += float2(.08,.073)*(wood.b-.5)*axes.zx;
                }
                mirror = half3(.145,.245,.324)*(.26+.74*wet);
                spec = .049+.265*wet;
            }
            pigment = lerp(pigment,max(.002,dry),close);
            n = TransformObjectToWorldDir(relative);
        }
        half skyward = saturate(.5+.5*n.y);
        half3 ambient = lerp(half3(.147,.146,.155),half3(.365,.476,.614),skyward);
        // Reflected turquoise washes the shaded sides below the gunports.
        half bounce = (1-smoothstep(.18,3.1,local.y-plan.y))*(1-saturate(n.y));
        if (!shell) bounce *= lerp(1,smoothstep(-.5,.5,waist),close);
        ambient += half3(.009,.109,.104)*bounce;
        half incidence = saturate(dot(n,sun.direction));
        half3 direct = sun.color*(.538*incidence*sun.shadowAttenuation);
        colour = pigment*(ambient+direct);
        half catchLight = saturate(dot(reflect(-view,n),sun.direction));
        half glint = pow(catchLight,metal ? 52 : 72)*sun.shadowAttenuation;
        half3 reflection = mirror*(rim+.047*skyward);
        if (barrel)
        {
            float elevation=reflect(-view,n).y;
            float skyStrip=saturate(1-abs(elevation-.34)*2.86);
            half polish=saturate(14*pigment.r);
            reflection=mirror*polish*(.31h*rim+.093h*skyStrip*skyStrip+.037h*skyward);
        }
        reflection += sun.color*(glint*spec)*(metal ? mirror : half3(1,.93,.79));
        colour += reflection*close;
        UNITY_BRANCH if(shell)
            colour=WetWood(colour,_WorldSpaceCameraPos-eye,n,eye,detail,sun.shadowAttenuation);
        if (part>=200) colour += .31*pigment*sun.color*saturate(dot(-n,sun.direction));
    }
    UNITY_BRANCH if (_VolleyCount>0 && range<158)
        colour += DeckSpill(_WorldSpaceCameraPos-eye,n,pigment);
    // Keep hull paint, canvas and flags legible across the entire fleet.
    return colour;
}
