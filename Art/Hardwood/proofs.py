import bpy as b
from pathlib import Path
from mathutils import Vector
from math import sin,cos,tau
root=Path(__file__).resolve().parent
b.ops.wm.open_mainfile(filepath=str(root/'Hardwood.blend'))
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
sc.render.resolution_x=1160
sc.render.resolution_y=760
sc.cycles.samples=24
cam.data.lens=45
def show(name,p,yaw=0):
    ob=b.data.objects[name+'_LOD0']
    ob.location=p
    ob.rotation_euler.z=yaw
    ob.hide_render=False
def shoot(name,pos,target):
    cam.location=pos
    cam.rotation_euler=(Vector(target)-cam.location).to_track_quat('-Z','Y').to_euler()
    sc.render.filepath=str(root/(name+'.png'))
    b.ops.render.render(write_still=True)
show('Cay',(0,0,-.025))
shoot('Trunk',(1.4,-2.9,1.15),(0,0,.89))
shoot('Crown',(1,-4.8,5.8),(0,0,7))
sc.render.resolution_x=420
sc.render.resolution_y=480
sc.cycles.samples=6
for k in range(8):
    shoot('Angle'+str(k),(19*cos(k*tau/8),19*sin(k*tau/8),3),(0,0,5.6))
with b.data.libraries.load(str(root.parent/'Understory'/'Understory.blend')) as (src,dst):
    dst.objects=[n for n in src.objects if n.endswith('LOD0')]
for ob in dst.objects:
    sc.collection.objects.link(ob)
    ob.hide_render=True
for j,name in enumerate(['SwordFern','NestFern','SplitLeaf','ElephantEar','CopperFern','ButtonFern','PrayerLeaf','SilverFern']):
    show(name,(2.1*cos(j*2.4),1.6*sin(j*2.4),-.01),j)
for j,(name,x,y) in enumerate([('Cove',-6,3),('Highwood',7,6),('Rainshade',1,10),('Squall',-9,13),('Gully',5,-1),('Headland',-12,2),('Lantern',-3,16),('Greenheart',13,12),('Saltbend',13,1)]):
    show(name,(x,y,-.025),j*2.4)
sc.cycles.samples=24
sc.render.resolution_x=1280
sc.render.resolution_y=800
cam.data.lens=31
shoot('Grove',(2,-15,1.65),(0,1,5.1))
shoot('Walk',(-1.6,-4.6,1.57),(.3,.6,2.65))
