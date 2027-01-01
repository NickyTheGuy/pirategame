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
            internal readonly float size;
            internal readonly bool open, wide;
            internal float Width => (wide ? .321f : .185f) * size;
            internal float Height => (wide ? HullDamage.LargeRadius : HullDamage.SmallRadius) * size;
            internal readonly int seed;
            internal readonly BrokenTimber notch;

            internal Break(BrokenTimber rail) : this(rail.Point,rail.Face,rail.Seed,true)
            {
                notch=rail;
            }

            internal Break(Vector3 point, Vector3 outward, int seed, bool repeated, float size = 1, bool critical = false)
            {
                notch=default;
                this.point = point;
                this.seed = seed;
                wide = repeated;
                open = repeated || critical;
                this.size = size;
                axes = Quaternion.LookRotation(outward,
                    Mathf.Abs(outward.y) > .85f ? Vector3.forward : Vector3.up);
            }

            // A second ball must strike the same patch of timber. Distance
            // through the planks allows for raised wales and the inner frames.
            internal bool Near(PatrolBrig.Mark mark)
            {
                var p = Quaternion.Inverse(axes) * (mark.Point - point);
                return Mathf.Abs(p.z) < .26f && p.x*p.x/.16f + p.y*p.y/.0784f < 1;
            }
        }

        sealed class Panel
        {
            internal readonly List<Break> applied = new();
            internal MeshFilter visible;
            internal MeshCollider solid;
            internal Mesh original, cut, imported;
            internal Matrix4x4 toDeck;
            internal Bounds bounds;
            internal Material[] paint;
            internal float thickness;

            internal bool NeedsCut(List<Break> breaks,out int start)
            {
                // Only rebuild panels in reach of a changed impact. In
                // particular, a single hit never recooks an existing bore.
                int count=0;
                bool changed=false;
                start=cut && visible ? applied.Count : 0;
                foreach (var hole in breaks)
                {
                    if (solid && !hole.open || bounds.SqrDistance(hole.point)>(hole.notch.Rail ? 4f : 1f)) continue;
                    if (count==applied.Count)
                    {
                        applied.Add(hole);
                        changed=true;
                    }
                    else
                    {
                        var old=applied[count];
                        if(!old.point.Equals(hole.point) || !old.axes.Equals(hole.axes) ||
                            old.seed!=hole.seed || old.open!=hole.open || old.wide!=hole.wide || old.size!=hole.size ||
                            old.notch.Rail!=hole.notch.Rail || old.notch.Repeated!=hole.notch.Repeated)
                        {
                            start=0;
                            changed=true;
                        }
                        applied[count]=hole;
                    }
                    count++;
                }
                if (count==applied.Count) return changed;
                start=0;
                applied.RemoveRange(count,applied.Count-count);
                return true;
            }
        }

        readonly List<Panel> panels = new();
        readonly List<Break> damage = new();
        readonly ShipFinish finish;
        readonly Transform root;
        CannonScars scars;
        readonly PlankCutter cutter = new();
        PatrolBrig previous;
        HullDamage voyage;
        int revision;

        // Physics owns a separate set of wood panels for each brig. Intact
        // colliders share the imported mesh until a second hit opens a passage.
        internal PlankDamage() { }

        internal static bool Cuttable(string name) => Timber(name) || name == "Trim - Patrol" ||
            name == "Counter | glazed gallery" || name == "Patrol | low taffrail and two stern lamps";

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
            root = model;
            this.finish = finish;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>())
            {
                string name = filter.name;
                if (!Cuttable(name)) continue;
                Add(filter, null);
            }
        }

        internal void Add(MeshFilter part, MeshCollider collider)
        {
            var renderer = part.GetComponent<Renderer>();
            var paint=collider ? null : renderer.sharedMaterials;
            var source=collider ? collider.sharedMesh : part.sharedMesh;
            // The visual shell owns the moulded replacement for this voyage.
            // Shot colliders keep their separate, unmodified imported arrays.
            var shaped=collider ? null : ClassicPlanking.Shape(part,paint);
            if(shaped) part.sharedMesh=shaped;
            panels.Add(new Panel {
                visible = collider ? null : part, solid = collider,
                original = shaped ? shaped : source, imported = shaped ? source : null,
                paint = paint,
                bounds = renderer.bounds, toDeck = part.transform.localToWorldMatrix,
                thickness = part.name.EndsWith("oak frames") ? .15f :
                    part.name.EndsWith("wales and gilding") ? .078f :
                    part.name.StartsWith("Trim -") ? 0 : .11f
            });
        }

        internal void Sync(in PatrolBrig brig,HullDamage hull)
        {
            if(root) scars??=new CannonScars(root);
            if(hull.Cuts.Count!=0)
            {
                if(voyage==hull && revision==hull.Revision) return;
                voyage=hull;
                revision=hull.Revision;
                previous=default;
                damage.Clear();
                foreach(var cut in hull.Cuts)
                {
                    if(cut.Hits==0) continue;
                    var point=new Vector3(cut.X,cut.Y,cut.Z);
                    var n=new Vector3(cut.Nx,cut.Ny,cut.Nz);
                    if(n.sqrMagnitude<.01f) n=point.x<0 ? Vector3.left : Vector3.right;
                    var notch=new BrokenTimber(cut,null,null,brig.HullIndex);
                    damage.Add(notch.Rail ? new Break(notch) : new Break(point,n,cut.Index,cut.Hits>1,cut.Scale,cut.Critical));
                }
                Rebuild();
                return;
            }
            // While the first reliable delta is in flight, a new contact
            // is still visible through the five-mark motion snapshot.
            int count = brig.Scars.Length;
            bool changed = voyage!=null || count != previous.Scars.Length;
            voyage=null;
            for (int i = 0; !changed && i < count; i++)
                changed = !brig.Scars[i].Point.Equals(previous.Scars[i].Point) ||
                    !brig.Scars[i].Normal.Equals(previous.Scars[i].Normal);
            if (!changed) return;
            previous = brig;
            damage.Clear();
            for (int i = 0; i < count; i++)
            {
                var hit = brig.Scars[i];
                int j = 0;
                while (j < damage.Count && !damage[j].Near(hit)) j++;
                if (j == damage.Count)
                    damage.Add(new Break(hit.Point, hit.Normal, i, false));
                else if (!damage[j].open)
                {
                    var first = damage[j];
                    damage[j] = new Break(first.point, first.axes * Vector3.forward, first.seed, true);
                }
            }
            Rebuild();
        }

        internal void Sync(HullDamage hull)
        {
            if (voyage == hull && revision == hull.Revision) return;
            voyage = hull;
            revision = hull.Revision;
            damage.Clear();
            foreach (var cut in hull.Cuts)
            {
                if (cut.Hits == 0) continue;
                var notch=new BrokenTimber(cut,null,null);
                if(notch.Rail && !cut.Patched)
                {
                    damage.Add(new Break(notch));
                    continue;
                }
                var pose = BreachView.Location(cut);
                bool dent = !cut.Open && !cut.Patched;
                damage.Add(new Break(pose.position, pose.rotation * Vector3.forward,
                    cut.Index + 11, cut.Hits > 1, dent ? .48f : HullDamage.StationScale * cut.Scale, cut.Critical));
            }
            Rebuild();
        }

        void Rebuild()
        {
            scars?.Show(damage);
            foreach (var panel in panels)
            {
                if (!panel.NeedsCut(damage,out int start)) continue;
                // Successive impacts can continue from the exact previous mesh.
                // A repair, changed bore, reset or physics panel replays from source.
                bool resume=start>0;
                bool modified=resume;
                if (panel.applied.Count>0) cutter.Read(resume ? panel.cut : panel.original,
                    panel.toDeck, panel.thickness, panel.visible, resume);
                for(int i=start;i<panel.applied.Count;i++) modified |= cutter.Carve(panel.applied[i]);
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
                        paints[panel.paint.Length + 1] = finish.Paint("Ash");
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
            scars?.Close();
            foreach (var panel in panels)
            {
                if (panel.cut) Object.Destroy(panel.cut);
                if (!panel.imported) continue;
                if (panel.visible)
                {
                    panel.visible.sharedMesh=panel.imported;
                    panel.visible.GetComponent<Renderer>().sharedMaterials=panel.paint;
                }
                Object.Destroy(panel.original);
            }
        }
    }
}
