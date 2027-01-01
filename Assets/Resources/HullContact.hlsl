// The ocean and airborne brine share exactly the same deck-space table,
// including the inverse pitch and roll, dry interior and sinking cutoff.
#ifndef PIRATEGAME_HULL_CONTACT
#define PIRATEGAME_HULL_CONTACT
TEXTURE2D(_HullGrid);
TEXTURE2D_ARRAY(_Planking);
SAMPLER(sampler_Planking);
float4 _HullCells;

float4 HullData(uint i)
{
    return LOAD_TEXTURE2D(_HullGrid,uint2(i&63,i>>6));
}

uint ShipsAt(float3 p)
{
    float2 grid=(p.xz-_HullCells.xy)*_HullCells.z+_HullCells.w;
    if(_HullCells.z<=0 || any(grid<0) || any(grid>=64)) return 0;
    return (uint)LOAD_TEXTURE2D(_HullGrid,int2(grid)).r;
}

float PlankingAt(float slice,float z,float y)
{
    // Keep the highest continuous course above the waist.
    float2 uv=saturate(float2(.5+z/60,-y/14));
    uv=(uv*float2(511,127)+.5)/float2(512,128);
    return SAMPLE_TEXTURE2D_ARRAY_LOD(_Planking,sampler_Planking,uv,slice,0).r;
}

// The contact profile sits 42 mm inside the outer face. Keep just 12 mm
// of that overlap for the ocean, spray and lens so the moving surface
// ends within the boards. Zero width is empty sea, including below the keel.
// Match FleetWater.Sheltered.
bool InsidePlanking(float beam,float width)
{
    return width>0 && beam<width+.030;
}

// A near miss can throw water across the weather deck. Discard the portion
// below that deck inside any intact ship, including one beside the shooter.
bool BelowDeck(float3 world)
{
    uint link=ShipsAt(world);
    float4 p=float4(world,1);
    UNITY_LOOP while(link>=4096)
    {
        float2 item=HullData(link).rg;
        uint record=(uint)item.x;
        link=(uint)item.y;
        float y=dot(HullData(record+1),p);
        if(y>=.008 || y< -14) continue;
        float4 ship=HullData(record+3);
        float z=dot(HullData(record+2),p);
        float x=abs(dot(HullData(record),p));
        if(abs(z)>.5*ship.y+2 || x>.5*ship.z+4) continue;
        if(InsidePlanking(x,PlankingAt(ship.x,z,y))) return true;
    }
    return false;
}
#endif
