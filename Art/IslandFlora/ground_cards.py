import bpy as b, numpy as np
from pathlib import Path
from mathutils import Vector
root=Path(__file__).resolve().parent
b.ops.wm.read_factory_settings(use_empty=True)
sc=b.context.scene
sc.render.engine='CYCLES'
sc.cycles.samples=5
sc.cycles.use_denoising=True
sc.render.film_transparent=True
sc.world=b.data.worlds.new('Sky')
sc.world.color=(.65,.76,.91)
p=b.context.preferences.addons['cycles'].preferences
p.compute_device_type='OPTIX'
p.refresh_devices()
for d in p.devices:d.use=d.type=='OPTIX'
sc.cycles.device='GPU'
b.ops.object.light_add(type='SUN',rotation=(.55,-.7,-.55))
b.context.object.data.energy=3.5
b.ops.object.camera_add()
cam=b.context.object
sc.camera=cam
cam.data.type='ORTHO'
cam.rotation_euler=(1.5707963,0,0)
N=128
sc.render.resolution_x=sc.render.resolution_y=N
sc.render.resolution_percentage=100
atlas=np.zeros((5*N,6*N,4),'f')
names='BeachGrape SilverThicket WindwardBush CoralBloom TorchLeaf GoldenBell IndigoBerry EmeraldFan SwordFern ButtonFern CopperFern SilverFern NestFern ElephantEar SplitLeaf PrayerLeaf PaddleLeaf ArrowLeaf SaltMat LimeFan BlueDune StrawCurl SeaOats SandRunner CopperTips RibbonGrass TidalRush MistPlume Foxtail GaleGrass'.split()
for file in ['TropicalShrubs/TropicalShrubs','Understory/Understory','ShoreGrass/ShoreGrass']:
    with b.data.libraries.load(str(root.parent/(file+'.blend'))) as (src,dst):
        dst.objects=[name for name in src.objects if name.endswith('_LOD0') and name not in b.data.objects]
    for ob in dst.objects:
        sc.collection.objects.link(ob)
        ob.hide_render=True
sizes=[]
for i,name in enumerate(names):
    ob=b.data.objects[name+'_LOD0']
    ob.location=(0,0,0)
    ob.hide_render=False
    half=max(max(abs(v.co.x),abs(v.co.y)) for v in ob.data.vertices)
    size=max(2*half,ob.dimensions.z)*1.045
    sizes.append(round(size,4))
    cam.data.ortho_scale=size
    cam.location=(0,-32,size*.44)
    sc.render.filepath=str(root.parents[1]/'Builds'/'GroundSample.png')
    b.ops.render.render(write_still=True)
    im=b.data.images.load(sc.render.filepath)
    a=np.array(im.pixels[:],'f').reshape(N,N,4)
    atlas[i//6*N:(i//6+1)*N,i%6*N:(i%6+1)*N]=a
    ob.hide_render=True
im=b.data.images.new('GroundCards',6*N,5*N,alpha=True)
im.pixels.foreach_set(atlas.ravel())
im.filepath_raw=str(root.parents[1]/'Art/IslandFlora/GroundCards.png')
im.file_format='PNG'
im.save()
(root/'GroundSizes.txt').write_text(','.join(str(n)+'f' for n in sizes))
