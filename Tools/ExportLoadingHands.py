"""Sculpt reload poses on the original crew topology with Blender 5.3.
Run with BritishMuskets.blend, then Flintlocks.blend, without saving either.
The output contains hand shapes only. The existing FBXs supply the sleeves.
"""
from pathlib import Path
from mathutils import Vector as V
import bpy, struct
from math import sin, cos, pi

root = bpy.data.objects['Pose 1 | Grip']
root.users_collection[0].hide_viewport = False
deps = bpy.context.evaluated_depsgraph_get()
pistol = Path(bpy.data.filepath).stem == 'Flintlocks'
dest = Path(__file__).resolve().parents[1] / 'Assets' / 'Editor'
x,y,z = V((1,0,0)),V((0,1,0)),V((0,0,1))


def markers(ob):
    # Subdivide the pressure points and the hand study in the same pass.
    # UVs run along each finger and fold back at the sides onto the pads.
    mesh = ob.data
    info = mesh.attributes.new('Articulation','FLOAT_VECTOR','POINT')
    for i, item in enumerate(info.data):
        sleeve = 1 if i < 10 or i >= 176 else .27 if i < 20 else 0
        if i<40 or i>=176:
            row=i//10 if i<40 else 0
            j=i%10 if i<40 else (i-176)%10
            u=396+(-1,-.54,0,.54,1,1,.54,0,-.54,-1)[j]*(228+row*31)
            v=(190,333,515,678)[row] if i<40 else 22+abs(3-(i-176)//10)*42
            if j>4: v+=112
        else:
            f,k=divmod(i-40,28)
            ring,j=divmod(k,4)
            if f==4:
                u=636+ring*65+(-59,60,55,-52)[j]
                v=391+ring*91+(-28,-16,-96,-75)[j]
            else:
                u=(104,278,454,643)[f]+(-71,71,66,-66)[j]
                end=(1302,1475,1525,1430)[f]
                v=675+(end-675)*(0,.198,.385,.53,.705,.915,1.02)[ring]
                if j>1: v-=max(0,ring-4)*91
        item.vector=(sleeve,u/1024,1-min(v,1534)/1536)
    weights = mesh.attributes.new('Trigger','FLOAT','POINT')
    for i in range(124,152) if not ob.name.startswith("Support") else []:
        weights.data[i].value = (.05,.21,.43,.67,.85,.97,1)[(i-124)//4]


def surface(ob, level):
    ob.modifiers[0].levels = level
    bpy.context.view_layer.update()
    obj = ob.evaluated_get(deps)
    transform = root.matrix_world.inverted() @ obj.matrix_world
    mesh = obj.data
    return [(transform @ v.co*1000, tuple(attr.vector), w.value) for v,attr,w in
            zip(mesh.vertices,mesh.attributes['Articulation'].data,mesh.attributes['Trigger'].data)]


def refine_rest(ob):
    # Keep stock contacts. Flatten bulky fingertips and taper the outer thumb.
    points = ob.data.vertices
    for digit in range(5):
        for k, scale in enumerate((.93,.90,.88,.85,.82,.86) if digit==4 else
                                  (.98,.98,.99,.96,.96,.92,.96)):
            ids = range(40+digit*28+4*k,44+digit*28+4*k)
            center = sum((points[i].co for i in ids), V())/4
            for i in ids:
                points[i].co = center.lerp(points[i].co,scale)
    # Corrections in grip space, measured against the lock, wood and trigger.
    # The front hand supports the musket and never pulls its trigger.
    left=ob.name.startswith('Support')
    to_cage=(root.matrix_world.inverted()@ob.matrix_world).to_3x3().inverted()
    def curl(digit,mm):
        for k,factor in enumerate((0,.34,.86,1,1,1,1)):
            start=40+digit*28+4*k
            if start>=176: break
            for v in points[start:start+4]:
                v.co+=to_cage@V(mm)*(.001*factor)
    if pistol:
        curl(3,(-1.35,0,-.4))
    elif left:
        curl(4,(0,-3.05,-1.25))
    else:
        curl(3,(-4.25,1,-4.55))
        curl(4,(.75,-1.18,-4.17))
    ob.data.update()


def sculpt(ob,left,pose):
    # Coordinates are millimetres about the actual tool, across the palm,
    # towards the knuckles and up the shaft.
    verts = ob.data.vertices
    assert len(verts)==216
    u = V((0,-.69,.724) if left else (0,1,0)).normalized()
    v = V((0,-.724,-.69) if left else (.33,0,-.944)).normalized()
    w = V((1,0,0) if left else (.944,0,.33)).normalized()
    wrist = V((331,58,11) if left else (-73,-58,17))
    # Seat the shaft across the palm near the line of the middle knuckle.
    # Its axis, unlike the cartridge pinch, goes through the whole fist.
    rod = pose=='rod'
    axis = V((-52,-69,-8) if rod else (-54,-61,-36))
    def put(index,q):
        a,b,c = q-axis
        verts[index].co = (wrist+u*a+v*b+w*c)*.001
    # Keep the back of the wrist in line with the middle knuckle. The old
    # stock grip rolls the forearm the other way, folding the palm over it.
    # These directions also set the forearm axis in FirearmReload.Sleeve.
    arm = V((-.50,-.85,-.13) if rod else (-.38,-.8,-.46)).normalized()
    frame = y.rotation_difference(-arm)
    for start,dist,radius in ((0,0,34),(176,19,35),(186,32,37),(196,64,42),(206,90,47)):
        for j in range(10):
            a = (j-2)*pi/5
            cross = frame @ V((-cos(a)*.88,0,sin(a)))
            put(start+j,axis+arm*dist+cross*radius)
    pinch = pose=='pinch'
    loose = pose=='open'
    # Metacarpal arch, narrower at the little finger. Two ribs define
    # the thenar pad; the last row is the four separate knuckle sockets.
    for i,(center,forward,depth,span,height) in enumerate([
             (-41,-36,23,35,-19), (-34,-18,19,42,-4), (-24,5,14,42,1)],1):
        if rod:
            height = (-6,-2,1)[i-1]
            center += (0,8,6)[i-1]
            forward -= (3,1,0)[i-1]
        else:
            center -= (0,6,16,19)[i]
        for j in range(5):
            h = (j-2)*span*.5+height
            arch = ((j-2)*.5)**2
            edge = (10,3,0,1,5)[j]*(i/3)**2
            for sign,idx in ((-1,j),(1,9-j)):
                pad = depth*(1-.28*arch)
                q = V((center+sign*pad+arch*4, forward-edge, h))
                put(i*10+idx,q)

    # Four fingers, seven sections from knuckle through the two joints
    # to a flattened distal pad. Pinch leaves the last three fingers free.
    for d,size in enumerate((.83,.955,1,.97)):
        h = (d-1.5)*20+1
        bend = (1.5,.6,0,-.9)[d]
        if loose:
            path = [(-43,2),(-38,17),(-32,28),(-25,38),(-15,46),(-4,51),(6,52),(14,50)]
            path = [(a+(3-d)*k*.95,b-(3-d)*k*.98) for k,(a,b) in enumerate(path)]
        elif pinch and d==3:
            path = [(-43,2),(-32,14),(-20,21),(-3,24),(11,20),(18,10),(18,0),(14,-8)]
        elif pinch:
            path = [(-43,3),(-38,16),(-30,22),(-20,20),(-13,10),(-14,-2),(-22,-12),(-30,-16)]
            path = [(a-9-(2-d)*k*.65,b-(2-d)*k*.5) for k,(a,b) in enumerate(path)]
        else:
            path = [(-18,5),(-15,14),(-5,16),(6,15),(14,9),(14,-3),(6,-13),(-5,-15)]
            path = [(a*(.90+.10*size), b*size) for a,b in path]
            bend = (0,.3,.4,-.1)[d]
        shift = (d-1.5)*2 if loose else -9 if pinch and d==3 else -4 if pinch else -2
        path = [V((a,b-bend,h+shift*k/7)) for k,(a,b) in enumerate(path)]
        for k in range(7):
            t = (path[min(k+2,7)]-path[k]).normalized()
            n = t.cross(z).normalized()
            ring(put,40+d*28+4*k,path[k+1],n,n.cross(t),
                 size*(13,11,12,10.5,11,9.6,5.8)[k],size*(12,11,12,10,11,10,6.4)[k])
    if loose:
        path = [(-38,-31,31),(-26,-33,36),(-12,-34,39),(3,-32,40),
                (16,-29,37),(26,-24,32),(32,-19,27)]
    elif pinch:
        path = [(-38,-32,30),(-32,-33,32),(-23,-31,31),(-17,-24,28),
                (-15,-16,25),(-15,-7,22),(-16,1,19)]
    else:
        # The thumb crosses the pads of the first two fingers.
        path = [(-30,-31,29),(-23,-31,34),(-12,-32,32),(1,-32,28),
                (13,-30,22),(21,-24,17),(24,-16,13)]
    path = list(map(V,path))
    for k,r in enumerate((16,15,13.5,13,11.8,7)):
        t = (path[min(k+2,6)]-path[k]).normalized()
        n = (t*t.z-z).normalized()
        ring(put,152+4*k,path[k+1],n,t.cross(n),r,r*.96)
    ob.data.update()
    if rod:
        local = (wrist-u*axis.x-v*axis.y-w*axis.z)*.001
        transform = root.matrix_world.inverted() @ ob.matrix_world
        return transform @ local * 1000, (transform.to_3x3() @ w).normalized()


def check_contact(surface,origin,shaft):
    # Measure the actual subdivided pads, not the control cage. The tapered
    # wood runs from about 4.2 to 5 mm radius. Allow slight pad compression.
    distances = [float('inf')]*4
    for p,_,_ in surface:
        delta = p-origin
        h = delta.dot(shaft)
        digit = round((h+30)/20)
        if 0 <= digit < 4 and abs(h-(digit*20-30)) < 7:
            distances[digit] = min(distances[digit],(delta-shaft*h).length)
    assert all(3.4 < r < 4.5 for r in distances), distances
    print('Pad distances in mm', [round(r,2) for r in distances])


def ring(put,start,center,n,b,depth,width):
    for j,(a,c) in enumerate([(-1,-1),(-1,1),(1,1),(1,-1)]):
        put(start+j,center+n*(a*depth)+b*(c*width))

def sample_table():
    rows = {}
    for ob in root.children:
        if 'Pistol grip' in ob.name and pistol:
            # Match the foreshortened grip in ExportPistols.py.
            verts = ob.data.vertices
            across = V((.59,0,.807)).normalized()
            for digit in range(3):
                for k in range(7):
                    ids = range(40+digit*28+k*4,44+digit*28+k*4)
                    center = sum((verts[j].co for j in ids),V())/4
                    for j in ids:
                        v = verts[j]
                        v.co += across*((v.co-center).dot(across)*.18+(.009,.006,.005)[digit])
        elif pistol or not ob.name.endswith(' hand'):
            continue
        markers(ob)
        for level in ([2] if pistol else [1,2]):
            # Restore the unmodified cage before every subdivision level.
            original = [p.co.copy() for p in ob.data.vertices]
            rest = surface(ob,level)
            refine_rest(ob)
            poses = [surface(ob,level)]
            if not pistol:
                for pose in ('open','pinch','rod'):
                    contact = sculpt(ob,ob.name.startswith('Support'),pose)
                    poses.append(surface(ob,level))
                    if contact:
                        check_contact(poses[-1],*contact)
            for p,loc in zip(ob.data.vertices,original):
                p.co = loc
            ob.data.update()
            def unity(p):
                return tuple(round(c*100) for c in (-p.y,p.z,p.x))
            for i,(a,(arm,nx,ny),trigger) in enumerate(rest):
                attributes = (round(arm*255),round(trigger*255),round(nx*65535),round(ny*65535))
                rows[unity(a)] = attributes+tuple(c for s in poses for c in unity(s[i][0]-a))
    assert rows
    return rows


rows = sample_table()
record=struct.Struct('<hh i BBHH '+('3h' if pistol else '12h'))
data=b''.join(record.pack(*p,*row) for p,row in sorted(rows.items()))
(dest/('TriggerHand.bytes' if pistol else 'LoadingHands.bytes')).write_bytes(data)
print('Hand vertices',len(rows))
