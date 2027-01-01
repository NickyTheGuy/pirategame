"""Original prize goods. Run Blender 5.3 -b -t 6 --factory-startup -P Tools/GoodsModels.py.
Optional -- RumBottle Cocoa etc. Run GoodsPaint.py first. Dimensions in metres, front -Y.
"""
import bpy,bmesh,math,random,sys
from math import pi,cos,sin,radians
from mathutils import Vector as V, Matrix as M, Quaternion as Q
from pathlib import Path
root=Path(__file__).resolve().parents[1]
goods=root/'Assets/Shipwright/Resources/Goods'
icons=root/'Builds/ItemIconStudies'
icons.mkdir(parents=True,exist_ok=True)
selected=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
bpy.ops.wm.read_factory_settings(use_empty=True)
s=bpy.context.scene
s.render.engine='CYCLES'
s.cycles.max_bounces=5
s.cycles.use_denoising=True
s.render.resolution_percentage=100
s.render.film_transparent=True
s.render.image_settings.file_format='PNG'
s.render.image_settings.color_mode='RGBA'
s.view_settings.view_transform='AgX'
s.view_settings.look='AgX - High Contrast'
s.view_settings.exposure=.25
s.world=bpy.data.worlds.new('Studio')
s.world.use_nodes=True
s.world.node_tree.nodes.get('Background').inputs[0].default_value=(.38,.46,.64,1)
cam=bpy.data.cameras.new('Portrait')
cam.type='ORTHO'
camera=bpy.data.objects.new('Camera',cam)
s.collection.objects.link(camera)
s.camera=camera
def light(name,at,power,color,w,h):
    d=bpy.data.lights.new(name,'AREA')
    d.shape='RECTANGLE'
    d.size=w
    d.size_y=h
    d.energy=power
    d.color=color
    ob=bpy.data.objects.new(name,d)
    s.collection.objects.link(ob)
    ob.location=at
    ob.rotation_euler=(-V(at)).to_track_quat('-Z','Y').to_euler()
light('Window',(-1.5,-1.7,2.2),168,(1,.87,.68),1.3,2.5)
light('Skylight',(1.4,-.5,1.4),95,(.65,.8,1),.5,2)
light('Rim',(-.9,.85,.9),170,(1,.82,.58),.8,1.2)
light('Strip',(1.5,-1.6,-.25),38,(1,.84,.61),.28,1.9)
image=bpy.data.images.load(str(goods/'Goods.png'))
mats={}
def finish(tile,rough=.59,metal=0,tint=(1,1,1),gem=0):
    return (tile,rough,metal,tint,gem)
def material(f):
    if f in mats:return mats[f]
    tile,rough,metal,tint,gem=f
    mat=bpy.data.materials.new('Pigment')
    mat.use_nodes=True
    nodes=mat.node_tree.nodes
    link=mat.node_tree.links.new
    bs=nodes.get('Principled BSDF')
    tex=nodes.new('ShaderNodeTexImage')
    tex.image=image
    tex.interpolation='Linear'
    dye=nodes.new('ShaderNodeMixRGB')
    dye.blend_type='MULTIPLY'
    dye.inputs[0].default_value=1
    dye.inputs[2].default_value=(*tint,1)
    link(tex.outputs[0],dye.inputs[1])
    link(dye.outputs[0],bs.inputs['Base Color'])
    bs.inputs['Roughness'].default_value=rough
    bs.inputs['Metallic'].default_value=metal
    if gem>0:
        bs.inputs['Transmission Weight'].default_value=.78
        bs.inputs['IOR'].default_value=1.75
        bs.inputs['Coat Weight'].default_value=.24
    mats[f]=mat
    return mat
X,Y,Z=V((1,0,0)),V((0,1,0)),V((0,0,1))
R=lambda axis,degrees:M.Rotation(radians(degrees),3,axis)
I=M.Identity(3)
gold=finish(15,.24,.81)
bronze=finish(15,.29,.74,(.66,.43,.23))
twine=finish(4,.67)
flax=finish(8,.73)
wax=finish(2,.29)
ink=finish(14,.54)
iron=finish(11,.32,.63)
paper=finish(1,.67)
glass=finish(0,.155,.29)
white=finish(12,.65)
def tint(m,color):
    return (*m[:3],color,m[4])
def shade(m,t):
    return tint(m,tuple(c*t for c in m[3]))
def pt(v):
    verts.append(V(v))
    return len(verts)-1
def face(indices,mat,uvs=None,smooth=False):
    if uvs is None:uvs=[(.5,.5)]*len(indices)
    tile=mat[0]
    paint=[((tile%4+.009+.982*u)/4,(3-tile//4+.009+.982*v)/4) for u,v in uvs]
    faces.append((indices,mat,paint,smooth))
def surface(rows,mat,closed=True,smooth=True,uv=lambda u,v:(u,v),ends=False):
    ids=[[pt(p) for p in row] for row in rows]
    n=len(ids[0])-int(not closed)
    for j,(bottom,top) in enumerate(zip(ids,ids[1:])):
        a,b=j/(len(ids)-1),(j+1)/(len(ids)-1)
        for i in range(n):
            k=(i+1)%len(bottom)
            u,v=i/n,(i+1)/n
            face([bottom[i],bottom[k],top[k],top[i]],mat,
                [uv(u,a),uv(v,a),uv(v,b),uv(u,b)],smooth)
    if ends:
        for row in [ids[0][::-1],ids[-1]]:
            face(row,mat,[(.5+.48*cos(i*2*pi/n),.5+.48*sin(i*2*pi/n)) for i in range(n)])
def lathe(p,profile,mat,n=48,rot=I,smooth=True,ends=True,warp=None):
    def ring(r,h):
        for i in range(n):
            a=2*pi*i/n+pi/2
            yield V(p)+rot@V(warp(a,r,h) if warp else (r*cos(a),r*sin(a),h))
    surface([list(ring(r,h)) for h,r in profile],mat,smooth=smooth,ends=ends)
def bead(p,diam,mat,n=14,rot=I):
    sx,sy,sz=diam
    lathe(p,[(sz*sin(a)/2,.5*cos(a)) for a in [-1.54+3.08*i/(n//2) for i in range(n//2+1)]],
        mat,n,rot,warp=lambda a,r,h:(sx*cos(a)*r,sy*sin(a)*r,h))
def cord(points,rad,mat,n=7,loop=False):
    path=[V(p) for p in points]
    rings=[]
    for i,p in enumerate(path):
        tangent=(path[(i+1)%len(path) if loop else min(i+1,len(path)-1)]-
            path[i-1 if loop else max(i-1,0)]).normalized()
        u=tangent.orthogonal().normalized() if i==0 else (u-tangent*u.dot(tangent)).normalized()
        v=tangent.cross(u)
        radius=rad[i] if isinstance(rad,list) else rad
        rings.append([p+radius*(cos(a)*u+sin(a)*v) for a in (j*2*pi/n for j in range(n))])
    if loop:rings.append(rings[0])
    surface(rings,mat,ends=not loop)
def torus(p,r,wire,m,rot=I,n=40):
    cord([V(p)+rot@V((r*cos(a),r*sin(a),0)) for a in [2*pi*i/n for i in range(n)]],wire,m,7,True)
def block(p,dims,mat,bevel=.0015,rot=I,sections=2):
    bm=bmesh.new()
    bmesh.ops.create_cube(bm,size=1)
    for v in bm.verts:
        for i in range(3):v.co[i]*=dims[i]
    if bevel:bmesh.ops.bevel(bm,geom=list(bm.edges),offset=bevel,segments=sections,affect='EDGES')
    bm.normal_update()
    ids={v:pt(V(p)+rot@v.co) for v in bm.verts}
    for f in bm.faces:
        axes=sorted(range(3),key=lambda i:(abs(f.normal[i]),-dims[i]))
        a,b=sorted(axes[:2],key=lambda i:-dims[i])
        face([ids[v] for v in f.verts],mat,[(v.co[a]/dims[a]+.5,v.co[b]/dims[b]+.5) for v in f.verts],
            max(abs(a) for a in f.normal)<.999)
    bm.free()
def stamp(p,rot,r,mat,points=8):
    rows=[]
    for k in (1,.67):
        rows.append([V(p)+rot@V((r*cos(a)*k*scale,r*sin(a)*k*scale,(1-k)*r*.38))
            for a,scale in [(i*pi/points,1 if i%2==0 else .42) for i in range(points*2)]])
    surface(rows,mat,smooth=False,ends=True)
def build(name,fn,eye,roll):
    global verts,faces,rng
    if selected and name not in selected:return
    verts=[];faces=[];rng=random.Random(1797)
    s.cycles.samples=36 if name in ('Ruby','Emerald','Sapphire','Tobacco','Sugar') else 12
    s.render.resolution_x=s.render.resolution_y=1024 if name=='Sugar' else 512
    s.view_settings.exposure={'RumBottle':.06,'Tobacco':-.45,'Sugar':-1.64,'Cocoa':-1.17,
        'Linen':-1.18,'Planks':-.88,'PistolAmmo':-.87,'MusketAmmo':-.87,'Coins':-1.18,
        'Ruby':-1.6,'Sapphire':-1.5,'Emerald':-1.82}.get(name,-.28)
    fn()
    low=min(v.z for v in verts)
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata([v-Z*low for v in verts],[],[f[0] for f in faces])
    mesh.update()
    palette=list(dict.fromkeys(f[1] for f in faces))
    for m in palette:mesh.materials.append(material(m))
    uv=mesh.uv_layers.new(name='Albedo')
    for poly,(_,m,coords,smooth) in zip(mesh.polygons,faces):
        poly.use_smooth=smooth
        poly.material_index=palette.index(m)
        for i,co in zip(poly.loop_indices,coords):uv.data[i].uv=co
    ob=bpy.data.objects.new(name,mesh)
    s.collection.objects.link(ob)
    bpy.context.view_layer.update()
    q=(-V(eye)).to_track_quat('-Z','Y')@Q((0,0,1),radians(roll))
    co=[q.inverted()@v.co for v in mesh.vertices]
    lo,hi=[V([f(p[i] for p in co) for i in range(3)]) for f in (min,max)]
    camera.location=q@((lo+hi)*.5+Z*1.6)
    camera.rotation_euler=q.to_euler()
    cam.ortho_scale=max((hi-lo).xy)*1.075
    s.render.filepath=str(icons/(name+'.png'))
    bpy.ops.render.render(write_still=True)
    # Carry the surface response into one Unity material. Secondary UVs
    # preserve the exact linear tint and roughness of the studio materials.
    for i in range(3):
        aux=mesh.uv_layers.new(name=['Finish','DyeRG','DyeB'][i])
        for poly,(_,m,_,_) in zip(mesh.polygons,faces):
            _,rough,metal,(red,green,blue),gem=m
            pair=[(rough,metal),(red,green),(blue,gem)][i]
            for j in poly.loop_indices:aux.data[j].uv=pair
    mesh.uv_layers.active_index=0
    if name=='Sugar':
        # The grain bed has a rippled rim. Carry Blender's triangulation
        # across the FBX boundary so Unity won't discard a nonplanar face.
        bm=bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.triangulate(bm,faces=list(bm.faces))
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
    mesh.materials.clear()
    mesh.materials.append(unity)
    ob.select_set(True)
    path=goods/(name+'.fbx')
    bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,axis_forward='-Z',axis_up='Y',
        apply_scale_options='FBX_SCALE_UNITS',bake_anim=False,path_mode='STRIP',use_mesh_modifiers=False)
    assert b'\\Users\\' not in path.read_bytes() and b'/Users/' not in path.read_bytes()
    print('GOOD',name,sum(len(p.vertices)-2 for p in mesh.polygons),'triangles',ob.dimensions[:],flush=True)
    bpy.data.objects.remove(ob,do_unlink=True)
unity=bpy.data.materials.new('Merchant')

def rum():
    lathe((0,0,0),[(0,.039),(.001,.045),(.004,.048),(.009,.049),(.015,.049),
        (.018,.048),(.13,.048),(.139,.049),(.147,.0485),(.153,.046),(.164,.039),
        (.174,.025),(.179,.019),(.188,.016),(.212,.015),(.222,.016),(.233,.016)],glass,64)
    for z in [.013,.019,.134,.14]:
        torus((0,0,z),.0487,.0012,shade(glass,.55),n=56)
    # Rag paper follows the cylinder. Gold fillets turn with the glass.
    def label(u,v):
        a=1.12*(2*u-1)
        return (.04865*sin(a),-.04865*cos(a),.029+.098*v)
    surface([[label(i/36,j) for i in range(37)] for j in (0,1)],paper,False)
    for z in [.024,.130]:torus((0,0,z),.0483,.00087,gold,n=60)
    lathe((0,0,.221),[(0,.012),(.022,.0135),(.026,.0145),(.027,.0135)],finish(3),32)
    lathe((0,0,.204),[(0,.0155),(.002,.0175),(.017,.0169),(.018,.020),
        (.022,.0205),(.028,.020),(.031,.016)],wax)
    for z in (.205,.222,.232):torus((0,0,z),.017 if z<.21 else .020,.001,gold)
    for j in range(4):
        torus((0,0,.188+j*.0037),.0166,.0021,shade(twine,.8 if j%2 else 1))
    cord([(-.006,-.016,.192),(-.018,-.032,.172),(-.022,-.043,.159)],.002,twine)
    cord([(.009,-.014,.192),(.002,-.033,.17),(-.014,-.045,.155)],.002,twine)
    p=V((-.016,-.044,.155))
    rot=R(Z,-19)@R(X,64)
    lathe(p,[(-.003,.014),(0,.017),(.004,.016),(.006,.013)],wax,36,rot,
        warp=lambda a,r,h:((r+.0008*cos(a*9))*cos(a),(r+.0008*cos(a*9))*sin(a),h))
    torus(p+rot@(Z*.006),.011,.0009,shade(wax,1.3),rot)
    stamp(p+rot@(Z*.006),rot,.009,gold)
build('RumBottle',rum,(.21,-1,.35),17)

# Flexible leaves with a rolling margin and raised centre vein.
def leaf(p,rot,length,width,m,sag=.012,bow=.008,seed=0,stem=.0012):
    p=V(p)
    def sample(t,u):
        w=width*(.025+.975*sin(t*pi)**.73)*(.94+.06*sin(17*t+seed))
        return p+rot@V((u*w+.007*sin(t*5)*t,-sag*t**2+bow*sin(pi*t)+
            (.005*sin(12*t+seed+u*2)+.004*cos(t*21))*u*u+.005*abs(u),t*length))
    rows=[[sample(j/24,u/4) for u in range(-4,5)] for j in range(25)]
    surface(rows,m,False)
    surface([row[::-1] for row in rows],shade(m,.83),False)
    cord([sample(j/16,0) for j in range(17)],[stem*(1-j/18) for j in range(17)],shade(m,1.65),5)
    for j in range(1,6):
        for side in (-1,1):
            cord([sample(j*.12+.14*k/4,side*k*.214)-rot@Y*.00025 for k in range(5)],
                [.00056,.00042,.00032,.00023,.00015],shade(m,1.55),4)
def sugar_sack(crinkle,profile,cloth):
    # Rounded folds, linen stitching around the rolled hem, and plied cord.
    lathe((0,0,0),profile,cloth,120,warp=crinkle)
    thread=shade(twine,1.23)
    def around(a,r,h):
        return V(crinkle(a,r,h))
    for i in range(60):
        a=i*2*pi/60
        cord([around(a,.1013,.134),around(a+.013,.1017,.137),around(a+.048,.1008,.142),
              around(a+.056,.098,.148)],.00086,thread,5)
    for z in [.102,.1065,.111]:
        for strand in (0,pi):
            line=[]
            for j in range(288):
                a=j*2*pi/288
                twist=36*a+strand
                line.append(around(a,.097+.00125*cos(twist),z+.00125*sin(twist)))
            cord(line,.00153,shade(twine,.92 if strand else 1.12),5,True)
    for side in [-1,1]:
        loop=[(0,-.096,.111),(.017,-.107,.117),(.033,-.117,.124),(.045,-.121,.122),
              (.048,-.124,.115),(.046,-.124,.105),(.039,-.122,.1),(.028,-.118,.099),
              (.01,-.11,.106),(.003,-.106,.109),(.009,-.112,.092),(.022,-.112,.066),
              (.026,-.104,.047)]
        cord([(x*side,y,z) for x,y,z in loop],.0027,thread,9)
        for j in range(4):
            x=.026*side+.001*(j-1.5)
            cord([(x,-.104,.047),(x,-.103,.044),(x+.001*j,-.102,.042-.0013*j)],
                [.00094,.00077,.00026],twine,5)
    for j in range(4):
        torus((-.0045+j*.003,-.103,.109),.0064,.00185,thread,R(Y,90)@R(X,25),22)

def sack(sugar=False):
    m=tint(flax,(.50,.335,.21) if not sugar else (.62,.48,.30))
    def crinkle(a,r,h):
        r*=1+.05*sin(3*a+.5)+.029*cos(9*a+h*36)+.016*sin(19*a+h*9)
        return (r*cos(a),r*.94*sin(a),h+min(1,h*15)*(.005*cos(a*3)+.004*sin(7*a)))
    profile=[(0,.073),(.005,.09),(.024,.104),(.055,.107),(.096,.096),(.124,.088),(.13,.092),
        (.129,.099),(.136,.101),(.148,.098),(.158,.089),(.156,.083),(.147,.080),(.114,.081)]
    if sugar:
        sugar_sack(crinkle,profile,m)
        return
    lathe((0,0,0),profile,m,60,warp=crinkle)
    for z in [.102,.1065,.111]:
        cord([crinkle(2*pi*i/72,.098,z) for i in range(72)],.00242,twine,6,True)
    for side in [-1,1]:
        cord([(0,-.096,.111),(side*.016,-.11,.113),(side*.041,-.125,.125),
            (side*.047,-.124,.108),(side*.039,-.117,.096),(0,-.098,.108),
            (.012*side,-.113,.084),(.025*side,-.107,.049)],.00265,twine)
    bead((0,-.098,.109),(.015,.016,.015),twine)
def bean(p,rz,size=1):
    rot=R(Z,rz)@R(Y,rng.uniform(-26,26))
    m=shade(finish(7,.62),rng.uniform(.45,1.18))
    bead(p,(.027*size,.016*size,.012*size),m,10,rot)
    cord([p+rot@V((i*.0027*size,.0014*sin(i*.8),size*(.006-.0002*i*i))) for i in range(-4,5)],
        .0006,shade(m,.19),4)
def cocoa():
    sack()
    bead((0,0,.145),(.17,.17,.044),shade(finish(7),.26),26)
    for j in range(6):
        r=.014*j
        for i in range(max(1,j*6)):
            a=i*2*pi/max(1,j*6)+j
            bean(V((r*cos(a),r*sin(a),.178-.023*(j/5)**2+rng.uniform(-.004,.004))),rng.randrange(180),.96)
    # Ten lobes of ripe cacao and a bent stalk resting against the sack.
    rot=R(Z,-14)@R(Y,25)
    p=V((.071,-.094,.004))
    def pod(a,r,h):
        w=.915+.069*sin(10*a+h*7)+.015*cos(17*a+.4)
        return (r*cos(a)*w,r*sin(a)*w,h)
    profile=[(.212*t,.008+.044*sin(pi*t)**.78*(.62+.71*t)) for t in (i/32 for i in range(33))]
    lathe(p,profile,tint(finish(6,.51),(1,.59,.29)),80,rot,warp=pod)
    for i in range(10):
        a=(i+.75)*pi/5
        cord([p+rot@V(pod(a-h*.7,r*1.004,h)) for h,r in profile],.00086,
            tint(finish(6),(.63,.31,.22)),4)
    tip=p+rot@Z*.209
    cord([tip,tip+V((.001,0,.015)),tip+V((-.014,.002,.036))],[.011,.009,.006],shade(finish(9),.5))
    leaf(tip+Z*.015,R(Z,29)@R(Y,-72),.125,.028,finish(10),.013)

build('Cocoa',cocoa,(.05,-1,.65),-8)

def cured_leaf(start,rot,length,width,m,phase):
    # Pinch the blade into the binding. Its margin curls around the ribs
    # instead of following the centre of the blade in a flat plane.
    def sample(t,u):
        span=width*(.024+.976*sin(t*pi)**.78)*(.94+.065*sin(27*t+phase+u))
        span*=.30+.70*min(1,max(0,(t-.14)*4))
        ripple=.17*sin(22*t+phase+u)+.088*cos(t*47-2*u)
        v=span*(.38*abs(u)+u*u*ripple+.06*sin(47*t-3*abs(u))*abs(u))
        return start+rot@V((u*span+.009*t*sin(6*t+phase),
            v-.023*t**3+.005*sin(2*pi*t),t*length-.015*u*u*sin(t*pi)))
    rows=[[sample(i/36,j/6) for j in range(-6,7)] for i in range(37)]
    surface(rows,m,False)
    surface([row[::-1] for row in rows],shade(m,.72),False)
    vein=shade(twine,.62)
    cord([sample(j/32,0)-rot@Y*.0004 for j in range(33)],
        [.00255*(1-j/36) for j in range(33)],vein,7)
    for side in (-1,1):
        for j in range(8):
            t=.186+.084*j+.013*side
            line=[sample(t+.132*k/7-.03*(k/7)**2,side*k*.127)-rot@Y*.00024 for k in range(8)]
            cord(line,[.00094*(1-k/8)*(1-.035*j) for k in range(8)],shade(vein,.79),5)
        # A dry, rolled lip catches the light around the silhouette.
        cord([sample(j/36,side) for j in range(3,36)],.00061,shade(m,1.65),4)

def tobacco():
    # Layer bronze, chestnut and darker cured leaves in a loose fan.
    hands=[(-12,10,-14,-3,-17,271,44),(7,11,13,-6,20,292,45),
           (0,6,-1,0,9,310,46),(-16,0,-23,3,-26,217,38),
           (16,0,22,6,24,233,40),(-10,-7,-10,10,-14,246,41),
           (11,-8,11,11,14,225,40),(0,-14,1,18,-5,199,46)]
    dyes=[(.72,.57,.36),(1,.95,.68),(1.47,1.46,1.29),(.88,.69,.43),
          (1.56,1.42,.83),(1.27,.84,.52),(.64,.46,.41),(1.15,1.28,.81)]
    for j,(x,y,lean,tilt,twist,h,w) in enumerate(hands):
        p=V((x,y,0))*.001
        rot=R(Y,lean)@R(X,tilt)@R(Z,twist)
        stalk=shade(twine,.54+j*.04)
        cord([p*1.18-Z*rng.uniform(.046,.061),p,p+rot@Z*.044],
            [.0041,.0045,.0023],stalk,8)
        cured_leaf(p,rot,h*.001,w*.001,tint(finish(5,.61),dyes[j]),j)
    for z in [-.023,-.017,-.011,-.005,.001]:
        cord([(.022*cos(a),.017*sin(a),z+.001*sin(a*3)) for a in
            (j*2*pi/48 for j in range(48))],.0032,twine,7,True)
    for j in range(5):
        cord([(.039*cos(a),-.004+.026*sin(a),.026+j*.0049+.003*cos(a)) for a in
            (i*2*pi/56 for i in range(56))],.00272,twine,7,True)
    for side in (-1,1):
        cord([(0,-.031,.038),(.024*side,-.035,.039),(.035*side,-.039,.034),
            (.038*side,-.043,.024),(.028*side,-.047,.021),(.004*side,-.04,.036),
            (.012*side,-.042,.016),(.026*side,-.036,-.012)],.00285,twine)
    bead((0,-.035,.037),(.018,.016,.014),shade(twine,.83))
build('Tobacco',tobacco,(.08,-1,.17),-25)

def sugar():
    sack(True)
    # A fine granular bed under scattered, individually oriented crystals.
    def height(r,a):
        return .14+.046*math.sqrt(max(0,1-(r/.085)**2))+.0011*sin(7*a+97*r)*r/.085
    # The negative optical flag softens shadows inside the translucent sugar.
    grains=finish(12,.48,0,(.76,.82,.94),-1)
    mound=[]
    for i in range(32):
        r=.085*(1-i/31.2)
        mound.append([(r*cos(a),r*sin(a),height(r,a)+rng.uniform(-.0011,.0011))
            for a in (2*pi*j/96 for j in range(96))])
    surface(mound,grains,ends=True)
    for j in range(1220):
        a=rng.random()*2*pi
        r=.081*math.sqrt(rng.random())
        k=rng.uniform(.0012,.0039)
        block((r*cos(a),r*sin(a),height(r,a)),(k,k*.94,k*.83),
            shade(grains,rng.choice([.81,.89,1,1.05,1.11])),0,
            R(Z,a*70)@R(X,rng.uniform(5,70))@R(Y,rng.uniform(0,90)))
    # The cane has raised nodes, close longitudinal ridges and exposed pith.
    cane=tint(finish(10,.53),(.98,.91,.55))
    pith=tint(white,(.85,.86,.6))
    for i in range(2):
        rot=R(Y,32+16*i)@R(X,-14)
        p=V((.038,.024,.117))
        for j in range(3):
            q=p+rot@Z*(.054*j)
            lathe(q,[(0,.014),(.002,.016),(.005,.016),(.007,.014),(.05,.014),(.054,.013)],
                cane,48,rot,warp=lambda a,r,h:((r+.00021*cos(20*a))*cos(a),(r+.00021*cos(20*a))*sin(a),h))
            torus(q+rot@Z*.005,.0153,.0014,finish(6),rot,36)
            torus(q+rot@Z*.003,.0158,.00062,shade(cane,1.52),rot,36)
            torus(q+rot@Z*.008,.014,.00052,shade(cane,.53),rot,36)
        end=p+rot@Z*.162
        lathe(end,[(0,.011),(.0003,.011)],pith,40,rot)
        for j in range(34):
            v=j*2.4
            r=.010*math.sqrt(j/34)
            bead(end+rot@V((cos(v)*r,sin(v)*r,.0003)),(.0011,.0011,.00024),shade(pith,.63),6,rot)
    rot=R(Y,-44)@R(X,-13)
    p=V((-.034,0,.141))
    bead(p+rot@Z*.036,(.047,.017,.078),finish(9),36,rot)
    lathe(p,[(.052,.012),(.068,.009),(.073,.007),(.12,.0067),(.157,.008),(.17,.01),
        (.175,.009),(.177,.007),(.178,.004)],finish(9),32,rot)
    for h in (.074,.154,.163):torus(p+rot@Z*h,.0079,.0012,bronze,rot,32)
build('Sugar',sugar,(.22,-1,.59),8)

def lash(p,width,height,bend,mat,rot=I):
    line=[]
    for ax,ay,a in [(1,1,0),(-1,1,90),(-1,-1,180),(1,-1,270)]:
        for j in range(6):
            b=radians(a+18*j)
            line.append(V(p)+rot@V((0,ax*(width/2-bend)+bend*cos(b),
                ay*(height/2-bend)+bend*sin(b))))
    cord(line,.0041,mat,8,True)
def planks():
    for j in range(3):
        p=Z*(.028*j+.014)
        rot=R(Z,-1.8+j*1.2)
        wood=shade(finish(9),(.77,.49,1)[j])
        block(p,(.534-.008*j,.131,.027),wood,.0037,rot)
        # Small fixing holes and dark hammered heads are inset in the face.
        for side in (-1,1):
            for offset in (-.039,.039):
                q=p+rot@V((.228*side,offset,.0134))
                lathe(q,[(0,.005),(.0008,.0055),(.0016,.0045)],bronze,9,rot)
                block(q+Z*.0017,(.006,.001,.0004),shade(iron,.32),0,R(Z,rng.randrange(180)))
        for j in range(4):
            a=rng.uniform(-.22,.18)
            x=[a+i*.01 for i in range(6)]
            z=rng.uniform(-.009,.009)
            cord([p+rot@V((u,-.0654,z+.0008*sin(u*50))) for u in x],.0004,shade(wood,.55),4)
    for a in [-.144,.144]:
        for j in range(4):
            p=V((a+j*.008,.0,.042))
            lash(p,.153,.092,.009,shade(twine,1-.08*(j%2)),R(Y,1.8))
        bead((a+.01,-.072,.056),(.028,.019,.023),twine)
        cord([(a+.01,-.077,.054),(a+.029,-.083,.043),(a+.047,-.083,.007)],.0043,twine)
build('Planks',planks,(-.56,-1,.62),-17)

def linen():
    # Softly oval bolts with exposed continuous spirals at the ends.
    def bolt(p,length,r,rot,m):
        p=V(p)
        def at(x,a,d):
            return p+rot@V((x,d*cos(a),d*.87*sin(a)))
        surface([[at(x,a,r*(1+.012*cos(a*6+x*39))) for a in [2*pi*k/44 for k in range(44)]]
            for x in [length*(j/12-.5) for j in range(13)]],m,
            uv=lambda u,v:(u,v),ends=True)
        for side in (-1,1):
            cord([at((length*.5+.0001)*side,i*.24,.003+(r-.003)*i/192)
                for i in range(193)],.00235,shade(m,.92),6)
            for j in range(3):
                q=p+rot@X*(length*.258*side+.007*(j-1))
                cord([q+rot@V((0,(r+.002)*cos(a),(.87*r+.002)*sin(a))) for a in
                    [2*pi*k/38 for k in range(38)]],.0035,shade(twine,.68),7,True)
    for j in [-1,1]:
        bolt((0,.048*j,.045),.279,.048,I,flax if j==-1 else shade(flax,.76))
    bolt((.008,0,.119),.291,.051,I,flax)
    for a in [-.105,.105]:
        for j in range(2):
            q=V((a+.006*j,0,.08))
            cord([q+V((0,y,z)) for y,z in [(-.083,-.067),(-.093,-.057),(-.102,-.031),(-.098,-.009),
                (-.055,.053),(-.045,.065),(-.03,.078),(0,.088),(.03,.078),(.045,.065),(.055,.053),(.098,-.009),
                (.102,-.033),(.093,-.06),(.06,-.078),(-.053,-.078)]],.00345,ink,7,True)
build('Linen',linen,(.82,-1,.54),-32)

def cannonballs():
    def shot(p):
        r=.061
        bead(p,(r*2,)*3,tint(iron,(.44,.51,.57)),36)
        rot=R(Z,rng.randrange(-60,60))@R(Y,rng.randrange(28,65))
        torus(p,r-.0003,.001,shade(iron,.68),rot,44)
        bead(p+rot@Z*(r-.0005),(.018,.018,.004),shade(iron,.68),15,rot)
    for i in range(3):shot(V((.0708*cos(pi*i*2/3+pi/2),.0708*sin(pi*i*2/3+pi/2),0)))
    shot(Z*.101)
build('Cannonball',cannonballs,(.18,-1,.32),-7)

def ammo(long):
    # A tied parcel of paper cartridges. Colour and packet proportions tell
    # the two apart, even when the lettering becomes too small to read.
    label=finish(13,.74)
    dye=ink if long else wax
    h=.152 if long else .106
    for j in range(2):
        for i in range(6):
            q=V(((i-2.5)*.020,(j-.5)*.019,0))
            h1=h+rng.uniform(-.004,.004)
            lathe(q,[(0,.006),(.003,.009),(.009,.0102),(.014,.0097),(.018,.0089),
                (.021,.0098),(h1-.01,.0099),(h1,.0088)],tint(white,(.85,.76,.52)),18)
            torus(q+Z*(h-.024),.0095,.0011,dye,n=16)
            block(q+Z*h1,(.016,.007,.009),shade(white,.8),.0013,R(X,rng.uniform(-26,26)))
    # A folded stamp around the packet, front label reads from left to right.
    mid=h*.51
    lo=mid-.031
    block((0,0,mid),(.121,.042,.061),dye,.003)
    a=.5 if long else 0
    surface([[(x,-.0212,z) for x in (-.059,.059)] for z in (lo+.002,lo+.061)],label,False,
        uv=lambda u,v:(u,a+.5*v))
    for z in [lo-.004,lo+.068]:
        for k in (-1,1):
            lash((0,0,z+.0025*k),.127,.046,.01,shade(twine,.77),R(Z,90)@R(Y,90))
    for j in range(3):
        p=V((.018+j*.022,-.038,.011))
        bead(p,(.022,.022,.022),shade(iron,1.58),20)
    q=V((-.042,-.042,.019))
    faceRot=R(X,72)
    lathe(q,[(-.003,.015),(0,.017),(.004,.015)],dye,24,faceRot)
    torus(q+faceRot@Z*.004,.012,.001,gold,faceRot,24)
    stamp(q+faceRot@Z*.004,faceRot,.009,gold)
build('MusketAmmo',lambda:ammo(True),(.45,-1,.46),-24)
build('PistolAmmo',lambda:ammo(False),(-.46,-1,.48),24)

def coins():
    def coin(p,rot,emboss):
        p=V(p)
        lathe(p,[(-.0016,.019),(-.0012,.02),(.0012,.02),(.0016,.019)],gold,44,rot)
        for side in (-1,1):
            q=p+rot@Z*(side*.0016)
            torus(q,.0188,.00057,shade(gold,1.24),rot,38)
            if not emboss:continue
            lathe(q,[(-.00006,.0154),(.00006,.0154)],bronze,40,rot)
            torus(q,.0149,.00045,gold,rot,32)
            torus(q,.009,.00037,gold,rot,28)
            stamp(q+rot@Z*(side*.00019),rot if side>0 else rot@R(Y,180),.013,gold)
            bead(q+rot@Z*(side*.0011),(.0048,.0048,.0019),shade(gold,1.3),10,rot)
            for j in range(28):
                a=2*pi*j/28
                bead(q+rot@V((cos(a)*.0169,sin(a)*.0169,0)),(.00194,.00194,.00135),gold,6,rot)
    for x,y,n in [(-.016,.012,8),(.026,.015,4)]:
        for i in range(n):
            coin((x+rng.uniform(-.001,.001),y,.0022+i*.0044),R(Z,rng.randrange(90)),i==n-1)
    coin((-.023,-.027,.0025),R(Z,12),True)
    coin((.016,-.014,.019),R(Z,13)@R(X,63),True)
build('Coins',coins,(.32,-1,.72),-11)

# A merchant's lot of three cuts and three pieces of rough. Work in mm to
# keep the girdle, crown and the broken ends of the natural crystals legible.
def cut_stone(shape,color,center,radius,rotation):
    n={'step':8,'oval':16,'pear':16,'round':16,'cushion':16}[shape]
    def outline(i,offset):
        if shape=='step':
            x,y=[(1,.73),(.64,1),(-.64,1),(-1,.73),(-1,-.73),(-.64,-1),(.64,-1),(1,-.73)][i]
            return x*.82,y*1.14
        a=(i+.5*offset)*2*pi/n
        x,y=cos(a),sin(a)
        if shape=='oval':return x*.88,y*1.12
        if shape=='pear':return x*(.87-.32*y),y*(1.15+.17*y)
        if shape=='cushion':
            k=(x**4+y**4)**(-.25)
            return x*k*.92,y*k
        return x,y
    rings=[]
    steps=shape=='step'
    style=[(-.68,.05,0),(-.38,.64,0),(0,1,0),(.057,1,0),(.22,.86,0),(.33,.66,0),(.39,.50,0)]
    if not steps:style=[(-.74,.03,0),(-.35,.65,1),(0,1,0),(.046,1,0),(.28,.76,1),(.41,.42,0)]
    for z,size,turn in style:
        points=[outline(i,turn) for i in range(n)]
        rings.append([pt((V(center)+rotation@V((x*size,y*size,z))*radius)*.001) for x,y in points])
    def facet(row,t):
        face(row,finish(12,.064,.25,tuple(c*t for c in color),1))
    for k,(a,b) in enumerate(zip(rings,rings[1:])):
        for i in range(n):
            j=(i+1)%n
            if steps or k==2:
                facet([a[i],a[j],b[j],b[i]],rng.choice([.34,.74,1,1.6]))
            elif k%2==0:
                facet([a[i],a[j],b[i]],rng.choice([.15,.5,.94,1.5]))
                facet([a[j],b[j],b[i]],rng.choice([.45,1,1.8]))
            else:
                facet([a[i],a[j],b[j]],rng.choice([.15,.5,.94,1.5]))
                facet([a[i],b[j],b[i]],rng.choice([.45,1,1.8]))
    facet(rings[0][::-1],.35)
    facet(rings[-1],.58)

def rough_crystal(color,center,radius,half,rotation):
    # Broken, cloudy mineral, with a six-sided habit and visible growth bands.
    n=6
    section=[V((cos(i*pi/3),sin(i*pi/3),0))*rng.uniform(.77,1.12) for i in range(n)]
    def place(v):
        return pt((V(center)+rotation@v)*.001)
    def ring(z,size,chip):
        row=[]
        for v in section:
            p=v*size*radius*rng.uniform(1-chip*.6,1+chip*.6)
            p.z=half*(z+rng.uniform(-chip,chip))
            row.append(place(p))
        return row
    levels=[(-.96,.58,.19),(-.74,.94,.12),(-.36,1,.09),(-.26,.93,.08),
            (-.18,1,.08),(.26,.98,.12),(.35,1,.09),(.64,.93,.19),(.85,.72,.19)]
    rings=[ring(*level) for level in levels]
    # Split shared edges once so the chipped faces meet with no cracks.
    edges={}
    def split(a,b,depth):
        key=tuple(sorted((a,b)))
        if key not in edges:
            p,q=verts[a],verts[b]
            delta=V([rng.uniform(-1,1) for _ in range(3)])*min((p-q).length,.004)
            edges[key]=pt((p+q)*.5+delta*(.12 if depth==2 else .058))
        return edges[key]
    def shard(a,b,c,t,depth=2):
        if depth:
            x,y,z=split(a,b,depth),split(b,c,depth),split(c,a,depth)
            for triangle in [(a,x,z),(x,b,y),(z,y,c),(x,y,z)]:
                shard(*triangle,t*rng.choice([.72,.94,1,1.12,1.28]),depth-1)
            return
        haze=rng.choice([.015,.026,.035,.046,.06,.1])
        tone=tuple((v+haze)*round(t,1) for v in color)
        face([a,b,c],finish(12,.39,.085,tone),[(0,0),(1,.15),(.5,1)])
    for k,(a,b) in enumerate(zip(rings,rings[1:])):
        for i in range(n):
            j=(i+1)%n
            value=rng.choice([.22,.36,.48,.62,.75])
            if k in (2,5):value*=.52
            if k in (3,6):value*=1.32
            shard(a[i],a[j],b[i],value)
            shard(a[j],b[j],b[i],value*1.1)
    for row,z in ((rings[0][::-1],-.93),(rings[-1],1.06)):
        tip=place(V((.24*radius,-.22*radius,half*z)))
        for i in range(n):
            shard(row[i-1],row[i],tip,rng.choice([.42,.67,.82,1.1]))

def jewel(kind):
    color,hero,second,third,angle={
        'Ruby':((1,.012,.056),'oval','cushion','step',-24),
        'Emerald':((.004,.92,.3),'step','round','pear',19),
        'Sapphire':((.018,.19,1),'pear','step','round',-29)
    }[kind]
    cut_stone(hero,color,(-6,5,16),15.4,R(X,16)@R(Z,angle)@R(Y,-9))
    cut_stone(second,color,(15.7,1,8.3),9.8,R(Y,26)@R(X,12)@R(Z,-15))
    cut_stone(third,color,(3.2,-13.9,7.2),9,R(X,27)@R(Y,-13)@R(Z,68))
    rough_crystal(color,(-16,-10.1,6.3),6.5,9.4,R(Z,-30)@R(X,73))
    rough_crystal(color,(-8,-16.2,4.3),4.3,5.2,R(Y,50)@R(X,-14))
    rough_crystal(color,(11,15.5,6.1),6.1,8.4,R(Y,65)@R(Z,15))
for kind,roll in [('Ruby',-8),('Emerald',7),('Sapphire',-11)]:
    build(kind,lambda:jewel(kind),(.14,-1,1.32),roll)
