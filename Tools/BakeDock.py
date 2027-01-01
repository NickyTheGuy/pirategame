"""Blender -b -t 4 -P Tools/BakeDock.py -- <art root> [P2 B1 S1 ...].
Bake fitted ships (+Y forward, Z up) in metres. The player keeps the full deck
surface. Moorings have a coarser welded mesh and a second, distant index range.
"""
from pathlib import Path
import bpy, gzip, numpy as np, sys, struct


args=sys.argv[sys.argv.index('--')+1:]
sys.path.insert(0,str(Path(__file__).resolve().parent))
from FleetRig import Rig
check='--rig-only' in args
if check:args.remove('--rig-only')
art=Path(args[0]).resolve()
out=Path(__file__).resolve().parents[1]/'Assets/Shipwright/Resources/Dock'
out.mkdir(parents=True, exist_ok=True)
folders={'P':'Freebooters','B':'AdmiraltyFleet','S':'ArmadaFleet'}

def field(items, key, size, dtype=np.float32):
    a=np.empty((len(items),size),dtype)
    items.foreach_get(key,a.reshape(-1))
    return a

def material(mat):
    if not mat:return np.array([120,72,39,0],np.uint8)
    if mat.name in palette:return palette[mat.name]
    nodes=mat.node_tree.nodes if mat.node_tree else []
    bs=next((n for n in nodes if n.type=='BSDF_PRINCIPLED'),None)
    tex=next((n.image for n in nodes if n.type=='TEX_IMAGE' and n.image and n.image.size[0]>0),None)
    rgb=np.asarray((bs.inputs[0].default_value if bs else mat.diffuse_color)[:3])
    idx=0
    if tex and (bs is None or bs.inputs[0].is_linked):
        if tex.name not in slices:
            # Resampling in a disposable process leaves the source blend intact.
            tex.scale(res,res)
            rgba=np.empty((res,res,4),np.float32)
            tex.pixels.foreach_get(rgba.ravel())
            pixels=np.rint(np.clip(rgba,0,1)*255).astype(np.uint8)
            slices[tex.name]=pixels.tobytes()
        idx=list(slices).index(tex.name)+1
        rgb=np.ones(3)
    c=np.r_[np.rint(np.clip(rgb,0,1)**(1/2.2)*255), idx].astype(np.uint8)
    palette[mat.name]=c
    return c

def build(key):
    global res,slices,palette
    player=key[0]=='P'
    folder=art/folders[key[0]]
    stem='T'+key[1]
    bpy.ops.wm.open_mainfile(filepath=str(folder/(stem+'.blend')))
    scene=bpy.context.scene
    res=512 if player else 256
    palette,slices={},{}
    parts=[];near=[];far=[];offset=0
    surfaces=[[],[],[],[]]
    rig=Rig(key,out)
    removed=0
    grating=False
    for inst in bpy.context.evaluated_depsgraph_get().object_instances:
        ob=inst.object
        if ob.type!='MESH' or not inst.show_self or ob.hide_render:continue
        if ob.name.startswith('Flax |'):continue
        if player and ob.name.startswith(('Gun |','Bay |')):
            removed+=1
            continue
        if not player:
            if ob.parent and ob.parent.type=='ARMATURE' or any(m.type=='ARMATURE' for m in ob.modifiers):continue
            if ob.active_material and ob.active_material.name.startswith(('GunnerHide','I | ')):continue
            if 'trucks & breeching' in ob.name or 'Hold |' in ob.name:continue
        me=ob.data
        if not me.loop_triangles: continue
        v=field(me.vertices,'co',3)
        transform=np.asarray(inst.matrix_world,dtype=np.float32)
        v=(v@transform[:3,:3].T+transform[:3,3])[:,[0,2,1]]
        if not player and (np.max(v[:,1])<float(scene['Waterline'])-.65 or np.ptp(v,axis=0).max()<.14):continue
        loops=field(me.loop_triangles,'loops',3,np.int32)
        if np.linalg.det(transform[:3,:3])>0:loops=loops[:,::-1]
        vi=field(me.loops,'vertex_index',1,np.int32).ravel()
        cols=np.asarray([material(m) for m in me.materials] or [material(None)])
        col=cols[field(me.loop_triangles,'material_index',1,np.int32).ravel()]
        uv=field(me.uv_layers.active.data,'uv',2) if me.uv_layers.active and np.any(cols[:,3]) else np.zeros((len(vi),2),np.float32)
        uv[~np.isfinite(uv)]=0
        uv=np.clip(uv,-2048,2048)
        # One color and texture index per vertex. Weld shared face corners.
        record=np.empty(len(vi),dtype='3f4,4u1,2f2')
        record['f0']=v[vi] if player else np.rint(v[vi]*20)*.05
        record['f1'][loops.ravel()]=np.repeat(col,3,axis=0)
        record['f2']=uv
        record['f2'][record['f1'][:,3]==0]=0
        _,keep,remap=np.unique(record.view('V20'),return_index=True,return_inverse=True)
        points=record[keep]
        tri=remap.ravel()[loops]
        if key=='P8' and ob.name=='Companionway | gratings':
            # The Sea Viper's grating overhangs the quarterdeck by .875 m.
            # Seat it between the canvas and the mizzen stores after welding,
            # preserving the packed vertex order and the existing rig spans.
            assert not grating and len(points)==240 and len(tri)==360
            z=points['f0'][:,2]
            z+=-11.50-(z.min()+z.max())*.5
            grating=True
        if not player:
            # Remove collapsed facets. Keep thin ropes at their authored width.
            tri=tri[(np.diff(np.sort(tri,axis=1),axis=1)>0).all(axis=1)]
            which=np.rint(points['f0']*4).astype(np.int32)
            _,back=np.unique(np.ascontiguousarray(which).view('V12').ravel(),return_inverse=True)
            far.append(tri[(np.diff(np.sort(back.ravel()[tri],axis=1),axis=1)>0).all(axis=1)]+offset)
        if player:
            if ob.name.startswith(('Rising garboards','Waterline |','Gunports |')):
                surfaces[0].append(tri+offset)
            if ob.name.startswith(('Decking |','Stair |','Mast |','Capstan','Deck |','Hatch coaming')):
                surfaces[1].append(tri+offset)
            if ob.name.startswith('Canvas |'):
                fore=ob.name.split('| ')[1].startswith(('Jib','Fore','Sprit','Driver 2'))
                surfaces[2+fore].append(tri+offset)
                assert len(slices)<64
                points['f1'][:,3]+=128 if fore else 64
        rig.bind(ob,v,vi[keep],offset,points,tri)
        near.append(tri+offset)
        parts.append(points)
        offset+=len(points)
    assert key!='P8' or grating, 'Missing Sea Viper quarterdeck grating'
    verts=np.concatenate(parts)
    rig.save(verts,check)
    if check:return
    faces=np.concatenate(near).astype('<u4').ravel()
    distant=np.concatenate(far).astype('<u4').ravel() if far else np.empty(0,'<u4')
    print(key,len(verts),len(faces)//3,len(distant)//3,len(slices),list(slices)[:6],flush=True)
    with gzip.GzipFile(str(out/(key+'.bytes')),'wb',compresslevel=3,mtime=0) as file:
        file.write(struct.pack('<5if',len(verts),len(faces),len(distant),res,len(slices),float(scene['Waterline'])))
        file.write(verts.tobytes())
        file.write(faces.tobytes())
        file.write(distant.tobytes())
        for data in slices.values():file.write(data)
        if player:
            assert removed==scene['Guns']*3+scene['Bays'],(removed,scene['Guns'],scene['Bays'])
            for section in surfaces:
                idx=np.concatenate(section)
                base,indices=np.unique(idx,return_inverse=True)
                xyz=verts['f0'][base].astype('<f4')
                file.write(struct.pack('<2i',len(base),indices.size))
                file.write(xyz.tobytes())
                file.write(indices.astype('<u4').tobytes())

for key in (args[1:] or [f'{f}{i}' for f in folders for i in range(1,10) if (f,i)!=('P',1)]):
    build(key)
