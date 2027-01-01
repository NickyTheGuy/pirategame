"""Blender 5.3 -b -P Tools/ExportPistols.py -- path/to/Flintlocks"""
from pathlib import Path
import bpy, sys, bmesh, shutil
from mathutils import Vector as V, Quaternion, Matrix
from math import radians
src=Path(sys.argv[-1]).resolve()
art=Path(__file__).resolve().parents[1]/'Assets/Resources'
muskets='--muskets' in sys.argv
cutlasses='--cutlasses' in sys.argv
out=art/('Cutlasses' if cutlasses else 'Muskets' if muskets else 'Pistols')
source='Cutlasses.blend' if cutlasses else 'BritishMuskets.blend' if muskets else 'Flintlocks.blend'
icons=art.parents[1]/'Builds/ItemIconStudies'
for folder in (out,icons):folder.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.open_mainfile(filepath=str(src/source))
s=bpy.context.scene
s.render.resolution_x=s.render.resolution_y=512
s.render.resolution_percentage=100
s.render.film_transparent=True
s.cycles.samples=18
prefs=bpy.context.preferences.addons['cycles'].preferences
if any(d.type=='OPTIX' for d in prefs.get_devices_for_type('OPTIX')):
    prefs.compute_device_type='OPTIX'
    for d in prefs.devices:d.use=d.type=='OPTIX'
    s.cycles.device='GPU'
s.view_settings.look='AgX - High Contrast'
s.view_settings.exposure=.36

def icon(root,name):
    for c in s.collection.children:c.hide_render=c!=root.users_collection[0] and c.name!='Studio'
    cam=s.camera
    # Slight foreshortening keeps the lock and grip legible at 48 pixels.
    root.scale=(.74,1.08,1.10)
    bpy.context.view_layer.update()
    q=V((-.23,1,-.15)).to_track_quat('-Z','Y')@Quaternion((0,0,1),radians(-22))
    cam.rotation_euler=q.to_euler()
    pts=[q.inverted()@(ob.matrix_world@v.co) for ob in root.children for v in ob.data.vertices]
    lo,hi=[V([fn(p[i] for p in pts) for i in range(3)]) for fn in (min,max)]
    cam.location=q@((lo+hi)*.5+V((0,0,1.2)))
    cam.data.ortho_scale=max((hi-lo).xy)*1.07
    s.render.filepath=str(icons/(name+'.png'))
    bpy.ops.render.render(write_still=True)
    root.scale=(1,1,1)
    bpy.context.view_layer.update()

# glTF imports textured materials with white base colour. Use the source
# palette so the lightweight guns match their first-person counterparts.
palette={m.name:(tuple(m.diffuse_color[:3]),m.metallic) for m in bpy.data.materials}

if muskets or cutlasses:
    # Linen shirt and blue cuffs for the Jackal crew, common to all three arms.
    palette['Coat 0']=((.83,.65,.43),0)
    palette['Madder 0']=((.83,.65,.43),0)
    palette['Cuffs 0']=((.052,.091,.124),0)
    palette['Hands 0']=((.58,.266,.125),0)

def tint(mesh,tag):
    # RGB stores linear tint. Alpha selects metal, grain or plain material.
    data=mesh.color_attributes.new(name='Finish',type='FLOAT_COLOR',domain='CORNER')
    for i,mat in enumerate(mesh.materials):
        wood='walnut' in mat.name or 'hardwood' in mat.name
        if cutlasses:wood=mat.name in ('Ox horn','Honey staghorn','Dark horn')
        if wood and not tag.endswith('Far'):
            im=next(n.image for n in mat.node_tree.nodes if n.type=='TEX_IMAGE')
            (out/(tag+'.png')).write_bytes(im.packed_file.data)
        color,metal=palette[mat.name]
        rgba=(*((1,1,1) if wood else color),.5 if wood else 1 if metal>.5 else .04)
        if cutlasses and mat.name=='Hands 0':rgba=(*color,.125)
        for face in mesh.polygons:
            if face.material_index==i:
                for j in face.loop_indices:data.data[j].color=rgba
    mesh.materials.clear()
    mesh.color_attributes.active_color=data

def fit_grip(hand):
    # Close the spaces between the curled fingers for the foreshortened deck camera.
    skin=next(ob for ob in hand.children if 'Pistol grip' in ob.name)
    verts=skin.data.vertices
    assert len(verts)==246
    across=V((.59,0,.807)).normalized()
    for digit in range(3):
        for ring in range(7):
            loop=[verts[40+digit*28+ring*4+i] for i in range(4)]
            centre=sum((v.co for v in loop),V())/4
            for v in loop:
                v.co+=across*((v.co-centre).dot(across)*.18+(.009,.006,.005)[digit])
    skin.modifiers[0].levels=2
    skin.data.update()
    bpy.context.view_layer.update()

def occlusion(parts,neighbours):
    # Bake short-range contact shading into the tint, keeping the one draw material.
    from mathutils.bvhtree import BVHTree
    from math import sqrt,cos,sin
    coords,polys=[],[]
    for mesh in parts+neighbours:
        base=len(coords)
        coords.extend(v.co.copy() for v in mesh.vertices)
        polys.extend(tuple(base+i for i in f.vertices) for f in mesh.polygons)
    tree=BVHTree.FromPolygons(coords,polys)
    directions=[]
    for i in range(24):
        u=(i+.5)/24
        phi=i*2.399963
        directions.append(V((sqrt(u)*cos(phi),sqrt(u)*sin(phi),sqrt(1-u))))
    for mesh in parts:
        if not len(mesh.loops):continue
        colors=mesh.color_attributes['Finish'].data
        shade=[]
        for v in mesh.vertices:
            n=v.normal
            basis=n.to_track_quat('Z','Y')
            start=v.co+n*.00038
            weight=0
            for d in directions:
                distance=tree.ray_cast(start,basis@d,.029)[3]
                if distance is not None:weight+=1-distance/.029
            shade.append(1-.76*weight/len(directions))
        for loop in mesh.loops:
            c=colors[loop.index]
            r,g,b,a=c.color
            f=shade[loop.vertex_index]
            c.color=(r*f,g*f,b*f,a)

def gather(root,tag,neighbours=None):
    groups={}
    bpy.context.view_layer.update()
    deps=bpy.context.evaluated_depsgraph_get()
    for ob in list(root.children):
        name=ob.name.split(' | ')[-1].split('.')[0]
        label='Cock' if name in ('Cock','Jaws and flint') else 'Steel' if name=='Steel' else 'Body'
        mesh=bpy.data.meshes.new_from_object(ob.evaluated_get(deps),depsgraph=deps)
        mesh.transform(root.matrix_world.inverted()@ob.matrix_world)
        if muskets and tag=='Grip' and name.endswith('sleeve'):
            # Continue the linen past the camera crop during the full bayonet reach.
            # Keep the study's wrist, hands and cuffs, and the distant elbow anchors.
            support=name=='Support sleeve'
            wrist=V((.331,.058,-.030) if support else (-.073,-.058,-.024))
            axis=V((.75,-.14,1.09) if support else (.80,.66,.91)).normalized()
            for v in mesh.vertices:
                beyond=max(0,(wrist-v.co).dot(axis)-.146)
                v.co-=axis*(beyond*2.35)
            mesh.update()
        if cutlasses and tag.startswith('Grip'):
            # Feed the existing wrist shader with a soft transition from palm to cuff.
            wrist,axis=WRIST,ARM
            cloth=name.endswith('sleeve')
            if cloth and tag=='Grip':
                for v in mesh.vertices:
                    v.co+=axis*(max(0,(v.co-wrist).dot(axis)-.146)*3.0)
                mesh.update()
            weights=mesh.uv_layers.new(name='Wrist')
            for loop in mesh.loops:
                p=mesh.vertices[loop.vertex_index].co
                delta=p-wrist
                w=1 if cloth else min(1,max(0,(delta.dot(axis)+.032)/.035))
                # Ease off the pommel end first. Keep the index and thumb
                # seated when the other fingertips relax between strikes.
                pressure=0 if cloth else min(1,max(0,(.013-p.x)/.045))*min(1,max(0,(p.y+.018)/.042))
                weights.data[loop.index].uv=(pressure,w)
        tint(mesh,tag)
        if name in ('Chased sideplate','Lock engraving'):
            # Move gold inlays with the lock parts.
            for key in ('Cock','Steel','Body'):
                bm=bmesh.new()
                bm.from_mesh(mesh)
                def zone(p):
                    if muskets:
                        if p.y<-.034 and p.z>.019:return 'Cock'
                        if p.y<-.030 and p.z>.035 and p.x>.12:return 'Steel'
                        return 'Body'
                    if p.y<-.034 and p.z>.061:return 'Cock'
                    if p.y<-.030 and p.z>.079 and p.x>.12:return 'Steel'
                    return 'Body'
                bmesh.ops.delete(bm,geom=[v for v in bm.verts if zone(v.co)!=key],context='VERTS')
                piece=bpy.data.meshes.new(key+' trim')
                bm.to_mesh(piece)
                bm.free()
                groups.setdefault(key,[]).append(piece)
        else:groups.setdefault(label,[]).append(mesh)
    if not tag.endswith('Far'):
        parts=[mesh for meshes in groups.values() for mesh in meshes]
        occlusion(parts,neighbours or [])
    pivots={'Cock':(.071,-.030,.056),'Steel':(.134,-.025,.071),'Body':(0,0,0)}
    if muskets:
        for label in ('Cock','Steel'):
            pivots[label]=V(pivots[label])-V((0,0,.041))
    result=[]
    for label,meshes in groups.items():
        bpy.ops.object.select_all(action='DESELECT')
        for mesh in meshes:
            part=bpy.data.objects.new('Piece',mesh)
            s.collection.objects.link(part)
            part.select_set(True)
        bpy.context.view_layer.objects.active=part
        if len(meshes)>1:bpy.ops.object.join()
        part.name=label
        part.location=pivots[label]
        part.data.transform(Matrix.Translation(-part.location))
        result.append(part)
    bpy.ops.object.select_all(action='DESELECT')
    for ob in result:ob.select_set(True)
    for name,position in [('Forward',(1,0,0)),('Up',(0,0,1))]:
        ob=bpy.data.objects.new(name,None)
        s.collection.objects.link(ob)
        ob.location=position
        ob.select_set(True)
    path=out/(tag+'.fbx')
    bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,axis_forward='-Z',axis_up='Y',
        apply_scale_options='FBX_SCALE_UNITS',colors_type='LINEAR',bake_anim=False,path_mode='STRIP')
    data=path.read_bytes()
    native=bpy.data.filepath.encode()
    if native:data=data.replace(native,source.encode().ljust(len(native)))
    assert b'\\Users\\' not in data and b'/Users/' not in data
    path.write_bytes(data)
    for ob in list(bpy.context.selected_objects):bpy.data.objects.remove(ob,do_unlink=True)
    print('EXPORTED',tag,len(data))

names=[] if '--grip-only' in sys.argv else ['Issue','Purchase','Presentation']
hand=bpy.data.objects['Pose 1 | Grip']
hand.users_collection[0].hide_viewport=False
if cutlasses:
    sys.path.insert(0,str(Path(__file__).resolve().parent))
    sys.dont_write_bytecode=True
    from CutlassGrip import ARM, WRIST, fit_cutlass
    fit_cutlass(hand)
elif not muskets:fit_grip(hand)
def nearby(root):
    deps=bpy.context.evaluated_depsgraph_get()
    nearby=[]
    for ob in root.children:
        mesh=bpy.data.meshes.new_from_object(ob.evaluated_get(deps),depsgraph=deps)
        mesh.transform(root.matrix_world.inverted()@ob.matrix_world)
        nearby.append(mesh)
    return nearby
if '--far-only' not in sys.argv:
    grip=nearby(hand) if names else []
    for tag in names:
        root=bpy.data.objects[tag+' | Grip']
        if cutlasses:shutil.copyfile(src/'Icons'/(tag+'.png'),icons/('Cutlass'+tag+'.png'))
        elif muskets:shutil.copyfile(src/'Icons'/(tag+'.png'),icons/('Musket'+tag+'.png'))
        elif '--meshes' not in sys.argv:icon(root,tag)
        gather(root,tag,grip)
    gather(hand,'Grip',nearby(bpy.data.objects['Issue | Grip']))
    if muskets or cutlasses:
        for child in hand.children:
            if child.modifiers:child.modifiers[0].levels=1
        gather(hand,'GripFar')

for tag in names:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s=bpy.context.scene
    bpy.ops.import_scene.gltf(filepath=str(src/'Models'/(tag+'-Light.glb')))
    gather(bpy.data.objects[tag+' | Grip'],tag+'Far')
