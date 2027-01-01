using System.Collections.Generic;
using UnityEngine;

namespace PirateGame.Shipwright
{
    // Shared by both rendered ships and the Shipwright model. The authority
    // builds its shot scene from the original FBX, without these decorative parts.
    public sealed class ShipFinish
    {
        readonly Dictionary<string, Material> paints = new();
        readonly Dictionary<string, Mesh> trim = new();
        // Unity uses the filename for the importer's main asset in a player.
        internal Material Inlay { get; } = Resources.Load<Material>("ShipFinish");

        internal ShipFinish()
        {
            foreach (var paint in Resources.LoadAll<Material>("ShipFinish")) paints.Add(paint.name,paint);
            foreach (var part in Resources.LoadAll<Mesh>("ShipFinish")) trim.Add(part.name,part);
        }

        public static bool IsGun(string name) => name.EndsWith(" - barrel pitch") ||
            name.EndsWith(" - carriage") || name.EndsWith(" - trucks & breeching");

        internal Material Paint(string name) => paints.TryGetValue(name,out var mat) ? mat : null;
        internal Material Fittings => paints["Fittings"];
        internal Mesh Detail(string name) => trim[name];

        void Attach(Transform parent, string key, bool room=false)
        {
            // Baked in deck metres, including the local FBX axis correction.
            var part = new GameObject("Trim - "+key);
            part.transform.SetParent(parent,true);
            part.AddComponent<MeshFilter>().sharedMesh = Detail(key);
            var renderer = part.AddComponent<MeshRenderer>();
            // Retain the original module and socket for swapping and collision.
            // Only the new single-mesh kit should be visible in a fitted bay.
            if (room) parent.GetComponent<MeshRenderer>().enabled=false;
            renderer.sharedMaterial = room ? Fittings : Inlay;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        internal void Install(Transform ship, Transform kit)
        {
            Attach(ship,"Jackal");
            Attach(ship.Find(ShipFittings.Workshop),"Workshop",true);
            foreach (var choice in Refit.Choices(Berth.LowerDeck))
                if (choice != Part.Workshop) Attach(kit.Find(choice.ToString()),choice.ToString(),true);
        }

        internal void Patrol(Transform ship) => Attach(ship,"Patrol");
    }
}
