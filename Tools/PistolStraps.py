"""Fit the four removable carriers to the five Jackal reference bodies.
Blender 5.3 --background --factory-startup --python Tools/PistolStraps.py
A trailing -- <directory> also writes editable player sources outside Unity.
"""
import bpy, bmesh, sys, math
from mathutils import Vector as V
from mathutils.bvhtree import BVHTree
from math import sin, cos, pi, radians, sqrt
from pathlib import Path

assets = Path(__file__).resolve().parents[1] / 'Assets'
out = assets/'Shipwright/Resources/Straps'
out.mkdir(exist_ok=True)
X, F, Z = V((1,0,0)), V((0,-1,0)), V((0,0,1))
# Vegetable tan, salt worn edges, madder and indigo silk, old brass.
dark, russet, tan, lip, thread = '311b1b','713727','a45831','d88742','ffc57a'
black, wine, red, teal, jade = '24171b','731b2b','bb3432','10474d','207979'
brass, gold, glint = 'a3622a','edac46','ffe199'
metal = {brass,gold,glint}

def tint(key):
    return tuple((int(key[j:j+2],16)/255)**2.2 for j in (0,2,4)) + (float(key in metal),)

def face(points, color):
    start=len(verts)
    verts.extend(points)
    faces.append(list(range(start,len(verts))))
    colors.append(color)

def wrap(rings, palette, closed=False):
    for a,b in zip(rings,rings[1:]+rings[:int(closed)]):
        for j in range(len(a)):
            face((a[j-1],a[j],b[j],b[j-1]),palette[j%len(palette)])

def strap(path,width,body,edge,stitch=True):
    # Cross-section with bevel, two rolled edges and recessed centre panel.
    rings=[]
    for p,w,n in path:
        rings.append([p+width*a*w+b*n for a,b in
            [(-.5,-.005),(-.5,.002),(-.46,.005),(-.37,.005),(-.34,.003),
             (.34,.003),(.37,.005),(.46,.005),(.5,.002),(.5,-.005)]])
    wrap(rings,[dark,dark,lip,edge,dark,body,dark,edge,lip,dark])
    face(rings[0],dark)
    face(rings[-1],dark)
    if not stitch: return
    for (p,w,n),(q,u,m) in zip(path,path[1:]):
        for s in [-.3,.3]:
            a=p+w*(width*s)+n*.0038
            b=q+u*(width*s)+m*.0038
            d=w*.00095
            count=max(1,round((b-a).length/.015))
            for j in range(count):
                start=a.lerp(b,(j+.18)/count)
                end=a.lerp(b,(j+.82)/count)
                face([start-d,start+d,end+d,end-d],thread)

def box(p,u,v,n,col):
    rings=[[p+s*n+i*u+j*v for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]] for s in (-1,1)]
    wrap(rings,[col])
    for ring in rings: face(ring,col)

def stud(p,u,v,n,r):
    rings=[[p+n*h*r+r*k*(cos(i*pi/5)*u+sin(i*pi/5)*v) for i in range(10)]
           for h,k in [(-.2,1),(.36,.89),(.65,.57)]]
    wrap(rings,[gold])
    face(rings[-1],glint)
    face(rings[0],brass)

def buckle(p,u,v,n,half):
    box(p,u*half,v*.026,n*.004,dark)
    for s in [-1,1]:
        box(p+s*half*u+n*.005,.004*u,.03*v,.004*n,gold)
        box(p+s*.026*v+n*.005,half*u,.004*v,.004*n,gold)
    box(p+n*.009,.003*u,.028*v,.002*n,glint)
    stud(p+n*.01,u,v,n,.008)

def find_surface(origin,normal):
    hit = surface.ray_cast(origin+normal*.52,-normal,.52)[0]
    if hit is None: raise ValueError((role,origin,normal))
    return (hit-origin).dot(normal)

def smooth(values):
    for _ in range(3):
        values=[values[0]]+[max(b-.002,(a+2*b+c)/4) for a,b,c in zip(values,values[1:],values[2:])]+[values[-1]]
    return values

def belt(height,width,body,edge):
    # Use the torso skin, excluding the loose sleeves and the hands.
    normals=[cos(i*pi/32)*F+sin(i*pi/32)*X for i in range(65)]
    radii=smooth([max(find_surface((height+z)*Z,n) for z in [-width*.45,0,width*.45])
                  for n in normals])
    radii[0]=radii[-1]=max(radii[0],radii[-1])
    strap([(height*Z+n*(r+.011),Z,n) for n,r in zip(normals,radii)],width,body,edge)
    return radii[0]+.011

def sling(side,end,back,width,body,edge,offset):
    # Sample a continuous front, shoulder and back path in one sagittal sweep.
    top=neck-.26
    path=[]
    for i in range(51):
        t=i/50
        a=(t-.5)*pi*1.58+pi/2
        x=side*shoulder+(end-side*shoulder)*max(0,1-t*2)+(back-side*shoulder)*max(0,2*t-1)
        n=cos(a)*F+sin(a)*Z
        origin=X*x+Z*top
        r=max(find_surface(origin+X*k*width,n) for k in [-.45,0,.45])
        path.append((origin,r,n))
    radii=smooth([r for p,r,n in path])
    points=[p+n*(r+offset-.006*max(0,1-abs(i-25)/13)) for i,((p,_,n),r) in enumerate(zip(path,radii))]
    cross=[]
    for j,p in enumerate(points):
        t=(points[min(50,j+1)]-points[max(0,j-1)]).normalized()
        w=t.cross(path[j][2]).normalized()
        cross.append((p,w,w.cross(t)))
    strap(cross,width,body,edge)
    p,u,n=cross[15]
    buckle(p+n*.006,u,n.cross(u),n,width*.55)
    for j in [10,12,36,40]:
        p,u,n=cross[j]
        stud(p+n*.005,u,n.cross(u),n,.0055)
    return points

def socket(index,x,h,tilt,side,yaw,depth,length):
    # The game's pistol space uses a grip origin, a forward barrel, and up
    # through the sight. Store the same basis for every finish, in metres.
    angle=radians(tilt)
    lateral=cos(radians(yaw))*X-sin(radians(yaw))*F
    n=cos(radians(yaw))*F+sin(radians(yaw))*X
    f=sin(angle)*lateral-cos(angle)*Z
    u=side*(cos(angle)*lateral+sin(angle)*Z)
    origin=X*x+F*depth+Z*h
    grip=origin-u*.066
    # Hollow leather frog, open at both ends. The rolled lip starts beyond
    # the steel so the lock, bow and engraved sideplate remain exposed.
    def ring(d,extra):
        r=.035-.006*(d-.16)/.16+extra
        return [origin+f*d+(r+.005)*cos(i*pi/8)*u+r*sin(i*pi/8)*n for i in range(16)]
    end=.16+length
    rows=[(.158,.001),(.16,.009),(.168,.009),(.17,.005),(.184,.005),
          (.185,.009),(.198,.009),(.199,.005),(end-.023,.005),
          (end-.022,.008),(end-.009,.008),(end-.006,.005),
          (end,.003),(end,-.002),(.158,-.002)]
    for (a,b),(c,d),color in zip(rows,rows[1:]+rows[:1],
        [lip,accent,dark,leather,brass,gold,brass,leather,dark,accent,lip,leather,lip,black,dark]):
        wrap([ring(a,b),ring(c,d)],[color])
    # Centre seam, edge stitches and brass rosette.
    for i in [3,5]:
        for j in range(5):
            a=.207+(end-.23)*j/5
            b=a+(end-.23)*.133
            face([ring(a,.006)[i]-u*.001,ring(a,.006)[i]+u*.001,
                  ring(b,.006)[i]+u*.001,ring(b,.006)[i]-u*.001],thread)
    p=origin+f*.192+n*.044
    stud(p,u,f,n,.010)
    p=origin+f*(end-.016)+n*.039
    stud(p,u,f,n,.006)
    # Stitched saddle under the case joins the waist band and takes up the
    # transition between a flat stock and the curved coat underneath.
    a=origin+f*.182
    b=origin+f*(end-.01)
    connections=[]
    for i in range(6):
        p=a.lerp(b,i/5)
        contact=find_surface(X*p.x+Z*p.z,F)
        back=X*p.x+Z*p.z+F*(contact+.002)
        q=p-n*.029
        connections.append([back-u*.029,back+u*.029,q+u*.029,q-u*.029])
    wrap(connections,[dark,russet,dark,russet])
    face(connections[0],tan)
    face(connections[-1],dark)
    if index>=2 and length==.134:
        # Two drop straps connect the outer saddles to the sash.
        q=X*(x*.92)+Z*(neck-.408)
        q+=F*(find_surface(q,F)+.022)
        v=a-n*.038
        t=(v-q).normalized()
        w=t.cross(n).normalized()
        strap([(q.lerp(v,j/7),w,w.cross(t)) for j in range(8)],.046,leather,accent)
        stud(q+n*.006,w,t,n,.008)
    for name,pos in [('Grip',grip),('Nose',grip+f),('Sight',grip+u)]:
        sockets.append((name+str(index),pos))

def design(k):
    global leather,accent
    leather=[None,tan,russet,dark,wine][k]
    accent=[None,russet,red,jade,red][k]
    waist=neck-.408
    # Each strap has a different cut as well as a different number of seats.
    depth=belt(waist,[0,.055,.068,.083,.074][k],leather,accent)
    if k==1:
        sling(1,-.118,-.132,.054,tan,russet,.012)
    elif k==2:
        for s in [-1,1]: sling(s,.062*s,.095*s,.056,russet,red,.013)
    elif k==3:
        sling(-1,.145,.135,.085,teal,tan,.014)
    else:
        for s in [-1,1]: sling(s,.065*s,-.112*s,.062,wine,red,.013+(s+1)*.004)
    # Allow the longest barrel to pass over the belly and sash.
    reach=max(find_surface(Z*z,F) for z in [waist-.13,waist-.06,waist,waist+.07,waist+.16,waist+.23])
    front=max(depth+.046,reach+.055,{'Sailor':.254,'Player':.248,'Physician':.252,'Gunner':.33,'Shipwright':.334}[role])
    if k==1:
        socket(0,.126,waist+.195,-43,-1,0,front,.136)
        buckle(F*(depth-.014)+X*.137+Z*waist,X,Z,F,.035)
    elif k==2:
        for i,s in enumerate([-1,1]): socket(i,.091*s,waist+.235,-6*s,-s,8*s,front+.009,.151)
        buckle(F*(depth+.008)+Z*waist,X,Z,F,.026)
    elif k==3:
        for i in range(3):
            x=[-.084,.071,.226][i]
            socket(i,x,waist+.283-i*.052,-21,1,[-6,0,12][i],front+[-.018,.0,-.022][i],.163)
    else:
        for i,s in enumerate([-1,1]):
            socket(i,.061*s,waist+.28,-2*s,-s,0,front+.006,.178)
            socket(i+2,.155*s,waist+.091,7*s,-s,24*s,front-.02,.134)
        # Eight point wind rose on the rear crossing.
        y=find_surface(Z*(waist+.18),-F)+.029
        pos=Z*(waist+.18)-F*y
        stud(pos,X,Z,-F,.043)
        for i in range(8):
            a=i*pi/4
            v=X*cos(a)+Z*sin(a)
            u=X*sin(a)-Z*cos(a)
            p=pos-F*.031
            for s in [-1,1]:
                face([p,p+v*(.039 if i%2==0 else .029),p+v*.012+u*s*.007],glint if s==1 else brass)

def build(k):
    global faces,verts,colors,sockets
    faces,verts,colors,sockets=[],[],[],[]
    design(k)
    mesh=bpy.data.meshes.new('Strap'+str(k))
    mesh.from_pydata(verts,[],faces)
    attr=mesh.color_attributes.new(name='Finish',type='FLOAT_COLOR',domain='CORNER')
    for poly,col in zip(mesh.polygons,colors):
        for i in poly.loop_indices: attr.data[i].color=tint(col)
    # Join duplicated vertices before solving the winding of the hollow cases.
    bm=bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    obj=bpy.data.objects.new(mesh.name,mesh)
    bpy.context.scene.collection.objects.link(obj)
    paint=bpy.data.materials.new('Saddlery')
    paint.use_nodes=True
    tree=paint.node_tree
    node=tree.nodes.new('ShaderNodeVertexColor')
    node.layer_name='Finish'
    bs=tree.nodes.get('Principled BSDF')
    tree.links.new(node.outputs['Color'],bs.inputs['Base Color'])
    tree.links.new(node.outputs['Alpha'],bs.inputs['Metallic'])
    mesh.materials.append(paint)
    obj.select_set(True)
    for key,pos in sockets:
        child=bpy.data.objects.new(str(k)+key,None)
        bpy.context.scene.collection.objects.link(child)
        child.parent=obj
        child.location=pos
        child.empty_display_size=.012
        child.select_set(True)
    print(role,k,len(mesh.loop_triangles),'triangles', [tuple(round(c,3) for c in p) for _,p in sockets[::3]])
    return obj

for role in ('Sailor','Physician','Shipwright','Gunner','Player'):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(assets/'Shipwright/Resources/Hands'/(role+'.fbx')),use_anim=False)
    rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
    coat=next(o for o in bpy.context.scene.objects if o.type=='MESH')
    neck=(rig.matrix_world@rig.data.bones['Neck'].head_local).z
    shoulder={'Shipwright':.16,'Gunner':.187,'Sailor':.152,'Physician':.165,'Player':.16}[role]
    vs=[coat.matrix_world@v.co for v in coat.data.vertices]
    trunk=[any(coat.vertex_groups[g.group].name in ('Hips','Chest') and g.weight>.15 for g in v.groups) for v in coat.data.vertices]
    surface=BVHTree.FromPolygons(vs,[list(p.vertices) for p in coat.data.polygons if any(trunk[i] for i in p.vertices)])
    bpy.ops.object.select_all(action='DESELECT')
    models=[build(k) for k in range(1,5)]
    file=out/(role+'.fbx')
    bpy.ops.export_scene.fbx(filepath=str(file),use_selection=True,axis_forward='-Z',axis_up='Y',
        apply_scale_options='FBX_SCALE_UNITS',colors_type='LINEAR',bake_anim=False,path_mode='STRIP')
    assert b'\\Users\\' not in file.read_bytes()
    if role=='Player' and '--' in sys.argv:
        for obj in models[:-1]: obj.hide_set(True)
        rig.hide_set(True)
        for ob in bpy.context.scene.objects:
            if ob.type=='EMPTY': ob.hide_set(True)
        for mat in coat.data.materials:
            tex=assets/'Shipwright/Resources/Hands'/(mat.name+'.png')
            if not tex.exists(): continue
            mat.use_nodes=True
            tree=mat.node_tree
            image=tree.nodes.new('ShaderNodeTexImage')
            image.image=bpy.data.images.load(str(tex))
            image.image.pack()
            tree.links.new(image.outputs['Color'],tree.nodes.get('Principled BSDF').inputs['Base Color'])
        bpy.ops.wm.save_as_mainfile(filepath=str(Path(sys.argv[-1]).resolve()/'Carriers.blend'))
