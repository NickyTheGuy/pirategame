import bpy as b,numpy as np
from pathlib import Path
root=Path(__file__).resolve().parent
for file in (root.parents[1]/'Assets'/'Understory').glob('*.fbx'):
    if "Fern" in file.stem:continue
    b.ops.wm.read_factory_settings(use_empty=True)
    b.ops.import_scene.fbx(filepath=str(file))
    pair=sorted(b.context.scene.objects,key=lambda o:o.name)
    assert len(pair)==3
    for i,obj in enumerate(pair):
        mesh=obj.data
        assert not mesh.validate() and mesh.uv_layers.active
        assert mesh.materials[0].name=='Understory'
        assert obj.location.length<.0001
        assert abs(min((obj.matrix_world@v.co).z for v in mesh.vertices))<.001
        mesh.calc_loop_triangles()
        assert len(mesh.loop_triangles)<[65000,22000,6000][i]
        assert all(p.area>0 for p in mesh.polygons),file.stem
        assert .12<obj.dimensions.z<2.2
        assert all(0<=val<=1 for item in mesh.uv_layers.active.data for val in item.uv)
        from mathutils.bvhtree import BVHTree
        parent=list(range(len(mesh.vertices)))
        def find(v):
            while parent[v]!=v:
                parent[v]=parent[parent[v]]
                v=parent[v]
            return v
        for edge in mesh.edges:
            a,c=edge.vertices
            parent[find(a)]=find(c)
        triangles=[]
        for tri in mesh.loop_triangles:
            u,v=mesh.uv_layers.active.data[tri.loops[0]].uv
            if (int(u*4)+4*int(v*4))%16<14:
                triangles.append(tuple(tri.vertices))
        ids=[find(t[0]) for t in triangles]
        tree=BVHTree.FromPolygons([v.co for v in mesh.vertices],triangles,all_triangles=True)
        hits={(ids[a],ids[c]) for a,c in tree.overlap(tree) if ids[a]<ids[c]}
        print(obj.name,len(set(ids)),'leaves',len(hits),'crossings',flush=True)
        folds=[(a,c) for a,c in tree.overlap(tree) if a<c and set(triangles[a]).isdisjoint(triangles[c])]
        assert not folds,obj.name
        print(obj.name,len(folds),"folds",flush=True)
        print(obj.name,len(mesh.loop_triangles),round(obj.dimensions.z,3))
