#ifndef PIRATE_SEA_NOISE
#define PIRATE_SEA_NOISE

// World-space gradient Perlin noise. Hash each signed lattice coordinate
// independently. No repeating normal map or permutation table.
float2 SeaGradient(int2 cell, uint seed)
{
    uint h = asuint(cell.x)*0x8da6b343u ^ asuint(cell.y)*0xd8163841u ^ seed;
    h ^= h >> 16;
    h *= 0x7feb352du;
    h ^= h >> 15;
    h *= 0x846ca68bu;
    h ^= h >> 16;
    return float2(h & 65535u,h >> 16) / 32768.0 - 1;
}

// Value and analytic derivatives. The derivative of the quintic interpolation
// weight matters for a continuous normal where two cells meet.
float3 SeaPerlin(float2 p, uint seed)
{
    int2 cell = (int2)floor(p);
    float2 f = frac(p);
    float2 u = f*f*f*(f*(f*6-15)+10);
    float2 du = 30*f*f*(f-1)*(f-1);
    float2 a = SeaGradient(cell,seed), b = SeaGradient(cell+int2(1,0),seed);
    float2 c = SeaGradient(cell+int2(0,1),seed), d = SeaGradient(cell+int2(1,1),seed);
    float4 h = float4(dot(a,f),dot(b,f-float2(1,0)),dot(c,f-float2(0,1)),dot(d,f-1));
    float2 rows = lerp(h.xz,h.yw,u.x);
    float2 grad = lerp(lerp(a,b,u.x),lerp(c,d,u.x),u.y);
    grad += du * float2(lerp(h.y-h.x,h.w-h.z,u.y), rows.y-rows.x);
    return float3(lerp(rows.x,rows.y,u.y),grad);
}

// Vary the aspect and orientation independently of wave travel.
float3 SeaBand(float2 p, float2 axis, float width, float2 drift, uint seed)
{
    float2 across = float2(-axis.y,axis.x)*width;
    float3 wave = SeaPerlin(float2(dot(p,axis),dot(p,across))+drift,seed);
    return float3(wave.x,axis*wave.y + across*wave.z);
}

// Rotationally distributed gradients on triangles give the short waves
// and vortices a different spatial structure from the broad Perlin swells.
float3 Surflet(int2 cell, float2 p, uint seed)
{
    float2 g = SeaGradient(cell,seed);
    float t = max(0,.5 - dot(p,p));
    float h = dot(g,p);
    return t*t*t*float3(t*h,t*g - 8*h*p);
}

float3 SeaSimplex(float2 p, uint seed)
{
    const float skew = .3660254, unskew = .21132487;
    int2 cell = (int2)floor(p + (p.x+p.y)*skew);
    float2 f = p - float2(cell) + (cell.x+cell.y)*unskew;
    int2 stepTo = f.x > f.y ? int2(1,0) : int2(0,1);
    return 55*(Surflet(cell,f,seed) + Surflet(cell+stepTo,f-stepTo+unskew,seed)
             + Surflet(cell+1,f-1+2*unskew,seed));
}

// Differentiate the five height profiles used by Ocean.Height.
float3 WindProfile(float3 wave, int band)
{
    float n = wave.x;
    if (band == 1) return float3(n+.64*(n*n-.041),wave.yz*(1+1.28*n));
    if (band == 2) return float3(n*(.76+2.1*n*n),wave.yz*(.76+6.3*n*n));
    if (band == 3)
    {
        float lip = sqrt(n*n+.009);
        return float3(.7*n+.83*(lip-.196),wave.yz*(.7+.83*n/lip));
    }
    if (band == 4)
    {
        float divisor = .69+abs(n);
        return float3(n/divisor,wave.yz*(.69/(divisor*divisor)));
    }
    return wave;
}

// Distance between the nearest two irregular bubble sites. Close distances
// mark the fine, connected films around pockets of clear water.
float FoamFilm(float2 p)
{
    int2 cell = (int2)floor(p);
    float2 f = frac(p), nearest = 5;
    [unroll] for (int x=-1; x<=1; x++)
    [unroll] for (int y=-1; y<=1; y++)
    {
        int2 offset = int2(x,y);
        float2 r = offset + .5 + .46*SeaGradient(cell+offset,0xda62ad59u) - f;
        float d = dot(r,r);
        nearest = float2(min(nearest.x,d),min(nearest.y,max(nearest.x,d)));
    }
    return sqrt(nearest.y)-sqrt(nearest.x);
}

// Small, drifting ripples shared by the sea and the sheet that runs
// up a plank. Both passes sample the same place in moving sea coordinates.
float3 ContactRipple(float2 p,float time)
{
    return SeaSimplex((p-time*float2(.27,-.19))*6.3,0x1825df49u);
}

// Rotate the gradients of two stream functions to get swirling, locally
// incompressible flow. Z marks narrow reaches with fast, disturbed water.
float3 SeaCurrent(float2 p, float time)
{
    float2 q = p - float2(.27,-.19)*time;
    float3 channel = SeaBand(q,float2(.097,.167),.31,float2(7.4,-2.81),0xc27d4ebfu);
    float3 eddy = SeaSimplex(q*.213 + float2(.13,-.076)*time,0xb342901du);
    float2 flow = float2(.27,-.19) + float2(channel.z,-channel.y)*3.6 + float2(eddy.z,-eddy.y)*.16;
    float fast = smoothstep(.51,1.02,length(flow))*smoothstep(.025,.32,channel.x+.17*eddy.x);
    return float3(flow,fast);
}
#endif
