import bpy as b,numpy as np
from pathlib import Path
root=Path(__file__).resolve().parent
for file in (root.parents[1]/'Assets'/'Hardwood').glob('*.fbx'):
    b.ops.wm.read_factory_settings(use_empty=True)
    b.ops.import_scene.fbx(filepath=str(file))
    pair=sorted(b.context.scene.objects,key=lambda o:o.name)
    assert len(pair)==3
    for i,obj in enumerate(pair):
        mesh=obj.data
        assert not mesh.validate() and mesh.uv_layers.active
        assert mesh.materials[0].name=='Hardwood'
        assert obj.location.length<.0001
        assert abs(min((obj.matrix_world@v.co).z for v in mesh.vertices))<.001
        # Flood the imported mesh from the toe. Its only open edges must
        # be the buried perimeter. UV island boundaries cannot split faces.
        sides=(196,98,28)[i]
        steps=(64,30,8)[i]
        from collections import Counter,defaultdict
        links=defaultdict(set)
        edges=Counter()
        for f in mesh.polygons[:sides*steps+1]:
            for a,c in f.edge_keys:
                links[a].add(c)
                links[c].add(a)
                edges[a,c]+=1
        todo=[next(iter(links))]
        connected=set()
        while todo:
            v=todo.pop()
            if v in connected:continue
            connected.add(v)
            todo.extend(links[v]-connected)
        assert len(connected)==len(links)==sides*(steps+1),obj.name
        assert max(edges.values())==2
        boundary=[edge for edge,count in edges.items() if count==1]
        assert len(boundary)==sides and all(abs((obj.matrix_world@mesh.vertices[k].co).z)<.001 for edge in boundary for k in edge)
        mesh.calc_loop_triangles()
        assert len(mesh.loop_triangles)<=[195000,65000,12000][i]
        assert all(p.area>0 for p in mesh.polygons),file.stem
        assert 4<obj.dimensions.z<19
        assert all(0<=val<=1 for item in mesh.uv_layers.active.data for val in item.uv)
        print(obj.name,len(mesh.loop_triangles),round(obj.dimensions.z,3),flush=True)
