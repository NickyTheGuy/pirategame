# Export the approved BritishPatrol.blend for Unity. Run Blender 5.3 with -b <blend> -P <this file>.
from pathlib import Path
import bpy

out = Path(__file__).resolve().parents[1] / "Assets/Shipwright/Resources/Patrol"
out.mkdir(parents=True, exist_ok=True)
bpy.ops.object.select_all(action="DESELECT")
for obj in bpy.context.scene.objects:
    if obj.type in {"MESH", "EMPTY"}:
        obj.select_set(True)
for mat in bpy.data.materials:
    if not mat.node_tree:
        continue
    for node in list(mat.node_tree.nodes):
        if node.type == "TEX_IMAGE":
            if mat.name in {"Admiralty", "Ivory linen", "Signal red", "Fore stay", "Navy", "Indigo"}:
                (out / (mat.name + ".png")).write_bytes(node.image.packed_file.data)
            mat.node_tree.nodes.remove(node)
bpy.ops.export_scene.fbx(filepath=str(out / "BritishPatrol.fbx"), use_selection=True,
    axis_forward="-Z", axis_up="Y", apply_scale_options="FBX_SCALE_UNITS",
    use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False)
