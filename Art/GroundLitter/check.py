import bpy as b,numpy as np
from pathlib import Path
root=Path(__file__).resolve().parent
for file in (root.parents[1]/'Assets'/'GroundLitter').glob('*.fbx'):
    b.ops.wm.read_factory_settings(use_empty=True)
    b.ops.import_scene.fbx(filepath=str(file))
    pair=sorted(b.context.scene.objects,key=lambda o:o.name)
    assert len(pair)==1
    for i,obj in enumerate(pair):
        mesh=obj.data
        assert not mesh.validate() and mesh.uv_layers.active
        assert mesh.materials[0].name=='Litter'
        assert obj.location.length<.0001
        assert abs(min((obj.matrix_world@v.co).z for v in mesh.vertices))<.001
        mesh.calc_loop_triangles()
        assert len(mesh.loop_triangles)<=6000
        assert all(p.area>0 for p in mesh.polygons),file.stem
        assert .001<obj.dimensions.z<.25
        assert all(0<=val<=1 for item in mesh.uv_layers.active.data for val in item.uv)
        print(file.stem,len(mesh.loop_triangles),round(max(obj.dimensions)*100),flush=True)
