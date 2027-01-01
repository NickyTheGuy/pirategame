// The rendered grid and the lens crossing it use the very same height,
// including small ripples and water piled up against moving planks.
#ifndef PIRATE_GAME_SEA_MESH
#define PIRATE_GAME_SEA_MESH
#include "SeaNoise.hlsl"
float4 _Waves[4], _WaveShape[6], _WindBands[5], _Voyage, _Patch;
float4 _SeaState; // swell, displacement detail, fine normals, strength
float4 _Air;      // downwind XZ, gale excess, cap coverage
#include "LocalLift.hlsl"
float _Survey;
#include "HullContact.hlsl"

// x = rolling foam, y = vertex lift or fragment proximity, z = contact shadow,
// w = fast breaking sheet. A negative x is inside intact timber.
float4 HullContact(float3 surfaceWS, bool liftOnly, out float3 comb)
{
    comb=0;
    uint link=ShipsAt(surfaceWS);
    float4 result = 0;
    UNITY_LOOP while (link>=4096)
    {
        float2 item = HullData(link).rg;
        uint record = (uint)item.x;
        link = (uint)item.y;
        float4 ship = HullData(record+3);
        float4 p = float4(surfaceWS,1);
        float z = dot(HullData(record+2),p);
        float beam = dot(HullData(record),p);
        float x = abs(beam);
        if (abs(z)>.5*ship.y+2 || x>.5*ship.z+4) continue;
        float y = dot(HullData(record+1),p);
        float width=PlankingAt(ship.x,z,y);
        float gap = x-width;
        if (!liftOnly && InsidePlanking(x,width)) return float4(-1,0,0,0);
        if (gap>3.8 || gap<-.7) continue;

        // The contact profile is inset 42 mm. Measure the wet edge outwards
        // from the boards. At a raked stem or transom the nearest board
        // may be one or two stations back, even over an empty section.
        // Only lighting and foam wrap the ends. Never extend the cutout.
        float coverage=1;
        if(!liftOnly && abs(z)>.26*ship.y)
        {
            float inward=sign(z);
            float nearWidth=PlankingAt(ship.x,z-.19*inward,y);
            float farWidth=PlankingAt(ship.x,z-.46*inward,y);
            float3 section=float3(width,nearWidth,farWidth);
            float3 solid=smoothstep(.001,.16,section);
            coverage=dot(solid,float3(.34,.45,.21));
            if(coverage<=0) continue;
            float3 across=max(0,x-section);
            float3 d2=across*across+float3(0,.19*.19,.46*.46);
            d2+=4*(1-solid);
            float nearest=sqrt(min(d2.x,min(d2.y,d2.z)));
            gap=lerp(gap,nearest,smoothstep(.26,.35,abs(z)/ship.y));
        }
        else if (width<=0) continue;
        // Build a travelling ridge just outside the real hull.
        // At rest there is wet contact but no propulsive wash.
        float speed = saturate(ship.w/8);
        float station = z/ship.y;
        // The windward side of a roll and the outside of a
        // turn press into the swell before the opposite side.
        float4 rates=HullData(record+4);
        float2 ends=lerp(rates.zw,rates.xy,smoothstep(-.323,.416,station));
        float load=lerp(ends.x,ends.y,smoothstep(-.37,.37,beam));
        float heel=max(0,load);
        float bow = smoothstep(.04,.39,station);
        float drive = speed*(.29+.71*speed);
        // Keep the phase continuous as a ship changes speed.
        float wave = sin(z*1.83+_Voyage.z*4.24+.51*beam);
        float pulse = sin(z*2.71+_Voyage.z*6.6-1.6*gap+beam);
        float side = (.24+.17*speed+.11*wave)+max(0,.37-station)*speed*1.45;
        side+=.29*heel;
        float lateral = (gap-side)/(.29+speed*(.32+.43*bow)+.18*heel);
        float sheet = exp2(-1.46*lateral*lateral)*(.81+.19*wave);
        float edge = 1-smoothstep(.04,.71+.76*speed,gap);
        float pressure = drive*bow*sheet*(.87+.13*pulse);
        float hollow = exp2(-3.2*(gap-1.53)*(gap-1.53));
        float lift = pressure*(.32+.013*ship.z)+drive*(.096*edge-.112*hollow);
        lift += .037*(1-drive)*edge*pulse;
        lift+=load*(.096*edge+.165*sheet-.079*hollow);
        float kick=heel*(.27*edge+.36*sheet)*(.73+.27*pulse);
        if(liftOnly) { result.y+=lift; continue; }
        float lip=1-smoothstep(.052,.48+.19*drive+.10*heel,gap);
        result.y=max(result.y,coverage*lip);
        result.z=max(result.z,coverage*edge);
        result.x=max(result.x,coverage*(edge*(.24+.24*speed)+sheet*(.095+.29*speed)*(.53+.47*bow)+kick));
        result.w=max(result.w,coverage*(pressure+kick*.41));
        // The bow pushes the water aside into long seams following the
        // actual curves of the planks. Use the stronger stream in the
        // narrow channel between two hulls. Speed controls strength, not
        // phase, so a turn or a change of sail cannot reset the pattern.
        float force=drive*coverage*(1-smoothstep(2.25,3.76,gap));
        if(force>comb.z)
            comb=float3(z+_Voyage.z*4.17+ship.x*2.37,
                gap+.14*beam-.15*wave+.059*pulse,force);
    }
    return result;
}

float SeaVertex(float3 pos,float2 xz,float radius,inout float3 swell,out float3 surface)
{
    // Two slowly moving wave groups curve the long crests. Carry the
    // local wave vectors into the normal so glints travel with the bend.
    float4 a=_WaveShape[0], b=_WaveShape[1];
    float2 bendSin,bendCos;
    sincos(float2(dot(a.xy,xz),dot(b.xy,xz))+float2(a.z,b.z)*_Voyage.z+
        float2(a.w,b.w),bendSin,bendCos);
    float rise = 0;
    [unroll] for (int i=0; i<4; i++)
    {
        float4 w = _Waves[i];
        w.w *= _SeaState.x;
        float s,c;
        float3 weights=_WaveShape[i+2].xyz;
        sincos(dot(w.xy,xz)+w.z*_Voyage.z+dot(weights.xy,bendSin)+weights.z,s,c);
        w.xy+=weights.x*bendCos.x*a.xy+weights.y*bendCos.y*b.xy;
        rise += w.w*s;
        swell.xy += w.xy*(w.w*c);
        swell.z += w.w*s*length(w.xy)*.48;
    }
    // As the outer cells widen, dissolve each short displacement before
    // the mesh can alias it into straight rows. Fine normals remain per pixel.
    const float reachByBand[5]={113,78,56,43,36};
    // The same domain warp as Ocean.Height. Apply its chain rule
    // to the slopes so the highlights stay attached to the lips.
    float2 bend = float2(1.21,-.86);
    float3 h = 0;
    [unroll] for (int j=0; j<5; j++)
    {
        float reach = reachByBand[j];
        UNITY_BRANCH if (radius >= reach) continue;
        float4 band = _WindBands[j];
        float2 drift = float2(_Voyage.z*band.z + 3.73*j,8.13*j+.49);
        uint seed = (uint)(j+1)*0x9e3779b9u;
        float3 layer = WindProfile(SeaBand(xz + bend*h.x,band.xy,.58,drift,seed),j)*band.w;
        layer *= 1-smoothstep(reach*.57,reach,radius);
        layer.yz += h.yz*dot(layer.yz,bend);
        h += layer;
        swell.z += _SeaState.y * layer.x * length(band.xy) * 2.35;
    }
    // Scale after the domain warp so a gust does not move
    // existing crests sideways. Match Ocean.Height.
    rise += _SeaState.y * (h.x + .63*h.x*h.x - .031);
    swell.xy += _SeaState.y * h.yz*(1 + 1.26*h.x);
    swell.z += _SeaState.y * .26*h.x;
    float2 uv = .5 + (xz - _Patch.xy) * _Patch.z;
    float lift = LocalLift(uv);
    // Keep the far survey mesh planar. A crest on the final dense row
    // otherwise turns into a kilometre-long ridge at altitude.
    float relief = 1 - _Survey * smoothstep(110,250,radius);
    pos.y = _Voyage.w + relief * (rise + lift);
    float shoulder = 0;
    UNITY_BRANCH if (radius < 105 && _Survey<.5)
    {
        float3 unused;
#ifdef PG_BUILD_SEA
        float3 deck=mul(_SeaToDeck,float4(pos,1)).xyz;
#else
        float3 deck=TransformObjectToWorld(pos);
#endif
        shoulder = HullContact(deck,true,unused).y*(1-smoothstep(65,105,radius));
        pos.y += shoulder;
    }
    surface = float3(xz, rise+shoulder);
    return pos.y;
}
#endif
