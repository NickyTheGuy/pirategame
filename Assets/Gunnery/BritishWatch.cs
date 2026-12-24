using PirateGame.Shipwright;
using Unity.Netcode;
using UnityEngine;

namespace PirateGame.Gunnery
{
    internal sealed partial class PatrolRange
    {
        // The first two posts are the captain and shipwright. Each subsequent
        // post serves the two ports at the same longitudinal station on II/III.
        internal struct Watchman : INetworkSerializeByMemcpy
        {
            internal Vector3 Feet;
            internal CharacterHealth Health;
        }
        internal readonly Watchman[][] Watch = new Watchman[PatrolBrig.Count][];

        internal static Vector3 Post(int tier, int slot)
        {
            if (slot == 0) return tier switch {
                0 => new Vector3(0,.45f,-9.545f),
                1 => new Vector3(0,.9f,-11.469f),
                _ => new Vector3(0,1.1f,-13.169f)
            };
            if (slot == 1) return new Vector3(-1.06f,0,tier == 0 ? 6.28f : tier == 1 ? 7.81f : 10.67f);
            var pivot = PatrolBattery.Pivot(PatrolBattery.Start(tier) + slot - 2);
            float x = tier == 0 ? 1.154f : tier == 1 ? 1.4f : -pivot.x - 1.62f;
            return new Vector3(x,0,pivot.z + (tier == 0 ? -.887f : .135f));
        }

        void Muster(int index)
        {
            int tier = index/2;
            int gunners = tier == 0 ? 1 : (PatrolBattery.Start(tier+1)-PatrolBattery.Start(tier))/2;
            var watch = Watch[index] = new Watchman[2 + gunners];
            for (int i=0; i<watch.Length; i++) watch[i].Feet = Post(tier,i);
        }

        internal bool Manned(int gun)
        {
            int tier = PatrolBattery.Tier(gun);
            int post = tier == 0 ? 2 : 2 + PatrolBattery.Slot(gun);
            return !Watch[2*tier+1][post].Health.Disabled;
        }

        void StepWatch(int index, float dt)
        {
            var watch = Watch[index];
            int tier = index/2;
            for (int i=0; i<watch.Length; i++)
            {
                ref var sailor = ref watch[i];
                if (sailor.Health.Dead) continue; // Only a replacement ship brings a fresh crew.
                var feet = sailor.Feet;
                var dest = sailor.Health.Disabled ? feet + sailor.Health.Step(dt)
                    : Vector3.MoveTowards(feet,Post(tier,i),2.8f*dt);
                if (feet == dest) continue;

                // Keep the captain on the raised stern. Elsewhere bound the
                // walk by the beam, then test the detailed rail, guns and spars.
                bool blocked = i == 0 ? (dest-Post(tier,0)).sqrMagnitude > 1 :
                    Mathf.Abs(dest.x) > (tier == 0 ? 2.48f : tier == 1 ? 3.15f : 3.55f);
                for (int j=0; j<watch.Length; j++)
                    if (i != j && !watch[j].Health.Dead && CharacterBody.Blocks(feet,dest,watch[j].Feet))
                        blocked = true;
                if (!blocked && !geometry.CapsuleCast(feet+Vector3.up*.4f,feet+Vector3.up*1.5f,
                    CharacterBody.Radius,(dest-feet).normalized,out _,(dest-feet).magnitude,
                    (1 << SparLayer(tier)) | (1 << ShipLayer(index)),QueryTriggerInteraction.Ignore))
                    sailor.Feet = dest;
            }
        }
    }
}
