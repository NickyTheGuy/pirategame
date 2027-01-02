import bpy as b, numpy as np, random
from math import *
from mathutils import Vector as V
from pathlib import Path
root=Path(__file__).resolve().parent
out=root.parents[1]/'Assets'/'CoastalPalm'
out.mkdir(exist_ok=True)
b.ops.wm.read_factory_settings(use_empty=True)
sc=b.context.scene
sc.render.engine='CYCLES'
sc.cycles.samples=10
sc.cycles.use_denoising=True
sc.view_settings.view_transform='AgX'
sc.view_settings.look='AgX - Medium High Contrast'
Z=V((0,0,1))
rng=np.random.default_rng(714)
N=2048
y,x=np.mgrid[:N,:N//2].astype('f')
def noise(w,h):
    g=rng.standard_normal((h,w)).astype('f')
    u,v=x*w/1024,y*h/N
    i,j=u.astype(int),v.astype(int)
    a,c=u-i,v-j
    return ((1-c)*((1-a)*g[j,i]+a*g[j,(i+1)%w])+c*((1-a)*g[(j+1)%h,i]+a*g[(j+1)%h,(i+1)%w])).astype('f')
grain=noise(620,135)+noise(246,40)*.65
patch=noise(9,16)+noise(35,62)*.6+noise(100,200)*.36
p=(y/128+.055*noise(6,14)+.014*noise(60,80)+.006*grain)%1
rim=np.exp(-((p-.18)/.065)**2)
groove=np.exp(-((p-.095)/.033)**2)
crack=np.maximum(0,grain-1.5)
value=14*patch+8*grain+noise(1000,2048)*8+26*rim-52*groove-24*crack+noise(12,360)*7
bark=np.array([129,112,91])+value[...,None]+np.clip(patch-.6,0,1)[...,None]*[10,16,18]
height=1.7*rim-1.5*groove+.21*grain+.13*patch-.4*crack+.14*noise(30,500)
# Lichen colonies and deep fibre fissures cross the growth scars.
lichen=np.clip((noise(17,26)+.55*noise(90,150)+.28*grain-1.28)*2,0,1)
fissure=np.clip((noise(450,29)+.28*grain-1.65)*2,0,1)
bark=bark*(1-.44*fissure[...,None])+lichen[...,None]*[26,36,31]
height+=.24*lichen-.82*fissure
leaf=np.zeros_like(bark)
h=np.zeros_like(height)
for i,color in enumerate([(143,173,48),(104,142,33),(76,116,32),(56,94,34),(90,110,37),(165,117,51),(146,144,55),(120,84,45)]):
    s=slice(128*i,128*i+128)
    u=(x[:,s]%128-64)/64
    t=y[:,s]/N
    vein=np.exp(-(u/.042)**2)
    ribs=np.cos(u*51+t*4)*.6+noise(800,8)[:,s]
    marks=np.clip((t-.91)*14+patch[:,s]*.34+np.abs(u)*.23-.55,0,1)
    v=5*ribs+38*vein+6*patch[:,s]+10*np.abs(u)-14*t+6*grain[:,s]
    freckles=np.clip((grain[:,s]+patch[:,s]*.52-2.25)*2,0,1)
    stress=np.clip((np.abs(u)-.82)*4+t**6+.19*patch[:,s],0,1)
    leaf[:,s]=(color+v[...,None]+marks[...,None]*[60,-26,-9]+stress[...,None]*[29,6,-4])*(1-.4*freckles[...,None])
    h[:,s]=vein+.044*ribs+.014*grain[:,s]+.035*patch[:,s]
# Separate atlas bands for green husks and coarse, split sheath fibres.
fibre=noise(845,15)+.55*noise(548,74)+.36*grain
for band in (6,7):
    s=slice(128*band,128*(band+1))
    f=fibre[:,s]
    t=y[:,s]/N
    u=x[:,s]/128
    if band==7:
        split=np.maximum(0,f-1.2)
        value=28*f+13*patch[:,s]-67*split+73*t
        leaf[:,s]=[102,66,35]+value[...,None]*[1,.94,.84]
        h[:,s]=.29*f-.75*split+.12*patch[:,s]
    else:
        ribs=np.cos(tau*3*u)
        spot=np.clip((grain[:,s]+patch[:,s]*.71-2.18)*2,0,1)
        value=6*f+10*patch[:,s]+10*ribs-39*t**6-51*(1-t)**9-44*spot
        leaf[:,s]=[161,179,46]+value[...,None]*[1,.88,.53]
        h[:,s]=.045*f+.24*ribs
dy,dx=np.gradient(np.hstack((height,h)))
normal=np.stack((-dx,-dy,np.ones_like(dx)),2)
normal/=np.linalg.norm(normal,axis=2,keepdims=True)
mat=b.data.materials.new('CoastalPalm')
mat.use_nodes=True
tree=mat.node_tree
bs=tree.nodes.get('Principled BSDF')
def tex(name,data,linear=True):
    im=b.data.images.new(name,N,N,alpha=False)
    if linear: im.colorspace_settings.name='Non-Color'
    rgba=np.ones((N,N,4),'f')
    rgba[:,:,:3]=np.clip(data,0,1)
    im.pixels.foreach_set(rgba.ravel())
    im.filepath_raw=str(out/(name+'.png'))
    im.file_format='PNG'
    im.save()
    node=tree.nodes.new('ShaderNodeTexImage')
    node.image=im
    node.location=(-850,300-len(tree.nodes)*230)
    return node.outputs[0]
link=tree.links.new
link(tex('PalmColor',np.hstack((bark,leaf))/255,False),bs.inputs['Base Color'])
nm=tree.nodes.new('ShaderNodeNormalMap')
nm.location=(-480,-500)
link(tex('PalmNormal',normal*.5+.5),nm.inputs[1])
link(nm.outputs[0],bs.inputs['Normal'])
link(tex('PalmRoughness',np.hstack((.81+.035*grain,.42+.065*patch+.024*grain))[...,None]),bs.inputs['Roughness'])
def radial(a): return V((cos(a),sin(a),0))
def master(z): return V((.20*z-.27*sin(z*pi/4),.19*sin(z*.8),z))
def lane(i,u): return .5+(i+.04+.92*u)/16
def grid(rows):
    start=len(verts)
    w=len(rows[0])
    for j,row in enumerate(rows):
        for k,(v,uv) in enumerate(row):
            n=len(verts)
            verts.append(v)
            coords.append(uv)
            if j and k: faces.append((n-w-1,n-w,n,n-1))
def tube(path,radii,count,col):
    rows=[]
    axis=(path[-1]-path[0]).normalized()
    e=axis.orthogonal().normalized()
    for j,P in enumerate(path):
        tangent=(path[min(j+1,len(path)-1)]-path[max(j-1,0)]).normalized()
        f=tangent.cross(e).normalized()
        e=f.cross(tangent)
        rows.append([(P+radii[j]*(e*cos(tau*k/count)+f*sin(tau*k/count)),(lane(col,k/count),.01+.98*j/(len(path)-1))) for k in range(count+1)])
    grid(rows)
def build(name,count,seed,crown,fruit=11):
    def center(z):
        u=z/8
        if name=='Dune': return V((.35*u,.18*sin(pi*u),4.4*u))
        if name=='Bow': return V((4.2*u+.8*sin(pi*u),.36*sin(pi*u),6.6*u))
        if name=='Spire': return V((.6*u-.63*sin(pi*u),.09*sin(tau*u),11.6*u))
        if name=='Sprout': return V((.65*u,.12*sin(pi*u),3.3*u))
        if name=='Lagoon': return V((1.75*u-.125*sin(pi*u),.34*sin(tau*u),5.6*u))
        if name=='Hook': return V((3.1*u+1.65*sin(pi*u),.42*sin(pi*u),7.2*u))
        if name=='Sway': return V((.8*u-1.1*sin(pi*u),.27*sin(tau*u),8.8*u))
        if name=='Reach': return V((4.6*u-.9*sin(pi*u),.48*u*u,10.2*u))
        if name=='Sentinel': return V((.2*u,.23*sin(tau*u),12.8*u))
        return master(z)
    global verts,coords,faces
    pair=[]
    b.ops.object.select_all(action='DESELECT')
    for lod in range(2):
        verts,coords,faces=[],[],[]
        motion=[]
        weather=random.Random(3817+seed)
        random.seed(seed)
        R=random.uniform
        rows=[]
        sides=12 if lod else 20
        for j in range(65):
            for a,lift in ([(0,0)] if lod or j==64 else [(0,0),(.1,-.004),(.19,.006)]):
                z=(j+a)/8
                r=.145+.175*exp(-z*3)+.045*exp((z-8)*2)+lift+.009*sin(z*3)
                row=[]
                for k in range(sides+1):
                    theta=tau*k/sides
                    P=center(z)+radial(theta)*r*(1+.035*sin(theta*5+z)+.023*cos(9*theta-z))
                    P.z+=min(z,.1)*.12*sin(3*theta+z*4)
                    row.append((P,(.001+.498*k/sides,z/2)))
                rows.append(row)
        grid(rows)
        faces.append(tuple(reversed(range(sides))))
        faces.append(tuple(range(len(verts)-sides-1,len(verts)-1)))
        motion.extend([(0,0,0,0)]*len(verts))
        for i in range(count):
            age=i/(count-1)
            ang=i*2.39996+R(-.19,.19)
            D=radial(ang)
            B=Z.cross(D)
            base=center(8-.59*age)
            length=crown*R(4.35,5.25)*(.66+.34*min(1,i/6))
            pitch=1.53-1.82*age+R(-.13,.13)
            bend=R(1.24,1.73)*(.36+.64*min(1,i/8))
            twist=R(-.55,.55)
            col=0 if age<.11 else 1 if age<.29 else random.choice([2,2,3,1]) if age<.80 else 4 if age<.95 else 5
            def spine(t):
                q=pitch-bend*t
                return base+length/bend*(D*(sin(pitch)-sin(q))+Z*(cos(q)-cos(pitch)))+B*(twist*t*t)
            steps=7 if lod else 14
            ts=[j/steps for j in range(steps+1)]
            tube([spine(t) for t in ts],[.007+.038*(1-t)**2+.048*exp(-t*17) for t in ts],3 if lod else 6,6 if col<5 else 7)
            phase=(ang/tau)%1
            motion.extend((j/steps,phase,0,0) for j in range(steps+1) for k in range(4 if lod else 7))
            for sign in [-1,1]:
                group=weather.uniform(0,tau)
                for j in range(54):
                    t=.145+.84*(j+R(-.41,.41))/54
                    t+=.0038*sin(j*1.21+group)
                    q=pitch-bend*t
                    F=D*cos(q)+Z*sin(q)
                    U=D*(-sin(q))+Z*cos(q)
                    A=spine(t)
                    size=(.29+.65*sin(pi*t)**.8)*(1-t**5)*R(.82,1.12)*min(1,length/4)
                    if R(0,1)<.045+age**6*.23: size*=R(.25,.69)
                    width=R(.027,.047)*min(1,size*3)
                    sweep=.23+.76*t**3+R(-.14,.16)
                    tilt=.54-.65*age+twist*sign*t+R(-.19,.19)
                    fall=R(.36,.83)+age*.38
                    c=col if R(0,1)<.85 else min(5,col+1)
                    # Adjacent blades weather in groups, with isolated broken tips and gaps.
                    wave=sin(group+j*.63)
                    size*=1+.105*wave+weather.uniform(-.075,.075)
                    tilt+=.16*wave
                    sweep+=.11*cos(group+j*.84)
                    roll=weather.uniform(-.72,.72)
                    curl=weather.uniform(-.23,.23)
                    if weather.random()<.017+.07*age**3: continue
                    if lod and j%2: continue
                    rows=[]
                    for u in ([0,.54,1] if lod else [0,.36,.72,1] if size<.815 else [0,.29,.58,.83,1]):
                        mid=A+size*(sign*B*(u*(1-.48*sweep)-.13*u**3)+F*sweep*u+U*tilt*u-Z*fall*u**2)
                        mid+=F*(size*curl*u*u)+U*(size*.045*sin(u*pi)*wave)
                        w=width*(1.63 if lod else 1)*(.07+.93*sin(pi*(.18+.82*u))**.58)
                        rows.append([(mid+(F*sign*k*cos(roll*u)+U*(.36*abs(k)+k*sin(roll*u)))*w,(lane(c,(k+1)/2),.01+.98*u)) for k in ([-1,1] if lod else [-1,0,1])])
                    grid(rows)
                    motion.extend((t,phase,u[0][1][1]*size,(j*.077+sign*.22+phase)%1) for u in rows for _ in u)
        # Cup-shaped old leaf bases spiral around the taper. Follow each
        # profile's actual centreline, including the recurved Hook.
        fibre_rng=random.Random(seed+1943)
        rand=fibre_rng.uniform
        scale=min(1.,crown+.16)
        for index in range(18):
            level=index/17
            angle=2.39996*index+seed*.21
            z0=6.39+1.02*level
            span=rand(.35,.53)*scale
            flare=rand(.10,.22)*scale*(.64+.44*level)
            arc=rand(.82,1.17)
            skew=rand(-.31,.31)
            def sheath(v,k):
                a=angle+arc*k*(1-.36*v)+skew*v
                # Rolled rim with rounded shoulders and a shallow scalloped edge.
                lip=v*v*(.013*sin(index+6*k)-.105*k*k+.027*k*cos(index*5))
                r=.125+.045*level+.067*sin(v*pi*.88)+flare*v*v-.038*k*k*v
                r+=.024*sin(pi*v**4)-.031*v**9+.009*cos(7*k+index)*v
                return center(z0+span*v)+radial(a)*r+Z*lip
            rows=[]
            for v in ([0,.63,1] if lod else [0,.24,.52,.70,.84,.93,1]):
                row=[]
                for j in range(5 if lod else 11):
                    k=2*j/(4 if lod else 10)-1
                    row.append((sheath(v,k),(lane(7,.5+.49*k),.02+.96*v)))
                rows.append(row)
            grid(rows)
            if lod: continue
            # Bundles separate along a shared peeling edge and curl under gravity.
            for fan in range(3):
                k0=rand(-.84,.84)
                direction=angle+k0*.68+skew
                D=radial(direction)
                B=Z.cross(D)
                pull=D*rand(.10,.23)+B*rand(-.19,.19)
                drop=rand(.17,.49) if fan else rand(.43,.81)
                for strand in range(3+int(3*level)):
                    k=k0+rand(-.13,.13)
                    root=sheath(.93,k)-D*.009
                    reach=pull+B*rand(-.078,.078)+D*rand(-.035,.051)
                    length=drop*rand(.57,1.19)
                    wide=rand(.003,.006) if strand else rand(.008,.014)
                    bend=rand(.023,.11)
                    twist=rand(-1.9,1.9)
                    rows=[]
                    for v in [0,.16,.37,.59,.8,1]:
                        mid=root+reach*(1.95*v-.95*v*v)+Z*(bend*sin(v*pi)-length*v*v)
                        mid+=B*.017*sin(v*7+twist)*v-D*.055*v**4
                        w=wide*(1-.945*v**1.65)
                        across=B*cos(twist*v)+D*sin(twist*v)
                        rows.append([(mid+across*w*j,(lane(7,.5+j*.14),.41+.57*v)) for j in [-1,1]])
                    shade=rand(2.1,2.94)
                    motion.extend([(0,0,0,0)]*(len(verts)-len(motion)))
                    grid(rows)
                    motion.extend([(0,0,0,-shade)]*12)
        # Bunches share a stout stalk, then branch to individual fruit.
        for group in range(ceil(fruit/4)):
            az=seed*.37+tau*group/ceil(fruit/4)
            D=radial(az)
            B=Z.cross(D)
            joint=center(7.55)+D*.36+Z*(.15+.11*sin(3*az))
            tube([center(7.64),center(7.65)+D*.21,joint],[.051,.043,.027],4 if lod else 7,6)
            if not lod:
                for j in range(7):
                    ray=radial(az+rand(-1.08,1.08))
                    tip=joint+ray*rand(.27,.57)+Z*rand(-.33,.17)
                    mid=joint.lerp(tip,.55)+Z*rand(.035,.16)
                    tube([joint,mid,tip],[.012,.007,.001],3,6 if j%3 else 7)
                    for side in [-1,1]:
                        end=mid+ray*.13+B*(side*.063)+Z*rand(-.08,.06)
                        tube([mid,end],[.006,.001],3,6)
            for slot in range(min(4,fruit-4*group)):
                nut=random.Random(seed*157+group*4+slot)
                d=radial(az+(-.34,.34,.025,.04)[slot]+nut.uniform(-.045,.045))
                P=center(7.55)+d*(.53,.54,.61,.34)[slot]
                P+=Z*((-.13,-.105,-.39,.065)[slot]+.11*sin(3*az)+nut.uniform(-.024,.024))
                axis=(Z-d*(.23,.42,.38,.64)[slot]+B*nut.uniform(-.31,.31)).normalized()
                ripe=nut.uniform(.05,.98)
                size=nut.uniform(.81,.98)+ripe*.1
                radius=.137*size
                height=size*nut.uniform(.158,.196)
                top=P+axis*height
                tube([joint,top.lerp(joint,.38)+Z*.058,top],[.024,.018,.012],4,6)
                tube([top+axis*.014,top-axis*.022,top-axis*.047],[.016,.058,.078],4 if lod else 7,7)
                m=4 if lod else 9
                e=axis.orthogonal().normalized()
                f=axis.cross(e)
                offset=nut.uniform(0,tau)
                taper=nut.uniform(.08,.22)
                curve=nut.uniform(-.024,.024)
                rows=[]
                for j in range(m+1):
                    t=j/m
                    r=.0004+radius*sin(pi*t)**.81*(1+taper*(1-2*t))
                    C=P-axis*(height*cos(pi*t))+e*(curve*sin(pi*t))
                    row=[]
                    for q in range(m+1):
                        a=tau*q/m+offset
                        rib=1+.048*cos(3*a+offset)+.024*sin(2*a+t)
                        point=C+r*rib*(e*cos(a)+f*sin(a)*.947)
                        row.append((point,(lane(6,q/m),.01+.98*t)))
                    rows.append(row)
                motion.extend([(0,0,0,0)]*(len(verts)-len(motion)))
                grid(rows)
                motion.extend([(0,0,0,-ripe)]*((m+1)**2))
        mesh=b.data.meshes.new('Palm')
        mesh.from_pydata(verts,[],faces)
        assert not mesh.validate()
        uv=mesh.uv_layers.new()
        for l in mesh.loops: uv.data[l.index].uv=coords[l.vertex_index]
        motion.extend([(0,0,0,0)]*(len(verts)-len(motion)))
        for offset,channel in [(0,'Frond'),(2,'Blade')]:
            wind=mesh.uv_layers.new(name=channel)
            for l in mesh.loops: wind.data[l.index].uv=motion[l.vertex_index][offset:offset+2]
        mesh.uv_layers.active_index=0
        mesh.materials.append(mat)
        mesh.polygons.foreach_set('use_smooth',[True]*len(faces))
        obj=b.data.objects.new(name+'_LOD'+str(lod),mesh)
        sc.collection.objects.link(obj)
        mesh.calc_loop_triangles()
        print(obj.name,len(mesh.loop_triangles),obj.dimensions[:])
        obj.select_set(True)
        pair.append(obj)
    b.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,object_types={'MESH'},add_leaf_bones=False,path_mode='STRIP')
    pair[1].hide_render=pair[1].hide_viewport=True
    return pair

import sys
if '--grove' in sys.argv:
    forms=[('Dune',31,301,.76,4),('Bow',23,620,.96,7),('Spire',19,921,1.04,5),
           ('Sprout',21,33,.62,0),('Lagoon',30,336,.88,20),('Hook',18,558,.89,2),
           ('Sway',26,476,1.02,14),('Reach',22,873,1.08,9),('Sentinel',24,512,.99,17)]
    for n,params in enumerate(forms):
        for ob in build(*params): ob.location.x=(n-4)*12
    b.ops.file.pack_all()
    b.context.preferences.filepaths.save_version=0
    b.ops.wm.save_as_mainfile(filepath=str(root/'Grove.blend'))
    sys.exit(0)

build('Palm',28,214,1)
center=master
b.ops.file.pack_all()
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str(root/'Palm.blend'))

world=b.data.worlds.new('Day')
sc.world=world
world.color=(.51,.69,.88)
b.ops.object.light_add(type='SUN',rotation=(.6,-.76,-.32))
sun=b.context.object.data
sun.energy=4
sun.angle=.12
sun.color=(1,.88,.69)
b.ops.mesh.primitive_plane_add(size=200)
sand=b.data.materials.new('Sand')
sand.diffuse_color=(.61,.49,.33,1)
b.context.object.data.materials.append(sand)
b.ops.object.camera_add()
cam=b.context.object
sc.camera=cam
sc.render.resolution_percentage=100
def shot(name,a,r,z,target,w,h,lens):
    cam.location=V((target[0],target[1],z))+radial(a)*r
    cam.rotation_euler=(V(target)-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.lens=lens
    sc.render.resolution_x=w
    sc.render.resolution_y=h
    sc.render.filepath=str(root/(name+'.png'))
    b.ops.render.render(write_still=True)
shot('Husks',-.84,1.48,6.30,center(7.17),1400,1050,33)
shot('Portrait',-1.29,18,3,(1.3,0,5.65),1100,1480,47)
shot('Crown',-1.91,5,6.1,(1.55,0,7.75),980,640,45)
shot('Bark',-1.4,1.2,1.7,center(1.75),560,700,58)
sc.cycles.samples=2
for i in range(8): shot('Angle'+str(i),i*pi/4,19,5,(1.3,0,5.65),240,320,48)
