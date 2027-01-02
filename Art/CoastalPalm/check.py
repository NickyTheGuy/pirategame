from pathlib import Path
import bpy as b
from collections import Counter
for name,height,fruit in [('Palm',11.318,11),('Dune',6.95,4),('Bow',9.65,7),('Spire',15.14,5),
                          ('Sprout',5.37,0),('Lagoon',8.74,20),('Hook',10.04,2),
                          ('Sway',11.99,14),('Reach',13.35,9),('Sentinel',15.78,17)]:
    b.ops.wm.read_factory_settings(use_empty=True)
    path=Path(__file__).resolve().parents[2]/'Assets'/'CoastalPalm'/(name+'.fbx')
    b.ops.import_scene.fbx(filepath=str(path))
    objects=sorted(b.context.scene.objects,key=lambda ob: ob.name)
    assert len(objects)==2
    for i,obj in enumerate(objects):
        mesh=obj.data
        assert mesh.uv_layers.active and mesh.materials[0].name=='CoastalPalm'
        assert obj.location.length<.001 and abs(obj.dimensions.z-height)<.1
        assert abs(min((obj.matrix_world@v.co).z for v in mesh.vertices))<.001
        assert not mesh.validate()
        mesh.calc_loop_triangles()
        assert len(mesh.loop_triangles)<=[65000,12000][i]
        assert len(mesh.uv_layers)==3
        assert max(v.uv.x for v in mesh.uv_layers[2].data)>.5
        for p in mesh.polygons[:12 if i else 20]:
            assert p.normal.x*p.center.x+p.normal.y*p.center.y>0
        # Only the fruit shells have a 10x10 or 5x5 vertex grid.
        parent=list(range(len(mesh.vertices)))
        def find(v):
            while v!=parent[v]:
                parent[v]=parent[parent[v]]
                v=parent[v]
            return v
        for e in mesh.edges:
            a,c=e.vertices
            parent[find(a)]=find(c)
        sizes=Counter(find(v) for v in range(len(parent)))
        actual=list(sizes.values()).count([100,25][i])
        assert actual==fruit,(name,actual,fruit)
        tags=set(round(v.uv.y,6) for v in mesh.uv_layers[2].data if v.uv.y<0)
        assert len([t for t in tags if -1<t<0])==fruit
        assert (min(tags,default=0)<-2)==(i==0)
        print(obj.name,'OK',len(mesh.loop_triangles),actual,'coconuts')
