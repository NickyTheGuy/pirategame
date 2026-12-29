// The canvas stays opaque. Transmit the warm part of the key through
// backlit linen without changing the silhouette, tear mask or shadow pass.
half3 LitCanvas(half3 pigment, float3 n, float3 view, Light sun)
{
    half facing = dot(n,sun.direction);
    half back = saturate(-facing);
    half glow = saturate(dot(-view,sun.direction));
    half spill = (.13h + .40h*back + .37h*glow*glow) * (.66h + .34h*sun.shadowAttenuation);
    half3 indirect = half3(.33,.40,.51) * (.96h + .18h*n.y);
    half3 direct = sun.color * (.49h * saturate(facing) * sun.shadowAttenuation);
    return pigment * (indirect + direct + sun.color*half3(1,.84,.61)*spill);
}

float4 _DeckFlash;

half3 FleetDaylight(half3 pigment, half3 grain, float layer, float3 local, float3 n, float3 eye, Light sun)
{
    float range = max(.001,length(eye));
    float3 view = eye/range;
    half3 colour;
    if (layer >= 63)
        colour = LitCanvas(pigment,n,view,sun);
    else
    {
        // Subdue bright untextured brass behind nearby fighters. Reuse
        // the surface distance here instead of testing every ship vertex.
        if (layer < 0 && range < 52)
        {
            #ifdef UNITY_COLORSPACE_GAMMA
            bool brass = pigment.r>.90h && pigment.g>.59h && pigment.b<.60h;
            half3 reduction = half3(.18h,.24h,.12h);
            #else
            bool brass = pigment.r>.787h && pigment.g>.307h && pigment.b<.319h;
            half3 reduction = half3(.36h,.45h,.24h);
            #endif
            if (brass) pigment *= 1-reduction*saturate((52-range)/30);
        }
        half3 sky = half3(.27,.36,.46) * (.91 + .30 * n.y);
        half3 direct = sun.color * (.52 * saturate(dot(n,sun.direction)) * sun.shadowAttenuation);
        colour = pigment * (sky + direct);
        // The upper planks catch a broken strip of reflected sky. Use the
        // timber grain already sampled for colour, and fade before the LOD.
        UNITY_BRANCH if (range < 55 && layer >= 0 && n.y > .74 && local.y > -.10)
        {
            half film = smoothstep(.74,1,n.y) * (1-smoothstep(19,55,range));
            film *= .36 + .64*smoothstep(.19,.85,grain.r);
            half edge = 1-saturate(dot(view,n));
            half sunward = saturate(dot(reflect(-view,n),sun.direction));
            half glint = pow(sunward,64) * sun.shadowAttenuation;
            colour *= 1-.20*film;
            colour += film * (half3(.14,.27,.40)*edge*edge*edge + .32*sun.color*glint);
        }
    }
    // The short amber spill follows the same muzzle and lifetime as the
    // powder jet. Keep the falloff local to the gun and its surrounding rail.
    UNITY_BRANCH if (_DeckFlash.w > 0 && range < 38)
    {
        float3 delta = _DeckFlash.xyz - (_WorldSpaceCameraPos - eye);
        float d2 = dot(delta,delta);
        half glow = saturate(1-d2/30.25);
        half facing = saturate(dot(n,delta)*rsqrt(max(.04,d2)));
        colour += pigment * half3(2.8,1.16,.32) * (_DeckFlash.w * glow * glow * facing);
    }
    half haze = .64 * smoothstep(62,560,range);
    return lerp(colour,half3(.53,.73,.84),haze);
}
