// Temporary dyes for the original single-mesh cast. Shared by the deck and inventory.
float4 _Worn;
half3 TrialColour(half3 colour,half4 mask)
{
    half4 cloth=mask*_Worn;
    half light=dot(colour,half3(.30,.55,.15));
    half3 dye=cloth.x*half3(.67,.052,.03)+cloth.y*half3(.017,.36,.295)
        +cloth.z*half3(.84,.435,.079)+cloth.w*half3(.063,.166,.442);
    return colour*(1-saturate(dot(cloth,half4(1,1,1,1))))+dye*(.13+min(1.0,light*3.55));
}
