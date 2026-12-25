"""Right-hand pose for the cutlass export. Local millimetres along the
blade, into the palm from the back of the hand, and toward the spine."""
import bpy, bmesh
from math import sin, cos, radians
from mathutils import Vector as V, Matrix

X=V((1,0,0))
WRIST=V((-31,-31,68))*.001
ARM=V((-.61,-.18,.77)).normalized()

def hand_cage():
    vertices=[]
    faces=[]
    nails={}
    def loop(points):
        start=len(vertices)
        vertices.extend(V(p) for p in points)
        return list(range(start,len(vertices)))
    def bridge(a,b,skip=-1):
        for j in range(len(a)):
            if j!=skip:faces.append([a[j-1],a[j],b[j],b[j-1]])

    # Grow the palm from a tapered wrist. Each finger has a shared web.
    width=(X-ARM*X.dot(ARM)).normalized()
    across=ARM.cross(width)
    def wrist_ring(distance,wide,deep):
        return loop(WRIST*1000+ARM*distance+width*(wide*cos(a))+across*(deep*sin(a))
            for a in map(radians,(-158,-126,-90,-54,-22,22,54,90,126,158)))
    ring=wrist_ring(83,42,40)
    faces.append(ring[::-1])
    for dims in [(54,39,36),(30,36,31),(11,34,27),(0,35,26)]:
        nxt=wrist_ring(*dims)
        bridge(ring,nxt)
        ring=nxt

    # Dorsal contours run from the little finger to the index. The
    # opposite edge returns across the thenar pad and heel of the palm.
    heel=loop([(-53,-35,32),(-35,-50,42),(-13,-55,48),(10,-49,53),(26,-36,55),
               (35,-1,53),(3,11,54),(-14,7,51),(-37,3,40),(-52,-11,30)])
    pad=loop([(-48,-42,19),(-28,-55,22),(-4,-57,26),(20,-52,28),(41,-39,28),
              (44,-5,28),(14,0,30),(-5,1,29),(-29,-2,26),(-48,-14,18)])
    web=loop([(-44,-43,6),(-25,-52,1),(-3,-54,-3),(20,-52,-4),(44,-40,-2),
              (44,-20,-3),(20,-22.5,-4),(-3,-22.5,-2),(-25,-21,1),(-44,-18,5)])
    bridge(ring,heel)
    bridge(heel,pad,6)
    bridge(pad,web)

    def digit(socket,path,thumb=False):
        centres=[sum((vertices[j] for j in socket),V())/4]+[V(p[:3]) for p in path]
        length=[0.0]*len(centres)
        for i in range(len(path)-1,-1,-1):
            length[i]=length[i+1]+(centres[i]-centres[i+1]).length
        nail=8.1 if thumb else 6.5
        for i,(*_,half,depth) in enumerate(path,1):
            tangent=(centres[min(len(path),i+1)]-centres[i-1]).normalized()
            outer=tangent.cross(X).normalized()
            sideways=outer.cross(tangent)
            if thumb:
                outer=-outer
                corners=((1,1),(1,-1),(-1,-1),(-1,1))
            else:
                corners=((-1,1),(1,1),(1,-1),(-1,-1))
            if not thumb:half*=.885
            ring=loop(centres[i]+outer*(v*depth)+sideways*(u*half) for u,v in corners)
            bridge(socket,ring)
            # Isolate the nail bed on the outside of the last phalanx.
            if length[i]<nail*2.4:
                a=socket[3:]+socket[:1] if thumb else socket
                b=ring[3:]+ring[:1] if thumb else ring
                # The thumbnail faces the opposite way to the fingernails.
                nails[len(faces)-(4 if thumb else 3)]={
                    v:(u,(length[k]-nail)/nail)
                    for row,k in ((a,i-1),(b,i)) for u,v in zip((-1.11,1.11),row)}
            socket=ring
        faces.append(socket)

    # MCP, proximal phalanx, bent middle joint, distal joint and pads.
    # The little finger falls short of the others. The index has a wider
    # opening for the thumb and the middle finger reaches furthest around.
    paths=[
        [(-34,-31,-8,11,14),(-34,-25,-18,11,12),(-34,-17,-25,11,11),
         (-35,-9,-28,11,11),(-35,1,-29,11,11),(-35,10,-26,10,10),
         (-36,17,-21,11,10),(-36,22,-14,11,10),(-36,26,-5,11,10),
         (-36,26,3,11,9),(-36,23,10,7,6)],
        [(-13,-32,-13,13,15),(-13,-26,-23,13,13),(-13,-20,-29,13,13),
         (-13,-12,-32,13,13),(-13,-2,-31,13,13),(-14,9,-28,12,12),
         (-15,19,-23,12,11),(-15,25.5,-14,13,11),(-15,27,-4,13,11),
         (-15,26,6,12,10),(-16,23,13,11,10),(-16,20,17,6,6)],
        [(9,-32,-15,14,15),(9,-25,-25,14,14),(9,-19,-31,14,13),
         (9,-11,-33,14,14),(9,1,-32,14,14),(9,13,-28,13,12),
         (8,22,-22,13,12),(7,27,-12,13,12),(7,28,-2,13,12),
         (6,26,8,13,11),(6,22,15,13,10),(5,18,20,8,7)],
        [(32,-32,-14,14,15),(32,-26,-24,14,14),(32,-20,-30,14,13),
         (32,-12,-32,14,13),(32,0,-32,14,13),(31,12,-29,13,12),
         (31,21,-23,14,12),(31,26,-15,13,12),(30,28,-5,13,11),
         (29,27,5,13,10),(28,23,12,12,10),(28,21,15,7,7)]
    ]
    for j,path in enumerate(paths):
        digit([web[j],web[j+1],web[8-j],web[9-j]],path)
    digit([heel[5],pad[5],pad[6],heel[6]],[
        (25,10,37,21,19),(28,20,36,19,16),(30,29,33,16,15),
        (30,37,28,15,14),(28,42,22,14,13),(25,46,16,15,14),
        (23,48,12,15,14),(21,49,9,14,12),(19,49,5,14,12.5),
        (15,49,-2,14,12),(13,48.5,-6,12,11),(12,48,-9,8,7),
        (11,47,-10,4,4)],True)
    return vertices,faces,nails

def fit_cutlass(hand):
    skin=next(ob for ob in hand.children if 'hand' in ob.name)
    sleeve=next(ob for ob in hand.children if 'sleeve' in ob.name)
    verts,faces,nails=hand_cage()
    mesh=bpy.data.meshes.new('Cutlass hand')
    mesh.from_pydata([p*.001 for p in verts],[],faces)
    mesh.materials.append(skin.data.materials[0])
    uv=mesh.uv_layers.new(name='Surface')
    for f in mesh.polygons:
        coords=nails.get(f.index,{})
        for j in f.loop_indices:
            uv.data[j].uv=coords.get(mesh.loops[j].vertex_index,(3,3))
    bm=bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges)
    bm.to_mesh(mesh)
    bm.free()
    for poly in mesh.polygons:poly.use_smooth=True
    skin.data=mesh
    old=V((-.74,-.27,.72)).normalized()
    correction=old.rotation_difference(ARM).to_matrix().to_4x4()
    sleeve.data.transform(Matrix.Translation(WRIST)@correction@Matrix.Translation((.024,.042,-.067)))
    bpy.context.view_layer.update()
