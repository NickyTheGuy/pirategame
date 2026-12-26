"""Blender 5.3, run with -b -t 4 --factory-startup -P Tools/CargoModels.py.
Metres, base pivot, front at -Y. Rebuild Cargo.png first with CargoPaint.py.
"""
from pathlib import Path
from math import sin,cos,pi,tan
import random
import bpy,bmesh
from mathutils import Vector as V, Matrix

root = Path(__file__).resolve().parents[1]
dest = root / 'Assets/Shipwright/Resources/Cargo'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
rand = random.Random(1203)
X,Y,Z = V((1,0,0)),V((0,1,0)),V((0,0,1))
iron,steel,brass,bright = 7,8,11,12
mesh = bmesh.new()
uv = mesh.loops.layers.uv.new()
wood = bpy.data.materials.new('Cooperage')
def finish(face,swatch,axis=0,up=2,seed=0,mark=None):
    # Fit each individual stave to one section of the common grain strip.
    if mark:
        face.material_index=1
        for l in face.loops:
            l[uv].uv=mark(l.vert.co)
        return
    xs = [v.co[axis] for v in face.verts]
    ys = [v.co[up] for v in face.verts]
    a,b = min(xs), min(ys)
    w,h = max(xs)-a,max(ys)-b
    scale = min(.91/max(.001,w),1.24)
    for l in face.loops:
        p = l.vert.co
        u = .04+(.91-w*scale)*seed+(p[axis]-a)*scale
        v = .11+.78*(p[up]-b)/max(.001,h)
        l[uv].uv=((swatch%2+u)/2, .5-(swatch//2+1-v)/16)

def plank(pos,dims,stain,bevel=.005,stamp=None,rot=None):
    piece=bmesh.new()
    bmesh.ops.create_cube(piece,size=1)
    for v in piece.verts:
        for i in range(3):v.co[i]*=dims[i]
    if bevel:
        bmesh.ops.bevel(piece,geom=list(piece.edges),offset=bevel,segments=1,affect='EDGES',profile=.5)
    piece.normal_update()
    trans=V(pos)
    pts={v:mesh.verts.new(trans+(rot@v.co if rot else v.co)) for v in piece.verts}
    seed=rand.random()
    for f in piece.faces:
        face=mesh.faces.new([pts[v] for v in f.verts])
        normal = max(range(3),key=lambda i:abs(f.normal[i]))
        along,across=sorted([i for i in range(3) if i!=normal],key=lambda i:-dims[i])
        mark=stamp[1] if stamp and f.normal.dot(stamp[0])>.999 else None
        s=stain
        if f.normal[normal]<.99 and f.normal[normal]>-.99:
            if s in (0,1,2,3):s=3 if f.normal.z>=0 else 2
            elif s in (4,5,6):s=4
            elif s==iron:s=steel
            elif s==brass:s=bright
        finish(face,s,along,across,seed,mark)
    piece.free()

def pipe(points,r,stain,sides=8,twist=0):
    rings=[]
    path=[V(p) for p in points]
    for i,p in enumerate(path):
        t=(path[min(i+1,len(path)-1)]-path[max(i-1,0)]).normalized()
        x=t.orthogonal().normalized() if i==0 else (x-t*x.dot(t)).normalized()
        y=t.cross(x)
        rad=r[i] if isinstance(r,list) else r
        rings.append([mesh.verts.new(p+rad*(cos(a)*x+sin(a)*y))
            for a in (j*2*pi/sides+i*twist for j in range(sides))])
    for i,(a,b) in enumerate(zip(rings,rings[1:])):
        for j in range(sides):
            face=mesh.faces.new((a[j-1],a[j],b[j],b[j-1]))
            finish(face,stain if type(stain)==int else stain[j%len(stain)])
    for ring in (rings[0][::-1],rings[-1]):
        finish(mesh.faces.new(ring),stain if type(stain)==int else stain[0])

def rivet(p,axis,r=.012,tone=steel):
    p=V(p)
    pipe([p-axis*.001,p+axis*r*.26,p+axis*r*.52],[r,r,.62*r],tone)

def handle(sign,mid,z):
    # Ring plates anchor a slack hawser on each short end.
    for side in (-1,1):
        p=V((sign*mid,side*.114,z))
        plank(p,(.019,.058,.075),iron,.007)
        rivet(p+sign*.009*X,sign*X,.026,9)
        rivet(p+sign*.009*X+.029*Z,sign*X,.006,brass)
    pts=[]
    for i in range(25):
        a=i*pi/24
        pts.append((sign*(mid+.015+.028*sin(a)),.114*cos(a),z-.092*sin(a)))
    pipe(pts,.017,[13,14,13],9,.56)

def crate():
    W,D,H=.766,.596,.598
    # Dark seams only visible in the gaps between slightly eased boards.
    plank((0,0,H/2),(.673,.499,.538),6)
    for s in (-1,1):
        for j in range(3):
            z=H/2+(j-1)*.14
            plank((0,s*.256,z),(.616,.032,.138),0,.0018,
                (s*Y,lambda p:(.5-s*p.x/.616,.5+(p.z-H/2)/.42)))
        for j in range(5):
            plank((s*.34,(j-2)*.095,H/2),(.029,.092,.481),[2,0,1,0,2][j])
        for j in (-1,1):
            plank((s*.338,j*.249,H/2),(.084,.091,.438),2,.007)
            plank((s*.337,j*.28,H/2),(.087,.035,.405),1,.007)
        for z in (.048,H-.048):
            plank((0,s*.273,z),(W,.05,.096),rand.choice([0,1]),.007)
            # Rebate the upper end rail for the cross-batten and its nail heads.
            rebate=.028 if z>H/2 else 0
            plank((s*.358,0,z-rebate/2),(.05,.496,.096-rebate),0,.007)
            for j in (-1,1):
                # Folded iron corners, brass nail heads and peg holes.
                plank((s*.319,j*.3,z),(.133,.012,.074),iron,.004)
                plank((s*.385,j*.232,z),(.012,.144,.074),iron,.004)
                for a in (.276,.357):
                    rivet((s*a,j*.306,z),j*Y,.012,brass)
                rivet((s*.391,j*.188,z),s*X,.012,brass)
                rivet((s*.391,j*.269,z),s*X,.012,steel)
        for j in (-1,1):
            for z in (.153,H-.153):
                rivet((s*.336,j*.297,z),j*Y,.011,iron)
        handle(s,.358,.36)
    for i in range(3):
        plank((0,(i-1)*.158,.562),(.66,.156,.044),1,.003,
            (Z,lambda p:(.5+p.x/.66,.5+p.y/.48)))
    for s in (-1,1):
        plank((s*.341,0,H-.0165),(.084,.496,.023),2,.005)
        for j in (-1,1):
            rivet((s*.34,j*.19,H-.0052),Z,.01,iron)

def coffer():
    # Small, locked coffer. The lower lock plate and the lid hasp meet at the seam.
    plank((0,0,.116),(.453,.275,.206),6,.009)
    for i in range(3):
        plank((0,0,.06+i*.061),(.464,.288,.06),[5,4,5][i],.004)
    plank((0,0,.017),(.48,.304,.034),6,.008)
    plank((0,0,.029),(.483,.307,.01),brass,.002)
    for h in (.202,.225):
        plank((0,0,h),(.479,.302,.019),brass,.004)
    # Chord by chord around a barrel lid, with brass straps standing proud.
    def arch(x,w,r,thickness,stain):
        for i in range(11):
            a=(i-5)*pi/11
            plank((x,r*sin(a),.229+r*cos(a)),(w,2*r*tan(pi/22),thickness),
                  stain if stain!=4 else 4+i%2,.002,rot=Matrix.Rotation(-a,3,'X'))
    pipe([(-.232,0,.229),(.232,0,.229)],.135,5,22)
    arch(0,.461,.136,.017,4)
    for s in (-1,1):
        x=s*.162
        arch(x,.049,.144,.011,6)
        arch(x,.033,.15,.009,brass)
        arch(s*.227,.017,.143,.01,brass)
        for a in (-1.14,-.57,0,.57,1.14):
            normal=Y*sin(a)+Z*cos(a)
            rivet(X*x+Z*.229+normal*.154,normal,.0075,bright)
        for j in (-1,1):
            plank((x,j*.145,.113),(.049,.014,.162),6,.003)
            plank((x,j*.152,.113),(.033,.009,.162),brass,.003)
            for z in (.06,.164):
                rivet((x,j*.156,z),j*Y,.0075,bright)
            plank((s*.219,j*.134,.059),(.041,.041,.07),brass,.005)
        # Recessed ring handles and their bosses.
        rivet((s*.232,0,.16),s*X,.03,brass)
        ring=[(s*.255,.049*cos(i*pi/9),.119+.049*sin(i*pi/9)) for i in range(19)]
        pipe(ring,.009,brass)
        pipe([(s*.239,0,.167),(s*.265,0,.167)],.014,10)
    plank((0,-.151,.168),(.125,.016,.123),6,.008)
    plank((0,-.16,.167),(.11,.011,.108),brass,.005)
    for x in (-.042,.042):
        for z in (.13,.204):rivet((x,-.166,z),-Y,.006,bright)
    plank((0,-.152,.239),(.044,.016,.065),brass,.004)
    pipe([(-.031,-.164,.221),(.031,-.164,.221)],.011,bright)
    rivet((0,-.167,.168),-Y,.042,10)
    rivet((0,-.184,.168),-Y,.033,bright)
    pipe([(0,-.199,.176),(0,-.204,.176)],.011,6,12)
    plank((0,-.203,.158),(.013,.003,.023),6,.001)

def export(name,mark=None):
    mesh.normal_update()
    data=bpy.data.meshes.new(name)
    mesh.to_mesh(data)
    assert not data.validate(), name+' required mesh repairs'
    assert all(0 <= t <= 1 for v in data.uv_layers.active.data for t in v.uv)
    data.materials.append(wood)
    # Bake the selected column into the board UVs. Each prop draws in one pass.
    stamped=0
    for face in data.polygons:
        if face.material_index==1:
            stamped+=1
            for i in face.loop_indices:
                entry=data.uv_layers.active.data[i]
                u,v=entry.uv
                entry.uv=((mark+.008+.984*u)*.25,.504+.492*v)
            face.material_index=0
    assert stamped==(0 if mark is None else 9)
    obj=bpy.data.objects.new(name,data)
    scene.collection.objects.link(obj)
    obj.select_set(True)
    bpy.context.view_layer.objects.active=obj
    path=dest/(name+'.fbx')
    bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,axis_forward='-Z',axis_up='Y',
        apply_scale_options='FBX_SCALE_UNITS',bake_anim=False,path_mode='STRIP')
    assert b'\\Users\\' not in path.read_bytes() and b'/Users/' not in path.read_bytes()
    print(name, sum(len(p.vertices)-2 for p in data.polygons),'triangles',obj.dimensions[:])
    obj.select_set(False)

crate()
for index,label in enumerate(('CashCrops','Rum','Munitions','NavalStores')):
    export(label,index)
mesh.free()
mesh=bmesh.new()
uv=mesh.loops.layers.uv.new()
coffer()
export('TreasureChest')
mesh.free()
