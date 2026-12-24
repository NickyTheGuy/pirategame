"""Blender 5.3 -b -P Tools/ExportFleet.py -- path/to/BritishBrigs"""
from pathlib import Path
import bpy, sys, uuid
from mathutils import Vector
src = Path(sys.argv[-1]).resolve()
out = Path(__file__).resolve().parents[1] / 'Assets/Shipwright/Resources/Patrol'
for tag in ('Patrol', 'Heavy', 'Brigantine'):
    bpy.ops.wm.open_mainfile(filepath=str(src / (tag+'.blend')))
    scene=bpy.context.scene
    scene.frame_set(1)
    bpy.ops.object.select_all(action='DESELECT')
    deps=bpy.context.evaluated_depsgraph_get()
    for mat in bpy.data.materials:
        if not mat.node_tree: continue
        for node in list(mat.node_tree.nodes):
            if node.type != "TEX_IMAGE": continue
            if mat.name in {'Unmarked flax','Unmarked flax - topsail','Midnight','Ivory oak','Walnut','Oxide'}:
                (out / (mat.name+'.png')).write_bytes(node.image.packed_file.data)
            mat.node_tree.nodes.remove(node)
    for name,point in [('BowCheck',(0,10,0)),('BeamCheck',(1,0,0))]:
        marker=bpy.data.objects.new(name,None)
        scene.collection.objects.link(marker)
        marker.location=point
        marker.select_set(True)
    for ob in list(scene.objects):
        if ob.type!='MESH' or ob.name.startswith('Watch |'):continue
        if ob.data.users>1: ob.data=ob.data.copy()
        if ob.name.startswith('Spritsail | crossed yard'):
            # Separate the bundled sail from its spar and gaskets for shot queries.
            import bmesh
            bm=bmesh.new()
            bm.from_mesh(ob.data)
            cloth=[face for face in bm.faces if ob.data.materials[face.material_index].name=='Linen']
            verts=sorted({v for face in cloth for v in face.verts}, key=lambda v:v.index)
            assert len(verts)==970
            mesh=bpy.data.meshes.new('Bundled spritsail')
            mesh.from_pydata([verts[i*10+(j%10)].co.copy() for j in range(11) for i in range(97)],[],
                [(a,a+1,a+98,a+97) for j in range(10) for i in range(96) for a in [j*97+i]])
            mesh.materials.append(ob.data.materials[cloth[0].material_index])
            uv=mesh.uv_layers.new()
            for loop in mesh.loops:
                uv.data[loop.index].uv=((loop.vertex_index%97)/96,(loop.vertex_index//97)/10)
            bundle=bpy.data.objects.new('Canvas | Spritsail',mesh)
            scene.collection.objects.link(bundle)
            bundle.matrix_world=ob.matrix_world
            bundle.select_set(True)
            bmesh.ops.delete(bm,geom=verts,context='VERTS')
            bm.to_mesh(ob.data)
            bm.free()
        if ob.data.shape_keys:
            ob.data=bpy.data.meshes.new_from_object(ob.evaluated_get(deps),depsgraph=deps)
            ob.modifiers.clear()
        if ob.name.startswith(('Starboard ','Port ')) and ob.name.endswith('barrel pitch'):
            print(tag,ob.name,list(round(v,4) for v in ob.location))
        if ob.name.startswith(('Canvas','Pennant','Ensign','Main |','Fore |','Jib |','Spritsail','Hammock')):print(tag,ob.name)
        if ob.users_collection[0].name[:2] in ['08','09','10']:ob.name='Interior '+ob.name
        ob.select_set(True)
    path=out/(tag+'.fbx')
    bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,axis_forward='-Z',axis_up='Y',
        apply_scale_options='FBX_SCALE_UNITS',use_mesh_modifiers=True,add_leaf_bones=False,bake_anim=False)
    # Blender records the absolute source path in Original|ApplicationNativeFile.
    # Keep the binary field length (and all FBX offsets) unchanged.
    data=path.read_bytes()
    native=str(src/(tag+'.blend')).encode('utf-8')
    if native in data:
        path.write_bytes(data.replace(native,(tag+'.blend').encode().ljust(len(native))))
    meta=path.with_suffix('.fbx.meta')
    if not meta.exists():
        template=(out/'BritishPatrol.fbx.meta').read_text()
        meta.write_text(template.replace(template.split('guid: ')[1][:32],uuid.uuid4().hex),newline='\n')
    print('EXPORTED',tag,path.stat().st_size,flush=True)
