import bpy as b,numpy as np
from pathlib import Path
root=Path(__file__).resolve().parent
for file in (root.parents[1]/'Assets'/'ShoreGrass').glob('*.fbx'):
    b.ops.wm.read_factory_settings(use_empty=True)
    b.ops.import_scene.fbx(filepath=str(file))
    pair=sorted(b.context.scene.objects,key=lambda o:o.name)
    assert len(pair)==2
    for i,obj in enumerate(pair):
        mesh=obj.data
        assert not mesh.validate() and mesh.uv_layers.active
        assert mesh.materials[0].name==file.stem
        assert obj.location.length<.0001
        assert abs(min((obj.matrix_world@v.co).z for v in mesh.vertices))<.001
        mesh.calc_loop_triangles()
        assert len(mesh.loop_triangles)<[2500,500][i]
        assert all(p.area>0 for p in mesh.polygons)
    for channel in ['Color','Normal','Roughness']:
        img=b.data.images.load(str(root/'Ground'/(file.stem+channel+'.png')))
        img.colorspace_settings.name='Non-Color'
        assert img.size[:]==(1024,1024)
        data=np.empty(1024*1024*4,'f')
        img.pixels.foreach_get(data)
        data=data.reshape(1024,1024,4)[:,:,:3]
        for axis in [0,1]:
            diffs=np.abs(data-np.roll(data,1,axis)).mean(axis=(1-axis,2))
            assert diffs[0]<diffs.mean()+4*diffs.std(),(file,channel,axis)
    print('Verified',file.stem)
