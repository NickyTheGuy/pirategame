// GunView sends the hottest visible discharges in camera priority order.
// Keep the lead lamp available to the close gun effects independently.
float4 _DeckFlash, _VolleyLights[6];
float _VolleyCount;

float4 PortLight(int i)
{
    return i==0 ? _DeckFlash : _VolleyLights[i];
}

half3 DeckSpill(float3 world, float3 n, half3 pigment)
{
    half strength=0;
    UNITY_LOOP for(int i=0;i<(int)_VolleyCount;i++)
    {
        float4 lamp=PortLight(i);
        float3 delta=lamp.xyz-world;
        float d2=dot(delta,delta);
        half glow=saturate(1-d2/46.24);
        half facing=saturate(dot(n,delta)*rsqrt(max(.04,d2)));
        strength+=lamp.w*glow*glow*(.072h+.928h*facing);
    }
    return (pigment+.04h)*half3(4.9h,1.51h,.263h)*strength;
}
