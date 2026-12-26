using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PirateGame.Shipwright
{
    // Deck-space cutters are rebuilt from the existing voyage snapshots. No
    // additional network state and no dependence on the camera or render time.
    internal sealed class PlankDamage
    {
        internal readonly struct Break
        {
            internal readonly Vector3 point;
            internal readonly Quaternion axes;
            internal readonly float size, boreRadius;
            internal readonly bool open;
            internal readonly int seed;

            internal Break(Vector3 point, Vector3 outward, int seed, bool open, float size = 1, float boreRadius = 0)
            {
                this.point = point;
                this.seed = seed;
                this.open = open;
                this.size = size;
                this.boreRadius = boreRadius;
                axes = Quaternion.LookRotation(outward,
                    Mathf.Abs(outward.y) > .85f ? Vector3.forward : Vector3.up);
            }

        }

        sealed class Panel
        {
            internal readonly List<Break> applied = new();
            internal MeshFilter visible;
            internal MeshCollider solid;
            internal Mesh original, cut;
            internal Matrix4x4 toDeck;
            internal Bounds bounds;
            internal Material[] paint;
            internal float thickness;

            internal bool NeedsCut(List<Break> breaks)
            {
                // Only rebuild panels in reach of a changed impact. In
                // particular, a single hit never recooks an existing bore.
                int count=0;
                bool changed=false;
                foreach (var hole in breaks)
                {
                    if (solid && !hole.open || bounds.SqrDistance(hole.point)>1) continue;
                    if (count==applied.Count)
                    {
                        applied.Add(hole);
                        changed=true;
                    }
                    else
                    {
                        var old=applied[count];
                        changed |= !old.point.Equals(hole.point) || !old.axes.Equals(hole.axes) ||
                            old.seed!=hole.seed || old.open!=hole.open || old.size!=hole.size || old.boreRadius!=hole.boreRadius;
                        applied[count]=hole;
                    }
                    count++;
                }
                if (count==applied.Count) return changed;
                applied.RemoveRange(count,applied.Count-count);
                return true;
            }
        }

        readonly List<Panel> panels = new();
        readonly List<Break> damage = new();
        readonly ShipFinish finish;
        readonly PlankCutter cutter = new();
        PatrolBrig previous;
        HullDamage voyage;
        int revision;

        // Physics owns a separate set of wood panels for each brig. Intact
        // colliders share the imported mesh until penetration opens a passage.
        internal PlankDamage() { }

        internal static bool Timber(string name) =>
            name.EndsWith("strakes") || name.EndsWith("rubbing wales") || name.EndsWith("inner frames") ||
            name.EndsWith("open gunports") || name.StartsWith("Transom") || name.StartsWith("Quarterdeck") ||
            name.StartsWith("Gallery") || name.StartsWith("Sternpost") ||
            name.EndsWith("shell") || name.EndsWith("wales and gilding") ||
            name.EndsWith("bulwarks") || name.EndsWith("oak frames") ||
            name.Contains("solid stern") || name.Contains("cutwater") ||
            name.StartsWith("Weather deck");

        // Bind once, with the model in deck coordinates, before going to sea.
        internal PlankDamage(Transform model, ShipFinish finish)
        {
            this.finish = finish;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                string name = filter.name;
                if (!Timber(name) && name != "Trim - Patrol" && name != "Counter | glazed gallery") continue;
                Add(filter, null);
            }
        }

        internal void Add(MeshFilter part, MeshCollider collider)
        {
            var renderer = part.GetComponent<Renderer>();
            panels.Add(new Panel {
                visible = collider ? null : part, solid = collider,
                original = collider ? collider.sharedMesh : part.sharedMesh,
                paint = collider ? null : renderer.sharedMaterials,
                bounds = renderer.bounds, toDeck = part.transform.localToWorldMatrix,
                thickness = part.name.EndsWith("oak frames") ? .15f :
                    part.name.EndsWith("wales and gilding") ? .078f :
                    part.name.StartsWith("Trim -") ? 0 : .11f
            });
        }

        internal void SyncPatrol(in PatrolBrig brig, HullDamage hull)
        {
            // Clients only receive standard long-gun marks. Rebuild the same
            // footprints from the existing five-mark snapshot on both peers.
            if (hull == null)
            {
                if (voyage == null && SameMarks(brig)) return;
                voyage = null;
                previous = brig;
                damage.Clear();
                for (int i=0; i<brig.Scars.Length; i++)
                {
                    var hit = brig.Scars[i];
                    bool through = false;
                    for (int j=0; j<damage.Count; j++)
                    {
                        var prior = damage[j];
                        if ((prior.point-hit.Point).sqrMagnitude >= 4*HullDamage.SmallRadius*HullDamage.SmallRadius) continue;
                        through = true;
                        damage[j] = new Break(prior.point,prior.axes*Vector3.forward,prior.seed,true,
                            boreRadius: HullDamage.SmallRadius);
                    }
                    damage.Add(new Break(hit.Point,hit.Normal,i,through,boreRadius: HullDamage.SmallRadius));
                }
                Rebuild();
                return;
            }
            if (voyage == hull && revision == hull.Revision) return;
            voyage = hull;
            revision = hull.Revision;
            damage.Clear();
            foreach (var cut in hull.Cuts)
                damage.Add(new Break(new Vector3(cut.X,cut.Y,cut.Z), new Vector3(cut.Nx,cut.Ny,cut.Nz),
                    cut.Index, cut.Open, boreRadius: cut.Radius));
            Rebuild();
        }

        bool SameMarks(in PatrolBrig brig)
        {
            if (brig.Scars.Length != previous.Scars.Length) return false;
            for (int i=0; i<brig.Scars.Length; i++)
                if (!brig.Scars[i].Point.Equals(previous.Scars[i].Point) ||
                    !brig.Scars[i].Normal.Equals(previous.Scars[i].Normal)) return false;
            return true;
        }

        internal void Sync(HullDamage hull)
        {
            if (voyage == hull && revision == hull.Revision) return;
            voyage = hull;
            revision = hull.Revision;
            damage.Clear();
            foreach (var cut in hull.Cuts)
            {
                var pose = BreachView.Location(cut);
                bool dent = !cut.Open && !cut.Patched;
                damage.Add(new Break(pose.position, pose.rotation * Vector3.forward,
                    cut.Index + 11, cut.Hits > 1, dent ? .48f : HullDamage.StationScale));
            }
            Rebuild();
        }

        void Rebuild()
        {
            foreach (var panel in panels)
            {
                if (!panel.NeedsCut(damage)) continue;
                bool modified = false;
                if (panel.applied.Count>0) cutter.Read(panel.original, panel.toDeck, panel.thickness, panel.visible);
                foreach (var hole in panel.applied) modified |= cutter.Carve(hole);
                if (!modified && !panel.cut) continue;
                if (panel.solid) panel.solid.sharedMesh = null;
                if (modified)
                {
                    if (!panel.cut) panel.cut = new Mesh { name = panel.original.name + " fractured" };
                    cutter.Write(panel.cut);
                }
                var mesh = modified ? panel.cut : panel.original;
                if (panel.solid) panel.solid.sharedMesh = mesh;
                else
                {
                    panel.visible.sharedMesh = mesh;
                    var renderer = panel.visible.GetComponent<Renderer>();
                    if (modified)
                    {
                        var paints = new Material[panel.paint.Length + 2];
                        panel.paint.CopyTo(paints, 0);
                        paints[panel.paint.Length] = finish.Paint("Keel");
                        paints[panel.paint.Length + 1] = finish.Paint("Oak");
                        renderer.sharedMaterials = paints;
                    }
                    else renderer.sharedMaterials = panel.paint;
                }
                if (!modified)
                {
                    Object.Destroy(panel.cut);
                    panel.cut = null;
                }
            }
        }

        internal void Close()
        {
            foreach (var panel in panels)
                if (panel.cut) Object.Destroy(panel.cut);
        }
    }
}
