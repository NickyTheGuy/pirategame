// Identical nonuniform spacing to WaterView.Axis. The grid follows the
// viewer's ship but the wave phases live in fixed sea coordinates.
#ifndef PG_SEA_GRID
#define PG_SEA_GRID
float _SeaRadius;

float2 SeaAxis(float2 i)
{
    float2 f=i/_SeaRadius;
    float2 q=f*f*f*f;
    return f*(44+278*q*q*q);
}

#ifndef PG_BUILD_SEA
TEXTURE2D(_SeaNodes);

// Locate the cell without a readback or an inverse lookup texture. Near
// the hull, the linear estimate misses by at most one cell. Farther out
// bisect the same stretched grid that goes to the horizon.
int2 SeaCell(float2 at)
{
    float2 p=abs(at);
    float2 i=0;
    UNITY_BRANCH if(max(p.x,p.y)<25)
    {
        i=floor(p*(_SeaRadius/44));
        i-=1-step(SeaAxis(i),p);
        i=max(i,0);
    }
    else
    {
        [unroll] for(int stride=128;stride>0;stride/=2)
        {
            float2 next=i+stride;
            i+=stride*step(SeaAxis(next),p);
        }
    }
    i=min(i,_SeaRadius-1);
    return (int2)lerp(-i-1,i,step(0,at));
}

float NodeHeight(int2 id)
{
    return LOAD_TEXTURE2D(_SeaNodes,id).x;
}

// Match the two triangles of each cell, including their common diagonal.
// A filtered texture lookup would cut across the ridge on a steep face.
float WaterAtBoard(float2 at)
{
    int2 cell=SeaCell(at);
    float2 lo=SeaAxis(cell);
    float2 f=saturate((at-lo)/(SeaAxis(cell+1)-lo));
    int2 base=cell+(int)_SeaRadius;
    int2 other=f.x>f.y ? int2(1,0) : int2(0,1);
    return NodeHeight(base)*(1-max(f.x,f.y)) + NodeHeight(base+1)*min(f.x,f.y)
        + NodeHeight(base+other)*abs(f.x-f.y);
}
#endif
#endif
