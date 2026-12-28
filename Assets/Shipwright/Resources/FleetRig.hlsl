// Kept in one constant buffer for the full ship. The original gunnery and
// flag simulations supply the transforms. Colour and fabric UVs stay intact.
CBUFFER_START(UnityPerMaterial)
    float _Distant, _Hoist;
    float4 _MainCloth, _ForeCloth;
    float4 _MainCuts[4], _ForeCuts[4];
    float4 _Streamers[585];
    float4 _Ports[100], _Angles[100];
    float _Foot[16];
CBUFFER_END

float3 RigVertex(float3 p, float4 tag)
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
        return p;
    }
    float4 pivot = _Ports[part-1], pose = _Angles[part-1];
    float2 forward = float2(pivot.w,1-abs(pivot.w));
    float2 right = float2(forward.y,-forward.x);
    float3 d = p - pivot.xyz;
    float travel = dot(d.xz,forward);
    if (tag.y > 0)
    {
        float s,c;
        sincos(pose.y,s,c);
        float height = travel*s+d.y*c;
        travel = travel*c-d.y*s;
        d.y = height;
    }
    float sn,cs;
    sincos(pose.x,sn,cs);
    d.xz = (forward*cs+right*sn)*(travel-pose.z)+(right*cs-forward*sn)*dot(d.xz,right);
    return pivot.xyz+d;
}
