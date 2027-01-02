using UnityEngine;

namespace PirateGame
{
    internal sealed partial class WindwardMap
    {
        Transform palms;
        void PlaceSanTelmoPalms()
        {
            var grove=Resources.Load<GameObject>("SanTelmoPalms");
            if (!grove) return;
            palms=Instantiate(grove, land, false).transform;
            palms.localPosition=new Vector3(13472,0,19456);
            var properties=new MaterialPropertyBlock();
            foreach(Transform tree in palms)
            {
                Vector3 p=tree.localPosition+palms.localPosition;
                // Match the diagonal used in BuildPatch, including sloping sand.
                float u=p.x*(Width-1)/East, v=p.z*(Height-1)/North;
                int x=(int)u,z=(int)v;
                u-=x;
                v-=z;
                float y=HeightAt(x,z)*(1-Mathf.Max(u,v))+HeightAt(x+1,z+1)*Mathf.Min(u,v)
                    +Mathf.Abs(u-v)*(u>v ? HeightAt(x+1,z) : HeightAt(x,z+1));
                tree.localPosition+=Vector3.up*(y-.065f);
                properties.SetFloat("_WindDelay",.14f*tree.localPosition.z-.08f*tree.localPosition.x);
                properties.SetFloat("_CrownHeight",tree.localScale.x*(tree.name switch {
                    "Dune"=>4.1f,"Bow"=>7.3f,"Spire"=>11f,
                    "Sprout"=>3f,"Lagoon"=>5.3f,"Hook"=>7.1f,
                    "Sway"=>8.2f,"Reach"=>10.2f,"Sentinel"=>11.8f,_=>7.4f }));
                foreach(var part in tree.GetComponentsInChildren<MeshRenderer>(true))
                    part.SetPropertyBlock(properties);
            }
            Debug.Log($"San Telmo palms: {palms.childCount}");
        }
    }
}
