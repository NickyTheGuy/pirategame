"""Offline inspection of the San Telmo grass layout, separate from Unity."""
import bpy as b, numpy as np, gzip, sys
from pathlib import Path
from math import *
from mathutils import Vector
root=Path(__file__).resolve().parent
assets=root.parents[1]/'Assets'
res=assets/'Windward/Resources'
b.ops.wm.open_mainfile(filepath=str(root/'ShoreGrass.blend'))
sc=b.context.scene
p=b.context.preferences.addons['cycles'].preferences
p.compute_device_type='OPTIX'
p.refresh_devices()
for dev in p.devices: dev.use=dev.type=='OPTIX'
sc.render.engine='CYCLES'
sc.cycles.device='GPU'
sc.cycles.samples=3
sc.cycles.max_bounces=1
sc.cycles.use_denoising=True
sc.cycles.denoiser='OPTIX'
sc.render.use_persistent_data=True
sc.render.resolution_x=1280
sc.render.resolution_y=720
sc.render.resolution_percentage=100
sc.render.fps=24
sc.view_settings.view_transform='AgX'
sc.view_settings.look='AgX - Medium High Contrast'
sc.world=b.data.worlds.new('Day')
sc.world.color=(.53,.74,.92)
sc.world.use_nodes=True
env=sc.world.node_tree
bg=env.nodes.get('Background')
bg.inputs[0].default_value=(.54,.77,1,1)
bg.inputs[1].default_value=.78
b.ops.object.light_add(type='SUN',rotation=(.49,-.63,-.32))
sun=b.context.object.data
sun.energy=4.1
sun.angle=.08
sun.color=(1,.89,.73)
dem=np.frombuffer(gzip.decompress((res/'WindwardBottom.bytes').read_bytes()),'<i2').reshape(2001,3001)[::-1]*.1
def ground(x,y,h=0):
    u,v=x/16,y/16
    i,j=floor(u),floor(v)
    u-=i;v-=j
    x0,y0=842+i,1216+j
    z=dem[y0,x0]*(1-max(u,v))+dem[y0+1,x0+1]*min(u,v)+abs(u-v)*(dem[y0,x0+1] if u>v else dem[y0+1,x0])
    return np.array([x,y,z+h])
def obj(name,verts,faces,uv,mats,indices=None):
    mesh=b.data.meshes.new(name)
    mesh.from_pydata(verts,[],faces)
    layer=mesh.uv_layers.new()
    loops=np.empty(len(mesh.loops),'i')
    mesh.loops.foreach_get('vertex_index',loops)
    layer.data.foreach_set('uv',np.array(uv,dtype='f')[loops].ravel())
    for m in mats: mesh.materials.append(m)
    if indices is not None: mesh.polygons.foreach_set('material_index',np.array(indices,'i'))
    o=b.data.objects.new(name,mesh)
    sc.collection.objects.link(o)
    return o
# Classic seeded System.Random stream for parity with the preview scatter.
class Stream:
    def __init__(self,seed):
        t=[0]*56;m=2147483647
        a=161803398-seed;t[55]=a;c=1
        for i in range(1,55):
            k=21*i%55;t[k]=c;c=(a-c)%m;a=t[k]
        for _ in range(4):
            for i in range(1,56): t[i]=(t[i]-t[1+(i+30)%55])%m
        self.t=t;self.i=0
    def __call__(self,l=0,h=1):
        self.i=self.i%55+1
        t=self.t;i=self.i
        t[i]=(t[i]-t[1+(i+20)%55])%2147483647
        return l+(h-l)*t[i]/2147483647
R=Stream(381)
sources=[]
for name in ['SaltMat','LimeFan','BlueDune','StrawCurl','SeaOats']:
    o=b.data.objects[name+'_LOD0']
    me=o.data
    verts=np.array([v.co[:] for v in me.vertices])
    uv=np.zeros((len(verts),2))
    for l in me.loops: uv[l.vertex_index]=me.uv_layers.active.data[l.index].uv
    sources.append((verts,uv,np.array([p.vertices[:] for p in me.polygons]),me.materials[0]))
    o.hide_render=True
    R();R()
vs=[];fs=[];uvs=[];ids=[];nvert=0;delays=[];phases=[];heights=[]
mask=np.zeros((768,768,4),'f')
mask[:,:,3]=1
def plant(n,x,y,size):
    global nvert
    sx,sz,sy=R(.73,1.18),R(.69,1.17),R(.78,1.21)
    scales=np.array([sx,sy,sz])*size
    dry=.91 if n==3 else min(1,max(0,.24+.24*sin(x*.67+y)+R(0,.19)))
    r=32*size*R(.36,.63)
    a=R(0,tau)
    cx,cy=int((x+12)*32),int((y+10)*32)
    k=ceil(r)
    yy,xx=np.mgrid[-k:k+1,-k:k+1]
    w=np.maximum(0,1-np.hypot(xx,yy)/r)
    region=mask[cy-k:cy+k+1,cx-k:cx+k+1]
    region[:,:,0]=np.minimum(1,region[:,:,0]+w*.94)
    region[:,:,1]+=w*(dry-region[:,:,1])
    if y>7.5 or (abs(x)>7 and y>2): return
    v,uv,f,_=sources[n]
    local=v*scales@np.array([[cos(a),sin(a),0],[-sin(a),cos(a),0],[0,0,1]])
    vs.append(local+ground(x,y,-(.013 if n==0 else .017)*size))
    fs.append(f+nvert);nvert+=len(v)
    uvs.append(uv);ids.extend([n]*len(f))
    delays.append(np.full(len(v),.14*y-.08*x));phases.append(local[:,0]*9+local[:,1]*13);heights.append(local[:,2])
for j in range(84):
    x,y=R(-10,10),R(-4.8,8)
    if abs(y-3.7)<.8 and abs(x)<5: continue
    radius=R(.46,1.75);count=round(R(7,21)*radius)
    dominant=(0 if j%2==0 else 3) if y<0 else int(R()*5)
    for k in range(count):
        a,r=R(0,tau),R(.06,1.12)
        px,py=x+cos(a)*r*radius,y+sin(a)*r*radius*.69
        if abs(py-3.7)<.74 and abs(px)<5: continue
        n=0 if r>.81 else dominant if R()<.68 else int(R()*5)
        plant(n,px,py,R(.65,1.27)*(1.13-.46*r))
for k in range(98):
    x,y=R(-4.6,4.6),R(1.55,2.92)
    band=.5+.5*sin(x*2.6+y*1.2)
    if band<.22 and R()<.78: continue
    n=0 if y>2.56 else 4 if k%13==0 else int(R()*4)
    plant(n,x,y,R(.57,1.15)*(.63+.55*band))
print('Clumps',len(vs),nvert,flush=True)

# Keep the distant backdrop in the static acceleration structure.
moving=np.concatenate([np.full(len(v),abs(v[0,0])<4.5 and 1.0<v[0,1]<3.3) for v in vs])
vertices=np.concatenate(vs)
allfaces=np.concatenate(fs)
uvall=np.concatenate(uvs)
def part(moving):
    keep=moving[allfaces[:,0]]
    return obj("Blades",vertices[moving],(np.cumsum(moving)-1)[allfaces[keep]],uvall[moving],[s[3] for s in sources],np.array(ids)[keep])
part(~moving)
grass=part(moving)
base=vertices[moving].astype('f')

delay,phase,h=[np.concatenate(arr)[moving].astype('f') for arr in [delays,phases,heights]]
del vs,fs,uvs,ids
def material(name):
    m=b.data.materials.new(name);m.use_nodes=True
    return m,m.node_tree.nodes,m.node_tree.links.new,m.node_tree.nodes.get('Principled BSDF')
m,n,link,bs=material('Beach')
def texture(image,scale):
    tex=n.new('ShaderNodeTexImage')
    tex.image=image
    if scale!=1:
        mul=n.new('ShaderNodeVectorMath');mul.operation='SCALE';mul.inputs[3].default_value=scale
        link(n.new('ShaderNodeTexCoord').outputs['UV'],mul.inputs[0]);link(mul.outputs[0],tex.inputs[0])
    return tex.outputs[0]
im=b.data.images.new('Cover',768,768,float_buffer=True)
im.colorspace_settings.name='Non-Color'
im.pixels.foreach_set(mask.ravel());im.update()
control=n.new('ShaderNodeSeparateXYZ'); link(texture(im,1),control.inputs[0])
def mix(f,a,b):
    blend=n.new('ShaderNodeMixRGB')
    for j,pin in enumerate([f,a,b]):link(pin,blend.inputs[j])
    return blend.outputs[0]
sand=texture(b.data.images.load(str(res/'WindwardSand.png')),7)
dry=texture(b.data.images.load(str(assets/'ShoreGrass/Thatch.png')),21)
green=texture(b.data.images.load(str(assets/'ShoreGrass/Understory.png')),30)
link(mix(control.outputs[0],sand,mix(control.outputs[1],green,dry)),bs.inputs[0])
bump=n.new('ShaderNodeBump');bump.inputs['Distance'].default_value=.018;bump.inputs['Strength'].default_value=.4
link(sand,bump.inputs['Height']);link(bump.outputs[0],bs.inputs['Normal'])
verts=[ground(x,y) for y in range(-80,81,16) for x in range(-80,81,16)]
faces=[f for j in range(10) for i in range(10) for k in [j*11+i] for f in [(k,k+1,k+12),(k,k+12,k+11)]]
obj('San Telmo',verts,faces,[((x+12)/24,(y+10)/24) for x,y,z in verts],[m])
b.ops.mesh.primitive_plane_add(size=800)
water=b.context.object
m,n,link,bs=material('Lagoon')
bs.inputs[0].default_value=(.012,.36,.39,1)
bs.inputs['Roughness'].default_value=.29
water.data.materials.append(m)
for name,x,y,yaw,size in [('Palm',1,3,184,1),('Dune',4,9,53,.87),('Lagoon',-4,-6,309,1.04),('Sentinel',-9,-3,104,.92),('Hook',14,1,296,1),('Bow',-14,-10,235,1.07)]:
    b.ops.import_scene.fbx(filepath=str(assets/'CoastalPalm'/(name+'.fbx')))
    for tree in b.context.selected_objects:
        tree.hide_render='LOD1' in tree.name
        tree.location=ground(x,y,-.065)
        tree.rotation_euler.z=radians(yaw)
        tree.scale*=size
        mat=tree.data.materials[0]
        if mat.use_nodes:
            node=mat.node_tree.nodes.get('Principled BSDF')
            if node and not node.inputs[0].is_linked:
                tex=mat.node_tree.nodes.new('ShaderNodeTexImage')
                tex.image=b.data.images.load(str(assets/'CoastalPalm/PalmColor.png'),check_existing=True)
                mat.node_tree.links.new(tex.outputs[0],node.inputs[0])
b.ops.object.camera_add()
sc.camera=cam=b.context.object
def animate(scene,*args):
    shot,k=divmod(scene.frame_current-1,96)
    u=k/95
    if shot==0:
        x=-2.8+3.48*u;pos=ground(x,3.57,.29);aim=ground(x+.35,2.31,.20)
    elif shot==1:
        x=3.1-6.45*u;pos=ground(x,3.8,1.7);aim=ground(x-1.3,.46,.38)
    else:
        x=-3.9+6.1*u;pos=ground(x,6.7,1.7);aim=ground(x+1.5,.2,1.1)
    cam.location=pos
    cam.rotation_euler=Vector(aim-pos).to_track_quat('-Z','Y').to_euler()
    cam.data.lens=18/(tan(radians(22.5 if shot==0 else 29))*16/9)
    t=delay+scene.frame_current/24
    gust=.63+.24*np.sin(t*1.53)+.13*np.sin(t*2.74+.8)
    lean=np.minimum(1,h*3)*gust*(.17+.095*np.sin(4.1*t+phase-h*3))
    changed=base.copy()
    changed[:,0]-=.752*lean*h;changed[:,1]-=.659*lean*h;changed[:,2]-=.38*lean**2*h
    grass.data.vertices.foreach_set('co',changed.ravel());grass.data.update()
b.app.handlers.frame_change_pre.append(animate)
if '--film' in sys.argv:
    sc.frame_start=1;sc.frame_end=288
    sc.render.image_settings.file_format='FFMPEG'
    sc.render.ffmpeg.format='MPEG4';sc.render.ffmpeg.codec='H264'
    sc.render.ffmpeg.constant_rate_factor='HIGH'
    sc.render.filepath=str(root/'ShorePreview.mp4')
    b.ops.render.render(animation=True)
else:
    for i in [1,48,97,142,194,274]:
        sc.frame_set(i);sc.render.filepath=str(root/('Preview%d.png'%i))
        b.ops.render.render(write_still=True)
