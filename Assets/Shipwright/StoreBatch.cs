using UnityEngine;

namespace PirateGame.Shipwright
{
    // Intact decks and dock exhibits share one mesh. Only a damaged ship
    // owns a replacement, released on the next hit or when the ship retires.
    internal sealed class StoreBatch : MonoBehaviour
    {
        DeckStores library;
        string key;
        MeshFilter filter;
        Mesh whole, damaged;
        internal MeshRenderer Renderer { get; private set; }
        internal StorePlan Plan { get; private set; }
        internal uint Broken { get; private set; }
        internal StoreFragments Fragments(StorePlan.Kind kind) => library.Fragments(kind);
        int lastFrame=-2;

        internal void Initialize(DeckStores stores, string design, MeshRenderer renderer)
        {
            library=stores;
            key=design;
            Renderer=renderer;
            Plan=StorePlan.Get(key);
            filter=GetComponent<MeshFilter>();
            whole=filter.sharedMesh;
        }

        internal uint Refresh(uint broken)
        {
            bool present=lastFrame==Time.frameCount-1;
            lastFrame=Time.frameCount;
            if(Broken==broken) return 0;
            uint lost=broken&~Broken;
            Broken=broken;
            if(damaged) Destroy(damaged);
            damaged=broken==0 ? null : library.Combine(key,broken);
            filter.sharedMesh=damaged ? damaged : whole;
            return present ? lost : 0;
        }

        void OnDestroy()
        {
            if(damaged) Destroy(damaged);
        }
    }
}
