import bpy as b
from pathlib import Path
from mathutils import Vector
from math import sin,cos,tau
root=Path(__file__).resolve().parent
b.ops.wm.open_mainfile(filepath=str(root/'TropicalShrubs.blend'))
sc=b.context.scene
sc.render.engine='CYCLES'
sc.cycles.samples=48
sc.cycles.use_denoising=True
sc.render.resolution_x=880
sc.render.resolution_y=700
sc.render.resolution_percentage=100
sc.view_settings.look='AgX - Medium High Contrast'
sc.world=b.data.worlds.new('Open shade')
sc.world.color=(.52,.68,.85)
p=b.context.preferences.addons['cycles'].preferences
p.compute_device_type='OPTIX'
p.refresh_devices()
for d in p.devices: d.use=d.type=='OPTIX'
sc.cycles.device='GPU'
plants=[o for o in sc.objects if o.name.endswith('LOD0')]
for o in plants:o.hide_render=True
b.ops.object.light_add(type='SUN',rotation=(.47,-.74,-.55))
sun=b.context.object.data
sun.energy=4.8
sun.color=(1,.89,.71)
sun.angle=.19
b.ops.mesh.primitive_plane_add(size=100)
floor=b.context.object
mat=b.data.materials.new('Fine sand')
mat.use_nodes=True
tex=mat.node_tree.nodes.new('ShaderNodeTexImage')
tex.image=b.data.images.load(str(root.parents[1]/'Assets/Windward/Resources/WindwardSand.png'))
mat.node_tree.links.new(tex.outputs[0],mat.node_tree.nodes.get('Principled BSDF').inputs[0])
for l in floor.data.uv_layers.active.data:l.uv*=46
floor.data.materials.append(mat)
b.ops.object.camera_add()
cam=b.context.object
sc.camera=cam
cam.data.type='ORTHO'
for ob in plants:
    if not ob.name.startswith('BeachGrape'):continue
    ob.hide_render=False
    ob.location=(0,0,-.007)
    a=-1.23
    target=Vector((0,0,ob.dimensions.z*.44))
    cam.location=target+Vector((cos(a),sin(a),.37))*4
    cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
    b.context.view_layer.update()
    coords=[cam.matrix_world.inverted()@ob.matrix_world@v.co for v in ob.data.vertices]
    x,y=[(min(v[i] for v in coords),max(v[i] for v in coords)) for i in (0,1)]
    cam.location+=cam.rotation_euler.to_matrix()@Vector((sum(x)*.5,sum(y)*.5,0))
    cam.data.ortho_scale=1.22*max(x[1]-x[0],(y[1]-y[0])*640/510)
    cam.data.ortho_scale=.59
    cam.location.z+=.15
    sc.render.filepath=str(root/'LeafDetail.png')
    b.ops.render.render(write_still=True)
    ob.hide_render=True
