// Temporary dyes for the original single-mesh cast. Shared by the deck and inventory.
float4 _Worn;
half3 TrialColour(half3 colour,half4 mask)
{
    half4 cloth=mask*_Worn;
    half light=dot(colour,half3(.30,.55,.15));
    half3 dye=cloth.x*half3(.88,.054,.029)+cloth.y*half3(.016,.57,.46)
        +cloth.z*half3(.93,.52,.10)+cloth.w*half3(.075,.24,.72);
    return colour*(1-saturate(dot(cloth,half4(1,1,1,1))))+dye*(.24+min(1.0,light*3.35));
}
