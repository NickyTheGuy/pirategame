// Depth in metres, positive toward the sea. A broken cap rolls up to
// the wet line. The thinner wash follows it a little way onto the sand.
// Both sides sample the same chart position and the same voyage clock.
float BeachNoise(float2 p)
{
    float2 cell=floor(p), f=frac(p);
    f=f*f*(3-2*f);
    uint4 h=(asuint(int4(cell.x,cell.x+1,cell.x,cell.x+1))*0x12f3b243u)
           ^(asuint(int4(cell.y,cell.y,cell.y+1,cell.y+1))*0xa31e8901u);
    h^=h>>15; h*=0x9e3779b9u; h^=h>>17;
    float4 taps=float4(h&65535u)/65535.0;
    return lerp(lerp(taps.x,taps.y,f.x),lerp(taps.z,taps.w,f.x),f.y);
}

half3 Swash(half3 surface,float2 chart,float depth,float t,float pixel)
{
    half3 result=surface;
    UNITY_BRANCH if(depth>=-.94 && depth<=3.64 && pixel<=4.8)
    {
        float bay=BeachNoise(chart*.037);
        float tide=1.22*t+3.9*bay+.0123*chart.x;
        float p=depth+.27*sin(tide)+.12+.19*(bay-.5);
        float cap=sin(3.58*depth+tide+1.46*bay);
        float2 drift=chart*.57+float2(.41*t,-.13*t);
        float froth=BeachNoise(drift);
        float beads=lerp(BeachNoise(drift*3.59+froth),.5,smoothstep(.14,.81,pixel));
        float film=.56*froth+.44*beads;
        float lip=p+.41*(film-.5);
        float white=(1-smoothstep(.045,.38+.09*pixel,abs(lip)))*smoothstep(.23,.62,film+.1);
        float foam=smoothstep(.56,1.23,cap+.83*(film-.44))*(1-smoothstep(.51,3.61,depth))*smoothstep(-.35,.22,p);
        float wash=(1-smoothstep(.28,.69,p))*smoothstep(-.2,.003,lip);
        half3 c=lerp(surface,half3(.32,.79,.64),.43*wash);
        c=lerp(c,half3(.89,1.08,1.09)*(.75+.5*film),saturate(.95*white+.71*foam));
        result=lerp(surface,c,1-smoothstep(2.4,4.8,pixel));
    }
    return result;
}
