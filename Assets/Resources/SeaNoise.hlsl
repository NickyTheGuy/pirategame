#ifndef PIRATE_SEA_NOISE
#define PIRATE_SEA_NOISE

// World-space gradient Perlin noise. Hash each signed lattice coordinate
// independently. No repeating normal map or permutation table.
float2 SeaGradient(int2 cell)
{
    uint h = asuint(cell.x)*0x8da6b343u ^ asuint(cell.y)*0xd8163841u;
    h ^= h >> 16;
    h *= 0x7feb352du;
    h ^= h >> 15;
    h *= 0x846ca68bu;
    h ^= h >> 16;
    return float2(h & 65535u,h >> 16) / 32768.0 - 1;
}

// Value and analytic derivatives. The derivative of the quintic interpolation
// weight matters for a continuous normal where two cells meet.
float3 SeaPerlin(float2 p)
{
    int2 cell = (int2)floor(p);
    float2 f = frac(p);
    float2 u = f*f*f*(f*(f*6-15)+10);
    float2 du = 30*f*f*(f-1)*(f-1);
    float2 a = SeaGradient(cell), b = SeaGradient(cell+int2(1,0));
    float2 c = SeaGradient(cell+int2(0,1)), d = SeaGradient(cell+int2(1,1));
    float4 h = float4(dot(a,f),dot(b,f-float2(1,0)),dot(c,f-float2(0,1)),dot(d,f-1));
    float2 rows = lerp(h.xz,h.yw,u.x);
    float2 grad = lerp(lerp(a,b,u.x),lerp(c,d,u.x),u.y);
    grad += du * float2(lerp(h.y-h.x,h.w-h.z,u.y), rows.y-rows.x);
    return float3(lerp(rows.x,rows.y,u.y),grad);
}

// Vary the aspect and orientation independently of wave travel.
float3 SeaBand(float2 p, float2 axis, float width, float2 drift)
{
    float2 across = float2(-axis.y,axis.x)*width;
    float3 wave = SeaPerlin(float2(dot(p,axis),dot(p,across))+drift);
    return float3(wave.x,axis*wave.y + across*wave.z);
}

// Rotate the gradients of two stream functions to get swirling, locally
// incompressible flow. Z marks narrow reaches with fast, disturbed water.
float3 SeaCurrent(float2 p, float time)
{
    float2 q = p - float2(.27,-.19)*time;
    float3 channel = SeaBand(q,float2(.097,.167),.31,float2(7.4,-2.81));
    float3 eddy = SeaBand(q,float2(-.38,.275),.81,float2(.13,-.076)*time);
    float2 flow = float2(.27,-.19) + float2(channel.z,-channel.y)*3.6 + float2(eddy.z,-eddy.y)*.77;
    float fast = smoothstep(.51,1.02,length(flow))*smoothstep(.025,.32,channel.x+.17*eddy.x);
    return float3(flow,fast);
}
#endif
