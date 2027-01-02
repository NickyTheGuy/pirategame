import bpy as b
from pathlib import Path
from mathutils import Vector
from math import sin,cos,tau
root=Path(__file__).resolve().parent
b.ops.wm.open_mainfile(filepath=str(root/'TropicalShrubs.blend'))
sc=b.context.scene
sc.render.engine='CYCLES'
sc.cycles.samples=18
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
sc.render.resolution_x=1120
sc.render.resolution_y=720
sc.cycles.samples=36
cam.data.clip_start=.006
cam.data.lens=42
with b.data.libraries.load(str(root.parent/'GroundLitter'/'GroundLitter.blend')) as (src,dst):
    dst.objects=src.objects
for ob in dst.objects:
    sc.collection.objects.link(ob)
    ob.hide_render=True
def show(name,x,y,a=0):
    ob=b.data.objects[name]
    ob.location=(x,y,-.0008)
    ob.rotation_euler.z=a
    ob.hide_render=False
def shoot(label,pos,target):
    cam.location=pos
    cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
    sc.render.filepath=str(root/(label+'.png'))
    b.ops.render.render(write_still=True)
show('BeachGrape_LOD0',0,.75)
show('CoralBloom_LOD0',-.85,.48)
show('SilverThicket_LOD0',.83,.56)
show('GrapeFall',0,-.29,.55)
show('PalmTip',-.32,-.095,.55)
show('ForkedTwig',.08,-.075,-.34)
show('SplitHusk',.21,-.25,.23)
show('SeedSpill',-.18,-.38)
show('RustLeaves',.41,-.12)
show('BloomFall',-.41,-.4)
shoot('SandLevel',(.12,-.66,.125),(.042,-.24,.033))
shoot('Understory',(.05,-.58,.33),(-.08,.11,.084))
shoot('Canopy',(.16,-.16,.39),(.03,.28,.52))
