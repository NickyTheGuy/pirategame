"""Run in Blender with --background --factory-startup --python-exit-code 1.
Checks the same light flintlocks used in third person, in the rig's rest pose.
"""
from pathlib import Path
import bpy
from mathutils import Matrix
from mathutils.bvhtree import BVHTree

assets=Path(__file__).resolve().parents[1]/'Assets'

def tree(obj,transform):
    mesh=obj.data
    return BVHTree.FromPolygons([transform@v.co for v in mesh.vertices],[p.vertices[:] for p in mesh.polygons])

def load(path):
    bpy.ops.object.select_all(action='DESELECT')
    bpy.ops.import_scene.fbx(filepath=str(path),use_anim=False)
    return list(bpy.context.selected_objects)

bpy.ops.wm.read_factory_settings(use_empty=True)
guns=[]
for name in ['Issue','Purchase','Presentation']:
    objects=load(assets/'Resources/Pistols'/(name+'Far.fbx'))
    guns.append(next(o for o in objects if o.name.startswith('Body')))

placements=pairings=0
for role in ['Player','Sailor','Physician','Gunner','Shipwright']:
    body=next(o for o in load(assets/'Shipwright/Resources/Hands'/(role+'.fbx')) if o.type=='MESH')
    skin=tree(body,body.matrix_world)
    gear=load(assets/'Shipwright/Resources/Straps'/(role+'.fbx'))
    for k in range(1,5):
        strap=next(o for o in gear if o.name.startswith('Strap'+str(k)))
        assert len(strap.children)==3*k
        leather=tree(strap,strap.matrix_world)
        seats=[]
        for i in range(k):
            def get(tag):
                return next(o for o in strap.children if o.name.startswith(str(k)+tag+str(i))).matrix_world.translation
            p=get('Grip')
            f=get('Nose')-p
            u=get('Sight')-p
            assert abs(f.dot(u))<.001 and abs(f.length-1)<.001 and abs(u.length-1)<.001
            m=Matrix((f,u.cross(f),u)).transposed().to_4x4()
            m.translation=p
            versions=[]
            for gun in guns:
                test=tree(gun,m@gun.matrix_world)
                assert not skin.overlap(test), (role,k,i,'body')
                assert not leather.overlap(test), (role,k,i,'strap')
                placements+=1
                for previous in seats:
                    for other in previous:
                        assert not test.overlap(other), (role,k,i,'neighbour')
                        pairings+=1
                versions.append(test)
            seats.append(versions)
        print(role,k,len(strap.data.loop_triangles),'triangles, all seats clear')
assert (placements,pairings)==(150,450)
print('Passed',placements,'pistol placements and',pairings,'simultaneous pairs')
