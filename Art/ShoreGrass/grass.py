import bpy as b, numpy as np, random
from math import *
from mathutils import Vector as V
from pathlib import Path
root=Path(__file__).resolve().parent
out=root.parents[1]/'Assets'/'ShoreGrass'
tiles=root/'Ground'
tiles.mkdir(exist_ok=True)
b.ops.wm.read_factory_settings(use_empty=True)
styles=[
 ('SaltMat',.19,.21,.011,114,(65,99,41),(146,163,68),.10,1.05),
 ('LimeFan',.36,.082,.018,83,(50,94,30),(164,190,55),.12,.68),
 ('BlueDune',.59,.105,.022,76,(49,88,65),(144,172,130),.19,.58),
 ('StrawCurl',.51,.125,.009,121,(121,95,49),(228,202,145),.69,1.42),
 ('SeaOats',.58,.112,.013,91,(96,109,43),(198,177,79),.28,.74),
 ('SandRunner',.21,.25,.012,92,(68,102,48),(189,204,98),.18,1.2),
 ('CopperTips',.39,.085,.011,124,(64,81,34),(191,81,35),.11,.66),
 ('RibbonGrass',.63,.07,.033,64,(27,76,44),(104,164,80),.09,1.22),
 ('TidalRush',.72,.155,.009,90,(35,71,54),(106,128,58),.18,.18),
 ('MistPlume',.45,.115,.008,86,(64,83,48),(157,151,84),.24,.91),
 ('Foxtail',.38,.091,.014,71,(81,107,29),(189,184,71),.2,.74),
 ('GaleGrass',.51,.18,.013,103,(88,110,91),(201,202,162),.34,.95)]
def bitmap(folder,name,data,linear=False):
    h,w=data.shape[:2]
    im=b.data.images.new(name,w,h,alpha=False)
    if linear: im.colorspace_settings.name='Non-Color'
    pixels=np.ones((h,w,4),'f')
    pixels[:,:,:3]=np.clip(data,0,1)
    im.pixels.foreach_set(pixels.ravel())
    im.filepath_raw=str(folder/(name+'.png'))
    im.file_format='PNG'
    im.save()
    return im
def maps(folder,name,rgb,h,rough):
    dx=(np.roll(h,1,1)-np.roll(h,-1,1))*.5
    dy=(np.roll(h,1,0)-np.roll(h,-1,0))*.5
    n=np.stack((dx,dy,np.ones_like(h)),2)
    n/=np.linalg.norm(n,axis=2,keepdims=True)
    return (bitmap(folder,name+'Color',rgb/255),bitmap(folder,name+'Normal',n*.5+.5,True),
            bitmap(folder,name+'Roughness',rough[...,None],True))
def palette(lane):
    if lane==7 and name=='MistPlume': return np.array([140,67,66]),np.array([252,181,176])
    if lane==7 and name=='TidalRush': return np.array([85,42,20]),np.array([152,94,39])
    if lane==7: return np.array([135,91,33]),np.array([247,205,102])
    if lane==6: return np.array([93,63,35]),np.array([214,179,109])
    return np.array(base)*(1+(lane-2)*.072),np.array(tip)*(1+(lane-2)*.046)
def atlas():
    y,x=np.mgrid[:1024,:512]
    t=y/1024
    u=(x%64-32)/32
    vein=np.exp(-(u/.068)**2)
    ribs=np.cos(48*u+t*5)*.5+ng.normal(size=(1,512))*.6
    grain=ng.normal(size=t.shape)
    v=vein*27+6*ribs+4*grain+np.abs(u)**5*18
    rgb=np.empty((1024,512,3))
    for j in range(8):
        sl=slice(64*j,64*j+64)
        c,d=palette(j)
        k=t[:,sl]
        brown=np.clip((k-.82+.105*np.sin(3*u[:,sl]+j)+.02*grain[:,sl])*6,0,1)
        rgb[:,sl]=(c+(d-c)*k[...,None]**.72)*(.64+.36*np.minimum(1,k[...,None]*3))+v[:,sl,None]+brown[...,None]*[38,-4,12]
    return maps(out,name,rgb,vein*1.15+ribs*.126+grain*.043,.58+.13*dry+.026*grain-.1*vein)
def ground():
    # Scatter curved blades on a torus with per-blade falloff and a raised keel.
    N=1024
    h=ng.normal(0,.13,(N,N))
    rgb=h[...,None]*42+np.array(base)*.53
    runs=[6600,4300,3750,6200,4850,6100,5350,3300,4900,6750,4800,5050][idx]
    for j in range(runs):
        x,y=R(0,N),R(0,N)
        a=R(0,tau) if idx==0 else R(-1.18,1.18)+.85*sin(x*tau/N*2)+.4*cos(y*tau/N*3)+idx
        if idx==11: a=.36+.28*sin(x*tau/N*2)+R(-.29,.29)
        length=R(.37,1.3)*[72,141,183,167,152,90,118,179,173,135,126,159][idx]
        half=R(.53,1.32)*[4.5,6,7,3.2,4,4.3,4.8,9,3.7,3.6,5,4.5][idx]
        bend=R(-.53,.53)*curl
        t,w=samples
        width=half*(1-.96*t**2)
        sx=t*length
        sy=length*bend*t*t+width*w
        px=np.rint(x+cos(a)*sx-sin(a)*sy).astype(int)%N
        py=np.rint(y+sin(a)*sx+cos(a)*sy).astype(int)%N
        c,d=palette(6 if R(0,1)<dry else random.randrange(6))
        value=(.48+.52*j/runs)*R(.78,1.16)
        tint=c+(d-c)*t[:,None]
        rgb[py,px]=(tint+(11-20*abs(w)+14*np.exp(-100*w*w))[:,None])*value
        h[py,px]=j/runs*1.45+.65*(1-abs(w))+.21*np.exp(-100*w*w)
    noise=ng.normal(0,1,h.shape)
    maps(tiles,name,rgb+noise[...,None]*5,h+noise*.057,.78+.032*noise-.065*h)
def material(images):
    mat=b.data.materials.new(name)
    mat.use_nodes=True
    nodes=mat.node_tree.nodes
    link=mat.node_tree.links.new
    shader=nodes.get('Principled BSDF')
    for j,img in enumerate(images):
        tex=nodes.new('ShaderNodeTexImage')
        tex.image=img
        tex.location=(-820,280-320*j)
        pin=tex.outputs[0]
        if j==1:
            normal=nodes.new('ShaderNodeNormalMap')
            normal.location=(-480,-100)
            link(pin,normal.inputs[1])
            pin=normal.outputs[0]
        link(pin,shader.inputs[['Base Color','Normal','Roughness'][j]])
    return mat
def strip(points,widths,side,lane,fold=False,turn=0):
    cols=[-1,0,1] if fold else [-1,1]
    for j,(P,r) in enumerate(zip(points,widths)):
        t=j/(len(points)-1)
        for k,sign in enumerate(cols):
            n=len(verts)
            across=side*cos(t*turn)+Z.cross(side)*sin(t*turn)
            verts.append(P+across*r*sign+Z*(r*.36*abs(sign) if fold else 0))
            coords.append(((lane+.5+.45*sign)/8,.01+.98*t))
            m=len(cols)
            if j and k: faces.append((n-m-1,n-m,n,n-1))
def model(lod):
    global verts,coords,faces
    verts,coords,faces=[],[],[]
    random.seed(1240+idx)
    detail=random.Random(709+idx)
    # Several uneven tillers share a root. Short new growth fills the centre,
    # long older blades curl over the margins. Draw all randomness before LOD thinning.
    fans=[]
    for j in range([21,13,11,16,14,29,15,9,20,14,12,18][idx]):
        a=R(0,tau)
        fan=V((cos(a),sin(a),0))
        fans.append((fan*radius*R(.06,1.25),a,R(.64,1.18),R(.1,.92)))
    for i in range(count):
        root,angle,vigour,exposure=fans[i%len(fans)]
        a=angle+R(-1.23,1.23)
        d=V((cos(a),sin(a),0))
        side=Z.cross(d)
        p=root+side*R(-.017,.017)+d*R(-.012,.012)
        maturity=R(.12,1)**.66
        L=height*vigour*(.27+.78*maturity)*R(.77,1.21)
        outer=R(.05,.98)*.6+exposure*.4
        reach=L*outer*R(.48,1.14)
        fall=min(1.08,curl*outer*R(.58,1.14))
        twist=R(-.29,.29)
        r=width*R(.23,.57)*(.79+.25*maturity)
        lane=6 if R(0,1)<dry*(.54+.78*outer) else random.randrange(6)
        drift=detail.uniform(.06,.36)*L
        roll=detail.uniform(-.78,.78)
        turn=detail.uniform(-1.32,1.32)
        kink=detail.uniform(.43,.81)
        damage=detail.uniform(.09,.57) if lane==6 else detail.uniform(0,.13)
        if idx==5: p.x*=1.7; p.y*=.57; reach*=.55
        if idx==6: reach*=.69; turn*=.45
        if idx==7: reach*=1.23; turn*=1.4
        if idx==8: reach*=.28; drift*=.25; twist*=.38; turn*=.25
        if idx==11: reach*=.59; drift+=L*.83; fall*=.75
        if lod and i%3: continue
        ts=[0,.55,1] if lod else [0,.20,.42,.63,.82,1]
        pts=[p+d*reach*t**1.55+side*twist*L*t*t+Z*L*max(.025*t,t-.75*fall*t**2.7-damage*max(t-kink,0)) for t in ts]
        pts=[P+V((.84,.54,0))*drift*t*t for t,P in zip(ts,pts)]
        strip(pts,[r*(1.82 if lod else 1)*(.035+.965*sin(pi*(.22+.78*t))**.67) for t in ts],side*cos(roll)+d*sin(roll),lane,not lod and i%2==0,turn)
    if not lod:
        for j in range(21):
            a=detail.uniform(0,tau)
            d=V((cos(a),sin(a),0))
            p=d*detail.uniform(.01,radius)
            run=detail.uniform(.09,.31)
            side=Z.cross(d)
            strip([p,p+d*run*.37+Z*.044,p+d*run*.74+Z*.027+side*.016,p+d*run+Z*.004],[.004,.006,.003,.0006],side,6)
    if idx==5:
        for j in range(5):
            d=V((cos(j*2.4),sin(j*2.4)*.48,0))
            side=Z.cross(d).normalized()
            pts=[d*(.062*k)+side*(.017*sin(k+j))+Z*(.009+.005*cos(k)) for k in range(8)]
            strip(pts,[.005]*8,side,3)
            for k in range(1,8,2 if lod else 1):
                p=pts[k]; v=side*(-1 if k%2 else 1)
                strip([p,p+.025*v+.053*Z,p+.077*v+.065*Z],[.003,.009,.0005],d,2)
    if idx in (8,9,10):

        for j in range([9,8,7][idx-8]):
            d=V((cos(j*2.4),sin(j*2.4),0)); side=Z.cross(d)
            detail=random.Random(4481+idx*16+j)
            length=[.72,.79,.60][idx-8]*detail.uniform(.74,1.18)
            end=d*detail.uniform(.09,.29)+Z*length
            stem=[d*.05,end*.47+d*.025,end]
            for s in [side,d]: strip(stem,[.0035,.0027,.0018],s,3)
            if idx==9:
                for k in range(0,14,3 if lod else 1):
                    a=k*2.4+j
                    ray=V((cos(a),sin(a),0))*(.109-.0056*k)
                    p=end+Z*(k*.011)
                    q=p+ray*.64+Z*.06
                    strip([p,q,p+ray+Z*.125],[.0014,.0035 if not lod else .006,.00025],side,7)
                    if not lod:
                        strip([q,q+ray*.49+Z*.034,q+ray*.68+Z*.051],[.001,.002,.00025],d,7)
                strip([end,end+Z*.23],[.002,.0003],d,7)
            elif idx==10:
                axis=(Z+d*.35).normalized()
                for s in [side,d]:
                    strip([end+axis*u for u in (0,.025,.095,.138)],[.005,.016,.012,.0004],s,7)
                if not lod:
                    for k in range(25):
                        ray=V((cos(k*2.4),sin(k*2.4),0))
                        p=end+axis*(.0048*k)
                        strip([p,p+ray*.019+axis*.037],[.004,.0003],Z.cross(ray),7)
            else:
                strip([end,end+Z*.11+d*.02],[.0025,.0003],side,3)
                for k in range(2 if lod else 5):
                    v=V((cos(2.4*k),sin(2.4*k),0))
                    strip([end,end+v*.023+Z*.017,end+v*.032+Z*.044],[.003,.008,.0004],Z.cross(v),7)
    if name=='SeaOats':
        for j in range(6):
            d=V((cos(j*2.4),sin(j*2.4),0))
            side=Z.cross(d)
            def stem(t):
                return d*(.04+(.16+.09*sin(j*13))*t*t)+Z*(.77+.064*j+.047*sin(j*4))*t
            strip([stem(t) for t in [0,.36,.7,1]],[.004,.004,.003,.001],side,7)
            strip([stem(t) for t in [0,.36,.7,1]],[.0038,.0035,.0028,.001],d,7)
            for k in range(0,11,2 if lod else 1):
                t=.75+.023*k
                p=stem(.7).lerp(stem(1),(t-.7)/.3)
                ray=side*(-1 if k%2 else 1)*(.054-.002*k)
                strip([p,p+ray*.64+Z*.013,p+ray+Z*.043],[.002,.013 if not lod else .019,.0006],(d+side*.6).normalized(),7)
    mesh=b.data.meshes.new(name+str(lod))
    mesh.from_pydata(verts,[],faces)
    assert not mesh.validate()
    uv=mesh.uv_layers.new()
    for loop in mesh.loops: uv.data[loop.index].uv=coords[loop.vertex_index]
    mesh.materials.append(mat)
    obj=b.data.objects.new(name+'_LOD'+str(lod),mesh)
    b.context.collection.objects.link(obj)
    mesh.polygons.foreach_set('use_smooth',[True]*len(faces))
    mesh.calc_loop_triangles()
    print(obj.name,len(mesh.loop_triangles),obj.dimensions[:],flush=True)
    return obj
Z=V((0,0,1))
R=random.uniform
samples=np.mgrid[0:1:304j,-1:1:22j].reshape(2,-1)
for idx,(name,height,radius,width,count,base,tip,dry,curl) in enumerate(styles):
    ng=np.random.default_rng(881+idx)
    random.seed(919+idx)
    mat=material(atlas())
    if not (tiles/(name+"Color.png")).exists() or "--tiles" in __import__("sys").argv: ground()
    b.ops.object.select_all(action='DESELECT')
    near,far=model(0),model(1)
    for ob in (near,far): ob.select_set(True)
    b.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,object_types={'MESH'},path_mode='STRIP')
    for ob in (near,far): ob.location.x=(idx-2)*1.05 if idx<5 else (idx-8)*1.55; ob.location.y=0 if idx<5 else 2
    far.hide_render=far.hide_viewport=True
    for im in list(b.data.images):
        if im.users==0: b.data.images.remove(im)
b.ops.file.pack_all()
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str(root/'ShoreGrass.blend'))
