using UnityEngine;

namespace PirateGame.Shipwright
{
    // Bind after aligning the FBX to deck coordinates, before placing it at sea.
    // The Jackal and the brig share a raked sternpost. The upper and lower
    // brass pins are 1.43 m apart vertically and .99 m apart fore and aft.
    internal sealed class Rudder
    {
        internal const string Part = "Rudder | stock axis Z";
        internal const float FullLock = 35;
        static readonly Vector3 Axis = new Vector3(0, 1.43f, -.99f).normalized;
        internal static Vector3 Bearing(Transform blade) => blade.position + new Vector3(0, -.53f, .185f);

        // Looking forward, positive helm turns the bow and the blade's trailing
        // edge to starboard. The blade extends aft along negative deck Z.
        internal static Quaternion Deflection(float helm, bool british=false) =>
            Quaternion.AngleAxis(-FullLock * Mathf.Clamp(helm, -1, 1), british ? Vector3.up : Axis);

        readonly Transform hinge;
        readonly Quaternion rest;

        readonly bool british;
        internal Rudder(Transform model,bool british=false)
        {
            this.british=british;
            var blade = model.Find(Part);
            if (!blade) throw new System.InvalidOperationException($"Missing rudder on {model.name}");
            hinge = new GameObject("Rudder bearing").transform;
            hinge.position = british ? blade.position : Bearing(blade);
            hinge.SetParent(model, true);
            rest = hinge.localRotation;
            blade.SetParent(hinge, true);
        }

        internal void Set(float helm) => hinge.localRotation = rest * Deflection(helm,british);
    }
}
